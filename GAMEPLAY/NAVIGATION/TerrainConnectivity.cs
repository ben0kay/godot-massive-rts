// Optimistic terrain connectivity. Closed unit cells are excluded only when
// every center in the cell overlaps a single effective blocker strictly.
// Cells cover the full map and share edges and corners. A legal continuous
// trajectory cannot enter an excluded cell, so its visited cell sequence is
// connected under 8-neighbor adjacency. Escape starts are checked separately.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed class TerrainConnectivity
{
    internal enum Result { Unknown, PotentiallyReachable, Disconnected }
    internal readonly record struct Profile(ObstacleField Field, float Radius);
    internal enum Admission : byte { NotChecked, Potential, OtherUnknown, Oversized, LookupBudget, ContactBudget }
    internal readonly record struct Counts(long RouteChecks, long RouteRejected, long AttackChecks, long AttackRejected,
        long Potential, long NoProfile, long OutsideOrEscape, long Oversized, long LookupBudget, long ContactBudget,
        long MissingSummaries, long Blocks, long BlocksSkipped, long Cells, long MemoHits, long MemoMisses,
        long TimedQueries, long QueryTicks, long RefinedUnchecked, long RefinedPotential, long RefinedUnknown,
        long RefinedOversized, long RefinedLookupBudget, long RefinedContactBudget)
    {
        internal static string Describe(Counts a, Counts b) =>
            $"Terrain connectivity · route checks/rejected {b.RouteChecks - a.RouteChecks:N0}/{b.RouteRejected - a.RouteRejected:N0} · " +
            $"attack-zone checks/rejected {b.AttackChecks - a.AttackChecks:N0}/{b.AttackRejected - a.AttackRejected:N0} · " +
            $"potentially reachable {b.Potential - a.Potential:N0} · unknown no profile/outside or escape/budget " +
            $"{b.NoProfile - a.NoProfile:N0}/{b.OutsideOrEscape - a.OutsideOrEscape:N0}/{(b.Oversized - a.Oversized) + (b.LookupBudget - a.LookupBudget) + (b.ContactBudget - a.ContactBudget):N0}\n" +
            $"  Budget unknown envelope/lookup/contact {b.Oversized - a.Oversized:N0}/{b.LookupBudget - a.LookupBudget:N0}/{b.ContactBudget - a.ContactBudget:N0} · " +
            $"no summary scans {b.MissingSummaries - a.MissingSummaries:N0} · blocks checked/skipped {b.Blocks - a.Blocks:N0}/{b.BlocksSkipped - a.BlocksSkipped:N0} · " +
            $"fine cells {b.Cells - a.Cells:N0} · area memo hit/miss {b.MemoHits - a.MemoHits:N0}/{b.MemoMisses - a.MemoMisses:N0}\n" +
            $"  Query time sampled 1/64 · {b.TimedQueries - a.TimedQueries:N0} samples · {(b.QueryTicks - a.QueryTicks) * 1000d / Stopwatch.Frequency:F3} ms total sampled\n" +
            $"  Refinement starts by route admission · unchecked {b.RefinedUnchecked - a.RefinedUnchecked:N0} · potential {b.RefinedPotential - a.RefinedPotential:N0} · " +
            $"other unknown {b.RefinedUnknown - a.RefinedUnknown:N0} · oversized {b.RefinedOversized - a.RefinedOversized:N0} · " +
            $"lookup budget {b.RefinedLookupBudget - a.RefinedLookupBudget:N0} · contact budget {b.RefinedContactBudget - a.RefinedContactBudget:N0}";
    }

    private readonly Dictionary<Profile, Map> maps = new();
    private const int ReadLimit = 49_152;
    private const int ContactLimit = 256;
    private const int MemoCapacity = 256;
    private const double Margin = .01;
    private readonly record struct AreaKey(Map Map, int Component, Vector2 Center, float Radius);
    private readonly record struct ContactKey(Profile Profile, Vector2 Start);
    private readonly (AreaKey Key, bool Potential)[] areaMemo = new (AreaKey, bool)[MemoCapacity];
    private readonly (ContactKey Key, bool Contact)[] contactMemo = new (ContactKey, bool)[MemoCapacity];
    private readonly long[] refinementAdmissions = new long[(int)Admission.ContactBudget + 1];
    private int readsLeft = ReadLimit, contactsLeft = ContactLimit, timingSequence;
    private long routeChecks, routeRejected, attackChecks, attackRejected, potential, noProfile, uncertain;
    private long oversized, lookupBudget, contactBudget, missingSummaries, blocks, blocksSkipped, cells, memoHits, memoMisses;
    private long timedQueries, queryTicks;
    internal bool CaptureTiming { get; set; }
    internal int Ready => maps.Count;
    internal int Payload { get; private set; }

    internal Counts Read() => new(routeChecks, routeRejected, attackChecks, attackRejected,
        potential, noProfile, uncertain, oversized, lookupBudget, contactBudget, missingSummaries, blocks,
        blocksSkipped, cells, memoHits, memoMisses, timedQueries, queryTicks,
        refinementAdmissions[(int)Admission.NotChecked], refinementAdmissions[(int)Admission.Potential],
        refinementAdmissions[(int)Admission.OtherUnknown], refinementAdmissions[(int)Admission.Oversized],
        refinementAdmissions[(int)Admission.LookupBudget], refinementAdmissions[(int)Admission.ContactBudget]);

    internal void ObserveRefinement(Admission admission) => refinementAdmissions[(int)admission]++;

    internal void BeginFrame()
    {
        readsLeft = ReadLimit;
        contactsLeft = ContactLimit;
    }

    internal void Publish(Profile profile, Builder builder)
    {
        var map = builder.CompletedMap;
        if (map == null) return;
        maps.Add(profile, map);
        Payload += builder.Payload;
    }

    internal Result Check(Profile profile, Vector2 start, Vector2 goal, float radius, bool attack, out Admission admission)
    {
        bool timed = CaptureTiming && (timingSequence++ & 63) == 0;
        long stamp = timed ? Stopwatch.GetTimestamp() : 0;
        var result = CheckCore(profile, start, goal, radius, attack, out admission);
        if (timed)
        {
            timedQueries++;
            queryTicks += Stopwatch.GetTimestamp() - stamp;
        }
        return result;
    }

    private Result CheckCore(Profile profile, Vector2 start, Vector2 goal, float radius, bool attack, out Admission admission)
    {
        admission = Admission.OtherUnknown;
        if (attack) attackChecks++;
        else routeChecks++;
        if (!maps.TryGetValue(profile, out var map)) { noProfile++; return Result.Unknown; }
        if (!float.IsFinite(radius) || radius < 0 || !map.Index(start, out int index) || !map.Index(goal, out _) ||
            !ObstacleNavigation.InsideBoundary(profile.Field, start, profile.Radius) || map.Labels[index] <= 0)
        {
            uncertain++;
            return Result.Unknown;
        }

        double gx = (double)goal.X + map.Half, gz = (double)goal.Y + map.Half;
        double padded = radius + Margin;
        var disk = new Disk(gx, gz, padded * padded);
        int sx = index % map.Stride, sz = index / map.Stride;
        if (disk.Touches(sx, sz, sx + 1, sz + 1))
        {
            potential++;
            admission = Admission.Potential;
            return Result.PotentiallyReachable;
        }

        int component = map.Labels[index];
        var area = new AreaKey(map, component, goal, radius);
        ref var memo = ref areaMemo[area.GetHashCode() & (MemoCapacity - 1)];
        if (memo.Key == area) memoHits++;
        else
        {
            memoMisses++;
            int x0 = map.Clamp(Math.Ceiling(gx - padded - 1d));
            int x1 = map.Clamp(Math.Floor(gx + padded));
            int z0 = map.Clamp(Math.Ceiling(gz - padded - 1d));
            int z1 = map.Clamp(Math.Floor(gz + padded));
            if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > 16_384)
            {
                oversized++;
                admission = Admission.Oversized;
                return Result.Unknown;
            }

            var result = ScanArea(map, component, disk, x0, z0, x1, z1);
            if (result == Result.Unknown)
            {
                lookupBudget++;
                admission = Admission.LookupBudget;
                return Result.Unknown;
            }
            memo = (area, result == Result.PotentiallyReachable);
        }
        if (memo.Potential)
        {
            potential++;
            admission = Admission.Potential;
            return Result.PotentiallyReachable;
        }

        // A center already in clearance contact can take a special escape.
        // Run the exact contact check only for a candidate negative result.
        var contact = new ContactKey(profile, start);
        ref var previous = ref contactMemo[contact.GetHashCode() & (MemoCapacity - 1)];
        if (previous.Key != contact)
        {
            if (contactsLeft == 0)
            {
                contactBudget++;
                admission = Admission.ContactBudget;
                return Result.Unknown;
            }
            contactsLeft--;
            previous = (contact, profile.Field.HasClearanceContact(start, profile.Radius));
        }
        if (previous.Contact)
        {
            uncertain++;
            return Result.Unknown;
        }
        if (attack) attackRejected++;
        else routeRejected++;
        return Result.Disconnected;
    }

    private readonly record struct Disk(double X, double Z, double RadiusSquared)
    {
        internal bool Touches(int x0, int z0, int x1, int z1)
        {
            double dx = Math.Max(0d, Math.Max(x0 - X, X - x1));
            double dz = Math.Max(0d, Math.Max(z0 - Z, Z - z1));
            return dx * dx + dz * dz <= RadiusSquared;
        }

        internal bool Contains(int x0, int z0, int x1, int z1)
        {
            double dx = Math.Max(Math.Abs(x0 - X), Math.Abs(x1 - X));
            double dz = Math.Max(Math.Abs(z0 - Z), Math.Abs(z1 - Z));
            return dx * dx + dz * dz <= RadiusSquared;
        }
    }

    private Result ScanArea(Map map, int component, Disk disk, int x0, int z0, int x1, int z1)
    {
        if (map.Summary is not { } summary)
        {
            missingSummaries++;
            return ScanCells(map, component, disk, x0, z0, x1, z1);
        }

        for (int bz = z0 / BlockSummary.Side; bz <= z1 / BlockSummary.Side; bz++)
        for (int bx = x0 / BlockSummary.Side; bx <= x1 / BlockSummary.Side; bx++)
        {
            if (readsLeft == 0) return Result.Unknown;
            readsLeft--;
            blocks++;
            int left = bx * BlockSummary.Side, top = bz * BlockSummary.Side;
            int right = Math.Min(left + BlockSummary.Side, map.Size);
            int bottom = Math.Min(top + BlockSummary.Side, map.Size);
            if (!disk.Touches(left, top, right, bottom) || !summary.Contains(bx, bz, component))
            {
                blocksSkipped++;
                continue;
            }
            if (disk.Contains(left, top, right, bottom)) return Result.PotentiallyReachable;
            var result = ScanCells(map, component, disk, Math.Max(x0, left), Math.Max(z0, top),
                Math.Min(x1, right - 1), Math.Min(z1, bottom - 1));
            if (result != Result.Disconnected) return result;
        }
        return Result.Disconnected;
    }

    private Result ScanCells(Map map, int component, Disk disk, int x0, int z0, int x1, int z1)
    {
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            if (readsLeft == 0) return Result.Unknown;
            readsLeft--;
            cells++;
            if (map.Labels[z * map.Stride + x] == component && disk.Touches(x, z, x + 1, z + 1))
                return Result.PotentiallyReachable;
        }
        return Result.Disconnected;
    }

    internal sealed class Map(int size, int[] labels)
    {
        internal readonly int Size = size;
        internal readonly int Half = size / 2;
        internal BlockSummary Summary { get; set; }
        internal readonly int Stride = size + 1;
        internal readonly int[] Labels = labels;
        internal int Clamp(double value) => (int)Math.Clamp(value, 0d, size - 1d);
        internal bool Index(Vector2 point, out int index)
        {
            index = 0;
            if (!point.IsFinite() || point.X < -Half || point.X > Half || point.Y < -Half || point.Y > Half)
                return false;
            index = Clamp(Math.Floor((double)point.Y + Half)) * Stride +
                Clamp(Math.Floor((double)point.X + Half));
            return true;
        }
    }

    // One header per block. Zero is empty, positive is a single ID, and
    // negative packs a flat-array offset and count (up to 64 distinct IDs).
    internal sealed class BlockSummary(int columns, int[] headers, int[] mixed)
    {
        internal const int Side = 8;
        private const int CountBits = 7;
        private const int CountMask = (1 << CountBits) - 1;
        internal int Payload => (headers.Length + mixed.Length) * sizeof(int);
        internal int BlockCount => headers.Length;

        internal bool Contains(int bx, int bz, int component)
        {
            int header = headers[bz * columns + bx];
            if (header >= 0) return header == component;
            int packed = ~header;
            return Array.IndexOf(mixed, component, packed >> CountBits, packed & CountMask) >= 0;
        }

        internal sealed class Builder
        {
            private readonly Map map;
            private readonly int columns, maxBytes;
            private readonly int[] headers;
            private int[] mixed;
            private int index, mixedCount, write;
            internal int Payload => (headers.Length + (mixed?.Length ?? 0)) * sizeof(int);
            internal BlockSummary Completed { get; private set; }

            internal static int HeaderBytes(int size)
            {
                int columns = (size + Side - 1) / Side;
                return columns * columns * sizeof(int);
            }

            internal Builder(Map map, int maxBytes)
            {
                this.map = map;
                this.maxBytes = maxBytes;
                columns = (map.Size + Side - 1) / Side;
                headers = new int[columns * columns];
            }

            internal bool Advance(long deadline)
            {
                while (Stopwatch.GetTimestamp() < deadline)
                {
                    if (index == headers.Length)
                    {
                        if (mixed != null || mixedCount == 0)
                        {
                            Completed = new BlockSummary(columns, headers, mixed ?? Array.Empty<int>());
                            return true;
                        }
                        if (mixedCount * sizeof(int) > maxBytes - Payload) return true;
                        mixed = new int[mixedCount];
                        index = 0;
                        continue;
                    }
                    if (mixed == null || headers[index] < 0) BuildBlock(index);
                    index++;
                }
                return false;
            }

            private void BuildBlock(int block)
            {
                Span<int> unique = stackalloc int[Side * Side];
                int count = 0, x = block % columns * Side, z = block / columns * Side;
                int right = Math.Min(x + Side, map.Size), bottom = Math.Min(z + Side, map.Size);
                for (int row = z; row < bottom; row++)
                for (int col = x; col < right; col++)
                {
                    int label = map.Labels[row * map.Stride + col];
                    ReadOnlySpan<int> seen = unique[..count];
                    if (label > 0 && !seen.Contains(label)) unique[count++] = label;
                }

                if (mixed == null)
                {
                    headers[block] = count == 0 ? 0 : count == 1 ? unique[0] : -count;
                    if (count > 1) mixedCount += count;
                    return;
                }
                unique[..count].CopyTo(mixed.AsSpan(write, count));
                headers[block] = ~((write << CountBits) | count);
                write += count;
            }
        }
    }

    internal sealed class Builder
    {
        // The inset is much larger than the float error in field coordinates
        // within the supported domain. Neither the authored rectangle nor
        // the physical radius is ever expanded for a negative proof.
        private const double Inset = .01;
        private readonly Profile profile;
        private readonly int size, stride, half;
        private readonly int[] labels;
        private int[] queue;
        private BlockSummary.Builder summaryBuilder;
        internal int PeakBytes { get; private set; }
        internal double SummaryMilliseconds { get; private set; }
        private readonly bool permanentForest;
        private int rectangle, rasterRow, prefixRow, cursor, head, tail;
        private bool activeRectangle;
        private Vector2 min, max;
        internal int Excluded { get; private set; }
        internal int Components { get; private set; }
        internal int Rasterized { get; private set; }
        private int LabelBytes => labels.Length * sizeof(int);
        internal int Payload => LabelBytes + (CompletedMap?.Summary?.Payload ?? 0);
        internal Map CompletedMap { get; private set; }

        internal static int Size(Profile profile) =>
            profile.Field.Boundary > 0 && profile.Field.Boundary <= 512 &&
            profile.Field.Boundary == MathF.Floor(profile.Field.Boundary) &&
            float.IsFinite(profile.Radius) && profile.Radius > Inset && profile.Radius <= 32
                ? (int)profile.Field.Boundary * 2 : 0;

        internal static int AllocationBytes(int size) => size * (2 * size + 1) * sizeof(int);

        internal Builder(Profile profile, int size, bool permanentForest)
        {
            this.profile = profile;
            this.size = size;
            this.permanentForest = permanentForest;
            half = size / 2;
            stride = size + 1;
            labels = new int[size * stride];
            queue = new int[size * size];
            PeakBytes = AllocationBytes(size);
        }

        // A work boundary covers at most one raster row, one prefix row, or
        // 128 flood/scan operations. No per-cell BVH tests or prepared edges.
        internal bool Advance(long deadline, int maxBytes)
        {
            while (CompletedMap == null && Stopwatch.GetTimestamp() < deadline)
            {
                if (rectangle < profile.Field.RectangleCount) RasterStep();
                else if (prefixRow < size) Prefix();
                else Flood();
            }
            if (CompletedMap == null) return false;
            if (BlockSummary.Builder.HeaderBytes(size) > maxBytes - LabelBytes) return true;
            if (Stopwatch.GetTimestamp() >= deadline) return false;

            long started = Stopwatch.GetTimestamp();
            summaryBuilder ??= new BlockSummary.Builder(CompletedMap, maxBytes - LabelBytes);
            bool done = summaryBuilder.Advance(deadline);
            SummaryMilliseconds += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            PeakBytes = Math.Max(PeakBytes, LabelBytes + summaryBuilder.Payload);
            if (done) CompletedMap.Summary = summaryBuilder.Completed;
            return done;
        }

        private void RasterStep()
        {
            if (!activeRectangle)
            {
                var area = profile.Field.Rectangles[rectangle];
                bool permanent = area.Source is ObstacleSource.NaturalSlope or ObstacleSource.Water or
                    ObstacleSource.Rock or ObstacleSource.Wall or ObstacleSource.Cliff or ObstacleSource.Trench ||
                    (permanentForest && area.Source == ObstacleSource.DenseForest);
                if (!permanent || !area.IsValid)
                {
                    rectangle++;
                    return;
                }
                min = area.Min;
                max = area.Max;
                rasterRow = (int)Math.Clamp(Math.Floor(min.Y + half - profile.Radius), 0d, size - 1d);
                activeRectangle = true;
                Rasterized++;
            }
            double z = rasterRow - half;
            if (rasterRow >= size || z > max.Y + profile.Radius)
            {
                rectangle++;
                activeRectangle = false;
                return;
            }

            // Squared distance to a rectangle is convex. For this row the
            // farthest Z endpoint gives the X interval in which all four
            // corners satisfy the same inner-radius test.
            double radius = profile.Radius - Inset;
            double dz = Math.Max(0, Math.Max(min.Y - z, z + 1 - max.Y));
            if (dz < radius)
            {
                double pad = Math.Sqrt(radius * radius - dz * dz);
                int first = (int)Math.Clamp(Math.Ceiling(min.X + half - pad + Inset), 0d, size);
                int last = (int)Math.Clamp(Math.Floor(max.X + half + pad - 1d - Inset), -1d, size - 1d);
                if (first <= last)
                {
                    labels[rasterRow * stride + first]++;
                    labels[rasterRow * stride + last + 1]--;
                }
            }
            rasterRow++;
        }

        private void Prefix()
        {
            int cover = 0, start = prefixRow++ * stride;
            for (int x = 0; x < size; x++)
            {
                cover += labels[start + x];
                labels[start + x] = cover > 0 ? -1 : 0;
                if (cover > 0) Excluded++;
            }
        }

        private void Flood()
        {
            for (int work = 0; work < 128; work++)
            {
                if (head == tail)
                {
                    if (cursor == size * size)
                    {
                        CompletedMap = new Map(size, labels);
                        queue = null;
                        return;
                    }
                    int scan = cursor++;
                    int index = scan / size * stride + scan % size;
                    if (labels[index] != 0) continue;
                    head = tail = 0;
                    labels[index] = ++Components;
                    queue[tail++] = index;
                }

                int current = queue[head++];
                int x = current % stride, z = current / stride;
                for (int nz = Math.Max(0, z - 1); nz <= Math.Min(size - 1, z + 1); nz++)
                for (int nx = Math.Max(0, x - 1); nx <= Math.Min(size - 1, x + 1); nx++)
                {
                    int neighbor = nz * stride + nx;
                    if (labels[neighbor] != 0) continue;
                    labels[neighbor] = Components;
                    queue[tail++] = neighbor;
                }
            }
        }
    }
}
