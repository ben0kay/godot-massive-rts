// Tunes automatic overhead framing and holds session-only render comparisons.
using Godot;

namespace MassiveRts;

internal enum StrategicCameraMode { Automatic, Angled, Overhead }
internal enum StrategicRepresentation { Automatic, Full3D, Icons }

public partial class StrategicViewSettings : Resource
{
    [Export] public bool EnableAutomaticOverhead { get; set; } = true;
    [Export] public bool EnableStrategicIcons { get; set; } = true;
    [Export(PropertyHint.Range, "0.1,2,0.01")] public float StartMapScale { get; set; } = .42f;
    [Export(PropertyHint.Range, "0.1,2,0.01")] public float EndMapScale { get; set; } = 1.15f;
    [ExportGroup("Strategic Icons")]
    [Export(PropertyHint.Range, "5,60,1")] public int IconUpdatesPerSecond { get; set; } = 20;

    internal bool TrySampleIcons(ref ulong nextSampleMs)
    {
        int rate = Mathf.Clamp(IconUpdatesPerSecond, 5, 60);
        ulong now = Time.GetTicksMsec();
        if (rate < 60 && now < nextSampleMs) return false;
        nextSampleMs = now + (ulong)(1000 / rate);
        return true;
    }
    [Export(PropertyHint.Range, "0.25,3,0.05")] public float IconScale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,4,0.1")] public float IconOutlinePixels { get; set; } = 1.2f;
    [Export(PropertyHint.Range, "3,64,1")] public float MinimumIconPixels { get; set; } = 6f;
    [Export(PropertyHint.Range, "3,64,1")] public float MaximumIconPixels { get; set; } = 26f;
    [Export] public bool AdaptiveIconDensity { get; set; }
    [Export(PropertyHint.Range, "100,50000,100")] public int DensityStartUnits { get; set; } = 2500;
    [Export(PropertyHint.Range, "0.25,1,0.05")] public float DenseIconScaleFloor { get; set; } = .45f;
    [Export] public Vector4 GroundIconPixels { get; set; } = new(12f, 14f, 16f, 18f);
    [Export] public Vector4 HeavyAirStructureIconPixels { get; set; } = new(22f, 16f, 20f, 18f);

    internal float IconMinimum => Mathf.Clamp(MinimumIconPixels, 3f, 64f);
    internal float IconMaximum => Mathf.Clamp(MaximumIconPixels, IconMinimum, 64f);
    internal float OutlinePixels => Mathf.Clamp(IconOutlinePixels, 0f, 4f);
    internal float GlobalScale => Mathf.Clamp(IconScale, .25f, 3f);
    internal float DensityScale(int units)
    {
        if (!AdaptiveIconDensity || units <= DensityStartUnits) return 1f;
        float scale = Mathf.Sqrt(Mathf.Max(1, DensityStartUnits) / (float)units);
        return Mathf.Clamp(Mathf.Round(scale * 20f) / 20f, Mathf.Clamp(DenseIconScaleFloor, .25f, 1f), 1f);
    }

    private static StrategicViewSettings settings;
    internal static StrategicViewSettings Current =>
        settings ??= GD.Load<StrategicViewSettings>("res://VISUALS/CAMERA/StrategicViewSettings.tres") ?? new();

    internal static StrategicCameraMode Camera { get; set; }
    internal static StrategicRepresentation Representation { get; set; }
}
