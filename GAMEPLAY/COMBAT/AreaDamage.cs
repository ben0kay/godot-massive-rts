// Shared XZ area attacks using the existing faction grid and authoritative damage path.
using System;
using Godot;

namespace MassiveRts;

// Shared compiled settings for optional beam impact splash. Authoring is independent
// of beam width, penetration, visual flare and the ordinary projectile blast.
public readonly record struct BeamImpactSplashStats(float Radius, float DamageFraction, float EdgeFraction, int MaxTargets)
{
    internal bool Enabled => Radius > 0f && DamageFraction > 0f && MaxTargets > 0;
    internal static BeamImpactSplashStats Compile(UnitDefinition unit, bool enabled) =>
        enabled && unit.BeamImpactSplashEnabled
            ? new(SmokeStyle.Limit(unit.BeamImpactSplashRadius, 0f, 12f),
                SmokeStyle.Limit(unit.BeamImpactSplashDamagePercent, 0f, 100f) / 100f,
                SmokeStyle.Limit(unit.BeamImpactSplashEdgePercent, 0f, 100f) / 100f,
                Mathf.Clamp(unit.BeamImpactSplashMaxTargets, 0, 16))
            : default;
}

public static class AreaDamage
{
    // One bounded radial query at the first physical beam impact per damage
    // sample/discharge. All direct recipients are excluded, including piercing hits.
    // Distances use XZ center and distance to the body's vertical interval, so a
    // high beam does not scorch soldiers far below it. No blast on a free-air miss.
    internal static void BeamImpact(UnitState units, SpatialGrid grid, int attacker, in UnitStats type,
        Vector3 impact, Vector3 sightOrigin, ReadOnlySpan<int> directVictims, float seconds,
        float movementPadding, ObstacleField cover)
    {
        var splash = type.BeamImpactSplash;
        if (!splash.Enabled || grid == null || seconds <= 0f || !units.IsCombatant(attacker)) return;
        byte faction = units.Faction[attacker];
        float radiusSquared = splash.Radius * splash.Radius;
        Span<int> victims = stackalloc int[splash.MaxTargets];
        Span<float> distances = stackalloc float[splash.MaxTargets];
        int count = 0;
        var candidates = grid.GetCandidates(impact, splash.Radius + movementPadding, faction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (!units.IsCombatant(id) || units.IsAirborne(id) || units.Faction[id] == faction ||
                directVictims.Contains(id)) continue;
            Vector3 ground = units.Position[id];
            float height = units.Catalog[units.Type[id]].Height;
            Vector3 nearest = ground;
            nearest.Y = Mathf.Clamp(impact.Y, ground.Y, ground.Y + height);
            float distance = impact.DistanceSquaredTo(nearest);
            if (distance > radiusSquared) continue;
            int insert = count;
            while (insert > 0 && (distance < distances[insert - 1] ||
                distance == distances[insert - 1] && id < victims[insert - 1])) insert--;
            if (insert == splash.MaxTargets) continue;
            // Check cover, terrain and trenches to the nearby victim before
            // admission. Sight starts just on the incident side of the hit.
            Vector3 aim = ground + Vector3.Up * (height * .5f);
            if (cover?.BlocksSight(sightOrigin, aim) == true ||
                units.Trenches?.BlocksFire(sightOrigin, aim) == true ||
                PiercingBeam.ClipTerrain(units.Grounding?.Field, sightOrigin, aim - sightOrigin, 1f) < .9999f)
                continue;
            count = Mathf.Min(count + 1, splash.MaxTargets);
            for (int index = count - 1; index > insert; index--)
            {
                victims[index] = victims[index - 1];
                distances[index] = distances[index - 1];
            }
            victims[insert] = id;
            distances[insert] = distance;
        }
        float basis = type.AgainstUnits(seconds * splash.DamageFraction) * units.DamageMultiplier(attacker);
        for (int i = 0; i < count; i++)
        {
            int victim = victims[i];
            float falloff = Mathf.Lerp(1f, splash.EdgeFraction, Mathf.Sqrt(distances[i]) / splash.Radius);
            float amount = type.Damage * basis * falloff * ElevationCombat.AgainstUnit(units, attacker, victim);
            if (amount > 0f)
                // Splash is heat damage only, not another application of the
                // primary hit's status, knockback or secondary damage payload.
                units.WeaponHit(victim, amount, type.UnitDamageType, default,
                    direction: ObstacleField.Xz(units.Position[victim] - impact), attacker: attacker);
        }
    }

    public static void Cleave(UnitState units, SpatialGrid grid, int attacker, int primary,
        in UnitStats type, Vector2 direction, float separationGap, float tolerance, float movementPadding, ObstacleField obstacles = null)
    {
        Vector3 origin = units.Position[attacker];
        var extras = units.Catalog.WeaponExtras(units.Type[attacker]);
        float multiplier = units.DamageMultiplier(attacker);
        float primaryElevation = ElevationCombat.AgainstUnit(units, attacker, primary);
        units.WeaponHit(primary, type.AgainstUnits(type.Damage) * multiplier * primaryElevation,
            type.UnitDamageType, extras, extras.Secondary > 0f ? type.AgainstUnits(1f) * multiplier * primaryElevation : 1f, melee: true, attacker: attacker);
        int limit = type.CleaveMaxAdditionalTargets;
        if (direction == Vector2.Zero || type.CleaveSecondaryFraction <= 0f || limit == 0) return;

        int sourceFaction = units.Faction[attacker];
        float queryRadius = CombatSystem.MeleeContact(type.MeleeAttackRadius, units.MaxFootprint, separationGap) + tolerance + movementPadding;
        Span<int> victims = stackalloc int[limit];
        Span<float> distances = stackalloc float[limit];
        int count = 0;

        var candidates = grid.GetCandidates(origin, queryRadius, sourceFaction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (id == primary || units.Health[id] <= 0f) continue;
            Vector3 offset = units.Position[id] - origin;
            float distance = offset.LengthSquared();
            float reach = CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[id]].Footprint, separationGap) + tolerance;
            if (distance > reach * reach) continue;
            float planarDistance = offset.X * offset.X + offset.Z * offset.Z;
            float forward = direction.X * offset.X + direction.Y * offset.Z;
            if (forward < 0f || forward * forward < planarDistance * type.CleaveCosineSquared) continue;

