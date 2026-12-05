// Builds a seeded battlefield using the editor's existing elevation and world-paint formats.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Samples = Godot.Collections.Dictionary<Godot.Vector2I, float>;

namespace MassiveRts;

internal static class ProceduralBattlefield
{
    internal enum ElevationShape { HillsAndRidges, GentleRolling }
    internal enum Layout { OpenPlains, RiverDivide, MountainPass, Cliffs }
    // Append-only pattern IDs; preserve the original two seeded profiles.
    internal enum ForestPattern { Groves = 0, LargeForest = 1, MixedWoodland = 2, TwinWoodlands = 3, ForestBelt = 4, PeripheralWoodland = 5 }
    internal enum DenseCoreDistribution { LargestFirst, Proportional, EveryWoodland }
    internal const int MinSize = 192;
    internal const int MaxSize = 1024;
    private const float Cell = WorldPaint.CellSize;

    internal sealed record Settings(int Seed, int Size, Layout Preset, float Relief, float Forest, ForestPattern Trees, float Rock,
        int RiverWidth, float Meander, bool Fortress, int CliffDensity, float DenseForest = 0f,
        float RockNoise = 0f, float RockFringe = 0f, float LiquidCoverage = 0f,
        float LiquidSize = .4f, float LiquidElongation = 0f, float FlatCoverage = 0f,
        CommandSandbox.BaseTerrainStyle BaseTerrain = CommandSandbox.BaseTerrainStyle.NaturalEarth, float SnowCoverage = .85f, float DeadTrees = 0f, float SnowTrees = -1f,
        string ForestFamily = null, float AutumnCoverage = .5f, float AutumnProgression = .5f, float AutumnVariation = .65f,
        string ClimateId = null, WoodlandRegions.Settings Regions = null, DecorativeScatter.Settings Decoration = null,
        DecorativeScatter.Settings Shrubs = null, DecorativeScatter.Settings SmallStones = null,
        HabitatPreview HabitatView = HabitatPreview.None, float HabitatInfluence = 0f,
        HabitatAnalysisSettings HabitatAnalysis = null,
        DecorativeScatter.Settings FallenWood = null, float CoreShapeFollowing = 0f, float CoreIrregularity = 0f,
        DenseCoreDistribution CoreDistribution = DenseCoreDistribution.LargestFirst,
        WorldPaintData.WaterBankStyle BankStyle = WorldPaintData.WaterBankStyle.Industrial,
        float NaturalShoreWidth = 3f, float NaturalShoreBlend = .65f,
        float RiverFrequency = 0f, float RiverWidthVariation = 0f, float RiverBankIrregularity = 0f,
        float LiquidIrregularity = 0f, float LiquidBranching = 0f, TerrainComposition Composition = default,
        bool AnalyzeNaturalCliffs = false, float MaximumSlopeDegrees = 40f, float ScatteredTrees = 0f, RockPocketDistribution.Options RockPockets = null,
        float ClearingFrequency = 0f, float ClearingSize = .4f, float ClearingIrregularity = .6f, bool PreviewTraversability = false, float Ruggedness = 0f,
        ElevationShape HeightShape = ElevationShape.HillsAndRidges, float ElevatedPlateaus = 0f,
        bool WorldScaleTerrain = false, SceneryFieldGenerator.Settings[] Fields = null,
        string RockType = null, bool MixedRockTypes = false, float RockSnowCoverage = RockSnowProfile.DefaultCoverage);

    internal sealed record Cliff(Vector2[] Points, float Rise, Vector2[] Outline, Rect2 Bounds);
    internal readonly record struct RockCounts(int Cores, int CoreTarget, int Scatter, int ScatterTarget,
        int Fringe, int FringeTarget, bool CellLimited, bool RectangleLimited);
    internal readonly record struct LiquidCounts(int Bodies, int Cells, int TargetCells,
        bool CellLimited, bool RectangleLimited);
    internal sealed record Candidate(int Size, Samples Elevation, WorldPaintData Paint, Image Preview, List<Cliff> Cliffs)
    {
        internal WoodlandRegions.SpeciesCount[] WoodlandSpecies { get; init; } = Array.Empty<WoodlandRegions.SpeciesCount>();
        internal WoodlandTreeDistribution.SpeciesCount[] VisualTrees { get; init; } = Array.Empty<WoodlandTreeDistribution.SpeciesCount>();
        internal DecorativeScatter.Counts GroundVegetation { get; init; }
        internal DecorativeScatter.Counts Shrubs { get; init; }
        internal DecorativeScatter.Counts SmallStones { get; init; }
        internal DecorativeScatter.Counts FallenWood { get; init; }
        internal (string AssetId, SceneryFieldGenerator.Counts Counts)[] FieldCounts { get; init; } = Array.Empty<(string, SceneryFieldGenerator.Counts)>();
        internal RockCounts Rocks { get; init; }
        internal int WoodlandClearings { get; init; }
        internal int WoodlandClearedCells { get; init; }
        internal LiquidCounts Liquids { get; init; }
        internal string RiverProfileLimit { get; init; }
        internal int ExactTerrainRectangles { get; init; }
        internal int ExactTerrainRectangleLimit { get; init; }
        internal int? DenseForestRectangles { get; init; }
        internal (float Angle, int Cells, int Rectangles, bool Valid)[] SlopeRectanglePreview { get; init; } =
            Array.Empty<(float, int, int, bool)>();
        internal float FlatBaseShare { get; init; }
        internal CommandSandbox.BaseTerrainStyle BaseTerrain { get; init; } = CommandSandbox.BaseTerrainStyle.NaturalEarth;
        internal float SnowCoverage { get; init; } = .85f;
        internal TerrainComposition Composition { get; init; }
        // Null means analysis disabled; an empty mask means analyzed with no steep triangles.
        internal IReadOnlyDictionary<Vector2I, TerrainHeightField.SteepTriangles> NaturalSlopeMask { get; init; }
        internal bool EnableNaturalSlopeMovement { get; init; }
        internal double ProposedSteepArea { get; init; }
        internal float MaximumSlopeDegrees { get; init; } = 40f;
    }

    // =========================================================
    internal static readonly Color GentlePreviewColor = new("#568c58"), SteepPreviewColor = new("#dbbd54"),
        ProposedCliffColor = new("#ce5350"), WaterPreviewColor = new("#287692"),
        RockPreviewColor = new("#626b75"), AuthoredCliffPreviewColor = new("#a68f71"),
        SlopeUnavailableColor = new("#45515c");

    internal static Candidate Generate(Settings settings) => Generate(settings, null);

