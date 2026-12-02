// Saved neutral pressure vent; visual size follows radius without changing hazard mechanics.
using Godot;

namespace MassiveRts;

[Tool]
public partial class GeothermalVent : Node3D
{
    private float radius = 7f;
    private int appearanceVariant;
    [Export] public float Radius
    {
        get => radius;
        set { radius = value; RefreshAppearance(); }
    }
    [Export(PropertyHint.Range, "0,2,1")] public int AppearanceVariant
    {
        get => appearanceVariant;
        set { appearanceVariant = value; RefreshAppearance(); }
    }
    [Export] public float DormantSeconds { get; set; } = 8f;
    [Export] public float WarningSeconds { get; set; } = 2f;
    [Export] public float EruptionSeconds { get; set; } = 1f;
    [Export] public float InitialOffset { get; set; }
    [Export] public float Strength { get; set; } = 1f;
    [Export] public float EruptionDamage { get; set; }

    internal const int MaxPerMap = 32;
    internal float EffectiveRadius => Setting(Radius, 7f, 1f, 20f);
    internal float Rest => Setting(DormantSeconds, 8f, 0.25f, 120f);
    internal float Warning => Setting(WarningSeconds, 2f, 0f, 30f);
    internal float Burst => Setting(EruptionSeconds, 1f, 0.1f, 15f);
    internal float Power => Setting(Strength, 1f, 0.1f, 3f);
    internal float Damage => Setting(EruptionDamage, 0f, 0f, 1000f);

    internal float VisualScale => Mathf.Sqrt(EffectiveRadius / 7f);
    internal float PickRadius => 2.1f * VisualScale;
    private static Mesh steamMesh;
    private static Material radiusMaterial;
    private MeshInstance3D baseView, stainView, steam, radiusView;
    private ShaderMaterial steamMaterial;
    private CommandTerrain terrainOwner;
    private SceneryTier visualTier;
    private TerrainHeightField stainTerrain;
    private Transform3D stainTransform;
    private float stainRadius = -1f;
    private int stainVariant = -1;

    public override void _EnterTree()
    {
        terrainOwner = GetParent() as CommandTerrain;
        if (terrainOwner != null)
        {
            terrainOwner.RegisterVent(this);
            terrainOwner.SurfaceChanged += RefreshSeat;
        }
        if (baseView != null) RefreshSeat();
    }

    public override void _ExitTree()
    {
        if (terrainOwner != null)
        {
            terrainOwner.SurfaceChanged -= RefreshSeat;
            terrainOwner.UnregisterVent(this);
        }
        terrainOwner = null;
        stainRadius = -1f;
    }

    private void RefreshSeat() => Seat(terrainOwner?.Field);

    public override void _Notification(int what)
    {
        if (what == NotificationTransformChanged && baseView != null && IsInsideTree())
            RefreshStain(terrainOwner?.Field);
    }

    public override void _Ready()
    {
        baseView = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(baseView, false, InternalMode.Back);
        stainView = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(stainView, false, InternalMode.Back);
        steamMesh ??= new QuadMesh { Size = new Vector2(2f, 3f) };
        steamMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://WORLD/TERRAIN/RENDERING/GeothermalSteam.gdshader") };
        steam = new MeshInstance3D { Mesh = steamMesh, MaterialOverride = steamMaterial, ExtraCullMargin = 8f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(steam, false, InternalMode.Back);
        SetActivity(0f);
        SetNotifyTransform(true);
        RefreshAppearance();
    }

    internal void Seat(TerrainHeightField terrain)
    {
        Vector3 at = GlobalPosition;
        at.Y = terrain?.At(at.X, at.Z) ?? 0f;
        if (at != GlobalPosition) GlobalPosition = at;
        RefreshStain(terrain);
    }

    // =========================================================
    private void RefreshAppearance()
    {
        if (baseView == null || !IsInsideTree()) return;
        baseView.Mesh = GeothermalFormationMesh.Get(appearanceVariant, visualTier);
        baseView.Scale = Vector3.One * VisualScale;
        steamMaterial?.SetShaderParameter("visual_scale", VisualScale);
        if (steam != null) steam.ExtraCullMargin = 8f * VisualScale + 1f;
        if (radiusView != null) radiusView.Scale = new Vector3(EffectiveRadius, 1f, EffectiveRadius);
        RefreshStain(terrainOwner?.Field);
        terrainOwner?.InvalidateVentLod();
    }

    private void RefreshStain(TerrainHeightField terrain)
    {
        if (stainView == null || !IsInsideTree()) return;
        int variant = Mathf.Clamp(appearanceVariant, 0, 2);
        if (ReferenceEquals(stainTerrain, terrain) && stainTransform == GlobalTransform &&
            stainRadius == EffectiveRadius && stainVariant == variant) return;
        stainTerrain = terrain;
        stainTransform = GlobalTransform;
        stainRadius = EffectiveRadius;
        stainVariant = variant;
        stainView.Mesh = GeothermalFormationMesh.BuildStain(this, terrain, variant);
    }

    internal void UpdateVisualTier(float pixelsPerUnit, bool strategic)
    {
        var next = strategic ? SceneryTier.Flat : SceneryLodSettings.Current.Select(
            SceneryLodSettings.Rocks, visualTier, pixelsPerUnit * PickRadius * 2f, false);
        if (baseView == null || next == visualTier) return;
        visualTier = next;
        baseView.Mesh = GeothermalFormationMesh.Get(appearanceVariant, next);
    }

    internal void SetActivity(float activity)
    {
        steamMaterial?.SetShaderParameter("activity", activity);
    }

    internal void ShowRadius(bool show)
    {
        if (show && radiusView == null)
        {
            radiusMaterial ??= new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.48f, 0.15f, 0.20f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = true
            };
            radiusView = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.98f, OuterRadius = 1f },
                MaterialOverride = radiusMaterial, Position = Vector3.Up * 0.18f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(radiusView, false, InternalMode.Back);
        }
        if (radiusView == null) return;
        radiusView.Visible = show;
        if (show) radiusView.Scale = new Vector3(EffectiveRadius, 1f, EffectiveRadius);
    }

    internal static float Setting(float value, float fallback, float min, float max) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;

}
