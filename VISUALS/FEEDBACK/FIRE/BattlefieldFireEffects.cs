// Batches cosmetic wreck and impact fires with independently bounded allocations.
using Godot;

namespace MassiveRts;

internal sealed class BattlefieldFireEffects
{
    private const int PerSourceCapacity = 32;
    private const float RefreshSeconds = 0.1f;
    private readonly Fire[] fires = new Fire[3 * PerSourceCapacity];
    private readonly MultiMesh flames, glows;
    private readonly Node3D parent;
    private Vector2 wind;
    private MuzzleSmoke smoke;
    private int wreckCount, impactCount, livingCount;
    private uint sequence;
    private float pending;
    private bool removedWreck;
    private record struct Fire(uint Id, Vector3 Surface, Vector3 FlameBase, Transform3D GlowPose, float Scale,
        float Lifetime, float Fade, float Seed, bool Smoke, bool Glow, float Age = 0, float NextPuff = 0);

    internal BattlefieldFireEffects(Node3D parent, Vector2 wind)
    {
        this.parent = parent;
        this.wind = wind;
        flames = CreateBatch("BattlefieldFlame", new QuadMesh(), 11f);
        glows = CreateBatch("FireGroundGlow", new PlaneMesh { Size = new Vector2(2f, 2f) }, 3f);
    }

