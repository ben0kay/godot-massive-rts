// Accumulates the benchmark's raw HUD profiling counters over a recording.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Godot;

namespace MassiveRts;

public partial class BenchmarkArena
{
    private enum CaptureMetric
    {
        MoveTicks, MoveMs, SidestepTicks, HoldTicks, RunUpMs, Sidesteps, BlockedSidesteps,
        GroundMs, GroundSamples, GridMs, CombatMs, RenderMs, UploadMs, Syncs, Dense, Sparse, Writes,
        LocalQueries, LocalTicks, PursuitTicks, PursuitBuildTicks, Caps, ReplacementSteps, DeferredReplacements,
        PursuitDeferrals, DelayDeferrals, Nearby, NearbyWithoutLocal, SightTraces, SightCacheHits,
        Live, Scheduled = Live + 3, Replacement = Scheduled + 3,
        Causes = Replacement + 3,
        RouteHits = Causes + 15, RouteMisses, Built, Failed, Waits, Stalls, QueueFull, Shared, Corridors, Waypoints, FinishReuse,
        RefinementStarts, RefinementSolves, RefinementLimited, RefinementPops, Graphs, GraphMs, OrdinaryTicks, RefinementTicks,
        Count
    }

    private sealed class DetailedRecording
    {
        internal readonly double[] Baseline = new double[(int)CaptureMetric.Count];
        internal readonly double[] Total = new double[(int)CaptureMetric.Count];
        internal readonly ObstacleField.CaptureQueries Obstacles = new();
        internal readonly RefinementCapture Refinement = new();
        internal readonly Dictionary<string, int> RefreshReasons = new();
        internal ObstacleField MovementField, BaseField, SightField;
        internal SpatialGrid Grid;
        internal bool PreviousGridCapture;
        internal bool HadTargetProfiler, HadRouteProfiler, HadObstacleProfiler;
        internal bool ManualMovementAtStart, ManualObstaclesAtStart, ManualTargetingAtStart;
        internal int LongestCompletedWait;
        internal double FieldMs, RouterMs;
        internal long SeparationPairs, SeparationCaps, SeparationCandidates, SoldierPasses;
        internal readonly EngineAggregate[] Engine = new EngineAggregate[6];
    }

    private struct EngineAggregate
    {
        internal double Total, Peak;
        internal int Count;

        internal void Add(double value)
        {
            if (!double.IsFinite(value) || value <= 0) return;
            Total += value;
            Peak = Math.Max(Peak, value);
            Count++;
        }

        internal string Describe(string unit) => Count == 0 ? "unavailable" :
            $"{Total / Count:F2} / {Peak:F2} {unit} avg / peak ({Count:N0} samples)";
    }

    private readonly record struct EngineProfile(double Cpu, double Gpu, double Draws, double Objects, double Managed, double Static);