    internal static Candidate Generate(Settings settings, float[] slopeAngles)
    {
        int size = settings.Size;
        if (size < MinSize || size > MaxSize || size % 4 != 0)
            throw new ArgumentException("Choose a supported map size in steps of four.");

        int edge = Mathf.FloorToInt(size / (2f * Cell));
        int rectangleLimit = WorldPaint.ReadExactTerrainRectangleLimit();
        int riverCenter = settings.Fortress ? Mathf.RoundToInt(edge * 0.48f) : 0;
        int riverHalf = Mathf.CeilToInt(settings.RiverWidth / (2f * Cell));
        int swing = Mathf.RoundToInt(riverHalf * settings.Meander);
        bool river = settings.Preset == Layout.RiverDivide;
        var random = new Random(settings.Seed);
        float phase = (float)random.NextDouble() * Mathf.Tau;
        var climate = ClimateCatalog.Resolve(settings.ClimateId, settings.BaseTerrain, settings.ForestFamily);
        var terrain = climate.SupportsTerrain(settings.BaseTerrain) ? settings.BaseTerrain : climate.DefaultTerrain;
        bool snowy = climate.Snow;
        var terrainDefinition = TerrainCatalog.ForStyle(terrain);
        var composition = settings.Composition.Resolve(terrainDefinition, climate.Tags);
        var layerMask = composition.Active ? new TerrainLayerMask(composition) : null;
        var forestSpecies = ClimateCatalog.ResolveForest(climate, settings.ForestFamily);
        var pool = settings.Regions == null ? null : WoodlandRegions.EligiblePool(climate, settings.Regions.SpeciesIds);
        if (pool is { Length: 0 } && settings.Regions.SpeciesIds == null)
            pool = new[] { ClimateCatalog.DefaultForest(climate) };
        bool seasonal = pool == null ? ClimateCatalog.ShowsSeasonalFoliage(climate, forestSpecies) : climate.Seasonal;
        var autumn = new SeasonalFoliage(seasonal ? settings.AutumnCoverage : 0f,
            settings.AutumnProgression, settings.AutumnVariation);
        var paint = new WorldPaintData
        {
            BankStyle = settings.BankStyle, NaturalShoreWidth = settings.NaturalShoreWidth,
            NaturalShoreBlend = settings.NaturalShoreBlend,
            ResourceLocalToScene = true, DefaultForestFamily = forestSpecies.Id, DeadTreeFraction = settings.DeadTrees,
            SnowTreeFraction = snowy ? settings.SnowTrees : 0f,
            RockSnowCoverage = Mathf.Clamp(settings.RockSnowCoverage, 0f, 1f),
            OakAutumnCoverage = pool != null || forestSpecies.SeasonalFoliage ? autumn.Coverage : settings.AutumnCoverage,
            OakAutumnProgression = autumn.Progression, OakColourVariation = autumn.Variation
        };

        float RiverCenterAt(float x) =>
            riverCenter + swing * Mathf.Sin((x / size + 0.5f) * 9.6f + phase);

        int RiverRow(int column)
        {
            int segment = (column + edge) * 12 / (2 * edge);
            return riverCenter + Mathf.RoundToInt(swing * Mathf.Sin(segment * 0.8f + phase));
        }

        int[] riverLower = null, riverUpper = null;
        string riverProfileLimit = null;
        if (river)
        {
            if (settings.Fortress && (riverCenter - riverHalf - swing) * Cell <= 18f)
                throw new InvalidOperationException("The river reaches the fortress build area. Narrow it or increase the map size.");

            bool varied = settings.RiverFrequency > 0f || settings.RiverWidthVariation > 0f || settings.RiverBankIrregularity > 0f;
            if (varied)
            {
                var profile = BuildRiverProfile(settings, edge, riverCenter, riverHalf, phase, rectangleLimit);
                riverLower = profile.Lower;
                riverUpper = profile.Upper;
                riverProfileLimit = profile.LimitingFactor;
            }
            for (int x = -edge; x < edge; x++)
            {
                int row = RiverRow(x);
                int previous = RiverRow(Math.Max(x - 1, -edge));
                int lower = riverLower == null ? Math.Min(row, previous) - riverHalf : riverLower[x + edge];
                int upper = riverUpper == null ? Math.Max(row, previous) + riverHalf : riverUpper[x + edge];
                for (int z = lower; z < upper; z++)
                    paint.WaterCells.Add(new Vector2I(x, z));
            }
        }

        bool Protected(Vector2 point)
        {
            return settings.Fortress && Mathf.Abs(point.X) <= 32f && point.Y >= -38f && point.Y <= 18f;
        }

        var cliffs = BuildCliffs(settings);
        bool OnCliff(Vector2 point)
        {
            foreach (var cliff in cliffs)
                if (cliff.Bounds.HasPoint(point) && Geometry2D.IsPointInPolygon(point, cliff.Outline)) return true;
            return false;
        }

        Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * 0.5f) * Cell;
        var water = new HashSet<Vector2I>(paint.WaterCells);
        // Water has priority over all scenery. Preserve the preset river and keep additional
        // bodies outside cliffs and the fortress build area.
        int riverCells = water.Count;
        if (riverCells > WorldPaint.RockWaterCellLimit(edge))
            throw new InvalidOperationException("River width exceeds the terrain paint cell limit. Narrow it or reduce map size.");
        var liquidCounts = BuildLiquidBodies(settings, edge, water, rectangleLimit,
            cell => !Protected(Center(cell)) && !OnCliff(Center(cell)));
        if (water.Count != riverCells)
        {
            paint.WaterCells.Clear();
            foreach (var cell in water) paint.WaterCells.Add(cell);
        }
        int waterRectangles = ObstacleCellCompiler.Merge(water, Cell, rectangleLimit)?.Length
            ?? throw new InvalidOperationException($"Water exceeds the {rectangleLimit:N0}-rectangle exact terrain limit.");
        var rocks = new HashSet<Vector2I>();
        bool OpenForScenery(Vector2I cell)
        {
            if (water.Contains(cell) || OnCliff(Center(cell))) return false;
            if (!settings.Fortress) return true;
            var point = Center(cell);
            return Mathf.Abs(point.X) > 32f || point.Y < -38f || point.Y > 18f;
        }

        bool CanPlaceRock(Vector2I cell) =>
            cell.X >= -edge && cell.X < edge && cell.Y >= -edge && cell.Y < edge &&
            !Protected(Center(cell)) && OpenForScenery(cell) && !rocks.Contains(cell);

        var rockCounts = BuildRockOutcrops(settings, edge, water.Count, waterRectangles, rectangleLimit, CanPlaceRock, rocks);
        foreach (var cell in rocks) paint.RockCells.Add(cell);
        RockAppearanceDistribution.Assign(paint, rocks, climate, settings.Seed, settings.RockType, settings.MixedRockTypes);
        int rockRectangles = ObstacleCellCompiler.Merge(rocks, Cell, rectangleLimit - waterRectangles)?.Length
            ?? throw new InvalidOperationException($"Generated terrain exceeds the {rectangleLimit:N0}-rectangle exact terrain limit.");

        var rankedForest = BuildForest(settings, edge, cell => OpenForScenery(cell) && !rocks.Contains(cell));
        var clearings = WoodlandClearings.Carve(rankedForest, settings.Seed, settings.ClearingFrequency,
            settings.ClearingSize, settings.ClearingIrregularity);
        var denseForest = SelectDenseForest(rankedForest, settings);
        var forest = new HashSet<Vector2I>(rankedForest);
        foreach (var cell in rankedForest)
        {
            if (denseForest.Contains(cell)) paint.DenseForestCells.Add(cell);
            else paint.ForestCells.Add(cell);
        }

        var woodlandSpecies = pool == null ? Array.Empty<WoodlandRegions.SpeciesCount>()
            : WoodlandRegions.Assign(paint, forest, settings.Seed, settings.Regions, pool, ClimateCatalog.DefaultForest(climate));

        var visualTrees = WoodlandTreeDistribution.Generate(paint, rankedForest, denseForest, settings.Seed,
            point => !Protected(point) && !OnCliff(point));

        // Keep the default relief and give the low end finer control over nearly flat maps.
        float relief = settings.Relief < 9f ? settings.Relief * settings.Relief / 9f : settings.Relief;
        // With world scale on, map size changes the sampled window rather than
        // squeezing the height features into the playable width.
        const float worldScaleReference = 1024f;
        float terrainScale = settings.WorldScaleTerrain ? worldScaleReference : size;
        bool gentle = settings.HeightShape == ElevationShape.GentleRolling;
        float heightScale = gentle ? relief * (0.6f * Mathf.Min(1f, terrainScale / 512f)) : relief;
        float plateauStrength = float.IsFinite(settings.ElevatedPlateaus)
            ? Mathf.Clamp(settings.ElevatedPlateaus, 0f, 1f) : 0f;
        float detailScale = Mathf.Min(1f, settings.Relief / 9f);
        float sampleThreshold = 0.035f * Mathf.Clamp(heightScale / 9f, 0.01f, 1f);

