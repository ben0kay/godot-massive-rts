// Owns one cosmetic world-space lightning strike and transient camera illumination.
using Godot;
using System;

namespace MassiveRts;

internal sealed class BattlefieldLightning
{
    internal enum StrikeDistribution { EntireMap, NearCamera, Mixed }
    internal readonly record struct Settings(bool Enabled, bool Bolts, bool Branches, bool ReducedFlash,
        StrikeDistribution Distribution, float MinInterval, float MaxInterval, float Radius,
        float Brightness, float Atmosphere, float Duration, float Height);
    private static readonly Settings Starting = new(false, true, true, false, StrikeDistribution.EntireMap,
        5f, 13f, 65f, .75f, .12f, .35f, 90f);
    internal Settings Current { get; private set; } = Starting;
    internal event Action Changed;

    private readonly Camera3D camera;
    private readonly Func<float> boundary;
    private readonly Func<float, float, float> heightAt;
    private RandomNumberGenerator random;
    private MeshInstance3D flash, bolt;
    private ShaderMaterial flashMaterial, boltMaterial;
    private Vector3 strike;
    private float countdown, age, cooldown;
    private bool active, hasBolt;

    internal BattlefieldLightning(Camera3D camera, Func<float> boundary, Func<float, float, float> heightAt)
    {
        this.camera = camera;
        this.boundary = boundary;
        this.heightAt = heightAt;
    }

    internal void Configure(Settings next)
    {
        if (Current == next) return;
        bool reschedule = Current.Enabled != next.Enabled || Current.MinInterval != next.MinInterval ||
            Current.MaxInterval != next.MaxInterval;
        Current = next;
        if (!next.Enabled) ClearStrike();
        else
        {
            if (reschedule) Schedule();
            if (bolt != null && !next.Bolts) bolt.Hide();
        }
        Changed?.Invoke();
    }

    internal void ResetSettings()
    {
        Configure(Starting);
        ClearStrike();
    }

    internal void ClearStrike()
    {
        active = hasBolt = false;
        cooldown = 0f;
        flash?.Hide();
        bolt?.Hide();
        if (Current.Enabled) Schedule();
    }

    private RandomNumberGenerator Rng()
    {
        if (random == null)
        {
            random = new RandomNumberGenerator();
            random.Randomize();
        }
        return random;
    }

    private void Schedule()
    {
        float min = Mathf.Max(3f, Mathf.Min(Current.MinInterval, Current.MaxInterval));
        float max = Mathf.Max(min, Mathf.Max(Current.MinInterval, Current.MaxInterval));
        countdown = Rng().RandfRange(min, max);
    }

    // Use the actual ground focus rather than the elevated camera position.
    private Vector2 Focus()
    {
        if (camera is IsometricCamera iso && !iso.FreeRoam)
            return new Vector2(iso.AudioFocus.X, iso.AudioFocus.Z);
        Vector2 center = camera.GetViewport().GetVisibleRect().Size * .5f;
        Vector3 origin = camera.ProjectRayOrigin(center), direction = camera.ProjectRayNormal(center);
        float t = direction.Y < -.001f ? Mathf.Max(0f, -origin.Y / direction.Y) : 0f;
        Vector3 point = origin + direction * t;
        return new Vector2(point.X, point.Z);
    }

    internal void Trigger(bool nearCamera)
    {
        if (!Current.Enabled || active || cooldown > 0f) return;
        float edge = Mathf.Max(1f, boundary());
        var rng = Rng();
        Vector2 point;
        if (nearCamera)
        {
            Vector2 focus = Focus().Clamp(-Vector2.One * edge, Vector2.One * edge);
            float spread = Mathf.Min(edge, Mathf.Clamp(camera.Size * .16f, 2f, 40f));
            point = (focus + new Vector2(rng.RandfRange(-spread, spread), rng.RandfRange(-spread, spread)))
                .Clamp(-Vector2.One * edge, Vector2.One * edge);
        }
        else point = new Vector2(rng.RandfRange(-edge, edge), rng.RandfRange(-edge, edge));
        strike = new Vector3(point.X, heightAt(point.X, point.Y), point.Y);
        age = 0f;
        active = true;
        cooldown = 1f;
        Schedule();
        EnsureFlash();
        hasBolt = Current.Bolts;
        if (hasBolt) BuildBolt(rng);
        else bolt?.Hide();
        ApplyFlash();
    }

    // Periodic scheduling pauses, but a flash already in progress always decays.
    internal void Advance(float delta, bool paused)
    {
        if (!Current.Enabled) return;
        cooldown = Mathf.Max(0f, cooldown - delta);
        if (active)
        {
            age += delta;
            if (age >= Current.Duration)
            {
                active = hasBolt = false;
                flash?.Hide();
                bolt?.Hide();
            }
            else ApplyFlash();
        }
        if (paused) return;
        countdown -= delta;
        if (!active && countdown <= 0f)
        {
            bool near = Current.Distribution == StrikeDistribution.NearCamera ||
                (Current.Distribution == StrikeDistribution.Mixed && Rng().Randf() < .5f);
            Trigger(near);
        }
    }

