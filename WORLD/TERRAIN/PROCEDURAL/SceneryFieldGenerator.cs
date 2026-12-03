// Places connected scenery patches on the resolved paint grid using an independent seeded stream.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class SceneryFieldGenerator
{
    internal sealed record Settings(string AssetId, float Amount, float Size, float EdgeIrregularity = -1f, Vector4? Appearance = null);
    private enum Shape { Square, Rectangle, Irregular, Composite }
    [Flags]
    internal enum Limit { None = 0, Unavailable = 1, Coverage = 2, Attempts = 4, PatchCount = 8 }

    internal readonly record struct Counts(int RequestedFields, int PlacedFields,
        int MaximumCells, int OccupiedCells, int RejectedAttempts, Limit Limits);

    // =========================================================
    // Amount scales count and coverage; size scales dimensions independently.
    internal static FieldGenerationProfile Configure(FieldGenerationProfile authored, Settings settings)
    {
        float amount = Fraction(settings.Amount);
        float size = .6f + .8f * Fraction(settings.Size);
        int minimum = Math.Clamp(Mathf.RoundToInt(authored.MinimumDimension * size), 2, 32);
        int maximum = Math.Clamp(Mathf.RoundToInt(authored.MaximumDimension * size), minimum, 32);
        float multiplier = .25f + 1.75f * amount;
        return authored with
        {
            PatchCount = amount <= 0f ? 0 : Math.Max(1, Mathf.RoundToInt(authored.PatchCount * multiplier)),
            MaximumCoverage = amount <= 0f ? 0f : authored.MaximumCoverage * multiplier,
            MinimumDimension = minimum, MaximumDimension = maximum,
            EdgeIrregularity = settings.EdgeIrregularity < 0f ? authored.EdgeIrregularity : Fraction(settings.EdgeIrregularity)
        };
    }

    // The caller supplies resolved cliff/protected/building clearance and an optional shared habitat analysis.
    internal static Counts Populate(WorldPaintData paint, string fieldId, ClimateDefinition climate,
        int seed, int edge, TerrainHeightField surface, Func<Rect2, bool> footprintAllowed, HabitatMap habitat = null,
        FieldGenerationProfile configured = null, Vector4? appearance = null)
    {
        var asset = SceneryCatalog.FieldAsset(fieldId);
        var profile = configured ?? asset?.Field.Generation;
        if (asset?.Field.Visual == null || profile == null || edge <= 0 || footprintAllowed == null ||
            !ClimateCatalog.Supports(climate, asset) ||
            (asset.Field.Habitat != null && habitat == null))
            return new Counts(0, 0, 0, 0, 0, Limit.Unavailable);

        int width = 2 * edge;
        float scale = profile.Scaling == FieldMapScaling.ByMapWidth ? width / 128f : 1f;
        int requested = Mathf.CeilToInt(Math.Clamp(profile.PatchCount, 0, 128) * scale);
        int target = Math.Min(requested, Math.Clamp(profile.PatchLimit, 0, 128));
        int budget = Mathf.FloorToInt(width * width * Fraction(profile.MaximumCoverage));
        int clusters = Math.Clamp(asset.Field.Visual.ClustersPerCell, 1, 4);
        budget = Math.Min(budget, Math.Max(0, asset.Field.Visual.InstanceBudget) / clusters);
        int usedInstances = 0;
        foreach (var stamp in paint.SceneryFieldCells)
        {
            var existing = SceneryCatalog.FieldAsset(stamp.Value)?.Field.Visual;
            if (existing != null) usedInstances += Math.Clamp(existing.ClustersPerCell, 1, 4);
        }
        int min = Math.Clamp(profile.MinimumDimension, 2, 32);
        int max = Math.Clamp(profile.MaximumDimension, min, 32);
        int gap = Math.Clamp(profile.MinimumGap, 0, 16);
        var limits = target < requested ? Limit.PatchCount : Limit.None;
        if (target == 0) return new Counts(requested, 0, budget, 0, 0, limits);
        if (width < min) return new Counts(requested, 0, budget, 0, 0, limits | Limit.Unavailable);
        int minimumCells = profile.OrganicPatches ? Math.Max(4, min * min / 2) : min * min;
        if (budget < minimumCells) return new Counts(requested, 0, budget, 0, 0, limits | Limit.Coverage);

        var cells = paint.SceneryFieldCells;
        var growth = asset.Field.Visual.Growth;
        Vector4? overrideAppearance = growth?.Normalize(appearance);
        bool saveAppearance = growth != null && overrideAppearance.Value != growth.Defaults;
        int remaining = budget;
        foreach (var item in cells)
            if (item.Value == fieldId && item.Key.X >= -edge && item.Key.X < edge &&
                item.Key.Y >= -edge && item.Key.Y < edge) remaining--;
        remaining = Math.Min(remaining, Math.Max(0, SceneryLodSettings.Current.FieldBudget - usedInstances) / clusters);
        int placed = 0, occupied = 0, rejected = 0;
        var blocked = new HashSet<Vector2I>(paint.WaterCells);
        blocked.UnionWith(paint.RockCells);
        blocked.UnionWith(paint.RoadCells);
        blocked.UnionWith(paint.ForestCells);
        blocked.UnionWith(paint.DenseForestCells);
        blocked.UnionWith(paint.ScatteredTreeCells.Keys);
        blocked.UnionWith(paint.IndustrialWallCells);
        blocked.UnionWith(paint.BlueWallCells);
        blocked.UnionWith(paint.RedWallCells);
        blocked.UnionWith(paint.BlueBarricadeCells);
        blocked.UnionWith(paint.RedBarricadeCells);
        foreach (var item in paint.RubbleCells)
            if (item.Value == (int)WorldPaint.RubbleKind.Ruin) blocked.Add(item.Key);
        var patch = new List<Vector2I>(max * max);
        var random = new Random(unchecked(seed ^ (int)SceneryFieldDefinition.IdSeed(fieldId) ^ 0x52370F42));
        int attemptBudget = Math.Clamp(profile.AttemptBudget, 0, 512);
        float minAspect = 1f + 7f * Fraction((profile.MinimumAspect - 1f) / 7f);
        float maxAspect = Math.Max(minAspect, 1f + 7f * Fraction((profile.MaximumAspect - 1f) / 7f));
        int maxSide = Math.Min(max, width);
        float irregularity = Fraction(profile.EdgeIrregularity);
        for (int attempt = 0; attempt < attemptBudget && placed < target; attempt++)
        {
            if (remaining < minimumCells) { limits |= Limit.Coverage; break; }
            var shape = ChooseShape(random, profile.ShapeWeights);
            int shortSide = random.Next(min, maxSide + 1);
            int longSide = shortSide;
            if (shape != Shape.Square)
            {
                int lower = Mathf.CeilToInt(shortSide * minAspect);
                int upper = Math.Min(maxSide, Mathf.FloorToInt(shortSide * maxAspect));
                if (lower > upper) { rejected++; continue; }
                longSide = random.Next(lower, upper + 1);
            }
            bool flip = random.Next(2) == 0;
            int w = flip ? longSide : shortSide, h = flip ? shortSide : longSide;
            var origin = new Vector2I(random.Next(-edge, edge - w + 1), random.Next(-edge, edge - h + 1));
            if (profile.OrganicPatches) OrganicPatch(patch, origin, w, h, irregularity, random);
            else ShapePatch(patch, origin, w, h, min, shape, irregularity, random);
            if (!profile.OrganicPatches && patch.Count > remaining) { limits |= Limit.Coverage; rejected++; continue; }

            // Check the bounding rectangle plus a conservative Chebyshev gap against prior fields.
            bool clear = true;
            for (int z = -gap; z < h + gap && clear; z++)
            for (int x = -gap; x < w + gap && clear; x++)
                clear = !cells.ContainsKey(origin + new Vector2I(x, z));
            if (!clear || !Eligible(patch)) { rejected++; continue; }
            if (patch.Count > remaining) { limits |= Limit.Coverage; rejected++; continue; }

            foreach (var cell in patch)
            {
                cells.Add(cell, fieldId);
                if (saveAppearance) paint.SceneryFieldAppearance[cell] = overrideAppearance.Value;
                else paint.SceneryFieldAppearance.Remove(cell);
            }
            occupied += patch.Count;
            remaining -= patch.Count;
            placed++;
        }
        if (placed < target)
        {
            if (remaining < minimumCells) limits |= Limit.Coverage;
            else limits |= Limit.Attempts;
        }
        if (placed > 0) paint.EmitChanged();
        return new Counts(requested, placed, budget, occupied, rejected, limits);

        bool Eligible(List<Vector2I> patchCells)
        {
            int originalCount = patchCells.Count;
            if (profile.OrganicPatches)
            {
                // Let organic edges conform to existing terrain rather than reject
                // an entire large patch because one edge touches a rock or slope.
                patchCells.RemoveAll(cell => !CellEligible(cell, out _));
                if (patchCells.Count < Math.Max(minimumCells, Mathf.CeilToInt(originalCount * .60f))) return false;
                KeepLargestConnected(patchCells);
                if (patchCells.Count < Math.Max(minimumCells, Mathf.CeilToInt(originalCount * .60f))) return false;
            }
            float suitability = 0f;
            foreach (var cell in patchCells)
            {
                if (!CellEligible(cell, out float weight)) return false;
                suitability += weight;
            }
            return asset.Field.Habitat == null || random.NextDouble() < suitability / patchCells.Count;
        }

        bool CellEligible(Vector2I cell, out float weight)
        {
            weight = 1f;
            var bounds = new Rect2((Vector2)cell * WorldPaint.CellSize, Vector2.One * WorldPaint.CellSize);
            if (blocked.Contains(cell) || !footprintAllowed(bounds) ||
                !GroundVegetation.FitsSurface(surface, bounds.GetCenter(), FieldClearance(asset.Field.Visual), out _)) return false;
            foreach (var bridge in paint.Bridges)
                if (bridge.HasPoint(cell)) return false;
            if (asset.Field.Habitat == null) return true;
            if (!habitat.TryGet(cell, out var sample)) return false;
            weight = asset.Field.Habitat.Weight(sample.Tags, 1f);
            return weight > 0f;
        }
    }

    // =========================================================
    // Low-frequency radial variation produces compact, rounded and lobed shapes.
    // All work is bounded by the existing 32-cell dimension limit.
    private static void OrganicPatch(List<Vector2I> patch, Vector2I origin, int width, int height,
        float irregularity, Random random)
    {
        patch.Clear();
        float phase = (float)random.NextDouble() * Mathf.Tau;
        float phase2 = (float)random.NextDouble() * Mathf.Tau;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            float u = (x + .5f) * 2f / width - 1f;
            float v = (z + .5f) * 2f / height - 1f;
            float angle = Mathf.Atan2(v, u);
            float boundary = .88f + irregularity * (.11f * Mathf.Sin(3f * angle + phase) +
                .07f * Mathf.Sin(5f * angle + phase2) + .035f * Mathf.Cos(7f * angle + phase));
            if (u * u + v * v <= boundary * boundary) patch.Add(origin + new Vector2I(x, z));
        }
    }

    // =========================================================
    // Deterministic row-order tie break; no isolated islands survive terrain clipping.
    private static void KeepLargestConnected(List<Vector2I> patch)
    {
        var remaining = new HashSet<Vector2I>(patch);
        var queue = new Queue<Vector2I>();
        var component = new List<Vector2I>();
        var best = new List<Vector2I>();
        foreach (var root in patch)
        {
            if (!remaining.Remove(root)) continue;
            component.Clear();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                component.Add(cell);
                Add(cell + Vector2I.Left); Add(cell + Vector2I.Right);
                Add(cell + Vector2I.Up); Add(cell + Vector2I.Down);
            }
            if (component.Count > best.Count)
            {
                best.Clear();
                best.AddRange(component);
            }
        }
        var accepted = new HashSet<Vector2I>(best);
        patch.RemoveAll(cell => !accepted.Contains(cell));

        void Add(Vector2I cell)
        {
            if (remaining.Remove(cell)) queue.Enqueue(cell);
        }
    }

    // =========================================================
    private static Shape ChooseShape(Random random, Vector4 weights)
    {
        float square = Fraction(weights.X), rectangle = Fraction(weights.Y);
        float irregular = Fraction(weights.Z), composite = Fraction(weights.W);
        float total = square + rectangle + irregular + composite;
        if (total <= 0f) return (Shape)random.Next(4);
        double roll = random.NextDouble() * total;
        if (roll < square) return Shape.Square;
        if (roll < square + rectangle) return Shape.Rectangle;
        return roll < square + rectangle + irregular ? Shape.Irregular : Shape.Composite;
    }

    // =========================================================
    private static void ShapePatch(List<Vector2I> patch, Vector2I origin, int width, int height,
        int minimum, Shape shape, float irregularity, Random random)
    {
        patch.Clear();
        int insetX = Math.Min(width - minimum, width / 3);
        int insetZ = Math.Min(height - minimum, height / 3);
        bool mirror = random.Next(2) == 0;
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            int column = mirror ? width - 1 - x : x;
            // Two overlapping rectangles, each with a minimum-dimension core.
            if (shape == Shape.Composite &&
                !(column < width - insetX && z < height - insetZ) && !(column >= insetX && z >= insetZ))
                continue;
            // Keep a minimum-size core. Outside it, vary non-corner edge cells
            // only when they have an inward neighbour on the untouched interior.
            if (shape == Shape.Irregular && irregularity > 0f && width > 2 && height > 2 && (x >= minimum || z >= minimum))
            {
                bool side = x == 0 || x == width - 1;
                bool end = z == 0 || z == height - 1;
                if ((side || end) && ((side && end) || random.NextDouble() < irregularity)) continue;
            }
            patch.Add(origin + new Vector2I(x, z));
        }
    }

    internal static float FieldClearance(FieldVisualProfile visual)
    {
        float radius = Mathf.Clamp(visual.ClearanceRadius, .05f, .95f);
        return radius + Mathf.Clamp(visual.PositionJitter, 0f, WorldPaint.CellSize * .5f - radius);
    }

    private static float Fraction(float value) => float.IsFinite(value) ? Mathf.Clamp(value, 0f, 1f) : 0f;
}
