// Owns BENCH0 lifecycle and fixed-step orchestration; shared systems remain independent.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace MassiveRts;

public partial class BenchmarkArena : Node3D
{
    [Export] public BenchmarkConfig Config { get; set; } = new();
    [Export] public UnitCatalog SoldierCatalog { get; set; }
    internal const string UnitCatalogPath = "res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres";
    private const string BuildingCatalogPath = "res://WORLD/BUILDINGS/CATALOG/DefaultBuildingCatalog.tres";
    private RuntimeUnitCatalog editorCatalog;
    private DeploymentLayout editorLayout;
    private DeploymentPainter.BattleSettings editorSettings;
    private bool openInDeployment;

    internal (DeploymentLayout Layout, DeploymentPainter.BattleSettings Settings) CaptureTestSetup() =>
        (painter.Layout, ReadBattleSettings());

    // Validate against the new footprints before replacing an existing test scene.
    internal void ConfigureEditorTest(UnitCatalog drafts, DeploymentLayout previous, DeploymentPainter.BattleSettings settings)
    {
        var simulation = GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) ?? new SimulationSettings();
        editorCatalog = drafts.Compile(simulation.EffectiveMovementSpeedMultiplier);
        if (previous != null)
        {
            buildings = new RuntimeBuildingCatalog(GD.Load<BuildingCatalog>(BuildingCatalogPath),
                editorCatalog.DamageRules, editorCatalog.Projectiles);
            editorLayout = new DeploymentLayout(editorCatalog, buildings, previous.GridSize);
            editorLayout.SetLoadedObstacles(previous.Obstacles);
            foreach (var defense in previous.Defenses)
                if (!editorLayout.TryPlaceDefense(defense))
                    throw new InvalidOperationException("A test defense no longer fits the layout.");
            foreach (var soldier in previous.Placements)
                if (!editorLayout.TryPaint(soldier, out _))
                    throw new InvalidOperationException("The draft footprints overlap in this setup. Move the affected units before applying the draft.");
        }
        editorSettings = settings;
        openInDeployment = true;
    }

    private RuntimeUnitCatalog catalog;
    private float projectileLifetime;
    private Mesh[] soldierMeshes;
    private Mesh soldierShadow;
    private UnitState units;
    private SpatialGrid grid;
    private SeparationSystem separation;
    private HardSeparation hardSeparation;
    private MeleeSteering meleeSteering;
    private TrampleSystem trample;
    private DreadnaughtCombat dreadnaughts;
    private byte[] voluntaryMovement;
    private AlliedYieldSettings alliedYieldSettings;
    private ProjectileSystem projectiles;
    private DamageNumberRenderer damageNumberRenderer;
    private System.Action<Vector3, float> damageNumberSink;
    private ArmyRenderer armyRenderer;
    private ProjectileRenderer projectileRenderer;
    private ShockwaveRenderer shockwaves;
    private DeathFeedbackSystem deathFeedback;
    private UnitVisualConfig unitVisuals;
    private UnitVisualConfig battleUnitVisuals;
    private DeathEffectRenderer deathRenderer;
    private IsometricCamera camera;
    private BattlefieldWeather weather;
    private AttackRangeOverlay attackRanges, shieldRanges;
    private BenchmarkPanel panel;
    private ArmyBalanceHud armyBalanceHud;
    private DeploymentStrengthBar deploymentStrengthBar;
    private DeploymentFactory deployment;
    private int autoAttackCount;
    private GuardGroup[] guards;
    private SimulationSettings forestSettings, engagementSettings;
    private Action engagementSettingsChanged;
    private bool boundedTerrainNavigationOptIn, weaponAwareApproaches, engagementDiagnostics;
    private int[] autoAttackIds;
    private DeploymentPainter painter;
    private RuntimeBuildingCatalog buildings;
    private DefenseSystem defenseSystem;
    private StructureCombat defenseCombat;
    private DefenseRenderer defenseRenderer;
    private ObstacleField obstacles;
    private ObstacleNavigation navigation;
    private MeshInstance3D battleWalls, battleObstacleShadows, flatGround;
    private Node3D terrainMeshes;
    private TerrainHeightField terrain;
    private int groundSamples;
    private double terrainCompileMs, terrainMeshMs, groundingMs;
    private double routeBuildMs, peakRouteBuildMs;
    private int routerRefreshCount;
    private string routerRefreshReason;
    private string lastRouteTiming;
    private BenchmarkMode mode;
    private uint battleSeed;
    private const int InitialTargetsPerFrame = 512;
    private int requested, targetCount, tick, preparedTargets;
    private bool spawning, paused;
    private double accumulator, hudClock, targetingAccumulator;
    private float targetingStepSeconds, separationPushPerStep;
    private int targetingStep;
    private long skippedSteps;
    private MovementProfile movementProfile;
    private double movementMs, separationMs, gridMs, targetingMs, combatMs, projectileMs, simulationMs, renderMs;
    private int measuredFrames, measuredTicks, maxTicksInFrame;
    private int measuredSyncs, denseUploads, sparseUploads, changedWrites;
    private double worstTickMs, armyUploadMs;
    private double timeSinceArmySync;
    private bool smoothingWasEnabled;
    private static long Stamp() => Stopwatch.GetTimestamp();
    private static double Elapsed(long start) => (Stamp() - start) * 1000.0 / Stopwatch.Frequency;
    // =========================================================
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (panel != null && input is InputEventKey
            { PhysicalKeycode: Key.F6 or Key.F7, ShiftPressed: true, Pressed: true, Echo: false } captureKey)
        {
            TogglePerformanceRecording(captureKey.PhysicalKeycode == Key.F7);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventKey { PhysicalKeycode: Key.F5, ShiftPressed: true, Pressed: true, Echo: false } &&
            ToggleUnitDebug())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (panel == null || input is not InputEventKey
            { PhysicalKeycode: Key.F4, ShiftPressed: true, Pressed: true, Echo: false })
        {
            HandleTacticalHudKey(input);
            return;
        }

        CopyTerrainNavigationReport();
        GetViewport().SetInputAsHandled();
    }

    private void CopyTerrainNavigationReport()
    {
        string terrainReport = ObstacleNavigation.DescribeTerrain(obstacles, navigation, autoBattlerPaint, UseBoundedTerrainNavigation);
        DisplayServer.ClipboardSet(string.Join("\n\n", panel.CpuMetrics.Text, panel.ObstacleMetrics.Text,
            panel.EngineMetrics.Text, terrainReport, units?.Engagement?.Describe(), lastRouteTiming,
            $"Router refreshes this battle: {routerRefreshCount} · last: {routerRefreshReason ?? "—"}",
            $"Seed {battleSeed} · map width {BattleBoundary * 2:F0} · speed {BattleSpeed:F2}× · slope rectangles {autoBattlerSlopeBlockers.Length}",
            unitDebugBox?.Visible == true ? unitDebugText.Text : "", lastLoadingProfile?.Format(catalog)).Trim());
        ShowCaptureToolbarFeedback("Navigation report copied.");
        const string copied = "Performance and terrain navigation report copied.";
        if (campaignHud != null) campaignHud.Report(copied);
        else panel.Status.Text = copied;
        GD.Print(copied);
    }

    public override void _Ready()
    {
        // The selected battle rate must not mutate a resource shared by another arena.
        Config = (BenchmarkConfig)Config.Duplicate();
        TreeExiting += ClearUnitClearance;
        TreeExiting += CancelPerformanceRecording;
        var simulationSettings = GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) ?? new SimulationSettings();
        forestSettings = simulationSettings;
        engagementSettings = (SimulationSettings)simulationSettings.Duplicate();
        weaponAwareApproaches = simulationSettings.EnableAutonomousEngagement && simulationSettings.EnableWeaponAwareApproaches;
        engagementDiagnostics = simulationSettings.EnableEngagementDiagnostics;
        boundedTerrainNavigationOptIn = simulationSettings.EnableBoundedTerrainNavigation;
        float movementScale = simulationSettings.EffectiveMovementSpeedMultiplier;
        catalog = editorCatalog ?? (SoldierCatalog ?? GD.Load<UnitCatalog>(UnitCatalogPath)).Compile(movementScale);
        // Keep the distance cap implied by the authored projectile lifetime.
        projectileLifetime = Config.ProjectileLifetime / movementScale;
        unitVisuals = UnitVisualConfig.Load();
        battleUnitVisuals = (UnitVisualConfig)unitVisuals.Duplicate();
        soldierMeshes = FacetedSoldierMeshes.Create(catalog, battleUnitVisuals);
        soldierShadow = GroundShadowMeshes.Soldier();
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        Config.MaxSoldiers = Mathf.Clamp(Config.MaxSoldiers, 1000, 100000);
        Config.SpawnPerFrame = Mathf.Clamp(Config.SpawnPerFrame, 100, 10000);
        Config.TickSeconds = float.IsFinite(Config.TickSeconds)
            ? Mathf.Clamp(Config.TickSeconds, 1f / 120f, 0.1f) : 1f / 60f;
        authoredTickSeconds = Config.TickSeconds;
        requestedFrequency = PresetDebugPreferences?.Frequency ?? simulationSettings.DefaultBattleSimulationFrequency;
        Config.MaxStepsPerFrame = Mathf.Clamp(Config.MaxStepsPerFrame, 1, 5);
        Config.TargetRefreshTicks = Mathf.Clamp(Config.TargetRefreshTicks, 1, 60);
        Config.QueryCandidateLimit = Mathf.Clamp(Config.QueryCandidateLimit, 8, 1024);
        Config.MeleeAccelerationSeconds = ClampFiniteSetting(Config.MeleeAccelerationSeconds, 0.6f, 0.15f);
        Config.RangedAccelerationSeconds = ClampFiniteSetting(Config.RangedAccelerationSeconds, 0.6f, 0.32f);
        Config.CellSize = Mathf.Clamp(Config.CellSize, 2, 20);
        Config.SeparationNeighbourBudget = Mathf.Clamp(Config.SeparationNeighbourBudget, 1, 128);
        Config.SeparationMaxPushPerTick = float.IsFinite(Config.SeparationMaxPushPerTick)
            ? Mathf.Clamp(Config.SeparationMaxPushPerTick, 0.01f, 1f) : 0.35f;
        ApplyBattleFrequency();
        // Leave a small margin inside melee reach at the requested body spacing.
        float maximumGap = 0.25f;
        for (int i = 0; i < catalog.Count; i++)
        {
            ref readonly UnitStats type = ref catalog[i];
            if (!type.Ranged) maximumGap = Mathf.Min(maximumGap, Mathf.Max(0, type.Reach - type.Footprint - 0.02f));
        }
        Config.SeparationGap = Mathf.Clamp(float.IsFinite(Config.SeparationGap) ? Config.SeparationGap : 0.05f, 0, maximumGap);
        alliedYieldSettings = new AlliedYieldSettings(
            ClampFiniteSetting(Config.AlliedRangedClearanceFraction, 1f, 0.5f),
            ClampFiniteSetting(Config.AlliedRangedYieldPairCap, 0.25f, 0.06f) * correctionScale,
            ClampFiniteSetting(Config.AlliedRangedYieldMeleeShare, 1f, 0.7f),
            ClampFiniteSetting(Config.AlliedRangedExitPairCap, 0.25f, 0.06f) * correctionScale);
        Config.MaxProjectiles = Mathf.Clamp(Config.MaxProjectiles, 100, 100000);
        var benchmarkGround = (ShaderMaterial)GD.Load<ShaderMaterial>("res://WORLD/TERRAIN/RENDERING/SteelSlate.tres").Duplicate();
        benchmarkGround.SetShaderParameter("show_map_boundary", false);
        flatGround = new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(5000, 5000),
            Material = benchmarkGround } };
        AddChild(flatGround);
        camera = new IsometricCamera { StrategicZoomEnabled = true, MapOverviewEnabled = true };
        AddChild(camera); camera.Current = true;
        var authoredBuildings = GD.Load<BuildingCatalog>(BuildingCatalogPath);
        if (HasCitadelObjective)
        {
            var definitions = new Godot.Collections.Array<BuildingDefinition>(authoredBuildings.Definitions);
            definitions.Add(GD.Load<BuildingDefinition>("res://WORLD/BUILDINGS/DEFINITIONS/Citadel.tres"));
            authoredBuildings = new BuildingCatalog { Definitions = definitions };
        }
        buildings ??= new RuntimeBuildingCatalog(authoredBuildings, catalog.DamageRules, catalog.Projectiles);
        weather = new BattlefieldWeather(camera, () => BattleBoundary, (x, z) => terrain?.At(x, z) ?? 0f);
        panel = new BenchmarkPanel
        {
            Weather = weather,
            BuildSimulationFrequencyControls = SupportsSimulationFrequency && !IsEditorClashTest ? AddSimulationFrequencyControls : null,
            InitialSeparationBackend = PresetDebugPreferences?.Separation ??
                (IsEditorClashTest ? SeparationBackend.ParallelA3 : simulationSettings.DefaultSeparationBackend),
            InitialSeparationWorkers = PresetDebugPreferences?.Workers ??
                (IsEditorClashTest ? 4 : simulationSettings.DefaultSeparationWorkers),
            InitialWalkerPassOver = PresetDebugPreferences?.WalkerPassOver ??
                (IsEditorClashTest || simulationSettings.EnableTestClashWalkerPassOver),
            GetPaint = () => autoBattlerPaint,
            InitialSplatLifetime = Mathf.Clamp(float.IsFinite(unitVisuals.SplatLifetime) ? unitVisuals.SplatLifetime : 10f, 1f, 60f),
            InitialSplatFade = Mathf.Clamp(float.IsFinite(unitVisuals.SplatFadeDuration) ? unitVisuals.SplatFadeDuration : 2f, .1f, 10f),
            Catalog = catalog, Buildings = buildings, AutoBattlerPlaytest = autoBattlerPlaytestMap != null,
            CircleMeshToggle = CreateCircleMeshToggle(),
            InitialDarkness = Mathf.RoundToInt(StartingDarkness),
            InitialDarknessDetection = loadedClashPreset?.Setup.Environment.DarknessDetection ??
                autoBattlerPlaytestMap?.LevelSettings?.DarknessAffectsDetection ?? false,
            ElevationDamageEnabled = Config.ElevationDamageEnabled,
            IncludeDeploymentAircraft = campaignRoster == null && aircraftRoster.Length > 0
        };
        AddChild(panel);
        if (PresetDebugPreferences is { } debug)
        {
            panel.SmoothMotion = debug.SmoothMotion;
            panel.ProjectileDamageNumbers.ButtonPressed = debug.DamageNumbers;
        }
        ConfigureDarkness();
        panel.ElevationDamageChanged += enabled =>
        {
            if (units != null) units.ElevationDamageEnabled = enabled;
        };
        if (campaignRoster != null)
        {
            panel.Hide();
            panel.SetProcessUnhandledKeyInput(false);
        }
        panel.CameraRotationChanged += camera.SetYawDegrees;
        panel.CameraTiltChanged += camera.SetTiltDegrees;
        panel.CameraFreeRoamChanged += enabled =>
        {
            painter?.CancelDrag();
            camera.SetFreeRoam(enabled);
        };
        attackRanges = new AttackRangeOverlay();
        AddChild(attackRanges);
        shieldRanges = new AttackRangeOverlay();
        AddChild(shieldRanges);
        // Keep the gameplay bar separate from BENCHMARK's developer panels.
        var gameplayHudLayer = new CanvasLayer { Layer = 2 };
        AddChild(gameplayHudLayer);
        if (EnableSupportTest) AddSupportControls(gameplayHudLayer);
        if (autoBattlerPlaytestMap != null)
        {
            if (campaignRoster != null) CreateTacticalHud(gameplayHudLayer);
            else AddAutoBattlerClock(gameplayHudLayer);
            if (campaignRoster == null)
            {
                towerInspection = new TowerInspection { MouseFilter = Control.MouseFilterEnum.Ignore };
                gameplayHudLayer.AddChild(towerInspection);
            }
        }
        if (tacticalHud == null)
        {
            armyBalanceHud = GD.Load<PackedScene>("res://UI/GameplayHUD/ArmyBalanceHud.tscn").Instantiate<ArmyBalanceHud>();
            gameplayHudLayer.AddChild(armyBalanceHud);
        }
        deploymentStrengthBar = new DeploymentStrengthBar { Visible = false };
        gameplayHudLayer.AddChild(deploymentStrengthBar);
        Config.ObstacleHeight = float.IsFinite(Config.ObstacleHeight) ? Mathf.Clamp(Config.ObstacleHeight, 0.2f, 8f) : 1f;
        Config.RouteSectorSize = float.IsFinite(Config.RouteSectorSize) ? Mathf.Clamp(Config.RouteSectorSize, 4f, 32f) : 12f;
        painter = new DeploymentPainter
        {
            Camera = camera, Visible = false, ObstacleHeight = Config.ObstacleHeight, ObstacleTint = Config.ObstacleTint
        };
        AddChild(painter);
        painter.Initialize(catalog, soldierMeshes, buildings);
        if (autoBattlerPlaytestMap != null && campaignRoster == null) painter.Orders.AddControls(panel.DeploymentOrderControls);
        painter.SetPlacementGridVisible(panel.ShowPlacementGrid);
        panel.PlacementGridChanged += painter.SetPlacementGridVisible;
        painter.Changed += UpdateDeploymentStatus;
        painter.EditRejected += message =>
        {
            if (campaignHud != null) campaignHud.Report(message);
            else panel.Status.Text = message + "\n" + DeploymentCount();
        };
        panel.PaintToolSelected += tool => { if (tool != 0) SelectTestAircraft(null); painter.SetPaintTool(tool); };
        panel.DefenseSelected += type => painter.DefenseType = type;
        battleWalls = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(battleWalls);
        battleObstacleShadows = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(battleObstacleShadows);
        panel.ShieldShellsChanged += enabled => armyRenderer?.SetShieldShellsVisible(enabled);
        panel.ShieldDomesChanged += enabled => defenseRenderer?.SetShieldDomesVisible(enabled);
        panel.GroundShadowsChanged += _ => ApplyArmyLighting();
        if (autoBattlerPlaytestMap == null) ConfigureBenchmarkLighting(benchmarkGround);
        if (campaignRoster == null) RefreshSavedBattles();
        panel.SpawnRequested += SpawnSelectedBattle;
        panel.SavePresetRequested += SaveBattlePreset;
        panel.ClearRequested += () =>
        {
            if (painter.Visible) { painter.Clear(); ClearTestAircraft(); }
            else if (autoBattlerPlaytestMap != null) EnterDeployment();
            else Clear();
        };
        panel.PaintRequested += EnterDeployment;
        panel.BattleRequested += StartPaintedBattle;
        panel.SaveRequested += () => panel.Status.Text = painter.Save();
        panel.LoadRequested += () => panel.Status.Text = painter.Load() + "\n" + DeploymentCount();
        panel.BrushSelected += SelectDeploymentUnit;
        panel.SoldierPaintType.ItemSelected += painter.SetSoldierPaintType;
        panel.SoldierBrushSizeChoice.ItemSelected += index =>
            painter.SoldierBrushSize = panel.SoldierBrushSizeChoice.GetItemId((int)index);
        painter.SoldierBrushSize = panel.SoldierBrushSizeChoice.GetItemId(panel.SoldierBrushSizeChoice.Selected);
        panel.FactionSelected += faction => painter.BrushFaction = faction;
        panel.PauseRequested += ToggleBattlePause;
        shockwaves = new ShockwaveRenderer();
        AddChild(shockwaves);
        damageNumberRenderer = new DamageNumberRenderer { ZIndex = 21 };
        AddChild(damageNumberRenderer);
        damageNumberRenderer.Initialize(camera);
        damageNumberSink = damageNumberRenderer.Emit;
        panel.ProjectileDamageNumbers.Toggled += enabled =>
        {
            if (enabled) return;
            if (projectiles != null) projectiles.DamageNumbers = null;
            damageNumberRenderer.Clear();
        };
        deathFeedback = new DeathFeedbackSystem(unitVisuals);
        deathRenderer = new DeathEffectRenderer();
        AddChild(deathRenderer);
        deathRenderer.Initialize(catalog, deathFeedback);
        panel.SplatTimingChanged += deathFeedback.SetSplatTiming;
        panel.DeathEffects.Toggled += enabled =>
        {
            deathFeedback.Enabled = enabled;
            if (enabled) return;
            deathFeedback.Clear();
            deathRenderer.Sync(deathFeedback);
        };
        panel.PaintSpread.ValueChanged += value => painter.SoldierBrushSpread = (float)value;
        if (openInDeployment)
        {
            if (autoBattlerPlaytestMap != null) PrepareAutoBattlerPlaytest();
            if (editorSettings != null) panel.RestoreBattleSettings(editorSettings);
            if (editorLayout != null) painter.ReplaceLayout(editorLayout);
            RestoreClashPresetDeployment();
            EnterDeployment();
            if (loadedClashPreset != null) camera.RestorePresetView(loadedClashPreset.Setup.Camera);
            if (naturalSlopeLoadError != null)
            {
                panel.Status.Text = naturalSlopeLoadError;
                campaignHud?.Report(naturalSlopeLoadError);
            }
        }
        else Spawn();
    }
    // =========================================================
    private void Clear() => Clear(keepBattleLoading: false);

    private void Clear(bool keepBattleLoading)
    {
        StopPerformanceRecording();
        movementExperiments?.EndBattle();
        RefreshMovementExperimentStatus();
        if (!keepBattleLoading)
        {
            lastLoadingProfile = null;
            ResetBattleLoading();
        }
        weather?.Lightning.ClearStrike();
        AudioManager.Instance?.StopOwnedBy(this);
        ResetSupport();
        acceptedMedalCommands = 0;
        medalBlueStartingRating = medalEnemyStartingRating = 0;
        generatedMixedRoster = false;
        armyBalanceHud?.Reset();
        tacticalHud?.Reset();
        battleSpeedIndex = 1;
        ShowAutoBattlerClock(false);
        ClearLiveCommands();
        campaignBattleRunning = false;
        if (airSquadron != null)
        {
            RemoveChild(airSquadron);
            airSquadron.QueueFree();
            airSquadron = null;
        }
        ClearReserveMarch(redWave);
        blueWave = redWave = null;
        if (dreadnaughts != null)
        {
            RemoveChild(dreadnaughts);
            dreadnaughts.QueueFree();
            dreadnaughts = null;
        }
        guards = null;
        autoAttackIds = null;
        autoAttackCount = 0;
        shockwaves.Clear();
        if (projectiles != null) projectiles.DamageNumbers = null;
        damageNumberRenderer?.Clear();
        deathFeedback.Clear();
        deathRenderer.Sync(deathFeedback);
        towerInspection?.Clear();
        defenseSystem = null;
        offenseCitadel = null;
        offenseBattleEnded = false;
        defenseCombat = null;
        if (defenseRenderer != null)
        {
            RemoveChild(defenseRenderer);
            defenseRenderer.QueueFree();
            defenseRenderer = null;
        }
        if (terrainMeshes != null)
        {
            RemoveChild(terrainMeshes);
            terrainMeshes.QueueFree();
            terrainMeshes = null;
        }
        terrain = null;
        flatGround.Visible = autoBattlerPlaytestMap == null;
        if (armyRenderer != null) { RemoveChild(armyRenderer); armyRenderer.QueueFree(); armyRenderer = null; }
        if (projectileRenderer != null) { RemoveChild(projectileRenderer); projectileRenderer.QueueFree(); projectileRenderer = null; }
        if (units?.Wrecks is { } wrecks)
        {
            RemoveChild(wrecks);
            wrecks.QueueFree();
        }
        if (units?.ForestCrushing != null) autoBattlerPaint?.RebuildForest();
        WreckField.RestoreAuthoringPreview(autoBattlerPlaytestMap);
        routerRefreshCount = connectivityInvalidations = 0;
        retiredConnectivity = default;
        retiredCorridors = default;
        corridorAttemptRequested = false;
        connectivityAttemptRequested = false;
        routerRefreshReason = lastRouteTiming = null;
        baseMovementObstacles = obstacles = null; navigation = null; battleWalls.Mesh = null; battleObstacleShadows.Mesh = null;
        meleeSteering = null;
        units = null; projectiles = null; grid = null; separation = null; hardSeparation = null; trample = null; voluntaryMovement = null; deployment = null; spawning = false;
        targetingAccumulator = 0; targetingStep = 0;
        accumulator = 0; tick = 0; preparedTargets = 0; skippedSteps = 0; paused = false; panel.PauseButton.Text = "Pause";
        timeSinceArmySync = 0; smoothingWasEnabled = false;
        panel.Summary.ResetSamples(); ResetTimings(); panel.Status.Text = "Cleared";
        UpdateMovementRecordingStatus();
        RefreshSimulationFrequencyStatus();
    }
    private void Spawn()
    {
        Clear();
        SetDeploymentEditing(false);
        requested = panel.RequestedCount; targetCount = Mathf.Min(requested, Config.MaxSoldiers);
        mode = (BenchmarkMode)panel.ModeChoice.Selected;
        if (panel.TerrainChoice.Selected == 1) PreparePlateau();
        if (panel.TestWall.ButtonPressed)
        {
            // Keep the preset wall on the flat plain when the plateau is active.
            int wallX = terrain == null ? -2 : -6;
            var wall = new ObstacleField(new[] { new ObstacleRectangle(wallX, -12, 4, 24) { Source = ObstacleSource.Wall } });
            SetBattleObstacles(wall, ObstacleRenderer.Build(wall, Config.ObstacleHeight, Config.ObstacleTint));
        }
        units = CreateUnitState();
        if (mode is BenchmarkMode.Melee or BenchmarkMode.Ranged) SetBattleSpatialGrid(new SpatialGrid(targetCount, Config.CellSize, profileTargeting: true));
        ApplyDarknessDetection();
        projectiles = new ProjectileSystem(Config.MaxProjectiles, catalog.Projectiles, projectileLifetime);
        Deployment chosenLayout = (Deployment)panel.LayoutChoice.Selected;
        generatedMixedRoster = chosenLayout == Deployment.MixedRoster && autoBattlerPlaytestMap == null;
        deployment = new DeploymentFactory(targetCount, (ulong)panel.Seed.Value, chosenLayout, mode, (float)panel.RangedPercent.Value / 100);
        spawning = true;
        camera.Frame(chosenLayout >= Deployment.LayeredRanks
            ? Mathf.Sqrt(targetCount) * 7f + 180f
            : Mathf.Sqrt(targetCount / 2f) * 4f + (chosenLayout == Deployment.DistributedBattlefield ? 350f : 80f));
    }
    private void PreparePlateau()
    {
        float rise = float.IsFinite(Config.PlateauRise) ? Mathf.Clamp(Config.PlateauRise, 0.5f, 8f) : 4f;
        float shoulder = float.IsFinite(Config.PlateauShoulder) ? Mathf.Clamp(Config.PlateauShoulder, 16f, 64f) : 20f;
        shoulder = Mathf.Max(shoulder, 3f * rise);
        long start = Stamp();
        terrain = PlateauScenario.Create(rise, shoulder);
        terrainCompileMs = Elapsed(start);
        start = Stamp();
        terrainMeshes = TerrainRenderer.Build(terrain, rise, 2500f);
        AddChild(terrainMeshes);
        if (RealBenchmarkShadows) RefreshBenchmarkGroundLighting();
        flatGround.Visible = false;
        terrainMeshMs = Elapsed(start);
    }

    private UnitState CreateUnitState(uint? seed = null)
    {
        ApplyBattleFrequency(preparingBattle: true);
        engagementSettings = (SimulationSettings)forestSettings.Duplicate();
        weaponAwareApproaches = engagementSettings.UseWeaponAwareEngagement;
        engagementDiagnostics = engagementSettings.EnableEngagementDiagnostics;
        engagementSettingsChanged?.Invoke();
        int capacity = targetCount + ReserveCapacity;
        if (capacity == 0 && BlueAircraftCount + RedAircraftCount > 0) capacity = 1;
        battleSeed = seed ?? (uint)panel.Seed.Value;
        var feedback = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged
            ? new HitFeedbackSystem(capacity, Config.HitFeedback ?? new HitFeedbackSettings())
            : null;
        var recoil = (mode is BenchmarkMode.Ranged or BenchmarkMode.Melee) && catalog.HasRangedRecoil
            ? new RangedRecoilSystem(capacity) : null;
        WreckField wrecks = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged ? WreckField.Create(this, catalog, terrain) : null;
        shockwaves.ConfigureGroundEffects(autoBattlerPlaytestMap?.LevelSettings?.SmokeWind ?? MuzzleSmoke.DefaultWind, autoBattlerPaint);
        if (wrecks != null) wrecks.FireEffects = shockwaves;
        return new UnitState(capacity, catalog, feedback, terrain, recoil)
        {
            CarryPrimaryCooldownRemainder = usingSim30,
            WalkerPassOverRequested = IsEditorClashTest && panel.RequestedWalkerPassOver,
            EngagementFastPaths = engagementSettings.UseEngagementFastPaths,
            EngagementCurrentShotPrediction = engagementSettings.UseWeaponAwareEngagement && engagementSettings.EnableEngagementCurrentShotPrediction,
            EngagementIndirectArcPrediction = engagementSettings.UseWeaponAwareEngagement && engagementSettings.EnableEngagementIndirectArcPrediction,
            Engagement = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged ? EngagementPlanner.Create(engagementSettings, Config.TickSeconds) : null,
            ArmyStatistics = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged ? new UnitState.ArmyTotals[Factions.Count] : null,
            Morale = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged ? new BattleMorale(battleSeed) : null,
            VeterancyEnabled = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged,
            CircleUsesFacing = unitVisuals.UseCircleRobotMesh,
            ElevationDamage = Config.ElevationDamage,
            ElevationDamageEnabled = panel.ElevationDamageEnabled,
            Wrecks = wrecks,
            DeathFeedback = mode is BenchmarkMode.Melee or BenchmarkMode.Ranged ? deathFeedback : null
        };
    }

    private void SetDeploymentEditing(bool editing)
    {
        painter.CancelDrag();
        CancelBlueDisruptorLine();
        painter.Visible = editing;
        RefreshClashPresetControls();
        panel.EditingDeployment = editing;
        deploymentStrengthBar.Visible = editing && campaignRoster == null;
        if (deploymentStrengthBar.Visible) deploymentStrengthBar.Refresh(painter.Layout);
    }

    private string DeploymentCount() => autoBattlerPlaytestMap != null
        ? $"Blue: {painter.Layout.Placements.Count:N0} deployed · No roster cap\nEnemy forces: {autoBattlerEnemies.Length:N0} units · {autoBattlerDefenses.Count(defense => !buildings[defense.Type].ProximityMine)} defenses"
        : $"Painted {painter.Layout.Placements.Count:N0} • " +
        $"{painter.Layout.Obstacles.Field?.RectangleCount ?? 0} wall rectangles • {painter.Layout.Defenses.Count} defenses";

    private void SetBattleObstacles(ObstacleField field, Mesh mesh, bool measureField = true)
    {
        long fieldStart = measureField && recording != null ? Stamp() : 0;
        baseMovementObstacles = field;
        obstacles = units?.Wrecks?.Combine(field, BattleBoundary) ?? field;
        obstacles?.ResetCounters();
        if (fieldStart != 0) recording.Details.FieldMs += Elapsed(fieldStart);
        ConnectCaptureFields();
        battleWalls.Mesh = mesh;
        battleObstacleShadows.Mesh = GroundShadowMeshes.Obstacles(field, Config.ObstacleHeight);
    }
    private void UpdateDeploymentStatus()
    {
        if (campaignHud != null) UpdateCampaignDeployment();
        else panel.Status.Text = DeploymentCount();
        if (deploymentStrengthBar.Visible) deploymentStrengthBar.Refresh(painter.Layout);
    }

    private void EnterDeployment()
    {
        if (painter.Visible) return;
        if (autoBattlerPlaytestMap != null) SetDarkness(StartingDarkness);
        Clear();
        SetDeploymentEditing(true);
        if (autoBattlerPlaytestMap != null)
        {
            autoBattlerForest?.ResetVisibility();
            autoBattlerPlaytestPreview.Show();
            ShowAircraftPreviews(true);
            autoBattlerPlaytestMap.FrameOpening(camera);
        }
        else camera.Frame(100);
        UpdateDeploymentStatus();
        missionDialogue?.BeginAttempt();
    }

    public override void _ExitTree()
    {
        RememberClashDebugPreferences();
        ResetBattleLoading();
        AudioManager.Instance?.StopOwnedBy(this);
    }

    private const string SavedBattlesDirectory = "user://benchmark_presets";

    private DeploymentPainter.BattleSettings ReadBattleSettings()
    {
        var orders = new GuardOrder[Factions.Count];
        for (int faction = 0; faction < orders.Length; faction++) orders[faction] = panel.OrderFor(faction);
        return new DeploymentPainter.BattleSettings((int)panel.Seed.Value, orders, (float)panel.GuardRadius.Value);
    }

    private void RefreshSavedBattles(string selectedFile = "")
    {
        var choice = panel.SavedBattleChoice;
        choice.Clear();
        choice.AddItem("Generated battle");
        var files = DirAccess.DirExistsAbsolute(ProjectSettings.GlobalizePath(SavedBattlesDirectory))
            ? DirAccess.GetFilesAt(SavedBattlesDirectory) : Array.Empty<string>();
        int selected = 0;
        foreach (string file in files)
        {
            if (!file.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
            int index = choice.ItemCount;
            choice.AddItem(file[..^5]);
            choice.SetItemMetadata(index, file);
            if (file == selectedFile) selected = index;
        }
        choice.Select(selected);
    }

    private void SaveBattlePreset()
    {
        string name = panel.PresetName.Text.Trim();
        if (name.Length == 0 || name == "Generated battle")
        {
            panel.Status.Text = "Enter a distinct preset name.";
            return;
        }
        foreach (char character in name)
        {
            if (char.IsLetterOrDigit(character) || character is ' ' or '-' or '_') continue;
            panel.Status.Text = "Use letters, numbers, spaces, hyphens or underscores in preset names.";
            return;
        }
        if (painter.Layout.Placements.Count == 0)
        {
            panel.Status.Text = "Paint soldiers before saving a battle preset.";
            return;
        }
        Error directoryError = DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(SavedBattlesDirectory));
        if (directoryError != Error.Ok)
        {
            panel.Status.Text = $"Could not open preset storage ({directoryError}).";
            return;
        }
        string file = name + ".json";
        string destination = $"{SavedBattlesDirectory}/{file}";
        if (FileAccess.FileExists(destination))
        {
            panel.Status.Text = "A preset already has that name. Choose another name.";
            return;
        }
        string temporary = destination + ".tmp";
        string message = painter.Save(temporary, ReadBattleSettings());
        if (message != "Deployment saved.")
        {
            panel.Status.Text = message;
            return;
        }
        Error result = DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(temporary), ProjectSettings.GlobalizePath(destination));
        if (result != Error.Ok)
        {
            panel.Status.Text = $"Could not save preset ({result}).";
            return;
        }
        RefreshSavedBattles(file);
        panel.Status.Text = $"Saved battle preset: {name}";
    }

    private void SpawnSelectedBattle()
    {
        var choice = panel.SavedBattleChoice;
        if (choice.Selected <= 0)
        {
            Spawn();
            return;
        }
        string file = choice.GetItemMetadata(choice.Selected).AsString();
        string message = painter.ReadDeployment($"{SavedBattlesDirectory}/{file}", out var layout, out var settings);
        if (layout == null || settings == null)
        {
            panel.Status.Text = layout == null ? message : "Saved battle settings are missing.";
            return;
        }
        StartPaintedBattle(layout, settings, ObstacleRenderer.Build(layout.Obstacles.Field, Config.ObstacleHeight, Config.ObstacleTint));
    }

    private void StartPaintedBattle() => StartPaintedBattle(painter.Layout, ReadBattleSettings(), painter.ObstacleMesh);

    private void StartPaintedBattle(DeploymentLayout layout, DeploymentPainter.BattleSettings settings, Mesh wallMesh)
    {
        if (BattleLoading) return;
        if (naturalSlopeLoadError != null) { ReportStartError(naturalSlopeLoadError); return; }
        bool profileStartup = forestSettings.EnableBattleLoadingProfiling;
        long snapshotStart = profileStartup ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        // Freeze authoring inputs during the staged start. Copy roster and settings
        // before yielding; layout metadata is read under the same input lock.
        settings = settings with { Orders = (GuardOrder[])settings.Orders.Clone() };
        IReadOnlyList<SoldierPlacement> placements = layout.Placements.ToArray();
        IReadOnlyList<BuildingPlacement> defenses = layout.Defenses.ToArray();
        long snapshotEnd = profileStartup ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        long reserveTicks = 0, mergeTicks = 0;
        ReserveWave plannedBlue = null, plannedRed = null;
        if (autoBattlerPlaytestMap != null)
        {
            if ((placements.Count == 0 && blueReserve.Count == 0 && BlueAircraftCount == 0) ||
                (autoBattlerEnemies.Length == 0 && autoBattlerDefenses.Count == 0 && AuthoredRedReserve == 0 && RedAircraftCount == 0))
            {
                panel.Status.Text = placements.Count == 0 ? "Paint Blue troops in the deployment area." :
                    "Add enemy troops or defenses in the Level Editor before testing.";
                return;
            }
            if ((long)placements.Count + autoBattlerEnemies.Length + AuthoredRedReserve +
                blueReserveCount > Config.MaxSoldiers)
            {
                ReportStartError("Starting troops and reinforcements exceed soldier capacity.");
                return;
            }
            long reserveStart = profileStartup ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (!PrepareReserveWaves(out string error))
            {
                blueWave = redWave = null;
                ReportStartError(error);
                return;
            }
            if (profileStartup) reserveTicks = System.Diagnostics.Stopwatch.GetTimestamp() - reserveStart;
            long mergeStart = profileStartup ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            plannedBlue = blueWave;
            plannedRed = redWave;
            placements = placements.Concat(autoBattlerEnemies).ToArray();
            defenses = autoBattlerDefenses.ToArray();
            if (profileStartup) mergeTicks = System.Diagnostics.Stopwatch.GetTimestamp() - mergeStart;
        }
        int factionMask = 0;
        bool ranged = false;
        foreach (SoldierPlacement placement in placements)
        {
            factionMask |= 1 << placement.Faction;
            ranged |= catalog[placement.Type].Ranged || placement.Type == RuntimeUnitCatalog.Dreadnaught;
        }
        if (plannedBlue != null) factionMask |= 1 << Factions.Blue;
        if (plannedRed != null) factionMask |= 1 << Factions.Red;
        ranged |= plannedBlue?.Soldiers.Any(soldier => catalog[soldier.Type].Ranged || soldier.Type == RuntimeUnitCatalog.Dreadnaught) == true ||
            plannedRed?.Soldiers.Any(soldier => catalog[soldier.Type].Ranged || soldier.Type == RuntimeUnitCatalog.Dreadnaught) == true;
        foreach (var defense in defenses) factionMask |= 1 << defense.Faction;
        if (BlueAircraftCount > 0) factionMask |= 1 << Factions.Blue;
        if (RedAircraftCount > 0) factionMask |= 1 << Factions.Red;
        if ((placements.Count == 0 && plannedBlue == null && plannedRed == null && BlueAircraftCount + RedAircraftCount == 0) ||
            System.Numerics.BitOperations.PopCount((uint)factionMask) < 2)
        {
            panel.Status.Text = "Place soldiers and at least two teams.\n" + DeploymentCount();
            return;
        }
        if ((HasCitadelObjective || autoBattlerPlaytestMap?.AutoBattlerRules?.MultiFactionDeployment == true) && campaignMapError != null) { ReportStartError(campaignMapError); return; }
        lastLoadingProfile = null;
        loadingAttempt++;
        if (profileStartup)
        {
            long accepted = System.Diagnostics.Stopwatch.GetTimestamp();
            string battlefield = battleCampaignId ?? autoBattlerPlaytestMap?.SceneFilePath;
            var movement = movementExperiments?.Requested;
            loadingProfile = new BattleLoadingProfile(accepted,
                $"Map {BattleBoundary * 2:0} × {BattleBoundary * 2:0} · battle seed {settings.Seed} · {(
                    string.IsNullOrEmpty(battlefield) ? "battlefield ID unavailable" : battlefield)} · arena attempt {loadingAttempt}\n" +
                $"Starting aircraft Blue/Red {BlueAircraftCount}/{RedAircraftCount} · bounded routing {UseBoundedTerrainNavigation} · shared routes {forestSettings.EnableSharedRouteReuse} · independent scheduling {forestSettings.EnableIndependentRouteScheduling} · corridor/waypoint reuse {panel.ReuseCorridors}/{panel.ReuseWaypoints}\n" +
                $"Movement experiment requests · master {movement?.Master == true} · PROD1 {movement?.Clearance == true} · PROD4 {movement?.Separation == true} · PROD2 {movement?.Corridors == true} · clearance verification {movement?.Verify == true} · separation {panel.Separation}",
                catalog.Count);
            loadingProfile.BeginSlice(accepted);
            loadingProfile.Add("Deployment validation/checks (pre-acceptance)", accepted - snapshotEnd - reserveTicks - mergeTicks);
            loadingProfile.Add("Deployment input snapshot (pre-acceptance)", snapshotEnd - snapshotStart + mergeTicks);
            if (autoBattlerPlaytestMap != null) loadingProfile.Add("Reserve preparation (pre-acceptance)", reserveTicks);
            foreach (var placement in placements) loadingProfile.Deployed[placement.Faction, placement.Type]++;
            if (plannedBlue != null)
                foreach (var placement in plannedBlue.Soldiers) loadingProfile.Reserve[placement.Faction, placement.Type]++;
            if (plannedRed != null)
                foreach (var placement in plannedRed.Soldiers) loadingProfile.Reserve[placement.Faction, placement.Type]++;
        }
        bool prepareCorridors = movementExperiments?.WantsCorridors == true;
        if (navigationPreparationRequested || terrainConnectivityRequested || prepareCorridors)
        {
            navigationPreparation = new NavigationPreparation(catalog.Count, navigationPreparationAll,
                navigationPreparationRequested, terrainConnectivityRequested, prepareCorridors, forestSettings);
            navigationPreparation.Count(placements, plannedBlue, plannedRed);
        }
        long ordersStart = LoadingStamp();
        var orders = settings.Orders;
        if (IsOffense)
        {
            orders = (GuardOrder[])orders.Clone();
            orders[Factions.Red] = GuardOrder.Return;
        }
        var openingOverlay = autoBattlerPlaytestMap != null && ReferenceEquals(layout, painter.Layout) ? painter.Orders : null;
        var redOrders = autoBattlerPlaytestMap?.AutoBattlerRules?.ReadRedOrders();
        DeploymentOrderOverlay.Order RedOrder(SoldierPlacement placement) =>
            redOrders?.GetValueOrDefault(AutoBattlerRules.RedOrderKey(placement.Position()));
        DeploymentOrderOverlay.Order OrderFor(SoldierPlacement placement)
        {
            var order = placement.Faction == Factions.Red ? RedOrder(placement) : openingOverlay?.For(placement);
            return order?.Mode == DeploymentOrderOverlay.Behavior.OpeningOrder ? order : null;
        }
        bool HardGuard(SoldierPlacement placement) => IsOffense && placement.Faction == Factions.Red &&
            RedOrder(placement)?.Mode == DeploymentOrderOverlay.Behavior.HardGuard;
        bool AutoAttack(SoldierPlacement placement) =>
            orders[placement.Faction] == GuardOrder.AutoAttack || OrderFor(placement) != null ||
            (IsOffense && placement.Faction == Factions.Red && RedOrder(placement)?.Mode == DeploymentOrderOverlay.Behavior.AutoAttack);
        var snapshot = new SoldierPlacement[placements.Count];
        int attackerCount = 0;
        foreach (SoldierPlacement placement in placements)
            if (AutoAttack(placement))
                snapshot[attackerCount++] = placement;

        LoadingPhase("Army snapshot and opening orders", ordersStart);
        BeginBattleLoading(snapshot.Length, () =>
        {
            long phase = LoadingStamp();
            Clear(keepBattleLoading: true);
            LoadingPhase("Previous battle cleanup", phase);
            phase = LoadingStamp();
            blueWave = plannedBlue;
            redWave = plannedRed;
            reserveClock = 0;
            SetDeploymentEditing(false);
            requested = targetCount = snapshot.Length;
            autoAttackCount = attackerCount;
            if (attackerCount < snapshot.Length)
            {
                var guardGroups = new List<GuardGroup>();
                int next = attackerCount;
                for (int faction = 0; faction < Factions.Count; faction++)
                {
                    GuardOrder order = orders[faction];
                    if (order == GuardOrder.AutoAttack || (IsOffense && faction == Factions.Red)) continue;
                    int start = next;
                    foreach (SoldierPlacement placement in placements)
                        if (placement.Faction == faction && !AutoAttack(placement) && !HardGuard(placement)) snapshot[next++] = placement;
                    if (start < next)
                        guardGroups.Add(new GuardGroup(start, next, snapshot, settings.GuardRadius, order));
                }
                if (IsOffense)
                {
                    var defenders = placements.Where(placement => placement.Faction == Factions.Red && !AutoAttack(placement));
                    foreach (var group in defenders.GroupBy(placement =>
                    {
                        var authored = RedOrder(placement);
                        var after = authored?.After ?? DeploymentOrderOverlay.AfterCombat.StayStill;
                        return (Hard: HardGuard(placement), After: after,
                            Squad: after == DeploymentOrderOverlay.AfterCombat.AutoFight ? authored : null);
                    }))
                    {
                        int start = next;
                        foreach (var placement in group) snapshot[next++] = placement;
                        var behavior = group.Key.After switch
                        {
                            DeploymentOrderOverlay.AfterCombat.ReturnToSpawn => GuardOrder.Return,
                            DeploymentOrderOverlay.AfterCombat.AutoFight => GuardOrder.Counterattack,
                            _ => GuardOrder.Hold
                        };
                        guardGroups.Add(new GuardGroup(start, next, snapshot, group.Key.Hard ? 6f : 12f,
                            behavior, hardGuard: group.Key.Hard, offense: true));
                    }
                }
                guards = guardGroups.ToArray();
            }
            LoadingPhase("Army composition and guard groups", phase);
            phase = LoadingStamp();
            mode = ranged ? BenchmarkMode.Ranged : BenchmarkMode.Melee;
            if (autoBattlerPlaytestMap == null) SetBattleObstacles(layout.CollisionField, wallMesh);
            else
            {
                autoBattlerPlaytestPreview.Hide();
                ShowAircraftPreviews(false);
                terrain = autoBattlerPlaytestMap.GetNodeOrNull<CommandTerrain>("Terrain")?.Field;
            }
            LoadingPhase("Battlefield binding / base obstacle setup", phase);
            phase = LoadingStamp();
            if (defenses.Count > 0)
            {
                defenseRenderer = new DefenseRenderer();
                AddChild(defenseRenderer);
                defenseRenderer.SetShieldDomesVisible(panel.ShowShieldDomes && panel.ShieldsEnabled);
                defenseRenderer.Initialize(defenses, buildings, Config.ObstacleHeight, battle: true, terrain: terrain);
                defenseSystem = new DefenseSystem(defenses, buildings, Config.ObstacleHeight, defenseRenderer, catalog.DamageRules, layout.Obstacles.Field, terrain);
            }
            if (HasCitadelObjective && defenseSystem != null && offenseCitadelSlot >= 0 && offenseCitadelSlot < defenseSystem.Structures.Count)
                offenseCitadel = defenseSystem.Structures[offenseCitadelSlot];
            LoadingPhase("Structures and defense visuals", phase);
            phase = LoadingStamp();
            units = CreateUnitState((uint)settings.Seed);
            LoadingPhase("Unit arrays and simulation state", phase);
            phase = LoadingStamp();
            units.ForestCrushing = ForestCrushing.Create(autoBattlerForest, forestSettings, BattleBoundary);
            LoadingPhase("Forest and dense forest preparation", phase);
            if (autoBattlerPlaytestMap != null) RefreshAutoBattlerFields(profileStartup: true);
            phase = LoadingStamp();
            if (autoBattlerPlaytestMap != null && units.Wrecks is { } authoredWrecks)
            {
                authoredWrecks.SeedAuthored(autoBattlerPlaytestMap, terrain);
                obstacles = authoredWrecks.Combine(baseMovementObstacles, BattleBoundary);
                LoadingPhase("Authored wrecks and combined movement field", phase);
            }
            phase = LoadingStamp();
            if (autoBattlerPlaytestMap != null && (openingOverlay != null || redOrders?.Count > 0))
                units.OpeningOrders = OpeningOrders.Create(snapshot, attackerCount, OrderFor, autoBattlerPlaytestMap.MapSize * 0.5f, catalog);
            if (campaignHud != null && (CampaignCatalog.IsSkirmish(battleCampaignId)
                    ? Config.SkirmishDeploymentTargetPriority : Config.MissionDeploymentTargetPriority))
                for (int id = 0; id < snapshot.Length; id++)
                    if (snapshot[id].Faction == Factions.Blue)
                    {
                        units.SetTargetPriority(id, layout.TargetPriority(snapshot[id]));
                        // Target arrays start zeroed before the spawn pass. No target exists yet.
                        units.Target[id] = -1;
                        units.SetTagTargeting(id, layout.TagTargetingFor(snapshot[id]));
                    }
            defenseSystem?.RegisterStructureDomes(units);
            units.Forest = autoBattlerForest;
            units.MarshCells = autoBattlerPaint?.MarshCells;
            units.Geothermal = GeothermalHazards.Create(autoBattlerPlaytestMap, units);
            units.RoadCells = autoBattlerPaint?.RoadCells;
            units.RoadSpeedMultiplier = autoBattlerPaint?.RoadSpeedMultiplier ?? 1f;
            units.Barricades = autoBattlerPaint?.BuildBarricades();
            units.HeavyRubbleCells = autoBattlerPaint?.HeavyRubbleCells;
            units.HeavyRubbleSpeed = autoBattlerPaint?.HeavyRubbleSpeed ?? 0.75f;
            var redTraps = autoBattlerPlaytestMap?.AutoBattlerRules.RedDisruptorCells;
            if (redTraps != null && (redTraps.Count > 0 || blueDisruptors.Count > 0))
                units.Disruptors = new DisruptorGrid(blueDisruptors, redTraps);
            if (defenseSystem != null) defenseCombat = new StructureCombat(units, defenseSystem.Structures);
            if (!usingSim30) movementExperiments?.PrepareMovementInputs(units);
            LoadingPhase("Terrain effects, opening orders and combat setup", phase);
            phase = LoadingStamp();
            SetBattleSpatialGrid(new SpatialGrid(units.Position.Length, Config.CellSize, profileTargeting: campaignRoster == null));
            ApplyDarknessDetection();
            LoadingPhase("Spatial grid and darkness setup", phase);
            phase = LoadingStamp();
            projectiles = new ProjectileSystem(Config.MaxProjectiles, catalog.Projectiles, projectileLifetime);
            LoadingPhase("Projectile simulation state", phase);
            phase = LoadingStamp();
            // Resolve the same heading used in the placement preview only after
            // opening-order and targeting lookups have consumed the original placement keys.
            // Authored enemy headings and ordinary benchmark deployments are unchanged.
            if (autoBattlerPlaytestMap != null)
                for (int id = 0; id < snapshot.Length; id++)
                    if (snapshot[id].Faction == Factions.Blue)
                        snapshot[id] = snapshot[id] with { AuthoredFacing = painter.FacingFor(snapshot[id]) };
            deployment = new DeploymentFactory(snapshot, (ulong)settings.Seed);
            LoadingPhase("Deployment headings and spawn factory", phase);
            spawning = true;
        });

        void ReportStartError(string message)
        {
            panel.Status.Text = message;
            campaignHud?.Report(message);
        }
    }

    // =========================================================
    public override void _Process(double delta)
    {
        var startup = loadingProfile;
        startup?.BeginFrame();
        if (AdvancePendingBattleStart())
        {
            startup?.EndFrame();
            return;
        }
        // Decide once before SIM60 steps; no camera or string work at wide zoom.
        if (damageNumberRenderer != null)
        {
            bool accept = damageNumberRenderer.BeginFrame((float)delta,
                panel.ProjectileDamageNumbers.ButtonPressed, paused, !spawning && projectileRenderer != null);
            if (projectiles != null) projectiles.DamageNumbers = accept ? damageNumberSink : null;
        }
        AdvanceLiveCommandUi(delta);
        if (!paused && !spawning && units?.Wrecks?.ConsumeObstacleChange((float)delta) == true)
        {
            long fieldStart = recording == null ? 0 : Stamp();
            obstacles = units.Wrecks.Combine(baseMovementObstacles, BattleBoundary);
            if (fieldStart != 0) recording.Details.FieldMs += Elapsed(fieldStart);
            ConnectCaptureFields();
            RebuildBattleNavigation(deferGraphs: true, reason: "wreck obstacles changed");
        }
        // Also handles an empty battlefield or a terminal objective left by the preceding frame.
        if (!spawning && offenseCitadel != null && !offenseBattleEnded) TryFinishOffense();
        if (!paused) weather.Advance((float)delta);
        weather.Lightning.Advance((float)delta, paused);
        camera.StrategicMapSize = BattleBoundary * 2f;
        units?.Forest?.UpdateVisibility(units, (float)delta);
        if (obstacles != null) obstacles.ProfileQueries = panel.ProfileObstacles;
        if (navigation != null)
        {
            navigation.ReuseCorridors = panel.ReuseCorridors;
            navigation.ReuseWaypoints = panel.ReuseWaypoints;
        }
        panel.Summary.Sample(delta);
        bool finishingCrashEffects = airSquadron?.HasCrashAftermath == true &&
            (offenseBattleEnded || (campaignHud != null && !campaignBattleRunning));
        if (!paused || finishingCrashEffects)
        {
            shockwaves.Advance((float)delta);
            airSquadron?.AdvanceCrashEffects((float)delta);
        }
        if (!paused)
        {
            deathFeedback.Advance((float)delta);
            defenseRenderer?.Advance((float)delta);
        }
        if (spawning)
        {
            try
            {
                startup?.BeginSlice();
                if (!AdvanceSpawning()) return;
            }
            catch (Exception error) when (BattleLoading)
            {
                FailBattleLoading(error);
                return;
            }
            finally
            {
                startup?.EndSlice();
                startup?.EndFrame();
            }
        }
        else if (units != null && !paused && mode != BenchmarkMode.RenderingOnly && (units.Alive > 0 || projectiles.Count > 0 || ReservesPending || airSquadron != null || battleSupport?.Active == true))
        {
            if (navigation != null)
            {
                navigation.Connectivity?.BeginFrame();
                SampleCaptureQueue();
                if (navigation.QueueDepth == 0) navigation.AdvanceFrame();
                else
                {
                    long routeStart = Stamp();
                    using (new DeepMovementCapture.Scope(recording?.Deep, DeepMovementCapture.Caller.Routing, tick))
                        navigation.BuildQueuedRoutes();
                    double routeElapsed = Elapsed(routeStart);
                    routeBuildMs += routeElapsed;
                    peakRouteBuildMs = Math.Max(peakRouteBuildMs, routeElapsed);
                }
            }
            bool smooth = panel.SmoothMotion && panel.Separation != SeparationMode.Hard;
            if (!smooth && smoothingWasEnabled) armyRenderer.ClearPoseHistory();
            accumulator += delta * BattleSpeed;
            timeSinceArmySync += delta;
            int steps = 0;
            while (!offenseBattleEnded && accumulator >= Config.TickSeconds && steps < Config.MaxStepsPerFrame * Mathf.CeilToInt(BattleSpeed))
            {
                var capture = recording;
                long captureTickStart = capture == null ? 0 : Stamp();
                if (autoBattlerPlaytestMap != null) autoBattlerElapsedTicks++;
                if (ReservesPending) ReleaseReserves(Config.TickSeconds);
                if (smooth)
                {
                    long snapshotStart = Stamp();
                    armyRenderer.CapturePose();
                    renderMs += Elapsed(snapshotStart);
                }
                if (airSquadron == null || units.Alive > 0 || projectiles.Count > 0 || ReservesPending)
                    Step(Config.TickSeconds);
                else
                {
                    airSquadron?.Step(Config.TickSeconds, units, grid, projectiles, shockwaves);
                    defenseSystem?.StepAir(airSquadron, projectiles, Config.TickSeconds);
                }
                if (battleSupport?.Active == true)
                    battleSupport.Step(units, grid, shockwaves, Config.TickSeconds,
                        2f * (units.MaximumTravelSpeed * Config.TickSeconds + separationPushPerStep), supportDamageType, supportDamageExtras);
                accumulator -= Config.TickSeconds;
                steps++;
                if (capture != null)
                {
                    double cost = Elapsed(captureTickStart);
                    capture.Steps++;
                    capture.TickMs += cost;
                    capture.WorstTickMs = Math.Max(capture.WorstTickMs, cost);
                    capture.Horizon.Tick(cost);
                }
                if (offenseBattleEnded) { accumulator = 0; break; }
            }
            if (accumulator >= Config.TickSeconds)
            { long skipped = (long)(accumulator / Config.TickSeconds); skippedSteps += skipped; accumulator -= skipped * Config.TickSeconds; }
            measuredTicks += steps;
            maxTicksInFrame = Math.Max(maxTicksInFrame, steps);
            // Avoid interpolated uploads at uncapped render rates when no tick ran.
            bool intermediate = smooth && armyRenderer.HasInterpolatedMotion && timeSinceArmySync >= 1.0 / 60.0 - 0.000001;
            if (steps > 0 || intermediate || (!smooth && smoothingWasEnabled))
            {
                long start = Stamp();
                float blend = smooth && !offenseBattleEnded ? (float)Math.Clamp(accumulator / Config.TickSeconds, 0.0, 1.0) : 1f;
                armyRenderer.Sync(blend);
                SyncReserveMarch();
                dreadnaughts?.SyncVisuals();
                if (steps > 0)
                {
                    projectileRenderer.Sync(projectiles);
                    airSquadron?.SyncVisuals();
                }
                timeSinceArmySync = 0;
                renderMs += Elapsed(start);
                measuredSyncs++;
                armyUploadMs += armyRenderer.UploadMilliseconds;
                denseUploads += armyRenderer.DenseUploads;
                sparseUploads += armyRenderer.SparseUploads;
                changedWrites += armyRenderer.ChangedWrites;
            }
            smoothingWasEnabled = smooth;
            shockwaves.AdvanceBattleGroundEffects(steps * Config.TickSeconds);
            units.Wrecks?.AdvanceCosmetic(steps * Config.TickSeconds);
            AdvanceAutoBattlerClock(steps);
            if (campaignHud != null)
            {
                UpdateCampaignOutcome(steps);
                missionDialogue?.Flush();
                AdvanceTacticalMinimap(delta, steps);
            }
            else if (!offenseBattleEnded && ReserveCapacity > 0)
            {
                string countdown = ReserveCountdown();
                if (panel.Status.Text != countdown) panel.Status.Text = countdown;
            }
        }
        else if (!paused && !spawning && !offenseBattleEnded)
        {
            // Standalone benchmarks can run out of simulated targets before their aftermath fades.
            shockwaves.AdvanceBattleGroundEffects((float)delta * BattleSpeed);
            units?.Wrecks?.AdvanceCosmetic((float)delta * BattleSpeed);
        }
        if (!paused)
        {
            projectileRenderer?.AdvanceEffects((float)delta);
            if (!spawning && units?.Alive == 0 && projectiles?.Count == 0)
                defenseSystem?.Step(units, null, BattleSight, null, (float)delta, -1, targetingStepSeconds);
        }
        shieldRanges.RefreshShields(units, panel.ShowShieldRadii && panel.ShieldsEnabled && !spawning);
        attackRanges.Refresh(units, camera, (panel.Separation != SeparationMode.Off || panel.StrongEnemySeparation) && units?.Alive > 1
            ? Config.SeparationGap : 0f, panel.ShowAttackRanges && !spawning);
        shockwaves.Sync(units);
        deathRenderer.Sync(deathFeedback);
        SampleCaptureFrame();
        measuredFrames++; hudClock += delta;
        if (hudClock >= 0.3)
        {
            if (recordingStatus?.IsVisibleInTree() == true) UpdateMovementRecordingStatus();
            armyBalanceHud?.RefreshCounts();
            tacticalHud?.Refresh();
            if (campaignBattleRunning && tacticalHud?.Visible == true && ReserveCapacity > 0)
                tacticalHud.SetArrivals(ReserveCountdown());
            if (campaignRoster == null || recording != null)
            {
                var engine = ReadEngineProfile();
                if (recording is { } capture) SampleCaptureEngine(capture.Details, engine);
                if (campaignRoster == null) UpdateOverlay(engine);
            }
            hudClock = 0;
            ResetTimings();
        }
    }
    // =========================================================
    // Existing spawn/target budgets are shared with non-painted benchmarks.
    private bool AdvanceSpawning()
    {
        if (units.Count < targetCount)
        {
            long phase = LoadingStamp();
            int first = units.Count;
            deployment.Append(units, Config.SpawnPerFrame);
            LoadingPhase("Soldier spawning and state initialization", phase);
            phase = LoadingStamp();
            bool valid = (obstacles == null && campaignRoster == null) || ValidateSpawn(first);
            LoadingPhase("Spawn clearance validation", phase);
            if (!valid)
            {
                if (campaignHud != null || BattleLoading)
                {
                    FinishLoadingProfile("Failed · invalid spawn clearance", captureNavigation: true);
                    var failed = lastLoadingProfile;
                    EnterDeployment();
                    lastLoadingProfile = failed;
                    ReportBattleLoadingError("A starting soldier overlaps an obstruction or the map edge. Check the authored positions or move the deployment.");
                    return false;
                }
                Clear();
                panel.Status.Text = "Spawn or march endpoint overlaps a wall or the battlefield edge.";
                return false;
            }
            panel.Status.Text = $"Preparing {units.Count:N0} / {requested:N0} soldiers";
            if (BattleLoading) ShowUnitLoadingProgress();
            if (units.Count < targetCount) return false;
            if (guards == null) autoAttackCount = units.Count;
            phase = LoadingStamp();
            grid?.Rebuild(units);
            LoadingPhase("Initial spatial grid population", phase);
        }
        if (BattleLoading && loadingStage == BattleLoadingStage.Units)
        {
            SetBattleLoadingStage(BattleLoadingStage.Targets, "Preparing initial targets…", 45,
                $"{preparedTargets:N0} / {autoAttackCount:N0} soldiers");
            return false;
        }
        if (grid != null && preparedTargets < autoAttackCount)
        {
            long phase = LoadingStamp();
            int end = Math.Min(autoAttackCount, preparedTargets + InitialTargetsPerFrame);
            grid.PrunePursuitCells = panel.PrunePursuitCells;
            CombatSystem.PrepareTargets(units, grid, preparedTargets, end,
                localOnlyFaction: HasCitadelObjective ? AssaultFaction : -1);
            LoadingPhase("Initial target acquisition", phase);
            preparedTargets = end;
            panel.Status.Text = $"Preparing targets {preparedTargets:N0} / {autoAttackCount:N0}";
            if (BattleLoading) ShowTargetLoadingProgress();
            if (preparedTargets < autoAttackCount) return false;
        }
        if (units.Count == targetCount)
        {
            if (BattleLoading)
            {
                if (!AdvanceLoadingNavigation()) return false;
            }
            else
            {
                if (grid != null) trample = TrampleSystem.Create(units, autoAttackCount);
                if (mode != BenchmarkMode.RenderingOnly) RebuildBattleNavigation();
            }
            long phase = LoadingStamp();
            CreateArmyRenderer();
            if (units.Morale != null)
            {
                var badges = new BattleBadges();
                badges.Initialize(units, camera);
                armyRenderer.AddChild(badges);
            }
            LoadingPhase("Army renderer, meshes, materials and instance buffers", phase);
            phase = LoadingStamp();
            StartAirSquadron();
            LoadingPhase("Aircraft setup", phase);
            phase = LoadingStamp();
            projectileRenderer = new ProjectileRenderer(); AddChild(projectileRenderer);
            projectileRenderer.Initialize(Config.MaxProjectiles, catalog.Projectiles, projectiles,
                autoBattlerPlaytestMap?.LevelSettings?.SmokeWind ?? MuzzleSmoke.DefaultWind, terrain, autoBattlerPaint);
            LoadingPhase("Projectile renderer and effects", phase);
            phase = LoadingStamp();
            dreadnaughts = DreadnaughtCombat.Create(units);
            if (dreadnaughts != null)
            {
                AddChild(dreadnaughts);
                dreadnaughts.SyncVisuals();
            }
            spawning = false; panel.Status.Text = $"Requested {requested:N0}\nSpawned {units.Count:N0} • {mode}";
            armyBalanceHud?.BeginBattle(units, HasCitadelObjective ? offenseCitadel : null, airSquadron);
            ShowAutoBattlerClock(true);
            if (campaignHud != null)
            {
                CaptureMedalStartingStrength();
                campaignBattleRunning = true;
                campaignHud.ShowBattle();
                StartTacticalHud();
                StartLiveCommands();
                missionDialogue?.Trigger(MissionDialogueTrigger.BattleStarted);
                missionDialogue?.AdvanceClock(0);
                missionDialogue?.Flush();
            }
            supportControls?.Show();
            panel.Summary.ResetSamples();
            LoadingPhase("Specialist combat and battle presentation finalization", phase);
            if (BattleLoading) CompleteBattleLoading();
            UpdateMovementRecordingStatus();
        }
        return true;
    }

    private bool ValidateSpawn(int first)
    {
        for (int i = first; i < units.Count; i++)
        {
            ref readonly var type = ref catalog[units.Type[i]];
            if (!ValidGroundPoint(units.Position[i], type) ||
                (mode == BenchmarkMode.Movement && !ValidGroundPoint(units.Goal[i], type)))
                return false;
        }
        return true;
    }

    private bool ValidGroundPoint(Vector3 position, in UnitStats type)
    {
        float radius = type.Footprint;
        float edge = obstacles?.Boundary ?? autoBattlerPlaytestMap.MapSize * 0.5f;
        return Mathf.Abs(position.X) + radius <= edge && Mathf.Abs(position.Z) + radius <= edge &&
            obstacles?.ForUnit(type).IntersectsCircle(ObstacleField.Xz(position), radius) != true;
    }

    private void AcquireGuards(int acquisitionStep)
    {
        bool anyGuarding = false, promoted = false;
        for (int faction = 0; faction < guards.Length; faction++)
        {
            GuardGroup group = guards[faction];
            if (group == null) continue;
            if (!group.Acquire(units, grid, Config, acquisitionStep, targetingStepSeconds, BattleSight))
            {
                anyGuarding = true;
                continue;
            }

            if (autoAttackIds == null)
            {
                autoAttackIds = new int[units.Position.Length];
                for (int id = 0; id < autoAttackCount; id++) autoAttackIds[id] = id;
            }
            for (int id = group.Start; id < group.End; id++)
                autoAttackIds[autoAttackCount++] = id;
            guards[faction] = null;
            promoted = true;
        }
        if (!anyGuarding)
        {
            guards = null;
            autoAttackIds = null;
        }
        if (promoted) trample = TrampleSystem.Create(units, autoAttackCount, autoAttackIds, trample);
    }

    private void AcquireDefenseTargets(int step)
    {
        if (defenseCombat == null || !HasDefenseAttackers) return;
        const int interval = 6;
        for (int slot = step % interval; slot < autoAttackCount; slot += interval)
        {
            int id = autoAttackIds == null ? slot : autoAttackIds[slot];
            if (!units.IsCombatant(id) || units.LiveOrders?.OverridesStructure(id, defenseCombat, BattleSight, obstacles, tick, navigation) == true) continue;
            ref readonly var type = ref catalog[units.Type[id]];
            bool opening = units.OpeningOrders?.Active(id) == true;
            var sight = StructureCombat.Sight(type, units, BattleSight);
            bool siege = offenseCitadel?.Destroyed == false && IsAssaultFaction(units.Faction[id]) &&
                (type.TargetsUnits || type.TargetsStructures) && type.AgainstStructures(type.Damage) > 0f;
            if (siege && !opening && defenseCombat.TryPrioritize(id, type, offenseCitadel, sight, obstacles, tick, navigation,
                (units.Target[id] < 0 || !units.IsCombatant(units.Target[id])))) continue;
            if (opening || !type.TargetsStructures)
            {
                if (HasCitadelObjective) defenseCombat.SetTarget(id, null);
                continue;
            }

            // Reuse the shared soldier acquisition result and its normal search budget.
            int soldier = units.Target[id];
            if (soldier >= 0 && !units.IsCombatant(soldier)) soldier = -1;
            Vector3 position = units.Position[id];
            float soldierDistance = soldier >= 0 ? position.DistanceTo(units.Position[soldier]) : float.PositiveInfinity;
            var building = defenseCombat.Acquire(id, type, soldierDistance, true, true, obstacles, sight, tick, navigation);
            Vector2 ground = ObstacleField.Xz(position);
            if (building != null && soldier >= 0 &&
                ground.DistanceSquaredTo(StructureCombat.Edge(building.Area, ground)) >= soldierDistance * soldierDistance)
                defenseCombat.SetTarget(id, null);
        }
    }

    private void AttackDefenses(float dt)
    {
        if (defenseCombat == null || !HasDefenseAttackers) return;
        for (int slot = 0; slot < autoAttackCount; slot++)
        {
            int id = autoAttackIds == null ? slot : autoAttackIds[slot];
            if (defenseCombat.Target(id)?.Destroyed != false || trample?.OverridesAttack(id) == true) continue;
            defenseCombat.Attack(id, projectiles, dt, StructureCombat.Sight(catalog[units.Type[id]], units, BattleSight), shockwaves);
        }
    }

    private void Step(float dt)
    {
        var deep = recording?.Deep;
        SeparationMode separationMode = panel.Separation;
        var clearance = movementExperiments?.BeginTick(obstacles, recording != null,
            normalSeparation: separationMode == SeparationMode.Normal, tick: tick, horizon: recording?.Horizon, sim30: usingSim30);
        var movement = IsEditorClashTest && movementExperiments?.UseCruise == true ? movementExperiments : null;
        var previousBrain = units.AutonomousMovement;
        units.AutonomousMovement = movement?.UseBrain == true && separationMode != SeparationMode.Hard &&
            (mode == BenchmarkMode.Melee || mode == BenchmarkMode.Ranged) &&
            !HasCitadelObjective && Mathf.IsEqualApprox(dt, 1f / 60f) ? movement : null;
        if (units.AutonomousMovement == null) previousBrain?.SuspendBrain();
        else
        {
            movement.MarchLegs(units.Position.Length, navigation, obstacles, out _);
            movement.PrepareBrain(units);
        }
        var previousCore = units.CoreMovement;
        units.CoreMovement = movement?.Active.Backend == MovementExperiments.MovementBackend.Core1 &&
            (mode == BenchmarkMode.Melee || mode == BenchmarkMode.Ranged) && !HasDefenseAttackers &&
            autoAttackIds == null && guards == null &&
            (usingSim30 || Mathf.IsEqualApprox(dt, BenchmarkConfig.Sim60StepSeconds)) ? movement : null;
        if (units.CoreMovement == null) previousCore?.SuspendCore();
        else units.CoreMovement.PrepareCore(units, navigation, obstacles,
            separationMode != SeparationMode.Off || panel.StrongEnemySeparation ? Config.SeparationGap : 0f);
        using var captureScope = new DeepMovementCapture.Scope(deep, DeepMovementCapture.Caller.Other, tick);
        units.LiveOrders?.Advance(dt, Config.LiveCommandAssignments, defenseCombat);
        if (units.OpeningOrders?.Advance(units, dt) == false) units.OpeningOrders = null;
        deathFeedback.BeginTick();
        units.Disruptors?.Step(units, dt);
        units.StructureDomes.Step(dt, panel.ShieldsEnabled);
        long total = Stamp(), start;
        if (mode == BenchmarkMode.Melee || mode == BenchmarkMode.Ranged)
        {
            units.BlockedSight ??= new BlockedSightCache();
            units.BlockedSight.BeginTick(tick, Mathf.RoundToInt(panel.BlockedSightSeconds / dt), obstacles, BattleSight);
            start = Stamp(); grid.Rebuild(units); gridMs += Elapsed(start);
            if (units.Morale?.Resolve(units, grid, airSquadron, autoBattlerPlaytestMap?.AutoBattlerRules, BattleBoundary) == true)
                grid.Rebuild(units);
            units.Geothermal?.Step(units, grid, obstacles, BattleBoundary, dt, gridCurrent: true, effects: shockwaves);
            units.Rally?.Step(units, grid, dt, shockwaves);
            units.Shields?.Step(units, grid, dt, panel.ShieldInterval, 0f, panel.ShieldsEnabled);
            // BRAIN2 admits one cohort per fixed tick through the same acquisition path.
            // The legacy cadence still drives commanded units and other decision owners.
            targetingAccumulator += dt;
            int acquisitionStep = -1;
            if (targetingAccumulator >= targetingStepSeconds)
            {
                targetingAccumulator -= targetingStepSeconds;
                acquisitionStep = targetingStep++;
            }
            if (acquisitionStep >= 0 || units.AutonomousMovement?.UseUniversalBrain == true)
            {
                start = Stamp();
                grid.PrunePursuitCells = panel.PrunePursuitCells;
                units.LivingAirTags = airSquadron?.LivingTags;
                using var targetingScope = deep?.Attribute(DeepMovementCapture.Caller.Targeting) ?? default;
                CombatSystem.Acquire(units, grid, Config, acquisitionStep >= 0 ? acquisitionStep : Mathf.Max(0, targetingStep - 1), targetingStepSeconds, BattleSight,
                    panel.RangedTargetVariety, battleSeed, panel.SlowPursuitRefresh,
                    panel.DelayFarMeleeRetarget, panel.LimitPursuitQueries, autoAttackCount, autoAttackIds,
                    localOnlyFaction: HasCitadelObjective ? AssaultFaction : -1,
                    noTargetSeconds: panel.NoTargetSearchSeconds, liveTargetSeconds: panel.LiveTargetSearchSeconds,
                    navigation: navigation?.Connectivity != null ? navigation : null,
                    ordinaryStep: acquisitionStep >= 0);
                if (acquisitionStep >= 0)
                {
                    if (guards != null) AcquireGuards(acquisitionStep);
                    AcquireDefenseTargets(acquisitionStep);
                }
                targetingMs += Elapsed(start);
            }
            start = Stamp();
            using var earlyCombat = deep?.Attribute(DeepMovementCapture.Caller.Combat) ?? default;
            airSquadron?.Step(dt, units, grid, projectiles, shockwaves);
            defenseSystem?.StepAir(airSquadron, projectiles, dt);
            units.HitFeedback?.Advance(units, dt);
            units.RangedRecoil?.Advance(units, dt);
            units.StepWeaponEffects(dt, shockwaves);
            defenseSystem?.Step(units, grid, BattleSight, projectiles, dt, acquisitionStep, targetingStepSeconds, shockwaves);
            combatMs += Elapsed(start);
        }
        bool hard = separationMode == SeparationMode.Hard;
        bool strongEnemies = panel.StrongEnemySeparation;
        units.WalkerPassOverActive = units.WalkerPassOverRequested && units.Catalog.HasCrowdPassOverPairs
            && separationMode == SeparationMode.Normal;
        bool separate = (separationMode != SeparationMode.Off || strongEnemies) && units.Alive > 1;
        if (recording is { } separationRecording) CheckSeparationCaptureConfiguration(separationRecording);
        if (separation != null && (!separate || hard))
            separation.ConfigureBackend(panel.RequestedSeparationBackend, panel.RequestedSeparationWorkers, applicable: false);
        float boundary = obstacles?.Boundary ?? (autoBattlerPlaytestMap?.MapSize * 0.5f ?? DeploymentLayout.WorldHalfWidth);
        if (hard && separate)
        {
            start = Stamp();
            if (recording is { } hardRecording) hardRecording.UsedHardSeparation = true;
            hardSeparation ??= new HardSeparation(units.Position.Length);
            const string packingFailure = "Hard separation could not make room. Allow more overlap, spread units out, or switch mode.";
            using var hardPacking = deep?.Attribute(DeepMovementCapture.Caller.HardSeparation) ?? default;
            bool ready = hardSeparation.Begin(units, obstacles, boundary, panel.HardOverlap, out bool repacked);
            separationMs += Elapsed(start);
            if (!ready)
            {
                panel.Status.Text = packingFailure;
                tick++;
                simulationMs += Elapsed(total);
                return;
            }
            if (repacked)
            {
                if (panel.Status.Text == packingFailure) panel.Status.Text = "Hard separation ready.";
                trample = null;
                grid?.Rebuild(units);
            }
        }
        else if (hardSeparation != null)
        {
            hardSeparation = null;
            trample = grid == null ? null : TrampleSystem.Create(units, autoAttackCount);
        }
        bool profileMovement = panel.ProfileMovement || recording != null;
        int samplePhase = profileMovement ? tick % MovementProfile.SampleStride : -1;
        start = Stamp();
        var activeTrample = hard ? null : trample;
        using (deep?.Attribute(DeepMovementCapture.Caller.Trample) ?? default)
            activeTrample?.BeginTick(units, dt, obstacles);
        byte[] movementFlags = separate && !hard && panel.AlliedYield
            ? (voluntaryMovement ??= new byte[units.Position.Length]) : null;
        bool holdMelee = grid != null && panel.MeleeHold;
        bool sidestepMelee = grid != null && separate && panel.MeleeSidestep;
        if (!holdMelee && !sidestepMelee) meleeSteering = null;
        else if (meleeSteering == null || !meleeSteering.Matches(holdMelee, sidestepMelee))
            meleeSteering = new MeleeSteering(units.Position.Length, holdMelee, sidestepMelee,
                usingSim30 ? dt : BenchmarkConfig.Sim60StepSeconds);
        units.Engagement?.BeginStep(dt, obstacles, BattleSight, units.Grounding?.Field);
        using (deep?.Attribute(DeepMovementCapture.Caller.Movement) ?? default)
            MovementSystem.Step(units, mode, dt, separate ? Config.SeparationGap : -1f, ref movementProfile, samplePhase, movementFlags,
                Config.MeleeAccelerationSeconds, Config.RangedAccelerationSeconds, activeTrample, obstacles, navigation, grid, meleeSteering, autoAttackCount, autoAttackIds, HasDefenseAttackers ? defenseCombat : null,
                BattleSight, autoBattlerPlaytestMap != null, deferWreckCrush: hard, weaponAwareApproaches: weaponAwareApproaches,
                obstacleHeight: Config.ObstacleHeight, experiments: clearance?.UseVoluntary == true ? clearance : null,
                cruise: movement,
                marchSeparationPush: separate ? separationPushPerStep : 0f);
        if (guards != null)
        {
            using var guardScope = deep?.Attribute(DeepMovementCapture.Caller.Guards) ?? default;
            foreach (GuardGroup group in guards)
                group?.Move(units, dt, separate ? Config.SeparationGap : 0f, obstacles, navigation, movementFlags, deferWreckCrush: hard, sight: BattleSight,
                    weaponAwareApproaches: weaponAwareApproaches, obstacleHeight: Config.ObstacleHeight);
        }
        using (deep?.Attribute(DeepMovementCapture.Caller.Morale) ?? default)
            units.Morale?.Move(units, navigation, obstacles, autoBattlerPlaytestMap?.AutoBattlerRules, BattleBoundary, dt);
        float tramplePadding;
        using (deep?.Attribute(DeepMovementCapture.Caller.Trample) ?? default)
            tramplePadding = activeTrample?.MoveCharges(units, grid, dt, obstacles, shockwaves, stopOnSurvivors: strongEnemies) ?? 0f;
        double movementElapsed = Elapsed(start);
        movementMs += movementElapsed;
        if (profileMovement)
        {
            movementProfile.Ticks++;
            movementProfile.TotalMilliseconds += movementElapsed;
        }
        float separationPadding = 0f;
        if (separate)
        {
            start = Stamp();
            if (hard)
            {
                using (deep?.Attribute(DeepMovementCapture.Caller.HardSeparation) ?? default)
                    hardSeparation.End(units, obstacles, boundary);
                if (grid != null) grid.Rebuild(units);
            }
            else
            {
                if (separation == null || separation.Capacity < units.Position.Length)
                    separation = new SeparationSystem(units.Position.Length);
                separation.ConfigureBackend(panel.RequestedSeparationBackend, panel.RequestedSeparationWorkers, applicable: true);
                separationPadding = separationPushPerStep;
                using (deep?.Attribute(DeepMovementCapture.Caller.Separation) ?? default)
                    separation.Step(clearance?.UseSeparation == true ? clearance : null, units, 1, Config.SeparationGap,
                        Config.SeparationNeighbourBudget, separationPadding, tick, movementFlags, alliedYieldSettings,
                        trample, obstacles, panel.WeightedSeparation, strongEnemyContact: strongEnemies,
                        regularSeparation: separationMode == SeparationMode.Normal, profile: recording != null);
                if (recording?.Details is { } detail)
                {
                    detail.SeparationPairs += separation.OverlapPairs;
                    detail.SeparationCaps += separation.BudgetHits;
                    detail.SeparationCandidates += separation.ProfileCandidateTotal;
                    detail.SoldierPasses += separation.ProfileSoldierPasses;
                    RecordSeparationPass(recording, separation);
                }
            }
            separationMs += Elapsed(start);
        }
        RefreshMovementExperimentStatus();
        if (activeTrample != null)
        {
            start = Stamp();
            activeTrample.MeasureRunUp(units, dt);
            double runUp = Elapsed(start);
            movementMs += runUp;
            if (profileMovement)
            {
                movementProfile.TotalMilliseconds += runUp;
                movementProfile.RunUpMilliseconds += runUp;
            }
        }
        if (units.Grounding != null)
        {
            start = Stamp();
            groundSamples += units.Grounding.Apply(units);
            groundingMs += Elapsed(start);
        }
        shockwaves.SampleCavalry(units, dt);
        float extraMovementPadding = separationPadding + tramplePadding;
        if (mode == BenchmarkMode.Melee || mode == BenchmarkMode.Ranged)
        {
            start = Stamp();
            using var combat = deep?.Attribute(DeepMovementCapture.Caller.Combat) ?? default;
            CombatSystem.Step(units, grid, projectiles, (float)panel.FireRate.Value, dt, extraMovementPadding, separate ? Config.SeparationGap : 0f, activeTrample, BattleSight, shockwaves, HasDefenseAttackers ? defenseCombat : null, useDreadnaughtContact: dreadnaughts != null, meleeObstacles: obstacles);
            dreadnaughts?.Step(grid, projectiles, BattleSight, dt, units.MaximumTravelSpeed * dt + extraMovementPadding, (float)panel.FireRate.Value, movementObstacles: obstacles);
            AttackDefenses(dt);
            combatMs += Elapsed(start);
            if (mode == BenchmarkMode.Ranged || dreadnaughts != null || projectiles.Count > 0)
            {
                start = Stamp();
                using (deep?.Attribute(DeepMovementCapture.Caller.Projectiles) ?? default)
                    projectiles.Step(units, grid, Config, dt, extraMovementPadding, BattleSight, shockwaves);
                projectileMs += Elapsed(start);
            }
        }
        // Commit the objective result before destruction cleanup / navigation rebuilding.
        // A finished Offense battle needs no new route graph or additional simulation ticks.
        if (offenseCitadel != null) TryFinishOffense();
        shockwaves.SampleDamagedBuildings(defenseSystem?.Structures, units.Grounding?.Field, dt);
        bool denseChanged = !offenseBattleEnded && units.ForestCrushing?.Step(dt) == true;
        ObstacleField remainingObstacles = null;
        bool defensesChanged = defenseSystem?.RemoveDestroyed(out remainingObstacles, shockwaves,
            units.Grounding?.Field, units.Wrecks) == true;
        if (denseChanged || defensesChanged)
        {
            if (autoBattlerPlaytestMap != null) RefreshAutoBattlerFields();
            else SetBattleObstacles(remainingObstacles, battleWalls.Mesh);
            RebuildBattleNavigation(deferGraphs: denseChanged, reason: denseChanged
                ? (defensesChanged ? "dense forest and defenses changed" : "dense forest changed")
                : "defenses changed");
        }
        tick++;
        double tickMs = Elapsed(total);
        simulationMs += tickMs;
        worstTickMs = Math.Max(worstTickMs, tickMs);
    }
    // =========================================================
    private void UpdateOverlay(EngineProfile engine)
    {
        double divisor = Math.Max(1, measuredFrames);
        string costPerTick = measuredTicks > 0 ? $"{simulationMs / measuredTicks:F3} ms" : "N/A";
        string separationPerTick = measuredTicks > 0 ? $"{separationMs / measuredTicks:F3} ms" : "N/A";
        bool separating = (panel.Separation == SeparationMode.Normal || panel.StrongEnemySeparation) && units?.Alive > 1 && !spawning && mode != BenchmarkMode.RenderingOnly;
        UpdateSeparationBackendOverlay(separating);
        int overlapPairs = separating ? separation?.OverlapPairs ?? 0 : 0;
        int separationCaps = separating ? separation?.BudgetHits ?? 0 : 0;
        double syncDivisor = Math.Max(1, measuredSyncs);
        string separationSamples = separating && separation != null
            ? $"{separation.MeanPenetration:F3} / {separation.MaxPenetration:F3}"
            : "N/A";
        string yieldStats = separating && panel.AlliedYield && separation != null
            ? $"Yield skip / push / exit  {separation.YieldSkipped:N0} / {separation.YieldPushed:N0} / {separation.ExitCapped:N0}\n"
            : "";
        if (panel.Separation == SeparationMode.Hard && hardSeparation?.Ready == true)
            yieldStats = $"Hard separation blocked moves  {hardSeparation.BlockedMoves:N0}\n";
        panel.Summary.Refresh(
            $"BENCH0 · {(painter.Visible ? "DEPLOYMENT" : paused ? "PAUSED" : spawning ? "PREPARING" : mode.ToString())}",
            units, projectiles?.Count ?? 0);

        double achievedRate = hudClock > 0 ? measuredTicks / hudClock : 0;
        double targetingTickToMsPerFrame = 1000.0 / Stopwatch.Frequency / divisor;
        string PursuitLine(string label, PursuitReason reason, bool showChanges = false)
        {
            PursuitSample sample = grid?.PursuitTiming(reason) ?? default;
            double msPerTick = sample.SearchTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, measuredTicks);
            double queriesPerSecond = hudClock > 0 ? sample.Queries / hudClock : 0;
            string average = sample.Queries == 0 ? "—" : $"{sample.SearchTicks * 1_000_000.0 / Stopwatch.Frequency / sample.Queries:F1} µs/query";
            string changes = showChanges && sample.Queries > 0
                ? $" · {(double)sample.ChangedTargets / sample.Queries:P0} changed" : "";
            return $"{label}\n{queriesPerSecond:N0}/s · {msPerTick:F3} ms/tick\n{average}{changes}\n";
        }

        string ScheduledLine(string label, ScheduledPursuitCause cause)
        {
            PursuitSample sample = grid?.ScheduledPursuitTiming(cause) ?? default;
            double queriesPerSecond = hudClock > 0 ? sample.Queries / hudClock : 0;
            double msPerTick = sample.SearchTicks * 1000.0 / Stopwatch.Frequency / Math.Max(1, measuredTicks);
            return $"  {label}  {queriesPerSecond:N0}/s · {msPerTick:F3} ms/tick\n";
        }

        int pursuitQueries = (grid?.PursuitTiming(PursuitReason.LiveRefresh).Queries ?? 0) +
            (grid?.PursuitTiming(PursuitReason.ScheduledAcquisition).Queries ?? 0) +
            (grid?.PursuitTiming(PursuitReason.ExtraReplacement).Queries ?? 0);
        string shieldStats = units?.Shields is { } shields
            ? $"\nShields · {shields.SourceCount} emitters · {shields.ShieldedCount} shielded\n" +
              $"Last coverage / update  {shields.CoverageMilliseconds:F3} / {shields.UpdateMilliseconds:F3} ms\n" +
              $"Visible shells  {armyRenderer?.ShieldVisualCount ?? 0} · sync {(armyRenderer?.ShieldVisualMilliseconds ?? 0):F3} ms\n"
            : "";
        string forestStats = units?.ForestCrushing is { } forest
            ? $"Forest · {forest.Pending:N0} queued · {forest.Cleared:N0} cleared · {forest.Falling:N0} falling · {forest.Fallen:N0} fallen · {forest.Refreshes:N0} refreshes\n"
            : "";
        var strategicStyle = StrategicViewSettings.Current;
        string iconStats = $"Icon style · {strategicStyle.GlobalScale:P0} scale · {strategicStyle.OutlinePixels:F1} px outline · " +
            $"{strategicStyle.IconMinimum:F0}–{strategicStyle.IconMaximum:F0} px · ground density scale {armyRenderer?.StrategicDensityScale ?? 1f:P0}\n";
        panel.CpuMetrics.Text = $"Strategic view · pitch {camera.CurrentPitch:F1}° · zoom {camera.Size:F0} · {(camera.StrategicIcons ? "icons" : camera.StrategicOverhead ? "overhead 3D" : "3D")} · {armyRenderer?.StrategicIconCount ?? 0:N0} ground / {airSquadron?.StrategicIconCount ?? 0:N0} air icons\n" + iconStats + (armyRenderer?.MeshLodStats ?? "") + (airSquadron?.MeshLodStats ?? "") + (armyRenderer?.EffectLodStats ?? "") + (defenseRenderer?.LodStats ?? "") + (autoBattlerPlaytestMap?.WallLodStats ?? "") + shieldStats + (autoBattlerForest?.RenderStats ?? "") + (autoBattlerPaint?.SceneryStats ?? "") + forestStats +
            $"Simulation rate  {achievedRate:F1} / {1f / Config.TickSeconds:F0} Hz\nSimulation / tick  {costPerTick}\nWorst tick  {worstTickMs:F2} ms\nSeparation / tick  {separationPerTick}\n" +
            $"Ticks / frame  {measuredTicks / divisor:F2} · peak {maxTicksInFrame}\nSkipped ticks  {skippedSteps:N0}\n\n" +
            $"CPU time / rendered frame (ms)\nSimulation  {simulationMs / divisor:F3}\nMovement  {movementMs / divisor:F3}\n" +
            MovementBreakdown() +
            $"Separation  {separationMs / divisor:F3}\nGrid rebuild  {gridMs / divisor:F3}\nTargeting  {targetingMs / divisor:F3}\n" +
            $"  Local enemy search  {(grid?.LocalSearchTicks ?? 0) * targetingTickToMsPerFrame:F3}\n" +
            $"  Local queries  {grid?.LocalSearchQueries ?? 0:N0}\n" +
            $"Ground unit sight · traces {units?.BlockedSight?.Queries ?? 0:N0} · cached blocks {units?.BlockedSight?.Hits ?? 0:N0}\n" +
            $"  Long-range pursuit  {(grid?.PursuitSearchTicks ?? 0) * targetingTickToMsPerFrame:F3}\n" +
            $"  Pursuit tree build  {(grid?.PursuitBuildTicks ?? 0) * targetingTickToMsPerFrame:F3}\n" +
            "\nPursuit search breakdown\n" +
            PursuitLine("Live refresh", PursuitReason.LiveRefresh, showChanges: true) +
            PursuitLine("Scheduled acquisition", PursuitReason.ScheduledAcquisition) +
            PursuitLine("Extra replacement", PursuitReason.ExtraReplacement) + "\n" +
            "Scheduled acquisition causes\n" +
            ScheduledLine("No previous target", ScheduledPursuitCause.NoPreviousTarget) +
            ScheduledLine("Melee near loss", ScheduledPursuitCause.MeleeNearLoss) +
            ScheduledLine("Melee far loss", ScheduledPursuitCause.MeleeFarLoss) +
            ScheduledLine("Ranged near loss", ScheduledPursuitCause.RangedNearLoss) +
            ScheduledLine("Ranged far loss", ScheduledPursuitCause.RangedFarLoss) +
            $"Replacement budget exhausted  {grid?.ReplacementBudgetExhaustedSteps ?? 0:N0} steps\n" +
            $"Eligible replacements deferred  {grid?.DeferredReplacements ?? 0:N0}\n" +
            $"Pursuit deferred by shared cap  {grid?.PursuitBudgetDeferrals ?? 0:N0}\n" +
            $"Pursuit deferred by melee delay  {grid?.PursuitDelayDeferrals ?? 0:N0}\n" +
            $"Pursuit results in local range  {grid?.NearbyPursuitResults ?? 0:N0} / {pursuitQueries:N0}\n" +
            $"  Without local search that step  {grid?.NearbyPursuitResultsWithoutLocalSearch ?? 0:N0}\n\n" +
            $"Combat  {combatMs / divisor:F3}\nProjectiles  {projectileMs / divisor:F3}\n\n" +
            $"Query caps  {grid?.LimitedQueries ?? 0:N0}\nProjectile cap drops  {projectiles?.Dropped ?? 0:N0}\n" +
            $"Separation pairs / caps  {overlapPairs:N0} / {separationCaps:N0}\n" +
            $"Candidates / unit / pass  {(separating ? separation?.CandidatesPerSoldier ?? 0f : 0f):F1}\n" +
            $"Penetration avg / max  {separationSamples}\n" + yieldStats;

        string obstacleStats = obstacles == null ? "No active walls.\n" :
            $"Walls  {obstacles.RectangleCount}\nLOS checks / blocks  {obstacles.LosQueries:N0} / {obstacles.LosBlocks:N0}\nClipped moves  {obstacles.ClippedMoves:N0}\n";
        if (navigation != null)
        {
            lastRouteTiming = $"Route build (last HUD interval) {routeBuildMs / divisor:F3} ms/frame · peak {peakRouteBuildMs:F3} ms";
            obstacleStats += lastRouteTiming + "\n" +
                $"Route cache hit / miss  {navigation.CacheHits:N0} / {navigation.CacheMisses:N0}\n" +
                $"Routes built / failed / queued  {navigation.RoutesBuilt:N0} / {navigation.FailedRoutes:N0} / {navigation.QueueDepth:N0}\n" +
                $"Longest completed route wait  {navigation.MaxWaitFrames} router updates\n" +
                $"Route waits / cached stalls / queue full  {navigation.RouteWaits:N0} / {navigation.CachedRouteStalls:N0} / {navigation.QueueFullWaits:N0}\n" +
                (navigation.LastIndividualFailure.Length > 0 ? $"Last failed individual route  {navigation.LastIndividualFailure}\n" : "") +
                $"Corridor results reused  {navigation.CorridorReuses:N0}\n" +
                $"Route waypoints reused  {navigation.WaypointReuses:N0}\n";
        }
        if (obstacles != null && panel.ProfileObstacles)
        {
            obstacleStats += "\nCalls / HUD interval · sampled µs/call\n" +
                QueryLine("Corridor", obstacles.Sample(ObstacleField.Query.Corridor)) +
                QueryLine("Move clip", obstacles.Sample(ObstacleField.Query.Clip)) +
                QueryLine("First-hit sweep", obstacles.Sample(ObstacleField.Query.Sweep)) +
                QueryLine("Line of sight", obstacles.Sample(ObstacleField.Query.Sight)) +
                QueryLine("Circle overlap", obstacles.Sample(ObstacleField.Query.Circle));
        }
        if (terrain != null)
        {
            obstacleStats += $"\nPlateau  {terrain.ChunkCount} chunks\n" +
                $"Samples / tick  {groundSamples / (double)Math.Max(1, measuredTicks):N0}\n" +
                $"Grounding  {groundingMs / Math.Max(1, measuredTicks):F3} ms/tick\n" +
                $"Setup  {terrainCompileMs:F2} + {terrainMeshMs:F2} ms";
        }
        panel.ObstacleMetrics.Text = obstacleStats.TrimEnd();

        panel.EngineMetrics.Text =
            $"Render sync  {renderMs / divisor:F3} ms/frame\n" +
            $"Render sync / tick  {renderMs / Math.Max(1, measuredTicks):F3} ms\n" +
            $"Army upload / sync  {armyUploadMs / syncDivisor:F3} ms\n" +
            $"Dense / sparse / writes per sync\n{denseUploads / syncDivisor:F1} / {sparseUploads / syncDivisor:F1} / {changedWrites / syncDivisor:F0}\n\n" +
            $"Viewport CPU  {ViewportTime(engine.Cpu)}\nViewport GPU  {ViewportTime(engine.Gpu)}\n" +
            $"Draw calls  {engine.Draws:F0}\n" +
            $"Rendered objects  {engine.Objects:F0}\n" +
            $"Soldier instances  {armyRenderer?.InstanceCount ?? 0:N0}\n" +
            $"Managed heap  {engine.Managed:F1} MiB\nStatic memory  {StaticMemory(engine.Static)}";
    }

    private static string QueryLine(string label, ObstacleField.QuerySample sample) =>
        $"{label}  {sample.Calls:N0} · {(sample.Timed > 0 ? $"{sample.Microseconds:F2}" : "—")}\n";

    private static float ClampFiniteSetting(float value, float max, float fallback) =>
        float.IsFinite(value) ? Mathf.Clamp(value, 0, max) : fallback;

    private static string ViewportTime(double milliseconds)
    {
        return double.IsFinite(milliseconds) && milliseconds > 0 ? $"{milliseconds:F2} ms" : "N/A";
    }
    private static string StaticMemory(double mebibytes) =>
        mebibytes > 0 ? $"{mebibytes:F1} MiB" : "N/A";
    private string MovementBreakdown()
    {
        if (!panel.ProfileMovement) return "";
        int ticks = movementProfile.Ticks;
        if (ticks == 0) return "Movement breakdown: waiting for simulation ticks\n\n";
        double sampleToMsPerTick = 1000.0 * MovementProfile.SampleStride / Stopwatch.Frequency / ticks;
        double sidestep = movementProfile.SidestepTicks * sampleToMsPerTick;
        double hold = movementProfile.HoldTicks * sampleToMsPerTick;
        double runUp = movementProfile.RunUpMilliseconds / ticks;
        double remaining = Math.Max(0, movementProfile.TotalMilliseconds / ticks - sidestep - hold - runUp);
        return "\nMovement breakdown (ms/tick)\n" +
            $"Melee sidestep  ~{sidestep:F3}\n" +
            $"  Sampled calls / blocked  {movementProfile.SidestepCalls:N0} / {movementProfile.BlockedSidesteps:N0}\n" +
            $"Melee contact hold  ~{hold:F3}\n" +
            $"Cavalry run-up  {runUp:F3}\n" +
            $"Remaining movement  ~{remaining:F3}\n\n";
    }

    private void ResetTimings()
    {
        AccumulateCaptureCosts();
        AccumulateDetailedCapture();
        movementProfile = default;
        groundSamples = 0;
        groundingMs = 0;
        movementMs = separationMs = gridMs = targetingMs = combatMs = projectileMs = simulationMs = renderMs = 0;
        worstTickMs = armyUploadMs = routeBuildMs = peakRouteBuildMs = 0;
        grid?.ResetTargetingTimings();
        units?.BlockedSight?.ResetCounters();
        obstacles?.ResetCounters();
        navigation?.ResetCounters();
        measuredFrames = measuredTicks = maxTicksInFrame = measuredSyncs = denseUploads = sparseUploads = changedWrites = 0;
        if (recording?.Details is { } capture) ReadDetailedCounters(capture.Baseline);
    }
}
