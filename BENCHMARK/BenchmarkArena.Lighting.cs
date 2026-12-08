// Owns the opt-in Benchmark lighting and shadow comparison.
using Godot;

namespace MassiveRts;

internal enum BenchmarkLighting { Current, Lit, RealShadows }

public partial class BenchmarkArena
{
    private DirectionalLight3D benchmarkSun, playtestSun;
    private BattlefieldNightConfig nightConfig;
    private BattlefieldLightSettings lightingSettings;
    private float darkness => lightingSettings?.Darkness ?? 0f;
    private HSlider debugTimeOfDay;
    private bool darknessAffectsDetection;
    private int AuthoredDarkness => Mathf.Clamp(autoBattlerPlaytestMap?.LevelSettings?.DarknessPercent ?? 0, 0, 100);
    private float StartingDarkness => loadedClashPreset?.Setup.Environment.Darkness * 100f ?? AuthoredDarkness;

    private void ConfigureDarkness()
    {
        nightConfig = BattlefieldLighting.LoadNightConfig();
        lightingSettings = new BattlefieldLightSettings(IsEditorClashTest) { Darkness = StartingDarkness / 100f };
        darknessAffectsDetection = loadedClashPreset?.Setup.Environment.DarknessDetection ??
            autoBattlerPlaytestMap?.LevelSettings?.DarknessAffectsDetection ?? false;
        panel.DarknessChanged += SetDarkness;
        panel.DarknessDetectionChanged += enabled =>
        {
            darknessAffectsDetection = enabled;
            ApplyDarknessDetection();
        };
        TreeExiting += BattlefieldLighting.Reset;
        ApplyBattlefieldLight();
    }

    private void SetDarkness(float percent)
    {
        float next = Mathf.Clamp(percent / 100f, 0f, 1f);
        if (darkness == next) return;
        lightingSettings.Darkness = next;
        ApplyBattlefieldLight();
        ApplyDarknessDetection();
        panel.SetDarkness(percent);
        tacticalHud?.SetDarkness(percent);
        if (debugTimeOfDay != null) debugTimeOfDay.Value = percent;
    }

