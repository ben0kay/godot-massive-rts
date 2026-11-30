// Stores yaw and interpolation state only for units that use a primary turret.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class PrimaryTurretState
{
    private readonly Dictionary<int, (float Before, float Yaw)> poses = new();

    internal void BeginTick(int id)
    {
        if (poses.TryGetValue(id, out var pose) && pose.Before != pose.Yaw)
            poses[id] = (pose.Yaw, pose.Yaw);
    }

    internal void Remove(int id) => poses.Remove(id);

    internal bool IsTurning(int id) => poses.TryGetValue(id, out var pose) && pose.Before != pose.Yaw;

    internal float WorldYaw(UnitState units, int id, in PrimaryTurret mount, float blend = 1f)
    {
        if (mount.HalfArc < Mathf.Pi)
            return HullYaw(units, id) + LocalYaw(id, mount, blend);
        if (poses.TryGetValue(id, out var pose))
            return blend >= 1f ? pose.Yaw : Mathf.LerpAngle(pose.Before, pose.Yaw, blend);
        return HullYaw(units, id) + mount.RestYaw;
    }

    // Limited mounts retain hull-relative yaw even while moving.
    internal float LocalYaw(int id, in PrimaryTurret mount, float blend = 1f)
    {
        if (!poses.TryGetValue(id, out var pose)) return mount.RestYaw;
        return mount.RestYaw + Mathf.Clamp(Mathf.Lerp(pose.Before, pose.Yaw, blend), -mount.HalfArc, mount.HalfArc);
    }

    internal static float HullYaw(UnitState units, int id)
    {
        Vector3 front = MountedRocket.HullBasis(units.Facing[id], units.Catalog[units.Type[id]].Shape) * Vector3.Forward;
        return TurretAiming.Yaw(new Vector2(front.X, front.Z));
    }

    internal bool Aim(UnitState units, int id, Vector3 target, in PrimaryTurret mount, float dt)
    {
        Vector2 heading = ObstacleField.Xz(target - TurretAiming.Mount(units, id, mount.Weapon.Pose.Origin));
        if (heading.LengthSquared() < .00001f) return false;
        float neutral = HullYaw(units, id) + mount.RestYaw;
        float desired = TurretAiming.Yaw(heading);
        if (mount.HalfArc < Mathf.Pi)
        {
            float error = TurretAiming.Wrap(desired - neutral);
            // Movement owns hull steering while travelling; once stopped,
            // rotate the chassis to bring an out-of-arc target into traverse.
            if (Mathf.Abs(error) > mount.HalfArc && units.MoveSpeed[id] <= .001f)
            {
                Vector2 facing = units.Facing[id];
                if (facing == Vector2.Zero) facing = Vector2.Up;
                SoldierFacing.Turn(units, id, facing.Rotated(-error), units.TurnSteps(dt)[units.Type[id]]);
                units.Dirty[id] = true;
                neutral = HullYaw(units, id) + mount.RestYaw;
                heading = ObstacleField.Xz(target - TurretAiming.Mount(units, id, mount.Weapon.Pose.Origin));
                if (heading.LengthSquared() < .00001f) return false;
                desired = TurretAiming.Yaw(heading);
                error = TurretAiming.Wrap(desired - neutral);
            }
            var localPose = poses.TryGetValue(id, out var stored) ? stored : (Before: 0f, Yaw: 0f);
            float local = Mathf.MoveToward(Mathf.Clamp(localPose.Yaw, -mount.HalfArc, mount.HalfArc),
                Mathf.Clamp(error, -mount.HalfArc, mount.HalfArc), mount.TurnSpeed * dt);
            poses[id] = (localPose.Before, local);
            if (local != localPose.Yaw) units.Dirty[id] = true;
            return Mathf.Abs(error) <= mount.HalfArc + .0001f &&
                Mathf.Abs(error - local) <= mount.Tolerance &&
                (mount.FireWhileMoving || units.MoveSpeed[id] <= .001f);
        }

        var pose = poses.TryGetValue(id, out var existing) ? existing : (Before: neutral, Yaw: neutral);
        float yaw = pose.Yaw;
        TurretAiming.Turn(ref yaw, desired, mount.TurnSpeed * dt);
        poses[id] = (pose.Before, yaw);
        if (yaw != pose.Yaw) units.Dirty[id] = true;
        return Mathf.Abs(TurretAiming.Wrap(desired - yaw)) <= mount.Tolerance &&
            (mount.FireWhileMoving || units.MoveSpeed[id] <= .001f);
    }
}
