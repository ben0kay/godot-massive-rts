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
    internal readonly record struct Counts(long RouteChecks, long RouteRejected, long AttackChecks, long AttackRejected,
        long Potential, long NoProfile, long OutsideOrEscape, long Budget)
    {
        internal static string Describe(Counts a, Counts b) =>
            $"Terrain connectivity · route checks/rejected {b.RouteChecks - a.RouteChecks:N0}/{b.RouteRejected - a.RouteRejected:N0} · " +
            $"attack-zone checks/rejected {b.AttackChecks - a.AttackChecks:N0}/{b.AttackRejected - a.AttackRejected:N0} · " +
            $"potentially reachable {b.Potential - a.Potential:N0} · unknown no profile/outside or escape/budget " +
            $"{b.NoProfile - a.NoProfile:N0}/{b.OutsideOrEscape - a.OutsideOrEscape:N0}/{b.Budget - a.Budget:N0}";
    }

    private readonly Dictionary<Profile, Map> maps = new();
    private const int ReadLimit = 49_152;
    private const int ContactLimit = 256;
    private const int MemoCapacity = 256;
    private readonly record struct AreaKey(Map Map, int Component, int X0, int Z0, int X1, int Z1);
    private readonly record struct ContactKey(Profile Profile, Vector2 Start);
    private readonly (AreaKey Key, bool Potential)[] areaMemo = new (AreaKey, bool)[MemoCapacity];
    private readonly (ContactKey Key, bool Contact)[] contactMemo = new (ContactKey, bool)[MemoCapacity];
    private int readsLeft = ReadLimit, contactsLeft = ContactLimit;
    private long routeChecks, routeRejected, attackChecks, attackRejected, potential, noProfile, uncertain, budget;
    internal int Ready => maps.Count;
    internal int Payload { get; private set; }

    internal Counts Read() => new(routeChecks, routeRejected, attackChecks, attackRejected,
        potential, noProfile, uncertain, budget);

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

    internal Result Check(Profile profile, Vector2 start, Vector2 goal, float radius, bool attack)
    {
        if (attack) attackChecks++;
        else routeChecks++;
        if (!maps.TryGetValue(profile, out var map)) { noProfile++; return Result.Unknown; }
        if ((!float.IsFinite(radius) || radius < 0) || !goal.IsFinite() ||
            !map.Index(start, out int index) || !map.Index(goal, out _) ||
            !ObstacleNavigation.InsideBoundary(profile.Field, start, profile.Radius) || map.Labels[index] <= 0)
        {
            uncertain++;
            return Result.Unknown;
        }

        int component = map.Labels[index];
        // Include every closed cell that could touch the envelope, even where
        // its center is outside range. Ignore LOS and minimum weapon range.
        const double margin = .01;
        int x0 = map.Clamp(Math.Ceiling((double)goal.X + map.Half - radius - 1d - margin));
        int x1 = map.Clamp(Math.Floor((double)goal.X + map.Half + radius + margin));
        int z0 = map.Clamp(Math.Ceiling((double)goal.Y + map.Half - radius - 1d - margin));
        int z1 = map.Clamp(Math.Floor((double)goal.Y + map.Half + radius + margin));
        if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > 16_384)
        {
            budget++;
            return Result.Unknown;
        }

        var area = new AreaKey(map, component, x0, z0, x1, z1);
        ref var memo = ref areaMemo[area.GetHashCode() & (MemoCapacity - 1)];
        if (memo.Key != area)
        {
            bool found = false;
            for (int z = z0; z <= z1 && !found; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (readsLeft == 0) { budget++; return Result.Unknown; }
                readsLeft--;
                if (map.Labels[z * map.Stride + x] != component) continue;
                found = true;
                break;
            }
            memo = (area, found);
        }
        if (memo.Potential)
        {
            potential++;
            return Result.PotentiallyReachable;
        }

        // A center already in clearance contact can take a special escape.
        // Run the exact contact check only for a candidate negative result.
        var contact = new ContactKey(profile, start);
        ref var previous = ref contactMemo[contact.GetHashCode() & (MemoCapacity - 1)];
        if (previous.Key != contact)
        {
            if (contactsLeft == 0) { budget++; return Result.Unknown; }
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

    internal sealed class Map(int size, int[] labels)
    {
        internal readonly int Half = size / 2;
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

    internal sealed class Builder
    {
        // The inset is much larger than the float error in field coordinates
        // within the supported domain. Neither the authored rectangle nor
        // the physical radius is ever expanded for a negative proof.
        private const double Inset = .01;
        private readonly Profile profile;
        private readonly int size, stride, half;
        private readonly int[] labels, queue;
        private readonly bool permanentForest;
        private int rectangle, rasterRow, prefixRow, cursor, head, tail;
        private bool activeRectangle;
        private Vector2 min, max;
        internal int Excluded { get; private set; }
        internal int Components { get; private set; }
        internal int Rasterized { get; private set; }
        internal int Payload => labels.Length * sizeof(int);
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
        }

        // A work boundary covers at most one raster row, one prefix row, or
        // 128 flood/scan operations. No per-cell BVH tests or prepared edges.
        internal bool Advance(long deadline)
        {
            while (Stopwatch.GetTimestamp() < deadline)
            {
                if (rectangle < profile.Field.RectangleCount) RasterStep();
                else if (prefixRow < size) Prefix();
                else if (Flood()) return true;
            }
            return false;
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

        private bool Flood()
        {
            for (int work = 0; work < 128; work++)
            {
                if (head == tail)
                {
                    if (cursor == size * size)
                    {
                        CompletedMap = new Map(size, labels);
                        return true;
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
            return false;
        }
    }
}
