// Collects bounded, observational movement and geometry samples on the battle thread.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Godot;

namespace MassiveRts;

internal sealed class DeepMovementCapture
{
    internal enum Caller { Other, Movement, DirectPursuit, RouteFollowing, Routing, Refinement, Melee,
        Separation, HardSeparation, Targeting, Combat, WeaponVisibility, Trample, Projectiles, Guards, Morale, Count }
    internal enum Phase { Eligibility, Profile, Intent, Range, Hold, Approach, Steering, Direction,
        Sidestep, Slope, Clip, Facing, Barricades, Wrecks, Forest, Apply, CruiseGuard, Count }

    internal const int QueryStride = 64;
    internal const int MovementStride = 32;
    private const int RepeatWindow = 8;
    [ThreadStatic] internal static DeepMovementCapture Current;
    private Caller caller;
    internal long CorridorGeometry { get; private set; }
    internal long DirectPositiveMarginProbes, DirectNegativeMarginProbes, WaypointMarginProbes;
    private readonly long[] nonemptyCorridors = new long[(int)Caller.Count];
    private int tick;
    private int unit = -1;
    private long phaseStart;
    private Phase phase;
    private readonly UnitTotals[] units = new UnitTotals[256];
    private readonly long[] phaseVisits = new long[(int)Phase.Count];
    private readonly long[] phaseCalls = new long[(int)Phase.Count];
    private readonly long[] phaseTime = new long[(int)Phase.Count];
    private readonly QueryTotals[,] queries = new QueryTotals[(int)Caller.Count, 5];
    private readonly Observation[] recent = new Observation[8192];
    private readonly Traversal traversal = new();
    private readonly long[] separation = new long[3];
    private long movementPasses, separationFieldCalls, separationFieldSamples, separationFieldTicks;
    internal long FullSteerCalls, CorridorAttempts, WaypointAttempts, WaypointsAdvanced;
    private readonly long[,] routeTiming = new long[2, 3];
    private readonly long[] alternativeIntents = new long[Enum.GetValues<EngagementIntent>().Length];
    private int geometryRevisions;

    internal void GeometryChanged()
    {
        geometryRevisions++;
        Array.Clear(recent);
        lastLookup = default;
        key = default;
    }

    internal void Approach(EngagementIntent intent) => alternativeIntents[(int)intent]++;

    internal RouteSample MeasureRouting(bool following) => new(this, following ? 1 : 0);

    internal readonly struct RouteSample : IDisposable
    {
        private readonly DeepMovementCapture capture;
        private readonly int index;
        private readonly long start;

        internal RouteSample(DeepMovementCapture capture, int index)
        {
            this.capture = capture;
            this.index = index;
            capture.routeTiming[index, 0]++;
            start = capture.Sample(MovementStride) ? Stopwatch.GetTimestamp() : 0;
        }

        public void Dispose()
        {
            if (start == 0) return;
            capture.routeTiming[index, 1]++;
            capture.routeTiming[index, 2] += Stopwatch.GetTimestamp() - start;
        }
    }
    private long fieldLookups, repeatedLookups;
    private (ObstacleField Field, float Tier, float Slope, int Tick) lastLookup;
    private uint random = 0xA133927Du;

    internal DeepMovementCapture()
    {
        for (int i = 0; i < (int)Caller.Count; i++)
        for (int j = 0; j < 5; j++)
            queries[i, j] = new QueryTotals();
    }

    private struct UnitTotals
    {
        internal long Active, Requests, Moved, Clipped, Blocked, Held, Sampled, Ticks, Queries, QuerySamples, QueryTicks;
        internal long Direct, Following, Waiting, Recovery;
    }

    private sealed class QueryTotals
    {
        internal long Calls, Samples, Ticks, Clear, Blocked, Nodes, Leaves, Rejections, Tests, Hits, SkippedBounds;
        internal long Early, Escape, Boundary, SameTick, Nearby, RepeatedClear;
        internal int MaxNodes;
        internal readonly long[] Histogram = new long[32];
        internal readonly long[] SourceTests = new long[Enum.GetValues<ObstacleSource>().Length];
        internal readonly long[] SourceHits = new long[Enum.GetValues<ObstacleSource>().Length];

