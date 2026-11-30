// Renders arcing trails, muzzle flashes, and hot projectile cores in shared batches.
using Godot;

namespace MassiveRts;

internal sealed class ProjectileLaunchEffects
{
    private const float TrailSeconds = 0.32f;
    private const float FlashSeconds = 0.10f;
    private readonly ProjectileCatalog catalog;
    private readonly MultiMesh trails, flashes, glows, smoke, lingeringSmoke;
    private const int SmokeLimit = 512, LingeringLimit = 256;
    private const float LingeringSeconds = .85f;
    private readonly record struct Wake(Vector3 Origin, Color Curve, float Diameter, float Age);
    private readonly Wake[] lingering = new Wake[LingeringLimit];
    private int lingeringCount;

    internal ProjectileLaunchEffects(Node3D parent, ProjectileCatalog catalog, int capacity)
    {
        this.catalog = catalog;
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileLaunchEffects.gdshader")
        };
        trails = CreateBatch(parent, new QuadMesh { SubdivideWidth = 11, Material = material }, capacity, useColors: true);
        flashes = CreateBatch(parent, new QuadMesh { Material = material }, capacity);
        glows = CreateBatch(parent, new QuadMesh { Material = material }, capacity);
        if (catalog.HasFlightSmoke)
        {
            var smokeMaterial = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileFlightSmoke.gdshader")
            };
            var mesh = new QuadMesh { SubdivideWidth = 31, Material = smokeMaterial };
            smoke = CreateBatch(parent, mesh, Mathf.Min(capacity, SmokeLimit), useColors: true);
            lingeringSmoke = CreateBatch(parent, mesh, LingeringLimit, useColors: true);
        }
    }

    private static MultiMesh CreateBatch(Node3D parent, Mesh mesh, int capacity, bool useColors = false)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, UseColors = useColors, Mesh = mesh, InstanceCount = capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = 100f
        });
        return batch;
    }

    // Smoke width and fade use normalized instance color channels, leaving the
    // four custom data floats available for the exact ballistic curve.
    private static void WriteSmoke(MultiMesh batch, int slot, Vector3 origin, Color curve, float diameter, float opacity)
    {
        batch.SetInstanceTransform(slot, new Transform3D(Basis.Identity, origin));
        batch.SetInstanceCustomData(slot, curve);
        batch.SetInstanceColor(slot, new Color(diameter * .5f, opacity, 0f, 1f));
    }

    internal void OnFlightSmokeEnded(Vector3 origin, Color curve, int type)
    {
        if (lingeringSmoke == null || lingeringCount >= LingeringLimit) return;
        lingering[lingeringCount++] = new Wake(origin, curve, catalog.FlightSmokeDiameter(type), 0f);
    }

    internal void Advance(float delta)
    {
        if (lingeringCount == 0 || delta <= 0f) return;
        int visible = 0;
        for (int i = lingeringCount - 1; i >= 0; i--)
        {
            var wake = lingering[i] with { Age = lingering[i].Age + delta };
            if (wake.Age >= LingeringSeconds)
            {
                lingering[i] = lingering[--lingeringCount];
                continue;
            }
            lingering[i] = wake;
            float t = wake.Age / LingeringSeconds;
            WriteSmoke(lingeringSmoke, visible++, wake.Origin + Vector3.Up * (wake.Age * .25f),
                wake.Curve, Mathf.Min(2f, wake.Diameter * (1f + .25f * t)), 1f - t);
        }
        lingeringSmoke.VisibleInstanceCount = visible;
    }

    internal void Sync(ProjectileSystem projectiles)
    {
        int trailCount = 0, flashCount = 0, glowCount = 0, smokeCount = 0;
        for (int i = 0; i < projectiles.Count; i++)
        {
            int type = projectiles.Type[i];
            if (!catalog.UsesLaunchEffects(type)) continue;
            float scale = catalog.VisualScale(type);
            Vector3 origin = projectiles.Position[i];
            bool hasSmoke = catalog.UsesFlightSmoke(type);
            Vector3 glowPosition = hasSmoke ? origin + projectiles.Direction[i].Normalized() * (0.48f * scale) : origin;
            glows.SetInstanceTransform(glowCount, new Transform3D(Basis.Identity, glowPosition));
            glows.SetInstanceCustomData(glowCount++, new Color(hasSmoke ? scale * 0.72f : scale, 0f, 0f, -2f));
            float age = projectiles.AgeAt(i);
            if (age > 0f)
            {
                trails.SetInstanceTransform(trailCount, new Transform3D(Basis.Identity, projectiles.Position[i]));
                trails.SetInstanceColor(trailCount, Factions.Color(projectiles.FactionAt(i)));
                trails.SetInstanceCustomData(trailCount++, projectiles.TrailCurveAt(i, TrailSeconds));
                if (hasSmoke && smoke != null && smokeCount < smoke.InstanceCount)
                    WriteSmoke(smoke, smokeCount++, origin, projectiles.TrailCurveAt(i, ProjectileSystem.FlightSmokeSeconds), catalog.FlightSmokeDiameter(type), 1f);
            }
            if (age < FlashSeconds)
            {
                flashes.SetInstanceTransform(flashCount, new Transform3D(Basis.Identity, projectiles.MuzzleAt(i)));
                flashes.SetInstanceCustomData(flashCount++, new Color(age / FlashSeconds, 0f, 0f, -1f));
            }
        }
        trails.VisibleInstanceCount = trailCount;
        flashes.VisibleInstanceCount = flashCount;
        glows.VisibleInstanceCount = glowCount;
        if (smoke != null) smoke.VisibleInstanceCount = smokeCount;
    }
}
