// Registers authored buildings and compiles stable type indices and shot timing.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class BuildingCatalog : Resource
{
    [Export] public Godot.Collections.Array<BuildingDefinition> Definitions { get; set; } = new();
}

public sealed class RuntimeBuildingCatalog
{
    private readonly List<BuildingStats> types = new();
    private readonly Dictionary<string, int> ids = new(StringComparer.Ordinal);
    public int Count => types.Count;
    public BuildingStats this[int type] => types[type];
    public bool TryResolve(string id, out int type)
    {
        type = -1;
        return id != null && ids.TryGetValue(id, out type);
    }

    public RuntimeBuildingCatalog(BuildingCatalog catalog, DamageRules rules, ProjectileCatalog projectiles)
    {
        foreach (var definition in catalog.Definitions)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id) ||
                !ids.TryAdd(definition.Id, types.Count))
                throw new ArgumentException($"Duplicate or missing building ID '{definition?.Id}' at '{definition?.ResourcePath}'.");
            var visual = definition.VisualProvider;
            if ((visual != null && (visual.BaseMesh == null || definition.ProximityMine)) ||
                (definition.DirectProjectile && (visual == null || visual.MuzzleCount is < 1 or > 8 ||
                    visual.HeadMesh == null || visual.WeaponMesh == null || definition.Projectile == null ||
                    !definition.AttacksSoldiers || definition.AirMissileMagazine > 0)))
                throw new ArgumentException($"Invalid visual or direct projectile configuration for '{definition.Id}' at '{definition.ResourcePath}'.");
            if (definition.FortressBuildOrder >= 0 && (visual == null || definition.ProximityMine))
                throw new ArgumentException($"Invalid Fortress build option '{definition.Id}' at '{definition.ResourcePath}'.");
            var mounts = definition.DirectProjectile ? new BuildingWeaponMount[visual.MuzzleCount] : null;
            if (mounts != null)
            {
                for (int i = 0; i < mounts.Length; i++)
                    mounts[i] = new BuildingWeaponMount(visual.Muzzle(i), visual.CasingPort(i), visual.CasingDirection(i));
            }
            float range = Clamp(definition.MaximumRange, 0.1f, 100f, 30f);
            int projectileType = -1;
            if (definition.Projectile != null)
            {
                if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
                var shot = definition.Projectile;
                float splash = shot.ExplodesOnImpact
                    ? Clamp(shot.ExplosionRadius * Clamp(definition.ExplosionRadiusMultiplier, 0.5f, 8f, 1f),
                        0.1f, 64f, 5f) : -1f;
                projectileType = projectiles.Register(shot,
                    Clamp(definition.ProjectileVisualScale, 0.5f, 4f, 1f), splash: splash,
                    arcScale: Clamp(definition.ProjectileArcScale, 0.5f, 3f, 1f));
            }
            types.Add(new BuildingStats(definition.Id, definition.DisplayName,
                Mathf.Clamp(definition.Width, 1, 16), Mathf.Clamp(definition.Depth, 1, 16),
                Clamp(definition.MinimumRange, 0f, range, Mathf.Min(4f, range)), range,
                DamageRules.ExplicitlyUnarmed(definition.DamageType) ? 0f : Clamp(definition.Damage, 0f, 100000f, 12f),
                1f / Clamp(definition.ShotsPerSecond, 0.05f, 60f, 2f),
                Mathf.DegToRad(Clamp(definition.TurretDegreesPerSecond, 1f, 3600f, 360f)),
                Clamp(definition.BeamSeconds, 0.01f, 10f, 3f), definition.RequiresLineOfSight, definition.AttacksSoldiers, (definition.AttacksSoldiers || definition.AirMissileMagazine > 0) && definition.Damage > 0f
                    ? rules.DamageType(definition.DamageType, definition.AirMissileMagazine > 0
                        ? WeaponDamageType.Kinetic : definition.Projectile == null ? WeaponDamageType.Energy : WeaponDamageType.Kinetic)
                    : (int)WeaponDamageType.None,
                Clamp(definition.Health, 1f, 1000000f, 1000f), new DamageResistances(definition.DamageResistancePercent), projectileType,
                ShieldEmitterStats.Compile(definition.ShieldEmitterEnabled, definition.ShieldRadius, definition.ShieldCapacity,
                    definition.ShieldRegenerationPerSecond, definition.ShieldDecayPerSecond),
                new AirDefenseStats(Mathf.Clamp(definition.AirMissileMagazine, 0, 12),
                    Clamp(definition.AirMissileReloadSeconds, 0.1f, 30f, 8f),
                    Clamp(definition.AirMissileVisualScale, 0.5f, 3f, 1f)),
                definition.EjectShellCasings, Clamp(definition.ShellCasingScale, 0.1f, 3f, 0.4f),
                definition.BurningEnabled && projectileType < 0 && definition.AirMissileMagazine == 0
                    ? new BurningStats(Clamp(definition.BurnDamagePerSecond, 0f, 100000f, 2f),
                        Clamp(definition.BurnDuration, .05f, 60f, 3f), Clamp(definition.BurnTickInterval, .05f, 10f, .5f),
                        Clamp(definition.BurnChance, 0f, 1f, 1f)) : default, definition.DamageExtras?.Compile() ?? default,
                Clamp(definition.ImpactDispersionRadius, 0f, 5f, 0f),
                definition.ProximityMine, Clamp(definition.MineActivationDelay, 0.05f, 5f, 0.5f),
                Clamp(definition.MineBlastRadius, 0.1f, 10f, 2.5f),
                Clamp(definition.MineEdgeDamageFraction, 0f, 1f, 0.3f), visual, mounts) { LaunchGroundGlow = definition.LaunchGroundGlow?.Compile(), MuzzleFlash = definition.WeaponMuzzleFlash?.Compile(), DamageSmoke = definition.DamageSmoke?.Compile() ?? SmokeVisual.Legacy, InterceptorTrail = definition.InterceptorTrail?.Compile() ?? TrailVisual.Legacy, WeaponSmoke = definition.WeaponSmoke?.Compile() ?? SmokeVisual.Legacy });
        }
    }

    private static float Clamp(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;
}

