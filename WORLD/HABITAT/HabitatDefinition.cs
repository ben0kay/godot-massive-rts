// Defines overlapping terrain habitats and optional scenery authoring preferences.
using System;

namespace MassiveRts;

[Flags]
internal enum HabitatTags : ushort
{
    None = 0,
    OpenGround = 1 << 0,
    Woodland = 1 << 1,
    WoodlandInterior = 1 << 2,
    WoodlandEdge = 1 << 3,
    WaterEdge = 1 << 4,
    RockyGround = 1 << 5,
    Marshland = 1 << 6,
    FlatGround = 1 << 7,
    GentleSlope = 1 << 8,
    SteepSlope = 1 << 9
}

internal enum HabitatPreview { None, Overview, Slope, Elevation }

// Relative authoring weights, not probabilities. Null preferences are neutral.
// Hard requirements/exclusions are reserved for the later procedural integration.
internal sealed record HabitatPreferences(float OpenGround = 1f, float WoodlandEdge = 1f,
    float WoodlandInterior = 1f, float WaterEdge = 1f, float RockyGround = 1f,
    float Marshland = 1f, HabitatTags RequiredAny = HabitatTags.None,
    HabitatTags Excluded = HabitatTags.None);

internal sealed record HabitatAnalysisSettings(float WoodlandEdgeWidth = 8f,
    float WaterEdgeWidth = 5f, float RockProximity = 6f,
    float FlatSlopeDegrees = 5f, float SteepSlopeDegrees = 20f);
