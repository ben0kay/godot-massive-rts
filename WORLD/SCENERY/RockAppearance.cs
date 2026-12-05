// Describes a painted rock formation for the shared chunk mesh builder.
using Godot;

namespace MassiveRts;

internal delegate void RockGeometry(SurfaceTool surface, SurfaceTool shadows, RockStamp stamp);

internal readonly record struct RockStamp(Vector2I Cell, TerrainHeightField Terrain, float Height,
    Color Tint, int Neighbours, bool Broad, SceneryTier Tier, RockAppearance Appearance);

internal sealed record RockAppearance(RockGeometry Build, Color? Tint = null, float HeightScale = 1f,
    float WidthScale = 1f, float HeightVariation = 1f, float GenerationWeight = 1f,
    bool LooseStones = false);
