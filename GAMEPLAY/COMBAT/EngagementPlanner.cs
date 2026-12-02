// Schedules weapon-aware approach decisions and retains battle-local movement intentions.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal enum EngagementIntent : byte { Deferred, Hold, Pursue, FiringPoint }
internal enum FiringPointResult : byte { Accepted, WithinStandoff, OutsideBounds, ClearanceBlocked, WeaponInvalid }

internal sealed class EngagementPlanner
{
    private const int DecisionsPerTick = 128;
    private const float ContextMovementSquared = .75f * .75f;
    private const float ArrivalSquared = .04f * .04f;
    private struct Decision
    {
        public Vector3 Origin, Enemy, Goal;
        public int Target, Tick, Geometry;
        public float Reach;
        public byte Type, Weapon;
        public EngagementIntent Intent;
    }

    private readonly Decision[] decisions;
    private readonly long[] candidateResults;
    private readonly bool schedule, cache, stagger, diagnostics;
    private readonly int period, groups, negativeRetry;
    private ObstacleField movement, sight;
    private TerrainHeightField terrain;
    private int tick, geometry, remaining;
    private double seconds;
    private long decisionsMade, reuse, invalidations, deferred, firingPoints, visibilityChecks, terrainChecks, fastPathHits, cpuTicks;

    private EngagementPlanner(SimulationSettings settings, int capacity, float step)
    {
        schedule = settings.EnableEngagementDecisionScheduling;
        cache = settings.EnableFiringPositionCaching;
        stagger = settings.EnableStaggeredEngagementDecisions;
        diagnostics = settings.EnableEngagementDiagnostics;
        candidateResults = diagnostics ? new long[Enum.GetValues<FiringPointResult>().Length] : null;
        decisions = cache ? new Decision[capacity] : null;
        groups = Math.Max(1, (capacity + DecisionsPerTick - 1) / DecisionsPerTick);
        negativeRetry = Mathf.CeilToInt(.25f / Mathf.Max(.0001f, step));
        period = Math.Max(groups, Mathf.RoundToInt(1f / (Mathf.Max(.0001f, step) * settings.EffectiveEngagementDecisionFrequency)));
    }

    internal static EngagementPlanner Create(SimulationSettings settings, int capacity, float step) =>
        settings.EnableAutonomousEngagement && settings.EnableWeaponAwareApproaches
            ? new EngagementPlanner(settings, capacity, step) : null;

    internal void BeginStep(float delta, ObstacleField movementField, ObstacleField sightField, TerrainHeightField height)
    {
        tick++;
        remaining = DecisionsPerTick;
        if (diagnostics) seconds += delta;
        if (movement == movementField && sight == sightField && terrain == height) return;
        movement = movementField;
        sight = sightField;
        terrain = height;
        geometry++;
    }

    internal void Invalidate(int id)
    {
        if (decisions == null || decisions[id].Intent == EngagementIntent.Deferred) return;
        decisions[id] = default;
        if (diagnostics) invalidations++;
    }

