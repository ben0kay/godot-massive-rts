// Runs editor support flyovers and temporary repair drones on the battle clock.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class BattleSupport : Node3D
{
    internal enum Ability { Airstrike, Repair }
    internal const float BlastRadius = 14f, RepairRadius = 18f;
    private const float FlightSpeed = 92.4f, FlightHeight = 49f, DropSeconds = .75f;
    private const float RepairSeconds = 12f, RepairTick = .3f;
    private const int MaxActive = 12;
    private readonly List<Mission> missions = new();
    private readonly Mesh planeMesh, bombMesh, podMesh, droneMesh, shadowMesh;
    private readonly ShaderMaterial supportArmor;
    private readonly StandardMaterial3D shadowMaterial;
    private readonly ImmediateMesh trails = new();
    private const int TrailSegments = 14;
    private const float TrailLength = 18f;
    internal bool Active => missions.Count > 0;

    private sealed class Mission
    {
        internal Ability Ability;
        internal Vector3 Target, Approach;
        internal MeshInstance3D Plane, Payload, Shadow;
        internal MeshInstance3D[] Drones;
        internal int[] Patients;
        internal float Age, DropAt, ExitAt, RepairIn;
        internal bool Landed;
    }

    internal BattleSupport()
    {
        planeMesh = AirframeMeshes.Support;
        droneMesh = AirframeMeshes.RepairDrone;
        supportArmor = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://GAMEPLAY/COMBAT/SUPPORT/SupportArmor.gdshader")
        };
        // The current support sandbox is Blue-only. Keep the palette source
        // shared so this can be extended to other factions later.
        supportArmor.SetShaderParameter("faction_tint", Factions.Color(Factions.Blue));
        shadowMesh = CreateShadow();
        shadowMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.025f, 0.035f, 0.055f, 0.42f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        bombMesh = Box(new Vector3(.8f, 1.5f, .8f), "#d8894a");
        podMesh = Box(new Vector3(2.1f, 1.45f, 2.1f), "#537985");
        AddChild(new MeshInstance3D
        {
            Mesh = trails,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static StandardMaterial3D Paint(Color color) => new()
    {
        AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    private static Mesh Box(Vector3 size, string color) =>
        new BoxMesh { Size = size, Material = Paint(new Color(color)) };

    private MeshInstance3D Model(Mesh mesh, Vector3 position)
    {
        var node = new MeshInstance3D { Mesh = mesh, Position = position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(node);
        return node;
    }

    internal bool Call(Ability ability, Vector3 target, float boundary)
    {
        if (missions.Count >= MaxActive) return false;
        Vector3 approach = new(-boundary - 16f, target.Y + FlightHeight, target.Z);
        var plane = Model(planeMesh, approach);
        plane.MaterialOverride = supportArmor;
        plane.RotationDegrees = new Vector3(0f, 90f, 0f); // +Z mesh, +X flight.
        var shadow = Model(shadowMesh, approach);
        shadow.MaterialOverride = shadowMaterial;
        shadow.RotationDegrees = plane.RotationDegrees;
        shadow.Visible = false;
        missions.Add(new Mission
        {
            Ability = ability, Target = target, Approach = approach, Plane = plane, Shadow = shadow,
            DropAt = (target.X - approach.X) / FlightSpeed,
            ExitAt = 2f * (boundary + 16f) / FlightSpeed
        });
        return true;
    }

    internal void Step(UnitState units, SpatialGrid grid, ShockwaveRenderer effects, float dt, float padding, int damageType)
    {
        for (int i = missions.Count - 1; i >= 0; i--)
        {
            Mission mission = missions[i];
            mission.Age += dt;
            if (mission.Plane != null)
            {
                mission.Plane.Position = mission.Approach + Vector3.Right * (mission.Age * FlightSpeed);
                if (mission.Age >= mission.ExitAt)
                {
                    Remove(ref mission.Plane);
                    Remove(ref mission.Shadow);
                }
                else UpdateShadow(mission, units.Grounding?.Field);
            }
            float sinceDrop = mission.Age - mission.DropAt;
            if (sinceDrop < 0f) continue;
            if (!mission.Landed)
            {
                mission.Payload ??= Model(mission.Ability == Ability.Airstrike ? bombMesh : podMesh, mission.Target);
                float progress = Mathf.Clamp(sinceDrop / DropSeconds, 0f, 1f);
                mission.Payload.Position = mission.Target + Vector3.Up * (.72f + FlightHeight * (1f - progress * progress));
                if (progress < 1f) continue;
                mission.Landed = true;
                if (mission.Ability == Ability.Airstrike)
                {
                    Remove(ref mission.Payload);
                    AreaDamage.Radial(units, grid, Factions.Blue, mission.Target, BlastRadius, 180f, .3f, padding, damageType: damageType);
                    effects.Emit(mission.Target, BlastRadius, mission.Target + Vector3.Up, Factions.Blue);
                    effects.EmitScorch(mission.Target, BlastRadius, units.Grounding?.Field);
                }
                else
                {
                    mission.Drones = new MeshInstance3D[3];
                    mission.Patients = new[] { -1, -1, -1 };
                    for (int drone = 0; drone < mission.Drones.Length; drone++)
                    {
                        mission.Drones[drone] = Model(droneMesh, mission.Target + Vector3.Up * 1.2f);
                        mission.Drones[drone].MaterialOverride = supportArmor;
                    }
                }
            }
            if (mission.Drones != null)
            {
                if (sinceDrop < DropSeconds + RepairSeconds) Repair(mission, units, grid, dt, padding);
                else if (sinceDrop < DropSeconds + RepairSeconds + .55f)
                {
                    foreach (var drone in mission.Drones)
                        drone.Position = drone.Position.MoveToward(units.OnTerrain(new Vector3(drone.Position.X, mission.Target.Y, drone.Position.Z)), 4f * dt);
                }
                else
                {
                    foreach (var drone in mission.Drones)
                    {
                        drone.QueueFree();
                    }
                    mission.Drones = null;
                    Remove(ref mission.Payload);
                }
            }
            if (mission.Plane == null && mission.Payload == null) missions.RemoveAt(i);
        }
        SyncTrails();
    }

    // Same offset, depth and tint convention as AirSquadronVisuals.
    private static void UpdateShadow(Mission mission, TerrainHeightField terrain)
    {
        Vector3 position = mission.Plane.Position;
        float ground = terrain?.At(position.X, position.Z) ?? 0f;
        Vector2 offset = GroundShadowMeshes.SceneryOffset(Mathf.Max(0f, position.Y - ground));
        float x = position.X + offset.X, z = position.Z + offset.Y;
        mission.Shadow.Position = new Vector3(x, (terrain?.At(x, z) ?? 0f) + 0.08f, z);
        mission.Shadow.Visible = true;
    }

    // Flight is straight and constant speed, so the historical wingtip path
    // is analytic. One bounded line surface, no sample buffers or particles.
    private void SyncTrails()
    {
        trails.ClearSurfaces();
        bool drawing = false;
        foreach (var mission in missions)
        {
            if (mission.Plane == null) continue;
            float length = Mathf.Min(TrailLength, mission.Age * FlightSpeed);
            if (length <= 0.001f) continue;
            if (!drawing)
            {
                trails.SurfaceBegin(Mesh.PrimitiveType.Lines);
                drawing = true;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 tip = AirframeMeshes.SupportWingtip;
                tip.X *= side;
                // Rotate the local +Z-forward wingtip into world +X.
                Vector3 start = mission.Plane.Position + new Vector3(tip.Z, tip.Y, -tip.X);
                for (int segment = 0; segment < TrailSegments; segment++)
                {
                    float a = segment / (float)TrailSegments, b = (segment + 1f) / TrailSegments;
                    trails.SurfaceSetColor(new Color(1f, 1f, 1f, 0.5f * (1f - a)));
                    trails.SurfaceAddVertex(start - Vector3.Right * (a * length));
                    trails.SurfaceSetColor(new Color(1f, 1f, 1f, 0.5f * (1f - b)));
                    trails.SurfaceAddVertex(start - Vector3.Right * (b * length));
                }
            }
        }
        if (drawing) trails.SurfaceEnd();
    }

    // Flat non-overlapping silhouette matching the support hull and wing span.
    private static Mesh CreateShadow()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        void Triangle(Vector2 a, Vector2 b, Vector2 c)
        {
            surface.AddVertex(new Vector3(a.X, 0f, a.Y));
            surface.AddVertex(new Vector3(b.X, 0f, b.Y));
            surface.AddVertex(new Vector3(c.X, 0f, c.Y));
        }
        Triangle(new(-0.78f,-4.8f), new(0.78f,-4.8f), new(0.98f,3.4f));
        Triangle(new(-0.78f,-4.8f), new(0.98f,3.4f), new(-0.98f,3.4f));
        Triangle(new(-0.98f,3.4f), new(0.98f,3.4f), new(0f,5.2f));
        for (int side = -1; side <= 1; side += 2)
        {
            Triangle(new(side*0.88f,-1.9f), new(side*2.7f,-1.72f), new(side*6f,-0.8f));
            Triangle(new(side*0.88f,-1.9f), new(side*6f,-0.8f), new(side*5.85f,0.1f));
            Triangle(new(side*0.88f,-1.9f), new(side*5.85f,0.1f), new(side*0.98f,2.15f));
            Triangle(new(side*0.81f,-4.55f), new(side*2.45f,-4.38f), new(side*2.25f,-3.65f));
            Triangle(new(side*0.81f,-4.55f), new(side*2.25f,-3.65f), new(side*0.85f,-2.98f));
        }
        return surface.Commit();
    }

    private static void Repair(Mission mission, UnitState units, SpatialGrid grid, float dt, float padding)
    {
        mission.RepairIn -= dt;
        if (mission.RepairIn <= 0f)
        {
            mission.RepairIn += RepairTick;
            System.Array.Fill(mission.Patients, -1);
            var candidates = grid.GetNearbySoldiers(mission.Target, RepairRadius + padding);
            while (candidates.MoveNext())
            {
                int id = candidates.Current;
                if (units.Faction[id] != Factions.Blue || units.Health[id] <= 0f || units.IsAirborne(id) ||
                    units.Health[id] >= units.Catalog[units.Type[id]].Health ||
                    ObstacleField.Xz(units.Position[id] - mission.Target).LengthSquared() > RepairRadius * RepairRadius) continue;
                int best = -1;
                float distance = float.PositiveInfinity;
                for (int drone = 0; drone < mission.Drones.Length; drone++)
                {
                    if (mission.Patients[drone] >= 0) continue;
                    float candidate = mission.Drones[drone].Position.DistanceSquaredTo(units.Position[id]);
                    if (candidate >= distance) continue;
                    best = drone;
                    distance = candidate;
                }
                if (best >= 0) mission.Patients[best] = id;
                if (mission.Patients[0] >= 0 && mission.Patients[1] >= 0 && mission.Patients[2] >= 0) break;
            }
        }

        for (int drone = 0; drone < mission.Drones.Length; drone++)
        {
            int id = mission.Patients[drone];
            bool valid = id >= 0 && units.Health[id] > 0f && !units.IsAirborne(id) &&
                ObstacleField.Xz(units.Position[id] - mission.Target).LengthSquared() <= RepairRadius * RepairRadius;
            float angle = mission.Age * 2f + drone * Mathf.Tau / 3f;
            Vector3 destination = valid ? units.Position[id] :
                units.OnTerrain(mission.Target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2.8f);
            Vector3 hover = destination + Vector3.Up * 1.2f;
            var model = mission.Drones[drone];
            model.Position = model.Position.MoveToward(hover, 15f * dt);
            if (valid && model.Position.DistanceSquaredTo(hover) < 2.25f)
                units.RestoreHealth(id, 28f * dt);
        }
    }

    private static void Remove(ref MeshInstance3D model)
    {
        model.QueueFree();
        model = null;
    }
}
