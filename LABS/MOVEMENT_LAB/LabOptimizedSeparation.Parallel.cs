// Runs Original SEP-A pair scanning on bounded thread-pool workers and reduces their corrections.
using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed partial class LabOptimizedSeparation
{
    private const int MinimumParallelUnits = 512;
    private const int CandidatesPerWorker = 4_000;
    private ScanWorker[] scanWorkers;
    private long[] workPrefix, workerCandidateCounts;
    private int pendingWorkers;
    private int requestedWorkers;

    internal struct ParallelTimings
    {
        public double PartitionMs, ClearMs, DispatchMs, JoinMs, LongestScanMs, ReductionMs, PeakImbalance;
        public int SerialPasses, ParallelPasses, PeakWorkers;
    }

    internal ParallelTimings ParallelStats;
    public int ConfiguredWorkers => requestedWorkers;
    public int WorkerLimit => scanWorkers.Length;
    public ReadOnlySpan<long> WorkerCandidates => workerCandidateCounts;

    // =========================================================
    private void InitializeWorkers(int capacity, int requested)
    {
        requestedWorkers = requested;
        int cpuCount = System.Environment.ProcessorCount;
        int limit = requested == 0 ? Math.Clamp(cpuCount - 2, 1, 4)
            : Math.Clamp(requested, 1, Math.Min(cpuCount, 8));
        if (capacity < MinimumParallelUnits) limit = 1;
        scanWorkers = new ScanWorker[limit];
        workerCandidateCounts = new long[limit];
        for (int i = 0; i < limit; i++)
            scanWorkers[i] = new ScanWorker(this, i == 0 ? corrections : new Vector2[capacity]);
        if (limit > 1) workPrefix = new long[capacity + 1];
    }

    // =========================================================
    // Weight each owner slot by its exact budgeted candidates plus one unit of loop overhead.
    private int PartitionWork(int alive)
    {
        scanWorkers[0].First = 0;
        scanWorkers[0].End = alive;
        if (scanWorkers.Length == 1 || alive < MinimumParallelUnits) return 1;

        long work = 0;
        for (int cell = 0; cell < cellCount; cell++)
        {
            int first = starts[cell], end = starts[cell + 1];
            if (first == end) continue;
            int nextEnd = starts[cell + 2];
            int rowCount = starts[cell + width + 2] - starts[cell + width - 1];
            for (int slot = first; slot < end; slot++)
                workPrefix[slot + 1] = work += 1 + CandidateCount(slot + 1, nextEnd, rowCount);
        }

        int count = (int)Math.Clamp((work - alive) / CandidatesPerWorker, 1L, scanWorkers.Length);
        int begin = 0;
        for (int i = 0; i < count - 1; i++)
        {
            long target = work * (i + 1) / count;
            int end = Array.BinarySearch(workPrefix, 0, alive + 1, target);
            if (end < 0) end = ~end;
            end = Math.Clamp(end, begin + 1, alive - (count - i - 1));
            scanWorkers[i].First = begin;
            scanWorkers[i].End = end;
            begin = end;
        }
        scanWorkers[count - 1].First = begin;
        scanWorkers[count - 1].End = alive;
        return count;
    }

    // =========================================================
    private void ScanParallel(int alive)
    {
        long start = Profile ? Stopwatch.GetTimestamp() : 0;
        int count = PartitionWork(alive);
        if (Profile)
        {
            ParallelStats.PartitionMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp();
        }
        for (int i = 0; i < count; i++) scanWorkers[i].Prepare(alive);
        if (Profile)
        {
            ParallelStats.ClearMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp();
        }

        if (count == 1) scanWorkers[0].Run();
        else DispatchAndJoin(count);

        if (Profile) ScanMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        for (int i = 0; i < count; i++)
        {
            if (scanWorkers[i].Failure is { } failure) ExceptionDispatchInfo.Throw(failure);
        }

        if (Profile) start = Stopwatch.GetTimestamp();
        if (count > 1)
        {
            if (version == Version.A31) ReduceBySlot(alive, count);
            else ReduceByWorker(alive, count);
        }
        if (!Profile) return;
        ParallelStats.ReductionMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        RecordWorkerStats(count);
    }

    // =========================================================
    private void ReduceByWorker(int alive, int count)
    {
        for (int worker = 1; worker < count; worker++)
        {
            var source = scanWorkers[worker].Corrections;
            for (int slot = 0; slot < alive; slot++) corrections[slot] += source[slot];
        }
    }

    // Keep the sum local and write once, adding lanes in the same order as A.3.
    private void ReduceBySlot(int alive, int count)
    {
        for (int slot = 0; slot < alive; slot++)
        {
            var sum = corrections[slot];
            for (int worker = 1; worker < count; worker++)
                sum += scanWorkers[worker].Corrections[slot];
            corrections[slot] = sum;
        }
    }

    // =========================================================
    private void DispatchAndJoin(int count)
    {
        // The worker array also serves as the gate. The pass is a synchronous scope:
        // every submitted item signals completion even when a worker fails.
        long stamp = Profile ? Stopwatch.GetTimestamp() : 0;
        try
        {
            lock (scanWorkers)
            {
                for (int i = 1; i < count; i++)
                {
                    if (ThreadPool.UnsafeQueueUserWorkItem(scanWorkers[i], preferLocal: false)) pendingWorkers++;
                    else scanWorkers[i].Run();
                }
            }
            if (Profile) ParallelStats.DispatchMs += Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
            scanWorkers[0].Run();
        }
        finally
        {
            if (Profile) stamp = Stopwatch.GetTimestamp();
            lock (scanWorkers)
                while (pendingWorkers != 0) Monitor.Wait(scanWorkers);
            if (Profile) ParallelStats.JoinMs += Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        }
    }

    private void RecordWorkerStats(int count)
    {
        if (count == 1) ParallelStats.SerialPasses++;
        else ParallelStats.ParallelPasses++;
        ParallelStats.PeakWorkers = Math.Max(ParallelStats.PeakWorkers, count);
        long total = 0, max = 0;
        double longest = 0;
        for (int i = 0; i < count; i++)
        {
            var worker = scanWorkers[i];
            workerCandidateCounts[i] += worker.Candidates;
            total += worker.Candidates;
            max = Math.Max(max, worker.Candidates);
            longest = Math.Max(longest, worker.ScanMs);
            Overlaps += worker.Overlaps;
            BudgetHits += worker.BudgetHits;
            PenetrationSum += worker.Penetration;
            PeakPenetration = Math.Max(PeakPenetration, worker.PeakPenetration);
        }
        Candidates += total;
        ParallelStats.LongestScanMs += longest;
        if (total > 0)
            ParallelStats.PeakImbalance = Math.Max(ParallelStats.PeakImbalance, (double)max * count / total);
    }

    private sealed class ScanWorker(LabOptimizedSeparation solver, Vector2[] corrections) : IThreadPoolWorkItem
    {
        public readonly Vector2[] Corrections = corrections;
        public int First, End;
        public long Candidates, Overlaps, BudgetHits;
        public double Penetration, ScanMs;
        public float PeakPenetration;
        public Exception Failure;

        public void Prepare(int alive)
        {
            Array.Clear(Corrections, 0, alive);
            Failure = null;
            if (!solver.Profile) return;
            Candidates = Overlaps = BudgetHits = 0;
            Penetration = ScanMs = PeakPenetration = 0;
        }

        public void RecordOverlap(float depth)
        {
            Overlaps++;
            Penetration += depth;
            PeakPenetration = Math.Max(PeakPenetration, depth);
        }

        public void Run()
        {
            long start = solver.Profile ? Stopwatch.GetTimestamp() : 0;
            try
            {
                if (solver.passOverPairs == null) solver.Scan<ParallelScan, SolidPairs>(this);
                else solver.Scan<ParallelScan, PassOverPairs>(this);
            }
            catch (Exception error) { Failure = error; }
            if (solver.Profile) ScanMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        public void Execute()
        {
            try { Run(); }
            finally
            {
                lock (solver.scanWorkers)
                {
                    if (--solver.pendingWorkers == 0) Monitor.Pulse(solver.scanWorkers);
                }
            }
        }
    }
}
