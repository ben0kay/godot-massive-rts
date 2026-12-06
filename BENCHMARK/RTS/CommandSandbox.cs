// Standalone flat-ground scene for testing Fortress Defense squad commands.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

[Tool]
public partial class CommandSandbox : Node3D
{
    private CommandMovement movement;
    private ArmyRenderer army;
    private DeathFeedbackSystem deathFeedback;
    private DeathEffectRenderer deathRenderer;
    private UnitState units;
    private CommandOverlay overlay;
    private BenchmarkSummary summary;
    private CommandPerformanceHud performance;
    private bool useBoundedTerrainNavigation;
    private TerrainHeightField slopeTerrain;
    private RuntimeUnitCatalog slopeCatalog;
    private Rect2[] slopeBridges = System.Array.Empty<Rect2>();
    private float slopeBoundary;
    private ObstacleField slopeField;

    internal ObstacleField CompileSlopeField(WorldPaint paint, RuntimeUnitCatalog catalog, SimulationSettings settings)
    {
        if (!NaturalSlopeMovement.Enabled(this, settings)) return null;
        var terrain = GetNodeOrNull<CommandTerrain>("Terrain");
        float half = MapSize * .5f;
        var bridges = paint?.BridgeAreas ?? System.Array.Empty<Rect2>();
        if (ReferenceEquals(slopeTerrain, terrain?.Field) && ReferenceEquals(slopeCatalog, catalog) &&
            slopeBoundary == half && slopeBridges.AsSpan().SequenceEqual(bridges)) return slopeField;

        var rectangles = NaturalSlopeMovement.Compile(terrain, paint, catalog, half);
        slopeField = rectangles.Length == 0 ? null : new ObstacleField(rectangles, half);
        slopeTerrain = terrain?.Field;
        slopeCatalog = catalog;
        slopeBridges = bridges;
        slopeBoundary = half;
        return slopeField;
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (movement == null || input is not InputEventKey
            { PhysicalKeycode: Key.F4, ShiftPressed: true, Pressed: true, Echo: false }) return;

        string terrainReport = movement.DescribeTerrainNavigation(GetNodeOrNull<WorldPaint>("WorldPaint"), useBoundedTerrainNavigation);
        DisplayServer.ClipboardSet((terrainReport + "\n\n" + units.Engagement?.Describe()).Trim());
        performance?.ReportCopy();
        GD.Print("Terrain navigation report copied.");
        GetViewport().SetInputAsHandled();
    }
    private ArmyBalanceHud armyBalance;
    internal const int NonWaveUnitCapacity = 2048;
    internal const int MaxStartingTowers = 32;
    internal const int WaveUnitCapacity = 2048;
    [Export(PropertyHint.Range, "0,50000,1")] public float CitadelHealth { get; set; }
    [Export(PropertyHint.Range, "30,1800,1")] public float OpeningCameraSize { get; set; } = 42f;
    // Serialized compatibility values. TerrainCatalog owns descriptive/rendering metadata.
    public enum BaseTerrainStyle
    {
        Industrial = 0, SteelSlate = 1, NaturalEarth = 2, RockySnow = 3, Snowfield = 4,
        Grass = 5, DryGrass = 6, RichGrass = 7,
        GoldenSand = 8, PaleSand = 9, RedSand = 10, RockySand = 11, WhiteSand = 12
    }
    [Export] public BaseTerrainStyle BaseTerrain { get; set; }
    [Export] public TerrainCompositionSettings TerrainLayers { get; set; }
    private TerrainLayerMask terrainLayerMask;
    private ImageTexture terrainLayerTexture;
    [Export(PropertyHint.Range, "0,1,0.01")] public float SnowCoverage { get; set; } = .85f;
    internal static bool IsSnowy(BaseTerrainStyle style) => TerrainCatalog.ForStyle(style).Snowy;
    internal bool SnowyClimate => IsSnowy(BaseTerrain);
    private MultiMesh industrialWallBatch;
    private MeshInstance3D industrialWallShadows, industrialWallSpill;
    private ShaderMaterial industrialWallMaterial;

    [Export] public AutoBattlerRules AutoBattlerRules { get; set; }
    [Export] public int StartingCarbon { get; set; } = 10000;
    internal bool AuthoringPreview { get; set; }
    private CommandBuildings buildings;
    private CommandBottomHud bottomHud;
    private FortressWaves waves;
    private WaveHud waveHud;
    private ProjectileRenderer projectileRenderer;
    private ShockwaveRenderer impactRings;
    private LevelDefinition levelSettings;
    private float lastMapSize;
    private bool reducedMapSize;

    [Export]
    public LevelDefinition LevelSettings
    {
        get => levelSettings;
        set
        {
            if (levelSettings == value) return;
            bool watch = Engine.IsEditorHint() && IsInsideTree();
            if (watch && levelSettings != null) levelSettings.Changed -= OnLevelSettingsChanged;
            levelSettings = value;
            if (!watch) return;
            if (levelSettings != null) levelSettings.Changed += OnLevelSettingsChanged;
            OnLevelSettingsChanged();
        }
    }

