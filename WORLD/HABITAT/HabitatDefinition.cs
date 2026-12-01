// Defines overlapping terrain habitats and optional scenery authoring preferences.
using System;
using Godot;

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

internal enum HabitatPreview
{
    None, Overview, Slope, Elevation, WoodlandInterior, WoodlandEdge,
    WaterEdge, RockyGround, OpenGround, Marshland
}

// Relative authoring weights, not probabilities. Null preferences are neutral.
// Requirements and exclusions apply only during enabled procedural habitat scatter.
internal sealed record HabitatPreferences(float OpenGround = 1f, float WoodlandEdge = 1f,
    float WoodlandInterior = 1f, float WaterEdge = 1f, float RockyGround = 1f,
    float Marshland = 1f, HabitatTags RequiredAny = HabitatTags.None,
    HabitatTags Excluded = HabitatTags.None)
{
    // Read-only authoring inspection uses the same values as procedural scatter.
    internal (string Name, float Weight)[] DisplayWeights() => new[]
    {
        ("Open ground", OpenGround), ("Woodland edge", WoodlandEdge),
        ("Woodland interior", WoodlandInterior), ("Water edge", WaterEdge),
        ("Rocky ground", RockyGround), ("Marshland", Marshland)
    };

    // =========================================================
    internal float Weight(HabitatTags tags, float influence)
    {
        if (influence <= 0f) return 1f;
        if ((tags & Excluded) != 0 || (RequiredAny != HabitatTags.None && (tags & RequiredAny) == 0))
            return 0f;

        // Specialised habitats may overlap. Average those weights; open ground
        // is the fallback rather than diluting a riverbank or rocky edge.
        float total = 0f;
        int count = 0;
        Include(HabitatTags.WoodlandEdge, WoodlandEdge);
        Include(HabitatTags.WoodlandInterior, WoodlandInterior);
        Include(HabitatTags.WaterEdge, WaterEdge);
        Include(HabitatTags.RockyGround, RockyGround);
        Include(HabitatTags.Marshland, Marshland);
        float suitability = count > 0 ? total / count :
            (tags & HabitatTags.OpenGround) != 0 ? Mathf.Clamp(OpenGround, 0f, 1f) : 1f;
        return Mathf.Lerp(1f, suitability, Mathf.Clamp(influence, 0f, 1f));

        void Include(HabitatTags flag, float weight)
        {
            if ((tags & flag) == 0) return;
            total += Mathf.Clamp(weight, 0f, 1f);
            count++;
        }
    }
}

internal sealed record HabitatAnalysisSettings(float WoodlandEdgeWidth = 8f,
    float WaterEdgeWidth = 5f, float RockProximity = 6f,
    float FlatSlopeDegrees = 5f, float SteepSlopeDegrees = 20f)
{
    internal const float MaxProximityWidth = 40f;
}
