// Owns cached strategic terrain, shared boundary ribbons, water, and the forest batch.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class ConquestLandscape
{
    internal sealed record Border(MeshInstance3D Mesh, StandardMaterial3D Material, string First)
    {
        public string Second { get; set; }
    }

    private readonly Dictionary<Vector2, (Vector3 Point, Color Color)> samples = new();
    private readonly Dictionary<(Vector2, Vector2), Border> borders = new();
    private readonly Dictionary<string, ShaderMaterial> land = new();
    private readonly List<(Vector3 Point, float Scale)> trees = new();
    private readonly RandomNumberGenerator random = new() { Seed = 275091 };
    private readonly ConquestPresentation settings;
    private readonly Shader shader = GD.Load<Shader>("res://WORLD/CONQUEST/StrategicTerrain.gdshader");
    public ConquestGeography Geography { get; }
    public IEnumerable<Border> Borders => borders.Values;

    public ConquestLandscape(Node3D root, ConquestPresentation settings)
    {
        this.settings = settings;
        int resolution = Math.Clamp(settings.TerrainResolution, 8, 24);
        Geography = new(resolution);
        foreach (var territory in ConquestWorld.Territories.Values)
            BuildTerritory(root, territory, resolution);
        AddForest(root);
        var ocean = new ShaderMaterial { Shader = shader };
        ocean.SetShaderParameter("ocean", true);
        root.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(7200, 7200) }, MaterialOverride = ocean,
            Position = new Vector3(540, -.55f, 335), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        samples.Clear();
        trees.Clear();
    }

    public void SetOwner(string territory, Color tint, bool owned) =>
        land[territory].SetShaderParameter("ownership", new Color(tint, owned ? settings.OverlayOpacity : .025f));

    // =========================================================
    // Each wedge has the same subdivision along its shared edge. One collision surface
    // per district uses the rendered triangles, so camera rays and borders agree.
    private void BuildTerritory(Node3D root, ConquestTerritory territory, int steps)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int edge = 0; edge < territory.Outline.Count; edge++)
        {
            Vector2 a = territory.Outline[edge], b = territory.Outline[(edge + 1) % territory.Outline.Count];
            var points = Geography.EdgePoints(a, b);
            AddBorder(root, a, b, points, territory.Id);
            Vector2[] previous = { territory.Center };
            for (int row = 1; row <= steps; row++)
            {
                var current = new Vector2[row + 1];
                for (int col = 0; col <= row; col++)
                {
                    float along = (float)col / row * steps;
                    int index = Math.Min(steps - 1, (int)along);
                    Vector2 outer = points[index].Lerp(points[index + 1], along - index);
                    current[col] = row == steps ? points[col] : territory.Center.Lerp(outer, (float)row / steps);
                }
                for (int col = 0; col < row; col++)
                {
                    Triangle(surface, previous[col], current[col], current[col + 1]);
                    if (col + 1 < row) Triangle(surface, previous[col], current[col + 1], previous[col + 1]);
                }
                previous = current;
            }
        }

        var mesh = surface.Commit();
        var material = new ShaderMaterial { Shader = shader };
        land.Add(territory.Id, material);
        root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material });
        var shape = mesh.CreateTrimeshShape();
        shape.BackfaceCollision = true;
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        body.SetMeta("territory_id", territory.Id);
        body.AddChild(new CollisionShape3D { Shape = shape });
        root.AddChild(body);
    }

    private (Vector3 Point, Color Color) Sample(Vector2 point)
    {
        if (samples.TryGetValue(point, out var vertex)) return vertex;
        Vector3 position = Geography.Point(point);
        vertex = (position, Geography.TerrainColor(position));
        samples.Add(point, vertex);
        return vertex;
    }

    private void Triangle(SurfaceTool surface, Vector2 a, Vector2 b, Vector2 c)
    {
        var v0 = Sample(a);
        var v1 = Sample(b);
        var v2 = Sample(c);
        Vector3 normal = (v2.Point - v0.Point).Cross(v1.Point - v0.Point).Normalized();
        if (normal.Y < 0)
        {
            (v1, v2) = (v2, v1);
            normal = -normal;
        }
        surface.SetNormal(normal);
        surface.SetColor(v0.Color); surface.AddVertex(v0.Point);
        surface.SetColor(v1.Color); surface.AddVertex(v1.Point);
        surface.SetColor(v2.Color); surface.AddVertex(v2.Point);
        if (random.Randf() > settings.VegetationDensity) return;
        float u = random.RandfRange(.14f, .68f), v = random.RandfRange(.12f, .84f - u);
        Vector3 center = v0.Point + (v1.Point - v0.Point) * u + (v2.Point - v0.Point) * v;
        if (normal.Y > .76f && Geography.ForestCover(center) > .45f)
            trees.Add((center, random.RandfRange(2.6f, 5.2f)));
    }

    private void AddBorder(Node3D root, Vector2 a, Vector2 b, Vector2[] path, string owner)
    {
        var key = ConquestGeography.EdgeKey(a, b);
        if (borders.TryGetValue(key, out var existing))
        {
            existing.Second = owner;
            return;
        }
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 1; i < path.Length; i++)
        {
            Vector2 side = (path[i] - path[i - 1]).Normalized().Orthogonal() * settings.BorderWidth * .5f;
            Vector3 width = new(side.X, 0, side.Y);
            Vector3 from = Sample(path[i - 1]).Point + Vector3.Up * 1.55f;
            Vector3 to = Sample(path[i]).Point + Vector3.Up * 1.55f;
            surface.AddVertex(from - width); surface.AddVertex(from + width); surface.AddVertex(to - width);
            surface.AddVertex(from + width); surface.AddVertex(to + width); surface.AddVertex(to - width);
        }
        var material = new StandardMaterial3D
        {
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        var mesh = new MeshInstance3D
        {
            Mesh = surface.Commit(), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(mesh);
        borders.Add(key, new(mesh, material, owner));
    }

    private void AddForest(Node3D root)
    {
        if (trees.Count == 0) return;
        var mesh = new CylinderMesh
        {
            TopRadius = 0, BottomRadius = .52f, Height = 2.6f, RadialSegments = 5, Rings = 1,
            Material = new StandardMaterial3D { Roughness = 1 }
        };
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh,
            InstanceCount = trees.Count
        };
        for (int i = 0; i < trees.Count; i++)
        {
            var (position, scale) = trees[i];
            var basis = new Basis(Vector3.Up, random.RandfRange(-Mathf.Pi, Mathf.Pi)).Scaled(Vector3.One * scale);
            batch.SetInstanceTransform(i, new Transform3D(basis, position + Vector3.Up * scale));
            batch.SetInstanceColor(i, new Color("263b32").Lerp(new Color("4d5d42"), random.Randf()));
        }
        root.AddChild(new MultiMeshInstance3D { Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }
}
