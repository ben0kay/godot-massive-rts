// Owns the optional camera-space weather pass and advances its world-space drift.
using Godot;

namespace MassiveRts;

internal sealed class BattlefieldWeather
{
    private readonly Camera3D camera;
    internal BattlefieldLightning Lightning { get; }
    private MeshInstance3D overlay;
    private ShaderMaterial material;
    private float driftOffset, cloudPhase, rainPhase;
    private Vector2 cloudOffset, cloudVelocity;
    private NoiseTexture2D cloudNoise;
    private ObstacleRectangle[] water;
    private bool waterMaskBound;

    internal readonly record struct FogSettings(bool Enabled, float Mist, float Drift, float Haze, bool RiverMist);
    internal FogSettings Fog { get; private set; } = StartingFog;
    internal event System.Action FogChanged;

    internal readonly record struct CloudSettings(bool Enabled, float Coverage, float Intensity, float Scale,
        float Softness, float Speed, float Direction, float Variation, int Seed);
    internal CloudSettings Clouds { get; private set; } = StartingClouds;
    internal event System.Action CloudsChanged;

    internal enum WeatherPreset { Clear, PartlyCloudy, Overcast, Misty, LightRain, HeavyRain, Custom }

    internal readonly record struct RainSettings(bool Enabled, float Intensity, float Length, float Speed,
        float Opacity, float WindInfluence, float Wetness);
    private static readonly FogSettings StartingFog = new(false, .03f, 2.2f, .24f, true);
    private static readonly CloudSettings StartingClouds = new(false, .26f, .70f, 44f, .65f, 4.1f, 45f, .31f, 42);
    private static readonly RainSettings StartingRain = new(false, .35f, 14f, 1f, .35f, .35f, 0f);
    internal RainSettings Rain { get; private set; } = StartingRain;
    internal WeatherPreset Preset { get; private set; } = WeatherPreset.Clear;
    internal event System.Action RainChanged, PresetChanged;
    private float overcast;
    private bool RainActive => Rain.Enabled && Rain.Intensity > 0f && Rain.Opacity > 0f;

    private bool FogActive => Fog.Enabled && (Fog.Mist > 0f || Fog.Haze > 0f);
    private bool CloudsActive => Clouds.Enabled && Clouds.Coverage > 0f && Clouds.Intensity > 0f;

    // The compiled water footprint already excludes rocks and bridge decks.
    internal void SetWater(ObstacleRectangle[] rectangles) => water = rectangles;


    internal BattlefieldWeather(Camera3D camera, System.Func<float> boundary, System.Func<float, float, float> heightAt)
    {
        this.camera = camera;
        Lightning = new BattlefieldLightning(camera, boundary, heightAt);
        Lightning.Changed += MarkCustom;
    }

    internal void ConfigureFog(FogSettings settings)
    {
        if (Fog == settings) return;
        Fog = settings;
        RefreshPass();
        FogChanged?.Invoke();
        MarkCustom();
    }

    internal void ConfigureClouds(CloudSettings settings)
    {
        if (Clouds == settings) return;
        Clouds = settings;
        UpdateCloudVelocity();
        RefreshPass();
        CloudsChanged?.Invoke();
        MarkCustom();
    }

    internal void ConfigureRain(RainSettings settings)
    {
        if (Rain == settings) return;
        Rain = settings;
        RefreshPass();
        RainChanged?.Invoke();
        MarkCustom();
    }

    // =========================================================
    internal sealed record PresetWeather(WeatherPreset Preset, FogSettings Fog, CloudSettings Clouds,
        RainSettings Rain, BattlefieldLightning.Settings Lightning, float Overcast);

    internal PresetWeather CapturePresetWeather() => new(Preset, Fog, Clouds, Rain, Lightning.Current, overcast);

    internal void RestorePresetWeather(PresetWeather starting)
    {
        Fog = starting.Fog;
        Clouds = starting.Clouds;
        Rain = starting.Rain;
        overcast = starting.Overcast;
        Lightning.Configure(starting.Lightning);
        Preset = starting.Preset;
        UpdateCloudVelocity();
        RefreshPass();
    }