    private void AddEngagementOptions(VBoxContainer parent)
    {
        var section = BenchmarkPanel.Section(parent, "Autonomous Engagement", false, out _);
        System.Action refreshToggles = null;
        var frequency = new OptionButton { FocusMode = Control.FocusModeEnum.None };
        var state = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        state.AddThemeFontSizeOverride("font_size", 12);
        AddToggle(section, "Enable Autonomous Engagement", () => forestSettings.EnableAutonomousEngagement,
            value => forestSettings.EnableAutonomousEngagement = value);
        var presets = new HBoxContainer();
        section.AddChild(presets);
        AddPreset("Legacy", false);
        AddPreset("Optimized 2 Hz", true);
        AddToggle(section, "Engagement diagnostics", () => forestSettings.EnableEngagementDiagnostics,
            value => forestSettings.EnableEngagementDiagnostics = value);

        var advanced = BenchmarkPanel.Section(section, "Advanced", false, out _);
        AddToggle(advanced, "Weapon-aware approaches", () => forestSettings.EnableWeaponAwareApproaches,
            value => forestSettings.EnableWeaponAwareApproaches = value);
        AddToggle(advanced, "Schedule engagement decisions", () => forestSettings.EnableEngagementDecisionScheduling,
            value => forestSettings.EnableEngagementDecisionScheduling = value);
        AddToggle(advanced, "Cache firing positions", () => forestSettings.EnableFiringPositionCaching,
            value => forestSettings.EnableFiringPositionCaching = value);
        AddToggle(advanced, "Stagger scheduled decisions", () => forestSettings.EnableStaggeredEngagementDecisions,
            value => forestSettings.EnableStaggeredEngagementDecisions = value);
        AddToggle(advanced, "Ordinary-combat fast paths", () => forestSettings.EnableEngagementFastPaths,
            value => forestSettings.EnableEngagementFastPaths = value);
        AddToggle(advanced, "Predict current-position shots", () => forestSettings.EnableEngagementCurrentShotPrediction,
            value => forestSettings.EnableEngagementCurrentShotPrediction = value);
        AddToggle(advanced, "Predict indirect projectile arcs", () => forestSettings.EnableEngagementIndirectArcPrediction,
            value => forestSettings.EnableEngagementIndirectArcPrediction = value);
        AddToggle(advanced, "Alternative firing positions (1C)", () => forestSettings.EnableAlternativeFiringPositions,
            value => forestSettings.EnableAlternativeFiringPositions = value);
        AddToggle(advanced, "Closest Reachable Approach (1D)", () => forestSettings.EnableEngagementPartialApproaches,
            value => forestSettings.EnableEngagementPartialApproaches = value);
        foreach (int hz in new[] { 1, 2, 4, 10, 60 }) frequency.AddItem($"Planning {hz} Hz", hz);
        frequency.ItemSelected += index =>
        {
            forestSettings.EngagementDecisionFrequency = frequency.GetItemId((int)index);
            Refresh();
        };
        advanced.AddChild(frequency);
        section.AddChild(state);
        engagementSettingsChanged += Refresh;
        Refresh();

        void AddPreset(string title, bool optimized)
        {
            var button = new Button { Text = title, FocusMode = Control.FocusModeEnum.None };
            button.Pressed += () =>
            {
                forestSettings.EnableAutonomousEngagement = optimized;
                forestSettings.EnableWeaponAwareApproaches = optimized;
                forestSettings.EnableEngagementDecisionScheduling = optimized;
                forestSettings.EnableFiringPositionCaching = optimized;
                forestSettings.EnableStaggeredEngagementDecisions = optimized;
                forestSettings.EnableEngagementFastPaths = optimized;
                forestSettings.EnableEngagementCurrentShotPrediction = false;
                forestSettings.EnableEngagementIndirectArcPrediction = false;
                forestSettings.EnableAlternativeFiringPositions = false;
                forestSettings.EnableEngagementPartialApproaches = false;
                forestSettings.EngagementDecisionFrequency = 2;
                Refresh();
            };
            presets.AddChild(button);
        }

        void AddToggle(VBoxContainer owner, string title, System.Func<bool> read, System.Action<bool> apply)
        {
            var toggle = new CheckButton { Text = title, FocusMode = Control.FocusModeEnum.None };
            toggle.AddThemeFontSizeOverride("font_size", 13);
            toggle.Toggled += enabled => { apply(enabled); Refresh(); };
            refreshToggles += () => toggle.SetPressedNoSignal(read());
            owner.AddChild(toggle);
        }

        void Refresh()
        {
            refreshToggles?.Invoke();
            // Update all controls after presets or a battle restart.
            state.Text = $"Active · {engagementSettings.DescribeEngagement()}\n" +
                $"Next battle · {forestSettings.DescribeEngagement()}\nRestart the battle to apply.";
            frequency.Select(frequency.GetItemIndex(forestSettings.EffectiveEngagementDecisionFrequency));
        }
    }

    private void ApplyBattlefieldLight() =>
        lightingSettings.Apply(playtestSun ?? benchmarkSun, nightConfig);