    private void EnsureFlash()
    {
        if (flash != null) return;
        flashMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://VISUALS/WEATHER/LightningFlash.gdshader"),
            RenderPriority = -9
        };
        flash = new MeshInstance3D
        {
            Name = "Lightning Flash", Position = new Vector3(0f, 0f, -2f),
            Mesh = new QuadMesh { Size = new Vector2(2f, 2f), Material = flashMaterial },
            ExtraCullMargin = 16f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        camera.AddChild(flash);
    }

    private void ApplyFlash()
    {
        float progress = Mathf.Clamp(age / Current.Duration, 0f, 1f);
        float envelope = Mathf.Pow(1f - progress, 2f);
        float night = Mathf.Lerp(.48f, 1f, BattlefieldLighting.Darkness);
        float strength = Current.Brightness * envelope * night;
        float distance = Focus().DistanceTo(new Vector2(strike.X, strike.Z));
        float atmospheric = Current.ReducedFlash ? 0f : Current.Atmosphere * envelope * night *
            (1f - Mathf.SmoothStep(Current.Radius, Current.Radius * 5f, distance));
        flashMaterial.SetShaderParameter("strike_xz", new Vector2(strike.X, strike.Z));
        flashMaterial.SetShaderParameter("strike_radius", Current.Radius);
        flashMaterial.SetShaderParameter("local_strength", strength);
        flashMaterial.SetShaderParameter("ambient_strength", atmospheric);
        flash.Visible = strength > .001f || atmospheric > .001f;
        if (bolt != null)
        {
            float visible = Mathf.Clamp(1f - progress * 2.6f, 0f, 1f) * Current.Brightness;
            bolt.Visible = hasBolt && Current.Bolts && visible > .005f;
            if (bolt.Visible) boltMaterial.SetShaderParameter("bolt_strength", visible);
        }
    }

    // Bounded crossed ribbons, rebuilt only when a strike begins; normal depth testing.
    private void BuildBolt(RandomNumberGenerator rng)
    {
        if (bolt == null)
        {
            boltMaterial = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://VISUALS/WEATHER/LightningBolt.gdshader"),
                RenderPriority = 2
            };
            bolt = new MeshInstance3D
            {
                Name = "Lightning Bolt", TopLevel = true, MaterialOverride = boltMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            camera.AddChild(bolt);
        }
        bolt.GlobalPosition = strike;
        const int segments = 15;
        var points = new Vector3[segments + 1];
        for (int i = 1; i <= segments; i++)
        {
            float t = i / (float)segments;
            float spread = Current.Height * .055f * Mathf.Lerp(.25f, 1f, t);
            points[i] = new Vector3(rng.RandfRange(-spread, spread), Current.Height * t,
                rng.RandfRange(-spread, spread));
        }
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        float width = Mathf.Clamp(Current.Height * .008f, .20f, 1.2f);
        for (int i = 0; i < segments; i++) Segment(points[i], points[i+1], width);
        if (Current.Branches)
        {
            int count = rng.RandiRange(1, 3);
            for (int b = 0; b < count; b++)
            {
                Vector3 start = points[rng.RandiRange(5, 13)];
                Vector3 direction = new Vector3(rng.RandfRange(-1f, 1f), -.8f, rng.RandfRange(-1f, 1f)).Normalized();
                float length = Current.Height * rng.RandfRange(.12f, .28f);
                Vector3 prev = start;
                for (int i = 1; i <= 4; i++)
                {
                    Vector3 next = start + direction * (length * i / 4f) +
                        new Vector3(rng.RandfRange(-1f, 1f), 0f, rng.RandfRange(-1f, 1f)) * length * .10f;
                    next.Y = Mathf.Max(.2f, next.Y);
                    Segment(prev, next, width * .5f * (1f - .14f * i));
                    prev = next;
                }
            }
        }
        bolt.Mesh = surface.Commit();

        void Segment(Vector3 a, Vector3 b, float w)
        {
            Vector3 axis = (b - a).Normalized();
            Vector3 side = axis.Cross(Vector3.Right).Normalized();
            if (side.LengthSquared() < .1f) side = axis.Cross(Vector3.Forward).Normalized();
            Ribbon(a, b, side * w);
            Ribbon(a, b, axis.Cross(side).Normalized() * w);
        }
        void Ribbon(Vector3 a, Vector3 b, Vector3 side)
        {
            Vertex(a-side, 0f); Vertex(a+side, 1f); Vertex(b+side, 1f);
            Vertex(a-side, 0f); Vertex(b+side, 1f); Vertex(b-side, 0f);
        }
        void Vertex(Vector3 p, float u)
        {
            surface.SetUV(new Vector2(u, 0f));
            surface.AddVertex(p);
        }
    }
}