        internal double EstimatedTicks => Samples == 0 ? 0 : Ticks * (double)Calls / Samples;
    }

    private readonly record struct QueryKey(ObstacleField Field, int Semantics, Vector3 From, Vector3 To, float Radius, Vector4 Extra);
    private readonly record struct Observation(QueryKey Key, int Tick, bool Blocked);
    private QueryKey key;
    private QueryTotals activeQuery;
    private long queryStart;
    internal sealed class Traversal
    {
        internal int Nodes, Leaves, Rejections, Tests, Hits, Early, Escape, Boundary, SkippedBounds;
        internal readonly int[] SourceTests = new int[Enum.GetValues<ObstacleSource>().Length];
        internal readonly int[] SourceHits = new int[Enum.GetValues<ObstacleSource>().Length];

        internal void Visit(bool leaf)
        {
            Nodes++;
            if (leaf) Leaves++;
        }

        internal void Test(ObstacleSource source, bool hit)
        {
            Tests++;
            SourceTests[(int)source]++;
            if (!hit) return;
            Hits++;
            SourceHits[(int)source]++;
        }

        internal void Reset()
        {
            Nodes = Leaves = Rejections = Tests = Hits = Early = Escape = Boundary = SkippedBounds = 0;
            Array.Clear(SourceTests);
            Array.Clear(SourceHits);
        }
    }

    internal readonly struct Scope : IDisposable
    {
        private readonly DeepMovementCapture capture, previous;
        private readonly Caller previousCaller;

        internal Scope(DeepMovementCapture capture, Caller caller, int tick)
        {
            this.capture = capture;
            previous = capture == null ? null : Current;
            previousCaller = capture?.caller ?? default;
            if (capture == null) return;
            Current = capture;
            capture.caller = caller;
            capture.tick = tick;
        }

        public void Dispose()
        {
            if (capture == null) return;
            capture.caller = previousCaller;
            Current = previous;
        }
    }

    internal Scope Attribute(Caller source) => new(this, source, tick);

    private bool Sample(int stride)
    {
        random ^= random << 13;
        random ^= random >> 17;
        random ^= random << 5;
        return (random & (stride - 1)) == 0;
    }

    internal Traversal BeginQuery(ObstacleField field, ObstacleField.Query kind, int semantics,
        Vector3 from, Vector3 to, float radius, Vector4 extra)
    {
        var totals = queries[(int)caller, (int)kind];
        totals.Calls++;
        if (kind == ObstacleField.Query.Corridor && field.RectangleCount != 0)
        {
            CorridorGeometry++;
            nonemptyCorridors[(int)caller]++;
        }
        if (unit >= 0) units[unit].Queries++;
        if (!Sample(QueryStride)) return null;
        key = new(field, (int)kind * 16 + semantics, from, to, radius, extra);
        activeQuery = totals;
        traversal.Reset();
        queryStart = Stopwatch.GetTimestamp();
        return traversal;
    }

    internal void EndQuery(bool blocked)
    {
        long elapsed = Stopwatch.GetTimestamp() - queryStart;
        var totals = activeQuery;
        totals.Samples++;
        totals.Ticks += elapsed;
        if (unit >= 0)
        {
            units[unit].QuerySamples++;
            units[unit].QueryTicks += elapsed;
        }
        if (blocked) totals.Blocked++; else totals.Clear++;
        totals.Nodes += traversal.Nodes;
        totals.Leaves += traversal.Leaves;
        totals.Rejections += traversal.Rejections;
        totals.SkippedBounds += traversal.SkippedBounds;
        totals.Tests += traversal.Tests;
        totals.Hits += traversal.Hits;
        totals.Early += traversal.Early;
        totals.Escape += traversal.Escape;
        totals.Boundary += traversal.Boundary;
        totals.MaxNodes = Math.Max(totals.MaxNodes, traversal.Nodes);
        int bin = traversal.Nodes == 0 ? 0 : 1 + System.Numerics.BitOperations.Log2((uint)traversal.Nodes);
        totals.Histogram[bin]++;
        for (int i = 0; i < totals.SourceTests.Length; i++)
        {
            totals.SourceTests[i] += traversal.SourceTests[i];
            totals.SourceHits[i] += traversal.SourceHits[i];
        }
        int slot = key.GetHashCode() & (recent.Length - 1);
        var previous = recent[slot];
        if (previous.Key == key && tick - previous.Tick is >= 0 and <= RepeatWindow)
        {
            if (previous.Tick == tick) totals.SameTick++; else totals.Nearby++;
            if (!previous.Blocked && !blocked) totals.RepeatedClear++;
        }
        recent[slot] = new(key, tick, blocked);
    }

