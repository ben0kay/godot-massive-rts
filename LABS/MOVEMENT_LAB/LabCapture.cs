// Aggregates timed phases and quality snapshots for real-time or simulation-only reports.
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace MassiveRts.MovementLab;

internal enum LabPhase { Grid, Target, Engage, Navigate, Avoid, Move, Clearance, Separate, CombatAndProgress, SeparateMovement, Render, Count }

internal sealed class LabCapture(string settings, LabUnits simulation, long skippedAtStart, bool detailed, bool simOnly = false, bool overlapQuality = false)
{
    private readonly long startTick = simulation.Ticks;
    private readonly int startAlive = simulation.Alive;
    private readonly long startCrossings = simulation.Units.Sum(unit => unit.Crossings);
    private readonly double startDistance = simulation.Units.Sum(unit => unit.ProfiledDistance);
    private readonly double[] phases = new double[(int)LabPhase.Count];
    private readonly long[] frameBins = new long[1001]; // 0.25 ms bins, last bin also holds frames >=250 ms.
    private double wallSeconds, worstFrame, cpuMs, peakTick, penetration, correction, sepGrid, sepClearance, sepScan, sepBounds;
    private long frames, candidates, overlaps, budgetHits, blockedCorrections;
    private long renderedStamp, probes, blockedForward, steered;
    private int crowdStallTicks, longestCrowdStall;
    private double predictiveGrid, physicalGrid;
    private long rejectedCandidates;
    private readonly long[] workerCandidates =
        detailed && simulation.Separation is LabOptimizedSeparation parallel && LabOptimizedSeparation.UsesParallelWorkers(parallel.Id)
            ? new long[parallel.WorkerLimit] : null;
    private LabOptimizedSeparation.ParallelTimings parallelTimings;
    private long avoidanceCandidates, predictions, cachedReuse, avoidanceBudgetHits;
    private readonly long captureStarted = Stopwatch.GetTimestamp();

    public long Stamp(LabPhase phase, long start)
    {
        if (!detailed) return start;
        long now = Stopwatch.GetTimestamp();
        phases[(int)phase] += Stopwatch.GetElapsedTime(start, now).TotalMilliseconds;
        return now;
    }

    // Measure each profiled tick with the same boundary for both the average and maximum.
    public static (int Ticks, double Ms) RunTicks(LabUnits units, int count, long limit, bool stopOnFinish, LabCapture capture)
    {
        int completed = 0;
        long batchStart = Stopwatch.GetTimestamp();
        double totalMs = 0;
        bool perTick = capture?.Detailed == true;
        for (; completed < count && units.Ticks < limit && (!stopOnFinish || !units.Finished); completed++)
        {
            long start = perTick ? Stopwatch.GetTimestamp() : 0;
            units.Step(capture);
            if (perTick)
            {
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                totalMs += ms;
                capture.peakTick = Math.Max(capture.peakTick, ms);
            }
        }
        if (!perTick && completed != 0) totalMs = Stopwatch.GetElapsedTime(batchStart).TotalMilliseconds;
        if (capture != null) capture.cpuMs += totalMs;
        return (completed, totalMs);
    }

    public void StartRendered()
    {
        renderedStamp = Stopwatch.GetTimestamp();
    }

    public void RenderedFrame(double rendererMs)
    {
        long now = Stopwatch.GetTimestamp();
        if (renderedStamp == 0) renderedStamp = now;
        double seconds = Stopwatch.GetElapsedTime(renderedStamp, now).TotalSeconds;
        renderedStamp = now;
        wallSeconds += seconds;
        phases[(int)LabPhase.Render] += rendererMs;
        worstFrame = Math.Max(worstFrame, seconds);
        frameBins[Math.Min(frameBins.Length - 1, (int)(seconds * 4000))]++;
        frames++;
    }

    public void CrowdProgress(int intending, int progressing, int alive)
    {
        // Exclude stationary formations and late battles with very few surviving soldiers.
        bool stalled = intending >= 32 && intending * 2 >= alive && progressing * 10 < intending;
        crowdStallTicks = stalled ? crowdStallTicks + 1 : 0;
        longestCrowdStall = Math.Max(longestCrowdStall, crowdStallTicks);
    }

