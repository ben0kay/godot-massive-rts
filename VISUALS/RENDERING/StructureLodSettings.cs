// Tunes shared structure quality using the existing orthographic projection and hysteresis.
using Godot;

namespace MassiveRts;

public partial class StructureLodSettings : Resource
{
    private static StructureLodSettings current;
    public static StructureLodSettings Current => current ??=
        GD.Load<StructureLodSettings>("res://VISUALS/RENDERING/StructureLodSettings.tres") ?? new();

    [Export] public bool AdaptiveBuildings { get; set; } = true;
    [Export] public bool AdaptiveWalls { get; set; } = true;
    // Full exit, full re-entry, minimal entry, minimal exit, in pixels.
    [Export] public Vector4 BuildingPixels { get; set; } = new(36, 44, 13, 17);
    [Export] public Vector4 WallPixels { get; set; } = new(24, 30, 8, 11);

    internal static UnitLodOverride Buildings { get; set; }
    internal static UnitLodOverride Walls { get; set; }
    internal static UnitLodOverride Animation { get; set; }

    internal const double SampleSeconds = .10;
    internal static UnitLodThresholds Thresholds(Vector4 pixels) =>
        UnitLodThresholds.Ordered(pixels.X, pixels.Y, pixels.Z, pixels.W);

    internal static int AnimationHz(UnitLodTier tier) => tier switch
    {
        UnitLodTier.Minimal => 10,
        UnitLodTier.Reduced => 30,
        _ => 60
    };
}