        // Broad slopes extend to the map edges, tapering around the fortress and along the river valley.
        var hills = new FastNoiseLite { Seed = settings.Seed, Frequency = 3.1f };
        using var rolling = gentle && relief > 0f && settings.FlatCoverage < 1f
            ? new FastNoiseLite { Seed = settings.Seed, Frequency = 2.3f, FractalOctaves = 1 }
            : null;
        var foothills = new FastNoiseLite { Seed = unchecked(settings.Seed + 1), Frequency = 7f };
        float ProtectedEnvelope(Vector2 point)
        {
            float envelope = 1f;
            if (settings.Fortress)
            {
                float distance = Mathf.Max(Mathf.Abs(point.X) - 36f,
                    Mathf.Max(-42f - point.Y, point.Y - 22f));
                envelope *= Mathf.SmoothStep(0f, 24f, distance);
            }
            if (river)
            {
                // Keep both banks level for an editor-placed bridge anywhere along the river.
                if (riverLower != null)
                {
                    // Flatten the actual accepted river and both bridge approaches, including
                    // nearby columns at a stepped bend. No separate approximate centreline.
                    int column = Mathf.Clamp(Mathf.FloorToInt(point.X / Cell) + edge, 0, riverLower.Length - 1);
                    int reach = Mathf.CeilToInt(TerrainHeightField.Spacing * 2f / Cell);
                    int lower = riverLower[column], upper = riverUpper[column];
                    for (int i = Math.Max(0, column - reach); i <= Math.Min(riverLower.Length - 1, column + reach); i++)
                    {
                        lower = Math.Min(lower, riverLower[i]);
                        upper = Math.Max(upper, riverUpper[i]);
                    }
                    float bankDistance = Mathf.Max(lower * Cell - point.Y, point.Y - upper * Cell);
                    envelope *= Mathf.SmoothStep(0f, size * .18f,
                        bankDistance - 2f * Cell - TerrainHeightField.Spacing * 2f);
                }
                else
                {
                    float bankDistance = Mathf.Abs(point.Y - RiverCenterAt(point.X) * Cell);
                    float landingWidth = (riverHalf + swing * 0.8f + 2f) * Cell + TerrainHeightField.Spacing * 2f;
                    envelope *= Mathf.SmoothStep(0f, size * 0.18f, bankDistance - landingWidth);
                }
            }
            return envelope;
        }

        // Reserve a whole-map share of genuinely flat ground before applying relief.
        // The low-frequency seeded mask is independent of height, scenery and RNG order.
        float flatCoverage = Mathf.Clamp(settings.FlatCoverage, 0f, 1f);
        FastNoiseLite flatMask = null;
        float cutoff = 0f, transition = .18f;
        bool allFlat = flatCoverage >= 1f || relief <= 0f;
        float MaskAt(Vector2 point) => flatMask.GetNoise2D(point.X / terrainScale, point.Y / terrainScale);
        if (!allFlat && flatCoverage > 0f)
        {
            flatMask = new FastNoiseLite { Seed = unchecked(settings.Seed ^ 0x5B168C27), Frequency = 5f };
            // A bounded survey of evenly spaced cell centres estimates area, including
            // already-flat fortress and river landing reservations.
            const int survey = 96;
            int mandatory = 0;
            var scores = new List<float>(survey * survey);
            for (int z = 0; z < survey; z++)
            for (int x = 0; x < survey; x++)
            {
                Vector2 point = new Vector2((x + .5f) / survey - .5f, (z + .5f) / survey - .5f) * size;
                if (ProtectedEnvelope(point) <= 0f) mandatory++;
                else scores.Add(MaskAt(point));
            }
            int extra = Mathf.RoundToInt(flatCoverage * survey * survey) - mandatory;
            if (extra <= 0) flatMask = null;
            else if (extra >= scores.Count) allFlat = true;
            else
            {
                scores.Sort();
                cutoff = scores[extra - 1];
                // At high flatness leave enough range for the few remaining hills
                // to attain full strength instead of fading the entire map away.
                transition = gentle ? .28f : Mathf.Min(.18f, Mathf.Max(.015f, (scores[^1] - cutoff) * .55f));
            }
        }

        float ruggedness = float.IsFinite(settings.Ruggedness) ? Mathf.Clamp(settings.Ruggedness, 0f, 1f) : 0f;
        using var ridgeNoise = !allFlat && !gentle && ruggedness > 0f
            ? new FastNoiseLite { Seed = unchecked(settings.Seed ^ 0x361C93AB), Frequency = 8f, FractalOctaves = 2 }
            : null;

        float Height(Vector2 point)
        {
            if (allFlat) return 0f;
            float envelope = ProtectedEnvelope(point);
            if (envelope <= 0f) return 0f;
            if (flatMask != null)
            {
                float mask = MaskAt(point);
                if (mask <= cutoff) return 0f;
                envelope *= Mathf.SmoothStep(cutoff, cutoff + transition, mask);
            }
            float u = point.X / terrainScale, v = point.Y / terrainScale;
            float shape = gentle ? rolling.GetNoise2D(u, v) : HillsAndRidges(u, v);
            if (settings.Preset == Layout.MountainPass)
                shape += 1.4f * Mathf.SmoothStep(0.16f, 0.43f, Mathf.Abs(point.X / size));
            if (plateauStrength > 0f && shape > 0f)
                shape = FlattenElevatedBands(shape, plateauStrength, gentle);
            return shape * heightScale * envelope;
        }

        float HillsAndRidges(float u, float v)
        {
            float detail = foothills.GetNoise2D(u, v * 1.15f);
            if (ridgeNoise != null)
            {
                // The folded coherent contour makes crests sharper. Replace detail
                // within its original amplitude instead of adding extra relief.
                float ridge = 1f - 2f * Mathf.Abs(ridgeNoise.GetNoise2D(u, v * 1.15f));
                detail = Mathf.Lerp(detail, ridge, ruggedness);
            }
            return hills.GetNoise2D(u * 0.9f, v) * 1.45f + detail * 0.35f * detailScale;
        }

        static float FlattenElevatedBands(float height, float strength, bool gentle)
        {
            const float bandHeight = .32f;
            float band = Mathf.Floor(height / bandHeight);
            float fraction = height / bandHeight - band;
            float shoulder = strength * (gentle ? .16f : .28f);
            // Keep the lowest band rising from the base. Equal-height shelves form
            // around higher band boundaries, and continuous shoulders connect them.
            float lower = band == 0f ? 0f : shoulder;
            float blend = Mathf.Clamp((fraction - lower) / (1f - shoulder - lower), 0f, 1f);
            blend = Mathf.Lerp(blend, Mathf.SmoothStep(0f, 1f, blend), strength);
            return (band + blend) * bandHeight;
        }

        const float spacing = TerrainHeightField.Spacing;
        int sampleEdge = Mathf.CeilToInt(size / (2f * spacing));
        var heights = new Samples();
        int flatSamples = 0, mapSamples = 0;
        for (int z = -sampleEdge; z <= sampleEdge; z++)
        for (int x = -sampleEdge; x <= sampleEdge; x++)
        {
            var key = new Vector2I(x, z);
            Vector2 point = (Vector2)key * spacing;
            float height = Height(point);
            bool raised = Mathf.Abs(height) >= sampleThreshold;
            if (raised) heights.Add(key, height);
            if (Mathf.Abs(point.X) <= size * .5f && Mathf.Abs(point.Y) <= size * .5f)
            {
                mapSamples++;
                if (!raised) flatSamples++;
            }
        }

