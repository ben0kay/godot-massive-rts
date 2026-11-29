// Shared XZ area attacks using the existing faction grid and authoritative damage path.
using System;
using Godot;

namespace MassiveRts;

public static class AreaDamage
{
    public static void Cleave(UnitState units, SpatialGrid grid, int attacker, int primary,
        in UnitStats type, Vector2 direction, float separationGap, float tolerance, float movementPadding, ObstacleField obstacles = null)
    {
        Vector3 origin = units.Position[attacker];
        units.Damage(primary, type.AgainstUnits(type.Damage) * units.DamageMultiplier(attacker) * ElevationCombat.AgainstUnit(units, attacker, primary), type.UnitDamageType, melee: true, attacker: attacker);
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
            float damage = type.AgainstUnits(secondaryDamage) * ElevationCombat.AgainstUnit(units, attacker, victim);
            units.Damage(victim, damage, type.UnitDamageType, melee: true, attacker: attacker);
        }
    }

    // Reusable impact circle. Caller supplies maximum displacement since the grid rebuild.
    public static int Radial(UnitState units, SpatialGrid grid, int sourceFaction, Vector3 impact,
        float radius, float damage, float edgeDamageFraction, float movementPadding, ObstacleField cover = null, int damageType = 0, bool melee = false,
        Vector3? protectedDomeCenter = null, float protectedDomeRadius = 0f,
        bool heavyProjectile = false, Vector3 trajectory = default, int directVictim = -1, int attacker = -1)
    {
        if (!float.IsFinite(radius) || radius <= 0f || damage <= 0f) return 0;
        int kills = 0;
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
            if (units.Health[id] <= 0f) continue;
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
            float amount = damage * Mathf.Lerp(1f, edge, fraction);
            if (!heavyProjectile)
                units.Damage(id, amount, damageType, melee, attacker: attacker);
            else
            {
                Vector2 away = ObstacleField.Xz(offset);
                Vector2 direction = direct ? flatImpact : away;
                if (direction.LengthSquared() < .000001f) direction = direct ? away : flatImpact;
                Vector2 impulse = direct ? flatImpact : direction.Normalized() *
                    Mathf.Lerp(.18f, .60f, flatImpact.Length()) * Mathf.Lerp(1f, .35f, fraction);
                units.Damage(id, amount, damageType, melee, direction,
                    direct ? 1f : (feedback?.SplashStrength ?? 0f) * (1f - fraction), attacker, impulse);
            }
            if (units.Health[id] <= 0f) kills++;
        }
        return kills;
    }
}