    public void Contact(ILabSeparationMetrics solver)
    {
        if (!detailed) return;
        candidates += solver.Candidates;
        overlaps += solver.Overlaps;
        budgetHits += solver.BudgetHits;
        penetration += solver.PenetrationSum;
        correction += solver.Correction;
        blockedCorrections += solver.Blocked;
        sepGrid += solver.GridMs;
        sepClearance += solver.ClearanceMs;
        peakPenetration = Math.Max(peakPenetration, solver.PeakPenetration);
        if (solver is LabOptimizedSeparation optimized)
        {
            sepScan += optimized.ScanMs;
            sepBounds += optimized.BoundsMs;
            rejectedCandidates += optimized.RejectedCandidates;
            if (workerCandidates != null) RecordParallel(optimized);
        }
        if (solver is LabDirectionalSeparation directional)
        {
            probes += directional.Probes;
            blockedForward += directional.BlockedForward;
            steered += directional.Steered;
        }
        else if (solver is LabPredictiveSeparation predictive)
        {
            predictiveGrid += predictive.AvoidanceGridMs;
            physicalGrid += predictive.PhysicalGridMs;
            avoidanceCandidates += predictive.AvoidanceCandidates;
            predictions += predictive.PredictedCollisions;
            cachedReuse += predictive.CachedReuse;
            avoidanceBudgetHits += predictive.AvoidanceBudgetHits;
        }
    }
    private void RecordParallel(LabOptimizedSeparation solver)
    {
        var stats = solver.ParallelStats;
        parallelTimings.PartitionMs += stats.PartitionMs;
        parallelTimings.ClearMs += stats.ClearMs;
        parallelTimings.DispatchMs += stats.DispatchMs;
        parallelTimings.JoinMs += stats.JoinMs;
        parallelTimings.ReductionMs += stats.ReductionMs;
        parallelTimings.LongestScanMs += stats.LongestScanMs;
        parallelTimings.ParallelPasses += stats.ParallelPasses;
        parallelTimings.SerialPasses += stats.SerialPasses;
        parallelTimings.PeakWorkers = Math.Max(parallelTimings.PeakWorkers, stats.PeakWorkers);
        parallelTimings.PeakImbalance = Math.Max(parallelTimings.PeakImbalance, stats.PeakImbalance);
        var counts = solver.WorkerCandidates;
        for (int i = 0; i < counts.Length; i++) workerCandidates[i] += counts[i];
    }

    private void ReportParallel(StringBuilder output, LabOptimizedSeparation solver, double ticks)
    {
        string configured = solver.ConfiguredWorkers == 0 ? "Automatic" : solver.ConfiguredWorkers.ToString();
        output.AppendLine($"A.3 workers {configured} configured · {solver.WorkerLimit} available for this run (includes sim thread)");
        if (workerCandidates == null) return;
        var s = parallelTimings;
        output.AppendLine($"A.3 effective workers: peak {s.PeakWorkers} · serial passes {s.SerialPasses:N0} · parallel passes {s.ParallelPasses:N0}");
        output.AppendLine($"A.3 worker candidates (worker 1 is sim thread): {string.Join(" / ", workerCandidates.Select(count => count.ToString("N0")))}");
        output.AppendLine($"A.3 peak workload imbalance (busiest / mean candidates in a pass) {s.PeakImbalance:F2}×");
        output.AppendLine($"A.3 partition / buffer clear / reduction {s.PartitionMs / ticks:F3} / {s.ClearMs / ticks:F3} / {s.ReductionMs / ticks:F3} ms/tick");
        output.AppendLine($"A.3 dispatch / join {s.DispatchMs / ticks:F3} / {s.JoinMs / ticks:F3} ms/tick (inside scan elapsed)");
        output.AppendLine($"A.3 longest worker scan per pass, summed over passes {s.LongestScanMs / ticks:F3} ms/tick (worker wall time)");
    }

    private float peakPenetration;
    public bool Detailed => detailed;

