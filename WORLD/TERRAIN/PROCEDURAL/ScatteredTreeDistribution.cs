// Seeds decorative tree stamps along woodland edges or in open terrain.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class ScatteredTreeDistribution
{
    internal const float LegacyClustering = .25f;
    internal sealed record Options(bool DependOnForest, string SpeciesId, float Clustering)
    {
        internal bool UsesLegacyDistribution => DependOnForest && Clustering == LegacyClustering;
    }
    internal static IEnumerable<SceneryDefinition> Species => SceneryCatalog.All.Where(
        item => item.Placement == SceneryPlacement.ForestCell && item.Role == TreeRole.Living &&
            (item.LegacyTreeVariant >= 0 || item.MeshProvider != null));

    private static readonly Vector2I[] Sides = { Vector2I.Up, Vector2I.Right, Vector2I.Down, Vector2I.Left };
    private readonly record struct Candidate(Vector2I Cell, Vector2I Source, int Distance, float Rank);

    internal static void Populate(WorldPaintData paint, IEnumerable<Vector2I> orderedForest, HashSet<Vector2I> forest,
        int seed, float density, int edge, Options options, Func<Vector2I, bool> canPlace)
    {
        int limit = ForestBatchSettings.ScatteredTreeLimit;
        if (limit == 0 || !float.IsFinite(density) || density <= 0f) return;
        options ??= new Options(true, null, LegacyClustering);
        density = Mathf.Clamp(density, 0f, 1f);
        if (!options.DependOnForest)
        {
            var species = Species.FirstOrDefault(item => item.Id == options.SpeciesId) ?? Species.First();
            // At full density request one tree per 250 paint cells, capped by the master budget.
            int openTarget = Mathf.Min(limit, Mathf.CeilToInt(4f * edge * edge * density * .004f));
            PopulateGroups(paint, null, null, forest, species.Id, seed, edge, openTarget, options.Clustering, canPlace);
            return;
        }
        if (forest.Count == 0) return;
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
        if (!options.UsesLegacyDistribution)
        {
            PopulateGroups(paint, ranked, candidates, forest, null, seed, edge, target, options.Clustering, canPlace);
            return;
        }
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

    // =========================================================
    // Group size spends the same tree budget. Every member goes through the
    // same suitability and clearance checks as its anchor.
    private static void PopulateGroups(WorldPaintData paint, List<Candidate> fringe,
        Dictionary<Vector2I, Candidate> fringeByCell, HashSet<Vector2I> forest, string speciesId,
        int seed, int edge, int target, float clustering, Func<Vector2I, bool> canPlace)
    {
        if (paint.ScatteredTreeCells.Count >= target) return;
        clustering = float.IsFinite(clustering) ? Mathf.Clamp(clustering, 0f, 1f) : LegacyClustering;
        int maximumGroup = 1 + Mathf.RoundToInt(Mathf.Max(0f, clustering - .125f) * 8f);
        int minimumGroup = clustering >= .75f ? 2 : 1;
        var random = new Random(unchecked(seed ^ 0x4510d7b9));
        var radii = new Dictionary<string, float>(StringComparer.Ordinal);
        float maximumRadius = 0f;
        foreach (var item in Species)
        {
            var appearance = item.Tree ?? TreeAppearance.Woodland;
            float radius = Mathf.Max(appearance.MaximumWidth * appearance.CrownRadius,
                (appearance.Distribution?.RegularMinimumSpacing ?? WorldPaint.CellSize) * .5f);
            radii[item.Id] = radius;
            maximumRadius = Mathf.Max(maximumRadius, radius);
        }
        int attempts = fringe?.Count ?? Math.Max(64, target * 12);
        for (int i = 0; i < attempts && paint.ScatteredTreeCells.Count < target; i++)
        {
            var center = fringe == null
                ? new Vector2I(random.Next(-edge, edge), random.Next(-edge, edge))
                : fringe[i].Cell;
            if (!TryPlace(center, anchor: true)) continue;
            // Bias toward the smaller end, especially where the only larger option is a pair.
            double roll = random.NextDouble();
            int groupSize = minimumGroup + (int)(roll * roll * (maximumGroup - minimumGroup + 1));
            int radius = Math.Min(7, 2 + groupSize);
            int groupAttempts = groupSize * 6;
            int remaining = groupSize - 1;
            for (int attempt = 0; attempt < groupAttempts && remaining > 0 && paint.ScatteredTreeCells.Count < target; attempt++)
            {
                var offset = new Vector2I(random.Next(-radius, radius + 1), random.Next(-radius, radius + 1));
                if (offset.LengthSquared() > radius * radius) continue;
                if (TryPlace(center + offset, anchor: false)) remaining--;
            }
        }

        bool TryPlace(Vector2I cell, bool anchor)
        {
            if (cell.X < -edge || cell.X >= edge || cell.Y < -edge || cell.Y >= edge ||
                paint.ScatteredTreeCells.ContainsKey(cell) || forest.Contains(cell)) return false;
            string family = speciesId;
            if (fringeByCell != null)
            {
                if (!fringeByCell.TryGetValue(cell, out var candidate)) return false;
                (family, _) = paint.ForestFamilyAt(candidate.Source);
            }
            foreach (var side in Sides)
                if (forest.Contains(cell + side)) return false;
            float radius = radii.GetValueOrDefault(family, WorldPaint.CellSize * .5f);
            // Keep anchors apart even at 0%, while allowing members to pack at species spacing.
            float anchorSpacing = anchor ? WorldPaint.CellSize * 3f : 0f;
            int reach = Mathf.CeilToInt(Mathf.Max(anchorSpacing, radius + maximumRadius) / WorldPaint.CellSize);
            float cellSizeSquared = WorldPaint.CellSize * WorldPaint.CellSize;
            for (int z = -reach; z <= reach; z++)
            for (int x = -reach; x <= reach; x++)
            {
                var offset = new Vector2I(x, z);
                if (!paint.ScatteredTreeCells.TryGetValue(cell + offset, out var neighbour)) continue;
                float spacing = Mathf.Max(anchorSpacing, radius + radii.GetValueOrDefault(neighbour, WorldPaint.CellSize * .5f));
                if (offset.LengthSquared() * cellSizeSquared < spacing * spacing) return false;
            }
            if (!canPlace(cell)) return false;
            paint.ScatteredTreeCells.Add(cell, family);
            return true;
        }
    }
}
