// Schedules weapon-aware approach decisions and retains battle-local movement intentions.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal enum EngagementIntent : byte { Deferred, Hold, Pursue, FiringPoint }
internal enum FiringPointResult : byte { Accepted, WithinStandoff, OutsideBounds, ClearanceBlocked, WeaponInvalid, Deferred }

internal sealed partial class EngagementPlanner
{
    private const int DecisionsPerTick = 128, CandidatesPerTick = 128, TerrainQueriesPerTick = 128;
    private readonly Dictionary<int, int> obstructedTargets = new();
    private readonly HashSet<int> spilled = new();
    private const float ContextMovementSquared = .75f * .75f;
    private const float ArrivalSquared = .04f * .04f;
    private struct Decision
    {
        public Vector3 Origin, Enemy, Goal;
        public int Target, Tick, Geometry, PartialArrival;
        public float Reach;
        public byte Type, Weapon;
        public EngagementIntent Intent;
    }

    private readonly Dictionary<int, Decision> decisions;
    private readonly long[] candidateResults;
    private readonly bool schedule, cache, stagger, diagnostics;
    private readonly int period, negativeRetry;
    private ObstacleField movement, sight;
    private TerrainHeightField terrain;
    private int tick, geometry, remaining, remainingCandidates, remainingTerrain;
    private double seconds;
    private long decisionsMade, reuse, invalidations, deferred, firingPoints, visibilityChecks, terrainChecks, fastPathHits, cpuTicks;

    private EngagementPlanner(SimulationSettings settings, float step)
    {
        PartialApproachesEnabled = settings.UseEngagementPartialApproaches;
        alternatives = settings.UseAlternativeFiringPositions ? new Dictionary<int, Investigation>() : null;
        schedule = settings.ScheduleEngagement;
        cache = settings.RetainEngagementIntentions;
        stagger = settings.EnableStaggeredEngagementDecisions || AlternativesEnabled;
        diagnostics = settings.EnableEngagementDiagnostics;
        candidateResults = diagnostics ? new long[Enum.GetValues<FiringPointResult>().Length] : null;
        decisions = cache ? new Dictionary<int, Decision>() : null;
        negativeRetry = Mathf.CeilToInt(.25f / Mathf.Max(.0001f, step));
        period = Math.Max(1, Mathf.RoundToInt(1f / (Mathf.Max(.0001f, step) * settings.EffectiveEngagementDecisionFrequency)));
    }

    internal static EngagementPlanner Create(SimulationSettings settings, float step) =>
        settings.EnableAutonomousEngagement && settings.EnableWeaponAwareApproaches
            ? new EngagementPlanner(settings, step) : null;

    internal void BeginStep(float delta, ObstacleField movementField, ObstacleField sightField, TerrainHeightField height)
    {
        tick++;
        remaining = DecisionsPerTick;
        remainingCandidates = CandidatesPerTick;
        remainingTerrain = TerrainQueriesPerTick;
        if (Measuring) seconds += delta;
        if (movement == movementField && sight == sightField && terrain == height) return;
        movement = movementField;
        sight = sightField;
        terrain = height;
        geometry++;
        obstructedTargets.Clear();
    }

    internal void Invalidate(int id)
    {
        obstructedTargets.Remove(id);
        alternatives?.Remove(id);
        spilled.Remove(id);
        if (decisions?.Remove(id) == true && Measuring) invalidations++;
    }

