// Renders the shared tactical map image from generated or saved battlefield data.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class BattlefieldMapPreview
{
    // =========================================================
    internal static Image Render(float size, int pixels, CommandSandbox.BaseTerrainStyle terrain, WorldPaintData paint,
        Func<float, float, float> heightAt, SeasonalFoliage autumn, float snowCoverage, TerrainLayerMask layerMask, bool snowy,
        bool woodlandRegions = false, Func<Vector2, bool> isProtected = null, Func<Vector2, bool> onCliff = null,
        IReadOnlyDictionary<Vector2I, Color> plantPreview = null, Func<Vector2I, Color?> habitatColor = null,
        Func<Vector2, Vector2I, Color> traversability = null)
    {
        const float Cell = WorldPaint.CellSize;
        var terrainDefinition = TerrainCatalog.ForStyle(terrain);
        var baseColor = terrainDefinition.Sand?.Preview ?? terrainDefinition.Palette?.Preview ?? new Color(.31f, .39f, .32f);
        var blendColor = layerMask != null ? TerrainCatalog.BlendPreview(terrainDefinition) : baseColor;
        var forest = new HashSet<Vector2I>(paint.ForestCells);
        var denseForest = new HashSet<Vector2I>(paint.DenseForestCells);
        forest.UnionWith(denseForest);
        var rocks = new HashSet<Vector2I>(paint.RockCells);
        var water = new HashSet<Vector2I>(paint.WaterCells);
        var preview = Image.CreateEmpty(pixels, pixels, false, Image.Format.Rgb8);
        float rockSnowCoverage = RockSnowProfile.ResolveCoverage(paint.RockSnowCoverage, snowy);
        float deadFraction = Mathf.Clamp(paint.DeadTreeFraction, 0f, 1f);
        float snowFraction = paint.SnowTreeFraction < 0f ? (snowy ? 1f : 0f) : Mathf.Clamp(paint.SnowTreeFraction, 0f, 1f);
        using var snowMask = snowy ? new FastNoiseLite { Seed = 1837, Frequency = .032f } : null;
        var shorePreview = traversability == null && habitatColor == null &&
            paint.BankStyle == WorldPaintData.WaterBankStyle.NaturalSandy && paint.NaturalShoreWidth > 0f
            ? PaintedWaterMesh.SampleShoreline(water, paint.NaturalShoreWidth + 1f) : null;
        for (int z = 0; z < pixels; z++)
        for (int x = 0; x < pixels; x++)
        {
            Vector2 point = new Vector2((x + 0.5f) / pixels - 0.5f, (z + 0.5f) / pixels - 0.5f) * size;
            var cell = new Vector2I(Mathf.FloorToInt(point.X / Cell), Mathf.FloorToInt(point.Y / Cell));
            if (traversability != null)
            {
                preview.SetPixel(x, z, traversability(point, cell));
                continue;
            }
            float height = heightAt(point.X, point.Y);
            var groundColor = layerMask?.PreviewColor(point, size, blendColor) ?? baseColor;
            var color = groundColor.Lightened(Mathf.Clamp((height + 9f) / 90f, 0f, 0.4f));
            if (isProtected?.Invoke(point) == true) color = new Color("#647668");
            if (forest.Contains(cell)) color = new Color("#28543d").Lightened(Mathf.Clamp((height + 9f) / 110f, 0f, 0.3f));
            if (denseForest.Contains(cell)) color = new Color("#143824").Lightened(Mathf.Clamp((height + 9f) / 140f, 0f, 0.15f));
            if (snowy)
            {
                // Climate palette is illustrative; the runtime material uses seamless texture noise.
                float noise = snowMask.GetNoise2D(point.X, point.Y) * .5f + .5f;
                float cover = snowCoverage <= 0f ? 0f : snowCoverage >= 1f ? 1f :
                    Mathf.SmoothStep(Mathf.Lerp(.79f, .21f, snowCoverage) - .035f, Mathf.Lerp(.79f, .21f, snowCoverage) + .035f, noise);
                var substrate = terrain == CommandSandbox.BaseTerrainStyle.Snowfield ? new Color("#84919a") : new Color("#696b70");
                color = substrate.Lerp(new Color("#d4dfe5"), cover).Darkened(Mathf.Clamp(-height / 100f, 0f, .12f));
                if (forest.Contains(cell)) color = new Color("#78908a");
                if (denseForest.Contains(cell)) color = new Color("#4c6867");
            }
            bool customTrees = paint.TryGeneratedTrees(cell, out var poses);
            if (forest.Contains(cell) && (!customTrees || poses.Length > 0))
            {
                uint treeSeed = customTrees ? (uint)poses[0].Z : ForestCover.CellSeed(cell);
                int variant = ForestCover.ResolveVariant(paint, cell, treeSeed, deadFraction, snowFraction);
                var definition = SceneryCatalog.Tree(variant);
                if (definition.Tree?.Palette is { WoodlandTint: false } palette)
                    color = palette.Sample(treeSeed, TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(treeSeed)), autumn).Darkened(denseForest.Contains(cell) ? .19f : .08f);
                else if (definition.PreviewColor is { } previewColor)
                    color = !woodlandRegions || !denseForest.Contains(cell) ? previewColor : previewColor.Darkened(.19f);
                else if (snowy && !definition.Snow) color = new Color("#28543d");
            }
            if (paint.ScatteredTreeCells.Count != 0 && paint.ScatteredTreeCells.TryGetValue(cell, out var scatteredFamily))
            {
                uint treeSeed = ForestCover.CellSeed(cell) ^ 0x639da57bu;
                int variant = ForestCover.ResolveVariant(scatteredFamily, false, treeSeed, deadFraction, snowFraction);
                var definition = SceneryCatalog.Tree(variant);
                if (definition.Tree?.Palette is { WoodlandTint: false } palette)
                    color = palette.Sample(treeSeed, TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(treeSeed)), autumn);
                else color = definition.PreviewColor ?? new Color("#28543d");
            }
            if (plantPreview != null && plantPreview.TryGetValue(cell, out var plantColor))
                color = color.Lerp(plantColor, forest.Contains(cell) ? .16f : .42f);
            if (paint.SceneryFieldCells.Count != 0 && paint.SceneryFieldCells.TryGetValue(cell, out var fieldId) &&
                SceneryCatalog.FieldAsset(fieldId)?.PreviewColor is { } fieldColor)
                color = color.Lerp(fieldColor, .72f);
            if (isProtected?.Invoke(point) != true && habitatColor?.Invoke(cell) is { } habitatTint)
                color = habitatTint;
            if (shorePreview != null && !water.Contains(cell))
            {
                float distance = PaintedWaterMesh.ShoreDistance(shorePreview,
                    new Vector2I(Mathf.RoundToInt(point.X), Mathf.RoundToInt(point.Y)), paint.NaturalShoreWidth + 1f);
                float fadeStart = paint.NaturalShoreWidth * (1f - .85f * paint.NaturalShoreBlend);
                float alpha = 1f - Mathf.SmoothStep(Mathf.Min(fadeStart, paint.NaturalShoreWidth - .001f),
                    paint.NaturalShoreWidth, distance);
                color = color.Lerp(new Color("#b5a17b"), alpha);
            }
            if (rocks.Contains(cell))
            {
                if (rockSnowCoverage <= 0f && paint.DefaultRockType == SceneryCatalog.RockOutcrop && paint.RockTypes.Count == 0)
                    color = ProceduralBattlefield.RockPreviewColor;
                else
                {
                    var appearance = SceneryCatalog.ResolveRock(paint.RockTypeAt(cell));
                    color = appearance.PreviewColor ?? ProceduralBattlefield.RockPreviewColor;
                    if (rockSnowCoverage > 0f && appearance.Rock.Snow is { } rockSnow)
                        color = rockSnow.Apply(color, rockSnowCoverage * .8f, 1f, .5f);
                }
            }
            if (onCliff?.Invoke(point) == true) color = new Color("#a68f71");
            if (water.Contains(cell)) color = new Color("#287692");
            preview.SetPixel(x, z, color);
        }
        return preview;
    }

    internal static string Coverage(float size, WorldPaintData paint)
    {
        float across = size / WorldPaint.CellSize;
        float cells = across * across;
        int regular = paint.ForestCells.Count, dense = paint.DenseForestCells.Count;
        int forest = regular + dense;
        float denseShare = forest == 0 ? 0f : dense / (float)forest;
        return $"Forest {forest / cells:P1} of map · Rock {paint.RockCells.Count / cells:P1}\n" +
            $"Dense {denseShare:P1} of forest ({dense / cells:P1} of map)\nRegular {regular / cells:P1} of map";
    }
}