    private void AddClashLightingDebug(DirectionalLight3D sun, Basis defaultBasis)
    {
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        debugTimeOfDay = BattlefieldVisualDebug.AddTo(layer, 48f, weather, sun, defaultBasis, lightingSettings,
            SetDarkness, ApplyBattlefieldLight, out var sliders, groupEnvironment: true,
            buildPinnedControls: AddPerformanceCaptureControls,
            lightDirection: loadedClashPreset?.Setup.Environment.LightDirection ?? 0f);
        AddClashPresetControls(sliders);
        var simulation = BenchmarkPanel.Section(sliders, "Simulation & Combat", true, out _, compact: true);
        var rendering = BenchmarkPanel.Section(sliders, "Rendering & Effects", false, out _, compact: true);
        var diagnostics = BenchmarkPanel.Section(sliders, "Diagnostics & Profiling", false, out _, compact: true);
        unitDebugToggle = new CheckButton
        {
            Text = "Selected Unit Debug Visuals",
            TooltipText = "Show route details and red blocked cells for a single selected ground unit. Shift+F5 toggles both.",
            ButtonPressed = showUnitDebug,
            FocusMode = Control.FocusModeEnum.None
        };
        unitDebugToggle.AddThemeFontSizeOverride("font_size", 13);
        diagnostics.AddChild(unitDebugToggle);
        AddSimulationFrequencyControls(simulation);
        AddExperimentalMovementControls(simulation);
        AddNavigationPreparationControls(simulation);
        panel.AddClashSeparationControls(simulation);
        AddEngagementOptions(simulation);
        var combat = BenchmarkPanel.Section(simulation, "Combat & Targeting", false, out _, compact: true);
        var animation = BenchmarkPanel.Section(rendering, "Animation & Visual Effects", false, out _, compact: true);
        unitDebugToggle.Toggled += SetUnitDebugVisuals;
        BenchmarkPanel.AddForestRenderingControls(rendering, () => autoBattlerForest);
        BenchmarkPanel.AddSceneryRenderingControls(rendering, () => autoBattlerPaint);
        BenchmarkPanel.AddUnitLodControls(rendering);
        BenchmarkPanel.AddStrategicViewControls(rendering);
        var classification = new CheckButton
        {
            Text = "Damage types", TooltipText = "Toggle the damage classification system.",
            ButtonPressed = DamageRules.DamageClassificationEnabled
        };
        classification.AddThemeFontSizeOverride("font_size", 13);
        combat.AddChild(classification);
        classification.Toggled += enabled => DamageRules.DamageClassificationEnabled = enabled;
        var smoothMotion = new CheckButton
        {
            Text = "Smooth Motion",
            TooltipText = "Interpolate soldier positions and facing between simulation ticks. Disable to compare rendering CPU cost.",
            ButtonPressed = panel.SmoothMotion,
            FocusMode = Control.FocusModeEnum.None
        };
        smoothMotion.AddThemeFontSizeOverride("font_size", 13);
        animation.AddChild(smoothMotion);
        smoothMotion.Toggled += enabled => panel.SmoothMotion = enabled;
        var damageNumbers = new CheckButton
        {
            Text = "Projectile Damage Numbers", ButtonPressed = panel.ProjectileDamageNumbers.ButtonPressed,
            TooltipText = panel.ProjectileDamageNumbers.TooltipText, FocusMode = Control.FocusModeEnum.None
        };
        damageNumbers.AddThemeFontSizeOverride("font_size", 13);
        animation.AddChild(damageNumbers);
        damageNumbers.Toggled += enabled => panel.ProjectileDamageNumbers.ButtonPressed = enabled;
        panel.ProjectileDamageNumbers.Toggled += enabled => damageNumbers.SetPressedNoSignal(enabled);
    }

    private void ApplyDarknessDetection() =>
        grid?.ConfigureDarknessDetection(darknessAffectsDetection ? darkness : 0f, nightConfig);

    private Material[] litUnitMaterials;
    private ShaderMaterial shadowReceiver, plateauReceiver;
    private BenchmarkLighting benchmarkLighting;
    private bool RealBenchmarkShadows => benchmarkLighting == BenchmarkLighting.RealShadows;
    private bool FakeBenchmarkShadows => panel.GroundShadows && !RealBenchmarkShadows;

