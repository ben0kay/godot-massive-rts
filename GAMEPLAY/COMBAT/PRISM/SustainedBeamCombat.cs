// Optional mobile sustained primary beam. Uses existing range, damage, cooldown,
// spatial index, line-of-sight and beam intersection rules; visuals are independent.
using System;
using Godot;

namespace MassiveRts;

public readonly record struct SustainedBeamStats(bool Enabled, float Duration, float Charge,
    float DamageTick, float Radius, int MaxHits, bool TrackTarget, bool FireWhileMoving,
    Vector3 Muzzle, SustainedBeamVisual Visual, Vector3? SecondMuzzle, float AimSpread)
{
    internal static SustainedBeamStats Compile(UnitDefinition d, float size, bool secondEmittersEnabled)
    {
        if (!d.SustainedBeamEnabled) return default;
        if (d.Style != AttackStyle.Ranged || d.PrismBeamEnabled || (d.AllowedTargets & TargetCategory.Units) == 0 ||
            d.Shape == UnitShape.Dreadnaught || d.RocketMounts?.Count > 0)
            throw new ArgumentException($"Unit {d.Id}: sustained beams require a ranged unit-target primary without Prism or projectile mounts.");
        Vector3 muzzle = d.SustainedBeamMuzzleOffset;
        if (!float.IsFinite(muzzle.X) || !float.IsFinite(muzzle.Y) || !float.IsFinite(muzzle.Z))
            throw new ArgumentException($"Unit {d.Id}: invalid sustained beam muzzle offset.");
        Vector3? secondMuzzle = null;
        if (secondEmittersEnabled && d.SustainedBeamSecondEmitterEnabled)
        {
            Vector3 offset = d.SustainedBeamSecondMuzzleOffset;
            if (!offset.IsFinite() || offset == muzzle || !float.IsFinite(d.SustainedBeamAimSpread))
                throw new ArgumentException($"Unit {d.Id}: the second sustained beam needs a distinct finite muzzle and finite aim spread.");
            secondMuzzle = offset * size;
        }
        return new(true, SmokeStyle.Limit(d.SustainedBeamDuration, .05f, 30f),
            SmokeStyle.Limit(d.SustainedBeamChargeSeconds, 0f, 30f),
            SmokeStyle.Limit(d.SustainedBeamDamageTick, .05f, 1f),
            SmokeStyle.Limit(d.SustainedBeamRadius, .01f, 2f),
            d.SustainedBeamPiercing ? Mathf.Clamp(d.SustainedBeamMaxHits, 1, PrismBeamStats.MaxHitCapacity) : 1,
            d.SustainedBeamTrackTarget, d.SustainedBeamFireWhileMoving, muzzle * size,
            d.SustainedBeamStyle?.Compile() ?? SustainedBeamVisual.Legacy, secondMuzzle,
            secondMuzzle.HasValue ? Mathf.Clamp(d.SustainedBeamAimSpread, 0f, 1f) : 0f);
    }
}

internal struct SustainedBeamState
{
    internal int Target;
    internal float Charged, Remaining, Pending;
    internal bool Sampled;
    internal Vector2 IgnitionHeading;
    internal SustainedBeamRayState Primary;
}

internal struct SustainedBeamRayState
{
    internal Vector3 Direction;
    internal float ClipFraction;
    internal bool Impact;
}

internal static class SustainedBeamCombat
{
    private readonly record struct Hit(int Id, float Distance);

    // =========================================================
    // Planning and firing use the same elevated, authored muzzle and cover policy.
    internal static bool HasClearAimFrom(UnitState units, Vector3 from, int target, in UnitStats type, ObstacleField cover)
    {
        Vector3 aim = Aim(units, target);
        Vector2 heading = ObstacleField.Xz(aim - from).Normalized();
        if (heading == Vector2.Zero) return false;
        var beam = type.SustainedBeam;
        Vector3 spread = AimSpread(units, target, heading, beam.AimSpread);
        return ClearRay(units, cover, TurretAiming.Mount(from, heading, type, beam.Muzzle), aim - spread) ||
            (beam.SecondMuzzle is Vector3 second &&
                ClearRay(units, cover, TurretAiming.Mount(from, heading, type, second), aim + spread));
    }

