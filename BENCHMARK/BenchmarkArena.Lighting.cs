// Owns the opt-in Benchmark lighting and shadow comparison.
using Godot;

namespace MassiveRts;

internal enum BenchmarkLighting { Current, Lit, RealShadows }

public partial class BenchmarkArena
{
    private DirectionalLight3D benchmarkSun, playtestSun;
    private BattlefieldNightConfig nightConfig;
    private float darkness, sunStrength = BattlefieldLighting.DefaultSunPercent / 100f,
        ambientFill = BattlefieldLighting.DefaultFillPercent / 100f;
    private const float DebugDayFill = .30f;
    private float debugMoonStrength = 1.72f, debugNightFill = .06f;
    private HSlider debugTimeOfDay;
    private bool darknessAffectsDetection;
    private int AuthoredDarkness => Mathf.Clamp(autoBattlerPlaytestMap?.LevelSettings?.DarknessPercent ?? 0, 0, 100);

    private void ConfigureDarkness()
    {
        nightConfig = BattlefieldLighting.LoadNightConfig();
        if (IsEditorClashTest) ambientFill = DebugDayFill;
        darkness = AuthoredDarkness / 100f;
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
        darkness = next;
        ApplyBattlefieldLight();
        ApplyDarknessDetection();
        panel.SetDarkness(percent);
        tacticalHud?.SetDarkness(percent);
        if (debugTimeOfDay != null) debugTimeOfDay.Value = percent;
    }

    private void ApplyBattlefieldLight() =>
        BattlefieldLighting.Apply(playtestSun ?? benchmarkSun, nightConfig, darkness, sunStrength, ambientFill,
            nightStrength: IsEditorClashTest ? debugMoonStrength * (BattlefieldLighting.DefaultSunPercent / 100f) : null,
            nightFill: IsEditorClashTest ? debugNightFill : null);

    private void AddClashLightingDebug(DirectionalLight3D sun, Basis defaultBasis)
    {
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        var box = new PanelContainer();
        layer.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        box.OffsetLeft = -372;
        box.MouseForcePassScrollEvents = false;
        box.OffsetRight = -12;
        box.OffsetTop = 48;
        box.OffsetBottom = 80;
        box.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("#172432ed"), new Color("#40586b"), 6));

        var column = new VBoxContainer();
        box.AddChild(column);
        var scroll = new ScrollContainer
        {
            Visible = false, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseForcePassScrollEvents = false
        };
        var sliders = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var header = UIButtonFactory.Create("▸ DEBUG", () => scroll.Visible = !scroll.Visible, UIButtonStyle.Compact);
        UIButtonFactory.ApplyDeploymentCompact(header);
        column.AddChild(header);
        column.AddChild(scroll);
        scroll.AddChild(sliders);

        void ResizeDebugPanel()
        {
            header.Text = scroll.Visible ? "▾ DEBUG" : "▸ DEBUG";
            float available = GetViewport().GetVisibleRect().Size.Y - box.OffsetTop
                - header.GetCombinedMinimumSize().Y - 28f;
            scroll.CustomMinimumSize = new Vector2(0f,
                Mathf.Clamp(sliders.GetCombinedMinimumSize().Y, 0f, Mathf.Max(0f, available)));
            box.ResetSize();
        }

        var viewport = GetViewport();
        viewport.SizeChanged += ResizeDebugPanel;
        box.TreeExiting += () => viewport.SizeChanged -= ResizeDebugPanel;
        sliders.MinimumSizeChanged += ResizeDebugPanel;
        scroll.VisibilityChanged += ResizeDebugPanel;
        var startingLighting = new System.Collections.Generic.List<(HSlider Slider, double Value)>();
        BattlefieldWeatherControls.AddPresets(sliders, weather, () =>
        {
            foreach (var (slider, value) in startingLighting) slider.Value = value;
        });
        var simulation = BenchmarkPanel.Section(sliders, "Simulation & Combat", false, out _);
        var lighting = BenchmarkPanel.Section(sliders, "Lighting & Time of Day", true, out _);
        BattlefieldWeatherControls.AddClouds(BenchmarkPanel.Section(sliders, "Clouds", false, out _), weather);
        BattlefieldWeatherControls.AddFog(BenchmarkPanel.Section(sliders, "Fog & Atmosphere", false, out _), weather);
        BattlefieldWeatherControls.AddRain(BenchmarkPanel.Section(sliders, "Rain & Weather", false, out _), weather);
        BattlefieldWeatherControls.AddLightning(BenchmarkPanel.Section(sliders, "Lightning & Storms", false, out _), weather);
        var rendering = BenchmarkPanel.Section(sliders, "Rendering & Effects", false, out _);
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

        HSlider Slider(string label, float value, float maximum, string suffix, string tooltip, System.Action<float> update)
        {
            var row = new HBoxContainer();
            lighting.AddChild(row);
            var text = new Label { Text = label, CustomMinimumSize = new Vector2(74, 0), TooltipText = tooltip };
            text.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(text);
            var range = new HSlider
            {
                MaxValue = maximum, Step = 1, Value = value, Scrollable = false,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None, TooltipText = tooltip
            };
            row.AddChild(range);
            var readout = new Label
            {
                Text = Readout(value), CustomMinimumSize = new Vector2(36, 0),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            readout.AddThemeFontSizeOverride("font_size", 12);
            row.AddChild(readout);
            range.ValueChanged += next =>
            {
                readout.Text = Readout(next);
                update((float)next);
            };
            startingLighting.Add((range, value));
            return range;

            string Readout(double amount) => $"{amount:0}{suffix}";
        }

        debugTimeOfDay = Slider("Time of Day", darkness * 100f, 100f, "%",
            "0% daylight · 100% night. Blends light color, strength and ambient fill.", SetDarkness);
        Slider("Day fill", ambientFill * 100f, 200f, "%", "Ambient fill at full daylight.", value =>
        {
            ambientFill = value / 100f;
            ApplyBattlefieldLight();
        });
        Slider("Night fill", debugNightFill * 100f, 200f, "%", "Effective ambient fill at full night.", value =>
        {
            debugNightFill = value / 100f;
            ApplyBattlefieldLight();
        });
        Slider("Daylight", sunStrength * 100f, 400f, "%", "Directional light strength at full daylight.", value =>
        {
            sunStrength = value / 100f;
            ApplyBattlefieldLight();
        });
        Slider("Moonlight", debugMoonStrength * 100f, 200f, "%", "Moonlight strength relative to the default daylight strength.", value =>
        {
            debugMoonStrength = value / 100f;
            ApplyBattlefieldLight();
        });
        Slider("Direction", 0f, 360f, "°", "Rotate the sun and moon direction around the battlefield.", value =>
        {
            sun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(value));
            BattlefieldLighting.SetLightDirection(sun);
        });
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
