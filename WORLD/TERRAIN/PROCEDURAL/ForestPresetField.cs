// Scores new forest layout presets; the existing generator owns eligibility and area selection.
using System;
using Godot;

namespace MassiveRts;

internal sealed class ForestPresetField
{
    private readonly record struct Peak(Vector2 Center, Vector2 Radius, float Bias);
    private readonly ProceduralBattlefield.ForestPattern pattern;
    private readonly Vector2 along, across;
    private readonly float phase;
    private readonly FastNoiseLite warpX, warpZ, variation;
    private readonly Peak[] peaks;

    private ForestPresetField(ProceduralBattlefield.ForestPattern pattern, int seed, Vector2 along, Vector2 across, float phase)
    {
        this.pattern = pattern;
        this.along = along;
        this.across = across;
        this.phase = phase;
        warpX = new FastNoiseLite { Seed = unchecked(seed ^ 0x196b71a3), Frequency = 3.6f };
        warpZ = new FastNoiseLite { Seed = unchecked(seed ^ 0x31fda82d), Frequency = 3.8f };
        variation = new FastNoiseLite { Seed = unchecked(seed ^ 0x571c92d1), Frequency = 5.2f };
        // Independent seed stream: the original canopy RNG is never consumed here.
        var random = new Random(unchecked(seed ^ 0x24d19e39));
        float Jitter() => ((float)random.NextDouble() - .5f) * .055f;
        if (pattern == ProceduralBattlefield.ForestPattern.MixedWoodland)
        {
            // Dominant woodland and smaller independent peaks. Radii establish
            // a strong area bias without reserving an inflexible forest quota.
            peaks = new[]
            {
                new Peak(new Vector2(-.17f + Jitter(), -.05f + Jitter()), new Vector2(.28f, .25f), .10f),
                new Peak(new Vector2(.24f + Jitter(), -.27f + Jitter()), new Vector2(.10f, .085f), .01f),
                new Peak(new Vector2(.30f + Jitter(), .02f + Jitter()), new Vector2(.105f, .09f), .00f),
                new Peak(new Vector2(.18f + Jitter(), .29f + Jitter()), new Vector2(.12f, .10f), .03f),
                new Peak(new Vector2(-.16f + Jitter(), .36f + Jitter()), new Vector2(.075f, .08f), -.01f),
                new Peak(new Vector2(-.29f + Jitter(), -.33f + Jitter()), new Vector2(.08f, .075f), -.02f)
            };
        }
        else if (pattern == ProceduralBattlefield.ForestPattern.TwinWoodlands)
        {
            peaks = new[]
            {
                new Peak(new Vector2(-.265f + Jitter(), -.035f + Jitter()), new Vector2(.215f, .30f), .02f),
                new Peak(new Vector2(.265f + Jitter(), .035f + Jitter()), new Vector2(.215f, .28f), .00f)
            };
        }
        else peaks = Array.Empty<Peak>();
    }

    internal static ForestPresetField Create(ProceduralBattlefield.ForestPattern pattern, int seed, Vector2 along, Vector2 across, float phase) =>
        pattern is ProceduralBattlefield.ForestPattern.MixedWoodland or ProceduralBattlefield.ForestPattern.TwinWoodlands or
            ProceduralBattlefield.ForestPattern.ForestBelt or ProceduralBattlefield.ForestPattern.PeripheralWoodland
            ? new ForestPresetField(pattern, seed, along, across, phase) : null;

    internal float Score(Vector2 point)
    {
        float roughness = variation.GetNoise2D(point.X, point.Y);
        // Warp in continuous map space so cell edges remain coherent.
        Vector2 warped = point + new Vector2(warpX.GetNoise2D(point.X, point.Y),
            warpZ.GetNoise2D(point.X, point.Y)) * .055f;
        float u = warped.Dot(along), v = warped.Dot(across);
        switch (pattern)
        {
            case ProceduralBattlefield.ForestPattern.MixedWoodland:
            case ProceduralBattlefield.ForestPattern.TwinWoodlands:
                float best = float.NegativeInfinity;
                foreach (var peak in peaks)
                {
                    Vector2 d = new((u - peak.Center.X) / peak.Radius.X, (v - peak.Center.Y) / peak.Radius.Y);
                    best = Mathf.Max(best, 1f - d.Length() + peak.Bias);
                }
                return best + roughness * .12f;
            case ProceduralBattlefield.ForestPattern.ForestBelt:
                float center = .13f * Mathf.Sin(u * 7.2f + phase) + .035f * Mathf.Sin(u * 14f + phase * .7f);
                float width = .115f + roughness * .035f;
                return 1f - Mathf.Abs(v - center) / width;
            case ProceduralBattlefield.ForestPattern.PeripheralWoodland:
                // Use world-aligned square distance for all four actual map edges.
                // Coherent variation produces irregular depths rather than a neat ring.
                float edgeDistance = .5f - Mathf.Max(Mathf.Abs(point.X), Mathf.Abs(point.Y));
                return 1f - edgeDistance * 5f + roughness * .47f +
                    warpX.GetNoise2D(point.X, point.Y) * .16f;
            default:
                return 0f;
        }
    }
}
