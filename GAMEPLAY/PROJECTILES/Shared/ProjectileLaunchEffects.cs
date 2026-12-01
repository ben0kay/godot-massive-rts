// Renders arcing trails, muzzle flashes, and hot projectile cores in shared batches.
using Godot;

namespace MassiveRts;

internal sealed class ProjectileLaunchEffects
{
    private const float TrailSeconds = 0.32f;
    private readonly ProjectileCatalog catalog;
    private readonly MultiMesh trails, flashes, glows;

    internal ProjectileLaunchEffects(Node3D parent, ProjectileCatalog catalog, int capacity)
    {
        this.catalog = catalog;
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileLaunchEffects.gdshader")
        };
        trails = CreateBatch(parent, new QuadMesh { SubdivideWidth = 11, Material = material }, capacity, useColors: true);
        flashes = CreateFlashBatch(parent, material, capacity);
        glows = CreateBatch(parent, new QuadMesh { Material = material }, capacity);
    }

    internal static MultiMesh CreateFlashBatch(Node parent, ShaderMaterial material, int capacity) =>
        CreateBatch(parent, new QuadMesh { Material = material }, capacity, useColors: true);

    internal static void WriteFlash(MultiMesh batch, int slot, Vector3 origin, float age, float scale, MuzzleFlashVisual style)
    {
        batch.SetInstanceTransform(slot, new Transform3D(Basis.Identity, origin));
        batch.SetInstanceColor(slot, style.Tint);
        batch.SetInstanceCustomData(slot, new Color(age / style.Duration, scale * style.Scale, style.Intensity, -1f));
    }

    private static MultiMesh CreateBatch(Node parent, Mesh mesh, int capacity, bool useColors = false)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, UseColors = useColors, Mesh = mesh, InstanceCount = capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = 40f
        });
        return batch;
    }

    internal void Sync(ProjectileSystem projectiles)
    {
        int trailCount = 0, flashCount = 0, glowCount = 0;
        for (int i = 0; i < projectiles.Count; i++)
        {
            int type = projectiles.Type[i];
            if (!catalog.UsesLaunchEffects(type)) continue;
            float scale = catalog.VisualScale(type);
            float effectScale = catalog.LaunchEffectScale(type);
            Vector3 origin = projectiles.Position[i];
            bool hasSmoke = catalog.UsesFlightSmoke(type);
            Vector3 glowPosition = hasSmoke ? origin + projectiles.Direction[i].Normalized() * (0.48f * scale) : origin;
            glows.SetInstanceTransform(glowCount, new Transform3D(Basis.Identity, glowPosition));
            glows.SetInstanceCustomData(glowCount++, new Color(hasSmoke ? scale * 0.72f : scale, 0f, 0f, -2f));
            float age = projectiles.AgeAt(i);
            if (age > 0f)
            {
                trails.SetInstanceTransform(trailCount, new Transform3D(Basis.Identity, projectiles.Position[i]));
                trails.SetInstanceColor(trailCount, new Color(Factions.Color(projectiles.FactionAt(i)), effectScale));
                trails.SetInstanceCustomData(trailCount++, projectiles.TrailCurveAt(i, TrailSeconds * effectScale));
            }
            var flash = catalog.MuzzleFlash(type);
            if (age < flash.Duration && flash.Scale > 0f && flash.Intensity > 0f)
                WriteFlash(flashes, flashCount++, projectiles.MuzzleAt(i), age, effectScale, flash);
        }
        trails.VisibleInstanceCount = trailCount;
        flashes.VisibleInstanceCount = flashCount;
        glows.VisibleInstanceCount = glowCount;
    }
}
