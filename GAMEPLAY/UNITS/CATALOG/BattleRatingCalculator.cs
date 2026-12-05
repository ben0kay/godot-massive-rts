// Authoring-only estimate based on compiled weapon behavior and documented encounter assumptions.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

internal static class BattleRatingCalculator
{
    internal const double Exponent = .70;
    internal const int ReferenceRating = 100;

    internal readonly record struct Estimate(double Health, double Primary, double Secondary, double Extra,
        double Base, double Specialist, int Recommended)
    {
        internal string Summary => $"HP {Health:0.##}  ·  Primary {Primary:0.##} DPS  ·  Secondary {Secondary:0.##} DPS\n" +
            $"Effective {Primary + Secondary + Extra:0.##} DPS  ·  Additional damage {Extra:0.##} DPS\n" +
            $"Baseline {Base:N0}  ·  Specialist ×{Specialist:0.##}  ·  Recommended {Recommended:N0}";
    }

    internal static Estimate Calculate(UnitDefinition unit, double adjustment)
    {
        var catalog = ResourceLoader.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres",
            cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
        var roster = catalog.ReadRoster();
        if (!roster.All.Any(entry => entry.Id == unit.Id))
            throw new InvalidOperationException("Choose a unit registered in the default catalogue.");
        var definitions = roster.Ground.Select(definition => definition.Id == unit.Id ? unit : definition);
        var runtime = new RuntimeUnitCatalog(new UnitRoster(definitions, null), 1f, catalog.WeaponMagazinesEnabled, catalog.SustainedBeamsEnabled, catalog.BeamImpactSplashEnabled, catalog.SustainedBeamSecondEmittersEnabled);
        if (runtime.TryResolve(unit.Id, out byte id))
            return Ground(unit, runtime, id, adjustment);
        return Aircraft(unit, runtime, adjustment, catalog.WeaponMagazinesEnabled);
    }

    private static Estimate Ground(UnitDefinition unit, RuntimeUnitCatalog runtime, byte id, double adjustment)
    {
        ref readonly var stats = ref runtime[id];
        double primary = 0, secondary = 0, extra = 0, specialist = 1;
        double hit = stats.AgainstUnits(stats.Damage);
        double primaryInterval = stats.Magazine.AverageInterval(stats.Interval);
        if (stats.TargetsUnits)
        {
            var alternating = runtime.PrimaryRockets(id);
            if (stats.SustainedBeam.Enabled)
            {
                var beam = stats.SustainedBeam;
                primary = runtime.SustainedBeamsEnabled ? hit * (beam.SecondMuzzle.HasValue ? 2 : 1) * beam.Duration / (beam.Duration + beam.Charge + primaryInterval) : 0;
                extra += primary * Math.Min(.30, (beam.MaxHits - 1) * .08);
            }
            else if (stats.Ranged && !stats.PrismBeam.Enabled && alternating.Length > 0)
            {
                foreach (var mount in alternating)
                {
                    double shot = stats.AgainstUnits(mount.Damage) / primaryInterval / alternating.Length;
                    primary += shot;
                    extra += shot * Splash(runtime.Projectiles.Flight(mount.Projectile));
                }
            }
            else
            {
                double cycle = primaryInterval + (stats.PrismBeam.Enabled ? stats.PrismBeam.ChargeSeconds : 0);
                primary = hit / cycle;
                if (stats.PrismBeam.Enabled)
                    extra += primary * Math.Min(.30, (stats.PrismBeam.MaxHits - 1) * .08);
                else if (stats.Ranged)
                    extra += primary * Splash(runtime.Projectiles.Flight(stats.ProjectileType));
            }
            if (stats.BeamImpactSplash.Enabled)
            {
                var splash = stats.BeamImpactSplash;
                extra += primary * splash.DamageFraction * Math.Min(splash.MaxTargets, BurstCoverage(splash.Radius, splash.EdgeFraction));
            }
            if (stats.CleaveEnabled)
                extra += primary * stats.CleaveSecondaryFraction * Math.Min(stats.CleaveMaxAdditionalTargets,
                    Math.Clamp(Positive(unit.CleaveAngleDegrees, 100), 1, 180) / 180.0);
            if (stats.Shockwave.EveryAttacks > 0)
            {
                var shock = stats.Shockwave;
                double share = 1.0 / shock.EveryAttacks;
                double expected = stats.AgainstUnits(shock.Damage) * (1 + BurstCoverage(shock.Radius, shock.EdgeDamageFraction));
                // The shockwave replaces a normal attack, including its expected cleave.
                extra = extra * (1 - share) + (expected / stats.Interval - primary) * share;
            }
            if (stats.Trample.Enabled)
                extra += primary * Math.Min(.25, .03 * stats.Trample.MaxHits * stats.Trample.DamageMultiplier);
            if (stats.Conditional.FirstHitMultiplier > 1)
                extra += primary * (stats.Conditional.FirstHitMultiplier - 1) * .20;
            if (stats.Conditional.MeleeBonusTarget >= 0)
                extra += primary * (stats.Conditional.MeleeBonusMultiplier - 1) * .10;
        }
        else if (stats.TargetsStructures)
        {
            primary = stats.AgainstStructures(stats.Damage) / primaryInterval;
            specialist = .45;
        }

        if (id == RuntimeUnitCatalog.Dreadnaught)
            primary *= .35; // Prow contact is intermittent.
        if (runtime.RoofWeaponFor(id) is { } roof)
            secondary += .60 * MountDps(runtime, roof.Weapon);
        foreach (var mount in runtime.IndependentRockets(id))
            secondary += .65 * MountDps(runtime, mount);
        if (id == RuntimeUnitCatalog.Dreadnaught && unit.UseLegacyMiniguns)
            secondary += .65 * 4 * runtime.DreadnaughtGuns.Damage / runtime.DreadnaughtGuns.Interval;
        if (id == RuntimeUnitCatalog.Interceptor)
            secondary += .35 * 26 / 3.5; // Situational guided missile coverage.
        if (stats.Ranged) specialist *= 1 + Math.Clamp((stats.Reach - 25) / 150.0, 0, .20);
        if (stats.Trample.Enabled) specialist *= 1.08;
        if (stats.ShieldEmitter.Enabled) specialist *= 1.60;
        if (id == RuntimeUnitCatalog.RallyCommander) specialist *= 1.50;
        if (id == RuntimeUnitCatalog.Tank) specialist *= .82; // Slow approach and cannon alignment.
        if (id == RuntimeUnitCatalog.TankDestroyer) specialist *= .80; // Stop and align the narrow-traverse cannon.
        if (id == RuntimeUnitCatalog.LightTank) specialist *= .90; // Faster light chassis, still requires cannon alignment.
        if (id == RuntimeUnitCatalog.Breacher) specialist *= 1.15;
        return Finish(runtime, stats.Health, primary, secondary, extra, specialist, adjustment,
            id == RuntimeUnitCatalog.Worker ? 30 : 10);
    }

