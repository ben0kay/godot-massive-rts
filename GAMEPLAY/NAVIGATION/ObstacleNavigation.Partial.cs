// Follows refinement progress without presenting its endpoint as a completed route.
using Godot;

namespace MassiveRts;

public sealed partial class ObstacleNavigation
{
    private static string DescribePartialStep(RouteOutcome outcome, Vector2 endpoint) =>
        $"Partial approach · {(outcome == RouteOutcome.PartialHolding ? "holding" : "following")} · endpoint {endpoint:F1}";

    private bool TryFollowPartial(ObstacleField field, int id, Vector2 start, Vector2 goal, float radius,
        ref Follower follower, out Vector2 waypoint, out RouteOutcome outcome)
    {
        var points = follower.Route.PartialPoints;
        waypoint = start;
        outcome = RouteOutcome.PartialHolding;
        Vector2 endpoint = points[^1];
        float arrival = Mathf.Clamp(radius * .2f, .08f, .35f);
        if (!InsideBoundary(field, start, radius)) return false;
        float holdRadius = follower.PartialArrived ? arrival * 2f : arrival;
        if (start.DistanceSquaredTo(endpoint) <= holdRadius * holdRadius)
        {
            PartialEngagement?.ObservePartialHolding(id, goal);
            PartialEngagement?.CountPartial(follower.PartialArrived ? PartialMetric.Suppressed : PartialMetric.Arrived);
            follower.PartialArrived = true;
            return true;
        }
        follower.PartialArrived = false;
        while (follower.Next < points.Length - 1 &&
            start.DistanceSquaredTo(points[follower.Next]) <= ArrivalDistance * ArrivalDistance)
        {
            follower.Next++;
            follower.WaypointVerified = false;
        }

        int remaining = points.Length - 1;
        if (ReuseWaypoints && follower.WaypointVerified && CanReuseWaypoint(follower, start, points[follower.Next]))
        {
            waypoint = points[follower.Next];
            outcome = RouteOutcome.PartialFollowing;
            PartialEngagement?.CountPartial(PartialMetric.Reused);
            return true;
        }
        for (int next = System.Math.Min(remaining, follower.Next + 3); next >= follower.Next; next--)
        {
            if (field.BlocksCorridor(start, points[next], radius)) continue;
            RememberWaypoint(field, ref follower, next, start, points[next], radius);
            waypoint = points[next];
            outcome = RouteOutcome.PartialFollowing;
            return true;
        }
        return false;
    }
}
