// Schedules the production pair scan and joins all worker-local results before applying corrections.
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using Godot;

namespace MassiveRts;

public sealed partial class SeparationSystem
{
    private const int MinimumParallelUnits = 512;
    private const int CandidatesPerLane = 4_000;
    internal const int MaxWorkers = 8;

    [InlineArray(MaxWorkers)]
    internal struct LaneCounts { private long first; }

    internal struct PassProfile
    {
        public double Grid, Partition, Clear, Scan, Dispatch, Join, Reduction, Apply, PeakImbalance;
        public int Serial, Parallel, Effective;
        public LaneCounts Candidates;
    }

    internal PassProfile LastPass;
    internal string ParallelFailure { get; private set; }
    internal SeparationBackend ActiveBackend =>
        ParallelFailure != null ? SeparationBackend.Original : requestedBackend;
    private SeparationBackend requestedBackend;
    private int requestedWorkers;
    private int workerLimit, pending;
    private Lane[] workers;
    private long[] workPrefix;

    internal bool MatchesRequest(SeparationBackend backend, int count) =>
        requestedBackend == backend && (backend == SeparationBackend.Original || requestedWorkers == count);

    internal static int NormalizeWorkers(int workers) => workers is 1 or 2 or 4 or 8 ? workers : 0;

    // Called only between simulation passes. Off and Hard release storage without clearing a failure latch.
    internal void ConfigureBackend(SeparationBackend backend, int count, bool applicable)
    {
        if (requestedBackend == SeparationBackend.Original && backend == SeparationBackend.Original) return;
        if (!MatchesRequest(backend, count))
        {
            requestedBackend = backend;
            requestedWorkers = count;
            ParallelFailure = null;
            ReleaseWorkers();
        }
        if (!applicable || backend != SeparationBackend.ParallelA3 || ParallelFailure != null)
        {
            ReleaseWorkers();
            return;
        }

        if (workerLimit != 0) return;
        int cpu = System.Environment.ProcessorCount;
        workerLimit = count == 0 ? Math.Clamp(cpu - 2, 1, 4) : Math.Clamp(count, 1, Math.Min(cpu, MaxWorkers));
    }

    private void ReleaseWorkers()
    {
        workerLimit = 0;
        workers = null;
        workPrefix = null;
    }

    private static double Milliseconds(long stamp) => Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;

    // Work weights use the original budgeted candidate counts, including candidates rejected by pair rules.
    private int SelectLanes(int alive, int budget, bool profile)
    {
        if (workerLimit <= 1 || alive < MinimumParallelUnits) return 1;
        long stamp = profile ? Stopwatch.GetTimestamp() : 0;
        workPrefix ??= new long[Capacity + 1];
        long work = 0;
        for (int c = 0; c < gridCells; c++)
        {
            int begin = cellStart[c], end = cellStart[c + 1];
            if (begin == end) continue;
            int nextEnd = cellStart[c + 2];
            int row = cellStart[c + gridWidth + 2] - cellStart[c + gridWidth - 1];
            for (int i = begin; i < end; i++)
                workPrefix[i + 1] = work += 1 + Math.Min(budget, nextEnd - i - 1 + row);
        }

        int count = (int)Math.Clamp((work - alive) / CandidatesPerLane, 1L, workerLimit);
        if (count > 1)
        {
            workers ??= new Lane[workerLimit];
            int first = 0;
            for (int i = 0; i < count; i++)
            {
                int end = alive;
                if (i < count - 1)
                {
                    end = Array.BinarySearch(workPrefix, 0, alive + 1, work * (i + 1) / count);
                    if (end < 0) end = ~end;
                    end = Math.Clamp(end, first + 1, alive - (count - i - 1));
                }
                workers[i] ??= new Lane(this, i == 0 ? default :
                    new Accumulator(new float[Capacity], new float[Capacity], new int[Capacity]));
                workers[i].First = first;
                workers[i].End = end;
                first = end;
            }
        }
        if (profile) LastPass.Partition += Milliseconds(stamp);
        return count;
    }