    internal float MapSize => LevelSettings?.MapSize ?? LevelDefinition.DefaultMapSize;

    private void OnLevelSettingsChanged()
    {
        float size = MapSize;
        if (size == lastMapSize) return;
        reducedMapSize = size < lastMapSize;
        lastMapSize = size;
        UpdateConfigurationWarnings();
    }

    public override void _EnterTree()
    {
        // Campaign levels keep a matching resource beside their scene. Recover it
        // when an inherited scene loses its exported resource assignment.
        if (levelSettings == null && !string.IsNullOrEmpty(SceneFilePath))
        {
            string settingsPath = SceneFilePath.GetBaseName() + ".tres";
            if (ResourceLoader.Exists(settingsPath) &&
                GD.Load<Resource>(settingsPath) is LevelDefinition settings &&
                settings.ScenePath == SceneFilePath)
                levelSettings = settings;
        }

        if (!Engine.IsEditorHint()) return;
        lastMapSize = MapSize;
        if (levelSettings != null) levelSettings.Changed += OnLevelSettingsChanged;
    }

    public override void _ExitTree()
    {
        if (Engine.IsEditorHint() && levelSettings != null)
            levelSettings.Changed -= OnLevelSettingsChanged;
    }

    [Export] public CitadelWorkerSettings WorkerProductionSettings { get; set; }
    [Export] public bool ShowGroundShadows { get; set; } = true;
    [Export] public bool SpawnDefaultBlueSquad { get; set; } = true;
    [Export] public WaveSpawnEdge EnemySpawnEdge { get; set; } = WaveSpawnEdge.South;
    [Export] public WaveSpawnPattern EnemySpawnPattern { get; set; }
    [Export(PropertyHint.Range, "1,5000,1,suffix:u")] public float EnemySpawnWidth { get; set; } = 256f;
    // Stream/Scatter only: higher units-per-second means shorter gaps between enemy spawns.
    [Export(PropertyHint.Range, "1,60,0.25")] public float EnemySpawnRate { get; set; } = 6.25f;
    [Export(PropertyHint.Range, "2,24,1")] public int EnemiesPerRow { get; set; } = 7;
    [Export(PropertyHint.Range, "0.25,10,0.25")] public float EnemyRowDelay { get; set; } = 1.5f;
    [Export] public Godot.Collections.Array<WaveDefinition> WaveDefinitions { get; set; } = new();
    [Export(PropertyHint.Range, "1,120,1")] public float BetweenWavesSeconds { get; set; } = 12f;
    private const string SummaryTitle = "Fortress Defense · Command Sandbox";
    private double hudClock;
    private double selectionClock;
    private AttackRangeOverlay shieldRanges;

    public override string[] _GetConfigurationWarnings()
    {
        if (!IsInsideTree()) return System.Array.Empty<string>();
        var warnings = new List<string>();
        if (reducedMapSize)
            warnings.Add("The map was reduced. Content beyond the new bounds may be skipped or repositioned when you play. Scene nodes are kept.");

        float half = MapSize * 0.5f;
        bool Outside(Vector3 point, float padding = 0f) =>
            Mathf.Abs(point.X) + padding > half || Mathf.Abs(point.Z) + padding > half;
        var outside = new List<string>();
        foreach (string name in new[] { "CameraStart", "BlueSpawn", "Citadel", "HostileFabricator" })
        {
            if (name == "BlueSpawn" && !SpawnDefaultBlueSquad) continue;
            float padding = name == "Citadel" ? 5f : name == "HostileFabricator" ? 3f : 0f;
            if (GetNodeOrNull<Node3D>(name) is Node3D item && Outside(item.GlobalPosition, padding))
                outside.Add(name);
        }
        if (GetNodeOrNull<Node3D>("Obstacles") is Node3D obstacles)
            foreach (Node child in obstacles.GetChildren())
                if (child is MeshInstance3D mesh && mesh.Mesh is BoxMesh)
                {
                    Aabb bounds = mesh.GlobalTransform * mesh.GetAabb();
                    if (Outside(bounds.Position) || Outside(bounds.End)) outside.Add(mesh.Name.ToString());
                }
        if (GetNodeOrNull<Node3D>("StartingUnits") is Node3D startingUnits)
            foreach (Node child in startingUnits.GetChildren())
                if (child is CommandUnitPlacement placement && Outside(placement.GlobalPosition))
                    outside.Add(placement.Name.ToString());
        if (GetNodeOrNull<Node3D>("Terrain") is Node3D terrain)
            foreach (Node child in terrain.GetChildren())
                if (child is TerrainHill hill && Outside(hill.GlobalPosition, hill.Radius))
                    outside.Add(hill.Name.ToString());

        if (outside.Count > 0)
            warnings.Add($"Review these objects outside the {MapSize:0} × {MapSize:0} map bounds: {string.Join(", ", outside)}.");
        return warnings.ToArray();
    }

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
        {
            UpdateConfigurationWarnings();
            return;
        }
        if (AuthoringPreview) return;
        var night = BattlefieldLighting.LoadNightConfig();
        float darkness = Mathf.Clamp((LevelSettings?.DarknessPercent ?? 0) / 100f, 0f, 1f);
        BattlefieldLighting.Apply(BattlefieldLighting.AddSun(this), night, darkness);
        TreeExiting += BattlefieldLighting.Reset;
        float halfWidth = MapSize * 0.5f;
        UpdateGroundBounds();
        var camera = new IsometricCamera { MaximumZoomSize = halfWidth * 3f, MapOverviewEnabled = true,
            StrategicZoomEnabled = true, StrategicMapSize = MapSize };
        AddChild(camera);
        camera.MakeCurrent();
        FrameOpening(camera);
        var commandTerrain = GetNodeOrNull<CommandTerrain>("Terrain");
        var terrain = commandTerrain?.Field;
        if (AutoBattlerRules != null)
        {
            ReadAuthoredWalls(updateVisuals: true);
            GetNodeOrNull<WorldPaint>("WorldPaint")?.Compile();
            LevelLayoutPreview.Build(this);
            return;
        }

