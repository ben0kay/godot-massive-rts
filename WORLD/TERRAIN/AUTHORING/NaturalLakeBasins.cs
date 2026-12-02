// Derives recessed beds and still-water levels from eligible painted lake bodies.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class NaturalLakeBasins
{
    private const float PaintSize = WorldPaint.CellSize;
    private const float Spacing = TerrainHeightField.Spacing;
    private const float Freeboard = 0.15f;
    private const float MaximumRelief = 3f;
    private static readonly Vector2I[] Neighbors =
        { Vector2I.Left, Vector2I.Right, Vector2I.Up, Vector2I.Down };

    internal readonly Dictionary<Vector2I, float> Levels = new();
    internal readonly Dictionary<Vector2I, float> BedSamples = new();
    internal int RecessedBodies { get; private set; }
    internal int LegacyBodies { get; private set; }

    internal static NaturalLakeBasins Build(HashSet<Vector2I> water, float depth,
        Func<Vector2, float> baseHeight, HashSet<Vector2I> protectedCells, List<Rect2> protectedBounds)
    {
        var result = new NaturalLakeBasins();
        var remaining = new HashSet<Vector2I>(water);
        var body = new HashSet<Vector2I>();
        var pending = new Queue<Vector2I>();
        foreach (var seed in water)
        {
            if (!remaining.Remove(seed)) continue;
            body.Clear();
            body.Add(seed);
            pending.Enqueue(seed);
            while (pending.TryDequeue(out var cell))
            {
                foreach (var direction in Neighbors)
                {
                    var next = cell + direction;
                    if (!remaining.Remove(next)) continue;
                    body.Add(next);
                    pending.Enqueue(next);
                }
            }

            if (result.TryRecess(body, depth, baseHeight, protectedCells, protectedBounds))
                result.RecessedBodies++;
            else result.LegacyBodies++;
        }
        return result;
    }

    // A native vertex may move only when every adjacent triangle stays inside
    // the same painted body. The surrounding dry samples remain untouched.
    private bool TryRecess(HashSet<Vector2I> body, float depth, Func<Vector2, float> baseHeight,
        HashSet<Vector2I> protectedCells, List<Rect2> protectedBounds)
    {
        if (body.Count < 16 || body.Overlaps(protectedCells)) return false;

        var touched = new HashSet<Vector2I>();
        foreach (var cell in body)
        {
            Vector2 min = (Vector2)cell * PaintSize;
            var area = new Rect2(min, Vector2.One * PaintSize);
            foreach (var bounds in protectedBounds)
                if (area.Intersects(bounds, includeBorders: true)) return false;
            Vector2 lo = min / Spacing, hi = area.End / Spacing;
            for (int z = Mathf.FloorToInt(lo.Y); z <= Mathf.CeilToInt(hi.Y); z++)
            for (int x = Mathf.FloorToInt(lo.X); x <= Mathf.CeilToInt(hi.X); x++)
                touched.Add(new Vector2I(x, z));
        }

        var interior = new HashSet<Vector2I>();
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        foreach (var sample in touched)
        {
            Vector2 point = (Vector2)sample * Spacing;
            float height = baseHeight(point);
            if (!float.IsFinite(height)) return false;
            low = Mathf.Min(low, height);
            high = Mathf.Max(high, height);
            if (ContainsNeighborhood(body, point)) interior.Add(sample);
        }
        if (interior.Count == 0 || high - low > MaximumRelief) return false;

        float level = low - Freeboard;
        var candidateBed = new Dictionary<Vector2I, float>(interior.Count);
        foreach (var sample in interior)
        {
            bool bank = false;
            foreach (var direction in Neighbors)
                if (!interior.Contains(sample + direction)) { bank = true; break; }
            candidateBed.Add(sample, level - depth * (bank ? 0.35f : 1f));
        }
        if (!HasContinuousWater(body, candidateBed, baseHeight, level)) return false;

        foreach (var sample in candidateBed) BedSamples.Add(sample.Key, sample.Value);
        foreach (var cell in body) Levels.Add(cell, level);
        return true;
    }

    // Permit one ring of exposed bank cells. A dry lobe or a break between
    // pools makes the whole painted body use terrain-following water.
    private static bool HasContinuousWater(HashSet<Vector2I> body,
        Dictionary<Vector2I, float> bed, Func<Vector2, float> baseHeight, float level)
    {
        var wet = new HashSet<Vector2I>();
        Vector2I first = default;
        foreach (var cell in body)
        {
            Vector2 point = ((Vector2)cell + Vector2.One * 0.5f) * PaintSize / Spacing;
            var origin = new Vector2I(Mathf.FloorToInt(point.X), Mathf.FloorToInt(point.Y));
            float u = point.X - origin.X, v = point.Y - origin.Y;
            float east = Height(origin + Vector2I.Right), south = Height(origin + Vector2I.Down);
            float height;
            if (u + v <= 1f)
            {
                float near = Height(origin);
                height = near + (east - near) * u + (south - near) * v;
            }
            else
            {
                float far = Height(origin + Vector2I.One);
                height = far + (south - far) * (1f - u) + (east - far) * (1f - v);
            }
            if (height >= level) continue;
            wet.Add(cell);
            first = cell;
        }
        if (wet.Count == 0) return false;

        var fringe = new HashSet<Vector2I>();
        var pending = new Queue<Vector2I>();
        wet.Remove(first);
        pending.Enqueue(first);
        while (pending.TryDequeue(out var cell))
        {
            foreach (var direction in Neighbors)
            {
                var next = cell + direction;
                if (wet.Remove(next)) pending.Enqueue(next);
            }
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                fringe.Add(cell + new Vector2I(x, z));
        }
        return wet.Count == 0 && body.IsSubsetOf(fringe);

        float Height(Vector2I sample) =>
            bed.TryGetValue(sample, out float height) ? height : baseHeight((Vector2)sample * Spacing);
    }

    private static bool ContainsNeighborhood(HashSet<Vector2I> body, Vector2 point)
    {
        Vector2 min = (point - Vector2.One * Spacing) / PaintSize;
        Vector2 max = (point + Vector2.One * Spacing) / PaintSize;
        for (int z = Mathf.FloorToInt(min.Y); z < Mathf.CeilToInt(max.Y); z++)
        for (int x = Mathf.FloorToInt(min.X); x < Mathf.CeilToInt(max.X); x++)
            if (!body.Contains(new Vector2I(x, z))) return false;
        return true;
    }
}