    private static Vector3 AimSpread(UnitState units, int target, Vector2 heading, float spread) =>
        spread == 0f ? Vector3.Zero :
            new Vector3(-heading.Y, 0f, heading.X) * (units.Catalog[units.Type[target]].Footprint * spread);

    private static bool ClearRay(UnitState units, ObstacleField cover, Vector3 muzzle, Vector3 aim)
    {
        Vector3 delta = aim - muzzle;
        return units.Trenches?.BlocksFire(muzzle, aim) != true && Clip(units, cover, muzzle, delta) >= .9999f;
    }

    private static Vector3 Aim(UnitState units, int target) =>
        units.Position[target] + Vector3.Up * (units.Catalog[units.Type[target]].Height * .5f);

    private static float Clip(UnitState units, ObstacleField cover, Vector3 from, Vector3 delta)
    {
        float end = cover != null && cover.FirstHit(ObstacleField.Xz(from), ObstacleField.Xz(from + delta), 0f, out float hit)
            ? hit : 1f;
        return PiercingBeam.ClipTerrain(units.Grounding?.Field, from, delta, end);
    }

    internal static bool Step(UnitState units, SpatialGrid grid, ProjectileSystem effects, ObstacleField cover,
        int id, in UnitStats type, float dt, float padding, float fireRate, bool interrupted)
    {
        ref var state = ref units.BeamState(id);
        var beam = type.SustainedBeam;
        int target = units.Target[id];
        if (!units.Catalog.SustainedBeamsEnabled || interrupted || !type.TargetsUnits ||
            units.IsAirborne(id) || units.InDenseForest(units.Position[id]) ||
            (!beam.FireWhileMoving && units.MoveSpeed[id] > .01f) ||
            (uint)target >= (uint)units.Count || !units.IsCombatant(target) || units.IsAirborne(target) ||
            units.Faction[target] == units.Faction[id] || !units.CanDetectGroundTarget(units.Position[id], target))
            return Stop(units, id, type, fireRate, ref state);

        Vector3 origin = units.Position[id], aim = Aim(units, target);
        Vector2 offset = ObstacleField.Xz(units.Position[target] - origin);
        float reach = units.RangedReach(id, type);
        float distance = offset.Length();
        if (distance <= .001f || distance < type.MinimumFireRange || distance > reach ||
            (state.Remaining > 0f && !beam.TrackTarget && state.Target != target))
            return Stop(units, id, type, fireRate, ref state);

        if (state.Remaining <= 0f && units.Cooldown[id] > 0f)
        {
            state = default;
            return false;
        }

        // A fixed-direction beam retains the direction it had at ignition.
        bool hasSecond = beam.SecondMuzzle.HasValue;
        Vector2 targetHeading = offset / distance;
        Vector2 heading = targetHeading;
        if (state.Remaining > 0f && !beam.TrackTarget)
            heading = hasSecond ? state.IgnitionHeading : ObstacleField.Xz(state.Primary.Direction).Normalized();
        Vector2 oldFacing = units.Facing[id];
        bool aligned = SoldierFacing.Aim(units, id, heading, dt, .9998f);
        bool changed = oldFacing != units.Facing[id];
        if (!aligned && (state.Remaining <= 0f || !beam.TrackTarget))
        {
            if (state.Remaining > 0f) return Stop(units, id, type, fireRate, ref state) || changed;
            state = default;
            return changed;
        }

        Vector3 spread = AimSpread(units, target, targetHeading, beam.AimSpread);
        Vector3 muzzle = TurretAiming.Mount(units, id, beam.Muzzle);
        Vector3 primaryAim = aim - spread;
        Vector3 direction = (primaryAim - muzzle).Normalized();
        Vector3 secondMuzzle = hasSecond ? TurretAiming.Mount(units, id, beam.SecondMuzzle.GetValueOrDefault()) : default;
        Vector3 secondAim = aim + spread;
        Vector3 secondDirection = hasSecond ? (secondAim - secondMuzzle).Normalized() : default;
        if (state.Remaining <= 0f)
        {
            if (state.Charged > 0f && state.Target != target) state = default;
            if (!HasClearAimFrom(units, origin, target, type, cover))
            {
                state = default;
                return changed;
            }
            state.Target = target;
            if (state.Charged + .00001f < beam.Charge)
            {
                state.Charged = Mathf.Min(beam.Charge, state.Charged + dt);
                return changed;
            }
            state.Remaining = beam.Duration;
            state.Primary = new SustainedBeamRayState { Direction = direction, ClipFraction = 1f };
            if (hasSecond)
            {
                state.IgnitionHeading = heading;
                units.SecondBeamRay(id) = new SustainedBeamRayState { Direction = secondDirection, ClipFraction = 1f };
            }
            units.RevealFromTrench(id);
            units.HitFeedback?.OnAttack(units, id);
        }

        if (!beam.TrackTarget)
        {
            direction = state.Primary.Direction;
            if (hasSecond) secondDirection = units.SecondBeamRay(id).Direction;
        }
        else
        {
            state.Target = target;
            // Keep the active beam alive during a bounded hull turn. The ray
            // follows actual facing while catching up, not an instant aim snap.
            if (!aligned && units.Facing[id] != Vector2.Zero)
            {
                Vector2 facing = units.Facing[id].Normalized();
                direction = FollowFacing(primaryAim - muzzle, facing);
                if (hasSecond) secondDirection = FollowFacing(secondAim - secondMuzzle, facing);
            }
        }
        bool primaryClear = TrySegment(units, origin, muzzle, primaryAim, direction, reach, out Vector3 segment);
        Vector3 secondSegment = default;
        bool secondClear = hasSecond && TrySegment(units, origin, secondMuzzle, secondAim, secondDirection, reach, out secondSegment);
        if (!primaryClear && !secondClear)
            return Stop(units, id, type, fireRate, ref state) || changed;
        float seconds = Mathf.Min(dt, state.Remaining);
        state.Remaining = Mathf.Max(0f, state.Remaining - seconds);
        state.Pending += seconds;

        // First sample, bounded interval samples and the final fractional sample.
        // No repeated segment search on intervening ticks. Interruption discards
        // only the pending subinterval; damage is never applied after cancellation.
        bool finished = state.Remaining <= .00001f;
        bool sample = !state.Sampled || state.Pending + .00001f >= beam.DamageTick || finished;
        if (primaryClear)
            FireRay(units, grid, effects, cover, id, type, muzzle, segment, padding, state.Pending, sample, ref state.Primary);
        if (secondClear)
            FireRay(units, grid, effects, cover, id, type, secondMuzzle, secondSegment, padding, state.Pending, sample,
                ref units.SecondBeamRay(id));
        if (sample)
        {
            state.Sampled = true;
            state.Pending = 0f;
        }
        if (finished)
        {
            state = default;
            units.SetPrimaryCooldown(id, type, fireRate);
        }
        return true;
    }