    private EngineProfile ReadEngineProfile()
    {
        var viewport = GetViewport().GetViewportRid();
        return new(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport),
            RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport),
            Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
            Performance.GetMonitor(Performance.Monitor.RenderTotalObjectsInFrame),
            GC.GetTotalMemory(false) / 1048576.0,
            Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576.0);
    }

    private static void SampleCaptureEngine(DetailedRecording capture, EngineProfile sample)
    {
        capture.Engine[0].Add(sample.Cpu);
        capture.Engine[1].Add(sample.Gpu);
        capture.Engine[2].Add(sample.Draws);
        capture.Engine[3].Add(sample.Objects);
        capture.Engine[4].Add(sample.Managed);
        capture.Engine[5].Add(sample.Static);
    }

    private void ConnectCaptureFields()
    {
        if (recording is not { } active) return;
        var detail = active.Details;
        if (detail.MovementField == obstacles && detail.BaseField == baseMovementObstacles && detail.SightField == BattleSight) return;
        SetCaptureFields(detail, null);
        active.Deep?.GeometryChanged();
        detail.MovementField = obstacles;
        detail.BaseField = baseMovementObstacles;
        detail.SightField = BattleSight;
        detail.HadObstacleProfiler |= detail.MovementField != null || detail.BaseField != null || detail.SightField != null;
        SetCaptureFields(detail, detail.Obstacles);
    }

    private static void SetCaptureFields(DetailedRecording detail, ObstacleField.CaptureQueries capture)
    {
        detail.MovementField?.SetQueryCapture(capture);
        detail.BaseField?.SetQueryCapture(capture);
        detail.SightField?.SetQueryCapture(capture);
    }

    private void StartDetailedCapture(DetailedRecording detail)
    {
        detail.ManualMovementAtStart = panel.ProfileMovement;
        detail.ManualObstaclesAtStart = panel.ProfileObstacles;
        detail.ManualTargetingAtStart = grid?.ProfileTargeting == true;
        ConnectCaptureGrid(detail);
        if (navigation != null)
        {
            navigation.CaptureLongestCompletedWait = 0;
            navigation.CaptureRouting = true;
            if (navigation.CorridorCertificates is { } corridors) corridors.CaptureTiming = true;
            if (navigation.Connectivity is { } connectivity) connectivity.CaptureTiming = true;
            navigation.SetRefinementCapture(detail.Refinement);
            detail.HadRouteProfiler = true;
        }
        ConnectCaptureFields();
        ReadDetailedCounters(detail.Baseline);
        SampleCaptureEngine(detail, ReadEngineProfile());
    }

    private void ConnectCaptureGrid(DetailedRecording detail)
    {
        detail.Grid = grid;
        if (grid == null) return;
        detail.PreviousGridCapture = grid.CaptureTargeting;
        grid.CaptureTargeting = true;
        detail.HadTargetProfiler = true;
    }

    private void SetBattleSpatialGrid(SpatialGrid replacement)
    {
        if (recording?.Details is not { } detail)
        {
            grid = replacement;
            return;
        }

        AccumulateDetailedCapture();
        if (detail.Grid != null) detail.Grid.CaptureTargeting = detail.PreviousGridCapture;
        grid = replacement;
        ConnectCaptureGrid(detail);
        ReadDetailedCounters(detail.Baseline);
    }

    private void EndDetailedCapture(DetailedRecording detail)
    {
        detail.Obstacles.Active = false;
        SetCaptureFields(detail, null);
        if (detail.Grid != null) detail.Grid.CaptureTargeting = detail.PreviousGridCapture;
        if (navigation != null)
        {
            navigation.SetRefinementCapture(null);
            navigation.CaptureRouting = false;
            if (navigation.CorridorCertificates is { } corridors) corridors.CaptureTiming = false;
            if (navigation.Connectivity is { } connectivity) connectivity.CaptureTiming = false;
        }
    }

    private void CancelPerformanceRecording()
    {
        if (recording is not { } active) return;
        EndDetailedCapture(active.Details);
        if (units?.Engagement != null) units.Engagement.Recording = active.PreviousEngagementRecording;
        recording = null;
        ReleaseRecordingIndicator();
    }

    private void AccumulateDetailedCapture()
    {
        if (recording?.Details is not { } detail) return;
        Span<double> current = stackalloc double[(int)CaptureMetric.Count];
        ReadDetailedCounters(current);
        for (int i = 0; i < current.Length; i++)
            detail.Total[i] += current[i] - detail.Baseline[i];
        current.CopyTo(detail.Baseline);
        detail.LongestCompletedWait = Math.Max(detail.LongestCompletedWait, navigation?.CaptureLongestCompletedWait ?? 0);
    }

    private void ReadDetailedCounters(Span<double> values)
    {
        values.Clear();
        int index = 0;
        values[index++] = movementProfile.Ticks;
        values[index++] = movementProfile.TotalMilliseconds;
        values[index++] = movementProfile.SidestepTicks;
        values[index++] = movementProfile.HoldTicks;
        values[index++] = movementProfile.RunUpMilliseconds;
        values[index++] = movementProfile.SidestepCalls;
        values[index++] = movementProfile.BlockedSidesteps;
        values[index++] = groundingMs;
        values[index++] = groundSamples;
        values[index++] = gridMs;
        values[index++] = combatMs;
        values[index++] = renderMs;
        values[index++] = armyUploadMs;
        values[index++] = measuredSyncs;
        values[index++] = denseUploads;
        values[index++] = sparseUploads;
        values[index++] = changedWrites;

        if (grid != null)
        {
            values[index++] = grid.LocalSearchQueries;
            values[index++] = grid.LocalSearchTicks;
            values[index++] = grid.PursuitSearchTicks;
            values[index++] = grid.PursuitBuildTicks;
            values[index++] = grid.ProfiledLocalQueryCaps;
            values[index++] = grid.ReplacementBudgetExhaustedSteps;
            values[index++] = grid.DeferredReplacements;
            values[index++] = grid.PursuitBudgetDeferrals;
            values[index++] = grid.PursuitDelayDeferrals;
            values[index++] = grid.NearbyPursuitResults;
            values[index++] = grid.NearbyPursuitResultsWithoutLocalSearch;
            values[index++] = units?.BlockedSight?.Queries ?? 0;
            values[index++] = units?.BlockedSight?.Hits ?? 0;
            for (int reason = 0; reason < (int)PursuitReason.Preparation; reason++)
                WritePursuitSample(values, ref index, grid.PursuitTiming((PursuitReason)reason));
            for (int cause = 0; cause < 5; cause++)
                WritePursuitSample(values, ref index, grid.ScheduledPursuitTiming((ScheduledPursuitCause)cause));
        }
        if (navigation == null) return;
        index = (int)CaptureMetric.RouteHits;
        values[index++] = navigation.CacheHits;
        values[index++] = navigation.CacheMisses;
        values[index++] = navigation.RoutesBuilt;
        values[index++] = navigation.FailedRoutes;
        values[index++] = navigation.RouteWaits;
        values[index++] = navigation.CachedRouteStalls;
        values[index++] = navigation.QueueFullWaits;
        values[index++] = navigation.CaptureSharedHits;
        values[index++] = navigation.CorridorReuses;
        values[index++] = navigation.WaypointReuses;
        values[index++] = navigation.CaptureFinishReuses;
        values[index++] = navigation.RefinementsStarted;
        values[index++] = navigation.RefinementsResolved;
        values[index++] = navigation.RefinementsLimited;
        values[index++] = navigation.CaptureRefinementPops;
        values[index++] = navigation.CaptureGraphBuilds;
        values[index++] = navigation.CaptureGraphBuildMs;
        values[index++] = navigation.CaptureOrdinaryTicks;
        values[index] = navigation.CaptureRefinementTicks;
    }

    private static void WritePursuitSample(Span<double> values, ref int index, PursuitSample sample)
    {
        values[index++] = sample.Queries;
        values[index++] = sample.SearchTicks;
        values[index++] = sample.ChangedTargets;
    }

    private long BeginCapturedRouterReplacement()
    {
        if (recording == null) return 0;
        SampleCaptureQueue();
        AccumulateDetailedCapture();
        return Stamp();
    }

    private void EndCapturedRouterReplacement(long started, string reason)
    {
        if (started == 0 || recording?.Details is not { } detail) return;
        detail.RouterMs += Elapsed(started);
        Array.Clear(detail.Baseline, (int)CaptureMetric.RouteHits, (int)CaptureMetric.Count - (int)CaptureMetric.RouteHits);
        if (navigation == null) return;
        detail.HadRouteProfiler = navigation.CaptureRouting = true;
        navigation.SetRefinementCapture(detail.Refinement);
        detail.RefreshReasons[reason] = detail.RefreshReasons.GetValueOrDefault(reason) + 1;
    }

    private static string DescribeDetailedCapture(BattleRecording capture, float tickSeconds)
    {
        var d = capture.Details;
        double frames = Math.Max(1, capture.Frames), ticks = Math.Max(1, capture.Steps);
        double simSeconds = capture.Steps * tickSeconds;
        double msPerStamp = 1000.0 / Stopwatch.Frequency;
        double V(CaptureMetric metric) => d.Total[(int)metric];
        string Cpu(double ms) => $"total {ms:F3} ms · {ms / frames:F3} ms/frame · {ms / ticks:F3} ms/sim tick";
        var report = new StringBuilder();
        report.AppendLine("CPU subsystem detail");
        report.AppendLine($"Movement {Cpu(capture.Total.Movement)}");
        report.AppendLine($"Separation {Cpu(capture.Total.Separation)}");
        report.AppendLine($"Grid rebuild {Cpu(V(CaptureMetric.GridMs))}");
        report.AppendLine($"Targeting {Cpu(capture.Total.Targeting)}");
        report.AppendLine($"Combat {Cpu(V(CaptureMetric.CombatMs))}");
        report.AppendLine($"Projectiles {Cpu(capture.Total.Projectiles)}");
        report.AppendLine($"Queued route work {Cpu(capture.Total.Routing)}");

        report.AppendLine("\nMovement breakdown · ms/simulation tick");
        double moveTicks = V(CaptureMetric.MoveTicks);
        if (moveTicks == 0) report.AppendLine("Movement breakdown unavailable · no profiled movement ticks");
        else
        {
            double sampleScale = MovementProfile.SampleStride * msPerStamp / moveTicks;
            double sidestep = V(CaptureMetric.SidestepTicks) * sampleScale;
            double hold = V(CaptureMetric.HoldTicks) * sampleScale;
            double runUp = V(CaptureMetric.RunUpMs) / moveTicks;
            report.AppendLine($"Sidestep ~{sidestep:F3} · melee hold ~{hold:F3} · cavalry run-up {runUp:F3} · remaining ~{Math.Max(0, V(CaptureMetric.MoveMs) / moveTicks - sidestep - hold - runUp):F3}");
            report.AppendLine($"Sampled sidestep calls / blocked {V(CaptureMetric.Sidesteps):N0} / {V(CaptureMetric.BlockedSidesteps):N0} · 1/{MovementProfile.SampleStride} stride");
        }
        report.AppendLine($"Grounding {V(CaptureMetric.GroundMs) / ticks:F3} ms/tick · {V(CaptureMetric.GroundSamples):N0} samples");
        report.AppendLine(d.SoldierPasses == 0 ? "Normal separation pair / candidate detail unavailable" :
            $"Separation pairs / caps {d.SeparationPairs:N0} / {d.SeparationCaps:N0} · candidates per soldier/pass {d.SeparationCandidates / (double)d.SoldierPasses:F2}");

        report.AppendLine("\nObstacle queries · sampled estimates, nested costs overlap");
        if (!d.HadObstacleProfiler) report.AppendLine("Obstacle profiling unavailable · no live movement or sight field");
        else
        {
            foreach (ObstacleField.Query query in Enum.GetValues<ObstacleField.Query>())
            {
                var sample = d.Obstacles.Samples[(int)query];
                string rate = simSeconds > 0 ? $"{sample.Calls / simSeconds:N0}/sim sec" : "rate unavailable";
                string time = sample.Timed > 0
                    ? $"{sample.Ticks * msPerStamp * 1000 / sample.Timed:F2} µs/sample · ~{sample.Ticks * msPerStamp * sample.Calls / sample.Timed:F3} ms aggregate"
                    : "timing unavailable";
                report.AppendLine($"{query}: {sample.Calls:N0} calls · {rate} · {sample.Timed:N0} timed · {time}");
            }
            report.AppendLine($"LOS checks / blocked {d.Obstacles.Samples[(int)ObstacleField.Query.Sight].Calls:N0} / {d.Obstacles.LosBlocked:N0} · clipped moves {d.Obstacles.MovesClipped:N0}");
        }

        report.AppendLine("\nNavigation and routing");
        if (!d.HadRouteProfiler) report.AppendLine("Router detail unavailable · no live route planner");
        else
        {
            report.AppendLine($"Cache hit / miss {V(CaptureMetric.RouteHits):N0} / {V(CaptureMetric.RouteMisses):N0} · built / failed {V(CaptureMetric.Built):N0} / {V(CaptureMetric.Failed):N0}");
            report.AppendLine($"Waits / cached stalls / queue full {V(CaptureMetric.Waits):N0} / {V(CaptureMetric.Stalls):N0} / {V(CaptureMetric.QueueFull):N0} · longest completed wait {d.LongestCompletedWait:N0} router updates");
            report.AppendLine($"Shared / corridor / waypoint / finish reuse {V(CaptureMetric.Shared):N0} / {V(CaptureMetric.Corridors):N0} / {V(CaptureMetric.Waypoints):N0} / {V(CaptureMetric.FinishReuse):N0}");
            report.AppendLine($"Ordinary search {Cpu(V(CaptureMetric.OrdinaryTicks) * msPerStamp)}");
            report.AppendLine($"Refinement search {Cpu(V(CaptureMetric.RefinementTicks) * msPerStamp)} · starts / solves / inconclusive {V(CaptureMetric.RefinementStarts):N0} / {V(CaptureMetric.RefinementSolves):N0} / {V(CaptureMetric.RefinementLimited):N0} · pops {V(CaptureMetric.RefinementPops):N0}");
            report.AppendLine($"Graph construction {V(CaptureMetric.Graphs):N0} · {Cpu(V(CaptureMetric.GraphMs))}");
        }
        int refreshes = 0;
        foreach (int count in d.RefreshReasons.Values) refreshes += count;
        report.AppendLine($"Obstacle field refresh {Cpu(d.FieldMs)} · router replacement {Cpu(d.RouterMs)} · {refreshes:N0} live refreshes");
        foreach (var reason in d.RefreshReasons) report.AppendLine($"  {reason.Key} · {reason.Value:N0}");

        report.AppendLine().AppendLine(d.Refinement.Describe());
        report.AppendLine("\nTarget acquisition and pursuit");
        if (!d.HadTargetProfiler) report.AppendLine("Target profiling unavailable · no combat spatial grid");
        else
        {
            report.AppendLine($"Local searches {V(CaptureMetric.LocalQueries):N0} · caps {V(CaptureMetric.Caps):N0} · {Cpu(V(CaptureMetric.LocalTicks) * msPerStamp)}");
            report.AppendLine($"Long-range pursuit {Cpu(V(CaptureMetric.PursuitTicks) * msPerStamp)} · pursuit tree {Cpu(V(CaptureMetric.PursuitBuildTicks) * msPerStamp)}");
            Pursuit("Live refresh", CaptureMetric.Live, true);
            Pursuit("Scheduled acquisition", CaptureMetric.Scheduled);
            Pursuit("Extra replacement", CaptureMetric.Replacement);
            for (int cause = 0; cause < 5; cause++)
                Pursuit($"  {(ScheduledPursuitCause)cause}", (CaptureMetric)((int)CaptureMetric.Causes + cause * 3));
            report.AppendLine($"Replacement-cap steps {V(CaptureMetric.ReplacementSteps):N0} · replacements deferred {V(CaptureMetric.DeferredReplacements):N0} · pursuit cap / melee delay deferrals {V(CaptureMetric.PursuitDeferrals):N0} / {V(CaptureMetric.DelayDeferrals):N0}");
            report.AppendLine($"Nearby pursuit results {V(CaptureMetric.Nearby):N0} · without local search {V(CaptureMetric.NearbyWithoutLocal):N0} · sight traces / cache hits {V(CaptureMetric.SightTraces):N0} / {V(CaptureMetric.SightCacheHits):N0}");
        }

        report.AppendLine("\nRendering and memory");
        report.AppendLine($"Render sync {Cpu(V(CaptureMetric.RenderMs))} · army upload {Cpu(V(CaptureMetric.UploadMs))} · {V(CaptureMetric.Syncs):N0} syncs");
        report.AppendLine($"Dense / sparse uploads / changed writes {V(CaptureMetric.Dense):N0} / {V(CaptureMetric.Sparse):N0} / {V(CaptureMetric.Writes):N0}");
        report.AppendLine($"Viewport CPU {d.Engine[0].Describe("ms")} · GPU {d.Engine[1].Describe("ms")}");
        report.AppendLine($"Draw calls {d.Engine[2].Describe("calls")} · rendered objects {d.Engine[3].Describe("objects")}");
        report.AppendLine($"Managed memory {d.Engine[4].Describe("MiB")} · static memory {d.Engine[5].Describe("MiB")}");

        report.AppendLine("\nProfiling configuration and measurement limits");
        report.AppendLine($"Manual profiling at start · movement {d.ManualMovementAtStart} · obstacle {d.ManualObstaclesAtStart} · targeting {d.ManualTargetingAtStart}");
        report.AppendLine("Recording enabled movement sampling and obstacle sampling (1/64 per query kind), plus targeting and routing timers when those systems existed.");
        report.AppendLine("Viewport, render counts and memory are HUD-cadence snapshots. Preparation, unsampled obstacle APIs and the separate Fortress Defense scene are outside this capture.");
        report.AppendLine("Movement includes steering and engagement planning. Queue work includes graph construction and search. Router replacement can include eager graphs. Query and subsystem timings overlap and have profiling overhead.");
        return report.ToString().TrimEnd();

        void Pursuit(string label, CaptureMetric metric, bool changes = false)
        {
            int i = (int)metric;
            double calls = d.Total[i], ms = d.Total[i + 1] * msPerStamp;
            string delta = changes && calls > 0 ? $" · {d.Total[i + 2] / calls:P1} changed target" : "";
            report.AppendLine($"{label}: {calls:N0} searches · {ms:F3} ms total · {ms / ticks:F3} ms/tick{delta}");
        }
    }
}
