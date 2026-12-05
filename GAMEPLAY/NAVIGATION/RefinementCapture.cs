// Attributes bounded refinement work and samples exact repeat opportunities without reusing results.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Godot;

namespace MassiveRts;

internal sealed class RefinementCapture
{
    private const int TraversalSampleStride = 64;
    private const int MaxTraversalSamples = 4096;
    private int traversalSequence, traversalAttempts, traversalMatches, traversalUnknown, traversalMismatches;

    internal bool SamplePreparedTraversal()
    {
        if (traversalAttempts >= MaxTraversalSamples || (traversalSequence++ & (TraversalSampleStride - 1)) != 0)
            return false;
        traversalAttempts++;
        return true;
    }

    internal void ComparePreparedTraversal(PreparedTraversability.Layer layer, PreparedTraversability.State prepared, bool exact)
    {
        if (prepared == PreparedTraversability.State.Unknown) traversalUnknown++;
        else if ((prepared == PreparedTraversability.State.Clear) == exact) traversalMatches++;
        else
        {
            traversalMismatches++;
            layer.Reject();
        }
    }

    internal string DescribePreparedTraversal() =>
        $"Prepared traversal shadow · {traversalAttempts:N0} sampled lookups (1/{TraversalSampleStride}, max {MaxTraversalSamples:N0}) · " +
        $"{traversalMatches + traversalMismatches:N0} comparisons · {traversalMatches:N0} matches · {traversalUnknown:N0} unknown · " +
        $"{traversalMismatches:N0} mismatches (reject layer) · 0 exact bypasses";

    private const int RepeatSlots = 8192;
    internal const int RepeatStride = 32;
    internal enum Check : byte { Node, Edge, Goal }

    internal readonly record struct Group(string Type, float Footprint, float Tier, float Slope,
        int Detail, bool Firing, bool Fine);
    internal sealed class Totals
    {
        internal long Started, Resumed, Solved, Inconclusive, Dropped, Pops, Stale, Bridges, Ticks;
        internal long Nodes, Edges, Goals, Smoothing;
        internal long NodeEvaluations, VisitedNodeHits, PositiveNodeHits, NegativeNodeHits, NodeMemoMisses;
        internal long QueueSum;
        internal int QueueMax, QueueDepthMax;
        internal readonly long[] Observations = new long[3], Same = new long[3], Other = new long[3];
    }

    // Use a router epoch and exact field slot. No reference to a discarded
    // obstacle field is retained by the recording.
    internal readonly record struct ExactKey(int Router, int Field, float Radius, Check Kind,
        Vector2 From, Vector2 To, float Stop);
    private readonly record struct Observation(ExactKey Key, long Request);
    private readonly Observation[] seen = new Observation[RepeatSlots];
    private readonly Dictionary<Group, Totals> groups = new();
    private long sequence;
    private int router, nodeMemoCapacity, nodeMemoBytes;

    internal void SetNodeMemoSize(int capacity, int bytes)
    {
        nodeMemoCapacity = capacity;
        nodeMemoBytes = bytes;
    }

    internal int NextRouter() => ++router;

    internal long NextRequest() => ++sequence;

    internal Totals For(Group group)
    {
        if (!groups.TryGetValue(group, out var totals)) groups.Add(group, totals = new Totals());
        return totals;
    }

    internal void Observe(Totals totals, long request, ExactKey key)
    {
        int kind = (int)key.Kind;
        totals.Observations[kind]++;
        int slot = key.GetHashCode() & (RepeatSlots - 1);
        var prior = seen[slot];
        if (prior.Request != 0 && prior.Key.Equals(key))
        {
            if (prior.Request == request) totals.Same[kind]++;
            else totals.Other[kind]++;
        }
        seen[slot] = new Observation(key, request);
    }

    internal string Describe()
    {
        var report = new StringBuilder("Refinement attribution · NAV-PERF-REFINEMENT1A\n");
        if (groups.Count == 0) return report.Append("No bounded refinement observed.").ToString();
        report.AppendLine($"Exact repeats observed in 1/{RepeatStride} refinements using {RepeatSlots:N0} replaceable slots. Counts are sample lower bounds, with no extrapolation.");
        report.AppendLine("Repeat columns are observations / repeats within the recorded refinement / repeats from another recorded refinement. Edges are directed. Profile matches require the same exact field and footprint.");
        report.AppendLine($"1B exact node reuse · memo capacity {nodeMemoCapacity:N0} slots · estimated payload {nodeMemoBytes:N0} bytes per router");
        foreach (var (group, stats) in groups.OrderByDescending(entry => entry.Value.Ticks))
        {
            string detail = group.Detail switch { 0 => "sector", 1 => "fine sector", 2 => "individual", _ => "structure" };
            double wait = stats.Started == 0 ? 0 : (double)stats.QueueSum / stats.Started;
            report.AppendLine($"{group.Type} · footprint {group.Footprint:F2} · tier {group.Tier:F0} · slope {group.Slope:F0}° · {detail} · {(group.Firing ? "firing point" : group.Detail == 3 ? "structure" : "pursuit/other")} · {(group.Fine ? "0.5" : "1")} pitch");
            report.AppendLine($"  CPU {stats.Ticks * 1000.0 / Stopwatch.Frequency:F3} ms · starts {stats.Started:N0} · already active at start {stats.Resumed:N0} · solved {stats.Solved:N0} · inconclusive {stats.Inconclusive:N0} · expired in queue {stats.Dropped:N0}");
            report.AppendLine($"  Age at refinement start avg / max {wait:F1} / {stats.QueueMax:N0} router updates · peak queue depth at start {stats.QueueDepthMax:N0} · pops {stats.Pops:N0} · stale {stats.Stale:N0} · directed bridge checks {stats.Bridges:N0}");
            report.AppendLine($"  Exact node / neighbor edge / goal attempts {stats.Nodes:N0} / {stats.Edges:N0} / {stats.Goals:N0} · smoothing corridor checks {stats.Smoothing:N0}");
            long positive = stats.VisitedNodeHits + stats.PositiveNodeHits;
            report.AppendLine($"  Actual node evaluations {stats.NodeEvaluations:N0} · reused {positive + stats.NegativeNodeHits:N0} (positive {positive:N0}, visited {stats.VisitedNodeHits:N0}; negative {stats.NegativeNodeHits:N0}) · memo misses {stats.NodeMemoMisses:N0}");
            for (int i = 0; i < stats.Observations.Length; i++)
                report.AppendLine($"  {(Check)i} repeat sample {stats.Observations[i]:N0} / {stats.Same[i]:N0} / {stats.Other[i]:N0}");
        }
        return report.ToString().TrimEnd();
    }
}
