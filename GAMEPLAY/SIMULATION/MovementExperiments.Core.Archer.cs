// Supplies firing objectives for Triangle Archers using CORE's shared target and route ownership.
using System;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    internal const int CoreFiringBudget = 512;
    private const int CoreAlternativesPerDecision = 3;
    private const int ArcherRetryTicks = CoreAcquisitionPeriod * 8;

    private struct CoreArcher
    {
        internal int Investigation, Next, RetryAt;
        internal Vector2 PendingPoint;
        internal Vector3 ValidatedEnemy;
        internal bool Pending, HasGoal, ReplacingUnusable;
    }

    internal struct CoreArcherCounts
    {
        internal long Visits, Decisions, Holds, Calculations, Alternatives, Clearance, Weapon, Route, Retained, Queued, Pending, Deferred;
    }

    private CoreArcher[] coreArchers;
    private CoreArcherCounts coreArcherCounts;
    private float coreArcherBoundary;

    internal bool CoreArcherEnabled => coreArchers != null;

    private void PrepareCoreArchers(UnitState units, float boundary)
    {
        coreArcherBoundary = boundary;
        if (!Active.CoreArcher)
        {
            if (coreArchers != null)
            {
                for (int i = 0; i < units.Count; i++)
                    if (units.Type[i] == RuntimeUnitCatalog.Triangle) coreInstructions[i] = default;
                coreArchers = null;
            }
            return;
        }
        if (coreArchers != null) return;

        const byte archer = RuntimeUnitCatalog.Triangle;
        ref readonly var stats = ref units.Catalog[archer];
        if (stats.TargetsUnits && stats.Ranged && stats.Speed > 0f && stats.MinimumFireRange == 0f &&
            !stats.HasBeam && !stats.Trample.Enabled && !stats.Outline.IsChevron &&
            units.Catalog.IndependentPrimary(archer) == null && units.Catalog.PrimaryRockets(archer).Length == 0 &&
            units.Catalog.IndependentRockets(archer).Length == 0 &&
            (uint)stats.ProjectileType < (uint)units.Catalog.Projectiles.Count &&
            stats.DirectFire(units.Catalog.Projectiles))
            coreArchers = new CoreArcher[units.Position.Length];
    }

    private static bool CoreArcherCanShoot(UnitState units, int id, int target, in UnitStats type,
        Vector3 point, ObstacleField sight, float obstacleHeight) =>
        ProjectileSystem.CanPlanShotAt(units, id, target, type, point, units.Position[target] - point) &&
        ProjectileSystem.CanFireFrom(units, id, target, type, point, sight, obstacleHeight, eligibilityChecked: true);

    private bool RetainCoreArcher(UnitState units, int id, int target, in UnitStats type, ObstacleField sight,
        float obstacleHeight, bool contenderPending, ref int budget, ref int alternatives)
    {
        ref var order = ref coreInstructions[id];
        ref var archer = ref coreArchers[id];
        Vector3 origin = units.Position[id];
        Vector2 from = ObstacleField.Xz(origin);
        if (order.Route == CoreRoute.ClearanceExit && order.Refresh == CoreRouteReason.None) return false;

        if (target < 0)
        {
            if (archer.HasGoal && order.Route == CoreRoute.Waiting)
                SetCoreRoute(id, RuntimeUnitCatalog.Triangle, from, order.Goal, 0f, order.Refresh);
            else if (!archer.HasGoal && (order.Route == CoreRoute.Waiting || order.Refresh != CoreRouteReason.None) &&
                budget > 0 && units.Forest?.TryDenseExit(origin, out var exit) == true)
            {
                budget--;
                SetCoreRoute(id, RuntimeUnitCatalog.Triangle, from, ObstacleField.Xz(exit), 0f, CoreRouteReason.Initial);
            }
            return false;
        }

        var reason = order.Refresh;
        if (archer.HasGoal && order.Route != CoreRoute.Waiting && reason == CoreRouteReason.None)
        {
            var enemy = units.Position[target];
            if ((enemy - archer.ValidatedEnemy).LengthSquared() <= CoreDestinationDrift * CoreDestinationDrift || budget == 0)
            {
                if (collecting) coreArcherCounts.Retained++;
                return false;
            }

            Vector3 point = units.OnTerrain(new Vector3(order.Goal.X, origin.Y, order.Goal.Y));
            budget--;
            if (CoreArcherCanShoot(units, id, target, type, point, sight, obstacleHeight))
            {
                archer.ValidatedEnemy = enemy;
                if (collecting) coreArcherCounts.Retained++;
                return false;
            }
            order.Refresh = reason = CoreRouteReason.Drift;
        }

        return !contenderPending && PlanCoreArcher(units, id, target, type, sight, obstacleHeight,
            reason == CoreRouteReason.None ? CoreRouteReason.Initial : reason, ref budget, ref alternatives) == RouteOutcome.SearchFailed;
    }

    private RouteOutcome PlanCoreArcher(UnitState units, int id, int target, in UnitStats type, ObstacleField sight,
        float obstacleHeight, CoreRouteReason reason, ref int budget, ref int alternatives)
    {
        ref var order = ref coreInstructions[id];
        ref var archer = ref coreArchers[id];
        Vector3 origin = units.Position[id], enemy = units.Position[target];
        Vector2 from = ObstacleField.Xz(origin);
        if (budget == 0) return DeferCoreArcher();
        if (ProjectileSystem.CanPlanShotAt(units, id, target, type, origin, enemy - origin))
        {
            budget--;
            if (ProjectileSystem.CanFireFrom(units, id, target, type, origin, sight, obstacleHeight, eligibilityChecked: true))
            {
                if (units.Target[id] != target || !archer.HasGoal)
                {
                    order.Goal = from;
                    order.Stop = 0f;
                    order.Route = CoreRoute.Direct;
                    archer.HasGoal = true;
                    archer.ValidatedEnemy = enemy;
                }
                order.Refresh = CoreRouteReason.None;
                archer.Investigation = 0;
                return RouteOutcome.Direct;
            }
        }

        if (archer.Investigation != target + 1 || (archer.RetryAt != 0 && CruiseTick >= archer.RetryAt))
        {
            archer.Investigation = target + 1;
            archer.Next = archer.RetryAt = 0;
            archer.Pending = false;
        }
        if (archer.RetryAt != 0) return RouteOutcome.SearchFailed;

        float reach = units.RangedReach(id, type);
        float standOff = reach - Mathf.Min(.25f, reach * .15f);
        var field = coreRouter?.PreparedMovementField(RuntimeUnitCatalog.Triangle) ?? coreField?.ForUnit(type);
        while (archer.Next <= EngagementPlanner.AlternativeFiringPointCount)
        {
            if (budget == 0) return DeferCoreArcher();
            if (archer.Next > 0)
            {
                if (alternatives == 0) return DeferCoreArcher();
                alternatives--;
                if (collecting) coreArcherCounts.Alternatives++;
            }
            Vector2 point;
            if (archer.Pending)
                point = archer.PendingPoint;
            else if (archer.Next == 0)
            {
                if (!EngagementPlanner.TryStraightEndpoint(origin, enemy, type.MinimumFireRange, standOff, out point))
                {
                    archer.Next++;
                    continue;
                }
            }
            else
            {
                int index = archer.Next - 1;
                var outward = (from - ObstacleField.Xz(enemy)).Normalized();
                if (outward == Vector2.Zero) outward = Vector2.Down;
                float dy = enemy.Y - origin.Y;
                float far = Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, standOff * standOff - dy * dy)), standOff * .65f);
                point = EngagementPlanner.AlternativeFiringPoint(enemy, outward, far, Mathf.Max(.05f, far * .6f), index);
            }

            budget--;
            if (collecting) coreArcherCounts.Calculations++;
            var placement = EngagementPlanner.GroundFiringPoint(units, id, type, field, coreArcherBoundary, point, out var grounded);
            if (placement != FiringPointResult.Accepted)
            {
                if (collecting) coreArcherCounts.Clearance++;
            }
            else if (!CoreArcherCanShoot(units, id, target, type, grounded, sight, obstacleHeight))
            {
                if (collecting) coreArcherCounts.Weapon++;
            }
            else if (coreRouter?.CoreFiringPointDisconnected(RuntimeUnitCatalog.Triangle, from, point) != true)
            {
                var outcome = SetCoreRoute(id, RuntimeUnitCatalog.Triangle, from, point, 0f, reason);
                if (outcome is RouteOutcome.Direct or RouteOutcome.Following)
                {
                    archer.HasGoal = true;
                    archer.ValidatedEnemy = enemy;
                    archer.Investigation = 0;
                    return outcome;
                }
                if (outcome is RouteOutcome.Pending or RouteOutcome.QueueFull)
                {
                    archer.Pending = true;
                    archer.PendingPoint = point;
                    if (collecting) coreArcherCounts.Pending++;
                    return RouteOutcome.Pending;
                }
                // The point can be revisited after this bounded sweep. Inconclusive
                // results and cooldowns do not establish that the enemy is unreachable.
                if (outcome is RouteOutcome.Inconclusive or RouteOutcome.Cooldown)
                {
                    archer.Pending = false;
                    archer.Next++;
                    return DeferCoreArcher();
                }
                if (outcome == RouteOutcome.ClearanceExit) return DeferCoreArcher();
                if (collecting) coreArcherCounts.Route++;
            }
            else if (collecting) coreArcherCounts.Route++;

            archer.Pending = false;
            archer.Next++;
        }

        archer.RetryAt = CruiseTick + ArcherRetryTicks;
        return RouteOutcome.SearchFailed;
    }

    private RouteOutcome DeferCoreArcher()
    {
        if (collecting) coreArcherCounts.Deferred++;
        return RouteOutcome.Pending;
    }

    private static string DescribeCoreArchers(Snapshot start, Snapshot end, double ticks)
    {
        var a = start.Archer;
        var b = end.Archer;
        long visits = b.Visits - a.Visits, decisions = b.Decisions - a.Decisions;
        if (visits == 0 && !start.Active.CoreArcher && !end.Active.CoreArcher) return "";
        return $"\nCORE Triangle Archer · mean enrolled {visits / ticks:N1} · decisions {decisions:N0} ({decisions * 60d / Math.Max(1, visits):F2} per enrolled unit-second) · firing holds {b.Holds - a.Holds:N0}\n" +
            $"  Firing positions checked {b.Calculations - a.Calculations:N0} · alternatives evaluated {b.Alternatives - a.Alternatives:N0} · rejected clearance / weapon / route {b.Clearance - a.Clearance:N0} / {b.Weapon - a.Weapon:N0} / {b.Route - a.Route:N0}\n" +
            $"  Retained destinations {b.Retained - a.Retained:N0} · queued requests {b.Queued - a.Queued:N0} · pending {b.Pending - a.Pending:N0} · deferred {b.Deferred - a.Deferred:N0}";
    }
}