    // Cached negative results retain ordinary pursuit until the next decision or invalidation.
    internal bool TryBegin(UnitState units, int id, int target, float reach, bool inRange,
        out EngagementIntent intent, out Vector3 goal, out long started)
    {
        started = 0;
        intent = EngagementIntent.Deferred;
        goal = default;
        if (decisions != null && decisions.TryGetValue(id, out var prior))
        {
            bool invalid = prior.Geometry != geometry || prior.Target != target ||
                prior.Type != units.Type[id] || prior.Weapon != units.RocketMountIndex(id) ||
                prior.Reach != reach ||
                prior.Enemy.DistanceSquaredTo(units.Position[target]) >= ContextMovementSquared ||
                (prior.Intent == EngagementIntent.Hold && (!inRange || prior.Origin != units.Position[id] ||
                    prior.Enemy != units.Position[target])) ||
                (prior.Intent == EngagementIntent.Pursue &&
                    prior.Origin.DistanceSquaredTo(units.Position[id]) >= ContextMovementSquared);
            if (!invalid && prior.Intent == EngagementIntent.FiringPoint && prior.Enemy != units.Position[target])
            {
                ref readonly var type = ref units.Catalog[units.Type[id]];
                Vector3 shot = units.Position[target] - prior.Goal;
                float goalReach = units.RangedReach(id, prior.Goal, type);
                invalid = shot.LengthSquared() > goalReach * goalReach ||
                    ObstacleField.Xz(shot).LengthSquared() < type.MinimumFireRange * type.MinimumFireRange;
            }
            if (invalid) Invalidate(id);
            else
            {
                intent = prior.Intent;
                goal = prior.Goal;
                if (intent == EngagementIntent.FiringPoint &&
                    units.Position[id].DistanceSquaredTo(goal) <= ArrivalSquared && tick != prior.Tick)
                {
                    if (AlternativesEnabled) decisions.Remove(id);
                    else Invalidate(id);
                    intent = EngagementIntent.Deferred;
                }
                else if (prior.PartialArrival != 0
                    ? tick - prior.PartialArrival < Mathf.Max(period * 2, negativeRetry)
                    : tick - prior.Tick < (intent == EngagementIntent.FiringPoint ? period * 4 : Math.Max(period, negativeRetry)))
                {
                    if (Measuring) reuse++;
                    return false;
                }
            }
        }

        if (!IsDecisionTick(id) || remaining == 0)
        {
            if (remaining == 0 && IsDecisionTick(id)) spilled.Add(id);
            if (Measuring)
            {
                deferred++;
                if (intent != EngagementIntent.Deferred) reuse++;
            }
            return false;
        }
        spilled.Remove(id);
        remaining--;
        if (Measuring)
        {
            decisionsMade++;
            started = Stopwatch.GetTimestamp();
        }
        return true;
    }

    internal void Complete(UnitState units, int id, int target, float reach, EngagementIntent intent, Vector3 goal, long started)
    {
        if (cache)
            decisions[id] = new Decision
            {
                Origin = units.Position[id], Enemy = units.Position[target], Goal = goal,
                Target = target, Tick = tick, Geometry = geometry, Reach = reach,
                Type = units.Type[id], Weapon = (byte)units.RocketMountIndex(id), Intent = intent
            };
        if (started != 0) cpuTicks += Stopwatch.GetTimestamp() - started;
    }

    internal bool IsDecisionTick(int id) =>
        !schedule || spilled.Contains(id) || tick % period == (stagger ? id % period : 0);

    internal bool RouteObstructed(int id, int target) =>
        obstructedTargets.TryGetValue(id, out int previous) && previous == target;

    internal void ObservePursuit(int id, int target, RouteOutcome outcome)
    {
        // A pending route proves that straight travel needed routing. It says
        // nothing about whether a route or engagement will eventually succeed.
        if (outcome is RouteOutcome.Pending or RouteOutcome.QueueFull or RouteOutcome.Cooldown
            or RouteOutcome.ExactGoalBlocked or RouteOutcome.SearchFailed or RouteOutcome.Inconclusive)
            obstructedTargets[id] = target;
        else obstructedTargets.Remove(id);
    }

    internal void Defer(int id, long started)
    {
        spilled.Add(id);
        if (Measuring) deferred++;
        if (started != 0) cpuTicks += Stopwatch.GetTimestamp() - started;
    }

    internal bool ReservePrediction(UnitState units, int id, in UnitStats type)
    {
        var height = units.Grounding?.Field;
        if (height == null) return true;
        // Reserve the worst case before starting so a partial arc never
        // returns an invalid-shot result.
        bool indirect = ProjectileSystem.UsesIndirectPrediction(units, id, type);
        int queries = indirect ? (units.EngagementIndirectArcPrediction ? (AlternativesEnabled ? 9 : 8) : 1) :
            type.HasBeam ? 1 : height.HasElevation ? 1 : 0;
        if (remainingTerrain < queries)
        {
            if (Measuring && AlternativesEnabled) alternativeTerrainDeferrals++;
            return false;
        }
        remainingTerrain -= queries;
        return true;
    }