    public string Report(LabUnits end, long skipped)
    {
        long ticks = end.Ticks - startTick;
        double divisor = Math.Max(1, ticks);
        double elapsed = simOnly ? Stopwatch.GetElapsedTime(captureStarted).TotalSeconds : wallSeconds;
        double seconds = Math.Max(.000001, elapsed);
        var output = new StringBuilder($"MOVEMENT LAB · {(simOnly ? "simulation-only" : "rendered")} · {elapsed:F2} s wall\n");
        output.AppendLine(settings).AppendLine($"Deployment {end.Fingerprint} · alive {startAlive:N0} → {end.Alive:N0}");
        output.AppendLine($"Ticks {startTick:N0} → {end.Ticks:N0} · {ticks * LabUnits.StepSeconds:F2} s simulated");
        if (!simOnly)
        {
            long wanted = Math.Max(1, (long)Math.Ceiling(frames * .01));
            long tail = 0;
            double sum = 0;
            for (int i = frameBins.Length - 1; i >= 0 && tail < wanted; i--)
            {
                long take = Math.Min(frameBins[i], wanted - tail);
                tail += take;
                sum += take * (i + .5) * .25;
            }
            output.AppendLine($"FPS avg {frames / seconds:F1} · approx 1% low {1000 * tail / Math.Max(.001, sum):F1} · worst frame {worstFrame * 1000:F2} ms");
            output.AppendLine($"Achieved {ticks / seconds:F1} Hz · {skipped - skippedAtStart:N0} skipped");
        }
        output.AppendLine($"Simulation elapsed on sim thread {cpuMs / divisor:F3} ms/tick");
        if (end.Separation is LabOptimizedSeparation parallel && LabOptimizedSeparation.UsesParallelWorkers(parallel.Id))
            ReportParallel(output, parallel, divisor);
        if (detailed)
        {
            output.AppendLine($"Max measured simulation tick {peakTick:F3} ms · phase elapsed ms/tick:");
            double assigned = 0;
            for (int i = 0; i < (int)LabPhase.Render; i++)
            {
                assigned += phases[i];
                output.AppendLine($"  {(LabPhase)i}: {phases[i] / divisor:F3}");
            }
            output.AppendLine($"  Unattributed sim time: {Math.Max(0, cpuMs - assigned) / divisor:F3}");
            if (!simOnly) output.AppendLine($"Render sync CPU {phases[(int)LabPhase.Render] / Math.Max(1, frames):F3} ms/frame (outside simulation)");
            if (end.Separation != null)
            {
                double total = phases[(int)LabPhase.Separate] + phases[(int)LabPhase.SeparateMovement];
                output.AppendLine($"Total separation elapsed {total / divisor:F3} ms/tick · " +
                    $"nested occupancy/grid / terrain clearance {sepGrid / divisor:F3} / {sepClearance / divisor:F3} ms/tick");
                if (end.Separation is LabOptimizedSeparation optimized)
                {
                    output.AppendLine($"Nested collision scan and response elapsed {sepScan / divisor:F3} ms/tick");
                    if (optimized.Id == LabOptimizedSeparation.A2Id)
                        output.AppendLine($"Nested cell bounds and rejection-mask CPU {sepBounds / divisor:F3} ms/tick (range filtering included in scan)");
                    output.AppendLine($"Potential candidates (within original budget) {candidates:N0} · group-rejected {rejectedCandidates:N0} · " +
                        $"individual pair checks {candidates - rejectedCandidates:N0}");
                }
                if (end.Separation is LabDirectionalSeparation)
                    output.AppendLine($"Directional probes {probes:N0} · occupant checks {candidates:N0} · " +
                        $"probe budget hits {budgetHits:N0} · blocked forward {blockedForward:N0} · steering adjustments {steered:N0}");
                else if (end.Separation is LabSoftRepulsion)
                {
                    output.AppendLine($"Steering CPU {phases[(int)LabPhase.SeparateMovement] / divisor:F3} ms/tick · " +
                        $"contact correction CPU {phases[(int)LabPhase.Separate] / divisor:F3} ms/tick");
                    output.AppendLine($"Neighbor candidates {candidates:N0} · budget hits {budgetHits:N0} · " +
                        $"significant contact observations {overlaps:N0}");
                    output.AppendLine($"Mean / max observed contact depth {penetration / Math.Max(1, overlaps):F3} / {peakPenetration:F3}");
                }
                else if (end.Separation is LabPredictiveSeparation)
                {
                    output.AppendLine($"Predictive avoidance CPU {phases[(int)LabPhase.SeparateMovement] / divisor:F3} ms/tick · " +
                        $"physical correction CPU {phases[(int)LabPhase.Separate] / divisor:F3} ms/tick");
                    output.AppendLine($"Avoidance-only / physical grid CPU {predictiveGrid / divisor:F3} / {physicalGrid / divisor:F3} ms/tick " +
                        "(nested; shared targeting grid reported in Grid)");
                    output.AppendLine($"Avoidance candidates {avoidanceCandidates:N0} · predicted contacts {predictions:N0} · " +
                        $"cached steering reuses {cachedReuse:N0} · avoidance budget hits {avoidanceBudgetHits:N0}");
                    output.AppendLine($"Physical pair candidates {candidates:N0} · overlaps observed {overlaps:N0} · " +
                        $"physical budget hits {budgetHits:N0}\n" +
                        $"Mean / max observed penetration {penetration / Math.Max(1, overlaps):F3} / {peakPenetration:F3}");
                }
                else
                    output.AppendLine($"Collision pair candidates {candidates:N0} · overlaps observed {overlaps:N0} · budget hits {budgetHits:N0}\n" +
                        $"Mean / max observed penetration {penetration / Math.Max(1, overlaps):F3} / {peakPenetration:F3}");
                output.AppendLine($"Correction applied {correction:F2} world units · terrain-clipped corrections {blockedCorrections:N0}");
            }
        }

        int moving = 0, stationary = 0, holding = 0, attacking = 0, inRange = 0, obstructed = 0, waiting = 0, stuck = 0, reached = 0;
        long rangeTicks = 0, crossings = 0, targets = 0;
        double displacement = 0, accumulatedDistance = 0;
        foreach (ref readonly var u in end.Units.AsSpan())
        {
            crossings += u.Crossings;
            accumulatedDistance += u.ProfiledDistance;
            targets += Math.Max(0, u.TargetChanges - 1);
            if (u.FirstRangeTick >= 0) { reached++; rangeTicks += u.FirstRangeTick; }
            if (u.Health <= 0) continue;
            if (u.StationaryDuration > 0) stationary++; else moving++;
            if (u.Engagement == LabEngagement.Holding) holding++;
            if (u.Engagement == LabEngagement.Attacking) attacking++;
            if (u.InWeaponRange) inRange++;
            if (u.ObstructedDuration > 0) obstructed++;
            if (u.Engagement == LabEngagement.WaitingForNavigation) waiting++;
            if (u.Engagement == LabEngagement.Stuck) stuck++;
            displacement += u.Displacement.Length();
        }
        output.AppendLine($"Final moving {moving:N0} · stationary {stationary:N0} · holding {holding:N0} · in range {inRange:N0} · attacking {attacking:N0}");
        output.AppendLine($"Obstructed {obstructed:N0} · route wait {waiting:N0} · stuck {stuck:N0} · final mean displacement {displacement / Math.Max(1, end.Alive):F4}");
        output.AppendLine($"Since spawn: target replacements {targets:N0} · mean time to first range {(reached == 0 ? "—" : $"{rangeTicks * LabUnits.StepSeconds / reached:F2} s ({reached:N0} reached)")}");
        if (detailed)
        {
            output.AppendLine($"Longest crowd stall {longestCrowdStall * LabUnits.StepSeconds:F2} s " +
                "(at least 32 units and half the army trying to move, fewer than 10% progressing)");
            long crossed = crossings - startCrossings;
            double simulationSeconds = Math.Max(.001, ticks * LabUnits.StepSeconds);
            output.AppendLine($"Centre-line crossings {crossed:N0} ({crossed / simulationSeconds:F2}/sim s) · " +
                $"mean distance per initial unit {(accumulatedDistance - startDistance) / end.Units.Length:F2}");
        }
        if (overlapQuality) output.AppendLine(LabOverlapQuality.Measure(end));
        return output.ToString().TrimEnd();
    }
}
