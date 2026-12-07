// Advances a bounded sequence of firing positions for the current enemy.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class EngagementPlanner
{
    private const int Bearings = 8, Distances = 3, SamplesPerAdmission = 3;
    internal const int AlternativeFiringPointCount = Bearings * Distances;
    private const float EquivalentPointSquared = .25f * .25f;

    private struct Investigation
    {
        public int Target, Geometry, Next, RejectedAt, EarlierRejectedAt, Weapon;
        public byte Type;
        public Vector3 Enemy, Origin;
        public Vector2 Direction, Rejected, EarlierRejected;
        public FiringPointResult? LastResult;
        public bool HasRejection, HasEarlierRejection;
    }

    internal readonly record struct AlternativeCounters(long Started, long Finished, long Evaluated,
        long Accepted, long Skipped, long CandidateDeferrals, long TerrainDeferrals, long RouteFailures, long Cpu,
        long Outside, long Clearance, long Weapon);

    private readonly Dictionary<int, Investigation> alternatives;
    private long alternativeStarted, alternativeFinished, alternativeEvaluated, alternativeAccepted, alternativeSkipped;
    private long alternativeCandidateDeferrals, alternativeTerrainDeferrals, alternativeRouteFailures, alternativeCpu;
    private long alternativeOutside, alternativeClearance, alternativeWeapon;

    internal bool AlternativesEnabled => alternatives != null;

    internal AlternativeCounters CaptureAlternatives() => new(alternativeStarted, alternativeFinished,
        alternativeEvaluated, alternativeAccepted, alternativeSkipped, alternativeCandidateDeferrals,
        alternativeTerrainDeferrals, alternativeRouteFailures, alternativeCpu,
        alternativeOutside, alternativeClearance, alternativeWeapon);

    internal static string DescribeAlternatives(AlternativeCounters end, AlternativeCounters start) =>
        $"1C investigations {end.Started - start.Started:N0} started / {end.Finished - start.Finished:N0} completed · " +
        $"evaluated {end.Evaluated - start.Evaluated:N0} · accepted {end.Accepted - start.Accepted:N0} · skipped {end.Skipped - start.Skipped:N0}\n" +
        $"1C rejected bounds / clearance / weapon {end.Outside - start.Outside:N0} / {end.Clearance - start.Clearance:N0} / {end.Weapon - start.Weapon:N0} · " +
        $"candidate / terrain budget deferrals {end.CandidateDeferrals - start.CandidateDeferrals:N0} / {end.TerrainDeferrals - start.TerrainDeferrals:N0}\n" +
        $"1C firing-route failures {end.RouteFailures - start.RouteFailures:N0} · investigation CPU {(end.Cpu - start.Cpu) * 1000.0 / Stopwatch.Frequency:F3} ms total";

    internal static Vector2 Bearing(Vector2 direction, int index)
    {
        int turn = (index + 1) / 2 * (index % 2 == 0 ? -1 : 1);
        return direction.Rotated(turn * Mathf.Pi / 4f);
    }

    internal static Vector2 AlternativeFiringPoint(Vector3 enemy, Vector2 outward, float maximum,
        float minimum, int index)
    {
        float radius = Mathf.Lerp(maximum, minimum, (index / Bearings) / (float)(Distances - 1));
        return ObstacleField.Xz(enemy) + Bearing(outward, (index + 1) % Bearings) * radius;
    }

    private void StartInvestigation(UnitState units, int id, int target, FiringPointResult? lastResult = null)
    {
        Vector3 origin = units.Position[id], enemy = units.Position[target];
        Vector2 direction = ObstacleField.Xz(origin - enemy).Normalized();
        alternatives[id] = new Investigation
        {
            Target = target, Geometry = geometry, Enemy = enemy, Origin = origin, LastResult = lastResult,
            Type = units.Type[id], Weapon = units.RocketMountIndex(id),
            Direction = direction == Vector2.Zero ? Vector2.Down : direction
        };
        if (Measuring) alternativeStarted++;
    }

    private void RememberRejectedPoint(UnitState units, int id, int target, Vector3 point)
    {
        if (!alternatives.TryGetValue(id, out var work) || !Matches(units, id, target, work))
        {
            StartInvestigation(units, id, target);
            work = alternatives[id];
        }
        work.EarlierRejected = work.Rejected;
        work.EarlierRejectedAt = work.RejectedAt;
        work.HasEarlierRejection = work.HasRejection;
        work.Rejected = ObstacleField.Xz(point);
        work.RejectedAt = tick;
        work.HasRejection = true;
        alternatives[id] = work;
    }

    private bool Matches(UnitState units, int id, int target, in Investigation work) =>
        target == work.Target && geometry == work.Geometry && units.Type[id] == work.Type &&
        units.RocketMountIndex(id) == work.Weapon &&
        work.Enemy.DistanceSquaredTo(units.Position[target]) < ContextMovementSquared;

    internal void ObserveFiringRoute(UnitState units, int id, int target, Vector2 goal, RouteOutcome outcome)
    {
        if (!AlternativesEnabled)
        {
            if (outcome == RouteOutcome.ExactGoalBlocked) Invalidate(id);
            return;
        }
        if (outcome is not (RouteOutcome.ExactGoalBlocked or RouteOutcome.SearchFailed or RouteOutcome.Inconclusive))
            return;
        if (!decisions.TryGetValue(id, out var decision) || decision.Intent != EngagementIntent.FiringPoint ||
            decision.Target != target || ObstacleField.Xz(decision.Goal) != goal) return;
        RememberRejectedPoint(units, id, target, decision.Goal);
        decisions.Remove(id);
        if (Measuring) alternativeRouteFailures++;
    }

    internal bool IsAcceptedFiringGoal(int id, Vector2 goal) =>
        AlternativesEnabled && decisions.TryGetValue(id, out var prior) &&
        prior.Intent == EngagementIntent.FiringPoint && ObstacleField.Xz(prior.Goal) == goal;

    private EngagementIntent ContinueInvestigation(UnitState units, int id, int target, in UnitStats type,
        ObstacleField field, ObstacleField attackSight, float standOff, float obstacleHeight,
        long started, out Vector3 goal, Vector2? guardAnchor, float guardRadiusSquared)
    {
        long investigationStart = Measuring ? Stopwatch.GetTimestamp() : 0;
        goal = default;
        var work = alternatives[id];
        if (!Matches(units, id, target, work))
        {
            StartInvestigation(units, id, target);
            work = alternatives[id];
        }

        float dy = work.Enemy.Y - work.Origin.Y;
        float horizontal = Mathf.Sqrt(Mathf.Max(0f, standOff * standOff - dy * dy));
        // An elevated candidate can reduce the height difference at the endpoint.
        float maximum = Mathf.Max(horizontal, standOff * .65f);
        float minimum = Mathf.Max(type.MinimumFireRange + .05f, maximum * .6f);
        EngagementIntent intent = EngagementIntent.Pursue;
        bool budgetDeferred = false;
        for (int sample = 0; sample < SamplesPerAdmission && work.Next < Bearings * Distances; sample++)
        {
            int index = work.Next;
            if (maximum < minimum) break;
            // The first straight-in point was already checked. Start at +45°.
            Vector2 endpoint = AlternativeFiringPoint(work.Enemy, work.Direction, maximum, minimum, index);
            if ((index == Bearings - 1) ||
                (work.HasRejection && tick - work.RejectedAt < period * 4 &&
                    endpoint.DistanceSquaredTo(work.Rejected) < EquivalentPointSquared) ||
                (work.HasEarlierRejection && tick - work.EarlierRejectedAt < period * 4 &&
                    endpoint.DistanceSquaredTo(work.EarlierRejected) < EquivalentPointSquared) ||
                endpoint.DistanceSquaredTo(ObstacleField.Xz(units.Position[id])) < EquivalentPointSquared)
            {
                work.Next++;
                if (Measuring) alternativeSkipped++;
                continue;
            }
            var result = ValidateFiringPoint(units, id, target, type, field, attackSight, endpoint, obstacleHeight, out goal, guardAnchor, guardRadiusSquared);
            if (result == FiringPointResult.Deferred)
            {
                budgetDeferred = true;
                break;
            }
            work.Next++;
            work.LastResult = result;
            if (Measuring)
            {
                alternativeEvaluated++;
                if (result == FiringPointResult.OutsideBounds) alternativeOutside++;
                if (result == FiringPointResult.ClearanceBlocked) alternativeClearance++;
                if (result == FiringPointResult.WeaponInvalid) alternativeWeapon++;
            }
            if (result != FiringPointResult.Accepted) continue;
            if (Measuring) alternativeAccepted++;
            intent = EngagementIntent.FiringPoint;
            break;
        }

        alternatives[id] = work;
        if (investigationStart != 0) alternativeCpu += Stopwatch.GetTimestamp() - investigationStart;
        if (budgetDeferred)
        {
            Defer(id, started);
            return EngagementIntent.Deferred;
        }
        if (intent == EngagementIntent.FiringPoint || work.Next >= Bearings * Distances || maximum < minimum)
        {
            if (Measuring) alternativeFinished++;
            if (intent != EngagementIntent.FiringPoint) alternatives.Remove(id);
            Complete(units, id, target, standOff, intent, goal, started);
            return intent;
        }
        if (started != 0) cpuTicks += Stopwatch.GetTimestamp() - started;
        return EngagementIntent.Deferred;
    }

    internal bool TryGetFiringDestination(int id, int target, out Vector3 goal)
    {
        goal = default;
        if (!AlternativesEnabled || !decisions.TryGetValue(id, out var prior) || prior.Target != target ||
            prior.Intent != EngagementIntent.FiringPoint || prior.Geometry != geometry) return false;
        goal = prior.Goal;
        return true;
    }

    internal string DescribeUnit(int id, int target)
    {
        if (!AlternativesEnabled) return "";
        bool accepted = decisions.TryGetValue(id, out var prior) && prior.Target == target &&
            prior.Intent == EngagementIntent.FiringPoint;
        bool searching = alternatives.TryGetValue(id, out var work) && work.Target == target;
        if (accepted) return $"\nFiring destination {prior.Goal.X:F1}, {prior.Goal.Z:F1} · routing / approach";
        if (!searching) return "\nEngagement · ordinary pursuit";
        return $"\nAlternative positions {work.Next}/{Bearings * Distances} · awaiting planning · last {work.LastResult}";
    }
}
