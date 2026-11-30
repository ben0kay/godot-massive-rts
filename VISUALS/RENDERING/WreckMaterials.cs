// Caches the charcoal material for structure wrecks.
using Godot;

namespace MassiveRts;

internal static class WreckMaterials
{
    private static ShaderMaterial structure;
    internal static ShaderMaterial Structure => structure ??= Create(true);

    private static ShaderMaterial Create(bool structureMasks)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://VISUALS/RENDERING/WreckArmor.gdshader") };
        material.SetShaderParameter("structure_masks", structureMasks);
        return material;
    }
}
