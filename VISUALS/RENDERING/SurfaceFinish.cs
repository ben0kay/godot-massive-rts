// Selects the response of shared natural-surface materials at construction time.
using Godot;

namespace MassiveRts;

internal enum SurfaceFinish { Legacy, MatteFoliage, WoodBark, NaturalStone }

internal static class SurfaceFinishBinding
{
    internal static void ApplyNaturalSurface(ShaderMaterial material, SurfaceFinish finish)
    {
        float moonlightGain = finish switch
        {
            SurfaceFinish.MatteFoliage => .12f,
            SurfaceFinish.WoodBark => .10f,
            SurfaceFinish.NaturalStone => .08f,
            _ => -1f
        };
        material.SetShaderParameter("natural_moonlight_gain", moonlightGain);
    }
}