    private bool TryParallelScan(int count, int alive, float gap, int budget, int salt, bool profile)
    {
        PairStats previous = primary.Stats;
        long stamp = profile ? Stopwatch.GetTimestamp() : 0;
        for (int i = 1; i < count; i++)
        {
            var lane = workers[i];
            lane.Gap = gap;
            lane.Budget = budget;
            lane.Salt = salt;
            lane.Failure = null;
            lane.Output.Stats = default;
            if (yieldEnabled) lane.Output.Yield ??= new Vector2[Capacity];
            lane.Output.Clear(alive, yieldEnabled);
        }
        if (profile) LastPass.Clear += Milliseconds(stamp);

        Exception failure = null;
        long scanStart = profile ? Stopwatch.GetTimestamp() : 0;
        try
        {
            // A queued worker cannot signal until the pending count has been incremented.
            lock (workers)
            {
                for (int i = 1; i < count; i++)
                {
                    if (!ThreadPool.UnsafeQueueUserWorkItem(workers[i], preferLocal: false))
                        throw new InvalidOperationException("Could not queue a separation worker.");
                    pending++;
                }
            }
            if (profile) LastPass.Dispatch += Milliseconds(scanStart);
            ScanPairs<PartitionedScan>(gap, budget, salt, ref primary, 0, workers[0].End);
        }
        catch (Exception error) { failure = error; }
        finally
        {
            stamp = profile ? Stopwatch.GetTimestamp() : 0;
            lock (workers)
                while (pending != 0) Monitor.Wait(workers);
            if (profile) LastPass.Join += Milliseconds(stamp);
        }
        if (profile) LastPass.Scan += Milliseconds(scanStart);

        for (int i = 1; i < count; i++) failure ??= workers[i].Failure;
        if (failure != null)
        {
            // Grid, trample and all live state are still unchanged. Discard every partial result.
            stamp = profile ? Stopwatch.GetTimestamp() : 0;
            primary.Stats = previous;
            primary.Clear(alive, yieldEnabled);
            if (profile) LastPass.Clear += Milliseconds(stamp);
            ParallelFailure = failure.Message;
            ReleaseWorkers();
            GD.PushError($"Production separation switched to Original after a worker failure: {failure}");
            return false;
        }

        stamp = profile ? Stopwatch.GetTimestamp() : 0;
        long first = primary.Stats.Candidates - previous.Candidates;
        long maximum = first;
        if (profile) LastPass.Candidates[0] += first;
        for (int i = 1; i < count; i++)
        {
            ref var local = ref workers[i].Output;
            for (int slot = 0; slot < alive; slot++)
            {
                slotPushX[slot] += local.X[slot];
                slotPushZ[slot] += local.Z[slot];
                slotContacts[slot] += local.Contacts[slot];
            }
            if (yieldEnabled)
                for (int slot = 0; slot < alive; slot++) yieldPush[slot] += local.Yield[slot];
            primary.Stats.Add(local.Stats);
            if (profile)
            {
                LastPass.Candidates[i] += local.Stats.Candidates;
                maximum = Math.Max(maximum, local.Stats.Candidates);
            }
        }
        if (profile)
        {
            LastPass.Reduction += Milliseconds(stamp);
            long total = primary.Stats.Candidates - previous.Candidates;
            if (total > 0) LastPass.PeakImbalance = Math.Max(LastPass.PeakImbalance, maximum * (double)count / total);
        }
        LastPass.Parallel++;
        LastPass.Effective = Math.Max(LastPass.Effective, count);
        return true;
    }

    private sealed class Lane(SeparationSystem solver, Accumulator output) : IThreadPoolWorkItem
    {
        public Accumulator Output = output;
        public int First, End, Budget, Salt;
        public float Gap;
        public Exception Failure;

        public void Execute()
        {
            try { solver.ScanPairs<PartitionedScan>(Gap, Budget, Salt, ref Output, First, End); }
            catch (Exception error) { Failure = error; }
            finally
            {
                lock (solver.workers)
                {
                    if (--solver.pending == 0) Monitor.Pulse(solver.workers);
                }
            }
        }
    }
}
