// Batches short-lived muzzle smoke independently of projectile travel and impact.
using Godot;

namespace MassiveRts;

internal sealed class MuzzleSmoke
{
    internal static readonly Vector2 DefaultWind = new(1.0f, 0f);
    private readonly bool rising;
    private readonly int capacity;
    private const float Delay = 0.065f;
    private const float Lifetime = 2.4f;
    private readonly record struct Puff(Vector3 Origin, float Born, float Seed, float Scale, bool Dark, SmokeVisual Style);
    private readonly Puff[] puffs;
    internal bool Active => count > 0;
    private readonly MultiMesh batch;
    private Vector3 wind;
    private int count;
    private uint sequence;
    private float clock;

    internal MuzzleSmoke(Node3D parent, Vector2 wind, bool rising = false)
    {
        this.rising = rising;
        capacity = rising ? 256 : 512;
        puffs = new Puff[capacity];
        SetWind(wind);
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/MuzzleSmoke.gdshader")
        };
        batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, UseColors = true, Mesh = new QuadMesh { Material = material },
            InstanceCount = capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = rising ? 13f : 3f
        });
    }

    internal void SetWind(Vector2 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y)) value = DefaultWind;
        wind = new Vector3(value.X, 0f, value.Y);
    }

    internal void Emit(Vector3 muzzle, float scale = 1f, bool dark = false, SmokeVisual? style = null)
    {
        var visual = style ?? SmokeVisual.Legacy;
        if (count == capacity || !visual.Visible) return;
        float seed = (unchecked(++sequence * 2654435761u) >> 16) / 65535f;
        puffs[count++] = new Puff(muzzle, clock + (rising ? 0f : Delay), seed, scale, dark, visual);
    }

    internal void Clear()
    {
        count = 0;
        clock = 0f;
        batch.VisibleInstanceCount = 0;
    }

    internal void Advance(float delta)
    {
        if (count == 0) return;
        clock += delta;
        int visible = 0;
        for (int i = count - 1; i >= 0; i--)
        {
            var puff = puffs[i];
            float lifetime = (rising ? 4f : Lifetime) * puff.Style.Lifetime;
            float age = clock - puff.Born;
            if (age >= lifetime)
            {
                puffs[i] = puffs[--count];
                continue;
            }
            if (age < 0f) continue;

            float progress = age / lifetime;
            Vector3 center = puff.Origin + wind * (age * (0.52f + puff.Seed * 0.35f) * puff.Style.Spread)
                + Vector3.Up * (age * (rising ? 1.15f : 0.38f) * puff.Style.Rise);
            batch.SetInstanceTransform(visible, new Transform3D(Basis.Identity, center));
            batch.SetInstanceColor(visible, puff.Style.Modulation);
            batch.SetInstanceCustomData(visible++, new Color(progress, puff.Seed, puff.Scale * puff.Style.Size, puff.Dark ? 1f : 0f));
        }
        batch.VisibleInstanceCount = visible;
        if (count == 0) clock = 0f;
    }
}