        var paint = GetNodeOrNull<WorldPaint>("WorldPaint");
        var (rocks, water) = paint?.Compile() ??
            (System.Array.Empty<ObstacleRectangle>(), System.Array.Empty<ObstacleRectangle>());
        var settings = GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) ?? new SimulationSettings();
        var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres").Compile(settings.EffectiveMovementSpeedMultiplier);
        ObstacleField naturalSlopes;
        try
        {
            naturalSlopes = CompileSlopeField(paint, catalog, settings);
            NaturalSlopeMovement.ValidateAuthored(this, catalog, naturalSlopes);
        }
        catch (InvalidOperationException error)
        {
            GD.PushError(error.Message);
            var errorLayer = new CanvasLayer();
            AddChild(errorLayer);
            errorLayer.AddChild(new Label { Text = error.Message, Position = new Vector2(20, 20) });
            return;
        }
        var slopeBlockers = naturalSlopes == null ? System.Array.Empty<ObstacleRectangle>() : naturalSlopes.Rectangles.ToArray();
        int capacity = NonWaveUnitCapacity + CountWaveSlots();
        var hitSettings = GD.Load<HitFeedbackSettings>("res://VISUALS/FEEDBACK/UNIT_HITS/HitFeedbackSettings.tres")
            ?? new HitFeedbackSettings();
        var unitVisuals = UnitVisualConfig.Load();
        deathFeedback = new DeathFeedbackSystem(unitVisuals);
        units = new UnitState(capacity, catalog, new HitFeedbackSystem(capacity, hitSettings), terrain,
            catalog.HasRangedRecoil ? new RangedRecoilSystem(capacity) : null)
        {
            EngagementFastPaths = settings.UseEngagementFastPaths,
            EngagementCurrentShotPrediction = settings.UseWeaponAwareEngagement && settings.EnableEngagementCurrentShotPrediction,
            EngagementIndirectArcPrediction = settings.UseWeaponAwareEngagement && settings.EnableEngagementIndirectArcPrediction,
            Engagement = EngagementPlanner.Create(settings, 1f / Engine.PhysicsTicksPerSecond),
            CircleUsesFacing = unitVisuals.UseCircleRobotMesh,
            DeathFeedback = deathFeedback,
            Wrecks = WreckField.Create(this, catalog, terrain)
        };
        useBoundedTerrainNavigation = settings.EnableBoundedTerrainNavigation || slopeBlockers.Length != 0 || paint?.RequiresBoundedTerrainRouting == true;
        movement = new CommandMovement(units, halfWidth, useBoundedTerrainNavigation,
            settings.EnableIndependentRouteScheduling, settings.EnableSharedRouteReuse, settings.EnableEngagementDiagnostics,
            settings.EnableRefinementNodeClearanceReuse);
        units.Forest = paint?.Forest;
        units.ForestCrushing = ForestCrushing.Create(units.Forest, settings, halfWidth);
        units.MarshCells = paint?.MarshCells;
        units.Geothermal = GeothermalHazards.Create(this, units);
        units.Trenches = GetNodeOrNull<CommandTerrain>("Terrain")?.Trenches;
        units.RoadCells = paint?.RoadCells;
        units.RoadSpeedMultiplier = paint?.RoadSpeedMultiplier ?? 1f;
        units.Barricades = paint?.BuildBarricades();
        units.HeavyRubbleCells = paint?.HeavyRubbleCells;
        units.HeavyRubbleSpeed = paint?.HeavyRubbleSpeed ?? 0.75f;
        buildings = new CommandBuildings(this, units, movement, CitadelHealth, ReadAuthoredWalls(groundForPlay: true), GetNodeOrNull<Node3D>("Citadel"),
            WorkerProductionSettings ?? GD.Load<CitadelWorkerSettings>("res://GAMEPLAY/PRODUCTION/DefaultCitadelWorkerSettings.tres"), rocks, water, (paint?.MovementWater ?? water).Concat(commandTerrain?.TrenchBlockers ?? System.Array.Empty<ObstacleRectangle>()).Concat(slopeBlockers).ToArray(), paint?.BridgeAreas ?? System.Array.Empty<Rect2>(), StartingCarbon);
        units.Wrecks.SeedAuthored(this, terrain);
        buildings.RefreshWreckObstacles();
        if (GetNodeOrNull<Node3D>("StartingFabricators") is Node3D fabricators)
            foreach (Node child in fabricators.GetChildren())
                if (child is Node3D marker) buildings.AddStartingFabricator(marker.GlobalPosition, Factions.Blue);
        if (GetNodeOrNull<Node3D>("StartingDefenses") is Node3D defenses)
            foreach (Node child in defenses.GetChildren())
                if (child is CommandLaserPlacement tower)
                    buildings.AddStartingTower(tower);
        if (SpawnDefaultBlueSquad)
        {
            var blueSpawn = GetNodeOrNull<Marker3D>("BlueSpawn");
            float spacing = 2f * catalog[RuntimeUnitCatalog.Circle].Footprint + 0.3f;
            Vector3 start = blueSpawn?.GlobalPosition ?? Vector3.Back * -1.5f * spacing;
            start.Y = 0f;
            SpawnFormation(RuntimeUnitCatalog.Circle, Factions.Blue, start, blueSpawn?.GlobalRotation.Y ?? 0f,
                CommandMovement.SquadSize);
        }

        if (GetNodeOrNull<Marker3D>("HostileFabricator") is Marker3D hostile)
            buildings.AddHostileFabricator(hostile.GlobalPosition);
        SpawnAuthoredUnits();
        movement.PrepareBridgeRoutes();

        army = new ArmyRenderer();
        AddChild(army);
        var soldierMeshes = FacetedSoldierMeshes.Create(catalog, unitVisuals);
        army.Initialize(units, soldierMeshes, ShowGroundShadows ? GroundShadowMeshes.Soldier() : null, ShowGroundShadows, unitVisuals);
        army.SetBattlefieldLighting(BattlefieldLighting.CreateUnitMaterials(catalog, unitVisuals), castShadows: false);
        deathRenderer = new DeathEffectRenderer();
        AddChild(deathRenderer);
        deathRenderer.Initialize(catalog, deathFeedback);

        impactRings = new ShockwaveRenderer();
        AddChild(impactRings);
        impactRings.ConfigureGroundEffects(LevelSettings?.SmokeWind ?? MuzzleSmoke.DefaultWind, paint);
        units.Wrecks.FireEffects = impactRings;
        waves = new FortressWaves(units, buildings, movement, EnemySpawnEdge,
            WaveDefinitions, Mathf.Max(1f, BetweenWavesSeconds), EnemySpawnPattern, EnemySpawnWidth,
            EnemiesPerRow, EnemyRowDelay, EnemySpawnRate, impactRings,
            settings.EnableAutonomousEngagement && settings.EnableWeaponAwareApproaches);
        projectileRenderer = new ProjectileRenderer();
        AddChild(projectileRenderer);
        if (LevelSettings?.DarknessAffectsDetection == true)
            waves.ConfigureDarknessDetection(darkness, night);
        projectileRenderer.Initialize(2048, catalog.Projectiles, waves.Projectiles, LevelSettings?.SmokeWind ?? MuzzleSmoke.DefaultWind, terrain, paint);

        var hud = new CanvasLayer();
        AddChild(hud);
        shieldRanges = new AttackRangeOverlay();
        AddChild(shieldRanges);
        overlay = new CommandOverlay { View = camera, Units = units };
        hud.AddChild(overlay);
        var input = new SquadCommandInput();

        hud.AddChild(new Label
        {
            Position = new Vector2(20f, 48f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Text = "Fortress Defense Command Sandbox\nCTRL Build Menu · Click or box-select · Right-click: move · Right-drag: straight formation\nRight Shift + Right-drag: freeform formation\nK + left-click: Attack-move · Hold K + left-drag: attack formation\nWASD or arrows to pan · Wheel to zoom · Home: map overview"
        });
        var rightHud = new VBoxContainer
        {
            AnchorLeft = 1, AnchorRight = 1,
            OffsetLeft = -296, OffsetRight = -12, OffsetTop = 12,
            GrowVertical = Control.GrowDirection.End,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        hud.AddChild(rightHud);
        summary = new BenchmarkSummary();
        rightHud.AddChild(summary);
        performance = new CommandPerformanceHud();
        rightHud.AddChild(performance);
        performance.Initialize(waves);
        performance.Refresh(waves, 0, 0, buildings.StructureLodStats + WallLodStats);
        summary.Refresh(SummaryTitle, units);

        armyBalance = GD.Load<PackedScene>("res://UI/GameplayHUD/ArmyBalanceHud.tscn").Instantiate<ArmyBalanceHud>();
        hud.AddChild(armyBalance);
        armyBalance.BeginBattle(units);

        bottomHud = new CommandBottomHud();
        hud.AddChild(bottomHud);
        bottomHud.Initialize(catalog, buildings);
        waveHud = new WaveHud
        {
            AnchorLeft = 0.5f, AnchorRight = 0.5f, OffsetLeft = -145f, OffsetRight = 145f,
            OffsetTop = 40f, GrowVertical = Control.GrowDirection.End
        };
        hud.AddChild(waveHud);
        waveHud.Initialize(waves.Start);
        waveHud.Refresh(waves, buildings.Citadel);
        AddChild(input);
        input.Initialize(overlay, movement, buildings, bottomHud);
        RefreshSelection();
    }

    private int CountWaveSlots()
    {
        long count = 0;
        foreach (var wave in WaveDefinitions)
        {
            if (wave == null) throw new System.InvalidOperationException("Each wave needs a definition.");
            foreach (var entry in wave.Enemies)
            {
                if (entry.Value <= 0) throw new System.InvalidOperationException($"Invalid wave count for {entry.Key}.");
                count += entry.Value;
            }
        }
        if (count > WaveUnitCapacity)
            throw new System.InvalidOperationException($"Authored waves can contain up to {WaveUnitCapacity:N0} soldiers in total.");
        return (int)count;
    }

    private void SpawnAuthoredUnits()
    {
        if (GetNodeOrNull<Node3D>("StartingUnits") is not Node3D container) return;
        foreach (Node child in container.GetChildren())
        {
            if (child is not CommandUnitPlacement placement) continue;
            if (placement.Unit == null || !units.Catalog.TryResolve(placement.Unit.Id, out byte type))
            {
                GD.PushWarning($"Starting unit '{placement.Name}' needs a registered unit definition.");
                continue;
            }
            int count = placement.SoldierCount;
            if (count > NonWaveUnitCapacity - units.Count)
            {
                GD.PushWarning($"Starting unit group '{placement.Name}' exceeds the starting and produced troop capacity.");
                continue;
            }
            foreach (var point in placement.Positions(units.Catalog[type].Footprint))
                if (buildings.IsSpawnClear(point, type)) units.TrySpawn(type, (byte)placement.Faction, point);
                else GD.PushWarning($"Starting unit at X/Z {point.X:0.##}, {point.Z:0.##} is blocked.");
        }
    }

    // =========================================================
    internal void UpdateGroundBounds(bool showEditorGrid = false)
    {
        if (GetNodeOrNull<MeshInstance3D>("Ground") is not MeshInstance3D ground ||
            ground.GetActiveMaterial(0) is not ShaderMaterial shared) return;
        var definition = TerrainCatalog.ForStyle(BaseTerrain);
        // Only replace the scene-local material when its shader family changes.
        // Grid toggles and terrain edits reuse the same material and cached noise textures.
        ShaderMaterial material;
        if (shared.Shader?.ResourcePath != definition.ShaderPath)
            material = (ShaderMaterial)GD.Load<ShaderMaterial>(definition.MaterialPath).Duplicate();
        else material = ground.MaterialOverride as ShaderMaterial ?? (ShaderMaterial)shared.Duplicate();
        material.ResourceLocalToScene = true;
        definition.ApplySurface(material, SnowCoverage);
        ApplyTerrainLayers(material, definition);
        material.SetShaderParameter("map_half_width", MapSize * 0.5f);
        material.SetShaderParameter("editor_grid_size", showEditorGrid ? DeploymentLayout.CellSize : 0f);
        ground.MaterialOverride = material;
        GetNodeOrNull<CommandTerrain>("Terrain")?.UpdateGroundMaterial(material);
    }

    // Called only on map/material setup or authoring changes; no per-frame work.
    private void ApplyTerrainLayers(ShaderMaterial material, TerrainDefinition definition)
    {
        if (definition.Family == TerrainSurfaceFamily.Slate)
        {
            terrainLayerMask = null;
            terrainLayerTexture = null;
            return;
        }
        var composition = (TerrainLayers?.Snapshot() ?? default).Resolve(definition, definition.Climates);
        material.SetShaderParameter("layers_enabled", composition.Active);
        if (!composition.Active)
        {
            terrainLayerMask = null;
            terrainLayerTexture = null;
            material.SetShaderParameter("layer_mask", default(Variant));
            return;
        }
        if (terrainLayerMask == null || terrainLayerMask.Composition != composition)
        {
            terrainLayerMask = new TerrainLayerMask(composition);
            terrainLayerTexture = terrainLayerMask.CreateTexture();
        }
        material.SetShaderParameter("layer_mask", terrainLayerTexture);
        var first = TerrainCatalog.Find(composition.Layer1.Id);
        var second = TerrainCatalog.Find(composition.Layer2.Id);
        if (definition.Family == TerrainSurfaceFamily.Sand)
        {
            (first?.Sand ?? definition.Sand).Apply(material, "layer1");
            (second?.Sand ?? definition.Sand).Apply(material, "layer2");
        }
        else
        {
            TerrainDefinition.ApplyPalette(material, "layer1", TerrainCatalog.BlendPalette(first));
            TerrainDefinition.ApplyPalette(material, "layer2", TerrainCatalog.BlendPalette(second));
        }
    }

    internal void FrameOpening(IsometricCamera camera)
    {
        var marker = GetNodeOrNull<Marker3D>("CameraStart");
        Vector3 focus = marker?.GlobalPosition ?? Vector3.Zero;
        focus.Y += GetNodeOrNull<CommandTerrain>("Terrain")?.SampleHeight(focus.X, focus.Z) ?? 0f;
        camera.SetOpeningView(focus, OpeningCameraSize, marker == null ? 45f : Mathf.RadToDeg(marker.GlobalRotation.Y));
    }

    private void SpawnFormation(byte type, byte faction, Vector3 start, float yaw, int count)
    {
        float spacing = 2f * units.Catalog[type].Footprint + 0.3f;
        Vector3 right = Vector3.Right.Rotated(Vector3.Up, yaw);
        int columns = Mathf.Min(count, CommandMovement.DefaultColumns);
        for (int slot = 0; slot < count; slot++)
        {
            Vector3 point = CommandMovement.Slot(start, right, columns, slot, count, spacing);
            if (buildings.IsSpawnClear(point, type)) units.TrySpawn(type, faction, point);
            else GD.PushWarning($"Starting unit at X/Z {point.X:0.##}, {point.Z:0.##} is blocked.");
        }
    }

    // Register editor-placed box meshes as XZ rectangles in the shared obstacle field.
    private MultiMesh blueWallBatch, redWallBatch;
    private MeshInstance3D blueWallSpill, redWallSpill;
    private FactionWallLod blueWallLod, redWallLod;
    private float wallLodReference;
    private double wallLodClock;
    private bool wallStrategic;
    internal string WallLodStats
    {
        get
        {
            int blue = blueWallLod?.Instances ?? 0, red = redWallLod?.Instances ?? 0;
            if (blue + red == 0) return "";
            var lod = blue > 0 ? blueWallLod : redWallLod;
            bool spill = (blueWallSpill is { Visible: true, Mesh: not null }) || (redWallSpill is { Visible: true, Mesh: not null });
            int batches = (blue > 0 ? 1 : 0) + (red > 0 ? 1 : 0);
            int triangles = (blueWallLod?.Triangles ?? 0) + (redWallLod?.Triangles ?? 0);
            return $"Wall LOD · {lod.Tier} · {batches} batches · {blue + red:N0} strips · ~{triangles:N0} triangles · spill {(spill ? "on" : "off")}\n";
        }
    }

    private void UpdateWallLod(double delta)
    {
        if (blueWallLod == null && redWallLod == null) return;
        var viewport = GetViewport();
        bool strategic = StrategicSymbols.Active(viewport);
        wallLodClock -= delta;
        if (strategic == wallStrategic && wallLodClock > 0) return;
        wallStrategic = strategic;
        wallLodClock = StructureLodSettings.SampleSeconds;
        float pixels = UnitLodPolicy.PixelsPerUnit(viewport) * wallLodReference;
        blueWallLod?.Update(pixels, strategic, blueWallSpill);
        redWallLod?.Update(pixels, strategic, redWallSpill);
    }

    internal ObstacleRectangle[] ReadAuthoredWalls(bool groundForPlay = false, bool updateVisuals = false)
    {
        var walls = new List<ObstacleRectangle>();
        var authored = GetNodeOrNull<Node3D>("Obstacles");

        var terrain = groundForPlay ? GetNodeOrNull<CommandTerrain>("Terrain")?.Field : null;
        foreach (Node child in authored?.GetChildren() ?? new Godot.Collections.Array<Node>())
        {
            if (child is not MeshInstance3D mesh || mesh.Mesh is not BoxMesh) continue;
            var basis = mesh.GlobalTransform.Basis;
            if (!Mathf.IsZeroApprox(basis.X.Y) || !Mathf.IsZeroApprox(basis.X.Z) ||
                !Mathf.IsZeroApprox(basis.Y.X) || !Mathf.IsZeroApprox(basis.Y.Z) ||
                !Mathf.IsZeroApprox(basis.Z.X) || !Mathf.IsZeroApprox(basis.Z.Y))
            {
                GD.PushWarning($"Command wall '{mesh.Name}' must be axis-aligned.");
                continue;
            }

            var bounds = mesh.GlobalTransform * mesh.GetAabb();
            var wall = new ObstacleRectangle(0, 0, 0, 0)
            {
                Source = ObstacleSource.Wall,
                WorldBounds = new Rect2(ObstacleField.Xz(bounds.Position), ObstacleField.Xz(bounds.Size))
            };
            if (!wall.IsValid) continue;
            float bottom = bounds.Position.Y;
            if (groundForPlay)
            {
                Vector3 groundPosition = mesh.GlobalPosition;
                float relief = 0f;
                bottom = terrain?.FootprintHeight(wall.Min, wall.Max, out relief) ?? 0f;
                groundPosition.Y += bottom - bounds.Position.Y;
                if (relief > 0.5f) GD.PushWarning($"Command wall '{mesh.Name}' crosses uneven terrain.");
                mesh.GlobalPosition = groundPosition;
            }
            walls.Add(wall with { AirborneHeightRange = new Vector2(bottom, bottom + bounds.Size.Y) });
        }
        var paint = GetNodeOrNull<WorldPaint>("WorldPaint");
        var field = GetNodeOrNull<CommandTerrain>("Terrain")?.Field;
        var data = paint?.Data;
        var painted = CompileWalls(data?.IndustrialWallCells, data?.IndustrialWallHeight ?? 0f);
        var blue = CompileWalls(data?.BlueWallCells, data?.FactionWallHeight ?? 0f);
        var red = CompileWalls(data?.RedWallCells, data?.FactionWallHeight ?? 0f);
        walls.AddRange(painted);
        if (groundForPlay || updateVisuals) UpdateIndustrialWallViews(authored, painted);
        int neutralCount = walls.Count;
        walls.AddRange(blue);
        walls.AddRange(red);
        if (groundForPlay || updateVisuals)
        {
            var toLocal = GlobalTransform.AffineInverse();
            UpdateIndustrialWallShadows(walls, field, neutralCount);
            wallLodReference = Mathf.Max(2f, data?.FactionWallHeight ?? 0f);
            UpdateFactionWallViews(blue, Factions.Blue, ref blueWallBatch, ref blueWallSpill, ref blueWallLod, walls, field, toLocal);
            UpdateFactionWallViews(red, Factions.Red, ref redWallBatch, ref redWallSpill, ref redWallLod, walls, field, toLocal);
            wallLodClock = 0;
            UpdateWallLod(0);
        }
        if (GetNodeOrNull<CommandTerrain>("Terrain") is { } commandTerrain)
            walls.AddRange(commandTerrain.CliffObstacles);
        return walls.ToArray();

        List<ObstacleRectangle> CompileWalls(IEnumerable<Vector2I> source, float height)
        {
            var result = new List<ObstacleRectangle>();
            if (source == null) return result;
            var cells = new HashSet<Vector2I>(source);
            cells.RemoveWhere(cell => !paint.Contains(cell));
            var rectangles = ObstacleCellCompiler.Merge(cells, WorldPaint.CellSize, WorldPaint.MaxWallRectangles)
                ?? System.Array.Empty<ObstacleRectangle>();
            foreach (var rectangle in rectangles)
            {
                float bottom = field?.FootprintHeight(rectangle.Min, rectangle.Max, out _) ?? 0f;
                result.Add(rectangle with { Source = ObstacleSource.Wall, AirborneHeightRange = new Vector2(bottom, bottom + height) });
            }
            return result;
        }
    }

    private void UpdateFactionWallViews(List<ObstacleRectangle> walls, byte faction, ref MultiMesh batch,
        ref MeshInstance3D spillView, ref FactionWallLod lod, List<ObstacleRectangle> occluders, TerrainHeightField terrain, Transform3D toLocal)
    {
        Color tint = Factions.Color(faction);
        if (batch == null && walls.Count > 0)
        {
            var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://WORLD/OBSTACLES/IndustrialWall.gdshader") };
            material.SetShaderParameter("faction_wall", true);
            material.SetShaderParameter("lamp_tint", tint);
            batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D
            };
            var view = new MultiMeshInstance3D { Multimesh = batch, MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            lod = new FactionWallLod(view, tint);
            AddChild(view, false, InternalMode.Back);
        }
        if (batch != null) WriteWallBatch(batch, walls);
        var spill = WallLightSpill.Build(walls, terrain, toLocal, occluders);
        if (spillView == null && spill != null)
        {
            var material = new ShaderMaterial { RenderPriority = 1,
                Shader = GD.Load<Shader>("res://WORLD/OBSTACLES/WallLightSpill.gdshader") };
            material.SetShaderParameter("spill_tint", tint);
            spillView = new MeshInstance3D { MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(spillView, false, InternalMode.Back);
        }
        if (spillView != null) spillView.Mesh = spill;
    }

    private void UpdateIndustrialWallShadows(List<ObstacleRectangle> walls, TerrainHeightField terrain, int neutralCount)
    {
        if (industrialWallShadows == null)
        {
            if (walls.Count == 0) return;
            industrialWallShadows = new MeshInstance3D
            {
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = GroundShadowMeshes.Material(0.56f)
            };
            AddChild(industrialWallShadows, false, InternalMode.Back);
        }
        Transform3D toLocal = GlobalTransform.AffineInverse();
        industrialWallShadows.Mesh = GroundShadowMeshes.ExposedWallEdges(walls, terrain, toLocal);
        var spill = WallLightSpill.Build(walls.GetRange(0, neutralCount), terrain, toLocal, walls);
        if (industrialWallSpill == null && spill != null)
        {
            industrialWallSpill = new MeshInstance3D
            {
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new ShaderMaterial
                {
                    RenderPriority = 1,
                    Shader = GD.Load<Shader>("res://WORLD/OBSTACLES/WallLightSpill.gdshader")
                }
            };
            AddChild(industrialWallSpill, false, InternalMode.Back);
        }
        if (industrialWallSpill != null) industrialWallSpill.Mesh = spill;
    }

    private void UpdateIndustrialWallViews(Node3D authored, List<ObstacleRectangle> painted)
    {
        industrialWallMaterial ??= new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/OBSTACLES/IndustrialWall.gdshader")
        };
        foreach (Node child in authored?.GetChildren() ?? new Godot.Collections.Array<Node>())
            if (child is MeshInstance3D mesh && mesh.Mesh is BoxMesh)
            {
                mesh.MaterialOverride = industrialWallMaterial;
                mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }

        if (industrialWallBatch == null)
        {
            if (painted.Count == 0) return;
            industrialWallBatch = new MultiMesh { Mesh = new BoxMesh { Size = Vector3.One }, TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
            AddChild(new MultiMeshInstance3D { Multimesh = industrialWallBatch, MaterialOverride = industrialWallMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off },
                false, InternalMode.Back);
        }
        WriteWallBatch(industrialWallBatch, painted);
    }

    private void WriteWallBatch(MultiMesh batch, List<ObstacleRectangle> painted)
    {
        if (batch.InstanceCount < painted.Count) batch.InstanceCount = painted.Count;
        for (int i = 0; i < painted.Count; i++)
        {
            var wall = painted[i];
            var height = wall.AirborneHeightRange.Value;
            Vector2 size = wall.Max - wall.Min, center = (wall.Min + wall.Max) * 0.5f;
            var dimensions = new Vector3(size.X, height.Y - height.X, size.Y);
            batch.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(dimensions),
                ToLocal(new Vector3(center.X, (height.X + height.Y) * 0.5f, center.Y))));
        }
        batch.VisibleInstanceCount = painted.Count;
    }

    public override void _Process(double delta)
    {
        UpdateWallLod(delta);
        if (units == null) return;
        if (units.Wrecks?.ConsumeObstacleChange((float)delta) == true) buildings.RefreshWreckObstacles(deferGraphs: true);
        units.Forest?.UpdateVisibility(units, (float)delta);
        deathFeedback.Advance((float)delta);
        deathRenderer.Sync(deathFeedback);
        buildings.AdvanceDefenseEffects((float)delta);
        summary.Sample(delta);
        hudClock += delta;
        selectionClock += delta;
        if (overlay.Selection.Count == 1)
        {
            overlay.SelectionSeparationGap = waves?.SeparationGap ?? 0f;
            overlay.QueueRedraw();
        }
        if (selectionClock >= 0.08)
        {
            selectionClock = 0;
            RefreshSelection();
        }
        if (hudClock < 1.0 / 3.0) return;

        hudClock = 0;
        summary.Refresh(SummaryTitle, units, waves.Projectiles.Count);
        armyBalance.RefreshCounts();
        waveHud.Refresh(waves, buildings.Citadel);
        performance.Refresh(waves, movement.ActiveCount, overlay.Selection.Count, buildings.StructureLodStats + WallLodStats);
        if (!waves.Defeat && !waves.Victory)
            foreach (var structure in buildings.Structures) structure.RefreshProductionBar();
    }

    private void RefreshSelection()
    {
        shieldRanges.RefreshShields(units, false, overlay.Selection, overlay.Building);
        bottomHud.Refresh(buildings, units, CollectionsMarshal.AsSpan(overlay.Selection), overlay.Building, overlay.Deposit);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (units == null) return;
        projectileRenderer.AdvanceEffects((float)delta);
        impactRings.Advance((float)delta);
        impactRings.AdvanceBattleGroundEffects((float)delta);
        units.Wrecks?.AdvanceCosmetic((float)delta);
        bool feedbackChanged = units.HitFeedback.Advance(units, (float)delta);
        if (units.RangedRecoil?.Active == true)
        {
            units.RangedRecoil.Advance(units, (float)delta);
            feedbackChanged = true;
        }
        if (waves.Defeat || waves.Victory)
        {
            buildings.FinishDefenseEffects((float)delta);
            impactRings.Sync(units);
            if (units.Shields?.AdvanceFlash((float)delta) == true || feedbackChanged || army.HasInfantryWalkMotion) SyncArmy();
            return;
        }
        deathFeedback.BeginTick();
        int previousCount = units.Count;
        buildings.Step((float)delta);
        bool changed = waves.Step((float)delta);
        impactRings.SampleCavalry(units, (float)delta);
        if (waves.Defeat || waves.Victory) buildings.WorkerProductionOpen = false;
        impactRings.SampleDamagedBuildings(buildings.Structures, units.Grounding?.Field, (float)delta);
        if (units.ForestCrushing?.Step((float)delta) == true) buildings.RefreshForestObstacles();
        buildings.RemoveDestroyed(impactRings);
        if (feedbackChanged || changed || previousCount != units.Count || army.HasInfantryWalkMotion) SyncArmy();
        projectileRenderer.Sync(waves.Projectiles);
        impactRings.Sync(units);
    }

    private void SyncArmy()
    {
        long start = Stopwatch.GetTimestamp();
        army.Sync();
        performance.RecordSync(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
}
