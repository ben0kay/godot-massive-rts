// Owns level-local paint and builds matching visuals and gameplay footprints.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Cells = Godot.Collections.Array<Godot.Vector2I>;

namespace MassiveRts;

[Tool]
public partial class WorldPaint : Node3D
{
    internal const float CellSize = DeploymentLayout.CellSize;
    internal const int MaxPaintedCells = 16384;
    internal const int RockWaterCellCeiling = 131072;

    // Preserve the original small-map capacity; scale only rock/water to half of
    // the available map cells on larger maps, with a bounded absolute ceiling.
    internal static int RockWaterCellLimit(int edge) =>
        (int)Math.Clamp(2L * edge * edge, (long)MaxPaintedCells, (long)RockWaterCellCeiling);
    internal static int ReadExactTerrainRectangleLimit() =>
        (GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) ?? new SimulationSettings()).EffectiveExactTerrainRectangleLimit;

    internal bool RequiresBoundedTerrainRouting { get; private set; }
    internal const int MaxWallRectangles = 128;
    internal const int MaxDenseForestRectangles = 512;

    internal string NavigationPaintReport { get; private set; } = "";

    private WorldPaintData data;
    private WorldPaintData observedData;
    private CommandTerrain terrain;
    private sealed record RockGroup(MeshInstance3D View, List<Vector2I> Cells, Mesh[] Tiers);
    private readonly List<RockGroup> rockGroups = new();
    private HashSet<Vector2I> renderedRockCells;
    private WorldPaintMeshBuilder.RockLayout rockLayout;
    private ForestBatchStrategy rockStrategy;
    private int rockChunkSize, rockSurfaces, rockTriangles;
    private SceneryTier rockTier;
    private float pixelsPerUnit = float.NaN;
    private int lodTransitions;
    private double rockBuildMs, lodTransitionMs;
    private MeshInstance3D waterView, bridgeView, marshView, roadView;
    internal HashSet<Vector2I> MarshCells { get; private set; }
    internal const int MaxBarricades = 2048;
    private MultiMeshInstance3D barricadeView;
    internal HashSet<Vector2I> RoadCells { get; private set; }
    internal float RoadSpeedMultiplier => PaintedTerrainProfiles.Road.SpeedMultiplier(data?.RoadSpeedBonus ?? PaintedTerrainProfiles.DefaultRoadBonus);
    private Node3D forestView;
    internal ObstacleField DenseForestSight { get; private set; }
    internal ObstacleRectangle[] DenseForestBlockers { get; private set; } = Array.Empty<ObstacleRectangle>();
    internal static bool ValidDenseForest(HashSet<Vector2I> cells) =>
        cells.Count == 0 || ObstacleCellCompiler.Merge(cells, CellSize, MaxDenseForestRectangles) != null;

    internal ForestCover Forest { get; private set; }
    internal ObstacleRectangle[] MovementWater { get; private set; } = Array.Empty<ObstacleRectangle>();
    internal Rect2[] BridgeAreas { get; private set; } = Array.Empty<Rect2>();
    internal const int MaxBridges = 32;
    private bool visualDirty;
    private float displayedHalfWidth;

    [Export]
    public WorldPaintData Data
    {
        get => data;
        set
        {
            data = value;
            if (IsInsideTree()) ObserveData(data);
            Invalidate();
        }
    }

    internal float MapHalfWidth => GetParent() is CommandSandbox level ? level.MapSize * 0.5f : 0f;
    internal int GridEdge => Mathf.FloorToInt(MapHalfWidth / CellSize);
    internal TerrainHeightField Surface => terrain?.Field;

    // =========================================================
    public override void _EnterTree()
    {
        terrain = CommandTerrain.Find(this);
        if (terrain != null) terrain.SurfaceChanged += Invalidate;
        ObserveData(data);
        Invalidate();
    }

    public override void _Ready()
    {
        waterView = AddView("WaterPreview");
        bridgeView = AddView("BridgePreview");
        bridgeView.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        if (Engine.IsEditorHint()) Invalidate();
        SetProcess(true);
    }

    public override void _ExitTree()
    {
        if (terrain != null) terrain.SurfaceChanged -= Invalidate;
        terrain = null;
        ObserveData(null);
    }

    private void ObserveData(WorldPaintData resource)
    {
        if (observedData == resource) return;
        if (IsInstanceValid(observedData)) observedData.Changed -= Invalidate;
        observedData = resource;
        if (IsInstanceValid(observedData)) observedData.Changed += Invalidate;
    }

    public override void _Process(double delta)
    {
        UpdateSceneryLod();
        if (!Engine.IsEditorHint()) return;
        if (displayedHalfWidth != MapHalfWidth) Invalidate();
        if (!visualDirty) return;
        visualDirty = false;
        displayedHalfWidth = MapHalfWidth;
        RebuildViews(new HashSet<Vector2I>(data?.RockCells ?? new Cells()),
            new HashSet<Vector2I>(data?.WaterCells ?? new Cells()));
        RebuildForest();
        RebuildMarsh();
        RebuildRoad();
        RebuildRubble();
        RebuildUndergrowth();
        BuildBarricades();
        UpdateConfigurationWarnings();
    }

    public override string[] _GetConfigurationWarnings()
    {
        if (data == null) return Array.Empty<string>();
        foreach (var cell in data.RockCells)
            if (!Contains(cell)) return new[] { "Some World Paint cells lie beyond this map. They are kept in the level and skipped until they fit." };
        foreach (var cell in data.WaterCells)
            if (!Contains(cell)) return new[] { "Some World Paint cells lie beyond this map. They are kept in the level and skipped until they fit." };
        foreach (var cell in data.UndergrowthCells.Keys)
            if (!Contains(cell)) return new[] { "Some undergrowth cells lie beyond this map and are currently hidden." };
        foreach (var cell in data.RoadCells)
            if (!Contains(cell)) return new[] { "Some road cells lie beyond this map." };
        foreach (var cell in data.MarshCells)
            if (!Contains(cell)) return new[] { "Some marsh cells lie beyond this map." };
        foreach (var cell in data.ForestCells.Concat(data.DenseForestCells))
            if (!Contains(cell)) return new[] { "Some forest cells lie beyond this map." };
        foreach (var layer in new[] { data.IndustrialWallCells, data.BlueWallCells, data.RedWallCells })
            foreach (var cell in layer)
                if (!Contains(cell)) return new[] { "Some wall cells lie beyond this map." };
        return Array.Empty<string>();
    }

    // =========================================================
    internal bool Contains(Vector2I cell)
    {
        int edge = GridEdge;
        return cell.X >= -edge && cell.X < edge && cell.Y >= -edge && cell.Y < edge;
    }

    internal string TerrainValidationError(HashSet<Vector2I> rocks, HashSet<Vector2I> water,
        Godot.Collections.Array<Rect2I> bridges = null) =>
        MergeTerrain(rocks, water, bridges ?? data?.Bridges, ReadExactTerrainRectangleLimit(), out _, out _, out _);

    // A null error means all authored cells fit both exact terrain fields.
    private string MergeTerrain(HashSet<Vector2I> rocks, HashSet<Vector2I> water,
        Godot.Collections.Array<Rect2I> bridges, int rectangleLimit,
        out ObstacleRectangle[] rockAreas, out ObstacleRectangle[] waterAreas, out ObstacleRectangle[] movementWater)
    {
        rockAreas = waterAreas = movementWater = null;
        rocks.RemoveWhere(cell => !Contains(cell));
        water.RemoveWhere(cell => !Contains(cell));
        water.ExceptWith(rocks);
        int cellLimit = RockWaterCellLimit(GridEdge);
        if (rocks.Count + water.Count > cellLimit)
            return $"Rock and water exceed the {cellLimit:N0}-cell paint limit for this map size. Reduce the painted area.";
        string limitHint = rectangleLimit < SimulationSettings.MaxExactTerrainRectangles
            ? " You can also raise Exact Terrain Rectangle Limit under Terrain Navigation." : "";
        rockAreas = ObstacleCellCompiler.Merge(rocks, CellSize, rectangleLimit);
        if (rockAreas == null)
            return $"Rock exceeds the {rectangleLimit:N0}-rectangle exact terrain limit. Simplify the rock outline.{limitHint}";
        waterAreas = ObstacleCellCompiler.Merge(water, CellSize, rectangleLimit - rockAreas.Length);
        if (waterAreas == null)
            return $"Rock and water before bridge openings exceed the {rectangleLimit:N0}-rectangle exact terrain limit. Simplify the banks.{limitHint}";
        if (bridges == null || bridges.Count == 0)
        {
            movementWater = waterAreas;
            return null;
        }
        if (bridges.Count > MaxBridges) return $"A map supports up to {MaxBridges} bridges.";
        long deckCells = 0;
        foreach (var bridge in bridges)
            if (BridgeFits(bridge)) deckCells += (long)bridge.Size.X * bridge.Size.Y;
        if (deckCells > MaxPaintedCells) return $"Bridge decks exceed the {MaxPaintedCells:N0}-cell limit.";
        var openWater = new HashSet<Vector2I>(water);
        OpenBridgeCells(openWater, bridges);
        movementWater = ObstacleCellCompiler.Merge(openWater, CellSize, rectangleLimit - rockAreas.Length);
        return movementWater != null ? null :
            $"Rock and water after bridge openings exceed the {rectangleLimit:N0}-rectangle exact terrain limit. Adjust the crossings.{limitHint}";
    }

    internal (ObstacleRectangle[] Rocks, ObstacleRectangle[] Water) Compile()
    {
        var rocks = new HashSet<Vector2I>(data?.RockCells ?? new Cells());
        var water = new HashSet<Vector2I>(data?.WaterCells ?? new Cells());
        // A lower authoring setting must not prevent loading previously valid maps.
        const int rectangleLimit = SimulationSettings.MaxExactTerrainRectangles;
        string error = MergeTerrain(rocks, water, data?.Bridges, rectangleLimit,
            out var rockAreas, out var waterAreas, out var movementWater);
        if (error != null) throw new InvalidOperationException(error);
        RequiresBoundedTerrainRouting = rockAreas.Length + Math.Max(waterAreas.Length, movementWater.Length) >
            SimulationSettings.LegacyTerrainRectangleLimit;

        NavigationPaintReport =
            $"Authored paint entries (rock / water / dense forest): {data?.RockCells.Count ?? 0:N0} / {data?.WaterCells.Count ?? 0:N0} / {data?.DenseForestCells.Count ?? 0:N0}\n" +
            $"Compiled rock / water cells before bridge openings: {rocks.Count:N0} / {water.Count:N0}\n" +
            $"Exact rock / water before bridges / water after bridges: {rockAreas.Length:N0} / {waterAreas.Length:N0} / {movementWater.Length:N0} · hard load limit {rectangleLimit:N0}" +
            (RequiresBoundedTerrainRouting ? "\nTerrain exceeds legacy rectangle capacity and uses bounded routing." : "");
        if (terrain?.LakeBasins is NaturalLakeBasins basins)
            NavigationPaintReport += $"\nNatural water bodies: {basins.RecessedBodies:N0} recessed / {basins.LegacyBodies:N0} terrain-following.";
        if (!ReferenceEquals(waterAreas, movementWater))
            for (int i = 0; i < waterAreas.Length; i++)
                waterAreas[i] = waterAreas[i] with { Source = ObstacleSource.Water };
        for (int i = 0; i < movementWater.Length; i++)
            movementWater[i] = movementWater[i] with { Source = ObstacleSource.Water };

        for (int i = 0; i < rockAreas.Length; i++)
        {
            var area = rockAreas[i];
            // Include cell corners and centres in the conservative terrain-relative cover bounds.
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            for (float z = area.Min.Y; z <= area.Max.Y; z += WorldPaintMeshBuilder.Step)
            for (float x = area.Min.X; x <= area.Max.X; x += WorldPaintMeshBuilder.Step)
            {
                float height = Surface?.At(x, z) ?? 0f;
                low = Mathf.Min(low, height);
                high = Mathf.Max(high, height);
            }
            rockAreas[i] = area with { Source = ObstacleSource.Rock, AirborneHeightRange = new Vector2(low, high + data.RockHeight * WorldPaintMeshBuilder.MaxRockHeightScale) };
        }
        RebuildViews(rocks, water);
        if (visualDirty || displayedHalfWidth != MapHalfWidth)
        {
            RebuildForest();
            RebuildMarsh();
            RebuildRoad();
            RebuildRubble();
            RebuildUndergrowth();
            BuildBarricades();
            visualDirty = false;
            displayedHalfWidth = MapHalfWidth;
        }
        MovementWater = movementWater;
        var bridgeAreas = new List<Rect2>();
        if (data != null)
            foreach (var bridge in data.Bridges)
                if (BridgeFits(bridge))
                    bridgeAreas.Add(new Rect2((Vector2)bridge.Position * CellSize, (Vector2)bridge.Size * CellSize));
        BridgeAreas = bridgeAreas.ToArray();
        return (AppendRuins(rockAreas), waterAreas);
    }

    // =========================================================
    private void Invalidate() => visualDirty = true;

    private MeshInstance3D AddView(string name)
    {
        var view = new MeshInstance3D { Name = name, TopLevel = true };
        AddChild(view, false, InternalMode.Back);
        view.GlobalTransform = Transform3D.Identity;
        return view;
    }

    internal BarricadeField BuildBarricades()
    {
        int count = data == null ? 0 : data.BlueBarricadeCells.Count + data.RedBarricadeCells.Count;
        if (count == 0 || count > MaxBarricades)
        {
            if (barricadeView != null) barricadeView.Multimesh = null;
            return null;
        }
        if (barricadeView == null)
        {
            barricadeView = new MultiMeshInstance3D { Name = "LightBarricades", TopLevel = true };
            AddChild(barricadeView, false, InternalMode.Back);
            barricadeView.GlobalTransform = Transform3D.Identity;
        }
        var field = new BarricadeField(this, data);
        barricadeView.Multimesh = field.Batch;
        return field;
    }

    internal void RebuildForest()
    {
        var cells = new HashSet<Vector2I>(data?.ForestCells ?? new Cells());
        var dense = new HashSet<Vector2I>(data?.DenseForestCells ?? new Cells());
        dense.RemoveWhere(cell => !Contains(cell));
        dense.ExceptWith(data?.RockCells ?? new Cells());
        dense.ExceptWith(data?.WaterCells ?? new Cells());
        cells.UnionWith(dense);
        cells.RemoveWhere(cell => !Contains(cell));
        cells.ExceptWith(data?.RockCells ?? new Cells());
        cells.ExceptWith(data?.WaterCells ?? new Cells());
        if (cells.Count > ForestBatchSettings.ForestCellCeiling)
            throw new InvalidOperationException($"Forest exceeds the {ForestBatchSettings.ForestCellCeiling:N0}-cell load ceiling.");
        DenseForestBlockers = ObstacleCellCompiler.Merge(dense, CellSize, MaxDenseForestRectangles)
            ?.Select(area => area with { Source = ObstacleSource.DenseForest, MinimumBlockingTier = 2f, AllowInteriorEscape = true }).ToArray()
            ?? Array.Empty<ObstacleRectangle>();
        DenseForestSight = ObstacleField.CreateDenseForestSight(DenseForestBlockers, MapHalfWidth);
        if (forestView == null)
        {
            if (cells.Count == 0 && (ForestBatchSettings.ScatteredTreeLimit == 0 ||
                (data?.ScatteredTreeCells.Count ?? 0) == 0)) return;
            forestView = new Node3D { Name = "ForestPreview", TopLevel = true };
            AddChild(forestView, false, InternalMode.Back);
            forestView.GlobalTransform = Transform3D.Identity;
            Forest = new ForestCover(forestView);
        }
        var blocked = new HashSet<Vector2I>();
        if (dense.Count > 0 && data != null)
        {
            blocked.UnionWith(data.RockCells);
            blocked.UnionWith(data.WaterCells);
            blocked.UnionWith(data.IndustrialWallCells);
            blocked.UnionWith(data.BlueWallCells);
            blocked.UnionWith(data.RedWallCells);
        }
        var level = GetParent() as CommandSandbox;
        Forest.SetClimate(level?.SnowyClimate == true, level?.SnowCoverage ?? .85f);
        Forest.Rebuild(cells, dense, Surface, GridEdge, blocked, data);
    }

    internal HashSet<Vector2I> CollectMarshCells()
    {
        if (data == null || data.MarshCells.Count == 0 || data.MarshCells.Count > MaxPaintedCells) return null;
        var cells = new HashSet<Vector2I>(data.MarshCells);
        cells.RemoveWhere(cell => !Contains(cell));
        cells.ExceptWith(data.RockCells);
        cells.ExceptWith(data.WaterCells);
        return cells.Count == 0 ? null : cells;
    }

    private void RebuildMarsh()
    {
        MarshCells = CollectMarshCells();
        if (MarshCells == null)
        {
            if (marshView != null) marshView.Mesh = null;
            return;
        }

        var appearance = TerrainCatalog.Marsh.OverlayAppearance;
        if (marshView == null)
        {
            marshView = AddView("MarshPreview");
            marshView.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            marshView.MaterialOverride = appearance.CreateMaterial();
        }
        marshView.Mesh = ForestFloor.Build(MarshCells, Surface, heightOffset: appearance.HeightOffset,
            organicForest: appearance.Boundary == TerrainOverlayBoundary.Organic);
    }

    // Reuse the irregular-edged floor mesh, sampling the same surface as ground units.
    private void RebuildRoad()
    {
        RoadCells = null;
        if (data != null && data.RoadCells.Count > 0 && data.RoadCells.Count <= MaxPaintedCells)
        {
            var cells = new HashSet<Vector2I>(data.RoadCells);
            cells.RemoveWhere(cell => !Contains(cell));
            cells.ExceptWith(data.RockCells);
            cells.ExceptWith(data.WaterCells);
            if (cells.Count > 0) RoadCells = cells;
        }
        if (RoadCells == null)
        {
            if (roadView != null) roadView.Mesh = null;
            return;
        }
        var appearance = TerrainCatalog.Road.OverlayAppearance;
        if (roadView == null)
        {
            roadView = AddView("RoadPreview");
            roadView.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            roadView.MaterialOverride = appearance.CreateMaterial();
        }
        roadView.Mesh = ForestFloor.Build(RoadCells, Surface, heightOffset: appearance.HeightOffset,
            organicForest: appearance.Boundary == TerrainOverlayBoundary.Organic);
    }

    private void RebuildViews(HashSet<Vector2I> rocks, HashSet<Vector2I> water)
    {
        if (data == null)
        {
            RebuildRocks(null);
            waterView.Mesh = bridgeView.Mesh = null;
            return;
        }
        if (Engine.IsEditorHint())
        {
            rocks = new HashSet<Vector2I>(rocks);
            water = new HashSet<Vector2I>(water);
            rocks.RemoveWhere(cell => !Contains(cell));
            water.RemoveWhere(cell => !Contains(cell));
            water.ExceptWith(rocks);
        }
        RebuildRocks(rocks);
        var fullWater = water;
        if (data.Bridges.Count == 0)
        {
            bridgeView.Mesh = null;
        }
        else
        {
            // The deck replaces the water surface in exactly the same cells opened for movement.
            water = new HashSet<Vector2I>(water);
            OpenBridgeCells(water, data.Bridges);
            bridgeView.Mesh = BridgeDeck.Build(FittingBridges(), Surface);
        }
        waterView.Mesh = PaintedWaterMesh.Build(water, Surface, data, fullWater,
            cell => Contains(cell) && !rocks.Contains(cell), terrain?.LakeBasins?.Levels);
    }

    internal string SceneryStats =>
        $"Rock rendering · {ForestBatchSettings.Label(rockStrategy)} · " +
        (rockChunkSize == 0 ? "map-wide" : $"{rockChunkSize}×{rockChunkSize}") +
        $" · {renderedRockCells?.Count ?? 0:N0} cells · {rockGroups.Count:N0} mesh views · {rockSurfaces:N0} active surfaces · {rockTriangles:N0} active mesh triangles · {rockBuildMs:F2} ms rebuild\n" +
        $"Scenery LOD · {pixelsPerUnit:F2} px/unit · trees {Forest?.Tier ?? SceneryTier.Full} " +
        $"({pixelsPerUnit * SceneryLodSettings.Current.TreeReferenceSize:F1} px, {Forest?.ActiveTreeBatches ?? 0} batches) · " +
        $"rocks {rockTier} ({pixelsPerUnit * SceneryLodSettings.Current.RockReferenceSize:F1} px) · " +
        $"{lodTransitions:N0} transitions · last {lodTransitionMs:F2} ms\n" +
        $"Decorative scenery · {data?.DecorativeCount ?? 0:N0} saved props · {DecorativeBatches:N0} batches";

    // =========================================================
    // Rebuild only the render groups when changing the debug strategy.
    internal void SetRockBatchStrategy()
    {
        if (rockStrategy != RockBatchSettings.Strategy) BuildRockGroups(System.Diagnostics.Stopwatch.GetTimestamp());
    }

    private void RebuildRocks(HashSet<Vector2I> cells)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        renderedRockCells = cells;
        rockLayout = null;
        if (cells?.Count > 0)
        {
            var defaultAppearance = SceneryCatalog.ResolveRock(data.DefaultRockType).Rock;
            Dictionary<Vector2I, RockAppearance> appearances = null;
            foreach (var entry in data.RockTypes)
            {
                if (!cells.Contains(entry.Key)) continue;
                var appearance = SceneryCatalog.ResolveRock(entry.Value).Rock;
                if (appearance != defaultAppearance)
                    (appearances ??= new())[entry.Key] = appearance;
            }
            float snow = RockSnowProfile.ResolveCoverage(data.RockSnowCoverage, (GetParent() as CommandSandbox)?.SnowyClimate == true);
            rockLayout = new(cells, Surface, data.RockHeight, data.RockColor, defaultAppearance, appearances, snow);
        }
        BuildRockGroups(start);
    }

    private void BuildRockGroups(long start)
    {
        foreach (var group in rockGroups)
        {
            RemoveChild(group.View);
            group.View.QueueFree();
        }
        rockGroups.Clear();
        rockStrategy = RockBatchSettings.Strategy;
        rockChunkSize = RockBatchSettings.ChunkSize(renderedRockCells?.Count ?? 0);
        if (rockLayout != null)
        {
            var groups = new Dictionary<Vector2I, List<Vector2I>>();
            foreach (var cell in renderedRockCells)
            {
                var key = rockChunkSize == 0 ? Vector2I.Zero : new Vector2I(
                    Mathf.FloorToInt(cell.X * CellSize / rockChunkSize),
                    Mathf.FloorToInt(cell.Y * CellSize / rockChunkSize));
                if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new List<Vector2I>());
                group.Add(cell);
            }
            if (groups.Count == 1) rockChunkSize = 0;
            foreach (var group in groups.Values)
            {
                var view = AddView("RockPreview");
                view.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                rockGroups.Add(new RockGroup(view, group, new Mesh[3]));
            }
        }
        ApplyRockTier();
        rockBuildMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void ApplyRockTier()
    {
        rockSurfaces = rockTriangles = 0;
        foreach (var group in rockGroups)
        {
            group.View.Mesh = group.Tiers[(int)rockTier] ??= rockLayout.Build(group.Cells, rockTier);
            var mesh = (ArrayMesh)group.View.Mesh;
            int surfaces = mesh.GetSurfaceCount();
            rockSurfaces += surfaces;
            for (int i = 0; i < surfaces; i++)
                rockTriangles += mesh.SurfaceGetArrayLen(i) / 3;
        }
    }

    // =========================================================
    // Use the viewport camera's actual smoothed size, including manual overhead views.
    private bool strategicScenery;

    private void UpdateSceneryLod()
    {
        if (Forest == null && rockGroups.Count == 0 && data?.DecorativeCount is not > 0 && !HasFieldPaint &&
            terrain?.HasGeothermalVents != true) return;
        var camera = GetViewport().GetCamera3D();
        pixelsPerUnit = OrthographicScale.PixelsPerUnit(GetViewport(), camera);
        bool overhead = camera != null && Mathf.Abs(camera.GlobalTransform.Basis.Z.Normalized().Y) > .94f;
        var settings = SceneryLodSettings.Current;
        var treeTier = settings.Select(SceneryLodSettings.Trees, Forest?.Tier ?? SceneryTier.Full,
            pixelsPerUnit * settings.TreeReferenceSize, overhead);
        var nextRock = settings.Select(SceneryLodSettings.Rocks, rockTier, pixelsPerUnit * settings.RockReferenceSize, false);
        bool strategic = camera is IsometricCamera { StrategicIcons: true };
        terrain?.UpdateVentLod(pixelsPerUnit, strategic);
        UpdateGroundVegetationLod(settings, strategic);
        if (strategic) treeTier = nextRock = SceneryTier.Flat;
        bool treesChanged = Forest != null && (Forest.Tier != treeTier || strategic != strategicScenery);
        strategicScenery = strategic;
        bool rocksChanged = rockGroups.Count != 0 && rockTier != nextRock;
        if (!treesChanged && !rocksChanged) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        if (treesChanged) Forest.SetTier(treeTier, strategic);
        if (rocksChanged)
        {
            rockTier = nextRock;
            ApplyRockTier();
        }
        lodTransitions++;
        lodTransitionMs = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    internal bool BridgeFits(Rect2I bridge)
    {
        int edge = GridEdge;
        return bridge.Size.X > 0 && bridge.Size.Y > 0 &&
            (long)bridge.Size.X * bridge.Size.Y <= MaxPaintedCells &&
            bridge.Position.X >= -edge && bridge.Position.Y >= -edge &&
            (long)bridge.Position.X + bridge.Size.X <= edge &&
            (long)bridge.Position.Y + bridge.Size.Y <= edge;
    }

    private IEnumerable<Rect2I> FittingBridges()
    {
        int count = Mathf.Min(data.Bridges.Count, MaxBridges);
        for (int i = 0; i < count; i++)
            if (BridgeFits(data.Bridges[i])) yield return data.Bridges[i];
    }

    private void OpenBridgeCells(HashSet<Vector2I> water, Godot.Collections.Array<Rect2I> bridges)
    {
        if (bridges.Count == 0 || water.Count == 0) return;
        int count = Mathf.Min(bridges.Count, MaxBridges);
        for (int i = 0; i < count; i++)
        {
            Rect2I bridge = bridges[i];
            if (!BridgeFits(bridge)) continue;
            for (int z = bridge.Position.Y; z < bridge.End.Y; z++)
            for (int x = bridge.Position.X; x < bridge.End.X; x++)
                water.Remove(new Vector2I(x, z));
        }
    }
}
