// Swaps materials and meshes on an existing faction wall batch without touching its rectangles.
using Godot;

namespace MassiveRts;

internal sealed class FactionWallLod
{
    private static readonly BoxMesh FullMesh = new() { Size = Vector3.One, SubdivideHeight = 11 };
    private static readonly BoxMesh ReducedMesh = new() { Size = Vector3.One, SubdivideHeight = 3 };
    private static readonly BoxMesh SimpleMesh = new() { Size = Vector3.One };
    private static Shader shader;

    private readonly MultiMeshInstance3D view;
    private readonly Material[] materials = new Material[4];
    private readonly Color tint;
    private int applied;
    private UnitLodTier quality;

    internal FactionWallLod(MultiMeshInstance3D view, Color tint)
    {
        this.view = view;
        this.tint = tint;
        materials[0] = view.MaterialOverride;
        view.Multimesh.Mesh = FullMesh;
    }

    internal void Update(float pixels, bool strategic, MeshInstance3D spill)
    {
        var settings = StructureLodSettings.Current;
        quality = StructureLodSettings.Thresholds(settings.WallPixels).Select(quality, StructureLodSettings.Walls,
            settings.AdaptiveWalls, pixels);
        int next = strategic ? 3 : (int)quality;
        if (next != applied)
        {
            applied = next;
            view.Multimesh.Mesh = next == 0 ? FullMesh : next == 1 ? ReducedMesh : SimpleMesh;
            view.MaterialOverride = materials[next] ??= BuildMaterial(next);
        }
        if (spill != null && spill.Visible != (next == 0)) spill.Visible = next == 0;
    }

    internal string Tier => applied == 3 ? "Strategic" : quality.ToString();
    internal int Instances => view.Multimesh.VisibleInstanceCount;
    internal int Triangles => Instances * (applied == 0 ? 100 : applied == 1 ? 36 : 12);

    private Material BuildMaterial(int tier)
    {
        shader ??= GD.Load<Shader>("res://WORLD/OBSTACLES/FactionWallLod.gdshader");
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("faction_tint", tint);
        material.SetShaderParameter("quality", tier);
        return material;
    }
}
