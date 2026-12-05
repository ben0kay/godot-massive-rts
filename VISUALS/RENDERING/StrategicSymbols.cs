// Builds and caches flat tactical symbols for the existing MultiMesh batches.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class StrategicSymbols
{
    internal enum Kind { Infantry, Specialist, Vehicle, Armor, Heavy, Fighter, Bomber, Structure }
    private sealed class Artwork
    {
        internal readonly Kind Size;
        internal readonly Vector2[] Shape;
        internal readonly Vector2[][] Marks;

        internal Artwork(Kind size, Vector2[] shape, params Vector2[][] marks)
        {
            Size = size;
            Shape = shape;
            Marks = marks;
        }
    }
    private static readonly Dictionary<Kind, Artwork> Fallback = new()
    {
        [Kind.Infantry] = new(Kind.Infantry, Circle()),
        [Kind.Specialist] = new(Kind.Specialist, Path(0,-1, .85f,0, 0,1, -.85f,0), Bar(-.25f,-.08f,.25f,.08f)),
        [Kind.Vehicle] = new(Kind.Vehicle, Path(-.56f,-1, .56f,-1, .84f,-.5f, .84f,.82f, -.84f,.82f, -.84f,-.5f),
            Bar(-.45f,-.1f,.45f,.17f)),
        [Kind.Armor] = new(Kind.Armor, Bar(-.88f,-.82f,.88f,.82f), Bar(-.67f,-.57f,-.38f,.57f), Bar(.38f,-.57f,.67f,.57f)),
        [Kind.Heavy] = new(Kind.Heavy, Path(-.6f,-1,.6f,-1,.95f,-.58f,.95f,.58f,.6f,1,-.6f,1,-.95f,.58f,-.95f,-.58f),
            Bar(-.7f,-.11f,.7f,.11f), Bar(-.11f,-.65f,.11f,.65f)),
        [Kind.Fighter] = new(Kind.Fighter, Path(0,-1, .95f,.74f, 0,.38f, -.95f,.74f)),
        [Kind.Bomber] = new(Kind.Bomber, Path(0,-.96f, .98f,.35f, .66f,.83f, 0,.58f, -.66f,.83f, -.98f,.35f),
            Bar(-.15f,-.34f,.15f,.48f)),
        [Kind.Structure] = new(Kind.Structure, Bar(-.9f,-.9f,.9f,.9f), Bar(-.56f,-.12f,.56f,.12f))
    };

    private static readonly Artwork SquareInfantry = new(Kind.Infantry,
        Bar(-.88f,-.88f,.88f,.88f), Bar(-.4f,-.12f,.4f,.12f));

    // Add one stable ID here to opt in. The batch renderers resolve this registry only at mesh assignment.
    private static readonly Dictionary<string, Artwork> Custom = new(StringComparer.Ordinal)
    {
        [RuntimeUnitCatalog.CircleId] = new(Kind.Infantry, Circle(), Bar(-.37f,-.09f,.37f,.09f)),
        [RuntimeUnitCatalog.TriangleId] = new(Kind.Infantry, Path(0,-1,.91f,.83f,-.91f,.83f),
            Path(0,-.36f,.31f,.36f,-.31f,.36f)),
        [RuntimeUnitCatalog.AntiTankInfantryId] = new(Kind.Infantry,
            Path(-.35f,-.93f,.35f,-.93f,.85f,-.22f,.85f,.78f,-.85f,.78f,-.85f,-.22f),
            Bar(-.56f,-.75f,-.32f,.38f)),
        [RuntimeUnitCatalog.StriderId] = new(Kind.Vehicle,
            Path(0,-1,.85f,-.76f,.44f,-.18f,.44f,.18f,.85f,.76f,0,.51f,-.85f,.76f,-.44f,.18f,-.44f,-.18f,-.85f,-.76f),
            Bar(-.1f,-.58f,.1f,.34f)),
        [RuntimeUnitCatalog.MonolithId] = new(Kind.Heavy,
            Path(-.43f,-1,.43f,-1,.94f,-.72f,.57f,-.18f,.57f,.18f,.94f,.78f,.44f,1,-.44f,1,-.94f,.78f,-.57f,.18f,-.57f,-.18f,-.94f,-.72f),
            Bar(-.39f,-.72f,-.17f,.28f), Bar(.17f,-.72f,.39f,.28f)),
        [RuntimeUnitCatalog.JackalId] = new(Kind.Vehicle,
            Path(-.38f,-1,.38f,-1,.68f,-.65f,.88f,-.65f,.88f,-.20f,.62f,-.20f,.62f,.20f,.88f,.20f,.88f,.72f,.45f,.88f,-.45f,.88f,-.88f,.72f,-.88f,.20f,-.62f,.20f,-.62f,-.20f,-.88f,-.20f,-.88f,-.65f,-.68f,-.65f),
            Bar(-.10f,-.64f,.10f,.20f)),
        [RuntimeUnitCatalog.TankId] = new(Kind.Armor,
            Path(-.9f,-.69f,-.21f,-.69f,-.21f,-1,.21f,-1,.21f,-.69f,.9f,-.69f,.9f,.84f,-.9f,.84f),
            Bar(-.71f,-.48f,-.47f,.64f), Bar(.47f,-.48f,.71f,.64f), Bar(-.22f,-.3f,.22f,.38f)),
        ["v_wing"] = new(Kind.Fighter, Path(0,-1,.96f,.68f,.68f,.84f,0,.41f,-.68f,.84f,-.96f,.68f),
            Path(0,-.48f,.22f,.32f,-.22f,.32f))
    };

    private static readonly Dictionary<Artwork, Mesh> Meshes = new();
    private static ShaderMaterial material, concealedMaterial;

    internal static Material Material => material ??= CreateMaterial(false);

    private static ShaderMaterial CreateMaterial(bool concealment)
    {
        var result = new ShaderMaterial { Shader = GD.Load<Shader>("res://VISUALS/RENDERING/StrategicSymbols.gdshader") };
        result.SetShaderParameter("use_concealment", concealment);
        ApplyStyle(result);
        return result;
    }

    internal static Material GroundMaterial(bool hasCustomData) =>
        hasCustomData ? (concealedMaterial ??= CreateMaterial(true)) : Material;

    internal static void RefreshStyle()
    {
        if (material != null) ApplyStyle(material);
        if (concealedMaterial != null) ApplyStyle(concealedMaterial);
    }

    private static void ApplyStyle(ShaderMaterial target)
    {
        var config = StrategicViewSettings.Current;
        target.SetShaderParameter("ground_sizes", config.GroundIconPixels);
        target.SetShaderParameter("heavy_air_structure_sizes", config.HeavyAirStructureIconPixels);
        target.SetShaderParameter("style", new Vector4(config.GlobalScale, config.OutlinePixels, config.IconMinimum, config.IconMaximum));
    }

    internal static bool Active(Viewport viewport) => viewport.GetCamera3D() is IsometricCamera { StrategicIcons: true };

    // Shader expansion lives outside the mesh AABB. Round up margins to avoid per-frame visual server writes.
    internal static float CullMargin(Viewport viewport)
    {
        float pixels = OrthographicScale.PixelsPerUnit(viewport, viewport.GetCamera3D());
        float diameter = StrategicViewSettings.Current.IconMaximum;
        return float.IsFinite(pixels) && pixels > 0f ? Mathf.Ceil(diameter / pixels) + 2f : 0f;
    }

    internal static Mesh GroundMesh(in UnitStats type)
    {
        var kind = type.SizeTier >= 5f ? Kind.Heavy : type.SizeTier >= 4f ? Kind.Armor :
            type.SizeTier >= 3f ? Kind.Vehicle : type.Shape == UnitShape.Circle ? Kind.Infantry : Kind.Specialist;
        if (type.Id == RuntimeUnitCatalog.SquareId && !Custom.ContainsKey(type.Id))
            return MeshFor(SquareInfantry);
        return MeshFor(type.Id, kind);
    }

    internal static Mesh AirMesh(UnitDefinition unit) => MeshFor(unit.Id, unit.CanBombGround ? Kind.Bomber : Kind.Fighter);
    internal static Mesh MeshFor(Kind kind) => MeshFor(string.Empty, kind);

    private static Mesh MeshFor(string id, Kind fallback)
    {
        return MeshFor(Custom.TryGetValue(id, out var custom) ? custom : Fallback[fallback]);
    }

    private static Mesh MeshFor(Artwork art)
    {
        if (Meshes.TryGetValue(art, out var mesh)) return mesh;

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(Material);
        Fill(art.Shape, 0f, 0f);
        for (int i = 0; i < art.Shape.Length; i++)
        {
            int j = (i + 1) % art.Shape.Length;
            var a = art.Shape[i];
            var b = art.Shape[j];
            var da = Miter(i);
            var db = Miter(j);
            Vertex(a, Vector2.Zero, 1f); Vertex(a, da, 1f); Vertex(b, db, 1f);
            Vertex(a, Vector2.Zero, 1f); Vertex(b, db, 1f); Vertex(b, Vector2.Zero, 1f);
        }
        foreach (var mark in art.Marks) Fill(mark, 2f, .015f);
        mesh = surface.Commit();
        Meshes.Add(art, mesh);
        return mesh;

        void Fill(Vector2[] polygon, float ink, float depth)
        {
            foreach (int i in Geometry2D.TriangulatePolygon(polygon))
                Vertex(polygon[i], Vector2.Zero, ink, depth);
        }

        Vector2 Miter(int index)
        {
            var points = art.Shape;
            var previous = (points[index] - points[(index + points.Length - 1) % points.Length]).Normalized();
            var next = (points[(index + 1) % points.Length] - points[index]).Normalized();
            var normal = new Vector2(previous.Y, -previous.X);
            var other = new Vector2(next.Y, -next.X);
            return ((normal + other) / Mathf.Max(.5f, 1f + normal.Dot(other))).LimitLength(2f);
        }

        void Vertex(Vector2 point, Vector2 expansion, float ink, float depth = 0f)
        {
            surface.SetUV(expansion);
            surface.SetUV2(new Vector2(ink, (int)art.Size));
            surface.AddVertex(new Vector3(point.X, depth, point.Y));
        }
    }

    // Draw perimeter points in positive signed-area order, with the nose toward negative Y.
    private static Vector2[] Path(params float[] coordinates)
    {
        var result = new Vector2[coordinates.Length / 2];
        for (int i = 0; i < result.Length; i++) result[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);
        return result;
    }

    private static Vector2[] Bar(float left, float top, float right, float bottom) =>
        Path(left, top, right, top, right, bottom, left, bottom);

    private static Vector2[] Circle() => Path(0,-1,.71f,-.71f,1,0,.71f,.71f,0,1,-.71f,.71f,-1,0,-.71f,-.71f);
}
