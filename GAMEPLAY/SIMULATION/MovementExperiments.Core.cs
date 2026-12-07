// Owns the opt-in autonomous instruction. The shared router owns waypoints and the simulation owns movement and combat.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    // The existing acquisition pass runs at 30 Hz on SIM60, so 15 cohorts give each ID a 2 Hz beat.
    private const int CoreAcquisitionPeriod = 15;
    private const float CoreDestinationDrift = 0.35f;
    private const float CoreArrival = 0.004f;

    private enum CoreRoute : byte { Waiting, Direct, Corners, ClearanceExit }

    private struct CoreInstruction
    {
        internal Vector3 LastKnown;
        internal Vector2 Goal, Exit;
        internal float Stop;
        internal CoreRoute Route;
        internal bool HasDestination, NeedsRoute;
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
        internal long TacticalTicks, NavigationTicks, PhysicalTicks, PhysicalSamples, ContactTicks;
    }

    private CoreCounts coreCounts;

    // =========================================================
    internal void PrepareCore(UnitState units, ObstacleNavigation router, ObstacleField field, float gap)
    {
        if (coreUnits != units)
        {
            coreUnits = units;
            coreInstructions = new CoreInstruction[units.Position.Length];
            ref readonly var stats = ref units.Catalog[RuntimeUnitCatalog.Circle];
            coreCircleCompatible = stats.TargetsUnits && stats.Speed > 0f && !stats.Ranged && stats.MinimumFireRange == 0f && !stats.HasBeam &&
                !stats.Trample.Enabled && units.Catalog.IndependentPrimary(RuntimeUnitCatalog.Circle) == null;
        }
        if (router != coreRouter || field != coreField || gap != coreGap)
        {
            for (int i = 0; i < units.Count; i++)
            {
                coreInstructions[i].Route = CoreRoute.Waiting;
                coreInstructions[i].NeedsRoute = true;
            }
        }
        coreRouter = router;
        coreField = field;
        coreGap = gap;
    }

    internal void SuspendCore()
    {
        coreInstructions = null;
        coreUnits = null;
        coreRouter = null;
        coreField = null;
    }

    internal void ClearCoreInstruction(int id)
    {
        if (coreInstructions != null) coreInstructions[id] = default;
    }

    internal static bool CoreDue(int id, int acquisitionTick) =>
        id % CoreAcquisitionPeriod == acquisitionTick % CoreAcquisitionPeriod;

    internal bool OwnsCoreDecision(UnitState units, int id) =>
        coreCircleCompatible && units.LiveOrders?.Kind(id) == null && units.OpeningOrders?.Active(id) != true &&
        units.TargetPriority(id) == 0 && !units.HasTagTargeting(id);

    private static bool CoreTargetEligible(UnitState units, int id, int target) =>
        (uint)target < (uint)units.Count && units.Faction[target] != units.Faction[id] &&
        units.IsCombatant(target) && !units.IsAirborne(target) && units.CanDetectGroundTarget(units.Position[id], target);

    // =========================================================
    internal void DecideCore(UnitState units, SpatialGrid grid, BenchmarkConfig config, int id, ref int pursuitBudget)
    {
        long start = collecting ? Stopwatch.GetTimestamp() : 0;
        long previousNavTicks = coreCounts.NavigationTicks;
        if (collecting) coreCounts.Decisions++;
        ref var order = ref coreInstructions[id];
        ref readonly var type = ref units.Catalog[units.Type[id]];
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
            Mathf.Max(config.CellSize * 2f, type.MeleeDetectionReach + units.MaxFootprint),
            coreGap + CombatSystem.MeleeContactTolerance);
        var position = units.Position[id];
        float targetDistance = target >= 0 ? position.DistanceSquaredTo(units.Position[target]) : float.PositiveInfinity;
        int candidate = grid.FindEnemy(units, id, localRadius, config.QueryCandidateLimit, CruiseTick);
        var attack = coreRouter?.ConnectivityAttack(units, id) ?? default;
        if (!CoreTargetEligible(units, id, candidate) && targetDistance > localRadius * localRadius &&
            pursuitBudget > 0)
        {
            pursuitBudget--;
            candidate = grid.FindPursuitEnemy(units, id, target, target >= 0 ? PursuitReason.LiveRefresh : PursuitReason.ScheduledAcquisition,
                previous, localRadius, true, attack, out _);
        }

        // At most one alternative from the same spatial tree when the nearest is conclusively unusable.
        bool adopted = false;
        if (candidate >= 0 && candidate != target && position.DistanceSquaredTo(units.Position[candidate]) < targetDistance)
        {
            var outcome = TryCandidate(candidate);
            adopted = outcome is RouteOutcome.Direct or RouteOutcome.Following;
            if (!adopted && pursuitBudget > 0 &&
                outcome is RouteOutcome.ExactGoalBlocked or RouteOutcome.SearchFailed or RouteOutcome.TerrainDisconnected or RouteOutcome.Inconclusive)
            {
                pursuitBudget--;
                candidate = grid.FindPursuitEnemy(units, id, -1, PursuitReason.ExtraReplacement,
                    previous, localRadius, true, attack, out _, excluded: candidate);
                if (candidate >= 0 && candidate != target && position.DistanceSquaredTo(units.Position[candidate]) < targetDistance)
                    adopted = TryCandidate(candidate) is RouteOutcome.Direct or RouteOutcome.Following;
            }
        }

        if (!adopted && order.HasDestination)
        {
            var goal = ObstacleField.Xz(order.LastKnown);
            float stop = target >= 0 ? CoreMeleeStop(units, type, target) : 0f;
            // A lost target leaves its current route intact. Extend to its last known point at the end.
            bool goalMoved = target >= 0 && order.Goal.DistanceSquaredTo(goal) > CoreDestinationDrift * CoreDestinationDrift;
            if (target >= 0 && order.NeedsRoute && order.Route == CoreRoute.Direct)
            {
                float reach = stop + 0.02f + CombatSystem.MeleeContactTolerance;
                if (ObstacleField.Xz(position).DistanceSquaredTo(goal) <= stop * stop &&
                    position.DistanceSquaredTo(order.LastKnown) > reach * reach)
                    stop = 0f;
            }
            if (order.Route == CoreRoute.Waiting || order.NeedsRoute || goalMoved)
                SetCoreRoute(id, ObstacleField.Xz(position), goal, stop,
                    retainFollower: order.Route == CoreRoute.Corners && !order.NeedsRoute);
            else if (collecting) coreCounts.Reuses++;
        }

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
            var outcome = SetCoreRoute(id, ObstacleField.Xz(position), ObstacleField.Xz(destination),
                CoreMeleeStop(units, units.Catalog[units.Type[id]], candidateId));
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

    private RouteOutcome SetCoreRoute(int id, Vector2 start, Vector2 goal, float stop, bool retainFollower = false)
    {
        long stamp = collecting ? Stopwatch.GetTimestamp() : 0;
        Vector2 exit = default;
        int requests = 0;
        bool reused = false;
        RouteOutcome outcome = coreRouter == null ? RouteOutcome.Direct :
            coreRouter.PlanCoreRoute(id, RuntimeUnitCatalog.Circle, start, goal, stop, retainFollower, out exit, out requests, out reused);
        ref var order = ref coreInstructions[id];
        if (outcome is RouteOutcome.Direct or RouteOutcome.Following)
        {
            order.Goal = goal;
            order.Stop = stop;
            order.Route = outcome == RouteOutcome.Direct ? CoreRoute.Direct : CoreRoute.Corners;
            order.NeedsRoute = false;
            if (collecting)
            {
                if (reused) coreCounts.Reuses++;
                else coreCounts.Replacements++;
            }
        }
        else if (outcome == RouteOutcome.ClearanceExit)
        {
            order.Route = CoreRoute.ClearanceExit;
            order.Exit = exit;
            order.NeedsRoute = false;
        }
        if (collecting)
        {
            coreCounts.RouteProbes++;
            coreCounts.RouteRequests += requests;
            coreCounts.NavigationTicks += Stopwatch.GetTimestamp() - stamp;
        }
        return outcome;
    }

    // =========================================================
    internal bool TryCoreMovement(UnitState units, int id, in UnitStats type, ObstacleField sight,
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
        if (hasTarget)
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
                // The router validated the final approach when it attached this route.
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
            var lastKnown = ObstacleField.Xz(order.LastKnown);
            if (corner || (hasTarget ? (destination - position).LengthSquared() > stop * stop
                    : start.DistanceSquaredTo(lastKnown) > CoreArrival * CoreArrival))
                order.NeedsRoute = true;
            return false;
        }
        offset = new Vector3(next.X - start.X, 0f, next.Y - start.Y);
        measured.Route(corner ? RouteOutcome.Following : RouteOutcome.Direct);
        return true;
    }

    internal void ObstructCoreInstruction(int id) => coreInstructions[id].NeedsRoute = true;

    internal void DisplaceCoreUnit(int id)
    {
        coreInstructions[id].Route = CoreRoute.Waiting;
        coreInstructions[id].NeedsRoute = true;
    }

    // =========================================================
    internal CorePhysicalSample MeasureCorePhysical(int id, int samplePhase)
    {
        if (!collecting) return default;
        coreCounts.Visits++;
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
        long visits = b.Visits - a.Visits, decisions = b.Decisions - a.Decisions;
        double ticks = Math.Max(1, steps);
        double samples = b.PhysicalSamples - a.PhysicalSamples;
        double contact = samples > 0 ? Ms(b.ContactTicks - a.ContactTicks) * visits / samples / ticks : 0d;
        double physical = samples > 0 ? Ms(b.PhysicalTicks - a.PhysicalTicks) * visits / samples / ticks : 0d;
        return $"\nCORE1 · mean enrolled Circle Infantry {visits / ticks:N1} · decisions {decisions:N0} ({decisions * 60d / Math.Max(1, visits):F2} per enrolled unit-second)\n" +
            $"  Target changes {b.TargetChanges - a.TargetChanges:N0} · physical steps toward dead targets {b.DeadMoves - a.DeadMoves:N0}\n" +
            $"  Navigation probes {b.RouteProbes - a.RouteProbes:N0} · queued requests {b.RouteRequests - a.RouteRequests:N0} · installed routes {b.Replacements - a.Replacements:N0} · retained at decision {b.Reuses - a.Reuses:N0}\n" +
            $"  Tactical {Ms(b.TacticalTicks - a.TacticalTicks) / ticks:F3} · navigation {Ms(b.NavigationTicks - a.NavigationTicks) / ticks:F3} · physical {physical:F3} including contact {contact:F3} sampled estimates ({samples:N0} samples) ms/tick\n" +
            "  See shared combat, separation, simulation and cadence totals above.";
    }
}
