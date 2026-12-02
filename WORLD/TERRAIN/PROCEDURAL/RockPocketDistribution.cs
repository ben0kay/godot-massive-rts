// Generates separated connected rock pockets and bounded detached obstacle detail.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class RockPocketDistribution
{
    internal enum Pattern { NaturalPockets, ClusteredPockets, MixedPockets, RockyTrails, PeripheralPockets }
    internal sealed record Options(Pattern Distribution, float Size, float Variation, float Separation,
        float Ridge, float Irregularity, float FringeSpread);
    private const float Cell = WorldPaint.CellSize;
    private static readonly Vector2I[] Sides = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    private sealed record Pocket(Rect2I Bounds, List<(Vector2I Cell, Vector2I Side)> Edges, int Count);

    internal static ProceduralBattlefield.RockCounts Build(ProceduralBattlefield.Settings settings, int edge,
        int waterCount, int waterRectangles, int rectangleLimit, Func<Vector2I, bool> canPlace, HashSet<Vector2I> rocks)
    {
        var options = settings.RockPockets;
        float Unit(float value) => float.IsFinite(value) ? Mathf.Clamp(value, 0f, 1f) : 0f;
        float size = Unit(options.Size), variation = Unit(options.Variation), separation = Unit(options.Separation);
        float ridge = Unit(options.Ridge), irregularity = Unit(options.Irregularity), spread = Unit(options.FringeSpread);
        float fringe = Unit(settings.RockFringe);
        bool mountain = settings.Preset == ProceduralBattlefield.Layout.MountainPass;
        int target = Mathf.RoundToInt(Unit(settings.Rock) * (mountain ? 24 : 18));
        // The visible 0–5% control maps to 0–12 tiny groups on large maps.
        int isolatedTarget = Mathf.RoundToInt(Mathf.Clamp(Unit(settings.RockNoise) / .05f, 0f, 1f) *
            Mathf.Clamp(edge / 12, 4, 12));
        int budget = Math.Min(settings.Preset == ProceduralBattlefield.Layout.RiverDivide ? rectangleLimit / 2 : rectangleLimit,
            Math.Max(0, rectangleLimit - waterRectangles));
        int reserve = Math.Min(budget / 3, isolatedTarget + Mathf.RoundToInt(target * fringe * 4f));
        int coreBudget = budget - reserve;
        bool cellLimited = false, rectangleLimited = false;
        int used = 0;
        var pockets = new List<Pocket>();
        var random = new Random(unchecked(settings.Seed ^ 0x2D3A318B));
        var satellites = new Random(unchecked(settings.Seed ^ 0x67D84E21));
        var isolated = new Random(unchecked(settings.Seed ^ 0x13A7B2C1));
        float Next(Random rng) => (float)rng.NextDouble();
        float Signed(Random rng) => Next(rng) * 2f - 1f;
        float phase = Next(random) * Mathf.Tau;
        Vector2 along = Vector2.Right.Rotated(Next(random) * Mathf.Pi);
        Vector2 across = new(-along.Y, along.X);
        var hubs = new Vector2[] { new(-.52f, -.38f), new(.52f, .38f), new(.35f, -.56f) };
        for (int i = 0; i < hubs.Length; i++)
            hubs[i] = along * hubs[i].X + across * hubs[i].Y;
        var outlineNoise = new FastNoiseLite { Seed = unchecked(settings.Seed ^ 0x287c19af), Frequency = .21f };

        Vector2I PickCenter()
        {
            Vector2 p;
            switch (options.Distribution)
            {
                case Pattern.ClusteredPockets:
                    p = hubs[random.Next(hubs.Length)] + new Vector2(Signed(random), Signed(random)) * .30f;
                    break;
                case Pattern.MixedPockets:
                    p = pockets.Count < 3 || Next(random) < .35f
                        ? new Vector2(Signed(random), Signed(random)) * .87f
                        : hubs[random.Next(hubs.Length)] + new Vector2(Signed(random), Signed(random)) * .42f;
                    break;
                case Pattern.RockyTrails:
                    float t = Signed(random) * .90f;
                    p = along * t + across * (.24f * Mathf.Sin(t * 4.2f + phase) + Signed(random) * .12f);
                    break;
                case Pattern.PeripheralPockets:
                    float side = (Next(random) < .5f ? -1f : 1f) * Mathf.Lerp(.70f, .91f, Next(random));
                    p = random.Next(2) == 0 ? new Vector2(side, Signed(random) * .90f)
                        : new Vector2(Signed(random) * .90f, side);
                    break;
                default:
                    p = new Vector2(Signed(random), Signed(random)) * .90f;
                    break;
            }
            if (mountain) p.X = (p.X < 0f ? -1f : 1f) * Mathf.Max(.34f, Mathf.Abs(p.X));
            return new Vector2I(Mathf.RoundToInt(p.X * edge), Mathf.RoundToInt(p.Y * edge));
        }

        // Compact area-equivalent diameters grow only mildly with map size.
        float mapScale = Mathf.Clamp(Mathf.Sqrt(edge / 128f), .85f, 1.30f);
        int gap = 1 + Mathf.RoundToInt(separation * 5f);
        for (int attempt = 0; attempt < target * 48 && pockets.Count < target; attempt++)
        {
            var center = PickCenter();
            float diameter = Mathf.Lerp(3f, 14f, size) * mapScale *
                Mathf.Lerp(1f - variation * .50f, 1f + variation * .50f, Next(random));
            if (options.Distribution == Pattern.MixedPockets)
                diameter *= pockets.Count % 3 == 0 ? 1.16f : .72f;
            float aspect = Mathf.Lerp(1f, 4.5f, ridge);
            int length = Mathf.Clamp(Mathf.RoundToInt(diameter * Mathf.Sqrt(aspect)), 2, 30);
            int depth = Mathf.Clamp(Mathf.RoundToInt(diameter / Mathf.Sqrt(aspect)), 2, 18);
            bool turn = random.Next(2) == 0;
            int drift = Mathf.RoundToInt(Signed(random) * irregularity * Math.Min(length * .24f, 4f));
            var patch = new HashSet<Vector2I>();
            Vector2I min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
            for (int row = 0; row < depth; row++)
            {
                // Quantized contiguous rows constrain exact rectangle complexity.
                float t = (row * Math.Min(depth, 6) / depth + .5f) / Math.Min(depth, 6);
                float noise = outlineNoise.GetNoise2D(center.X + t * 8f, center.Y);
                float profile = .42f + .58f * Mathf.Sin(t * Mathf.Pi);
                int width = Mathf.Clamp(Mathf.RoundToInt(length * (profile + noise * irregularity * .24f)), 2, length);
                int offset = Mathf.RoundToInt(drift * (t - .5f));
                for (int col = -width / 2; col < (width + 1) / 2; col++)
                {
                    int x = col + offset, z = row - depth / 2;
                    var cell = center + (turn ? new Vector2I(z, x) : new Vector2I(x, z));
                    patch.Add(cell);
                    min = new Vector2I(Math.Min(min.X, cell.X), Math.Min(min.Y, cell.Y));
                    max = new Vector2I(Math.Max(max.X, cell.X), Math.Max(max.Y, cell.Y));
                }
            }
            var bounds = new Rect2I(min, max - min + Vector2I.One);
            bool open = true;
            foreach (var prior in pockets)
                if (Expanded(prior.Bounds, gap).Intersects(bounds)) { open = false; break; }
            if (!open) continue;
            // Reject clipped shapes rather than producing disconnected rock scatter.
            foreach (var cell in patch)
                if (!canPlace(cell)) { open = false; break; }
            if (!open || !Connected(patch)) continue;
            if (rocks.Count + patch.Count + waterCount > WorldPaint.RockWaterCellLimit(edge))
            { cellLimited = true; continue; }
            rocks.UnionWith(patch);
            var merged = ObstacleCellCompiler.Merge(rocks, Cell, coreBudget);
            if (merged == null)
            { rectangleLimited = true; rocks.ExceptWith(patch); continue; }
            used = merged.Length;
            var edges = new List<(Vector2I, Vector2I)>();
            // Stable row-major perimeter, independent of HashSet iteration.
            for (int z = min.Y; z <= max.Y; z++)
            for (int x = min.X; x <= max.X; x++)
            {
                var cell = new Vector2I(x, z);
                if (!patch.Contains(cell)) continue;
                foreach (var side in Sides)
                    if (!patch.Contains(cell + side)) edges.Add((cell, side));
            }
            pockets.Add(new Pocket(bounds, edges, patch.Count));
        }

        int fringeTarget = 0, fringeCount = 0, isolatedCount = 0;
        var requests = new int[pockets.Count];
        for (int i = 0; i < pockets.Count; i++)
        {
            requests[i] = Mathf.RoundToInt(fringe * Mathf.Clamp(Mathf.Sqrt(pockets[i].Count) * .85f, 1f, 12f));
            fringeTarget += requests[i];
        }
        // Each detail is one disconnected 1xN rectangle, so one exact slot.
        bool TryDetail(Vector2I start, Vector2I direction, int count, int clearance)
        {
            if (used >= budget) { rectangleLimited = true; return false; }
            if (rocks.Count + count + waterCount > WorldPaint.RockWaterCellLimit(edge))
            { cellLimited = true; return false; }
            for (int n = 0; n < count; n++)
            {
                var cell = start + direction * n;
                if (!canPlace(cell)) return false;
                for (int dz = -clearance; dz <= clearance; dz++)
                for (int dx = -clearance; dx <= clearance; dx++)
                    if (rocks.Contains(cell + new Vector2I(dx, dz))) return false;
            }
            for (int n = 0; n < count; n++) rocks.Add(start + direction * n);
            used++;
            return true;
        }
        // Reserve a small number of slots for genuinely independent, rare obstacles.
        int isolatedReserve = Math.Min(isolatedTarget, Math.Max(0, budget - used));
        for (int i = 0; i < pockets.Count; i++)
        {
            var pocket = pockets[i];
            int accepted = 0, want = requests[i];
            for (int attempt = 0; attempt < want * 28 && accepted < want && used < budget - isolatedReserve; attempt++)
            {
                var (origin, side) = pocket.Edges[satellites.Next(pocket.Edges.Count)];
                int maxGap = 2 + Mathf.RoundToInt(spread * 7f);
                // Bias toward near edge; farther satellites become singles.
                float distance = Next(satellites);
                int emptyGap = 1 + Mathf.FloorToInt(distance * distance * maxGap);
                int count = emptyGap <= 2 ? satellites.Next(2, 5) : emptyGap <= 4 ? satellites.Next(1, 3) : 1;
                Vector2I tangent = new(-side.Y, side.X);
                var start = origin + side * (emptyGap + 1) - tangent * (count / 2);
                if (TryDetail(start, tangent, count, 1)) { accepted++; fringeCount++; }
            }
        }
        for (int attempt = 0; attempt < isolatedTarget * 48 && isolatedCount < isolatedTarget && used < budget; attempt++)
        {
            var start = new Vector2I(isolated.Next(-edge, edge), isolated.Next(-edge, edge));
            bool nearPocket = false;
            foreach (var pocket in pockets)
                if (Expanded(pocket.Bounds, 8).HasPoint(start)) { nearPocket = true; break; }
            if (nearPocket) continue;
            int count = Next(isolated) < .70f ? 1 : isolated.Next(2, 4);
            if (TryDetail(start, isolated.Next(2) == 0 ? Vector2I.Right : Vector2I.Down, count, 4)) isolatedCount++;
        }
        if (used >= budget && (isolatedCount < isolatedTarget || fringeCount < fringeTarget || pockets.Count < target))
            rectangleLimited = true;
        return new ProceduralBattlefield.RockCounts(pockets.Count, target, isolatedCount, isolatedTarget,
            fringeCount, fringeTarget, cellLimited, rectangleLimited);
    }

    private static Rect2I Expanded(Rect2I bounds, int gap) =>
        new(bounds.Position - Vector2I.One * gap, bounds.Size + Vector2I.One * (gap * 2));

    private static bool Connected(HashSet<Vector2I> patch)
    {
        if (patch.Count == 0) return false;
        var queue = new Queue<Vector2I>();
        var visited = new HashSet<Vector2I>();
        foreach (var cell in patch) { queue.Enqueue(cell); visited.Add(cell); break; }
        while (queue.TryDequeue(out var cell))
            foreach (var side in Sides)
                if (patch.Contains(cell + side) && visited.Add(cell + side)) queue.Enqueue(cell + side);
        return visited.Count == patch.Count;
    }
}
