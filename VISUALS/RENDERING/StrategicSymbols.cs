// Shared flat symbols for the strategic battlefield, instanced by existing renderers.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class StrategicSymbols
{
    internal enum Kind { Infantry, Ranged, Armor, Specialist, Fighter, Bomber, Structure }
    private static readonly Dictionary<Kind, Mesh> meshes = new();
    private static ShaderMaterial material, concealedMaterial;
    internal static Material Material => material ??= new ShaderMaterial
    {
        Shader = GD.Load<Shader>("res://VISUALS/RENDERING/StrategicSymbols.gdshader")
    };

    internal static Material GroundMaterial(bool hasCustomData)
    {
        if (!hasCustomData) return Material;
        if (concealedMaterial != null) return concealedMaterial;
        concealedMaterial = (ShaderMaterial)Material.Duplicate();
        concealedMaterial.SetShaderParameter("use_concealment", true);
        return concealedMaterial;
    }

    internal static bool Active(Viewport viewport) => viewport.GetCamera3D() is IsometricCamera { StrategicIcons: true };

    internal static Kind For(in UnitStats type) => type.SizeTier >= 3f ? Kind.Armor :
        type.Ranged ? Kind.Ranged : type.Shape == UnitShape.Circle ? Kind.Infantry : Kind.Specialist;

    internal static Mesh MeshFor(Kind kind)
    {
        if (meshes.TryGetValue(kind, out var mesh)) return mesh;
        Vector2[] points = kind switch
        {
            Kind.Infantry => new Vector2[] { new(0,-.75f), new(.55f,-.55f), new(.75f,0), new(.55f,.55f),
                new(0,.75f), new(-.55f,.55f), new(-.75f,0), new(-.55f,-.55f) },
            Kind.Ranged => new Vector2[] { new(0,-1), new(.78f,.62f), new(-.78f,.62f) },
            Kind.Armor => new Vector2[] { new(-.78f,-.7f), new(-.2f,-.7f), new(-.2f,-1), new(.2f,-1),
                new(.2f,-.7f), new(.78f,-.7f), new(.78f,.8f), new(-.78f,.8f) },
            Kind.Fighter => new Vector2[] { new(0,-1.15f), new(.95f,.78f), new(0,.32f), new(-.95f,.78f) },
            Kind.Bomber => new Vector2[] { new(0,-1.05f), new(1.2f,.38f), new(.65f,.83f), new(0,.5f), new(-.65f,.83f), new(-1.2f,.38f) },
            Kind.Structure => new Vector2[] { new(-1.15f,-1.15f), new(1.15f,-1.15f), new(1.15f,1.15f), new(-1.15f,1.15f) },
            _ => new Vector2[] { new(0,-.95f), new(.85f,0), new(0,.95f), new(-.85f,0) }
        };
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(Material);
        for (int i = 0; i < points.Length; i++)
        {
            surface.AddVertex(Vector3.Zero);
            Add(points[i]);
            Add(points[(i + 1) % points.Length]);
        }
        mesh = surface.Commit();
        meshes.Add(kind, mesh);
        return mesh;

        void Add(Vector2 point) => surface.AddVertex(new Vector3(point.X, 0f, point.Y));
    }
}
