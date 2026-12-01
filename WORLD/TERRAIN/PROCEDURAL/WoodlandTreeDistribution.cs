// Samples and saves species-specific visual trunks after forest coverage and species are fixed.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class WoodlandTreeDistribution
{
    private const int AttemptsPerCell = 16;
    private static readonly Vector2I[] Neighbors = { Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down };

    private readonly record struct Profile(string Family, bool Dense, float Density, float Spacing, float Variation);
    internal readonly record struct SpeciesCount(string Name, int Regular, int Dense);

    // =========================================================
    internal static SpeciesCount[] Generate(WorldPaintData paint, List<Vector2I> forest,
        HashSet<Vector2I> denseForest, int seed, Func<Vector2, bool> allowsTrunk)
    {
        var custom = new Dictionary<Vector2I, Profile>();
        var profiles = new Dictionary<(string Family, bool Dense), Profile>();
        bool enabled = ForestBatchSettings.ProceduralTreeDistributionEnabled;
        float bucketSize = WorldPaint.CellSize;
        foreach (var cell in forest)
        {
            var (family, painted) = paint.ForestFamilyAt(cell);
            bool dense = denseForest.Contains(cell);
            var key = (family, dense);
            if (!profiles.TryGetValue(key, out var profile))
            {
                int variant = SceneryCatalog.Variant(family);
                var distribution = variant >= 0 ? SceneryCatalog.Appearance(variant).Distribution : null;
                profile = distribution is { Enabled: true }
                    ? new Profile(family, dense, Mathf.Clamp(dense ? distribution.DenseDensity : distribution.RegularDensity, 0f, 1f),
                        Mathf.Clamp(dense ? distribution.DenseMinimumSpacing : distribution.RegularMinimumSpacing, .25f, 6f),
                        Mathf.Clamp(distribution.PositionVariation, 0f, 1f))
                    : new Profile(family, dense, 1f, 0f, 0f);
                profiles.Add(key, profile);
            }
            if (!enabled || painted || profile.Spacing <= 0f) continue;
            custom.Add(cell, profile);
            bucketSize = Mathf.Max(bucketSize, profile.Spacing);
        }

        var counts = new Dictionary<string, (int Regular, int Dense)>(StringComparer.Ordinal);
        var buckets = new Dictionary<Vector2I, List<(Vector2 Center, float Spacing)>>();
        foreach (var cell in forest)
        {
            if (custom.ContainsKey(cell)) continue;
            bool dense = denseForest.Contains(cell);
            int count = ForestTreePlacement.LegacyCount(dense);
            AddCount(paint.ForestFamilyAt(cell).Family, dense, count);
            if (custom.Count == 0) continue;
            for (int i = 0; i < count; i++)
            {
                uint visualSeed = ForestTreePlacement.LegacySeed(cell, i);
                Reserve(ForestTreePlacement.LegacyCenter(cell, dense, i, visualSeed), 0f);
            }
        }

        var placements = new Dictionary<Vector2I, List<Vector3>>();
        var visited = new HashSet<Vector2I>();
        var frontier = new Queue<Vector2I>();
        var region = new List<Vector2I>();
        // Give dense patches first access to transition space. Hashing makes the order
        // independent of dictionary iteration and avoids sweep lines through woodland.
        foreach (var first in custom.Keys.OrderByDescending(cell => custom[cell].Dense)
            .ThenBy(cell => Hash(seed, cell, 0x52A71B19u)).ThenBy(cell => cell.Y).ThenBy(cell => cell.X))
        {
            if (!visited.Add(first)) continue;
            var profile = custom[first];
            region.Clear();
            frontier.Enqueue(first);
            while (frontier.TryDequeue(out var member))
            {
                region.Add(member);
                foreach (var direction in Neighbors)
                {
                    var next = member + direction;
                    if (custom.TryGetValue(next, out var neighbor) && neighbor == profile && visited.Add(next))
                        frontier.Enqueue(next);
                }
            }

            int legacy = ForestTreePlacement.LegacyCount(profile.Dense);
            int target = profile.Density > 0f ? Mathf.Max(1, Mathf.RoundToInt(region.Count * legacy * profile.Density)) : 0;
            int accepted = 0;
            var ordered = region.OrderBy(cell => Hash(seed, cell, 0xB3472BD9u))
                .ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();
            for (int attempt = 0; attempt < AttemptsPerCell && accepted < target; attempt++)
            {
                uint salt = unchecked((uint)(attempt + 1) * 0x9E3779B9u);
                int firstIndex = (int)(Hash(seed, first, salt) % (uint)ordered.Length);
                for (int i = 0; i < ordered.Length; i++)
                {
                    var cell = ordered[(firstIndex + i) % ordered.Length];
                    placements.TryGetValue(cell, out var trees);
                    if ((trees?.Count ?? 0) >= legacy) continue;
                    uint offsetSeed = Hash(seed, cell, salt ^ 0x9C213B01u);
                    Vector2 jitter = new((offsetSeed & 0xffffu) / 65535f - .5f, (offsetSeed >> 16) / 65535f - .5f);
                    Vector2 local = (Vector2.One * .5f + jitter * profile.Variation * .96f) * WorldPaint.CellSize;
                    Vector2 center = (Vector2)cell * WorldPaint.CellSize + local;
                    if (!HasRoom(center, profile.Spacing) || !allowsTrunk(center)) continue;
                    Reserve(center, profile.Spacing);
                    if (trees == null) placements.Add(cell, trees = new List<Vector3>());
                    uint visualSeed = Hash(seed, cell, salt ^ 0xE135A7BDu) & 0xffffffu;
                    trees.Add(new Vector3(local.X, local.Y, visualSeed));
                    if (++accepted == target) break;
                }
            }
            AddCount(profile.Family, profile.Dense, accepted);
        }

        foreach (var cell in forest)
            if (custom.ContainsKey(cell))
                paint.GeneratedForestTrees.Add(cell, placements.TryGetValue(cell, out var trees)
                    ? trees.ToArray() : Array.Empty<Vector3>());

        return counts.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry =>
            {
                int variant = SceneryCatalog.Variant(entry.Key);
                string name = variant >= 0 ? SceneryCatalog.Tree(variant).Name : entry.Key;
                return new SpeciesCount(name, entry.Value.Regular, entry.Value.Dense);
            }).ToArray();

        void AddCount(string family, bool dense, int count)
        {
            counts.TryGetValue(family, out var total);
            counts[family] = dense ? (total.Regular, total.Dense + count) : (total.Regular + count, total.Dense);
        }

        Vector2I Bucket(Vector2 center) => new(Mathf.FloorToInt(center.X / bucketSize), Mathf.FloorToInt(center.Y / bucketSize));

        void Reserve(Vector2 center, float spacing)
        {
            var key = Bucket(center);
            if (!buckets.TryGetValue(key, out var trunks)) buckets.Add(key, trunks = new());
            trunks.Add((center, spacing));
        }

        bool HasRoom(Vector2 center, float spacing)
        {
            var key = Bucket(center);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                if (!buckets.TryGetValue(key + new Vector2I(x, z), out var trunks)) continue;
                foreach (var trunk in trunks)
                {
                    float distance = Mathf.Max(spacing, trunk.Spacing);
                    if (trunk.Center.DistanceSquaredTo(center) < distance * distance) return false;
                }
            }
            return true;
        }
    }

    private static uint Hash(int seed, Vector2I cell, uint salt) =>
        TreeAppearance.JitterSeed(unchecked((uint)seed ^ ForestCover.CellSeed(cell) ^ salt));
}