        float Sample(Vector2 point)
        {
            var key = new Vector2I(Mathf.RoundToInt(point.X / spacing), Mathf.RoundToInt(point.Y / spacing));
            return heights.TryGetValue(key, out float height) ? height : 0f;
        }
        float half = size * 0.5f;
        var surface = new TerrainHeightField(new Vector2(-half, -half), new Vector2(half, half), Sample);
        // Analyze only the finalized natural samples, after the flatness mask and protected landings.
        // Keep explicit authored cliffs separate; no paint or navigation changes in SLOPE1A.
        float slopeThreshold = float.IsFinite(settings.MaximumSlopeDegrees)
            ? Mathf.Clamp(settings.MaximumSlopeDegrees, 0f, 90f) : 40f;
        var naturalSlopeMask = settings.AnalyzeNaturalCliffs
            ? surface.BuildNaturalSlopeMask(new Rect2(-half, -half, size, size), slopeThreshold) : null;
        // Use the same bounded compiler as finalization on generated height samples.
        // Final review crossing/plateau overrides can change these estimates.
        var slopeCounts = new List<(float Angle, int Cells, int Rectangles, bool Valid)>();
        if (settings.AnalyzeNaturalCliffs && slopeAngles != null)
        {
            var slopeBounds = new Rect2(-half, -half, size, size);
            foreach (float angle in slopeAngles)
            {
                var compiled = NaturalSlopeOccupancy.Compile(surface, slopeBounds, angle);
                slopeCounts.Add((angle, compiled.OccupiedCells, compiled.RectangleCount, compiled.IsValid));
            }
        }
        double proposedSteepArea = 0;
        if (settings.PreviewTraversability && naturalSlopeMask != null)
        {
            var bounds = new Rect2(-half, -half, size, size);
            foreach (var (cell, triangles) in naturalSlopeMask)
                proposedSteepArea += TerrainHeightField.SteepAreaInCell(cell, triangles, bounds);
        }
        float habitatInfluence = Mathf.Clamp(settings.HabitatInfluence, 0f, 1f);
        bool habitatScatter = habitatInfluence > 0f &&
            (settings.Decoration?.Coverage > 0f || settings.Shrubs?.Coverage > 0f || settings.SmallStones?.Coverage > 0f || settings.FallenWood?.Coverage > 0f);
        bool generateFields = SceneryLodSettings.Current.FieldBudget > 0 &&
            settings.Fields?.Any(option => option.Amount > 0f) == true;
        var habitat = settings.HabitatView == HabitatPreview.None && !habitatScatter && !generateFields ? null :
            HabitatAnalyzer.Analyze(edge, Cell, forest, water, rocks, new HashSet<Vector2I>(paint.MarshCells), surface,
                settings.HabitatAnalysis);
        ScatteredTreeDistribution.Populate(paint, rankedForest, forest, settings.Seed, settings.ScatteredTrees,
            edge, cell => !forest.Contains(cell) && !clearings.Cells.Contains(cell) && !rocks.Contains(cell) && OpenForScenery(cell) &&
                GroundVegetation.FitsSurface(surface, Center(cell), .30f, out _));
        var plantPreview = new Dictionary<Vector2I, Color>();
        DecorativeScatter.Counts Scatter(DecorativeLayer layer, DecorativeScatter.Settings options)
        {
            if (options == null) return default;
            var counts = DecorativeScatter.Populate(paint, climate, options, settings.Seed, layer, edge, surface,
                cell => !water.Contains(cell) && !rocks.Contains(cell), point => Protected(point) || OnCliff(point),
                bounds =>
                {
                    if (Protected(bounds.Position) || Protected(bounds.End) ||
                        (settings.Fortress && bounds.Intersects(new Rect2(-32f, -38f, 64f, 56f), includeBorders: true)))
                        return true;
                    foreach (var cliff in cliffs)
                        if (cliff.Bounds.Intersects(bounds, includeBorders: true) &&
                            GroundVegetation.IntersectsOutline(bounds, cliff.Outline)) return true;
                    return false;
                }, habitat, habitatScatter ? habitatInfluence : 0f);
            foreach (var stamp in paint.DecorativeCells(layer))
            {
                var asset = SceneryCatalog.DecorativeProp(stamp.Value);
                var color = asset.PreviewColor ?? asset.Decoration.Tint;
                plantPreview[stamp.Key] = plantPreview.TryGetValue(stamp.Key, out var prior) ? prior.Lerp(color, .5f) : color;
            }
            return counts;
        }
        var vegetation = Scatter(DecorativeLayer.GroundVegetation, settings.Decoration);
        var shrubs = Scatter(DecorativeLayer.Shrubs, settings.Shrubs);
        var stones = Scatter(DecorativeLayer.SmallStones, settings.SmallStones);
        var fallenWood = Scatter(DecorativeLayer.FallenWood, settings.FallenWood);
        var fieldCounts = new List<(string AssetId, SceneryFieldGenerator.Counts Counts)>();
        if (generateFields)
        {
            bool AllowedFieldFootprint(Rect2 bounds)
            {
                if (settings.Fortress && bounds.Intersects(new Rect2(-32f, -38f, 64f, 56f), includeBorders: true))
                    return false;
                foreach (var cliff in cliffs)
                    if (cliff.Bounds.Intersects(bounds, includeBorders: true) &&
                        GroundVegetation.IntersectsOutline(bounds, cliff.Outline)) return false;
                return true;
            }
            foreach (var option in settings.Fields.Where(option => option.Amount > 0f).OrderBy(option => option.AssetId, StringComparer.Ordinal))
            {
                var asset = SceneryCatalog.FieldAsset(option.AssetId);
                if (asset?.Field.Generation == null) continue;
                var configured = SceneryFieldGenerator.Configure(asset.Field.Generation, option);
                var counts = SceneryFieldGenerator.Populate(paint, asset.Id, climate, settings.Seed,
                    edge, surface, AllowedFieldFootprint, habitat, configured, option.Appearance);
                fieldCounts.Add((asset.Id, counts));
            }
        }
        // At large map sizes give each paint cell its own preview pixel, so single rocks remain visible.
        int pixels = Mathf.Max(256, edge * 2);
        var preview = Image.CreateEmpty(pixels, pixels, false, Image.Format.Rgb8);
        float snowCoverage = Mathf.Clamp(settings.SnowCoverage, 0f, 1f);
        float rockSnowCoverage = RockSnowProfile.ResolveCoverage(paint.RockSnowCoverage, snowy);
        float deadFraction = Mathf.Clamp(paint.DeadTreeFraction, 0f, 1f);
        float snowFraction = paint.SnowTreeFraction < 0f ? (snowy ? 1f : 0f) : Mathf.Clamp(paint.SnowTreeFraction, 0f, 1f);
        var snowMask = snowy ? new FastNoiseLite { Seed = 1837, Frequency = .032f } : null;
        var shorePreview = !settings.PreviewTraversability && settings.HabitatView == HabitatPreview.None &&
            paint.BankStyle == WorldPaintData.WaterBankStyle.NaturalSandy && paint.NaturalShoreWidth > 0f
            ? PaintedWaterMesh.SampleShoreline(water, paint.NaturalShoreWidth + 1f) : null;
        for (int z = 0; z < pixels; z++)
        for (int x = 0; x < pixels; x++)
        {
            Vector2 point = new Vector2((x + 0.5f) / pixels - 0.5f, (z + 0.5f) / pixels - 0.5f) * size;
            var cell = new Vector2I(Mathf.FloorToInt(point.X / Cell), Mathf.FloorToInt(point.Y / Cell));
            if (settings.PreviewTraversability)
            {
                preview.SetPixel(x, z, TraversabilityColor(point, cell));
                continue;
            }
            float height = surface.At(point.X, point.Y);
            var groundColor = terrainDefinition.Palette?.Preview ?? new Color(0.31f, 0.39f, 0.32f);
            if (layerMask != null)
                groundColor = layerMask.PreviewColor(point, size,
                    TerrainCatalog.BlendPalette(terrainDefinition).Preview);
            var color = groundColor.Lightened(Mathf.Clamp((height + 9f) / 90f, 0f, 0.4f));
            if (Protected(point)) color = new Color("#647668");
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
                    color = pool == null || !denseForest.Contains(cell) ? previewColor : previewColor.Darkened(.19f);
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
            if (plantPreview.Count != 0 && plantPreview.TryGetValue(cell, out var plantColor))
                color = color.Lerp(plantColor, forest.Contains(cell) ? .16f : .42f);
            if (paint.SceneryFieldCells.Count != 0 && paint.SceneryFieldCells.TryGetValue(cell, out var fieldId) &&
                SceneryCatalog.FieldAsset(fieldId)?.PreviewColor is { } fieldColor)
                color = color.Lerp(fieldColor, .72f);
            if (settings.HabitatView != HabitatPreview.None && habitat != null && habitat.TryGet(cell, out var habitatCell) && !Protected(point))
                color = habitat.PreviewColor(habitatCell, settings.HabitatView);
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
                    color = RockPreviewColor;
                else
                {
                    var appearance = SceneryCatalog.ResolveRock(paint.RockTypeAt(cell));
                    color = appearance.PreviewColor ?? RockPreviewColor;
                    if (rockSnowCoverage > 0f && appearance.Rock.Snow is { } rockSnow)
                        color = rockSnow.Apply(color, rockSnowCoverage * .8f, 1f, .5f);
                }
            }
            if (OnCliff(point)) color = new Color("#a68f71");
            if (water.Contains(cell)) color = new Color("#287692");
            preview.SetPixel(x, z, color);
        }
        Color TraversabilityColor(Vector2 point, Vector2I paintCell)
        {
            if (water.Contains(paintCell)) return WaterPreviewColor;
            if (OnCliff(point)) return AuthoredCliffPreviewColor;
            if (rocks.Contains(paintCell)) return RockPreviewColor;
            if (naturalSlopeMask == null) return SlopeUnavailableColor;
            float spacing = TerrainHeightField.Spacing;
            Vector2I cell = (Vector2I)(point / spacing).Floor();
            Vector2 local = point - (Vector2)cell * spacing;
            var triangle = local.X + local.Y <= spacing
                ? TerrainHeightField.SteepTriangles.Near : TerrainHeightField.SteepTriangles.Far;
            if (naturalSlopeMask.TryGetValue(cell, out var flags) && (flags & triangle) != 0)
                return ProposedCliffColor;
            return surface.SlopeDegreesAt(new Vector3(point.X, 0, point.Y)) >= slopeThreshold * .75f
                ? SteepPreviewColor : GentlePreviewColor;
        }

        return new Candidate(size, heights, paint, preview, cliffs) {
            WoodlandSpecies = woodlandSpecies, VisualTrees = visualTrees, GroundVegetation = vegetation, Shrubs = shrubs, SmallStones = stones, FallenWood = fallenWood, FieldCounts = fieldCounts.ToArray(), Rocks = rockCounts, Liquids = liquidCounts,
            WoodlandClearings = clearings.Count, WoodlandClearedCells = clearings.Cells.Count,
            FlatBaseShare = flatSamples / (float)Math.Max(1, mapSamples), BaseTerrain = terrain, SnowCoverage = snowCoverage, Composition = composition,
            RiverProfileLimit = riverProfileLimit,
            ExactTerrainRectangleLimit = rectangleLimit,
            ExactTerrainRectangles = waterRectangles + rockRectangles,
            DenseForestRectangles = slopeAngles != null ? ObstacleCellCompiler.Merge(new HashSet<Vector2I>(paint.DenseForestCells), Cell,
                WorldPaint.MaxDenseForestRectangles)?.Length : null,
            SlopeRectanglePreview = slopeCounts.ToArray(),
            EnableNaturalSlopeMovement = settings.AnalyzeNaturalCliffs, NaturalSlopeMask = naturalSlopeMask, ProposedSteepArea = proposedSteepArea, MaximumSlopeDegrees = slopeThreshold
        };
    }

    // =========================================================
    private static List<Cliff> BuildCliffs(Settings settings)
    {
        var cliffs = new List<Cliff>();
        if (settings.Preset != Layout.Cliffs) return cliffs;

        int target = Math.Clamp(settings.CliffDensity, 0, TerrainCliff.MaxCliffs);
        var random = new Random(unchecked(settings.Seed ^ 0x3CE47015));
        float half = settings.Size * 0.5f;
        float radiusScale = Mathf.Clamp(settings.Size / 256f, 0.85f, 2.1f) *
            Mathf.Lerp(1f, 0.65f, target / (float)TerrainCliff.MaxCliffs);
        for (int attempt = 0; attempt < target * 32 && cliffs.Count < target; attempt++)
        {
            float radius = random.Next(10, 25) * radiusScale;
            float margin = radius * 1.4f + WorldPaint.CellSize;
            var center = new Vector2(
                Mathf.Lerp(-half + margin, half - margin, (float)random.NextDouble()),
                Mathf.Lerp(-half + margin, half - margin, (float)random.NextDouble()));
            var bounds = new Rect2(center - Vector2.One * margin, Vector2.One * (2f * margin));
            if (cliffs.Exists(cliff => cliff.Bounds.Intersects(bounds))) continue;
            if (settings.Fortress && bounds.Intersects(new Rect2(-32f, -38f, 64f, 56f))) continue;

            var points = new Vector2[random.Next(9, 15)];
            float rotation = (float)random.NextDouble() * Mathf.Tau;
            float stretch = Mathf.Lerp(0.65f, 1f, (float)random.NextDouble());
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.Tau / points.Length;
                float distance = radius * Mathf.Lerp(0.78f, 1.22f, (float)random.NextDouble());
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * stretch) * distance;
                points[i] = center + point.Rotated(rotation);
            }

            float rise = random.Next(5, 15);
            var candidate = new TerrainCliff { Points = points, Rise = rise };
            try
            {
                if (candidate.TryCompile(half, out var outline, out _))
                    cliffs.Add(new Cliff(points, rise, outline, bounds));
            }
            finally { candidate.Free(); }
        }
        return cliffs;
    }

    // =========================================================
    // Seeded, separated, connected liquid footprints. A few stepped shoreline
    // bands approximate rounded or meandering shapes without per-cell nav obstacles.
    // Sample the continuous seeded curve at the finest affordable profile resolution.
    // Every accepted cross-section is connected to its predecessor and remains in bounds.
    private static (int[] Lower, int[] Upper, string LimitingFactor) BuildRiverProfile(
        Settings settings, int edge, int center, int halfWidth, float phase, int rectangleLimit)
    {
        int columns = edge * 2;
        float frequency = Mathf.Clamp(settings.RiverFrequency, 0f, 1f);
        float widthVariation = Mathf.Clamp(settings.RiverWidthVariation, 0f, 1f);
        float roughness = Mathf.Clamp(settings.RiverBankIrregularity, 0f, 1f);
        float amplitude = Mathf.Max(halfWidth, edge * .16f) * Mathf.Clamp(settings.Meander, 0f, .75f);
        float cycles = Mathf.Lerp(1.5f, 4.5f, frequency);
        var noise = new FastNoiseLite { Seed = unchecked(settings.Seed ^ 0x4A2B961D), Frequency = 1f };
        var lower = new int[columns];
        var upper = new int[columns];
        var cells = new HashSet<Vector2I>();
        int minBank = settings.Fortress ? Mathf.FloorToInt(18f / Cell) + 1 : -edge;
        int preferredBudget = settings.LiquidCoverage > 0f || settings.Rock > 0f ||
            settings.RockNoise > 0f || settings.RockFringe > 0f
            ? rectangleLimit / 2 : rectangleLimit;
        int[] resolutions = { columns, 192, 128, 96, 64, 48, 32, 24, 16, 12, 8, 4 };
        string limitingFactor = null;
        foreach (int budget in new[] { preferredBudget, rectangleLimit })
        {
            foreach (int bands in resolutions)
            {
                if (bands > columns) continue;
                cells.Clear();
                int lastBand = -1, low = 0, high = 0, priorLow = 0, priorHigh = 0;
                for (int x = 0; x < columns; x++)
                {
                    int band = x * bands / columns;
                    if (band != lastBand)
                    {
                        float t = (band + .5f) / bands;
                        float angle = t * Mathf.Tau * cycles + phase;
                        float bend = amplitude * (Mathf.Sin(angle) * .8f +
                            Mathf.Sin(angle * .53f + phase * .7f) * .2f);
                        float span = Mathf.Max(1f, halfWidth * (1f + widthVariation *
                            (.36f * Mathf.Sin(t * Mathf.Tau * 2f + phase) +
                             .14f * Mathf.Sin(t * Mathf.Tau * 4f - phase))));
                        float roughA = noise.GetNoise2D(t * 11f, 13f) * roughness * Mathf.Max(1f, halfWidth * .35f);
                        float roughB = noise.GetNoise2D(t * 11f, -17f) * roughness * Mathf.Max(1f, halfWidth * .35f);
                        int middle = Mathf.RoundToInt(center + bend);
                        low = Mathf.Clamp(Mathf.RoundToInt(middle - span + roughA), minBank, edge - 2);
                        high = Mathf.Clamp(Mathf.RoundToInt(middle + span + roughB), low + 2, edge);
                    }
                    // Only bridge a disjoint cross-section, rather than widening every bend.
                    int a = low, b = high;
                    if (x > 0)
                    {
                        if (a >= priorHigh) a = priorHigh - 1;
                        if (b <= priorLow) b = priorLow + 1;
                    }
                    lower[x] = a; upper[x] = b;
                    for (int z = a; z < b; z++) cells.Add(new Vector2I(x - edge, z));
                    priorLow = a; priorHigh = b; lastBand = band;
                }
                bool cellsFit = cells.Count <= WorldPaint.RockWaterCellLimit(edge);
                if (cellsFit && ObstacleCellCompiler.Merge(cells, Cell, budget) != null)
                    return (lower, upper, bands == columns ? null : limitingFactor);
                if (bands == columns)
                    limitingFactor = !cellsFit ? "the paint cell limit" :
                        budget < rectangleLimit ? "the river's rectangle allocation (room reserved for lakes or rocks)" :
                        "the exact terrain rectangle limit";
            }
            if (preferredBudget == rectangleLimit) break;
        }
        // Never silently exceed the paint/navigation budget. A straight safe river
        // is the final bounded fallback, with explicit preview feedback.
        int start = Mathf.Clamp(center - halfWidth, minBank, edge - 2);
        int end = Mathf.Clamp(center + halfWidth, start + 2, edge);
        if ((long)(end - start) * columns > WorldPaint.RockWaterCellLimit(edge))
            throw new InvalidOperationException("River width exceeds the terrain paint budget. Narrow it or reduce map size.");
        Array.Fill(lower, start);
        Array.Fill(upper, end);
        return (lower, upper, limitingFactor);
    }

    // =========================================================
    private static LiquidCounts BuildLiquidBodies(Settings settings, int edge, HashSet<Vector2I> water, int rectangleLimit,
        Func<Vector2I, bool> eligible)
    {
        int requested = Mathf.RoundToInt(4f * edge * edge * Mathf.Clamp(settings.LiquidCoverage, 0f, .25f));
        if (requested <= 0) return default;
        int target = Math.Min(requested, Math.Max(0, WorldPaint.RockWaterCellLimit(edge) - water.Count));
        int waterRectangles = ObstacleCellCompiler.Merge(water, Cell, rectangleLimit)?.Length
            ?? throw new InvalidOperationException($"Preset river exceeds the {rectangleLimit:N0}-rectangle exact terrain limit.");
        // Leave some room for the requested rocks without changing the shared hard cap.
        int reserve = settings.Rock > 0f || settings.RockNoise > 0f || settings.RockFringe > 0f ? 32 : 0;
        int budget = Math.Max(0, rectangleLimit - reserve - waterRectangles);
        var random = new Random(unchecked(settings.Seed ^ 0x52D7A841));
        float shape = Mathf.Clamp(settings.LiquidElongation, 0f, 1f);
        float aspect = Mathf.Lerp(1f, 9f, shape);
        float irregularity = Mathf.Clamp(settings.LiquidIrregularity, 0f, 1f);
        float branching = Mathf.Clamp(settings.LiquidBranching, 0f, 1f);
        bool varied = irregularity > 0f || branching > 0f;
        float baseSize = Mathf.Lerp(6f, Mathf.Max(10f, edge * .48f), Mathf.Clamp(settings.LiquidSize, 0f, 1f));
        int accepted = 0, cells = 0;
        bool rectangleLimited = budget == 0;
        var patch = new HashSet<Vector2I>();

        for (int attempt = 0; attempt < 384 && accepted < 32 && budget > 0 && target - cells >= 9; attempt++)
        {
            int remaining = target - cells;
            float scale = Mathf.Min(baseSize * Mathf.Lerp(.72f, 1.25f, (float)random.NextDouble()), Mathf.Sqrt(remaining));
            int length = Mathf.Clamp(Mathf.RoundToInt(scale * Mathf.Sqrt(aspect)), 3, Mathf.Max(3, edge * 6 / 5));
            int width = Mathf.Clamp(Mathf.RoundToInt(scale / Mathf.Sqrt(aspect)), 2, Mathf.Max(2, edge / 2));
            // Quantize the profile along the long axis; adjacent bands share cells.
            int bands = Math.Min(length, varied ? (rectangleLimit > SimulationSettings.LegacyTerrainRectangleLimit ? 18 : 12) : 7);
            bool turn = random.Next(2) == 0;
            int cx = random.Next(-edge, edge), cz = random.Next(-edge, edge);
            float phase = (float)random.NextDouble() * Mathf.Tau;
            float bend = width * Mathf.Lerp(.10f, .36f, shape);
            patch.Clear();
            bool valid = true;
            int previousLow = 0, previousHigh = 0;
            for (int along = 0; along < length && valid; along++)
            {
                float t = ((along * bands / length) + .5f) / bands;
                float taper = Mathf.Sqrt(Mathf.Max(0f, 1f - (2f * t - 1f) * (2f * t - 1f)));
                int span = Mathf.Max(2, Mathf.RoundToInt(width * taper));
                int drift = Mathf.RoundToInt(Mathf.Sin(t * Mathf.Tau + phase) * bend);
                int low = -span / 2 + drift, high = (span + 1) / 2 + drift;
                if (varied)
                {
                    // Coherent asymmetric shoulders, coves and tapered lateral fingers.
                    float angle = t * Mathf.Tau;
                    float rippleA = Mathf.Sin(angle * 3f + phase) * .65f + Mathf.Sin(angle * 5f - phase) * .35f;
                    float rippleB = Mathf.Sin(angle * 2f - phase) * .65f + Mathf.Sin(angle * 4f + phase) * .35f;
                    low += Mathf.RoundToInt(rippleA * width * irregularity * .25f * taper);
                    high += Mathf.RoundToInt(rippleB * width * irregularity * .25f * taper);
                    float inletA = 1f - Mathf.SmoothStep(0f, .22f, Mathf.Abs(t - (.30f + .08f * Mathf.Sin(phase))));
                    float inletB = 1f - Mathf.SmoothStep(0f, .19f, Mathf.Abs(t - (.70f + .07f * Mathf.Cos(phase))));
                    low -= Mathf.RoundToInt(width * branching * .85f * inletA);
                    high += Mathf.RoundToInt(width * branching * .70f * inletB);
                    high = Math.Max(low + 2, high);
                    if (along > 0)
                    {
                        if (low >= previousHigh) low = previousHigh - 1;
                        if (high <= previousLow) high = previousLow + 1;
                    }
                }
                previousLow = low; previousHigh = high;
                for (int across = low; across < high; across++)
                {
                    int u = along - length / 2, v = across;
                    var cell = new Vector2I(cx + (turn ? v : u), cz + (turn ? u : v));
                    if (cell.X < -edge || cell.X >= edge || cell.Y < -edge || cell.Y >= edge ||
                        !eligible(cell) || water.Contains(cell) ||
                        water.Contains(cell + new Vector2I(1, 0)) || water.Contains(cell + new Vector2I(-1, 0)) ||
                        water.Contains(cell + new Vector2I(0, 1)) || water.Contains(cell + new Vector2I(0, -1)))
                    { valid = false; break; }
                    patch.Add(cell);
                }
            }
            if (!valid || patch.Count == 0 || patch.Count > remaining) continue;
            // Separated patches cannot merge with the existing water rectangles.
            var merged = ObstacleCellCompiler.Merge(patch, Cell, budget);
            if (merged == null) { rectangleLimited = true; continue; }
            water.UnionWith(patch);
            budget -= merged.Length;
            cells += patch.Count;
            accepted++;
        }
        return new LiquidCounts(accepted, cells, requested, target < requested, rectangleLimited || budget == 0);
    }

    // =========================================================
    // Preserve the seeded broad-outcrop algorithm; scatter and fringe are optional compact patches.
    private static RockCounts BuildRockOutcrops(Settings settings, int edge, int waterCount, int waterRectangles, int rectangleLimit,
        Func<Vector2I, bool> canPlace, HashSet<Vector2I> rocks)
    {
        if (settings.RockPockets != null)
            return RockPocketDistribution.Build(settings, edge, waterCount, waterRectangles, rectangleLimit, canPlace, rocks);
        // Legacy settings callers retain their original seeded algorithm.
        bool mountain = settings.Preset == Layout.MountainPass;
        var random = new Random(unchecked(settings.Seed ^ 0x2D3A318B));
        int target = Mathf.RoundToInt(settings.Rock * (mountain ? 24 : 18));
        float noise = Mathf.Clamp(settings.RockNoise, 0f, 1f), fringe = Mathf.Clamp(settings.RockFringe, 0f, 1f);
        int scatterTarget = Mathf.RoundToInt(noise * Mathf.Clamp(edge / 3, 18, 48));
        int rectangleBudget = settings.Preset == Layout.RiverDivide
            ? rectangleLimit / 2 : rectangleLimit;
        rectangleBudget = Math.Min(rectangleBudget, Math.Max(0, rectangleLimit - waterRectangles));
        // Give optional detail some room inside the exact terrain allocation.
        int detailReserve = Math.Min(rectangleBudget * 2 / 3,
            scatterTarget + Mathf.RoundToInt(target * fringe * 4f));
        int coreBudget = rectangleBudget - detailReserve;
        bool cellLimited = false, rectangleLimited = false;
        var largeBounds = new List<Rect2I>();
        int accepted = 0;
        for (int attempt = 0; attempt < target * 8 && accepted < target; attempt++)
        {
            bool small = accepted % 3 == 2;
            int scale = Mathf.Clamp(edge / 6, 7, 28);
            int length = small ? random.Next(3, scale) : random.Next(scale, scale * 3);
            int depth = small ? random.Next(2, 5) : random.Next(5, Mathf.Max(7, scale + 1));
            int x = mountain ? (attempt % 2 == 0 ? -1 : 1) * random.Next(edge / 3, edge * 4 / 5)
                : random.Next(-edge, edge);
            int z = random.Next(-edge, edge);
            int drift = random.Next(-depth, depth + 1);
            bool turn = random.Next(2) == 0;
            var patch = new List<Vector2I>();
            for (int row = 0; row < depth; row++)
            {
                // Quantize the profile to a few terraces so long outcrops still merge efficiently.
                float t = (row * 5 / depth + 0.5f) / 5f;
                int width = Mathf.Max(2, Mathf.RoundToInt(length * (0.25f + 0.75f * Mathf.Sin(t * Mathf.Pi))));
                int offset = Mathf.RoundToInt(drift * (t - 0.5f));
                for (int column = -width / 2; column < (width + 1) / 2; column++)
                {
                    int along = column + offset, across = row - depth / 2;
                    var cell = new Vector2I(x + (turn ? across : along), z + (turn ? along : across));
                    if (canPlace(cell)) patch.Add(cell);
                }
            }
            if (patch.Count < length * depth * 0.4f) continue;
            if (rocks.Count + patch.Count + waterCount > WorldPaint.RockWaterCellLimit(edge))
            {
                cellLimited = true;
                continue;
            }

            rocks.UnionWith(patch);
            if (ObstacleCellCompiler.Merge(rocks, Cell, coreBudget) == null)
            {
                rectangleLimited = true;
                rocks.ExceptWith(patch);
                continue;
            }
            accepted++;
            if (!small && fringe > 0f)
            {
                Vector2I min = patch[0], max = patch[0];
                foreach (var cell in patch)
                {
                    min = new Vector2I(Math.Min(min.X, cell.X), Math.Min(min.Y, cell.Y));
                    max = new Vector2I(Math.Max(max.X, cell.X), Math.Max(max.Y, cell.Y));
                }
                largeBounds.Add(new Rect2I(min, max - min + Vector2I.One));
            }
        }

        int fringeTarget = Mathf.RoundToInt(largeBounds.Count * 6f * fringe);
        if (scatterTarget == 0 && fringeTarget == 0)
            return new RockCounts(accepted, target, 0, scatterTarget, 0, fringeTarget, cellLimited, rectangleLimited);

        // Independent streams preserve broad-outcrop placement when only the detail sliders change.
        var scatterRandom = new Random(unchecked(settings.Seed ^ 0x13A7B2C1));
        var fringeRandom = new Random(unchecked(settings.Seed ^ 0x67D84E21));
        var detail = new List<Vector2I>(6);
        int scatter = 0, satellites = 0;
        int scatterAttempts = 0, fringeAttempts = 0;
        int remaining = rectangleBudget - ObstacleCellCompiler.Merge(rocks, Cell, rectangleBudget).Length;

        bool TryDetail(Vector2I start, int width, int depth)
        {
            if (remaining <= 0) return false;
            if (rocks.Count + width * depth + waterCount > WorldPaint.RockWaterCellLimit(edge))
            {
                cellLimited = true;
                return false;
            }
            detail.Clear();
            for (int z = -1; z <= depth; z++)
            for (int x = -1; x <= width; x++)
            {
                var cell = start + new Vector2I(x, z);
                // One complete empty paint-cell gap keeps these rocks separate from existing formations.
                if (rocks.Contains(cell)) return false;
                if (x < 0 || z < 0 || x >= width || z >= depth) continue;
                if (!canPlace(cell)) return false;
                detail.Add(cell);
            }
            // Each isolated rectangle consumes exactly one merged obstacle slot.
            rocks.UnionWith(detail);
            remaining--;
            return true;
        }

        // Alternate detail types so both have a chance under a crowded map's rectangle budget.
        while (remaining > 0 && (scatter < scatterTarget && scatterAttempts < scatterTarget * 12 ||
            satellites < fringeTarget && fringeAttempts < fringeTarget * 16))
        {
            if (scatter < scatterTarget && scatterAttempts++ < scatterTarget * 12)
            {
                var start = new Vector2I(scatterRandom.Next(-edge, edge), scatterRandom.Next(-edge, edge));
                int width = scatterRandom.Next(1, 4), depth = scatterRandom.Next(1, 3);
                if (TryDetail(start, width, depth)) scatter++;
            }
            if (satellites < fringeTarget && fringeAttempts++ < fringeTarget * 16)
            {
                var bounds = largeBounds[(fringeAttempts - 1) % largeBounds.Count];
                // Near the core: little bundles. Further out: increasingly isolated single cells.
                int gap = fringeRandom.Next(1, 8);
                int width = gap <= 3 ? fringeRandom.Next(1, 4) : 1;
                int depth = gap <= 3 ? fringeRandom.Next(1, 3) : 1;
                Vector2I start = fringeRandom.Next(4) switch
                {
                    0 => new Vector2I(bounds.Position.X - gap - width, fringeRandom.Next(bounds.Position.Y, bounds.End.Y)),
                    1 => new Vector2I(bounds.End.X + gap, fringeRandom.Next(bounds.Position.Y, bounds.End.Y)),
                    2 => new Vector2I(fringeRandom.Next(bounds.Position.X, bounds.End.X), bounds.Position.Y - gap - depth),
                    _ => new Vector2I(fringeRandom.Next(bounds.Position.X, bounds.End.X), bounds.End.Y + gap)
                };
                if (TryDetail(start, width, depth)) satellites++;
            }
        }
        return new RockCounts(accepted, target, scatter, scatterTarget, satellites, fringeTarget, cellLimited, rectangleLimited || remaining == 0);
    }

    // =========================================================
    // Rank eligible cells by a continuous canopy field, then fill to a whole-map area target.
    private static List<Vector2I> BuildForest(Settings settings, int edge, Func<Vector2I, bool> canPlace)
    {
        var forest = new List<Vector2I>();
        int target = Math.Min(ForestBatchSettings.ForestCellLimit,
            Mathf.RoundToInt(4 * edge * edge * settings.Forest));
        if (target == 0) return forest;

        int seed = unchecked(settings.Seed ^ 0x491A56B7);
        var broad = new FastNoiseLite { Seed = seed, Frequency = 4f };
        var detail = new FastNoiseLite { Seed = unchecked(seed + 1), Frequency = 21f };
        var warp = new FastNoiseLite { Seed = unchecked(seed + 2), Frequency = 3f };
        var groves = new FastNoiseLite { Seed = unchecked(seed + 3), Frequency = 11f };
        var fringe = new FastNoiseLite { Seed = unchecked(seed + 4), Frequency = 43f };
        var random = new Random(seed);
        Vector2 along = Vector2.Right.Rotated((float)random.NextDouble() * Mathf.Pi);
        Vector2 across = new(-along.Y, along.X);
        float bend = (float)random.NextDouble() * Mathf.Tau;
        bool sweeping = settings.Trees == ForestPattern.LargeForest;
        var preset = ForestPresetField.Create(settings.Trees, seed, along, across, bend);
        var ranked = new List<(Vector2I Cell, float Score)>();

        for (int z = -edge; z < edge; z++)
        for (int x = -edge; x < edge; x++)
        {
            var cell = new Vector2I(x, z);
            if (!canPlace(cell)) continue;
            var point = ((Vector2)cell + Vector2.One * 0.5f) / (2f * edge);
            float u = point.Dot(along), v = point.Dot(across);
            float curved = v + 0.13f * Mathf.Sin(u * 6f + bend) + 0.12f * warp.GetNoise2D(u, v);
            float patches = groves.GetNoise2D(u * 0.8f, curved * 1.15f);
            float boundary = detail.GetNoise2D(u, v) * 0.15f + fringe.GetNoise2D(u, v) * 0.09f;
            float score;
            if (preset != null)
            {
                // A coherent warped shape controls the new distributions. Keep
                // small edge variation subordinate to the intended woodland layout.
                score = preset.Score(point) + boundary * .48f +
                    ((float)random.NextDouble() - .5f) * .035f;
            }
            else
            {
                score = sweeping
                    ? broad.GetNoise2D(u * 0.55f, curved * 1.4f) * 0.33f - Mathf.Abs(curved) * 1.6f + patches * 0.25f
                    : patches * 0.78f + broad.GetNoise2D(u, v) * 0.22f;
                // Preserve the original score and random sequence for legacy patterns.
                score += boundary + ((float)random.NextDouble() - 0.5f) * 0.12f;
            }
            ranked.Add((cell, score));
        }

        ranked.Sort((a, b) =>
        {
            int score = b.Score.CompareTo(a.Score);
            if (score != 0) return score;
            int row = a.Cell.Y.CompareTo(b.Cell.Y);
            return row != 0 ? row : a.Cell.X.CompareTo(b.Cell.X);
        });
        int count = Math.Min(target, ranked.Count);
        for (int i = 0; i < count; i++) forest.Add(ranked[i].Cell);
        return forest;
    }

    // =========================================================
    // Convert coherent woodland pockets, not individual canopy noise peaks.
    // Four-neighbour components cannot cross gaps, water or rocks. Prefer the largest
    // woodland or allocate across patches; shape following ranks cells by interior depth.
    private static readonly Vector2I[] ForestNeighbours =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1)
    };

    private static HashSet<Vector2I> SelectDenseForest(List<Vector2I> ranked, Settings settings)
    {
        int requested = Mathf.RoundToInt(ranked.Count * Mathf.Clamp(settings.DenseForest, 0f, 1f));
        if (requested == 0) return new HashSet<Vector2I>();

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
                foreach (var offset in ForestNeighbours)
                {
                    var next = cell + offset;
                    if (remaining.Remove(next)) queue.Enqueue(next);
                }
            }
            components.Add(component);
        }
        components.Sort((a, b) =>
        {
            int size = b.Count.CompareTo(a.Count);
            if (size != 0) return size;
            int row = a[0].Y.CompareTo(b[0].Y);
            return row != 0 ? row : a[0].X.CompareTo(b[0].X);
        });

        float shape = Mathf.Clamp(settings.CoreShapeFollowing, 0f, 1f);
        float irregularity = Mathf.Clamp(settings.CoreIrregularity, 0f, 1f);
        var noise = irregularity > 0f ? new FastNoiseLite
        {
            Seed = unchecked(settings.Seed ^ 0x37F04E21), Frequency = .18f
        } : null;
        var ordered = new List<Vector2I>(requested);
        bool distributed = settings.CoreDistribution != DenseCoreDistribution.LargestFirst;
        var selections = distributed ? new List<(List<Vector2I> Cells, int Size)>() : null;
        foreach (var component in components)
        {
            int quota = Math.Min(component.Count, distributed ? requested : requested - ordered.Count);
            if (quota == 0) break;
            var selected = distributed ? new List<Vector2I>(quota) : ordered;
            int target = selected.Count + quota;
            var cells = new HashSet<Vector2I>(component);

            // Distance from the forest edge gives a stable interior seed, rather
            // than a noisy canopy peak. Multi-source BFS visits each cell once.
            var depth = new Dictionary<Vector2I, int>(component.Count);
            foreach (var cell in component)
            {
                bool edge = false;
                foreach (var offset in ForestNeighbours)
                    if (!cells.Contains(cell + offset)) { edge = true; break; }
                if (!edge) continue;
                depth.Add(cell, 0);
                queue.Enqueue(cell);
            }
            var seed = component[0];
            int deepest = -1;
            while (queue.TryDequeue(out var cell))
            {
                int distance = depth[cell];
                if (distance > deepest)
                {
                    deepest = distance;
                    seed = cell;
                }
                foreach (var offset in ForestNeighbours)
                {
                    var next = cell + offset;
                    if (cells.Contains(next) && depth.TryAdd(next, distance + 1))
                        queue.Enqueue(next);
                }
            }

            if (shape > 0f || irregularity > 0f)
            {
                // Blend normalized interior depth with compactness. At full shape
                // following, long narrow strips retain their medial core rather than
                // being filled from one end. Low-frequency noise perturbs boundaries.
                float Distance(Vector2I cell)
                {
                    float dx = cell.X - seed.X, dy = cell.Y - seed.Y;
                    return Mathf.Sqrt(dx * dx + dy * dy);
                }
                float radius = 1f;
                foreach (var cell in component) radius = Mathf.Max(radius, Distance(cell));
                var scores = new List<(Vector2I Cell, float Score, float Distance)>(component.Count);
                foreach (var cell in component)
                {
                    float distance = Distance(cell);
                    float interior = depth[cell] / (float)Math.Max(1, deepest);
                    float compact = 1f - distance / radius;
                    float variation = noise == null ? 0f : noise.GetNoise2D(cell.X, cell.Y) * irregularity * .35f;
                    scores.Add((cell, Mathf.Lerp(compact, interior, shape) + variation, distance));
                }
                scores.Sort((a, b) =>
                {
                    int score = b.Score.CompareTo(a.Score);
                    if (score != 0) return score;
                    int distance = a.Distance.CompareTo(b.Distance);
                    if (distance != 0) return distance;
                    int row = a.Cell.Y.CompareTo(b.Cell.Y);
                    return row != 0 ? row : a.Cell.X.CompareTo(b.Cell.X);
                });
                for (int i = 0; i < quota; i++) selected.Add(scores[i].Cell);
            }
            else
            {
                // Exact legacy compact connected growth when both shape controls are zero.
                var frontier = new PriorityQueue<Vector2I, (long Distance, int Row, int Column)>();
                void Enqueue(Vector2I cell)
                {
                    if (!cells.Remove(cell)) return;
                    long dx = cell.X - seed.X, dy = cell.Y - seed.Y;
                    frontier.Enqueue(cell, (dx * dx + dy * dy, cell.Y, cell.X));
                }
                Enqueue(seed);
                while (selected.Count < target && frontier.TryDequeue(out var cell, out _))
                {
                    selected.Add(cell);
                    foreach (var offset in ForestNeighbours) Enqueue(cell + offset);
                }
            }
            if (distributed) selections.Add((selected, component.Count));
        }

        // Build the same growth order at every slider setting. Use full woodland
        // sizes for the shares, even if only the first few cells are needed.
        if (distributed)
        {
            var merge = new PriorityQueue<(int Patch, int Index), (double Fraction, int Patch)>();
            bool seedEvery = settings.CoreDistribution == DenseCoreDistribution.EveryWoodland;
            // Seed one cell in each sizable woodland before widening any cores.
            for (int i = 0; seedEvery && i < selections.Count && ordered.Count < requested; i++)
                if (selections[i].Size >= 9) ordered.Add(selections[i].Cells[0]);

            for (int i = 0; i < selections.Count; i++)
            {
                var patch = selections[i];
                int index = seedEvery && patch.Size >= 9 ? 1 : 0;
                if (index < patch.Cells.Count) merge.Enqueue((i, index), ((index + 1d) / patch.Size, i));
            }
            while (ordered.Count < requested && merge.TryDequeue(out var next, out _))
            {
                var patch = selections[next.Patch];
                ordered.Add(patch.Cells[next.Index]);
                int index = next.Index + 1;
                if (index < patch.Cells.Count)
                    merge.Enqueue((next.Patch, index), ((index + 1d) / patch.Size, next.Patch));
            }
        }

        // Up to the rectangle cap, even one rectangle per cell fits. Above it,
        // test fixed growth checkpoints independent of the requested slider value.
        // Exact merging is not monotonic, so seal the last verified prefix at the
        // first failure. Intermediate slider positions use the last checkpoint.
        int verified = Math.Min(ordered.Count, WorldPaint.MaxDenseForestRectangles);
        var dense = new HashSet<Vector2I>(ordered.Take(verified));
        for (int count = verified + DenseGrowthStep(verified); count <= ordered.Count; count += DenseGrowthStep(count))
        {
            var trial = new HashSet<Vector2I>(ordered.Take(count));
            if (!WorldPaint.ValidDenseForest(trial)) break;
            dense = trial;
        }
        return dense;

        static int DenseGrowthStep(int count) => Math.Max(16, count / 16);
    }
}