    private static Vector3 FollowFacing(Vector3 toAim, Vector2 facing)
    {
        float horizontalAim = ObstacleField.Xz(toAim).Length();
        return new Vector3(facing.X * horizontalAim, toAim.Y, facing.Y * horizontalAim).Normalized();
    }

    private static bool TrySegment(UnitState units, Vector3 origin, Vector3 muzzle, Vector3 aim,
        Vector3 direction, float reach, out Vector3 segment)
    {
        segment = default;
        Vector2 flat = ObstacleField.Xz(direction);
        float horizontal = flat.Length();
        if (horizontal <= .0001f || units.Trenches?.BlocksFire(muzzle, aim) == true)
            return false;
        float length = Mathf.Max(0f, reach - ObstacleField.Xz(muzzle - origin).Dot(flat / horizontal));
        segment = direction * (length / horizontal);
        return true;
    }

    private static void FireRay(UnitState units, SpatialGrid grid, ProjectileSystem effects, ObstacleField cover,
        int id, in UnitStats type, Vector3 muzzle, Vector3 segment, float padding, float seconds, bool sample,
        ref SustainedBeamRayState ray)
    {
        if (sample)
            ray.ClipFraction = Strike(units, grid, cover, id, type, muzzle, segment, padding, seconds, out ray.Impact);
        effects?.EmitSustainedBeam(muzzle, muzzle + segment * ray.ClipFraction, units.Faction[id],
            type.SustainedBeam.Visual, ray.Impact && units.EffectLod?.AllowsEmission(units.Type[id], UnitCosmeticEffect.SustainedBeamImpact) != false);
    }

