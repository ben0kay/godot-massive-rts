// Draws the flat arena and batches experimental units by geometry and faction.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabRenderer
{
    private const int Stride = 12;
    private readonly MultiMesh[] batches = new MultiMesh[2 * LabUnits.Defaults.Length];
    private readonly float[][] buffers = new float[2 * LabUnits.Defaults.Length][];
    private readonly int[] counts = new int[2 * LabUnits.Defaults.Length];
    private readonly MeshInstance3D ground;
    private readonly Node3D barriers;
    private readonly StandardMaterial3D groundMaterial;
    private readonly ImmediateMesh overlay = new();
    private readonly MeshInstance3D overlayView;
    private LabSpatialIndex debugIndex;
    private bool drawing;
    private readonly MeshInstance3D selection;

    public LabRenderer(Node parent)
    {
        groundMaterial = Material("#ffffff");
        ground = new MeshInstance3D { MaterialOverride = groundMaterial };
        parent.AddChild(ground);
        barriers = new Node3D();
        parent.AddChild(barriers);
        var debugMaterial = Material("#ffffff");
        debugMaterial.VertexColorUseAsAlbedo = true;
        overlayView = new MeshInstance3D { Mesh = overlay, MaterialOverride = debugMaterial };
        parent.AddChild(overlayView);
        for (int faction = 0; faction < 2; faction++)
        {
            var material = Material(faction == 0 ? "#58a9ff" : "#ff5969");
            for (int type = 0; type < LabUnits.Defaults.Length; type++)
            {
                var size = LabUnits.Defaults[type].Size;
                PrimitiveMesh mesh = type switch
                {
                    0 => new CylinderMesh { TopRadius = size.X / 2, BottomRadius = size.X / 2, Height = .36f, RadialSegments = 12, Rings = 0 },
                    2 => new CylinderMesh { TopRadius = .50f, BottomRadius = .50f, Height = .36f, RadialSegments = 3, Rings = 0 },
                    _ => new BoxMesh { Size = new Vector3(size.X, .36f, size.Y) }
                };
                mesh.Material = material;
                var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
                batches[faction * LabUnits.Defaults.Length + type] = batch;
                parent.AddChild(new MultiMeshInstance3D { Multimesh = batch });
            }
        }

        selection = new MeshInstance3D { Visible = false, Mesh = new CylinderMesh
        {
            TopRadius = 1, BottomRadius = 1, Height = .04f, RadialSegments = 24, Rings = 0,
            Material = Material("#f4e38d")
        } };
        parent.AddChild(selection);
    }

    // =========================================================
    public void Reset(LabUnits simulation)
    {
        debugIndex = null;
        BuildTerrain(simulation.Terrain);
        Array.Clear(counts);
        foreach (ref readonly var unit in simulation.Units.AsSpan())
            counts[Batch(unit)]++;
        float extent = simulation.HalfExtent;
        var bounds = new Aabb(new Vector3(-extent, -3, -extent), new Vector3(2 * extent, 30, 2 * extent));
        for (int batch = 0; batch < batches.Length; batch++)
        {
            batches[batch].InstanceCount = counts[batch];
            batches[batch].CustomAabb = bounds;
            buffers[batch] = new float[counts[batch] * Stride];
        }
        Sync(simulation, -1, false, 0);
    }

    // =========================================================
    public void Sync(LabUnits simulation, int selected, bool debug, int mode)
    {
        Array.Clear(counts);
        foreach (ref readonly var unit in simulation.Units.AsSpan())
        {
            if (unit.Health <= 0) continue;
            int batch = Batch(unit);
            int offset = counts[batch]++ * Stride;
            var buffer = buffers[batch];
            float sin = Mathf.Sin(unit.Facing), cos = Mathf.Cos(unit.Facing);
            float radius = simulation.Catalogue[unit.Type].Radius / LabUnits.Defaults[unit.Type].Radius;
            buffer[offset] = buffer[offset + 10] = cos * radius;
            buffer[offset + 2] = sin * radius;
            buffer[offset + 3] = unit.Position.X;
            buffer[offset + 5] = 1;
            buffer[offset + 8] = -sin * radius;
            float bodyHeight = unit.Type == LabUnits.TallWalker ? 1.5f : unit.Type == LabUnits.ShortWalker ? .5f : .22f;
            buffer[offset + 7] = simulation.Terrain.Height(unit.Position) + bodyHeight;
            buffer[offset + 11] = unit.Position.Y;
        }
        for (int batch = 0; batch < batches.Length; batch++)
        {
            if (counts[batch] > 0) batches[batch].Buffer = buffers[batch];
            batches[batch].VisibleInstanceCount = counts[batch];
        }
        Select(simulation, selected, debug, mode);
    }

    public void Select(LabUnits simulation, int selected, bool debug, int mode)
    {
        selection.Visible = selected >= 0 && simulation.Units[selected].Health > 0;
        if (selection.Visible)
        {
            ref readonly var unit = ref simulation.Units[selected];
            float radius = simulation.Catalogue[unit.Type].Radius + .18f;
            selection.Position = World(simulation.Terrain, unit.Position, .03f);
            selection.Scale = new Vector3(radius, 1, radius);
        }
        overlayView.Visible = debug;
        if (!debug) { debugIndex = null; return; }
        DrawDebug(simulation, selected, mode);
    }

    // =========================================================
    private void BuildTerrain(LabTerrain terrain)
    {
        foreach (Node child in barriers.GetChildren())
        {
            barriers.RemoveChild(child);
            child.QueueFree();
        }
        bool relief = terrain.Kind is LabTerrainKind.Rolling or LabTerrainKind.SteepHill;
        groundMaterial.VertexColorUseAsAlbedo = relief;
        groundMaterial.AlbedoColor = new Color(relief ? "#ffffff" : "#192735");
        if (relief)
        {
            var mesh = new ImmediateMesh();
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
            const int resolution = 96;
            float step = 2 * terrain.Extent / resolution;
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    var p = new Vector2(x * step - terrain.Extent, y * step - terrain.Extent);
                    var a = World(terrain, p, 0);
                    var b = World(terrain, p + new Vector2(step, 0), 0);
                    var c = World(terrain, p + new Vector2(0, step), 0);
                    var d = World(terrain, p + new Vector2(step, step), 0);
                    AddReliefVertex(mesh, a); AddReliefVertex(mesh, b); AddReliefVertex(mesh, c);
                    AddReliefVertex(mesh, b); AddReliefVertex(mesh, d); AddReliefVertex(mesh, c);
                }
            mesh.SurfaceEnd();
            ground.Mesh = mesh;
        }
        else ground.Mesh = new PlaneMesh { Size = Vector2.One * (2 * terrain.Extent) };

        bool water = terrain.Kind is LabTerrainKind.Water or LabTerrainKind.River;
        var surface = Material(water ? "#286487" : "#686472");
        foreach (var wall in terrain.Barriers)
        {
            var centre = wall.GetCenter();
            float height = water ? .06f : .85f;
            barriers.AddChild(new MeshInstance3D
            {
                Position = new Vector3(centre.X, height / 2, centre.Y),
                Mesh = new BoxMesh { Size = new Vector3(wall.Size.X, height, wall.Size.Y), Material = surface }
            });
        }
    }

    private static void AddReliefVertex(ImmediateMesh mesh, Vector3 vertex)
    {
        float band = Mathf.Clamp((vertex.Y + 1.5f) / 12, 0, 1);
        mesh.SurfaceSetColor(new Color("#192735").Lerp(new Color("#667969"), band));
        mesh.SurfaceAddVertex(vertex);
    }

    private void DrawDebug(LabUnits sim, int selected, int mode)
    {
        overlay.ClearSurfaces();
        drawing = false;
        if (mode is 1 or 2 || selected >= 0)
        {
            float radius = 0;
            foreach (var type in sim.Catalogue) radius = Math.Max(radius, type.Radius);
            debugIndex ??= new LabSpatialIndex(sim.Units.Length, sim.HalfExtent, Math.Max(2, 2 * radius));
            debugIndex.Rebuild(sim.Units);
        }

        if (mode == 1 && debugIndex is { } grid)
        {
            float extent = sim.HalfExtent;
            var color = new Color("#355564");
            float step = grid.Width * Math.Max(1, grid.Side / 128);
            for (float p = -extent; p <= extent; p += step)
            {
                Line(sim.Terrain, new(p, -extent), new(p, extent), color);
                Line(sim.Terrain, new(-extent, p), new(extent, p), color);
            }
        }
        else if (mode == 6)
        {
            var type = sim.Catalogue[selected < 0 ? 4 : sim.Units[selected].Type];
            float step = Math.Max(.5f, sim.HalfExtent / 55);
            var red = new Color("#f76265");
            for (float y = -sim.HalfExtent; y < sim.HalfExtent; y += step)
                for (float x = -sim.HalfExtent; x < sim.HalfExtent; x += step)
                {
                    var p = new Vector2(x, y);
                    if (!sim.Terrain.CanStand(p, type)) Line(sim.Terrain, p, p + new Vector2(step * .42f, 0), red);
                }
        }
        else if (mode >= 2)
        {
            for (int id = 0; id < sim.Units.Length; id++)
            {
                ref readonly var u = ref sim.Units[id];
                if (u.Health <= 0) continue;
                bool show = mode switch
                {
                    2 => HasOverlap(sim, id),
                    3 => u.Engagement == LabEngagement.Moving,
                    4 => u.StationaryDuration > 0,
                    5 => u.Engagement == LabEngagement.Stuck,
                    _ => false
                };
                if (show) Line(sim.Terrain, u.Position - Vector2.Right * .5f, u.Position + Vector2.Right * .5f, new Color("#e77955"));
            }
        }

        if (selected >= 0 && sim.Units[selected].Health > 0)
        {
            ref readonly var unit = ref sim.Units[selected];
            var type = sim.Catalogue[unit.Type];
            var p = unit.Position;
            Circle(sim.Terrain, p, type.Radius, new Color("#f4e38d"));
            float contact = type.Radius;
            if (unit.Target >= 0 && sim.Units[unit.Target].Health > 0)
            {
                var target = sim.Units[unit.Target];
                contact += sim.Catalogue[target.Type].Radius;
                Line(sim.Terrain, p, target.Position, new Color("#df6773"));
            }
            Circle(sim.Terrain, p, contact + type.Range, new Color("#68d0ed"));
            Circle(sim.Terrain, p, contact + type.PreferredRange, new Color("#b995eb"));
            Line(sim.Terrain, p, p + unit.Intention, new Color("#ffffff"));
            Line(sim.Terrain, p, p + unit.Accepted * 10, new Color("#73e8a1"));
            Line(sim.Terrain, p, p + unit.SeparationDisplacement * 10, new Color("#f28345"));
            Line(sim.Terrain, p, p + (unit.AvoidanceDirection - unit.NavigationDirection), new Color("#ed83dd"));
            MarkNearby(sim, selected);
        }
        if (drawing) overlay.SurfaceEnd();
    }

    private bool HasOverlap(LabUnits sim, int id)
    {
        var grid = debugIndex;
        ref readonly var unit = ref sim.Units[id];
        int cx = grid.Coordinate(unit.Position.X), cy = grid.Coordinate(unit.Position.Y), budget = 48;
        for (int y = cy - 1; y <= cy + 1 && budget > 0; y++)
            for (int x = cx - 1; x <= cx + 1 && budget > 0; x++)
                for (int j = grid.Head(x, y); j >= 0 && budget-- > 0; j = grid.Next[j])
                {
                    if (j == id || sim.PassOverPairs?[unit.Type * sim.Catalogue.Length + sim.Units[j].Type] == true) continue;
                    float contact = sim.Catalogue[unit.Type].Radius + sim.Catalogue[sim.Units[j].Type].Radius;
                    if (unit.Position.DistanceSquaredTo(sim.Units[j].Position) < contact * contact) return true;
                }
        return false;
    }

    private void MarkNearby(LabUnits sim, int id)
    {
        var grid = debugIndex;
        var point = sim.Units[id].Position;
        int cx = grid.Coordinate(point.X), cy = grid.Coordinate(point.Y), budget = 48;
        for (int y = cy - 1; y <= cy + 1 && budget > 0; y++)
            for (int x = cx - 1; x <= cx + 1 && budget > 0; x++)
                for (int j = grid.Head(x, y); j >= 0 && budget-- > 0; j = grid.Next[j])
                {
                    if (j == id) continue;
                    var p = sim.Units[j].Position;
                    Line(sim.Terrain, p, p + Vector2.Down * .45f, new Color("#80a5ad"));
                }
    }

    private void Circle(ILabTerrain terrain, Vector2 centre, float radius, Color color)
    {
        for (int i = 0; i < 36; i++)
        {
            float a = Mathf.Tau * i / 36, b = Mathf.Tau * (i + 1) / 36;
            Line(terrain, centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, color);
        }
    }

    private void Line(ILabTerrain terrain, Vector2 from, Vector2 to, Color color)
    {
        if (!drawing)
        {
            overlay.SurfaceBegin(Mesh.PrimitiveType.Lines);
            drawing = true;
        }
        overlay.SurfaceSetColor(color);
        overlay.SurfaceAddVertex(World(terrain, from, .42f));
        overlay.SurfaceSetColor(color);
        overlay.SurfaceAddVertex(World(terrain, to, .42f));
    }

    private static Vector3 World(ILabTerrain terrain, Vector2 point, float lift) =>
        new(point.X, terrain.Height(point) + lift, point.Y);

    private static int Batch(in LabUnit unit) => unit.Faction * LabUnits.Defaults.Length + unit.Type;

    private static StandardMaterial3D Material(string color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled, AlbedoColor = new Color(color)
    };
}