    private void MarkCustom()
    {
        if (Preset == WeatherPreset.Custom) return;
        Preset = WeatherPreset.Custom;
        PresetChanged?.Invoke();
    }

    internal void ApplyPreset(WeatherPreset preset)
    {
        if (preset == WeatherPreset.Custom)
        {
            MarkCustom();
            return;
        }

        if (preset == WeatherPreset.Clear) Lightning.ResetSettings();
        (Fog, Clouds, Rain, overcast) = preset switch
        {
            WeatherPreset.PartlyCloudy => (StartingFog, StartingClouds with { Enabled = true }, StartingRain, 0f),
            WeatherPreset.Overcast => (StartingFog with { Enabled = true, Mist = 0f, Haze = .50f },
                StartingClouds with { Enabled = true, Coverage = .80f, Intensity = .12f }, StartingRain, .12f),
            WeatherPreset.Misty => (StartingFog with { Enabled = true, Mist = .80f, Haze = .55f },
                StartingClouds, StartingRain, .03f),
            WeatherPreset.LightRain => (StartingFog with { Enabled = true, Mist = .15f, Haze = .48f },
                StartingClouds with { Enabled = true, Coverage = .82f, Intensity = .10f },
                StartingRain with { Enabled = true, Wetness = .42f }, .12f),
            WeatherPreset.HeavyRain => (StartingFog with { Enabled = true, Mist = .30f, Haze = .78f },
                StartingClouds with { Enabled = true, Coverage = .92f, Intensity = .14f },
                StartingRain with { Enabled = true, Intensity = .78f, Length = 22f, Speed = 1.35f,
                    Opacity = .47f, WindInfluence = .60f, Wetness = .78f }, .22f),
            _ => (StartingFog, StartingClouds, StartingRain, 0f)
        };
        Preset = preset;
        UpdateCloudVelocity();
        RefreshPass();
        FogChanged?.Invoke();
        CloudsChanged?.Invoke();
        RainChanged?.Invoke();
        PresetChanged?.Invoke();
    }

    private void UpdateCloudVelocity() =>
        cloudVelocity = Vector2.Right.Rotated(Mathf.DegToRad(Clouds.Direction)) * Clouds.Speed;

    private void RefreshPass()
    {
        if (!FogActive && !CloudsActive && !RainActive && Rain.Wetness <= 0f && overcast <= 0f)
        {
            if (overlay != null) overlay.Hide();
            return;
        }

        if (overlay == null)
        {
            material = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://VISUALS/WEATHER/BattlefieldWeather.gdshader")
            };
            overlay = new MeshInstance3D
            {
                Name = "Battlefield Weather",
                Position = new Vector3(0f, 0f, -2f),
                Mesh = new QuadMesh { Size = new Vector2(2f, 2f), Material = material },
                ExtraCullMargin = 16f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            camera.AddChild(overlay);
        }
        if (FogActive && Fog.RiverMist && !waterMaskBound)
        {
            BindWaterMask();
            waterMaskBound = true;
        }
        material.SetShaderParameter("fog_enabled", FogActive);
        material.SetShaderParameter("mist_density", Fog.Mist);
        material.SetShaderParameter("haze_density", Fog.Haze);
        material.SetShaderParameter("river_mist", Fog.RiverMist);
        material.SetShaderParameter("clouds_enabled", CloudsActive);
        // Composite after forest floor, marsh and roads, before transparent combat effects in rain or clouds.
        material.RenderPriority = CloudsActive || RainActive || Rain.Wetness > 0f || overcast > 0f ? -10 : 1;
        material.SetShaderParameter("rain_profile", new Vector4(RainActive ? Rain.Intensity : 0f,
            Rain.Length, Rain.Opacity, Rain.WindInfluence));
        material.SetShaderParameter("rain_wind", Vector2.Right.Rotated(Mathf.DegToRad(Clouds.Direction)));
        material.SetShaderParameter("rain_phase", rainPhase);
        material.SetShaderParameter("wetness", Rain.Wetness);
        material.SetShaderParameter("overcast", overcast);
        if (CloudsActive) BindClouds();
        overlay.Show();
    }