    private static bool Stop(UnitState units, int id, in UnitStats type, float fireRate, ref SustainedBeamState state)
    {
        bool fired = state.Remaining > 0f;
        if (fired) units.SetPrimaryCooldown(id, type, fireRate);
        state = default;
        return fired;
    }

    // =========================================================
    // Shared beam intersection. Keep nearest hits in a bounded stack buffer;
    // the non-piercing beam stops at the first hostile body.
    private static float Strike(UnitState units, SpatialGrid grid, ObstacleField cover, int shooter,
        in UnitStats type, Vector3 from, Vector3 segment, float padding, float seconds, out bool impact)
    {
        float end = Clip(units, cover, from, segment);
        impact = end < .9999f;
        Vector3 clipped = segment * end;
        Vector2 flat = ObstacleField.Xz(clipped);
        float reach = flat.Length();
        if (reach <= .001f || grid == null) return end;
        Vector2 along = flat / reach;
        float slope = clipped.Y / reach;
        var beam = type.SustainedBeam;
        byte faction = units.Faction[shooter];
        var candidates = grid.GetSegmentCandidates(from, clipped, units.MaxFootprint + beam.Radius + padding, faction);
        Span<Hit> hits = stackalloc Hit[beam.MaxHits];
        int count = 0;
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (!units.IsCombatant(id) || units.IsAirborne(id) || units.Faction[id] == faction) continue;
            ref readonly var defender = ref units.Catalog[units.Type[id]];
            if (!PiercingBeam.Intersect(units.Position[id] - from, along, reach, slope, defender.Footprint,
                defender.Height, beam.Radius, out float distance)) continue;
            int index = count;
            if (index == hits.Length)
            {
                Hit last = hits[index - 1];
                if (distance > last.Distance || distance == last.Distance && id >= last.Id) continue;
                index--;
            }
            else count++;
            while (index > 0)
            {
                Hit previous = hits[index - 1];
                if (previous.Distance < distance || previous.Distance == distance && previous.Id < id) break;
                hits[index--] = previous;
            }
            hits[index] = new Hit(id, distance);
        }
        float boost = units.DamageMultiplier(shooter);
        var extras = units.Catalog.WeaponExtras(units.Type[shooter]);
        for (int i = 0; i < count; i++)
        {
            int victim = hits[i].Id;
            float scale = type.AgainstUnits(seconds) * boost * ElevationCombat.AgainstUnit(units, shooter, victim);
            units.WeaponHit(victim, type.Damage * scale, type.UnitDamageType, extras, scale,
                direction: along, attacker: shooter);
        }
        if (type.BeamImpactSplash.Enabled && (count > 0 || impact))
        {
            // First contact, not one blast per pierced body. Copy IDs only
            // for opted-in beams; the retained direct-hit buffer is bounded.
            Span<int> excluded = stackalloc int[count];
            for (int i = 0; i < count; i++) excluded[i] = hits[i].Id;
            float fraction = count > 0 ? Mathf.Clamp(hits[0].Distance / reach, 0f, 1f) : 1f;
            Vector3 point = from + clipped * fraction;
            Vector3 sightOrigin = point - clipped.Normalized() * Mathf.Min(.025f, clipped.Length() * fraction);
            AreaDamage.BeamImpact(units, grid, shooter, type, point, sightOrigin, excluded, seconds, padding, cover);
        }
        if (count > 0 && beam.MaxHits == 1)
        {
            impact = true;
            return end * Mathf.Clamp(hits[0].Distance / reach, 0f, 1f);
        }
        return end;
    }
}
