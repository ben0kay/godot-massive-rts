// Persistent per-simulation-step beam presentation, using the shared rail beam
// shader. One bounded MultiMesh for all mobile beam styles, no projectile or node per shot.
using Godot;

namespace MassiveRts;

internal sealed class SustainedBeamEffects
{
    private readonly MultiMesh batch;
    private readonly int capacity;
    private int count, beams;
    private float idle;

    internal SustainedBeamEffects(Node3D parent, int capacity)
    {
        this.capacity = capacity;
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/BUILDINGS/RENDERING/RailgunBeam.gdshader")
        };
        batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, UseCustomData = true,
            Mesh = new PlaneMesh { Size = Vector2.One, Material = material },
            InstanceCount = capacity * 2, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = "SustainedBeams", Multimesh = batch,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    internal void Begin() { count = beams = 0; idle = 0f; }

    internal void Emit(Vector3 from, Vector3 to, byte faction, in SustainedBeamVisual style, bool impact)
    {
        Vector3 delta = to - from;
        float length = delta.Length();
        if (beams >= capacity || length <= .001f || style.Intensity <= 0f) return;
        beams++;
        Color tint = style.Colour(faction);
        if (tint.A <= 0f) return;
        Basis facing = Basis.LookingAt(delta, Mathf.Abs(delta.Y) > length * .98f ? Vector3.Right : Vector3.Up);
        batch.SetInstanceTransform(count, new Transform3D(
            facing * Basis.FromScale(new Vector3(style.Width, 1f, length)), (from + to) * .5f));
        batch.SetInstanceColor(count, tint);
        batch.SetInstanceCustomData(count++, new Color(0f, 0f, 0f, 0f));
        if (!impact || !style.ImpactFlare) return;
        batch.SetInstanceTransform(count, new Transform3D(Basis.Identity, to));
        batch.SetInstanceColor(count, tint);
        batch.SetInstanceCustomData(count++, new Color(2f, tint.A, 0f, 0f));
    }

    internal void End() => batch.VisibleInstanceCount = count;

    // Combat can cease without another simulation step (battle completion).
    // Paused scenes do not call AdvanceEffects, so the last pose remains paused.
    internal void Advance(float dt)
    {
        if (batch.VisibleInstanceCount == 0) return;
        idle += dt;
        if (idle > .4f) batch.VisibleInstanceCount = 0;
    }
}
