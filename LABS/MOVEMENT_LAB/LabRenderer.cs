// Draws the flat arena and batches experimental units by geometry and faction.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabRenderer
{
    private const int Stride = 12;
    private readonly MultiMesh[] batches = new MultiMesh[10];
    private readonly float[][] buffers = new float[10][];
    private readonly int[] counts = new int[10];
    private readonly PlaneMesh ground;
    private readonly MeshInstance3D selection;

    public LabRenderer(Node parent)
    {
        ground = new PlaneMesh { Material = Material("#192735") };
        parent.AddChild(new MeshInstance3D { Mesh = ground });
        for (int faction = 0; faction < 2; faction++)
        {
            var material = Material(faction == 0 ? "#58a9ff" : "#ff5969");
            for (int type = 0; type < LabUnits.Catalogue.Length; type++)
            {
                var size = LabUnits.Catalogue[type].Size;
                PrimitiveMesh mesh = type switch
                {
                    0 => new CylinderMesh { TopRadius = size.X / 2, BottomRadius = size.X / 2, Height = .36f, RadialSegments = 12, Rings = 0 },
                    2 => new CylinderMesh { TopRadius = .50f, BottomRadius = .50f, Height = .36f, RadialSegments = 3, Rings = 0 },
                    _ => new BoxMesh { Size = new Vector3(size.X, .36f, size.Y) }
                };
                mesh.Material = material;
                var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
                batches[faction * LabUnits.Catalogue.Length + type] = batch;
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
        ground.Size = Vector2.One * (2 * simulation.HalfExtent);
        Array.Clear(counts);
        foreach (ref readonly var unit in simulation.Units.AsSpan())
            counts[Batch(unit)]++;
        float extent = simulation.HalfExtent;
        var bounds = new Aabb(new Vector3(-extent, 0, -extent), new Vector3(2 * extent, 1, 2 * extent));
        for (int batch = 0; batch < batches.Length; batch++)
        {
            batches[batch].InstanceCount = counts[batch];
            batches[batch].CustomAabb = bounds;
            buffers[batch] = new float[counts[batch] * Stride];
        }
        Sync(simulation, -1);
    }

    // =========================================================
    public void Sync(LabUnits simulation, int selected)
    {
        Array.Clear(counts);
        foreach (ref readonly var unit in simulation.Units.AsSpan())
        {
            if (unit.Health <= 0) continue;
            int batch = Batch(unit);
            int offset = counts[batch]++ * Stride;
            var buffer = buffers[batch];
            float sin = Mathf.Sin(unit.Facing), cos = Mathf.Cos(unit.Facing);
            buffer[offset] = buffer[offset + 10] = cos;
            buffer[offset + 2] = sin;
            buffer[offset + 3] = unit.Position.X;
            buffer[offset + 5] = 1;
            buffer[offset + 8] = -sin;
            buffer[offset + 7] = .22f;
            buffer[offset + 11] = unit.Position.Y;
        }
        for (int batch = 0; batch < batches.Length; batch++)
        {
            if (counts[batch] > 0) batches[batch].Buffer = buffers[batch];
            batches[batch].VisibleInstanceCount = counts[batch];
        }
        Select(simulation, selected);
    }

    public void Select(LabUnits simulation, int selected)
    {
        selection.Visible = selected >= 0 && simulation.Units[selected].Health > 0;
        if (!selection.Visible) return;
        ref readonly var unit = ref simulation.Units[selected];
        float radius = LabUnits.Catalogue[unit.Type].Radius + .18f;
        selection.Position = new Vector3(unit.Position.X, .03f, unit.Position.Y);
        selection.Scale = new Vector3(radius, 1, radius);
    }

    private static int Batch(in LabUnit unit) => unit.Faction * LabUnits.Catalogue.Length + unit.Type;

    private static StandardMaterial3D Material(string color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(color)
    };
}
