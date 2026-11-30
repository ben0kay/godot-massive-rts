// Caches the shared armor shader configured for destroyed structure meshes.
using Godot;

namespace MassiveRts;

internal static class WreckMaterials
{
    private static ShaderMaterial structure;
    internal static ShaderMaterial Structure => structure ??= CreateStructure();

    private static ShaderMaterial CreateStructure()
    {
        var material = FacetedSoldierMeshes.CreatePreviewArmor(FacetedSoldierMeshes.WreckTint, twoToneArmor: false, wreck: true);
        material.SetShaderParameter("structure_wreck_masks", true);
        return material;
    }
}
