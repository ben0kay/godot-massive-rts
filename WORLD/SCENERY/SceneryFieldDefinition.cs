// Defines optional catalogue metadata for field placement and individual rendered clusters.
using System;
using Godot;

namespace MassiveRts;

internal enum FieldGameplay { Decorative, ReservedForGameplay }
internal enum FieldMapScaling { Fixed, ByMapWidth }

internal sealed record FieldGenerationProfile(
    float MaximumCoverage = .01f, int PatchCount = 4, int MinimumDimension = 3, int MaximumDimension = 8,
    Vector4 ShapeWeights = default, float MinimumAspect = 1f, float MaximumAspect = 2f,
    float EdgeIrregularity = .35f, int MinimumGap = 3, int AttemptBudget = 64,
    FieldMapScaling Scaling = FieldMapScaling.Fixed, int PatchLimit = 16, bool OrganicPatches = false);

internal sealed record FieldVisualProfile(
    Func<int, int, Mesh> ClusterProvider, int Variants = 1, int LodCount = 1, int ClustersPerCell = 1,
    float PositionJitter = .15f, float MinScale = .85f, float MaxScale = 1.15f,
    float MinHeightScale = .9f, float MaxHeightScale = 1.1f, int InstanceBudget = 2048,
    float ClearanceRadius = .45f, bool QuarterTurnRotation = false,
    FieldGrowthProfile Growth = null)
{
    // Bound cache size and batch variety per scenery chunk.
    internal const int MaxVariants = 24;
    internal int VariantCount => Math.Clamp(Variants, 1, MaxVariants);
    internal int BatchVariantCount(int tier) => Growth?.SupportsDensity == true
        ? Math.Min(VariantCount, tier == Growth.DefaultTier ? 8 : 4) : VariantCount;
    internal int PreviewVariantCount(int tier) => Growth?.SupportsDensity != true || tier == Growth.DefaultTier
        ? VariantCount : BatchVariantCount(tier);
    internal Mesh Cluster(int lod, int variant, int tier) => Growth?.SupportsDensity == true
        ? Growth.DensityProvider(lod, variant, tier) : ClusterProvider(lod, variant);
}

// Density is relative to the asset's authored sparsest and thickest tiers.
internal sealed record FieldGrowthProfile(
    Func<int, int, int, Mesh> DensityProvider = null, int DensityTiers = 1,
    float MinimumDensity = 0f, float MaximumDensity = 1f, float DefaultDensity = .5f,
    bool SupportsHeight = false, float MinimumHeight = .5f, float MaximumHeight = 1.5f,
    float DefaultHeight = 1f, bool SupportsEdgeFalloff = false, bool SupportsVariation = false)
{
    internal int TierCount => Math.Clamp(DensityTiers, 1, 5);
    internal bool SupportsDensity => DensityProvider != null && TierCount > 1 && MaximumDensity > MinimumDensity;
    internal int DefaultTier => Tier(DefaultDensity);
    internal int Tier(float density) => SupportsDensity
        ? Mathf.RoundToInt(Mathf.Clamp((density - MinimumDensity) / (MaximumDensity - MinimumDensity), 0f, 1f)
            * (TierCount - 1)) : 0;

    internal Vector4 Defaults => Normalize(null);

    // Saved components are density, height multiplier, edge falloff and interior variation.
    internal Vector4 Normalize(Vector4? saved)
    {
        var value = saved ?? new Vector4(DefaultDensity, DefaultHeight, 0f, 0f);
        return new Vector4(
            SupportsDensity ? Bounded(value.X, MinimumDensity, MaximumDensity, DefaultDensity) : DefaultDensity,
            SupportsHeight ? Bounded(value.Y, MinimumHeight, MaximumHeight, DefaultHeight) : 1f,
            SupportsDensity && SupportsEdgeFalloff ? Bounded(value.Z, 0f, 1f, 0f) : 0f,
            SupportsDensity && SupportsVariation ? Bounded(value.W, 0f, 1f, 0f) : 0f);
    }

    private static float Bounded(float value, float minimum, float maximum, float fallback) =>
        Mathf.Clamp(float.IsFinite(value) ? value : fallback, minimum, maximum);
}

internal sealed record SceneryFieldDefinition(FieldGenerationProfile Generation, FieldVisualProfile Visual,
    HabitatPreferences Habitat = null, FieldGameplay Gameplay = FieldGameplay.Decorative)
{
    // A stable ordinal salt shared by generation and appearance, independent of registration order.
    internal static uint IdSeed(string id)
    {
        uint hash = 2166136261u;
        foreach (char character in id)
            hash = unchecked((hash ^ character) * 16777619u);
        return hash;
    }
}
