// Resolves a type-wide visual tier from projected size and ordered hysteresis thresholds.
using Godot;

namespace MassiveRts;

internal enum UnitLodTier { Full, Reduced, Minimal }
internal enum UnitLodOverride { Automatic, Full, Reduced, Minimal }

internal readonly record struct UnitLodThresholds(float FullExit, float FullEnter, float MinimalEnter, float MinimalExit)
{
    internal static UnitLodThresholds Ordered(float fullExit, float fullEnter, float minimalEnter, float minimalExit)
    {
        minimalEnter = Mathf.Max(0f, Finite(minimalEnter, 12f));
        minimalExit = Mathf.Max(minimalEnter, Finite(minimalExit, 15f));
        fullExit = Mathf.Max(minimalExit, Finite(fullExit, 32f));
        fullEnter = Mathf.Max(fullExit, Finite(fullEnter, 38f));
        return new(fullExit, fullEnter, minimalEnter, minimalExit);

        static float Finite(float value, float fallback) => float.IsFinite(value) ? value : fallback;
    }

    internal UnitLodTier Select(UnitLodTier current, UnitLodOverride mode, bool enabled, float pixels)
    {
        if (mode != UnitLodOverride.Automatic) return (UnitLodTier)((int)mode - 1);
        if (!enabled || !float.IsFinite(pixels)) return UnitLodTier.Full;
        if (pixels >= (current == UnitLodTier.Full ? FullExit : FullEnter)) return UnitLodTier.Full;
        if (pixels < (current == UnitLodTier.Minimal ? MinimalExit : MinimalEnter)) return UnitLodTier.Minimal;
        return UnitLodTier.Reduced;
    }
}

internal static class UnitLodPolicy
{
    internal static bool ReduceOffscreenBatches { get; set; }
    internal static UnitLodOverride MeshOverride { get; set; }
    internal static float PixelsPerUnit(Viewport viewport)
    {
        var camera = viewport.GetCamera3D();
        return camera is IsometricCamera { FreeRoam: true } ? float.NaN : OrthographicScale.PixelsPerUnit(viewport, camera);
    }

    internal static float ReferenceSize(in UnitStats stats) => 2f * Mathf.Max(stats.Outline.RadiusX, stats.Outline.RadiusZ);
}
