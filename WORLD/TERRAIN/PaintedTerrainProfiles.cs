// Defines the existing marsh and road appearance and ground mechanics profiles.
using Godot;

namespace MassiveRts;

internal enum TerrainOverlayBoundary { Legacy, Organic }

internal sealed record TerrainOverlayAppearance(string MaterialPath, string ShaderMode,
    TerrainOverlayBoundary Boundary, float HeightOffset, int RenderPriorityOffset, string DetailMaterialPath = null)
{
    internal ShaderMaterial CreateMaterial()
    {
        var material = (ShaderMaterial)GD.Load<ShaderMaterial>(MaterialPath).Duplicate();
        material.RenderPriority += RenderPriorityOffset;
        if (!string.IsNullOrEmpty(ShaderMode)) material.SetShaderParameter(ShaderMode, true);
        if (!string.IsNullOrEmpty(DetailMaterialPath))
        {
            // Reuse the existing mipmapped texture, not a second noise allocation.
            var detail = GD.Load<ShaderMaterial>(DetailMaterialPath);
            material.SetShaderParameter("ground_detail", detail.GetShaderParameter("ground_detail"));
        }
        return material;
    }
}

internal readonly record struct MarshTerrainMechanics(float Tier1Speed, float Tier2Speed,
    float Tier3Speed, float DepressionPerSample)
{
    internal float SpeedScale(float tier) => tier <= 2f
        ? Mathf.Lerp(Tier1Speed, Tier2Speed, Mathf.Clamp(tier - 1f, 0f, 1f))
        : Mathf.Lerp(Tier2Speed, Tier3Speed, Mathf.Clamp(tier - 2f, 0f, 1f));
}

internal readonly record struct RoadTerrainMechanics(float DefaultBonus, float MaximumBonus)
{
    internal float SpeedMultiplier(float mapBonus) =>
        1f + (float.IsFinite(mapBonus) ? Mathf.Clamp(mapBonus, 0f, MaximumBonus) : DefaultBonus);
}

internal static class PaintedTerrainProfiles
{
    internal const string FloorMaterial = "res://WORLD/WORLD_PAINT/ForestFloor.tres";
    internal const string MarshMaterial = "res://WORLD/WORLD_PAINT/MarshSurface.tres";
    internal const float DefaultRoadBonus = 0.2f;

    internal static readonly TerrainOverlayAppearance MarshAppearance =
        new(MarshMaterial, null, TerrainOverlayBoundary.Organic, 0.028f, 1, FloorMaterial);
    internal static readonly TerrainOverlayAppearance RoadAppearance =
        new(FloorMaterial, "road", TerrainOverlayBoundary.Legacy, 0.04f, 2);
    internal static readonly MarshTerrainMechanics Marsh = new(0.85f, 0.75f, 0.60f, 0.08f);
    internal static readonly RoadTerrainMechanics Road = new(DefaultRoadBonus, 0.5f);
}