    internal void FieldLookup(ObstacleField field, float tier, float slope)
    {
        fieldLookups++;
        var observed = (field, tier, slope, tick);
        if (lastLookup == observed) repeatedLookups++;
        lastLookup = observed;
    }

    internal void BeginMovement() => movementPasses++;
    internal MoveSample TrackUnit(byte type) => new(this, type);

    internal readonly struct MoveSample : IDisposable
    {
        private readonly DeepMovementCapture capture;
        private readonly int previousUnit;
        private readonly long started;

        internal MoveSample(DeepMovementCapture capture, byte type)
        {
            this.capture = capture;
            previousUnit = capture.unit;
            capture.unit = type;
            capture.units[type].Active++;
            started = capture.Sample(MovementStride) ? Stopwatch.GetTimestamp() : 0;
            capture.phaseStart = started;
            capture.phase = Phase.Eligibility;
            capture.phaseVisits[(int)Phase.Eligibility]++;
        }

        internal void Mark(Phase next)
        {
            if (capture == null) return;
            capture.phaseVisits[(int)next]++;
            if (started == 0) return;
            long now = Stopwatch.GetTimestamp();
            capture.phaseTime[(int)capture.phase] += now - capture.phaseStart;
            capture.phaseCalls[(int)capture.phase]++;
            capture.phase = next;
            capture.phaseStart = now;
        }

        internal void Hold() { if (capture != null) capture.units[capture.unit].Held++; }
        internal void Request() { if (capture != null) capture.units[capture.unit].Requests++; }
        internal void Clip(bool blocked)
        {
            if (capture == null) return;
            capture.units[capture.unit].Clipped++;
            if (blocked) capture.units[capture.unit].Blocked++;
        }
        internal void Moved() { if (capture != null) capture.units[capture.unit].Moved++; }
        internal void Route(RouteOutcome outcome)
        {
            if (capture == null) return;
            ref var row = ref capture.units[capture.unit];
            switch (outcome)
            {
                case RouteOutcome.Direct: row.Direct++; break;
                case RouteOutcome.Following:
                case RouteOutcome.PartialFollowing: row.Following++; break;
                case RouteOutcome.Pending:
                case RouteOutcome.QueueFull: row.Waiting++; break;
                case RouteOutcome.ClearanceExit: row.Recovery++; break;
            }
        }

        public void Dispose()
        {
            if (capture == null) return;
            if (started != 0)
            {
                long now = Stopwatch.GetTimestamp();
                capture.phaseTime[(int)capture.phase] += now - capture.phaseStart;
                capture.phaseCalls[(int)capture.phase]++;
                capture.units[capture.unit].Sampled++;
                capture.units[capture.unit].Ticks += now - started;
            }
            capture.unit = previousUnit;
        }
    }

    internal void Correction(bool clipped, bool applied)
    {
        separation[0]++;
        if (clipped) separation[1]++;
        if (applied) separation[2]++;
    }

    internal long BeginSeparationField()
    {
        separationFieldCalls++;
        return Sample(MovementStride) ? Stopwatch.GetTimestamp() : 0;
    }

    internal void EndSeparationField(long start)
    {
        if (start == 0) return;
        separationFieldTicks += Stopwatch.GetTimestamp() - start;
        separationFieldSamples++;
    }

    private static double Ms(double ticks) => ticks * 1000 / Stopwatch.Frequency;

