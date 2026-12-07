// Owns the opt-in autonomous instruction. The shared router owns waypoints and the simulation owns movement and combat.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    // The existing acquisition pass runs at 30 Hz on SIM60, so 15 cohorts give each ID a 2 Hz beat.
    private const int CoreAcquisitionPeriod = 15;
    private const float CoreDestinationDrift = 2f;
    private const float CoreArrival = 0.004f;

    private enum CoreRoute : byte { Waiting, Direct, Corners, ClearanceExit }

    private enum CoreRouteReason : byte { None, Initial, Target, Drift, Obstruction, Completion, Geometry }

    private struct CoreInstruction
    {
        internal Vector3 LastKnown;
        internal Vector2 Goal, Exit;
        internal float Stop;
        internal CoreRoute Route;
        internal bool HasDestination;
        internal CoreRouteReason Refresh;
    }

    private CoreInstruction[] coreInstructions;
    private UnitState coreUnits;
    private ObstacleNavigation coreRouter;
    private ObstacleField coreField;
    private float coreGap;
    private bool coreCircleCompatible;

    internal struct CoreCounts
    {
        internal long Visits, Decisions, TargetChanges, DeadMoves, RouteProbes, RouteRequests, Replacements, Reuses;
        internal long DirectUpdates, PendingReuses;
        internal CoreRouteActivity Initial, Target, Drift, Obstruction, Completion, Geometry;
        internal long TacticalTicks, NavigationTicks, PhysicalTicks, PhysicalSamples, ContactTicks;
    }

    internal struct CoreRouteActivity
    {
        internal long Probes, Installs;
    }

    private CoreCounts coreCounts;

    // =========================================================
    internal void PrepareCore(UnitState units, ObstacleNavigation router, ObstacleField field, float gap, float boundary)
    {
        if (coreUnits != units)
        {
            coreUnits = units;
            coreArchers = null;
            coreInstructions = new CoreInstruction[units.Position.Length];
            ref readonly var stats = ref units.Catalog[RuntimeUnitCatalog.Circle];
            coreCircleCompatible = stats.TargetsUnits && stats.Speed > 0f && !stats.Ranged && stats.MinimumFireRange == 0f && !stats.HasBeam &&
                !stats.Trample.Enabled && units.Catalog.IndependentPrimary(RuntimeUnitCatalog.Circle) == null;
        }
        PrepareCoreArchers(units, boundary);
        if (router != coreRouter || field != coreField || gap != coreGap)
        {
            for (int i = 0; i < units.Count; i++)
            {
                if (coreArchers != null)
                {
                    bool hasGoal = coreArchers[i].HasGoal;
                    coreArchers[i] = new CoreArcher { HasGoal = hasGoal };
                }
                ref var order = ref coreInstructions[i];
                if (!order.HasDestination && order.Route == CoreRoute.Waiting) continue;
                order.Route = CoreRoute.Waiting;
                order.Refresh = CoreRouteReason.Geometry;
            }
        }
        coreRouter = router;
        coreField = field;
        coreGap = gap;
    }

    internal void SuspendCore()
    {
        coreInstructions = null;
        coreArchers = null;
        coreUnits = null;
        coreRouter = null;
        coreField = null;
    }

    internal void ClearCoreInstruction(int id)
    {
        if (coreInstructions != null) coreInstructions[id] = default;
        if (coreArchers != null) coreArchers[id] = default;
    }

    internal static bool CoreDue(int id, int acquisitionTick) =>
        id % CoreAcquisitionPeriod == acquisitionTick % CoreAcquisitionPeriod;

    internal bool OwnsCoreDecision(UnitState units, int id) =>
        units.LiveOrders?.Kind(id) == null && units.OpeningOrders?.Active(id) != true &&
        units.TargetPriority(id) == 0 && !units.HasTagTargeting(id);

    internal bool CoreTypeSupported(byte type) => type == RuntimeUnitCatalog.Circle ? coreCircleCompatible :
        type == RuntimeUnitCatalog.Triangle && CoreArcherEnabled;

    private static bool CoreTargetEligible(UnitState units, int id, int target) =>
        (uint)target < (uint)units.Count && units.Faction[target] != units.Faction[id] &&
        units.IsCombatant(target) && !units.IsAirborne(target) && units.CanDetectGroundTarget(units.Position[id], target);

    // =========================================================
    internal void DecideCore(UnitState units, SpatialGrid grid, BenchmarkConfig config, int id, ObstacleField sight, ref int pursuitBudget, ref int firingBudget)
    {
        long start = collecting ? Stopwatch.GetTimestamp() : 0;
        long previousNavTicks = coreCounts.NavigationTicks;
        bool ranged = units.Type[id] == RuntimeUnitCatalog.Triangle;
        if (collecting)
        {
            if (ranged) coreArcherCounts.Decisions++;
            else coreCounts.Decisions++;
        }
        // Candidate and incumbent use the same per-decision alternative allowance.
        int remainingFiring = firingBudget, alternatives = CoreAlternativesPerDecision;
        ref var order = ref coreInstructions[id];
        ref readonly var type = ref units.Catalog[units.Type[id]];
        bool hadDestination = order.HasDestination;
        int previous = units.Target[id];
        int target = CoreTargetEligible(units, id, previous) ? previous : -1;
        if (target >= 0)
        {
            order.LastKnown = units.Position[target];
            order.HasDestination = true;
        }
        else if (previous >= 0 && (previous >= units.Count || units.Health[previous] > 0f))
            units.Target[id] = -1;

        float localRadius = grid.DetectionRadius(units, id,
            ranged ? units.RangedReach(id, type) : Mathf.Max(config.CellSize * 2f, type.MeleeDetectionReach + units.MaxFootprint),
            coreGap + CombatSystem.MeleeContactTolerance);
        var position = units.Position[id];
        float targetDistance = target >= 0 ? position.DistanceSquaredTo(units.Position[target]) : float.PositiveInfinity;
        int candidate = grid.FindEnemy(units, id, localRadius, config.QueryCandidateLimit, CruiseTick);
        ObstacleNavigation.AttackProbe attack = ranged ? default : coreRouter?.ConnectivityAttack(units, id) ?? default;
        if (!CoreTargetEligible(units, id, candidate) && targetDistance > localRadius * localRadius &&
            pursuitBudget > 0)
        {
            pursuitBudget--;
            candidate = grid.FindPursuitEnemy(units, id, target, target >= 0 ? PursuitReason.LiveRefresh : PursuitReason.ScheduledAcquisition,
                previous, localRadius, true, attack, out _);
        }

        // At most one alternative from the same spatial tree when the nearest is conclusively unusable.
        bool replaceUnusable = false;
        if (ranged)
        {
            ref var archer = ref coreArchers[id];
            int investigating = archer.Investigation - 1;
            if (investigating != target && CoreTargetEligible(units, id, investigating) &&
                (archer.ReplacingUnusable || position.DistanceSquaredTo(units.Position[investigating]) < targetDistance))
            {
                candidate = investigating;
                replaceUnusable = archer.ReplacingUnusable;
            }
            archer.ReplacingUnusable = false;
        }
        bool adopted = false;
        bool candidatePending = false;
        if (candidate >= 0 && candidate != target &&
            (replaceUnusable || position.DistanceSquaredTo(units.Position[candidate]) < targetDistance))
        {
            var outcome = TryCandidate(candidate);
            adopted = outcome is RouteOutcome.Direct or RouteOutcome.Following;
            candidatePending = outcome == RouteOutcome.Pending;
            if (replaceUnusable && candidatePending) coreArchers[id].ReplacingUnusable = true;
            if (!adopted && pursuitBudget > 0 &&
                outcome is RouteOutcome.ExactGoalBlocked or RouteOutcome.SearchFailed or RouteOutcome.TerrainDisconnected or RouteOutcome.Inconclusive)
            {
                pursuitBudget--;
                candidate = grid.FindPursuitEnemy(units, id, -1, PursuitReason.ExtraReplacement,
                    previous, localRadius, true, attack, out _, excluded: candidate);
                if (candidate >= 0 && candidate != target && position.DistanceSquaredTo(units.Position[candidate]) < targetDistance)
                {
                    outcome = TryCandidate(candidate);
                    adopted = outcome is RouteOutcome.Direct or RouteOutcome.Following;
                    candidatePending = outcome == RouteOutcome.Pending;
                }
            }
        }

        if (!adopted && ranged)
        {
            bool exhausted = RetainCoreArcher(units, id, target, type, sight, config.ObstacleHeight,
                candidatePending, ref remainingFiring, ref alternatives);
            if (exhausted && pursuitBudget > 0)
            {
                pursuitBudget--;
                int replacement = grid.FindPursuitEnemy(units, id, -1, PursuitReason.ExtraReplacement,
                    previous, localRadius, true, default, out _, excluded: target);
                if (replacement >= 0 && replacement != target)
                    coreArchers[id].ReplacingUnusable = TryCandidate(replacement) == RouteOutcome.Pending;
            }
        }
        else if (!adopted && order.HasDestination)
        {
            var goal = ObstacleField.Xz(order.LastKnown);
            float stop = target >= 0 ? CoreMeleeStop(units, type, target) : 0f;
            // Target drift alone leaves a detour's corners intact. A lost target keeps
            // the old instruction until its final approach needs to reach the last known point.
            var reason = order.Refresh;
            if (reason == CoreRouteReason.None)
            {
                if (order.Route == CoreRoute.Waiting) reason = CoreRouteReason.Initial;
                else if (target >= 0 && order.Route == CoreRoute.Direct && CoreGoalDrifted(order.Goal, goal))
                    reason = CoreRouteReason.Drift;
            }
            if (reason == CoreRouteReason.None)
            {
                if (collecting) coreCounts.Reuses++;
            }
            else
            {
                var from = ObstacleField.Xz(position);
                if (target >= 0 && order.Route == CoreRoute.Direct &&
                    reason is CoreRouteReason.Completion or CoreRouteReason.Obstruction)
                {
                    float reach = stop + 0.02f + CombatSystem.MeleeContactTolerance;
                    if (from.DistanceSquaredTo(goal) <= stop * stop &&
                        position.DistanceSquaredTo(order.LastKnown) > reach * reach)
                        stop = 0f;
                }
                SetCoreRoute(id, units.Type[id], from, goal, stop, reason);
            }
        }

        firingBudget = remainingFiring;
        if (collecting)
        {
            if (previous != units.Target[id]) coreCounts.TargetChanges++;
            coreCounts.TacticalTicks += Stopwatch.GetTimestamp() - start - (coreCounts.NavigationTicks - previousNavTicks);
        }

        RouteOutcome TryCandidate(int candidateId)
        {
            if (!CoreTargetEligible(units, id, candidateId) || attack.Rejects(candidateId))
                return RouteOutcome.TerrainDisconnected;

            var destination = units.Position[candidateId];
            byte unitType = units.Type[id];
            ref readonly var stats = ref units.Catalog[unitType];
            var reason = hadDestination ? CoreRouteReason.Target : CoreRouteReason.Initial;
            var outcome = ranged
                ? PlanCoreArcher(units, id, candidateId, stats, sight, config.ObstacleHeight, reason,
                    ref remainingFiring, ref alternatives)
                : SetCoreRoute(id, unitType, ObstacleField.Xz(position), ObstacleField.Xz(destination),
                    CoreMeleeStop(units, stats, candidateId), reason);
            if (outcome is RouteOutcome.Direct or RouteOutcome.Following)
            {
                units.Target[id] = candidateId;
                coreInstructions[id].LastKnown = destination;
                coreInstructions[id].HasDestination = true;
            }
            return outcome;
        }
    }

    private float CoreMeleeStop(UnitState units, in UnitStats type, int target) =>
        Mathf.Max(0f, CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[target]].Footprint, coreGap) - 0.02f);

    private static bool CoreGoalDrifted(Vector2 goal, Vector2 destination) =>
        goal.DistanceSquaredTo(destination) > CoreDestinationDrift * CoreDestinationDrift;

    private RouteOutcome SetCoreRoute(int id, byte type, Vector2 start, Vector2 goal, float stop, CoreRouteReason reason)
    {
        long stamp = collecting ? Stopwatch.GetTimestamp() : 0;
        ref var order = ref coreInstructions[id];
        bool retainFollower = order.Route == CoreRoute.Corners &&
            (order.Refresh == CoreRouteReason.None ||
             (type == RuntimeUnitCatalog.Triangle && order.Refresh == CoreRouteReason.Drift));
        Vector2 exit = default;
        int requests = 0, pendingReuses = 0;
        bool reused = false;
        RouteOutcome outcome = coreRouter == null ? RouteOutcome.Direct :
            coreRouter.PlanCoreRoute(id, type, start, goal, stop, retainFollower,
                out exit, out requests, out pendingReuses, out reused);
        bool accepted = outcome is RouteOutcome.Direct or RouteOutcome.Following;
        if (accepted)
        {
            order.Goal = goal;
            order.Stop = stop;
            order.Route = outcome == RouteOutcome.Direct ? CoreRoute.Direct : CoreRoute.Corners;
            order.Refresh = CoreRouteReason.None;
            if (collecting)
            {
                if (reused) coreCounts.Reuses++;
                else coreCounts.Replacements++;
                if (outcome == RouteOutcome.Direct) coreCounts.DirectUpdates++;
            }
        }
        else if (outcome == RouteOutcome.ClearanceExit)
        {
            order.Route = CoreRoute.ClearanceExit;
            order.Exit = exit;
            order.Refresh = CoreRouteReason.None;
        }
        if (collecting)
        {
            coreCounts.RouteProbes++;
            coreCounts.RouteRequests += requests;
            if (type == RuntimeUnitCatalog.Triangle) coreArcherCounts.Queued += requests;
            coreCounts.PendingReuses += pendingReuses;
            RecordCoreRouteActivity(reason, accepted && !reused);
            coreCounts.NavigationTicks += Stopwatch.GetTimestamp() - stamp;
        }
        return outcome;
    }

    private void RecordCoreRouteActivity(CoreRouteReason reason, bool installed)
    {
        switch (reason)
        {
            case CoreRouteReason.Initial: Count(ref coreCounts.Initial, installed); break;
            case CoreRouteReason.Target: Count(ref coreCounts.Target, installed); break;
            case CoreRouteReason.Drift: Count(ref coreCounts.Drift, installed); break;
            case CoreRouteReason.Obstruction: Count(ref coreCounts.Obstruction, installed); break;
            case CoreRouteReason.Completion: Count(ref coreCounts.Completion, installed); break;
            case CoreRouteReason.Geometry: Count(ref coreCounts.Geometry, installed); break;
        }

        static void Count(ref CoreRouteActivity activity, bool installed)
        {
            activity.Probes++;
            if (installed) activity.Installs++;
        }
    }

    // =========================================================
    internal bool TryCoreMovement(UnitState units, int id, in UnitStats type, ObstacleField sight, float obstacleHeight,
        MeleeSteering melee, DeepMovementCapture.MoveSample measured, CorePhysicalSample sample, out Vector3 destination, out Vector3 offset,
        out float stop, out bool hasTarget, out bool corner)
    {
        ref var order = ref coreInstructions[id];
        var position = units.Position[id];
        var start = ObstacleField.Xz(position);
        int target = units.Target[id];
        if (target >= units.Count) units.Target[id] = target = -1;
        hasTarget = (uint)target < (uint)units.Count && units.IsCombatant(target) && !units.IsAirborne(target);
        destination = hasTarget ? units.Position[target] : order.LastKnown;
        offset = destination - position;
        stop = order.Stop;
        corner = false;
        measured.Mark(DeepMovementCapture.Phase.Range);
        if (hasTarget && type.Ranged && CoreArcherCanShoot(units, id, target, type, position, sight, obstacleHeight))
        {
            if (collecting) coreArcherCounts.Holds++;
            measured.Hold();
            sample.EndContact();
            return false;
        }
        if (hasTarget && !type.Ranged)
        {
            float reach = CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[target]].Footprint, coreGap);
            float distanceSquared = offset.LengthSquared();
            float holdRange = reach + CombatSystem.MeleeContactTolerance;
            bool blocked = false;
            if (distanceSquared <= holdRange * holdRange)
            {
                using var contact = DeepMovementCapture.Current?.Attribute(DeepMovementCapture.Caller.WeaponVisibility) ?? default;
                blocked = !units.CanDetectGroundTarget(position, target) ||
                    (sight != null && type.DirectFire(units.Catalog.Projectiles) &&
                    (units.BlockedSight?.Blocks(units, id, target, sight) ?? sight.BlocksSight(position, destination)));
            }
            bool holding = melee?.Hold(id, target, distanceSquared, reach, blocked) == true;
            if (holding || (!blocked && distanceSquared <= reach * reach))
            {
                measured.Hold();
                sample.EndContact();
                return false;
            }
        }
        sample.EndContact();

        Vector2 next = order.Goal;
        switch (order.Route)
        {
            case CoreRoute.Corners:
                if (coreRouter.TryCoreCorner(id, start, out next))
                {
                    stop = 0f;
                    corner = true;
                    break;
                }
                // Keep using the validated final segment while the next decision checks
                // whether it still serves the last known destination.
                if (!type.Ranged && order.Refresh == CoreRouteReason.None &&
                    CoreGoalDrifted(order.Goal, ObstacleField.Xz(order.LastKnown)))
                    order.Refresh = CoreRouteReason.Completion;
                order.Route = CoreRoute.Direct;
                next = order.Goal;
                break;
            case CoreRoute.ClearanceExit:
                next = order.Exit;
                stop = 0f;
                corner = true;
                break;
            case CoreRoute.Waiting:
                return false;
        }

        float arrival = stop + CoreArrival;
        if (start.DistanceSquaredTo(next) <= arrival * arrival)
        {
            bool needsApproach = type.Ranged ? hasTarget : hasTarget
                ? (destination - position).LengthSquared() > stop * stop
                : start.DistanceSquaredTo(ObstacleField.Xz(order.LastKnown)) > CoreArrival * CoreArrival;
            if (order.Refresh == CoreRouteReason.None && (corner || needsApproach))
                order.Refresh = CoreRouteReason.Completion;
            return false;
        }
        offset = new Vector3(next.X - start.X, 0f, next.Y - start.Y);
        measured.Route(corner ? RouteOutcome.Following : RouteOutcome.Direct);
        return true;
    }

    internal void ObstructCoreInstruction(int id) => coreInstructions[id].Refresh = CoreRouteReason.Obstruction;

    internal void DisplaceCoreUnit(int id)
    {
        coreInstructions[id].Route = CoreRoute.Waiting;
        coreInstructions[id].Refresh = CoreRouteReason.Obstruction;
    }

    // =========================================================
    internal CorePhysicalSample MeasureCorePhysical(int id, byte type, int samplePhase)
    {
        if (!collecting) return default;
        if (type == RuntimeUnitCatalog.Triangle) coreArcherCounts.Visits++;
        else coreCounts.Visits++;
        return (id & (MovementProfile.SampleStride - 1)) == samplePhase ? new CorePhysicalSample(this) : default;
    }

    internal void RecordCoreDeadMovement(UnitState units, int target)
    {
        if (collecting && (uint)target < (uint)units.Count && units.Health[target] <= 0f)
            coreCounts.DeadMoves++;
    }

    internal readonly struct CorePhysicalSample : IDisposable
    {
        private readonly MovementExperiments owner;
        private readonly long start;

        internal CorePhysicalSample(MovementExperiments owner)
        {
            this.owner = owner;
            start = Stopwatch.GetTimestamp();
        }

        internal void EndContact()
        {
            if (owner != null) owner.coreCounts.ContactTicks += Stopwatch.GetTimestamp() - start;
        }

        public void Dispose()
        {
            if (owner == null) return;
            owner.coreCounts.PhysicalTicks += Stopwatch.GetTimestamp() - start;
            owner.coreCounts.PhysicalSamples++;
        }
    }

    private static string DescribeCore(Snapshot start, Snapshot end, long steps)
    {
        if (!start.Active.Core && !end.Active.Core && start.Core.Visits == end.Core.Visits) return "";
        var a = start.Core;
        var b = end.Core;
        long circleVisits = b.Visits - a.Visits, decisions = b.Decisions - a.Decisions;
        long visits = circleVisits + end.Archer.Visits - start.Archer.Visits;
        double ticks = Math.Max(1, steps);
        double samples = b.PhysicalSamples - a.PhysicalSamples;
        double contact = samples > 0 ? Ms(b.ContactTicks - a.ContactTicks) * visits / samples / ticks : 0d;
        double physical = samples > 0 ? Ms(b.PhysicalTicks - a.PhysicalTicks) * visits / samples / ticks : 0d;
        return $"\nCORE1 · mean enrolled Circle Infantry {circleVisits / ticks:N1} · decisions {decisions:N0} ({decisions * 60d / Math.Max(1, circleVisits):F2} per enrolled unit-second)\n" +
            $"  Target changes {b.TargetChanges - a.TargetChanges:N0} · physical steps toward dead targets {b.DeadMoves - a.DeadMoves:N0}\n" +
            $"  Navigation probes {b.RouteProbes - a.RouteProbes:N0} · queued requests {b.RouteRequests - a.RouteRequests:N0} · installed routes {b.Replacements - a.Replacements:N0} · direct updates {b.DirectUpdates - a.DirectUpdates:N0} · retained at decision {b.Reuses - a.Reuses:N0} · pending requests reused {b.PendingReuses - a.PendingReuses:N0}\n" +
            $"  Route probes / installs by reason · initial {Activity(a.Initial, b.Initial)} · target switch {Activity(a.Target, b.Target)} · drift {Activity(a.Drift, b.Drift)} · obstruction {Activity(a.Obstruction, b.Obstruction)} · completion {Activity(a.Completion, b.Completion)} · geometry or settings {Activity(a.Geometry, b.Geometry)}\n" +
            $"  Tactical {Ms(b.TacticalTicks - a.TacticalTicks) / ticks:F3} · navigation {Ms(b.NavigationTicks - a.NavigationTicks) / ticks:F3} · physical {physical:F3} including contact {contact:F3} sampled estimates ({samples:N0} samples) ms/tick\n" +
            "  See shared queued navigation, combat, separation, total simulation CPU and cadence above." + DescribeCoreArchers(start, end, ticks);

        static string Activity(CoreRouteActivity before, CoreRouteActivity after) =>
            $"{after.Probes - before.Probes:N0} / {after.Installs - before.Installs:N0}";
    }
}
