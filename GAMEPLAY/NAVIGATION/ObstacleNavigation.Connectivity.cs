using Godot;

namespace MassiveRts;

public sealed partial class ObstacleNavigation
{
    internal TerrainConnectivity Connectivity { get; set; }

    // Only ordinary ranged unit pursuit consumes the proof. Explicit orders,
    // air targets, firing-point/partial requests and special weapons keep their
    // original route and engagement paths.
    internal AttackProbe ConnectivityAttack(UnitState units, int id)
    {
        if (Connectivity == null || units == null || units.LiveOrders?.Kind(id) != null ||
            units.OpeningOrders?.Active(id) == true || units.IsAirborne(id)) return default;
        byte type = units.Type[id];
        ref readonly var stats = ref catalog[type];
        if (!stats.Ranged || stats.HasBeam || stats.Outline.IsDreadnaught ||
            catalog.PrimaryRockets(type).Length != 0 || catalog.IndependentRockets(type).Length != 0)
            return default;
        var mount = catalog.IndependentPrimary(type);
        int projectile = mount?.Weapon.Projectile ?? stats.ProjectileType;
        if ((uint)projectile >= (uint)catalog.Projectiles.Count) return default;
        var flight = catalog.Projectiles.Flight(projectile);
        if (flight.ObstacleFire == ObstacleFireMode.IndirectFire) return default;
        // Standard attack admission measures distance from the hull. Also
        // allow authored mount offsets and secondary roof gun range. Maximum
        // rally and open-ground range bound all candidate firing positions.
        float reach = stats.Reach * RallyPulse.MaximumMultiplier + flight.ExplosionRadius;
        if (mount is { } primary)
        {
            reach += HorizontalLength(primary.Weapon.Pose.Origin) + HorizontalLength(primary.Muzzle);
            if (catalog.RoofWeaponFor(type) is { } roof)
            {
                if ((uint)roof.Weapon.Projectile >= (uint)catalog.Projectiles.Count) return default;
                reach = Mathf.Max(reach, roof.Weapon.MaximumRange * RallyPulse.MaximumMultiplier +
                    HorizontalLength(primary.Weapon.Pose.Origin) + HorizontalLength(roof.Weapon.Pose.Origin) +
                    HorizontalLength(roof.Muzzle) + catalog.Projectiles.Flight(roof.Weapon.Projectile).ExplosionRadius);
            }
        }
        return new AttackProbe(Connectivity, new(fields[type], stats.Footprint), units, id, reach);
    }

    private static float HorizontalLength(Vector3 value) => ObstacleField.Xz(value).Length();

    internal readonly struct AttackProbe(TerrainConnectivity owner, TerrainConnectivity.Profile profile,
        UnitState units, int seeker, float reach)
    {
        internal bool Rejects(int target) => Rejects(target, route: false, 0f, out _);

        internal bool RejectsRoute(int target, float stop, out TerrainConnectivity.Admission admission) =>
            Rejects(target, route: true, stop, out admission);

        private bool Rejects(int target, bool route, float stop, out TerrainConnectivity.Admission admission)
        {
            admission = TerrainConnectivity.Admission.NotChecked;
            if (owner == null || target < 0 || !units.IsCombatant(target) || units.IsAirborne(target))
                return false;
            // Ranged admission uses center distance, and stop is a distance
            // along a segment to the target. Mount/range padding above and the
            // triangle inequality place every allowed endpoint in this XZ disk.
            float envelope = Mathf.Max(stop, reach + units.Catalog[units.Type[target]].Footprint);
            Vector2 start = ObstacleField.Xz(units.Position[seeker]);
            Vector2 goal = ObstacleField.Xz(units.Position[target]);
            return owner.Check(profile, start, goal, envelope, attack: !route, out admission) == TerrainConnectivity.Result.Disconnected;
        }
    }
}