    private static double MountDps(RuntimeUnitCatalog runtime, MountedRocket weapon) =>
        weapon.Damage / weapon.Interval * (1 + Splash(runtime.Projectiles.Flight(weapon.Projectile)));

    private static Estimate Aircraft(UnitDefinition unit, RuntimeUnitCatalog runtime, double adjustment, bool magazinesEnabled)
    {
        double interval = Positive(unit.Interval, .9), damage = Positive(unit.Damage, 0);
        double primary = 0, extra = 0, specialist = 1;
        if (unit.CanBombGround && unit.BombProjectile != null)
        {
            // Three releases per pass, with a turn-away and an estimated return leg.
            primary = damage * 3 / (3 * interval + 2.4 + 2);
            extra = primary * Splash(runtime.Projectiles.Flight(runtime.Projectiles.Register(unit.BombProjectile)));
            specialist = 1.30;
        }
        else if (unit.CanTargetAircraft)
        {
            var magazine = WeaponMagazine.Compile(unit, magazinesEnabled);
            primary = damage * 4 / (4 * magazine.AverageInterval(interval) + .92);
            specialist = .70; // Only contributes against aircraft.
        }
        return Finish(runtime, Positive(unit.Health, 100), primary, 0, extra, specialist, adjustment, 10);
    }

    private static double Splash(ProjectileFlight flight) => BurstCoverage(flight.ExplosionRadius, flight.ExplosionEdgeFraction);

    private static double BurstCoverage(float radius, float edge) =>
        Math.Clamp(radius / 8.0, 0, .75) * (1 + 2 * Math.Clamp(edge, 0, 1)) / 3;

    private static Estimate Finish(RuntimeUnitCatalog runtime, double health, double primary, double secondary,
        double extra, double specialist, double adjustment, int floor)
    {
        ref readonly var reference = ref runtime[RuntimeUnitCatalog.Circle];
        double referenceDps = reference.AgainstUnits(reference.Damage) / reference.Interval;
        double relative = health / Positive(reference.Health, 50) * Math.Max(0, primary + secondary + extra) / Positive(referenceDps, 1);
        double baseline = Math.Max(floor, ReferenceRating * Math.Pow(relative, Exponent));
        double final = Math.Clamp(baseline * specialist * Positive(adjustment, 1), 0, UnitDefinition.MaxBattleRating);
        // Avoid advancing an exact multiple due solely to floating-point arithmetic.
        int increment = final < 500 ? 10 : final < 1000 ? 50 : 100;
        int rounded = (int)(Math.Ceiling(Math.Round(final / increment, 9)) * increment);
        return new Estimate(health, primary, secondary, extra, baseline, specialist, rounded);
    }

    private static double Positive(double value, double fallback) =>
        double.IsFinite(value) && value > 0 ? value : fallback;
}
