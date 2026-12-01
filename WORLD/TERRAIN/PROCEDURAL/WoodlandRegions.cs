// Assigns living forest species to connected woodland regions during generation.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class WoodlandRegions
{
    internal sealed record Settings(float Diversity = 1f, float Size = .6f, float Blending = .1f,
        IReadOnlyCollection<string> SpeciesIds = null);

    internal readonly record struct SpeciesCount(string Name, Color Color, int Cells);

    private static readonly Vector2I[] Neighbors = { Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down };

    internal static SceneryDefinition[] EligiblePool(ClimateDefinition climate, IEnumerable<string> selectedIds)
    {
        var enabled = selectedIds?.ToHashSet(StringComparer.Ordinal);
        return ClimateCatalog.Eligible(climate, SceneryCategory.Trees)
            .Where(tree => enabled == null || enabled.Contains(tree.Id))
            .OrderBy(tree => tree.Id, StringComparer.Ordinal).ToArray();
    }

    // =========================================================
    internal static SpeciesCount[] Assign(WorldPaintData paint, HashSet<Vector2I> forest, int seed,
        Settings settings, SceneryDefinition[] pool, SceneryDefinition climateDefault)
    {
        if (pool.Length == 0)
            throw new InvalidOperationException("Select at least one eligible species for Regional woodlands.");

        var random = new Random(unchecked(seed ^ 0x42AD785C));
        random.Shuffle(pool.AsSpan());
        int preferred = Array.FindIndex(pool, tree => tree.Id == climateDefault.Id);
        if (preferred >= 0)
        {
            (pool[0], pool[preferred]) = (pool[preferred], pool[0]);
        }

        paint.DefaultForestFamily = pool[0].Id;
        if (forest.Count == 0) return Array.Empty<SpeciesCount>();
        int speciesLimit = 1 + Mathf.RoundToInt(Mathf.Clamp(settings.Diversity, 0f, 1f) * (pool.Length - 1));
        if (speciesLimit == 1) return new[] { Count(pool[0], forest.Count) };

        // A bucket spans about 24–112 world units. Only substantially occupied
        // buckets seed a region, so narrow edges inherit their neighbors' species.
        int spacing = Mathf.Max(3, Mathf.RoundToInt(Mathf.Lerp(24f, 112f, Mathf.Clamp(settings.Size, 0f, 1f)) / WorldPaint.CellSize));
        int minimumAnchorCells = Mathf.Max(4, spacing * spacing / 5);
        var remaining = new HashSet<Vector2I>(forest);
        var regionByCell = new Dictionary<Vector2I, int>(forest.Count);
        var regionSizes = new List<int>();
        var frontier = new Queue<Vector2I>();
        var component = new List<Vector2I>();
        var buckets = new Dictionary<Vector2I, (int Count, uint Rank, Vector2I Anchor)>();
        int offsetX = random.Next(spacing), offsetY = random.Next(spacing);

        foreach (var first in forest.OrderBy(cell => cell.Y).ThenBy(cell => cell.X))
        {
            if (!remaining.Remove(first)) continue;
            component.Clear();
            frontier.Enqueue(first);
            while (frontier.TryDequeue(out var cell))
            {
                component.Add(cell);
                foreach (var direction in Neighbors)
                    if (remaining.Remove(cell + direction)) frontier.Enqueue(cell + direction);
            }

            buckets.Clear();
            if (component.Count >= minimumAnchorCells * 2)
            {
                foreach (var cell in component)
                {
                    var bucket = new Vector2I(Mathf.FloorToInt((cell.X + offsetX) / (float)spacing),
                        Mathf.FloorToInt((cell.Y + offsetY) / (float)spacing));
                    uint rank = Hash(seed, cell, 0x7F5C24A1u);
                    if (!buckets.TryGetValue(bucket, out var entry) || rank < entry.Rank)
                        buckets[bucket] = (entry.Count + 1, rank, cell);
                    else buckets[bucket] = (entry.Count + 1, entry.Rank, entry.Anchor);
                }

                foreach (var entry in buckets.OrderBy(item => item.Key.Y).ThenBy(item => item.Key.X))
                {
                    if (entry.Value.Count < minimumAnchorCells) continue;
                    regionByCell.Add(entry.Value.Anchor, regionSizes.Count);
                    regionSizes.Add(1);
                    frontier.Enqueue(entry.Value.Anchor);
                }
            }

            if (frontier.Count == 0)
            {
                int region = regionSizes.Count;
                regionSizes.Add(component.Count);
                foreach (var cell in component) regionByCell.Add(cell, region);
                continue;
            }

            // Every anchor expands through the existing forest mask at the same
            // rate. Fixed queue order resolves ties, and gaps block expansion.
            while (frontier.TryDequeue(out var cell))
            {
                int region = regionByCell[cell];
                foreach (var direction in Neighbors)
                {
                    var next = cell + direction;
                    if (!forest.Contains(next) || !regionByCell.TryAdd(next, region)) continue;
                    regionSizes[region]++;
                    frontier.Enqueue(next);
                }
            }
        }

        var largestFirst = Enumerable.Range(0, regionSizes.Count)
            .OrderByDescending(region => regionSizes[region]).ThenBy(region => region).ToArray();
        int majorRegions = largestFirst.Count(region => regionSizes[region] >= 4);
        speciesLimit = Math.Min(speciesLimit, Math.Max(1, majorRegions));
        var speciesByRegion = new int[regionSizes.Count];
        for (int i = 0; i < majorRegions; i++)
            speciesByRegion[largestFirst[i]] = i % speciesLimit;

        var assignments = new Dictionary<Vector2I, int>(forest.Count);
        var counts = new int[speciesLimit];
        float blending = Mathf.Clamp(settings.Blending, 0f, 1f);
        foreach (var entry in regionByCell)
        {
            int species = speciesByRegion[entry.Value];
            uint hash = Hash(seed, entry.Key, 0xB3C94172u);
            // Use original region membership so blended cells cannot propagate
            // inward. Each eligible boundary cell can borrow a neighbor's family.
            if (speciesLimit > 1 && (hash >> 8) / 16777216f < blending * .5f)
            {
                int start = (int)(hash & 3u);
                for (int i = 0; i < Neighbors.Length; i++)
                {
                    if (!regionByCell.TryGetValue(entry.Key + Neighbors[(start + i) & 3], out int neighbor)) continue;
                    int secondary = speciesByRegion[neighbor];
                    if (secondary == species) continue;
                    species = secondary;
                    break;
                }
            }
            assignments.Add(entry.Key, species);
            counts[species]++;
        }

        int dominant = Array.IndexOf(counts, counts.Max());
        paint.DefaultForestFamily = pool[dominant].Id;
        var generated = paint.GeneratedForestFamilies;
        foreach (var entry in assignments)
            if (entry.Value != dominant) generated.Add(entry.Key, pool[entry.Value].Id);

        return Enumerable.Range(0, counts.Length).Where(index => counts[index] > 0)
            .Select(index => Count(pool[index], counts[index])).ToArray();
    }

    private static SpeciesCount Count(SceneryDefinition tree, int cells) =>
        new(tree.Name, tree.PreviewColor ?? (tree.Palette.WoodlandTint ? new Color("#28543d") : tree.Palette.Base), cells);

    private static uint Hash(int seed, Vector2I cell, uint salt)
    {
        uint hash = ForestCover.CellSeed(cell) ^ (uint)seed ^ salt;
        hash = unchecked((hash ^ (hash >> 16)) * 0x7FEB352Du);
        hash = unchecked((hash ^ (hash >> 15)) * 0x846CA68Bu);
        return hash ^ (hash >> 16);
    }
}
