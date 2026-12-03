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
    float ClearanceRadius = .45f, bool QuarterTurnRotation = false)
{
    // Bound cache size and batch variety per scenery chunk.
    internal const int MaxVariants = 24;
    internal int VariantCount => Math.Clamp(Variants, 1, MaxVariants);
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
