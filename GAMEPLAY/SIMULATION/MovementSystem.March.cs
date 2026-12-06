// Advances one fixed direct march leg using the normal sweep and melee recovery.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public static partial class MovementSystem
{
    // =========================================================
    private static bool TryMarchStep(UnitState units, int id, int unitType, ref MovementExperiments.MarchLeg leg,
        MovementExperiments march, int tick, float dt, float separationGap, float contactPadding,
        float maxTravelStep, ObstacleField field, MovementExperiments clearance, MeleeSteering melee, SpatialGrid grid,
        BarricadeField barricades, WreckField wrecks, ForestCrushing forestCrushing, byte[] voluntaryMovement,
        Vector2 turnStep, bool neutralSurface, bool flatGround, Dictionary<Vector2I, MovementSurface> surfaces,
        Dictionary<Vector2I, Vector2[]> gradients, DeepMovementCapture.MoveSample measured)
    {
        measured.Mark(DeepMovementCapture.Phase.CruiseGuard);
        int target = leg.Target;
        ref readonly var type = ref units.Catalog[unitType];
        if (units.Target[id] != target || !units.IsCombatant(target) || units.IsAirborne(target) ||
            units.MoveSpeed[id] != type.Speed || units.Type[target] == RuntimeUnitCatalog.Dreadnaught)
            return false;

        Vector3 position = units.Position[id];
        Vector2 from = ObstacleField.Xz(position);
        float step = type.Speed * dt;
        if (!OutsideMarchContact(units, target, from, type, separationGap, contactPadding) ||
            !march.CanDetectGroundTarget(units, position, target))
            return false;
        // Like ordinary integration, terrain speed is determined at the actual start of this step.
        if (!neutralSurface && units.TravelSpeed(id, type, surfaces) != type.Speed)
        {
            march.RecordMarchSurfaceExit();
            return false;
        }

        measured.Route(RouteOutcome.Direct);
        measured.Request();
        Vector2 heading = leg.Heading;
        Vector3 direction = new(heading.X, 0f, heading.Y);
        measured.Mark(DeepMovementCapture.Phase.Sidestep);
        if (melee != null)
        {
            using var scope = DeepMovementCapture.Current?.Attribute(DeepMovementCapture.Caller.Melee) ?? default;
            direction = melee.Steer(units, grid, field, id, direction, type.Footprint, step, maxTravelStep);
        }
        bool recovery = direction.X != heading.X || direction.Z != heading.Y ||
            melee?.IsStalledOrSidestepping(id) == true;
        if (direction == Vector3.Zero)
        {
            units.MoveSpeed[id] = 0f;
            leg = default;
            march.RecordMarchStep(clipped: false, recovery: true);
            return true;
        }

        measured.Mark(DeepMovementCapture.Phase.Slope);
        Vector2 horizontal = ObstacleField.Xz(direction);
        float slope = flatGround ? 1f : units.SlopeSpeedFactor(id, type, horizontal, gradients);
        float travel = step * slope;
        Vector2 desired = from + horizontal * travel;
        measured.Mark(DeepMovementCapture.Phase.Clip);
        Vector2 safe = field == null ? desired : field.ClipMove(from, desired, type.Footprint, clearance,
            (byte)unitType, MovementExperiments.Consumer.March);
        bool clipped = safe != desired;
        if (clipped)
        {
            measured.Clip(safe == from);
            travel = from.DistanceTo(safe);
            units.MoveSpeed[id] = travel / (dt * slope);
        }

        measured.Mark(DeepMovementCapture.Phase.Apply);
        if (voluntaryMovement != null && travel > 0.00001f && travel >= step * slope * 0.5f)
            voluntaryMovement[id] = 1;
        if (units.CircleUsesFacing && travel > 0.00001f)
            SoldierFacing.Turn(units, id, ObstacleField.Xz(direction), turnStep);
        Vector2 next = ApplyMovementEffects(units, id, type, from, safe, dt, barricades, wrecks, forestCrushing, measured);
        measured.Mark(DeepMovementCapture.Phase.Apply);
        if (next != from) measured.Moved();
        units.Position[id] = new Vector3(next.X, position.Y, next.Y);
        if (!flatGround || position.Y != 0f) units.Grounding?.MarkMoved(id);
        units.Dirty[id] = true;
        bool slowedByBarricade = next != safe;
        leg = clipped || recovery || slowedByBarricade ? default : leg with { LastTick = tick };
        march.RecordMarchStep(clipped, recovery, slowedByBarricade);
        return true;
    }

    // Apply independent movement effects in the same order for both execution paths.
    private static Vector2 ApplyMovementEffects(UnitState units, int id, in UnitStats type, Vector2 from,
        Vector2 to, float dt, BarricadeField barricades, WreckField wrecks, ForestCrushing forestCrushing,
        DeepMovementCapture.MoveSample measured)
    {
        measured.Mark(DeepMovementCapture.Phase.Barricades);
        if (barricades != null) to = barricades.Traverse(units.Faction[id], type.SizeTier, type.Footprint, from, to, dt);
        measured.Mark(DeepMovementCapture.Phase.Wrecks);
        wrecks?.CrushAlong(from, to, type);
        measured.Mark(DeepMovementCapture.Phase.Forest);
        forestCrushing?.Contact(from, to, type, dt);
        return to;
    }

    private static float MarchContactPadding(float speed, float dt, float rampRate, float maxTravelStep, float separationPush)
    {
        // Leave room for normal braking, one relative travel step and normal separation on both units.
        float braking = rampRate > 0f ? speed * 0.5f / rampRate : 0f;
        return Mathf.Max(CruiseContactBuffer, braking + speed * dt * 1.10f + maxTravelStep + 2f * separationPush +
            CombatSystem.MeleeContactTolerance);
    }

    private static bool OutsideMarchContact(UnitState units, int target, Vector2 from, in UnitStats type,
        float separationGap, float padding)
    {
        float reach = CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[target]].Footprint,
            separationGap) + padding;
        return from.DistanceSquaredTo(ObstacleField.Xz(units.Position[target])) > reach * reach;
    }
}
