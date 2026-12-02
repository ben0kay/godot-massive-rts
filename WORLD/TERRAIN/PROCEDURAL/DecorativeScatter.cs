// Selects stable decorative stamps from resolved terrain, optionally using shared habitat preferences.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class DecorativeScatter
{
    internal sealed record Settings(float Coverage, float Clustering, string AssetId);
    internal readonly record struct Counts(int Eligible, int Requested, int Placed, bool Unavailable);

    internal static Counts Populate(WorldPaintData paint, ClimateDefinition climate, Settings settings, int seed,
        DecorativeLayer layer, int edge, TerrainHeightField field, Func<Vector2I, bool> openCell, Func<Vector2, bool> protectedPoint,
        Func<Rect2, bool> protectedFootprint, HabitatMap habitat = null, float habitatInfluence = 0f)
    {
        if (settings == null || settings.Coverage <= 0f) return default;
        var assets = ClimateCatalog.Eligible(climate, SceneryCatalog.CategoryFor(layer))
            .Where(asset => settings.AssetId == null || asset.Id == settings.AssetId)
            .OrderBy(asset => asset.Id, StringComparer.Ordinal).ToArray();
        if (assets.Length == 0) return new Counts(Unavailable: true, Eligible: 0, Requested: 0, Placed: 0);

        int budget = SceneryLodSettings.Current.DecorationBudget(layer);
        float clustering = Mathf.Clamp(settings.Clustering, 0f, 1f);
        int scatterSeed = seed ^ 0x335F910D ^ unchecked((int)layer * 0x1F4A7C95);
        var (maximumDensity, clusterFrequency) = layer switch
        {
            DecorativeLayer.GroundVegetation => (.50f, .055f),
            DecorativeLayer.Shrubs => (.20f, .030f),
            DecorativeLayer.SmallStones => (.16f, .080f),
            DecorativeLayer.FallenWood => (.035f, .042f),
            _ => (1f, .042f),
        };
        float amount = Mathf.Clamp(settings.Coverage, 0f, 1f);
        // Keep the low end sparse while leaving room for dense placement at the top.
        float density = maximumDensity * amount * (.25f + .75f * amount);
        using var noise = clustering > 0f
            ? new FastNoiseLite { Seed = scatterSeed, Frequency = clusterFrequency }
            : null;
        var candidates = new PriorityQueue<(Vector2I Cell, string Id), (float Rank, int Order)>();
        bool useHabitat = habitat != null && habitatInfluence > 0f;
        // Reuse one scratch array across the entire grid; no allocation per cell.
        var weights = useHabitat ? new float[assets.Length] : null;
        bool elongated = layer == DecorativeLayer.FallenWood;
        int eligible = 0;
        for (int z = -edge; z < edge; z++)
        for (int x = -edge; x < edge; x++)
        {
            var cell = new Vector2I(x, z);
            if (!openCell(cell)) continue;
            uint hash = ForestCover.CellSeed(cell) ^ (uint)scatterSeed;
            var center = GroundVegetation.Center(cell);
            if (protectedPoint(center)) continue;
            SceneryDefinition asset;
            float habitatWeight = 1f;
            if (!useHabitat)
            {
                // Preserve the original single sampled asset and clearance path exactly.
                asset = assets[(int)(GroundVegetation.Sample(hash, 0) * assets.Length)];
                if (!Fits(asset.Decoration)) continue;
            }
            else
            {
                if (!habitat.TryGet(cell, out var sample)) continue;
                float total = 0f;
                for (int i = 0; i < assets.Length; i++)
                {
                    var decoration = assets[i].Decoration;
                    float weight = decoration.Habitat?.Weight(sample.Tags, habitatInfluence) ?? 1f;
                    // Only legal, suitable assets enter the weighted selection.
                    weights[i] = weight > 0f && Fits(decoration) ? weight : 0f;
                    total += weights[i];
                }
                if (total <= 0f) continue;

                float target = GroundVegetation.Sample(hash, 0) * total;
                int chosen = -1;
                for (int i = 0; i < assets.Length; i++)
                {
                    if (weights[i] <= 0f) continue;
                    chosen = i; // Also protects the last positive choice from rounding.
                    target -= weights[i];
                    if (target < 0f) break;
                }
                if (chosen < 0) continue;
                asset = assets[chosen];
                habitatWeight = weights[chosen];
            }
            eligible++;
            if (budget == 0) continue;
            float random = GroundVegetation.Sample(hash, 1);
            float local = noise == null ? random : noise.GetNoise2D(center.X, center.Y) * .5f + .5f;
            float rank = Mathf.Lerp(random, local, clustering * .94f);
            // Weighted priority keeps the seeded clustering field and existing
            // top-budget selection. Lower suitability reduces priority without
            // prohibiting placement (unless the resolved weight is zero).
            if (habitatWeight != 1f)
                rank = Mathf.Pow(Mathf.Clamp(rank, 0f, 1f), 1f / habitatWeight);
            candidates.Enqueue((cell, asset.Id), (rank, -eligible));
            if (candidates.Count > (elongated ? budget * 4 : budget)) candidates.Dequeue();

            bool Fits(DecorativeAppearance decoration)
            {
                if (decoration.HalfLength > 0f)
                {
                    var bounds = GroundVegetation.Footprint(cell, decoration);
                    var first = GroundVegetation.FootprintCell(bounds.Position);
                    var last = GroundVegetation.FootprintCell(bounds.End);
                    return first.X >= -edge && first.Y >= -edge && last.X < edge && last.Y < edge &&
                        CellsOpen(first, last) && !protectedFootprint(bounds) &&
                        GroundVegetation.FitsLongSurface(field, center, bounds, out _);
                }
                float radius = decoration.Radius;
                for (int dz = -1; dz <= 1; dz += 2)
                for (int dx = -1; dx <= 1; dx += 2)
                    if (protectedPoint(center + new Vector2(dx, dz) * radius)) return false;
                return GroundVegetation.FitsSurface(field, center, radius, out _);
            }
        }
        int desired = Mathf.RoundToInt(eligible * density);
        var stamps = paint.DecorativeCells(layer);
        if (elongated)
        {
            var ranked = new Stack<(Vector2I Cell, string Id)>();
            while (candidates.TryDequeue(out var candidate, out _)) ranked.Push(candidate);
            int target = Math.Min(desired, budget);
            while (stamps.Count < target && ranked.TryPop(out var candidate))
            {
                var asset = SceneryCatalog.DecorativeProp(candidate.Id);
                var bounds = GroundVegetation.Footprint(candidate.Cell, asset.Decoration);
                if (!GroundVegetation.OverlapsLongProp(candidate.Cell, bounds, stamps))
                    stamps.Add(candidate.Cell, candidate.Id);
            }
        }
        else
        {
            while (candidates.Count > desired) candidates.Dequeue();
            while (candidates.TryDequeue(out var stamp, out _)) stamps.Add(stamp.Cell, stamp.Id);
        }
        return new Counts(eligible, desired, stamps.Count, false);

        bool CellsOpen(Vector2I first, Vector2I last)
        {
            for (int z = first.Y; z <= last.Y; z++)
            for (int x = first.X; x <= last.X; x++)
                if (!openCell(new Vector2I(x, z))) return false;
            return true;
        }
    }
}