    // Cached negative results retain ordinary pursuit until the next decision or invalidation.
    internal bool TryBegin(UnitState units, int id, int target, float reach, bool inRange,
        out EngagementIntent intent, out Vector3 goal, out long started)
    {
        started = 0;
        intent = EngagementIntent.Deferred;
        goal = default;
        if (cache)
        {
            ref Decision prior = ref decisions[id];
            if (prior.Intent != EngagementIntent.Deferred)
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
                        Invalidate(id);
                        intent = EngagementIntent.Deferred;
                    }
                    else if (tick - prior.Tick < (intent == EngagementIntent.FiringPoint ? period * 4 : Math.Max(period, negativeRetry)))
                    {
                        if (diagnostics) reuse++;
                        return false;
                    }
                }
            }
        }

        int phase = tick % period;
        bool due = schedule
            ? (stagger ? id % period == phase : phase < groups && id % groups == phase)
            : id % groups == tick % groups;
        if (!due || remaining == 0)
        {
            if (diagnostics)
            {
                deferred++;
                if (intent != EngagementIntent.Deferred) reuse++;
            }
            return false;
        }
        remaining--;
        if (diagnostics)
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
        if (diagnostics) cpuTicks += Stopwatch.GetTimestamp() - started;
    }

    internal FiringPointResult CountCandidate(FiringPointResult result)
    {
        if (diagnostics)
        {
            firingPoints++;
            candidateResults[(int)result]++;
        }
        return result;
    }
    internal void CountVisibility() { if (diagnostics) visibilityChecks++; }
    internal void CountTerrain() { if (diagnostics) terrainChecks++; }
    internal void CountFastPath() { if (diagnostics) fastPathHits++; }

    internal string Describe() => !diagnostics ? "" :
        $"Engagement decisions / sim second {decisionsMade / Math.Max(.001, seconds):F1} · decisions {decisionsMade:N0} · deferred {deferred:N0}\n" +
        $"Firing-point calculations {firingPoints:N0} · visibility planning checks {visibilityChecks:N0} · terrain checks {terrainChecks:N0} · fast-path hits {fastPathHits:N0} · cache reuse {reuse:N0} · invalidations {invalidations:N0} · planning CPU {cpuTicks * 1000.0 / Stopwatch.Frequency:F2} ms\n" +
        "Firing-point results · " + string.Join(" · ", Array.ConvertAll(Enum.GetValues<FiringPointResult>(),
            result => $"{result} {candidateResults[(int)result]:N0}"));

    internal bool HasFiringPoint(int id) => decisions != null && decisions[id].Intent == EngagementIntent.FiringPoint;

    // =========================================================
    internal EngagementIntent StraightApproach(UnitState units, int id, int target, in UnitStats type,
        ObstacleField field, ObstacleField attackSight, float standOff, float obstacleHeight, bool clearCurrentShot,
        bool trouble, out Vector3 goal)
    {
        goal = default;
        bool predictCurrent = clearCurrentShot && units.EngagementCurrentShotPrediction;
        if (clearCurrentShot && !predictCurrent) return EngagementIntent.Hold;
        if (!trouble && !predictCurrent && !HasFiringPoint(id)) return EngagementIntent.Deferred;
        if (!TryBegin(units, id, target, standOff, clearCurrentShot, out var intent, out goal, out long started))
            return intent;

        if (predictCurrent && ProjectileSystem.CanFireFrom(units, id, target, type,
                units.Position[id], attackSight, obstacleHeight)) intent = EngagementIntent.Hold;
        else if (trouble || predictCurrent)
        {
            var result = TryStraightEndpoint(units.Position[id], units.Position[target], type.MinimumFireRange,
                standOff, out var endpoint)
                ? ValidateFiringPoint(units, id, target, type, field, attackSight, endpoint, obstacleHeight, out goal)
                : CountCandidate(FiringPointResult.WithinStandoff);
            intent = result == FiringPointResult.Accepted ? EngagementIntent.FiringPoint : EngagementIntent.Pursue;
        }
        else intent = EngagementIntent.Pursue;

        Complete(units, id, target, standOff, intent, goal, started);
        return intent;
    }

    private static bool TryStraightEndpoint(Vector3 from, Vector3 enemy, float minimumRange,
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
        ObstacleField field, ObstacleField attackSight, Vector2 endpoint, float obstacleHeight, out Vector3 point)
    {
        point = default;
        if (!ObstacleNavigation.InsideBoundary(field, endpoint, type.Footprint))
            return CountCandidate(FiringPointResult.OutsideBounds);
        if (field.IntersectsCircle(endpoint, type.Footprint))
            return CountCandidate(FiringPointResult.ClearanceBlocked);
        point = units.OnTerrain(new Vector3(endpoint.X, units.Position[id].Y, endpoint.Y));
        return CountCandidate(ProjectileSystem.CanFireFrom(units, id, target, type, point, attackSight, obstacleHeight)
            ? FiringPointResult.Accepted : FiringPointResult.WeaponInvalid);
    }
}