    // Reuse one seamless noise texture. The seed selects an offset without rebuilding it.
    private void BindClouds()
    {
        if (cloudNoise == null)
        {
            cloudNoise = new NoiseTexture2D
            {
                Width = 256, Height = 256, Seamless = true, GenerateMipmaps = true,
                Noise = new FastNoiseLite { Seed = 7231, Frequency = .025f, FractalOctaves = 3 }
            };
            material.SetShaderParameter("cloud_noise", cloudNoise);
        }
        using var random = new RandomNumberGenerator { Seed = unchecked((ulong)Clouds.Seed) };
        material.SetShaderParameter("cloud_origin", new Vector2(random.Randf(), random.Randf()));
        material.SetShaderParameter("cloud_profile", new Vector4(Clouds.Coverage, Clouds.Intensity,
            Clouds.Scale, Clouds.Softness));
        material.SetShaderParameter("cloud_variation", Clouds.Variation);
        material.SetShaderParameter("cloud_offset", cloudOffset);
        material.SetShaderParameter("cloud_phase", new Vector2(Mathf.Cos(cloudPhase), Mathf.Sin(cloudPhase)));
    }

    // Rasterize soft banks once on enable. The shader only needs one filtered lookup.
    private void BindWaterMask()
    {
        if (water == null || water.Length == 0) return;
        const float bankFade = 5f;
        const int maxSide = 512;
        Vector2 min = water[0].Min, max = water[0].Max;
        foreach (var area in water)
        {
            min = min.Min(area.Min);
            max = max.Max(area.Max);
        }
        Vector2 border = Vector2.One * (bankFade + 2f);
        min -= border;
        Vector2 size = max + border - min;
        float spacing = Mathf.Max(1f, Mathf.Max(size.X, size.Y) / maxSide);
        int width = Mathf.Min(maxSide, Mathf.CeilToInt(size.X / spacing));
        int height = Mathf.Min(maxSide, Mathf.CeilToInt(size.Y / spacing));
        size = new Vector2(width, height) * spacing;
        var data = new byte[width * height];

        foreach (var area in water)
        {
            Vector2 low = area.Min, high = area.Max;
            int left = Mathf.Max(0, Mathf.FloorToInt((low.X - bankFade - min.X) / spacing));
            int right = Mathf.Min(width - 1, Mathf.CeilToInt((high.X + bankFade - min.X) / spacing));
            int top = Mathf.Max(0, Mathf.FloorToInt((low.Y - bankFade - min.Y) / spacing));
            int bottom = Mathf.Min(height - 1, Mathf.CeilToInt((high.Y + bankFade - min.Y) / spacing));
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                Vector2 point = min + new Vector2(x + 0.5f, y + 0.5f) * spacing;
                float distance = point.DistanceTo(point.Max(low).Min(high));
                byte density = (byte)Mathf.RoundToInt((1f - Mathf.SmoothStep(0f, bankFade, distance)) * 255f);
                int index = y * width + x;
                if (density > data[index]) data[index] = density;
            }
        }
        using var image = Image.CreateFromData(width, height, false, Image.Format.R8, data);
        material.SetShaderParameter("water_mask", ImageTexture.CreateFromImage(image));
        material.SetShaderParameter("water_bounds", new Vector4(min.X, min.Y, size.X, size.Y));
    }

    internal void Advance(float delta)
    {
        if (FogActive && Fog.Drift > 0f)
        {
            driftOffset += delta * Fog.Drift;
            material.SetShaderParameter("drift_offset", driftOffset);
        }
        if (RainActive && Rain.Speed > 0f)
        {
            rainPhase = Mathf.PosMod(rainPhase + delta * Rain.Speed * 7f, 4096f);
            material.SetShaderParameter("rain_phase", rainPhase);
        }
        if (!CloudsActive || (Clouds.Speed <= 0f && Clouds.Variation <= 0f)) return;
        cloudOffset += cloudVelocity * delta;
        cloudPhase = Mathf.PosMod(cloudPhase + delta * .035f, Mathf.Tau);
        material.SetShaderParameter("cloud_offset", cloudOffset);
        material.SetShaderParameter("cloud_phase", new Vector2(Mathf.Cos(cloudPhase), Mathf.Sin(cloudPhase)));
    }
}
