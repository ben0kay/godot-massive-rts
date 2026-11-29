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
    private bool darknessAffectsDetection;
    private int AuthoredDarkness => Mathf.Clamp(autoBattlerPlaytestMap?.LevelSettings?.DarknessPercent ?? 0, 0, 100);

    private void ConfigureDarkness()
    {
        nightConfig = BattlefieldLighting.LoadNightConfig();
        if (IsEditorClashTest) nightConfig = (BattlefieldNightConfig)nightConfig.Duplicate();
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
    }

    private void ApplyBattlefieldLight() =>
        BattlefieldLighting.Apply(playtestSun ?? benchmarkSun, nightConfig, darkness, sunStrength, ambientFill);

    private void AddClashLightingDebug(DirectionalLight3D sun, Basis defaultBasis)
    {
        var layer = new CanvasLayer { Layer = 5 };
        AddChild(layer);
        var box = new PanelContainer();
        layer.AddChild(box);
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        box.OffsetLeft = -232;
        box.OffsetRight = -12;
        box.OffsetTop = 92;
        box.OffsetBottom = 128;
        box.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("#172432ed"), new Color("#40586b"), 8));

        var column = new VBoxContainer();
        box.AddChild(column);
        var sliders = new VBoxContainer { Visible = false };
        column.AddChild(UIButtonFactory.Create("DEBUG", () =>
        {
            sliders.Visible = !sliders.Visible;
            box.ResetSize();
        }, UIButtonStyle.Compact));
        column.AddChild(sliders);
        var classification = new CheckButton { Text = "Damage classification",
            ButtonPressed = DamageRules.DamageClassificationEnabled };
        sliders.AddChild(classification);
        classification.Toggled += enabled => DamageRules.DamageClassificationEnabled = enabled;

        void Slider(string label, float value, float maximum, string suffix, System.Action<float> update)
        {
            var text = new Label { Text = $"{label}  {value:0}{suffix}" };
            sliders.AddChild(text);
            var range = new HSlider
            {
                MaxValue = maximum, Step = 1, Value = value, Scrollable = false,
                FocusMode = Control.FocusModeEnum.None
            };
            sliders.AddChild(range);
            range.ValueChanged += next =>
            {
                text.Text = $"{label}  {next:0}{suffix}";
                update((float)next);
                ApplyBattlefieldLight();
            };
        }

        Slider("Moonlight strength", nightConfig.SunMultiplier * 100f, 200f, "%", value => nightConfig.SunMultiplier = value / 100f);
        Slider("Ambient fill", ambientFill * 100f, 200f, "%", value => ambientFill = value / 100f);
        Slider("Night ambient retention", nightConfig.AmbientMultiplier * 100f, 100f, "%", value => nightConfig.AmbientMultiplier = value / 100f);
        Slider("Daylight strength", sunStrength * 100f, 400f, "%", value => sunStrength = value / 100f);
        Slider("Light direction", 0f, 360f, "°", value => sun.Basis = defaultBasis.Rotated(Vector3.Up, Mathf.DegToRad(value)));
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
