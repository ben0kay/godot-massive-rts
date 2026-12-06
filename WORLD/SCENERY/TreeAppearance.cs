// Defines shared tree proportions and deterministic foliage sampling for scenery providers.
using System;
using Godot;

namespace MassiveRts;

internal sealed record TreeDistribution(bool Enabled = true, float RegularDensity = 1f, float DenseDensity = 1f,
    float RegularMinimumSpacing = 2f, float DenseMinimumSpacing = 1f, float PositionVariation = .8f);

internal enum TreeShadowShape { Pine, Oak, Birch, Acacia, BareBranches }

internal sealed record TreeAppearance(
    float WidthScale = 1.11f, float HeightScale = 1.5f,
    float BaseHeight = .96f, float HeightVariation = .48f,
    float BaseWidth = .72f, float WidthVariation = .51f,
    float CrownRadius = .56f, float CrownOffset = .25f,
    float CrownHeightScale = 1f, float TrunkWidthScale = 1f,
    float TrunkHeightScale = 1f, float TrunkCenter = .5f,
    Func<int, Mesh> TrunkProvider = null, float BoundsRadius = 4f,
    FoliagePalette Palette = null, string SnowVariant = null, TreeDistribution Distribution = null, bool PaintForestFloor = true,
    TreeShadowShape ShadowShape = TreeShadowShape.Pine)
{
    internal static readonly TreeAppearance Woodland = new();
    internal float MaximumWidth => (BaseWidth + WidthVariation) * WidthScale;

    internal TreeDimensions Sample(uint seed, uint shape, bool dense)
    {
        float baseHeight = BaseHeight + (seed & 255u) / 255f * HeightVariation;
        float scale = HeightScale * Mathf.Lerp(.9f, .8f, (seed & 255u) / 255f);
        float height = baseHeight * scale;
        float width = (BaseWidth + ((seed >> 8) & 255u) / 255f * WidthVariation) * WidthScale;
        if (dense) width *= .88f;
        float narrow = .84f + ((shape >> 8) & 255u) / 255f * .16f;
        float crownHeight = (.6f + baseHeight * .65f) * scale * (.94f + ((shape >> 16) & 255u) / 255f * .12f);
        float trunkWidth = width * TrunkWidthScale;
        return new(new Vector3(trunkWidth, height * TrunkHeightScale, trunkWidth),
            height * TrunkCenter, new Vector3(width, crownHeight * CrownHeightScale, width * narrow),
            height + CrownOffset * scale, width * CrownRadius, height + .35f * scale);
    }

    internal static uint JitterSeed(uint seed)
    {
        uint jitter = unchecked(seed * 0x7FEB352Du + 0xA511E9B3u);
        jitter ^= jitter >> 16;
        jitter = unchecked(jitter * 0x846CA68Bu);
        return jitter ^ (jitter >> 15);
    }

    internal static uint ShapeSeed(uint jitter)
    {
        uint shape = unchecked(jitter * 0x9E3779B9u + 0x85EBCA6Bu);
        return shape ^ (shape >> 16);
    }
}

internal readonly record struct TreeDimensions(Vector3 TrunkScale, float TrunkY, Vector3 CrownScale,
    float CrownY, float Radius, float ShadowHeight);

internal readonly record struct SeasonalFoliage(float Coverage, float Progression, float Variation);
internal readonly record struct FoliageStop(float Position, string Name, Color Color);

internal sealed record FoliagePalette(Color Base, Color Secondary, float MinBrightness, float MaxBrightness,
    FoliageStop[] Season = null, bool WoodlandTint = false, bool VaryWoodlandBrightness = false)
{
    internal static readonly FoliagePalette Pine = new(new(.87f, .97f, 1f), new(1f, .96f, .84f),
        .96f, 1.04f, WoodlandTint: true, VaryWoodlandBrightness: true);
    internal static readonly FoliagePalette LegacyCrown = Pine with { VaryWoodlandBrightness = false };
    // Deep, earthy seasonal pigments; neutral crown material controls overall brightness.
    internal static readonly FoliagePalette Oak = new(new("#376326"), new("#55732c"), .89f, 1.06f,
        new FoliageStop[] { new(0f, "Yellow", new("#ae8b2c")), new(.33f, "Amber", new("#ad6827")),
            new(.67f, "Orange", new("#a65320")), new(1f, "Red", new("#823028")) });

    internal Color Sample(uint seed, uint shape, SeasonalFoliage settings)
    {
        if (WoodlandTint)
        {
            var tint = Base.Lerp(Secondary, (shape >> 24) / 255f);
            if (!VaryWoodlandBrightness) return tint;
            uint colourSeed = unchecked(shape * 0x27D4EB2Du + 0x165667B1u);
            colourSeed ^= colourSeed >> 15;
            return Brighten(tint, Mathf.Lerp(MinBrightness, MaxBrightness, (colourSeed & 0xffffu) / 65535f));
        }
        var color = Base.Lerp(Secondary, Sample01(seed ^ 0x94D049BBu));
        if (Season is { Length: > 0 } && Sample01(seed ^ 0xAC5A29D7u) < Mathf.Clamp(settings.Coverage, 0f, 1f))
        {
            float spread = Mathf.Clamp(settings.Variation, 0f, 1f);
            float phase = Mathf.Clamp(settings.Progression + (Sample01(seed ^ 0xD1B54A35u) * 2f - 1f) * spread, 0f, 1f);
            color = Season[^1].Color;
            for (int i = 1; i < Season.Length; i++)
            {
                if (phase >= Season[i].Position) continue;
                var from = Season[i - 1];
                var to = Season[i];
                color = from.Color.Lerp(to.Color, (phase - from.Position) / (to.Position - from.Position));
                break;
            }
        }
        return Brighten(color, Mathf.Lerp(MinBrightness, MaxBrightness, Sample01(seed ^ 0xE32A1B67u)));
    }

    private static Color Brighten(Color color, float brightness) => new(color.R * brightness, color.G * brightness, color.B * brightness);

    private static float Sample01(uint seed)
    {
        seed = unchecked((seed ^ (seed >> 16)) * 0x7FEB352Du);
        seed = unchecked((seed ^ (seed >> 15)) * 0x846CA68Bu);
        return ((seed ^ (seed >> 16)) >> 8) / 16777216f;
    }
}
