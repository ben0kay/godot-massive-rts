// Generation-only interior woodland openings. Does not change saved paint formats.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class WoodlandClearings
{
    internal const int MinimumWoodlandCells = 150;
    private const int SurroundingCells = 2;
    private const int MaximumClearings = 24;
    private static readonly Vector2I[] Sides = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    internal readonly record struct Result(int Count, HashSet<Vector2I> Cells);

    internal static Result Carve(List<Vector2I> ranked, int seed, float frequency, float size, float irregularity)
    {
        var removed = new HashSet<Vector2I>();
        if (!float.IsFinite(frequency) || frequency <= 0f || ranked.Count < MinimumWoodlandCells)
            return new Result(0, removed);
        frequency = Mathf.Clamp(frequency, 0f, 1f);
        size = float.IsFinite(size) ? Mathf.Clamp(size, 0f, 1f) : .4f;
        irregularity = float.IsFinite(irregularity) ? Mathf.Clamp(irregularity, 0f, 1f) : .6f;
        var remaining = new HashSet<Vector2I>(ranked);
        var components = new List<List<Vector2I>>();
        var queue = new Queue<Vector2I>();
        foreach (var first in ranked)
        {
            if (!remaining.Remove(first)) continue;
            var component = new List<Vector2I>();
            queue.Enqueue(first);
            while (queue.TryDequeue(out var cell))
            {
                component.Add(cell);
                foreach (var side in Sides)
                    if (remaining.Remove(cell + side)) queue.Enqueue(cell + side);
            }
            if (component.Count >= MinimumWoodlandCells) components.Add(component);
        }
        components.Sort((a, b) =>
        {
            int cmp = b.Count.CompareTo(a.Count);
            if (cmp != 0) return cmp;
            cmp = a[0].Y.CompareTo(b[0].Y);
            return cmp != 0 ? cmp : a[0].X.CompareTo(b[0].X);
        });
        var rng = new Random(unchecked(seed ^ 0x6d72e139));
        var noise = new FastNoiseLite { Seed = unchecked(seed ^ 0x3b91a56d), Frequency = .19f };
        int count = 0;
        foreach (var component in components)
        {
            if (count >= MaximumClearings) break;
            // At full frequency: at least one potential opening per eligible region,
            // with larger regions gaining more, bounded independently of map size.
            int capacity = Math.Min(8, 1 + (component.Count - MinimumWoodlandCells) / 500);
            float desired = capacity * frequency;
            int target = Mathf.FloorToInt(desired);
            if (rng.NextDouble() < desired - target) target++;
            if (target == 0) continue;
            var cells = new HashSet<Vector2I>(component);
            // Initial depth is a cheap eligibility filter. Exact local checks below
            // account for openings accepted since this depth field was built.
            var depth = new Dictionary<Vector2I, int>();
            foreach (var cell in component)
            {
                foreach (var side in Sides)
                {
                    if (cells.Contains(cell + side)) continue;
                    depth.Add(cell, 0);
                    queue.Enqueue(cell);
                    break;
                }
            }
            while (queue.TryDequeue(out var cell))
                foreach (var side in Sides)
                    if (cells.Contains(cell + side) && depth.TryAdd(cell + side, depth[cell] + 1))
                        queue.Enqueue(cell + side);
            var centers = new List<Vector2I>();
            foreach (var cell in component)
                if (depth[cell] >= SurroundingCells + 1) centers.Add(cell);
            if (centers.Count == 0) continue;
            int componentBudget = Mathf.FloorToInt(component.Count * .15f);
            int componentRemoved = 0, accepted = 0;
            int preferredRadius = Mathf.RoundToInt(Mathf.Lerp(2f, 9f, size));
            // A bounded search; shrink openings when the preferred shape won't fit.
            for (int attempt = 0; attempt < target * 96 && accepted < target && count < MaximumClearings; attempt++)
            {
                var center = centers[rng.Next(centers.Count)];
                if (!cells.Contains(center)) continue;
                int retryRadius = Math.Max(2, preferredRadius - attempt % Math.Max(1, preferredRadius - 1));
                int radius = Math.Min(retryRadius, depth[center] - SurroundingCells);
                if (radius < 2) continue;
                float stretch = Mathf.Lerp(.78f, 1.15f, (float)rng.NextDouble());
                bool rotate = rng.Next(2) == 0;
                var opening = new HashSet<Vector2I>();
                for (int row = -radius; row <= radius; row++)
                {
                    float t = row / (radius + .5f);
                    float profile = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
                    float rough = noise.GetNoise2D(center.X + row, center.Y);
                    int half = Mathf.Max(0, Mathf.RoundToInt(radius * stretch * profile *
                        (1f + rough * irregularity * .35f)));
                    int offset = Mathf.RoundToInt(rough * irregularity * Math.Min(2f, radius * .25f));
                    // Each row contains its center line, so the opening is connected.
                    int low = Math.Min(0, offset - half), high = Math.Max(0, offset + half);
                    for (int col = low; col <= high; col++)
                        opening.Add(center + (rotate ? new Vector2I(row, col) : new Vector2I(col, row)));
                }
                if (opening.Count < 9 || componentRemoved + opening.Count > componentBudget) continue;
                bool fits = true;
                foreach (var cell in opening)
                {
                    // Full two-cell collar, including diagonal corners, around the
                    // proposed hole. Reject any contact with exterior or earlier holes.
                    for (int y = -SurroundingCells; y <= SurroundingCells && fits; y++)
                    for (int x = -SurroundingCells; x <= SurroundingCells; x++)
                        if (!cells.Contains(cell + new Vector2I(x, y))) { fits = false; break; }
                    if (!fits) break;
                }
                if (!fits) continue;
                // Explicitly verify remaining woodland is still one connected region.
                cells.ExceptWith(opening);
                if (!Connected(cells, queue))
                {
                    cells.UnionWith(opening);
                    continue;
                }
                removed.UnionWith(opening);
                componentRemoved += opening.Count;
                accepted++;
                count++;
            }
        }
        if (removed.Count > 0) ranked.RemoveAll(cell => removed.Contains(cell));
        return new Result(count, removed);
    }

    private static bool Connected(HashSet<Vector2I> cells, Queue<Vector2I> queue)
    {
        if (cells.Count == 0) return false;
        var visited = new HashSet<Vector2I>();
        foreach (var first in cells) { visited.Add(first); queue.Enqueue(first); break; }
        while (queue.TryDequeue(out var cell))
            foreach (var side in Sides)
                if (cells.Contains(cell + side) && visited.Add(cell + side)) queue.Enqueue(cell + side);
        return visited.Count == cells.Count;
    }
}