internal enum TowerWeapon { None, DirectBeam, Projectile, AntiAir, ProximityMine }

public readonly record struct AirDefenseStats(int Magazine, float ReloadSeconds, float VisualScale)
{
    public bool Enabled => Magazine > 0;
}

public readonly record struct BurningStats(float DamagePerSecond, float Duration, float Interval, float Chance);

public readonly record struct BuildingWeaponMount(Vector3 Muzzle, Vector3 CasingPort, Vector3 CasingDirection);

public readonly record struct BuildingStats(string Id, string Name, int Width, int Depth, float MinimumRange,
    float MaximumRange, float Damage, float Interval, float TurnRate, float BeamSeconds, bool RequiresLineOfSight, bool AttacksSoldiers, int DamageType, float Health, DamageResistances Resistances, int ProjectileType, ShieldEmitterStats ShieldEmitter, AirDefenseStats AirDefense,
    bool EjectShellCasings = false, float ShellCasingScale = 0.4f, BurningStats Burning = default, WeaponHitExtras Extras = default, float ImpactDispersionRadius = 0f,
    bool ProximityMine = false, float MineActivationDelay = 0.5f, float MineBlastRadius = 2.5f, float MineEdgeDamageFraction = 0.3f,
    BuildingVisualProvider Visual = null, BuildingWeaponMount[] DirectMounts = null)
{
    internal TrailVisual InterceptorTrail { get; init; } = TrailVisual.Legacy;
    internal SmokeVisual WeaponSmoke { get; init; } = SmokeVisual.Legacy;
    internal SmokeVisual DamageSmoke { get; init; } = SmokeVisual.Legacy;
    internal GroundGlowVisual? LaunchGroundGlow { get; init; }
    internal MuzzleFlashVisual? MuzzleFlash { get; init; }
    internal BuildingVisualProvider Model => Visual ?? BuildingVisualProvider.Fallback(ProjectileType >= 0, ShieldEmitter.Enabled, AirDefense.Enabled);
    internal bool DirectProjectile => DirectMounts != null;
    internal TowerWeapon Weapon => ProximityMine ? TowerWeapon.ProximityMine : AirDefense.Enabled ? TowerWeapon.AntiAir : !AttacksSoldiers ? TowerWeapon.None
        : ProjectileType >= 0 ? TowerWeapon.Projectile : TowerWeapon.DirectBeam;
}

public readonly record struct BuildingPlacement(int X, int Z, byte Faction, int Type, float GridSize = DeploymentLayout.CellSize)
{
    public ObstacleRectangle Footprint(RuntimeBuildingCatalog catalog) => new ObstacleRectangle(X, Z, catalog[Type].Width, catalog[Type].Depth) { GridSize = this.GridSize };
}
