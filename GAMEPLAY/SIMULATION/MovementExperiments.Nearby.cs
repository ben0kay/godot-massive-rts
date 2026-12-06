// Reuses BRAIN2 march records to retain conservative nearby-enemy scan results.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    private const byte Blocked = 1, Immediate = 2, Approaching = 3, Distant = 4;
    private const int ApproachTicks = 6;

    internal struct NearbyCounts
    {
        internal long Visits, Bypasses, Immediate, Approaching, Distant, Interruptions;
        internal long Samples, BaselineTicks, ProbeTicks;
    }

    private NearbyCounts nearbyCounts;
    private int nearbyRevision;
    private float relativeStep, nearbyPadding, nearbyGap;

    internal void PrepareNearbyChecks(float closurePerTick, float padding, float gap)
    {
        if (closurePerTick == relativeStep && padding == nearbyPadding && gap == nearbyGap) return;
        relativeStep = closurePerTick;
        nearbyPadding = padding;
        nearbyGap = gap;
        nearbyRevision++;
    }

    internal bool CheckNearby(SpatialGrid grid, int id, Vector3 position, float reach, byte faction, ref MarchLeg leg)
    {
        bool current = leg.EnemyRevision == nearbyRevision;
        bool reuse = current && leg.EnemyUntil > CruiseTick;
        bool sample = collecting && (++nearbyCounts.Visits & 127) == 1;
        long start = sample ? Stopwatch.GetTimestamp() : 0;
        bool blocked;
        if (reuse)
        {
            if (collecting) nearbyCounts.Bypasses++;
            blocked = leg.EnemyTier == Blocked;
        }
        else
        {
            byte previous = current ? leg.EnemyTier : (byte)0;
            byte tier = RefreshNearby(grid, id, position, reach, faction, previous);
            blocked = tier == Blocked;
            if (collecting && blocked && previous != Blocked) nearbyCounts.Interruptions++;
            int interval = tier == Distant ? BrainPeriod : tier == Approaching ? ApproachTicks : 1;
            // Use the existing stable ID phase, including for a first check or a tier change.
            int phase = (CruiseTick % interval + interval - id % interval) % interval;
            leg = leg with { EnemyUntil = CruiseTick + interval - phase, EnemyRevision = nearbyRevision, EnemyTier = tier };
        }

        if (sample)
        {
            nearbyCounts.ProbeTicks += Stopwatch.GetTimestamp() - start;
            long baseline = Stopwatch.GetTimestamp();
            grid.HasOpposingCells(position, reach, faction);
            nearbyCounts.BaselineTicks += Stopwatch.GetTimestamp() - baseline;
            nearbyCounts.Samples++;
        }
        return blocked;
    }

    private byte RefreshNearby(SpatialGrid grid, int id, Vector3 position, float reach, byte faction, byte previous)
    {
        // The snapshot predates movement. Include one extra relative step on every envelope.
        float immediateReach = reach + relativeStep;
        bool checkedImmediate = previous is Blocked or Immediate;
        if (checkedImmediate)
        {
            if (collecting) nearbyCounts.Immediate++;
            if (grid.HasOpposingCells(position, immediateReach, faction)) return Blocked;
        }
        bool probeDistant = previous != Approaching || BrainDue(id);
        if (probeDistant)
        {
            if (collecting) nearbyCounts.Distant++;
            if (!grid.HasOpposingCells(position, reach + relativeStep * (BrainPeriod + 1), faction))
                return Distant;
        }
        if (collecting) nearbyCounts.Approaching++;
        if (!grid.HasOpposingCells(position, reach + relativeStep * (ApproachTicks + 1), faction))
            return Approaching;
        if (checkedImmediate) return Immediate;
        if (collecting) nearbyCounts.Immediate++;
        return grid.HasOpposingCells(position, immediateReach, faction) ? Blocked : Immediate;
    }

    private static string DescribeNearby(NearbyCounts a, NearbyCounts b, long steps)
    {
        long visits = b.Visits - a.Visits;
        if (visits == 0) return "";
        long immediate = b.Immediate - a.Immediate, approaching = b.Approaching - a.Approaching, distant = b.Distant - a.Distant;
        long sampled = b.Samples - a.Samples;
        double saved = sampled == 0 ? 0 :
            Ms(b.BaselineTicks - a.BaselineTicks - (b.ProbeTicks - a.ProbeTicks)) * visits / sampled / Math.Max(1, steps);
        return $"  BRAIN2 nearby grid checks {immediate + approaching + distant:N0} · bypassed visits {b.Bypasses - a.Bypasses:N0} · " +
            $"30-tick {distant:N0} · 6-tick {approaching:N0} · immediate {immediate:N0} · early contact exits {b.Interruptions - a.Interruptions:N0}\n" +
            $"  Estimated nearby check CPU saved {saved:F3} ms/tick ({sampled:N0} paired capture samples)\n";
    }
}
