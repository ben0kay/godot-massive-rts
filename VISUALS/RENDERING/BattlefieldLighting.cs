// Shared sun direction and lit materials for benchmark and campaign battles.
using Godot;

namespace MassiveRts;

internal static class BattlefieldLighting
{
    internal const int DefaultSunPercent = 350;
    internal const int DefaultFillPercent = 40;
    internal static BattlefieldNightConfig LoadNightConfig() =>
        GD.Load<BattlefieldNightConfig>("res://VISUALS/RENDERING/DefaultBattlefieldNight.tres");

    private static readonly Vector3 DefaultLightDirection = new Vector3(-0.48f, 0.70f, 0.53f).Normalized();
    private const string LightDirectionParameter = "battlefield_light_direction";
    private const string DarknessParameter = "battlefield_darkness";
    private static Color? daylightBackground;
    internal static float Darkness { get; private set; }
    private const string NightSurfaceParameter = "battlefield_surface_light";
    private const string AmbientFillParameter = "battlefield_ambient_fill";

    internal static void SetAmbientFill(float fill) =>
        RenderingServer.GlobalShaderParameterSet(AmbientFillParameter, fill);

    internal static void Apply(DirectionalLight3D sun, BattlefieldNightConfig night, float darkness,
        float strength = DefaultSunPercent / 100f, float fill = DefaultFillPercent / 100f,
        float? nightStrength = null, float? nightFill = null)
    {
        Darkness = darkness;
        var tint = Colors.White.Lerp(night.MoonlightTint, darkness);
        // Interpolate exposure in stops so dusk already reads darker on baked surfaces.
        float surface = Mathf.Pow(Mathf.Max(0.001f, night.UnshadedMultiplier), darkness);
        daylightBackground ??= RenderingServer.GetDefaultClearColor();
        RenderingServer.SetDefaultClearColor(daylightBackground.Value.Lerp(new Color("#050913"), darkness));
        RenderingServer.GlobalShaderParameterSet(DarknessParameter, darkness);
        if (sun != null)
        {
            sun.LightEnergy = Mathf.Lerp(strength, nightStrength ?? strength * night.SunMultiplier, darkness);
            sun.LightColor = tint;
        }
        SetLightDirection(sun);
        SetAmbientFill(Mathf.Lerp(fill, nightFill ?? fill * night.AmbientMultiplier, darkness));
        RenderingServer.GlobalShaderParameterSet(NightSurfaceParameter, new Vector3(tint.R, tint.G, tint.B) * surface);
    }

    internal static void SetLightDirection(DirectionalLight3D sun) =>
        RenderingServer.GlobalShaderParameterSet(LightDirectionParameter,
            sun == null ? DefaultLightDirection : sun.GlobalTransform.Basis.Z.Normalized());

    internal static void Reset()
    {
        Darkness = 0f;
        if (daylightBackground is Color background)
        {
            RenderingServer.SetDefaultClearColor(background);
            daylightBackground = null;
        }
        RenderingServer.GlobalShaderParameterSet(DarknessParameter, 0f);
        SetLightDirection(null);
        SetAmbientFill(DefaultFillPercent / 100f);
        RenderingServer.GlobalShaderParameterSet(NightSurfaceParameter, Vector3.One);
    }

    internal static DirectionalLight3D AddSun(Node3D battlefield)
    {
        var sun = new DirectionalLight3D
        {
            Name = "BattlefieldSun",
            LightEnergy = DefaultSunPercent / 100f,
            Basis = Basis.LookingAt(-DefaultLightDirection, Vector3.Up),
            ShadowEnabled = false
        };
        battlefield.AddChild(sun);
        return sun;
    }

    internal static ShaderMaterial CreateVertexSurface() =>
        new() { Shader = GD.Load<Shader>("res://VISUALS/RENDERING/BattlefieldVertexSurface.gdshader") };

    internal static ShaderMaterial CreateDecorativeSurface(SurfaceFinish finish = SurfaceFinish.Legacy)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://VISUALS/RENDERING/BattlefieldDecorativeSurface.gdshader") };
        SurfaceFinishBinding.ApplyNaturalSurface(material, finish);
        return material;
    }

    internal static Material[] CreateUnitMaterials(RuntimeUnitCatalog catalog, UnitVisualConfig unitVisuals)
    {
        var shader = GD.Load<Shader>("res://VISUALS/RENDERING/BattlefieldUnitLit.gdshader");
        var crackMask = unitVisuals.UseUnitFracture
            ? GD.Load<Texture2D>("res://VISUALS/FEEDBACK/UNIT_HITS/UnitCrackMask.svg") : null;
        var materials = new Material[catalog.Count];
        for (int i = 0; i < catalog.Count; i++)
        {
            var outline = catalog[i].Outline;
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("show_fracture", crackMask != null);
            material.SetShaderParameter("use_two_tone_armor",
                FacetedSoldierMeshes.UsesTwoToneArmor(catalog[i].Id, outline, unitVisuals));
            FacetedSoldierMeshes.ConfigureInfantryAnimation(material, unitVisuals, catalog[i].Id, catalog[i].Height);
            if (catalog.IndependentPrimary(i) is PrimaryTurret turret)
                FacetedSoldierMeshes.ConfigureTurret(material, turret.Weapon.Pose.Origin, catalog.RoofWeaponFor(i)?.Weapon.Pose.Origin);
            if (crackMask != null) material.SetShaderParameter("crack_mask", crackMask);
            material.SetShaderParameter("half_extent", new Vector2(outline.RadiusX, outline.RadiusZ));
            material.SetShaderParameter("darkness", Mathf.Clamp(unitVisuals.CrackDarkness, 0f, 1f));
            materials[i] = material;
        }
        return materials;
    }
}

// The editor and its visual previews use the same endpoints as Test Clash.
internal sealed class BattlefieldLightSettings(bool editorView)
{
    internal float Darkness;
    internal float DayStrength = BattlefieldLighting.DefaultSunPercent / 100f;
    internal float DayFill = editorView ? .30f : BattlefieldLighting.DefaultFillPercent / 100f;
    internal float NightFill = .06f;
    internal float MoonScale = 1.72f;

    internal void Apply(DirectionalLight3D sun, BattlefieldNightConfig night) =>
        BattlefieldLighting.Apply(sun, night, Darkness, DayStrength, DayFill,
            nightStrength: editorView ? MoonScale * (BattlefieldLighting.DefaultSunPercent / 100f) : null,
            nightFill: editorView ? NightFill : null);
}
