// Bounded world-space projectile smoke. Upload only new puffs; age and billow on GPU.
using Godot;

namespace MassiveRts;

internal sealed class ProjectileSmokeWake
{
    private const int Capacity = 4096, PendingLimit = 512;
    private const float Lifetime = 1.85f;
    private readonly record struct Puff(Vector3 Position, float Diameter, float Seed);
    private readonly Puff[] pending = new Puff[PendingLimit];
    private readonly ProjectileCatalog catalog;
    private readonly ShaderMaterial material;
    private readonly MultiMesh mesh;
    private int pendingCount, write, visible;
    private uint sequence;
    private float clock, lastEmission;

    internal ProjectileSmokeWake(Node3D parent, ProjectileCatalog catalog, Vector2 wind)
    {
        this.catalog = catalog;
        if (!float.IsFinite(wind.X) || !float.IsFinite(wind.Y)) wind = MuzzleSmoke.DefaultWind;
        material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://GAMEPLAY/PROJECTILES/Shared/ProjectileFlightSmoke.gdshader")
        };
        material.SetShaderParameter("smoke_wind", new Vector3(wind.X, 0f, wind.Y));
        material.SetShaderParameter("lifetime", Lifetime);
        mesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = new QuadMesh { Material = material }, InstanceCount = Capacity, VisibleInstanceCount = 0
        };
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = "ProjectileSmokeWake", Multimesh = mesh, ExtraCullMargin = 12f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    // The simulation only queues fixed-size value data, no rendering mutations.
    internal void Emit(Vector3 position, int type)
    {
        if (pendingCount >= PendingLimit) return;
        float seed = (unchecked(++sequence * 2654435761u) >> 16) / 65535f;
        pending[pendingCount++] = new Puff(position, catalog.FlightSmokeDiameter(type), seed);
    }

    internal void Advance(float delta)
    {
        if (pendingCount == 0 && visible == 0) return;
        clock += Mathf.Max(0f, delta);
        if (pendingCount > 0)
        {
            for (int i = 0; i < pendingCount; i++)
            {
                var puff = pending[i];
                mesh.SetInstanceTransform(write, new Transform3D(Basis.Identity, puff.Position));
                mesh.SetInstanceCustomData(write, new Color(clock, puff.Diameter, puff.Seed, 0f));
                write = (write + 1) % Capacity;
                visible = Mathf.Min(Capacity, visible + 1);
            }
            pendingCount = 0;
            lastEmission = clock;
            mesh.VisibleInstanceCount = visible;
        }
        if (clock - lastEmission >= Lifetime)
        {
            visible = write = 0;
            mesh.VisibleInstanceCount = 0;
            clock = lastEmission = 0f;
        }
        material.SetShaderParameter("smoke_clock", clock);
    }
}
