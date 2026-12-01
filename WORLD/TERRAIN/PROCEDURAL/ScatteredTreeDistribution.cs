// Seeds bounded decorative trees near woodland edges, independently of forest paint.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class ScatteredTreeDistribution
{
    private static readonly Vector2I[] Sides = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    private readonly record struct Candidate(Vector2I Cell, Vector2I Source, int Distance, float Rank);

    internal static void Populate(WorldPaintData paint, IEnumerable<Vector2I> orderedForest, HashSet<Vector2I> forest,
        int seed, float density, int edge, Func<Vector2I, bool> canPlace)
    {
        int limit = ForestBatchSettings.ScatteredTreeLimit;
        if (limit == 0 || forest.Count == 0 || !float.IsFinite(density) || density <= 0f) return;
        density = Mathf.Clamp(density, 0f, 1f);
        var candidates = new Dictionary<Vector2I, Candidate>();
        uint salt = unchecked((uint)seed ^ 0xc818ef37u);
        foreach (var source in orderedForest)
        {
            bool boundary = false;
            foreach (var side in Sides)
                if (!forest.Contains(source + side)) { boundary = true; break; }
            if (!boundary) continue;
            // Small pockets roughly 4–10 world units from a woodland boundary.
            for (int z = -5; z <= 5; z++)
            for (int x = -5; x <= 5; x++)
            {
                int distance = x * x + z * z;
                if (distance < 4 || distance > 25) continue;
                var cell = source + new Vector2I(x, z);
                if (cell.X < -edge || cell.X >= edge || cell.Y < -edge || cell.Y >= edge || forest.Contains(cell)) continue;
                if (candidates.TryGetValue(cell, out var prior) &&
                    (prior.Distance < distance || (prior.Distance == distance &&
                     (prior.Source.X < source.X || (prior.Source.X == source.X && prior.Source.Y <= source.Y))))) continue;
                uint hash = ForestCover.CellSeed(cell) ^ salt;
                var group = new Vector2I(Mathf.FloorToInt(cell.X / 4f), Mathf.FloorToInt(cell.Y / 4f));
                float cluster = GroundVegetation.Sample(ForestCover.CellSeed(group) ^ salt, 2);
                float rank = GroundVegetation.Sample(hash, 1) * .58f + cluster * .42f - distance * .006f;
                candidates[cell] = new Candidate(cell, source, distance, rank);
            }
        }
        var ranked = new List<Candidate>(candidates.Values);
        ranked.Sort((a, b) =>
        {
            int compare = b.Rank.CompareTo(a.Rank);
            if (compare != 0) return compare;
            compare = a.Cell.X.CompareTo(b.Cell.X);
            return compare != 0 ? compare : a.Cell.Y.CompareTo(b.Cell.Y);
        });
        // A sparse share of the available fringe, never the whole map.
        int target = Mathf.Min(limit, Mathf.CeilToInt(ranked.Count * density * .10f));
        foreach (var candidate in ranked)
        {
            if (paint.ScatteredTreeCells.Count >= target) break;
            bool besideForest = false;
            foreach (var side in Sides)
                if (forest.Contains(candidate.Cell + side)) { besideForest = true; break; }
            if (besideForest || !canPlace(candidate.Cell)) continue;
            bool crowded = false;
            foreach (var side in Sides)
                if (paint.ScatteredTreeCells.ContainsKey(candidate.Cell + side)) { crowded = true; break; }
            if (crowded) continue;
            var (family, _) = paint.ForestFamilyAt(candidate.Source);
            paint.ScatteredTreeCells.Add(candidate.Cell, family);
        }
    }
}
