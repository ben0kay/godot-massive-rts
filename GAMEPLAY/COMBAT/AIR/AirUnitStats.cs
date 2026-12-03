// Compiles flight and weapon settings once per aircraft type.
using Godot;

namespace MassiveRts;

internal readonly record struct AirUnitStats(float Health, int BattleRating, float Speed, float TurnRate,
    float FireRangeSquared, float ShotInterval, float Damage, int DamageType, DamageResistances Resistances,
    bool CanTargetAircraft, bool CanBombGround, ProjectileDefinition BombProjectile, WeaponHitExtras WeaponExtras,
    TrailVisual Trail, SmokeVisual ExhaustSmoke, SmokeVisual CrashSmoke, WeaponMagazine Magazine)
{
    internal static AirUnitStats Compile(UnitDefinition unit, DamageRules damageRules, bool magazinesEnabled) => new(
        Mathf.Max(1f, unit.Health), Mathf.Clamp(unit.BattleRating, 0, UnitDefinition.MaxBattleRating),
        Mathf.Max(2f, unit.Speed), Mathf.DegToRad(Mathf.Max(1f, unit.TurnDegreesPerSecond)),
        unit.Reach * unit.Reach, Mathf.Max(0.001f, unit.Interval),
        DamageRules.ExplicitlyUnarmed(unit.DamageType) ? 0f : unit.Damage,
        damageRules.DamageType(unit.DamageType, unit.Id == "heavy_bomber" ? WeaponDamageType.Kinetic : WeaponDamageType.Energy),
        new DamageResistances(unit.DamageResistancePercent), unit.CanTargetAircraft, unit.CanBombGround,
        unit.CanBombGround ? unit.BombProjectile : null, unit.DamageExtras?.Compile() ?? default,
        unit.AircraftTrail?.Compile() ?? TrailVisual.Legacy, unit.AircraftExhaustSmoke?.Compile() ?? SmokeVisual.Legacy,
        unit.AircraftCrashSmoke?.Compile() ?? SmokeVisual.Legacy,
        WeaponMagazine.Compile(unit, magazinesEnabled && unit.CanTargetAircraft && !(unit.CanBombGround && unit.BombProjectile != null)));
}
