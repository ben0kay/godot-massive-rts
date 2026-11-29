// Draws temporary ground scorch marks in a single fixed-size instance batch.
using Godot;

namespace MassiveRts;

internal sealed class ScorchMarks
{
    private const int Capacity = 128;
    private const float Lifetime = 9f;
    private const float FadeSeconds = 4f;
    private readonly record struct Mark(Transform3D Pose, float Expires, float Seed, bool Crater, uint Order);
    private readonly Mark[] marks = new Mark[Capacity];
    private readonly MultiMesh mesh;
    private int count, craterCount;
    private uint sequence;
    private float clock, untilRefresh, craterClock, untilCraterRefresh;

    internal ScorchMarks(Node3D parent)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://VISUALS/FEEDBACK/SHOCKWAVES/ScorchMark.gdshader")
        };
        mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new PlaneMesh { Size = new Vector2(2f, 2f), Material = material },
            InstanceCount = Capacity,
            VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 6f
        });
    }

    internal void Emit(Vector3 impact, float blastRadius, TerrainHeightField terrain) =>
        Add(impact, Mathf.Clamp(blastRadius * 0.64f, 0.65f, 5f), terrain, Lifetime, crater: false);

    internal void EmitCrater(Vector3 impact, float radius, float lifetime, TerrainHeightField terrain) =>
        Add(impact, radius, terrain, lifetime, crater: true);

    private void Add(Vector3 impact, float radius, TerrainHeightField terrain, float lifetime, bool crater)
    {
        float seed = (unchecked(++sequence * 2654435761u) >> 16) / 65535f;
        int slot;
        if (count < Capacity) slot = count++;
        else
        {
            // Prefer the oldest crater, then the oldest ordinary mark.
            slot = 0;
            for (int i = 1; i < count; i++)
                if ((marks[i].Crater && !marks[slot].Crater) ||
                    (marks[i].Crater == marks[slot].Crater && marks[i].Order < marks[slot].Order)) slot = i;
            if (marks[slot].Crater) craterCount--;
        }
        marks[slot] = new Mark(GroundMarkPlacement.Pose(impact, radius, terrain, seed, 0.045f),
            (crater ? craterClock : clock) + lifetime, seed, crater, sequence);
        if (crater) craterCount++;
        Write(slot);
        mesh.VisibleInstanceCount = count;
    }

    internal void Advance(float delta) => AdvanceMarks(delta, false, ref clock, ref untilRefresh);

    internal void AdvanceCraters(float delta) => AdvanceMarks(delta, true, ref craterClock, ref untilCraterRefresh);

    private void AdvanceMarks(float delta, bool crater, ref float age, ref float refresh)
    {
        if (delta <= 0f || (crater ? craterCount : count - craterCount) == 0) return;
        age += delta;
        refresh -= delta;
        if (refresh > 0f) return;
        refresh = 0.08f;
        for (int slot = count - 1; slot >= 0; slot--)
        {
            if (marks[slot].Crater != crater) continue;
            float remaining = marks[slot].Expires - age;
            if (remaining <= 0f)
            {
                if (crater) craterCount--;
                int last = --count;
                if (last == slot) continue;
                marks[slot] = marks[last];
                Write(slot);
            }
            else if (remaining < Fade(marks[slot])) SetOpacity(slot, remaining / Fade(marks[slot]));
        }
        mesh.VisibleInstanceCount = count;
        if (count == 0) Clear();
    }

    private static float Fade(in Mark mark) => mark.Crater ? 6f : FadeSeconds;

    private void Write(int slot)
    {
        mesh.SetInstanceTransform(slot, marks[slot].Pose);
        var mark = marks[slot];
        SetOpacity(slot, Mathf.Clamp((mark.Expires - (mark.Crater ? craterClock : clock)) / Fade(mark), 0f, 1f));
    }

    private void SetOpacity(int slot, float opacity) =>
        mesh.SetInstanceCustomData(slot, new Color(opacity, marks[slot].Seed, marks[slot].Crater ? 1f : 0f, 0f));

    internal void Clear()
    {
        count = craterCount = 0;
        clock = untilRefresh = craterClock = untilCraterRefresh = 0f;
        mesh.VisibleInstanceCount = 0;
    }
}