    internal bool Recording { get; set; }
    private bool Measuring => diagnostics || Recording;
    internal (long Candidates, long Visibility, long Terrain, long Reuse, long Invalidations, long Decisions, long Deferred, long Cpu) CaptureCounters() =>
        (firingPoints, visibilityChecks, terrainChecks, reuse, invalidations, decisionsMade, deferred, cpuTicks);

    internal FiringPointResult CountCandidate(FiringPointResult result)
    {
        if (Measuring) firingPoints++;
        if (diagnostics) candidateResults[(int)result]++;
        return result;
    }
    internal void CountVisibility() { if (Measuring) visibilityChecks++; }
    internal void CountTerrain() { if (Measuring) terrainChecks++; }
    internal void CountFastPath() { if (Measuring) fastPathHits++; }

    internal string Describe() => !diagnostics ? "" :
        $"Engagement decisions / sim second {decisionsMade / Math.Max(.001, seconds):F1} · decisions {decisionsMade:N0} · deferred {deferred:N0}\n" +
        $"Firing-point calculations {firingPoints:N0} · visibility planning checks {visibilityChecks:N0} · terrain checks {terrainChecks:N0} · fast-path hits {fastPathHits:N0} · cache reuse {reuse:N0} · invalidations {invalidations:N0} · planning CPU {cpuTicks * 1000.0 / Stopwatch.Frequency:F2} ms\n" +
        "Firing-point results · " + string.Join(" · ", Array.ConvertAll(Enum.GetValues<FiringPointResult>(),
            result => $"{result} {candidateResults[(int)result]:N0}")) +
        (AlternativesEnabled ? "\n" + DescribeAlternatives(CaptureAlternatives(), default) : "") +
        (PartialApproachesEnabled ? "\n" + DescribePartial(CapturePartial(), default) : "");

    internal bool HasFiringPoint(int id) => decisions != null && decisions.TryGetValue(id, out var prior) && prior.Intent == EngagementIntent.FiringPoint;

    // =========================================================
    internal EngagementIntent StraightApproach(UnitState units, int id, int target, in UnitStats type,
        ObstacleField field, ObstacleField attackSight, float standOff, float obstacleHeight, bool clearCurrentShot,
        bool trouble, out Vector3 goal, Vector2? guardAnchor = null, float guardRadiusSquared = 0f)
    {
        goal = default;
        bool predictCurrent = clearCurrentShot && units.EngagementCurrentShotPrediction;
        if (clearCurrentShot && !predictCurrent) return EngagementIntent.Hold;
        if (!trouble && !predictCurrent && !HasFiringPoint(id) && alternatives?.ContainsKey(id) != true) return EngagementIntent.Deferred;
        if (!TryBegin(units, id, target, standOff, clearCurrentShot, out var intent, out goal, out long started))
            return intent;

        if (PartialApproachesEnabled && intent == EngagementIntent.FiringPoint &&
            decisions.TryGetValue(id, out var partialDecision) && partialDecision.PartialArrival != 0)
        {
            // The unit had time to acquire a real shot at the partial endpoint.
            // Reassess the remaining firing positions on its normal decision turn.
            RememberRejectedPoint(units, id, target, goal);
            decisions.Remove(id);
            intent = EngagementIntent.Pursue;
        }

        if (AlternativesEnabled && intent == EngagementIntent.FiringPoint)
        {
            Vector3 retained = goal;
            var validation = ValidateFiringPoint(units, id, target, type, field, attackSight,
                ObstacleField.Xz(retained), obstacleHeight, out _, guardAnchor, guardRadiusSquared);
            if (validation == FiringPointResult.Deferred)
            {
                Defer(id, started);
                return intent;
            }
            if (validation == FiringPointResult.Accepted)
            {
                Complete(units, id, target, standOff, intent, retained, started);
                return intent;
            }
            decisions.Remove(id);
            RememberRejectedPoint(units, id, target, retained);
        }

        if (AlternativesEnabled && alternatives.ContainsKey(id))
            return ContinueInvestigation(units, id, target, type, field, attackSight, standOff, obstacleHeight, started, out goal, guardAnchor, guardRadiusSquared);

        if (predictCurrent && !ReservePrediction(units, id, type))
        {
            Defer(id, started);
            return intent;
        }
        if (predictCurrent && ProjectileSystem.CanFireFrom(units, id, target, type,
                units.Position[id], attackSight, obstacleHeight)) intent = EngagementIntent.Hold;
        else if (trouble || predictCurrent)
        {
            Vector3 retained = goal;
            var result = TryStraightEndpoint(units.Position[id], units.Position[target], type.MinimumFireRange,
                standOff, out var endpoint)
                ? ValidateFiringPoint(units, id, target, type, field, attackSight, endpoint, obstacleHeight, out goal, AlternativesEnabled ? guardAnchor : null, guardRadiusSquared)
                : CountCandidate(FiringPointResult.WithinStandoff);
            if (result == FiringPointResult.Deferred)
            {
                goal = retained;
                Defer(id, started);
                return intent;
            }
            intent = result == FiringPointResult.Accepted ? EngagementIntent.FiringPoint : EngagementIntent.Pursue;
            if (AlternativesEnabled && result != FiringPointResult.Accepted)
            {
                StartInvestigation(units, id, target, result);
                return ContinueInvestigation(units, id, target, type, field, attackSight, standOff, obstacleHeight, started, out goal, guardAnchor, guardRadiusSquared);
            }
        }
        else intent = EngagementIntent.Pursue;

        Complete(units, id, target, standOff, intent, goal, started);
        return intent;
    }