    private MultiMesh CreateBatch(string shader, PrimitiveMesh mesh, float cullMargin)
    {
        mesh.Material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://VISUALS/FEEDBACK/FIRE/{shader}.gdshader") };
        var batch = new MultiMesh
        {
            Mesh = mesh, TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            InstanceCount = fires.Length, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = cullMargin
        });
        return batch;
    }

    // =========================================================
    internal uint IgniteWreck(Vector3 ground, float height, float duration, float size, bool smokeEnabled,
        bool glowEnabled, TerrainHeightField terrain)
    {
        if (wreckCount == PerSourceCapacity) return 0;
        float lifetime = Clamp(duration, 20f, 1f, 120f);
        float scale = Clamp(size, 1f, 0.15f, 4f);
        var fire = CreateFire(ground, height * 0.35f, scale, lifetime, lifetime * 0.4f, true,
            smokeEnabled, glowEnabled, terrain);
        fires[wreckCount++] = fire;
        return fire.Id;
    }

    internal void IgniteImpact(Vector3 ground, in ProjectileImpactVisuals effect, TerrainHeightField terrain)
    {
        float scale = effect.FireScale * 0.625f;
        for (int i = PerSourceCapacity; i < PerSourceCapacity + impactCount; i++)
        {
            if (fires[i].Surface.DistanceSquaredTo(ground) > 0.75f * 0.75f) continue;
            fires[i].Age = 0;
            fires[i].Lifetime = effect.FireDuration;
            fires[i].Fade = Mathf.Min(2f, effect.FireDuration);
            return;
        }
        if (impactCount == PerSourceCapacity) return;
        fires[PerSourceCapacity + impactCount++] = CreateFire(ground, 0.04f, scale, effect.FireDuration,
            Mathf.Min(2f, effect.FireDuration), false, true, true, terrain);
    }

    internal void SetLivingBurns(System.ReadOnlySpan<Vector3> positions, bool emitSmoke)
    {
        int start = 2 * PerSourceCapacity;
        livingCount = Mathf.Min(positions.Length, PerSourceCapacity);
        for (int i = 0; i < livingCount; i++)
        {
            Vector3 point = positions[i];
            fires[start + i] = new Fire(0, point, point, default, .32f, 1f, 1f, (i * .618f) % 1f, false, false);
            if (!emitSmoke) continue;
            smoke ??= new MuzzleSmoke(parent, wind, rising: true);
            smoke.Emit(point + Vector3.Up * .35f, .32f, dark: true);
        }
        Upload();
    }

    private Fire CreateFire(Vector3 ground, float flameOffset, float scale, float lifetime, float fade,
        bool wreck, bool hasSmoke, bool glow, TerrainHeightField terrain)
    {
        uint id = ++sequence;
        if (id == 0) id = ++sequence;
        float seed = (unchecked(id * 2654435761u) >> 16) / 65535f;
        var pose = GroundMarkPlacement.Pose(ground, 1.65f * scale, terrain, seed, 0.065f);
        return new Fire(wreck ? id : 0, ground, ground + Vector3.Up * flameOffset, pose,
            scale, lifetime, fade, seed, hasSmoke, glow);
    }

    internal void Extinguish(uint handle)
    {
        if (handle == 0) return;
        for (int i = 0; i < wreckCount; i++)
        {
            if (fires[i].Id != handle) continue;
            fires[i] = fires[--wreckCount];
            removedWreck = true;
            return;
        }
    }

    // =========================================================
    internal void Advance(float delta)
    {
        if (removedWreck)
        {
            removedWreck = false;
            Upload();
        }
        if (delta <= 0 || (wreckCount + impactCount == 0 && smoke?.Active != true))
        {
            if (wreckCount + impactCount == 0 && smoke?.Active != true) pending = 0;
            return;
        }
        pending += delta;
        if (pending < RefreshSeconds) return;
        float elapsed = pending;
        pending = 0;
        smoke?.Advance(elapsed);
        UpdateRange(0, ref wreckCount, elapsed);
        UpdateRange(PerSourceCapacity, ref impactCount, elapsed);
        Upload();
    }

    private void UpdateRange(int start, ref int count, float delta)
    {
        for (int i = start + count - 1; i >= start; i--)
        {
            ref var fire = ref fires[i];
            fire.Age += delta;
            if (fire.Age >= fire.Lifetime)
            {
                fire = fires[start + --count];
                continue;
            }
            if (!fire.Smoke) continue;
            fire.NextPuff -= delta;
            if (fire.NextPuff > 0) continue;
            float intensity = Intensity(fire);
            fire.NextPuff = Mathf.Lerp(1.6f, Mathf.Lerp(.65f, .9f, fire.Seed), intensity);
            if (intensity < .1f) continue;
            smoke ??= new MuzzleSmoke(parent, wind, rising: true);
            smoke.Emit(fire.FlameBase + Vector3.Up * (fire.Scale * .65f), fire.Scale * (.45f + .5f * intensity), dark: true);
        }
    }

    private static float Intensity(in Fire fire) => Mathf.Min(1f, (fire.Lifetime - fire.Age) / fire.Fade);

    private void Upload()
    {
        int flame = 0, glow = 0;
        for (int range = 0; range < 3; range++)
        {
            int start = range * PerSourceCapacity;
            int end = start + (range == 0 ? wreckCount : range == 1 ? impactCount : livingCount);
            for (int i = start; i < end; i++)
            {
                ref readonly var fire = ref fires[i];
                var data = new Color(Intensity(fire), fire.Seed, fire.Scale, 0);
                flames.SetInstanceTransform(flame, new Transform3D(Basis.Identity, fire.FlameBase));
                flames.SetInstanceCustomData(flame++, data);
                if (!fire.Glow) continue;
                glows.SetInstanceTransform(glow, fire.GlowPose);
                glows.SetInstanceCustomData(glow++, data);
            }
        }
        flames.VisibleInstanceCount = flame;
        glows.VisibleInstanceCount = glow;
    }

    internal void SetWind(Vector2 value)
    {
        wind = value;
        smoke?.SetWind(value);
    }

    internal void Clear()
    {
        wreckCount = impactCount = livingCount = 0;
        removedWreck = false;
        pending = 0;
        flames.VisibleInstanceCount = glows.VisibleInstanceCount = 0;
        smoke?.Clear();
    }

    private static float Clamp(float value, float fallback, float min, float max) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
}
