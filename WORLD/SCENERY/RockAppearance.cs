// Describes a painted rock formation for the shared chunk mesh builder.
using Godot;

namespace MassiveRts;

internal delegate void RockGeometry(SurfaceTool surface, SurfaceTool shadows, RockStamp stamp);

internal readonly record struct RockStamp(Vector2I Cell, TerrainHeightField Terrain, float Height,
    Color Tint, int Neighbours, bool Broad, SceneryTier Tier, RockAppearance Appearance, float SnowCoverage = 0f);

internal sealed record RockAppearance(RockGeometry Build, Color? Tint = null, float HeightScale = 1f,
    float WidthScale = 1f, float HeightVariation = 1f, float GenerationWeight = 1f,
    bool LooseStones = false, RockSnowProfile Snow = null);

// Snow is a baked pigment on exposed faces, never a new collision or mesh layer.
internal sealed record RockSnowProfile(Color Pigment, float MinimumUpward = .48f, float Variation = .22f)
{
    internal const float DefaultCoverage = .85f;
    internal static readonly RockSnowProfile Natural = new(new Color("#d4dfe5"));

    internal static float ResolveCoverage(float saved, bool snowy) =>
        !snowy || !SceneryLodSettings.Current.EnableRockSnow ? 0f :
        Mathf.Clamp(float.IsFinite(saved) && saved >= 0f ? saved : DefaultCoverage, 0f, 1f);

    internal Color Apply(Color stone, float coverage, float upward, float variation)
    {
        if (coverage <= 0f) return stone;
        float threshold = Mathf.Clamp(MinimumUpward, 0f, .99f);
        float slope = Mathf.SmoothStep(threshold, Mathf.Min(1f, threshold + .24f), upward);
        float amount = Mathf.Clamp(coverage * (1f + (variation * 2f - 1f) * Mathf.Clamp(Variation, 0f, 1f)), 0f, 1f);
        return stone.Lerp(Pigment, amount * slope);
    }
}
