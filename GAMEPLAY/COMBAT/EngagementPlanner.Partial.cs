// Tracks partial approach arrivals and reports the existing refinement work they reused.
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal enum PartialMetric : byte { Retained, Built, Rejected, Attached, Reused, Arrived, Suppressed, Invalidated }

internal sealed partial class EngagementPlanner
{
    internal readonly record struct PartialCounters(
        long Retained, long Built, long Rejected, long Attached, long Reused, long Arrived, long Suppressed, long Invalidated, long Cpu);

    private PartialCounters partialCounters;
    internal bool PartialApproachesEnabled { get; }
    internal PartialCounters CapturePartial() => partialCounters;

    internal void CountPartial(PartialMetric metric)
    {
        if (!Measuring) return;
        var current = partialCounters;
        partialCounters = metric switch
        {
            PartialMetric.Retained => current with { Retained = current.Retained + 1 },
            PartialMetric.Built => current with { Built = current.Built + 1 },
            PartialMetric.Rejected => current with { Rejected = current.Rejected + 1 },
            PartialMetric.Attached => current with { Attached = current.Attached + 1 },
            PartialMetric.Reused => current with { Reused = current.Reused + 1 },
            PartialMetric.Arrived => current with { Arrived = current.Arrived + 1 },
            PartialMetric.Suppressed => current with { Suppressed = current.Suppressed + 1 },
            _ => current with { Invalidated = current.Invalidated + 1 }
        };
    }

    internal long StartPartialTiming() => Measuring ? Stopwatch.GetTimestamp() : 0;

    internal void EndPartialTiming(long started)
    {
        if (started != 0) partialCounters = partialCounters with { Cpu = partialCounters.Cpu + Stopwatch.GetTimestamp() - started };
    }

    internal void ObservePartialHolding(int id, Vector2 goal)
    {
        if (!decisions.TryGetValue(id, out var decision) || decision.Intent != EngagementIntent.FiringPoint ||
            ObstacleField.Xz(decision.Goal) != goal || decision.PartialArrival != 0) return;
        decision.PartialArrival = tick;
        decisions[id] = decision;
    }

    internal static string DescribePartial(PartialCounters end, PartialCounters start) =>
        $"1D partial endpoints {end.Retained - start.Retained:N0} retained · {end.Built - start.Built:N0} reconstructed · " +
        $"{end.Attached - start.Attached:N0} accepted · {end.Rejected - start.Rejected:N0} rejected · waypoint reuse {end.Reused - start.Reused:N0}\n" +
        $"1D arrivals {end.Arrived - start.Arrived:N0} · suppressed repeat calls {end.Suppressed - start.Suppressed:N0} · " +
        $"invalidated {end.Invalidated - start.Invalidated:N0} · reconstruction CPU {(end.Cpu - start.Cpu) * 1000.0 / Stopwatch.Frequency:F3} ms total";
}