    internal static bool TryStraightEndpoint(Vector3 from, Vector3 enemy, float minimumRange,
        float standOff, out Vector2 endpoint)
    {
        Vector2 toward = ObstacleField.Xz(enemy - from);
        float heightDelta = enemy.Y - from.Y;
        float stop = Mathf.Max(minimumRange + .005f,
            Mathf.Sqrt(Mathf.Max(0f, standOff * standOff - heightDelta * heightDelta)));
        float distance = toward.Length();
        endpoint = default;
        if (distance <= stop) return false;
        endpoint = ObstacleField.Xz(enemy) - toward * (stop / distance);
        return true;
    }

    // The router owns swept travel. Candidate validation only proves endpoint
    // clearance and a predicted shot from the terrain-grounded position.
    internal FiringPointResult ValidateFiringPoint(UnitState units, int id, int target, in UnitStats type,
        ObstacleField field, ObstacleField attackSight, Vector2 endpoint, float obstacleHeight, out Vector3 point,
        Vector2? guardAnchor = null, float guardRadiusSquared = 0f)
    {
        point = default;
        if (remainingCandidates == 0)
        {
            if (Measuring && AlternativesEnabled) alternativeCandidateDeferrals++;
            return FiringPointResult.Deferred;
        }
        remainingCandidates--;
        var placement = GroundFiringPoint(units, id, type, field, field.Boundary, endpoint, out point,
            guardAnchor, guardRadiusSquared);
        if (placement != FiringPointResult.Accepted) return CountCandidate(placement);
        if (AlternativesEnabled && !ProjectileSystem.CanPlanShotAt(units, id, target, type,
                point, units.Position[target] - point)) return CountCandidate(FiringPointResult.WeaponInvalid);
        if (!ReservePrediction(units, id, type)) return FiringPointResult.Deferred;
        return CountCandidate(ProjectileSystem.CanFireFrom(units, id, target, type, point, attackSight, obstacleHeight,
                eligibilityChecked: AlternativesEnabled)
            ? FiringPointResult.Accepted : FiringPointResult.WeaponInvalid);
    }

    internal static FiringPointResult GroundFiringPoint(UnitState units, int id, in UnitStats type,
        ObstacleField field, float boundary, Vector2 endpoint, out Vector3 point,
        Vector2? guardAnchor = null, float guardRadiusSquared = 0f)
    {
        point = default;
        float edge = boundary - type.Footprint;
        if (field != null ? !ObstacleNavigation.InsideBoundary(field, endpoint, type.Footprint) :
            Mathf.Abs(endpoint.X) > edge || Mathf.Abs(endpoint.Y) > edge)
            return FiringPointResult.OutsideBounds;
        if ((guardAnchor is Vector2 anchor && endpoint.DistanceSquaredTo(anchor) > guardRadiusSquared) ||
            field?.IntersectsCircle(endpoint, type.Footprint) == true)
            return FiringPointResult.ClearanceBlocked;
        point = units.OnTerrain(new Vector3(endpoint.X, units.Position[id].Y, endpoint.Y));
        return FiringPointResult.Accepted;
    }
}
