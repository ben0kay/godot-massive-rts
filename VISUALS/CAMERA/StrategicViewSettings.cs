// Tunes automatic overhead framing and holds session-only render comparisons.
using Godot;

namespace MassiveRts;

internal enum StrategicCameraMode { Automatic, Angled, Overhead }
internal enum StrategicRepresentation { Automatic, Full3D, Icons }

public partial class StrategicViewSettings : Resource
{
    [Export] public bool EnableAutomaticOverhead { get; set; } = true;
    [Export] public bool EnableStrategicIcons { get; set; } = true;
    [Export(PropertyHint.Range, "0.1,2,0.01")] public float StartMapScale { get; set; } = .72f;
    [Export(PropertyHint.Range, "0.1,2,0.01")] public float EndMapScale { get; set; } = 1.15f;
    private static StrategicViewSettings settings;
    internal static StrategicViewSettings Current =>
        settings ??= GD.Load<StrategicViewSettings>("res://VISUALS/CAMERA/StrategicViewSettings.tres") ?? new();

    internal static StrategicCameraMode Camera { get; set; }
    internal static StrategicRepresentation Representation { get; set; }
}
