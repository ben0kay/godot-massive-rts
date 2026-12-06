// Reuses a padded exact corridor as an anchored, convex clearance region.
using Godot;

namespace MassiveRts;

public sealed partial class ObstacleNavigation
{
    private const float HorizonPaddingTolerance = .0625f;
    private const float MaxHorizonDistanceSquared = 512f * 512f;

    // Bound query cost in tight terrain. Try one padding per refresh and
    // step down after failure. Successful proofs replace the ordinary probe.
    private bool TryProveHorizon(ObstacleField field, ref ApproachMemo memo, byte type, Vector2 start,
        Vector2 goal, float radius, MovementExperiments owner, ref int retry, ref byte level)
    {
        if (memo.HorizonMargin > 0f && memo.HorizonType == type &&
            WithinHorizonTube(in memo, start) && WithinHorizonTube(in memo, goal))
        {
            CorridorReuses++;
            if (owner.Horizon != null) owner.Horizon.PaddedReuses++;
            return true;
        }

        Vector2 delta = goal - start;
        float lengthSquared = delta.LengthSquared();
        if (owner.CruiseTick < retry || lengthSquared <= 0f || lengthSquared > MaxHorizonDistanceSquared)
            return false;

        float margin = level == 0 ? 3f : level == 1 ? 1.75f : 1f;
        float paddedRadius = radius + margin + HorizonPaddingTolerance;
        if (owner.Horizon != null) owner.Horizon.PaddedAttempts++;
        if (!InsideBoundary(field, start, paddedRadius) || !InsideBoundary(field, goal, paddedRadius) ||
            !ProvePaddedCorridor(field, start, goal, lengthSquared, paddedRadius, owner.Horizon, owner))
        {
            retry = memo.HorizonProbeAfter = owner.CruiseTick + 8;
            level = memo.HorizonProbeLevel = (byte)((level + 1) % 3);
            return false;
        }

        // Preserve the original segment. Any segment whose endpoints stay
        // inside its residual capsule stays inside it by convexity.
        memo = new ApproachMemo
        {
            Start = start, Goal = goal, HorizonMargin = margin, HorizonType = type,
            HorizonInverseLengthSquared = 1f / lengthSquared, HorizonProbeLevel = level
        };
        if (owner.Horizon != null) owner.Horizon.PaddedProven++;
        return true;
    }

    private static bool ProvePaddedCorridor(ObstacleField field, Vector2 start, Vector2 goal, float lengthSquared,
        float radius, HorizonCapture capture, MovementExperiments owner)
    {
        if (field.RectangleCount == 0) return true;
        // The shared prefix handles a bounded short envelope. Its conservative
        // miss still allows one padded exact sweep, without building a new field.
        if (lengthSquared <= 128f && owner.CoversPaddedHorizon(field, start, goal, radius))
        {
            if (capture != null) capture.PaddedPrefixProofs++;
            return true;
        }
        if (capture != null) capture.PaddedGeometryQueries++;
        return !field.BlocksCorridor(start, goal, radius);
    }

    private static bool WithinHorizonTube(in ApproachMemo memo, Vector2 point)
    {
        Vector2 delta = memo.Goal - memo.Start;
        Vector2 offset = point - memo.Start;
        float t = Mathf.Clamp(offset.Dot(delta) * memo.HorizonInverseLengthSquared, 0f, 1f);
        return (offset - delta * t).LengthSquared() < memo.HorizonMargin * memo.HorizonMargin;
    }

    internal bool HasDirectHorizon(int id) =>
        approachMemos[id].HorizonMargin > 0f && !approachMemos[id].CruiseWaypoint;

    internal bool CoversHorizonStep(int id, Vector2 desired, int tick)
    {
        ref readonly var memo = ref approachMemos[id];
        // The caller already proved the current start in this movement visit.
        return memo.CruiseExpiry > tick && memo.CruiseVisit == tick &&
            memo.HorizonMargin > 0f && !memo.CruiseWaypoint && WithinHorizonTube(in memo, desired);
    }
}
