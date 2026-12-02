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

    private void ConfigureDarkness()
    {
        nightConfig = BattlefieldLighting.LoadNightConfig();
        lightingSettings = new BattlefieldLightSettings(IsEditorClashTest) { Darkness = AuthoredDarkness / 100f };
        darknessAffectsDetection = autoBattlerPlaytestMap?.LevelSettings?.DarknessAffectsDetection ?? false;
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

    private void AddEngagementOptions(VBoxContainer section)
    {
        var note = new Label { Text = "Engagement performance (reload battle to apply)" };
        note.AddThemeFontSizeOverride("font_size", 12);
        section.AddChild(note);
        AddToggle("Schedule engagement decisions", forestSettings.EnableEngagementDecisionScheduling,
            enabled => forestSettings.EnableEngagementDecisionScheduling = enabled);
        AddToggle("Cache firing positions", forestSettings.EnableFiringPositionCaching,
            enabled => forestSettings.EnableFiringPositionCaching = enabled);
        AddToggle("Stagger scheduled decisions", forestSettings.EnableStaggeredEngagementDecisions,
            enabled => forestSettings.EnableStaggeredEngagementDecisions = enabled);
        AddToggle("Ordinary-combat fast paths", forestSettings.EnableEngagementFastPaths,
            enabled => forestSettings.EnableEngagementFastPaths = enabled);
        AddToggle("Predict current-position shots", forestSettings.EnableEngagementCurrentShotPrediction,
            enabled => forestSettings.EnableEngagementCurrentShotPrediction = enabled);
        AddToggle("Predict indirect projectile arcs", forestSettings.EnableEngagementIndirectArcPrediction,
            enabled => forestSettings.EnableEngagementIndirectArcPrediction = enabled);
        var frequency = new OptionButton { FocusMode = Control.FocusModeEnum.None };
        foreach (int hz in new[] { 1, 2, 4, 10, 60 }) frequency.AddItem($"Engagement planning {hz} Hz", hz);
        frequency.Select(frequency.GetItemIndex(forestSettings.EffectiveEngagementDecisionFrequency));
        frequency.ItemSelected += index => forestSettings.EngagementDecisionFrequency = frequency.GetItemId((int)index);
        section.AddChild(frequency);

        void AddToggle(string title, bool value, System.Action<bool> apply)
        {
            var toggle = new CheckButton { Text = title, ButtonPressed = value, FocusMode = Control.FocusModeEnum.None };
            toggle.AddThemeFontSizeOverride("font_size", 13);
            toggle.Toggled += enabled => apply(enabled);
            section.AddChild(toggle);
        }
    }

    private void ApplyBattlefieldLight() =>
        lightingSettings.Apply(playtestSun ?? benchmarkSun, nightConfig);

    private void AddClashLightingDebug(DirectionalLight3D sun, Basis defaultBasis)
    {
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        debugTimeOfDay = BattlefieldVisualDebug.AddTo(layer, 48f, weather, sun, defaultBasis, lightingSettings,
            SetDarkness, ApplyBattlefieldLight, out var sliders);
        var simulation = BenchmarkPanel.Section(sliders, "Simulation & Combat", false, out _);
        var rendering = BenchmarkPanel.Section(sliders, "Rendering & Effects", false, out _);
        unitDebugToggle = new CheckButton
        {
            Text = "Selected Unit Debug Visuals",
            TooltipText = "Show route details and red blocked cells for a single selected ground unit. Shift+F5 toggles both.",
            ButtonPressed = showUnitDebug,
            FocusMode = Control.FocusModeEnum.None
        };
        unitDebugToggle.AddThemeFontSizeOverride("font_size", 13);
        simulation.AddChild(unitDebugToggle);
        AddEngagementOptions(simulation);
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
        simulation.AddChild(classification);
        classification.Toggled += enabled => DamageRules.DamageClassificationEnabled = enabled;
        var smoothMotion = new CheckButton
        {
            Text = "Smooth Motion",
            TooltipText = "Interpolate soldier positions and facing between simulation ticks. Disable to compare rendering CPU cost.",
            ButtonPressed = panel.SmoothMotion,
            FocusMode = Control.FocusModeEnum.None
        };
        smoothMotion.AddThemeFontSizeOverride("font_size", 13);
        rendering.AddChild(smoothMotion);
        smoothMotion.Toggled += enabled => panel.SmoothMotion = enabled;
        var damageNumbers = new CheckButton
        {
            Text = "Projectile Damage Numbers", ButtonPressed = panel.ProjectileDamageNumbers.ButtonPressed,
            TooltipText = panel.ProjectileDamageNumbers.TooltipText, FocusMode = Control.FocusModeEnum.None
        };
        damageNumbers.AddThemeFontSizeOverride("font_size", 13);
        rendering.AddChild(damageNumbers);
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