            int insert = count;
            while (insert > 0 && (distance < distances[insert - 1] ||
                (distance == distances[insert - 1] && id < victims[insert - 1])))
                insert--;
            if (insert == limit || obstacles?.BlocksSight(origin, units.Position[id]) == true) continue;
            count = Mathf.Min(count + 1, limit);
            for (int index = count - 1; index > insert; index--)
            {
                victims[index] = victims[index - 1];
                distances[index] = distances[index - 1];
            }
            victims[insert] = id;
            distances[insert] = distance;
        }

        float secondaryDamage = type.Damage * type.CleaveSecondaryFraction * units.DamageMultiplier(attacker);
        for (int index = 0; index < count; index++)
        {
            int victim = victims[index];
            float elevation = ElevationCombat.AgainstUnit(units, attacker, victim);
            float damage = type.AgainstUnits(secondaryDamage) * elevation;
            units.WeaponHit(victim, damage, type.UnitDamageType, extras,
                extras.Secondary > 0f ? type.AgainstUnits(type.CleaveSecondaryFraction) * units.DamageMultiplier(attacker) * elevation : 1f, melee: true, attacker: attacker);
        }
    }

    // Reusable impact circle. Caller supplies maximum displacement since the grid rebuild.
    internal static int Radial(UnitState units, SpatialGrid grid, int sourceFaction, Vector3 impact,
        float radius, float damage, float edgeDamageFraction, float movementPadding, ObstacleField cover = null, int damageType = 0, bool melee = false,
        Vector3? protectedDomeCenter = null, float protectedDomeRadius = 0f,
        bool heavyProjectile = false, Vector3 trajectory = default, int directVictim = -1, int attacker = -1, WeaponHitExtras extras = default, StructureHealth source = null, bool skipTierOneWreck = false,
        System.Action<Vector3, float> damageNumbers = null)
    {
        if (!float.IsFinite(radius) || radius <= 0f || (damage <= 0f && !extras.HasContactPayload)) return 0;
        int kills = 0;
        // Explicit projectile opt-in; other radial effects (including melee) are silent.
        if (melee) damageNumbers = null;
        var feedback = heavyProjectile ? units.HitFeedback?.HeavyImpact : null;
        Vector2 flatImpact = heavyProjectile ? ProjectileSystem.FlatDeathImpulse(trajectory) : Vector2.Zero;
        float edge = Mathf.Clamp(edgeDamageFraction, 0f, 1f);
        float radiusSquared = radius * radius;
        // An explosive shell can hit a large unit's footprint with its center outside the blast.
        float queryRadius = directVictim >= 0
            ? Mathf.Max(radius, ObstacleField.Xz(units.Position[directVictim] - impact).Length())
            : radius;
        var candidates = grid.GetCandidates(impact, queryRadius + movementPadding, sourceFaction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            float before = units.Health[id];
            if (before <= 0f) continue;
            if (protectedDomeCenter is { } center)
            {
                Vector3 target = units.Position[id] + Vector3.Up * (units.Catalog[units.Type[id]].Height * 0.5f) - center;
                target.Y /= StructureShieldDomes.HeightRatio;
                if (target.LengthSquared() <= protectedDomeRadius * protectedDomeRadius) continue;
            }
            Vector3 offset = units.Position[id] - impact;
            float distanceSquared = offset.X * offset.X + offset.Z * offset.Z;
            bool direct = id == directVictim;
            if ((!direct && distanceSquared > radiusSquared) || cover?.BlocksSight(impact, units.Position[id]) == true) continue;
            float fraction = Mathf.Min(1f, Mathf.Sqrt(distanceSquared) / radius);
            float scale = Mathf.Lerp(1f, edge, fraction);
            float amount = damage * scale;
            if (!heavyProjectile)
                units.WeaponHit(id, amount, damageType, extras, scale, melee, direction: ObstacleField.Xz(offset), attacker: attacker, source: source, skipTierOneWreck: skipTierOneWreck);
            else
            {
                Vector2 away = ObstacleField.Xz(offset);
                Vector2 direction = direct ? flatImpact : away;
                if (direction.LengthSquared() < .000001f) direction = direct ? away : flatImpact;
                Vector2 impulse = direct ? flatImpact : direction.Normalized() *
                    Mathf.Lerp(.18f, .60f, flatImpact.Length()) * Mathf.Lerp(1f, .35f, fraction);
                units.WeaponHit(id, amount, damageType, extras, scale, melee, direction,
                    direct ? 1f : (feedback?.SplashStrength ?? 0f) * (1f - fraction), attacker, impulse, source, skipTierOneWreck);
            }
            float after = units.Health[id];
            if (damageNumbers != null && after < before &&
                (units.Faction[id] == Factions.Blue || !units.InDenseForest(units.Position[id])))
                damageNumbers(units.Position[id] + Vector3.Up * units.Catalog[units.Type[id]].Height, before - after);
            if (after <= 0f) kills++;
        }
        return kills;
    }
}
