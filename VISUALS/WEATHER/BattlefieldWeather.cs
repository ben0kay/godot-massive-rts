// Owns the optional camera-space weather pass and advances its world-space drift.
using Godot;

namespace MassiveRts;

internal sealed class BattlefieldWeather
{
    private readonly Camera3D camera;
    private MeshInstance3D overlay;
    private ShaderMaterial material;
    private float driftOffset, cloudPhase;
    private Vector2 cloudOffset, cloudVelocity;
    private NoiseTexture2D cloudNoise;
    private ObstacleRectangle[] water;
    private bool waterMaskBound;

    internal readonly record struct FogSettings(bool Enabled, float Mist, float Drift, float Haze, bool RiverMist);
    internal FogSettings Fog { get; private set; } = new(false, .45f, 2f, .25f, true);
    internal event System.Action FogChanged;

    internal readonly record struct CloudSettings(bool Enabled, float Coverage, float Intensity, float Scale,
        float Softness, float Speed, float Direction, float Variation, int Seed);
    internal CloudSettings Clouds { get; private set; } = new(false, .45f, .25f, 120f, .65f, 3f, 45f, .20f, 42);
    internal event System.Action CloudsChanged;

    private bool FogActive => Fog.Enabled && (Fog.Mist > 0f || Fog.Haze > 0f);
    private bool CloudsActive => Clouds.Enabled && Clouds.Coverage > 0f && Clouds.Intensity > 0f;

    // The compiled water footprint already excludes rocks and bridge decks.
    internal void SetWater(ObstacleRectangle[] rectangles) => water = rectangles;


    internal BattlefieldWeather(Camera3D camera)
    {
        this.camera = camera;
    }

    internal void ConfigureFog(FogSettings settings)
    {
        if (Fog == settings) return;
        Fog = settings;
        RefreshPass();
        FogChanged?.Invoke();
    }

    internal void ConfigureClouds(CloudSettings settings)
    {
        if (Clouds == settings) return;
        Clouds = settings;
        cloudVelocity = Vector2.Right.Rotated(Mathf.DegToRad(settings.Direction)) * settings.Speed;
        RefreshPass();
        CloudsChanged?.Invoke();
    }

    private void RefreshPass()
    {
        if (!FogActive && !CloudsActive)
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
        // Composite shadows before the usual transparent shields, beams and glows.
        material.RenderPriority = CloudsActive ? -10 : 1;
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
        if (!CloudsActive || (Clouds.Speed <= 0f && Clouds.Variation <= 0f)) return;
        cloudOffset += cloudVelocity * delta;
        cloudPhase = Mathf.PosMod(cloudPhase + delta * .035f, Mathf.Tau);
        material.SetShaderParameter("cloud_offset", cloudOffset);
        material.SetShaderParameter("cloud_phase", new Vector2(Mathf.Cos(cloudPhase), Mathf.Sin(cloudPhase)));
    }
}