    private static string Percentile(QueryTotals row, double percentile)
    {
        long rank = (long)Math.Ceiling(row.Samples * percentile);
        for (int bin = 0; bin <= row.Histogram.Length - 1; bin++)
        {
            rank -= row.Histogram[bin];
            if (rank <= 0)
                return bin == 0 ? "0" : $"{1L << (bin - 1)}–{Math.Min((1L << bin) - 1, row.MaxNodes)}";
        }
        return "n/a";
    }

    internal string Describe(RuntimeUnitCatalog catalog, CompositePopulation start, CompositePopulation end,
        long steps, double movementMs, ObstacleField field)
    {
        int count = catalog.Count;
        double tickCount = Math.Max(1, steps);
        var report = new StringBuilder("Deep movement attribution\n");
        report.AppendLine($"Movement phase sampling 1/{MovementStride} eligible unit-visits (expected); query sampling 1/{QueryStride} (expected).");
        report.AppendLine("Phase timings are sequential, include nested queries and exclude other movement passes. Query timings overlap their callers and include traversal bookkeeping.");
        double accounted = 0;
        foreach (int index in Enumerable.Range(0, phaseTime.Length).OrderByDescending(i => phaseTime[i]))
        {
            if (phaseVisits[index] == 0) continue;
            if (phaseCalls[index] == 0)
            {
                report.AppendLine($"{(Phase)index}: {phaseVisits[index]:N0} visits · timing unavailable");
                continue;
            }
            double measured = Ms(phaseTime[index]), estimate = measured * MovementStride;
            accounted += estimate;
            report.AppendLine($"{(Phase)index}: {phaseVisits[index]:N0} visits, {phaseCalls[index]:N0} timed · {measured:F3} sampled ms · {estimate:F3} estimated ms · {estimate / tickCount:F3} estimated ms/tick");
        }
        report.AppendLine($"Movement residual (measured aggregate minus estimated phases) {movementMs - accounted:F3} ms · {(movementMs - accounted) / tickCount:F3} ms/tick; sampling noise can make it negative.");
        for (int i = 0; i < routeTiming.GetLength(0); i++)
        {
            long sampled = routeTiming[i, 1];
            double measured = Ms(routeTiming[i, 2]);
            report.AppendLine($"Nested router {(i == 0 ? "direct approach" : "detour/following")} {routeTiming[i, 0]:N0} calls · {sampled:N0} samples · {measured:F3} sampled ms · {measured * MovementStride / tickCount:F3} estimated ms/tick");
        }
        report.AppendLine("Weapon-aware approach evaluations: " + string.Join(", ", Enum.GetValues<EngagementIntent>()
            .Select(intent => $"{intent} {alternativeIntents[(int)intent]:N0}")));
        report.AppendLine($"Full router Steer calls {FullSteerCalls:N0} · corridor/waypoint proof checks {CorridorAttempts:N0}/{WaypointAttempts:N0} · waypoints advanced {WaypointsAdvanced:N0}. Use standard context reuse hits with these denominators.");
        report.AppendLine($"Movement-profile lookups {fieldLookups:N0} · consecutive same-field, same-profile lookups in one tick {repeatedLookups:N0}.");
        report.AppendLine($"HORIZON0 corridor geometry on nonempty fields · direct {nonemptyCorridors[(int)Caller.DirectPursuit]:N0} " +
            $"(expanded probes {DirectPositiveMarginProbes:N0}, inset probes {DirectNegativeMarginProbes:N0}) · waypoint/following {nonemptyCorridors[(int)Caller.RouteFollowing]:N0} " +
            $"(waypoint margin probes {WaypointMarginProbes:N0}) · refinement {nonemptyCorridors[(int)Caller.Refinement]:N0} · all {CorridorGeometry:N0}.");
        report.AppendLine("Grounding, proof/cache reuse, queue age, refinement and separation application/pair timings are in the standard context above.");
        var rows = from int c in Enumerable.Range(0, (int)Caller.Count)
                   from int q in Enumerable.Range(0, 5)
                   let row = queries[c, q]
                   where row.Calls > 0
                   orderby row.EstimatedTicks descending
                   select (Caller: (Caller)c, Kind: (ObstacleField.Query)q, Totals: row);
        var observed = rows.ToArray();
        report.AppendLine("\nObstacle summary");
        foreach (var group in observed.GroupBy(row => row.Kind).OrderByDescending(group => group.Sum(row => row.Totals.EstimatedTicks)))
            report.AppendLine($"{group.Key}: {group.Sum(row => row.Totals.Calls):N0} calls · {Ms(group.Sum(row => row.Totals.EstimatedTicks)) / tickCount:F3} estimated ms/tick");
        foreach (var group in observed.GroupBy(row => row.Caller).OrderByDescending(group => group.Sum(row => row.Totals.Calls)))
            report.AppendLine($"{group.Key}: {group.Sum(row => row.Totals.Calls):N0} calls");
        report.AppendLine("\nObstacle requests by caller and kind (ranked by estimated elapsed)");
        foreach (var (source, kind, row) in observed)
        {
            report.Append($"{source} / {kind}: {row.Calls:N0} calls · {row.Samples:N0} samples");
            if (row.Samples == 0) { report.AppendLine(" · cost unavailable"); continue; }
            report.AppendLine($" · {Ms(row.Ticks):F3} sampled ms · {Ms(row.EstimatedTicks):F3} estimated ms · {Ms(row.EstimatedTicks) / tickCount:F3} estimated ms/tick");
            report.AppendLine($"  Nodes avg {row.Nodes / (double)row.Samples:F1} · p50 {Percentile(row, .50)} · p95 {Percentile(row, .95)} · max {row.MaxNodes} · internal/leaf {row.Nodes - row.Leaves:N0}/{row.Leaves:N0}");
            report.AppendLine($"  Bounds tests {row.Nodes - row.SkippedBounds:N0} · pruned {row.Rejections:N0} · exact leaf tests/hits {row.Tests:N0}/{row.Hits:N0} · clear/blocked {row.Clear:N0}/{row.Blocked:N0} · early skips {row.Early:N0} · escape traces {row.Escape:N0} · boundary-limited {row.Boundary:N0}");
            report.AppendLine($"  Observed exact repeats same/nearby tick {row.SameTick:N0}/{row.Nearby:N0} ({(row.SameTick + row.Nearby) / (double)row.Samples:P1} of samples) · repeated clear {row.RepeatedClear:N0}");
            report.AppendLine("  Source tested/hit: " + string.Join(", ", Enumerable.Range(0, row.SourceTests.Length)
                .Where(i => row.SourceTests[i] > 0).OrderByDescending(i => row.SourceTests[i])
                .Select(i => $"{(ObstacleSource)i} {row.SourceTests[i]:N0}/{row.SourceHits[i]:N0}")));
        }
        report.AppendLine("All sampled leaf tests by source: " + string.Join(", ",
            Enumerable.Range(0, Enum.GetValues<ObstacleSource>().Length)
                .Select(i => (Source: (ObstacleSource)i, Count: observed.Sum(r => r.Totals.SourceTests[i])))
                .Where(row => row.Count > 0).OrderByDescending(row => row.Count)
                .Select(row => $"{row.Source} {row.Count:N0}")));
        report.AppendLine("\nMovement by ground unit type and terrain permissions (tier/slope; footprint shown per type)");
        var profiles = new Dictionary<(float Tier, float Slope), UnitTotals>();
        for (int i = 0; i < count; i++)
        {
            var row = units[i];
            if (row.Active == 0 && start[i] == 0 && end[i] == 0) continue;
            var stats = catalog[i];
            var profile = (stats.SizeTier, stats.MaximumSlopeDegrees);
            profiles.TryGetValue(profile, out var total);
            total.Active += row.Active;
            total.Requests += row.Requests;
            total.Ticks += row.Ticks;
            total.Queries += row.Queries;
            total.QuerySamples += row.QuerySamples;
            total.QueryTicks += row.QueryTicks;
            total.Moved += row.Moved;
            total.Clipped += row.Clipped;
            total.Waiting += row.Waiting;
            profiles[profile] = total;
            report.AppendLine($"{stats.Name} (tier {profile.SizeTier}, slope {profile.MaximumSlopeDegrees}°, radius {stats.Footprint:F3}): start/end {start[i]:N0}/{end[i]:N0} · {DescribeUnit(row)}");
            report.AppendLine($"  Moved {row.Moved:N0} · combat holds {row.Held:N0} · clipped/fully blocked {row.Clipped:N0}/{row.Blocked:N0} · direct/following/pending or queue full/clearance exit {row.Direct:N0}/{row.Following:N0}/{row.Waiting:N0}/{row.Recovery:N0}");
        }
        foreach (var (profile, row) in profiles.OrderByDescending(p => p.Value.Ticks))
            report.AppendLine($"Tier {profile.Tier}, slope {profile.Slope}°: {DescribeUnit(row)} · moved {row.Moved:N0}, clipped {row.Clipped:N0}, waiting {row.Waiting:N0}");
        report.AppendLine($"\nNormal separation corrections attempted/clipped/rejected/applied {separation[0]:N0}/{separation[1]:N0}/{separation[0] - separation[2]:N0}/{separation[2]:N0}");
        report.AppendLine($"Separation field selections {separationFieldCalls:N0} · {separationFieldSamples:N0} samples · {Ms(separationFieldTicks):F3} sampled ms · {Ms(separationFieldTicks) * MovementStride / tickCount:F3} estimated ms/tick");
        report.AppendLine($"Observed movement permission profiles {profiles.Count:N0} · field snapshots connected {geometryRevisions:N0} (includes initial field when present)");
        report.AppendLine(field?.DescribeDeepGeometry(profiles.Keys) ?? "No movement obstacle field at capture end.");
        report.AppendLine("Bounds counts treat a paired airborne XZ slab check as one node test. Prunes include bounds misses, empty insets and best-hit pruning.");
        report.AppendLine("Counts cover instrumented battle-thread requests. Unit rows cover the shared voluntary pass and its nested queries; guards, hard separation, trampling, and route jobs may contribute elsewhere.");
        report.AppendLine("Phase visits count entering measured blocks, including branches whose optional subsystem is absent. Eligibility is measured after the outer live/ground filter.");
        report.AppendLine("Holds are combat-position early exits. Movement counts final position changes in the voluntary pass. Clip blocks mean the obstacle result equaled the start, before later modifiers. Recovery counts router clearance-exit outcomes.");
        report.AppendLine($"Repeat observations use exact inputs and immutable field identity, with an {recent.Length:N0}-slot lossy table and an {RepeatWindow}-tick window. Rates are observed lower bounds; no approximate matching or cache safety inference.");
        report.AppendLine("Geometry counts are per visited node and per exact leaf test, not per primitive inside a rounded-box test. Leaf sources describe tests/hits; no per-source CPU is inferred. Bridges and barricades do not have separate BVH provenance.");
        report.AppendLine("Deep timing includes collection overhead, which was not isolated. Use Shift+F6 for normal FPS comparisons.");
        return report.ToString();
    }

    private string DescribeUnit(UnitTotals row) =>
        $"avg active {row.Active / (double)Math.Max(1, movementPasses):F1} · move requests {row.Requests:N0} · " +
        $"estimated movement {Ms(row.Ticks) * MovementStride:F3} ms ({(row.Active == 0 ? 0 : Ms(row.Ticks) * MovementStride * 1000 / row.Active):F2} µs/active unit-visit) · " +
        $"queries {row.Queries:N0}, {row.QuerySamples:N0} timed, {Ms(row.QueryTicks):F3} sampled ms";

    internal sealed class CompositePopulation
    {
        private readonly int[] counts = new int[256];
        internal CompositePopulation(UnitState units)
        {
            for (int id = 0; id < units.Count; id++)
                if (units.IsCombatant(id) && !units.IsAirborne(id)) counts[units.Type[id]]++;
        }
        internal int this[int type] => counts[type];
    }
}
