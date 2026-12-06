// Advances one fixed direct march leg using the normal sweep and melee recovery.
using Godot;

namespace MassiveRts;

public static partial class MovementSystem
{
    // =========================================================
    private static bool TryMarchStep(UnitState units, int id, int unitType, ref MovementExperiments.MarchLeg leg,
        MovementExperiments march, int tick, float dt, float separationGap, float contactPadding,
        float maxTravelStep, ObstacleField field, MovementExperiments clearance, MeleeSteering melee, SpatialGrid grid,
        WreckField wrecks, byte[] voluntaryMovement, Vector2 turnStep, DeepMovementCapture.MoveSample measured)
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
        if (!OutsideMarchContact(units, target, from, type, separationGap, contactPadding))
            return false;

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

        Vector2 desired = from + ObstacleField.Xz(direction) * step;
        measured.Mark(DeepMovementCapture.Phase.Clip);
        Vector2 safe = field == null ? desired : field.ClipMove(from, desired, type.Footprint, clearance,
            (byte)unitType, MovementExperiments.Consumer.March);
        bool clipped = safe != desired;
        float travel = step;
        if (clipped)
        {
            measured.Clip(safe == from);
            travel = from.DistanceTo(safe);
            units.MoveSpeed[id] = travel / dt;
        }

        measured.Mark(DeepMovementCapture.Phase.Apply);
        if (voluntaryMovement != null && travel > 0.00001f && travel >= step * 0.5f)
            voluntaryMovement[id] = 1;
        if (units.CircleUsesFacing && travel > 0.00001f)
            SoldierFacing.Turn(units, id, ObstacleField.Xz(direction), turnStep);
        measured.Mark(DeepMovementCapture.Phase.Wrecks);
        wrecks?.CrushAlong(from, safe, type);
        measured.Mark(DeepMovementCapture.Phase.Apply);
        if (safe != from) measured.Moved();
        units.Position[id] = new Vector3(safe.X, position.Y, safe.Y);
        if (position.Y != 0f) units.Grounding?.MarkMoved(id);
        units.Dirty[id] = true;
        leg = clipped || recovery ? default : leg with { LastTick = tick };
        march.RecordMarchStep(clipped, recovery);
        return true;
    }

    private static float MarchContactPadding(float speed, float dt, float rampRate, float maxTravelStep, float separationPush)
    {
        // Leave room for normal braking, one relative travel step and normal separation on both units.
        float braking = rampRate > 0f ? speed * 0.5f / rampRate : 0f;
        return Mathf.Max(CruiseContactBuffer, braking + speed * dt + maxTravelStep + 2f * separationPush +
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