    private void ConfigureBenchmarkLighting(ShaderMaterial slate)
    {
        panel.LightingChanged += mode =>
        {
            benchmarkLighting = mode;
            if (mode != BenchmarkLighting.Current && benchmarkSun == null) CreateBenchmarkSun();
            if (RealBenchmarkShadows && shadowReceiver == null)
            {
                shadowReceiver = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>("res://WORLD/TERRAIN/RENDERING/SteelSlateShadowReceiver.gdshader")
                };
                plateauReceiver = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>("res://WORLD/TERRAIN/RENDERING/PlateauShadowReceiver.gdshader")
                };
                foreach (string parameter in new[] { "stone_noise", "stone_normal", "slate_color",
                    "patch_scale", "grain_scale", "relief", "sheen", "seam_strength", "show_map_boundary" })
                    shadowReceiver.SetShaderParameter(parameter, slate.GetShaderParameter(parameter));
            }
            if (benchmarkSun != null)
            {
                benchmarkSun.Visible = mode != BenchmarkLighting.Current;
                benchmarkSun.ShadowEnabled = RealBenchmarkShadows;
            }
            RefreshBenchmarkGroundLighting();
            ApplyArmyLighting();
        };
        panel.ShadowDistanceChanged += distance =>
        {
            if (benchmarkSun != null) benchmarkSun.DirectionalShadowMaxDistance = distance;
        };
    }

    private CheckButton CreateCircleMeshToggle()
    {
        var toggle = new CheckButton
        {
            Text = "Animated Circle Infantry",
            TooltipText = "Switch Circle Infantry between the robot and classic mesh during battle.",
            ButtonPressed = battleUnitVisuals.UseCircleRobotMesh
        };
        toggle.Toggled += SetBattleCircleMesh;
        return toggle;
    }

    private void SetBattleCircleMesh(bool enabled)
    {
        if (enabled == battleUnitVisuals.UseCircleRobotMesh) return;
        battleUnitVisuals.UseCircleRobotMesh = enabled;
        soldierMeshes = FacetedSoldierMeshes.Create(catalog, battleUnitVisuals);
        if (litUnitMaterials != null)
            litUnitMaterials = BattlefieldLighting.CreateUnitMaterials(catalog, battleUnitVisuals);
        if (armyRenderer == null) return;

        // Batch strides differ between the meshes. Rebuild the renderer against the same live state.
        RemoveChild(armyRenderer);
        armyRenderer.QueueFree();
        for (int id = 0; id < units.Count; id++)
            if (units.Health[id] > 0f) units.Dirty[id] = true;
        CreateArmyRenderer();
    }

    private void CreateArmyRenderer()
    {
        armyRenderer = new ArmyRenderer();
        AddChild(armyRenderer);
        armyRenderer.Initialize(units, soldierMeshes, soldierShadow, FakeBenchmarkShadows, battleUnitVisuals);
        ApplyArmyLighting();
        armyRenderer.SetShieldShellsVisible(panel.ShowShieldShells);
    }

    private void CreateBenchmarkSun()
    {
        benchmarkSun = BattlefieldLighting.AddSun(this);
        benchmarkSun.DirectionalShadowMaxDistance = panel.ShadowDistance;
        ApplyBattlefieldLight();
        litUnitMaterials = BattlefieldLighting.CreateUnitMaterials(catalog, battleUnitVisuals);
    }

    private void RefreshBenchmarkGroundLighting()
    {
        Material receiver = RealBenchmarkShadows ? shadowReceiver : null;
        flatGround.MaterialOverride = receiver;
        flatGround.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        if (terrainMeshes != null)
            foreach (Node child in terrainMeshes.GetChildren())
                if (child is MeshInstance3D chunk)
                {
                    chunk.MaterialOverride = RealBenchmarkShadows ? plateauReceiver : null;
                    chunk.CastShadow = RealBenchmarkShadows ? GeometryInstance3D.ShadowCastingSetting.On :
                        GeometryInstance3D.ShadowCastingSetting.Off;
                }
    }

    private void ApplyArmyLighting()
    {
        battleWalls.CastShadow = RealBenchmarkShadows ? GeometryInstance3D.ShadowCastingSetting.On :
            GeometryInstance3D.ShadowCastingSetting.Off;
        battleObstacleShadows.Visible = FakeBenchmarkShadows;
        armyRenderer?.SetShadowsVisible(FakeBenchmarkShadows);
        armyRenderer?.SetBattlefieldLighting(
            autoBattlerPlaytestMap == null && benchmarkLighting == BenchmarkLighting.Current ? null : litUnitMaterials,
            RealBenchmarkShadows);
    }
}
