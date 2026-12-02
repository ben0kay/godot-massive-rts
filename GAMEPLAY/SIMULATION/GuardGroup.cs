// Runs the painted defenders' local acquisition and movement around their original posts.
using Godot;

namespace MassiveRts;

public enum GuardOrder { AutoAttack, Hold, Return, Counterattack }

public sealed class GuardGroup
{
    public int Start { get; }
    public int End { get; }
    private readonly Vector3[] posts;
    private readonly float radius, radiusSquared;
    private readonly bool returnToPost, counterattack, hardGuard, offense;
    private int lastContact = -1;

    public GuardGroup(int start, int end, SoldierPlacement[] placements, float radius, GuardOrder order, bool hardGuard = false, bool offense = false)
    {
        this.hardGuard = hardGuard;
        this.offense = offense;
        Start = start;
        End = end;
        this.radius = radius;
        radiusSquared = radius * radius;
        returnToPost = order == GuardOrder.Return;
        counterattack = order == GuardOrder.Counterattack;
        posts = new Vector3[end - start];
        for (int i = start; i < end; i++) posts[i - start] = placements[i].Position();
    }

    public bool Acquire(UnitState units, SpatialGrid grid, BenchmarkConfig config, int tick,
        float acquisitionSeconds, ObstacleField obstacles)
    {
        int interval = Mathf.Max(1, Mathf.RoundToInt(config.TargetRefreshTicks * BenchmarkConfig.TargetingStepSeconds / acquisitionSeconds));
        int offset = (tick % interval - Start % interval + interval) % interval;
        for (int id = Start + offset; id < End; id += interval)
        {
            if (!units.IsCombatant(id) || units.IsAirborne(id)) continue;
            units.ResetExhaustedTargeting(id);
            Vector3 post = posts[id - Start];
            ref readonly UnitStats type = ref units.Catalog[units.Type[id]];
            if (!type.TargetsUnits) { units.Target[id] = -1; continue; }
            float engagementRadius = type.Ranged ? units.RangedReach(id, type) : radius;
            int target = units.Target[id];
            bool priority = units.TargetPriority(id) != 0 || units.HasTagTargeting(id);
            bool engaged = IsEngaging(units, id, target, ObstacleField.Xz(post), engagementRadius * engagementRadius);
            if (type.PrismBeam.Enabled || priority || !engaged)
            {
                int found = grid.FindEnemy(units, id, float.PositiveInfinity,
                    counterattack && !offense && !type.PrismBeam.Enabled ? int.MaxValue : config.QueryCandidateLimit, tick,
                    type.PrismBeam.Enabled || (priority && type.DirectFire(units.Catalog.Projectiles)) ? (type.Ranged ? obstacles : obstacles?.WithoutDenseForest) : null,
                    minimumRange: type.PrismBeam.Enabled || priority ? type.MinimumFireRange : 0f,
                    guardPost: post, guardRadius: grid.DetectionRadius(units, id,
                        type.Ranged && !hardGuard ? engagementRadius * 0.5f : engagementRadius,
                        config.SeparationGap + CombatSystem.MeleeContactTolerance));
                if (found >= 0 || !priority || !engaged) units.Target[id] = found;
            }
            if (units.Target[id] >= 0) lastContact = tick;
        }

        int faction = units.Faction[Start];
        if (!counterattack || lastContact < 0 || tick - lastContact < interval ||
            units.FactionAlive[faction] == 0 || units.Alive <= units.FactionAlive[faction]) return false;
        if (offense)
            for (int id = Start; id < End; id++)
                if (units.IsCombatant(id) && units.Target[id] >= 0 && units.IsCombatant(units.Target[id]))
                    return false;
        return true;
    }

    private static bool IsEngaging(UnitState units, int id, int target, Vector2 post, float rangeSquared) =>
        target >= 0 && units.Health[target] > 0f && units.CanDetectGroundTarget(units.Position[id], target) &&
        post.DistanceSquaredTo(ObstacleField.Xz(units.Position[target])) <= rangeSquared;

    public void Move(UnitState units, float dt, float separationGap, ObstacleField obstacles,
        ObstacleNavigation navigation, byte[] movementFlags, bool deferWreckCrush = false, ObstacleField sight = null,
        bool weaponAwareApproaches = false, float obstacleHeight = 0f)
    {
        var turnSteps = units.TurnSteps(dt);
        for (int id = Start; id < End; id++)
        {
            if (movementFlags != null) movementFlags[id] = 0;
            if (!units.IsCombatant(id) || units.IsAirborne(id)) continue;
            Vector3 post = posts[id - Start];
            Vector2 anchor = ObstacleField.Xz(post);
            Vector3 position = units.Position[id];
            Vector2 from = ObstacleField.Xz(position);
            int target = units.Target[id];
            ref readonly UnitStats type = ref units.Catalog[units.Type[id]];
            var movementField = obstacles?.ForUnit(type);
            float rangedReach = type.Ranged ? units.RangedReach(id, type) : 0f;
            float engagementRadiusSquared = type.Ranged ? rangedReach * rangedReach : radiusSquared;
            bool engaging = IsEngaging(units, id, target, anchor, engagementRadiusSquared);
            Vector3 exit = default;
            bool leaveForest = type.Ranged && !hardGuard && engaging &&
                units.Forest?.TryDenseExit(position, out exit) == true;
            if (leaveForest)
            {
                post = posts[id - Start] = exit;
                anchor = ObstacleField.Xz(post);
            }
            if (!engaging)
            {
                units.Engagement?.Invalidate(id);
                units.Target[id] = -1;
                if (!returnToPost)
                {
                    if (offense && !counterattack && !hardGuard) posts[id - Start] = position;
                    continue;
                }
            }
            if (hardGuard && type.Ranged && engaging && anchor.DistanceSquaredTo(from) <= 0.04f) continue;
            if (hardGuard && type.Ranged) engaging = false;
            Vector2 destination = engaging && !leaveForest ? ObstacleField.Xz(units.Position[target]) : anchor;
            float stop = 0f;
            bool firingPoint = false;
            if (engaging && !leaveForest)
            {
                float reach = type.Ranged ? units.RangedReach(id, type) :
                    CombatSystem.MeleeContact(type.MeleeAttackRadius, units.Catalog[units.Type[target]].Footprint, separationGap);
                bool inRange = position.DistanceSquaredTo(units.Position[target]) <= reach * reach;
                bool weaponApproach = weaponAwareApproaches && type.Ranged && movementField != null;
                var engagement = weaponApproach && units.Engagement is { PlansApproaches: true } planner ? planner : null;
                bool clear = false;
                if (!(weaponApproach && units.EngagementFastPaths && engagement?.UsesCache == true))
                {
                    bool indirect = type.Ranged && !type.PrismBeam.Enabled &&
                        units.Catalog.Projectiles.Flight(type.ProjectileType).ObstacleFire == ObstacleFireMode.IndirectFire;
                    var attackSight = type.Ranged ? sight ?? movementField : movementField;
                    clear = indirect || attackSight?.BlocksSight(position, units.Position[target]) != true;
                    if (clear && inRange && type.Ranged)
                        clear = ProjectileSystem.HasTerrainSight(units, id, target, type);
                }
                float minimum = type.MinimumFireRange;
                if (minimum > 0f && from.DistanceSquaredTo(destination) < minimum * minimum)
                {
                    Vector2 away = from - destination;
                    if (away == Vector2.Zero) away = Vector2.Right;
                    destination = from + away.Normalized() * minimum;
                }
                else if (weaponApproach)
                {
                    if (inRange && ProjectileSystem.CanHoldOpenShot(units, id, target, type, sight)) continue;
                    if (engagement != null)
                    {
                        var intent = engagement.StraightApproach(units, id, target, type, movementField, sight,
                            Mathf.Max(0f, reach - .02f), obstacleHeight, inRange, true, out var planned);
                        if (intent == EngagementIntent.Hold || (intent == EngagementIntent.Deferred && engagement.UsesCache))
                            continue;
                        if (intent == EngagementIntent.Deferred)
                        {
                            if (inRange && clear) continue;
                            if (clear) stop = Mathf.Max(0f, reach - .02f);
                        }
                        firingPoint = intent == EngagementIntent.FiringPoint;
                        if (firingPoint) destination = ObstacleField.Xz(planned);
                    }
                    else
                    {
                        if (inRange && ProjectileSystem.CanFireFrom(units, id, target, type, position, sight, obstacleHeight))
                            continue;
                        firingPoint = MovementSystem.TryFiringPoint(units, id, target, type,
                            movementField, sight, Mathf.Max(0f, reach - .02f), obstacleHeight, out var point);
                        if (firingPoint) destination = ObstacleField.Xz(point);
                    }
                }
                else if (inRange && clear)
                    continue;
                else if (clear) stop = Mathf.Max(0f, reach - 0.02f);
            }
            if (navigation != null)
            {
                Vector2 waypoint = navigation.Steer(id, units.Type[id], from, destination, stop, out bool detouring, out _, out _, firingPoint);
                if (detouring) { destination = waypoint; stop = 0f; }
            }
            Vector2 offset = destination - from;
            float distance = offset.Length();
            if (distance <= Mathf.Max(stop, 0.00001f)) continue;
            Vector2 direction = offset / distance;
            float speed = units.TravelSpeed(id, type) * units.SlopeSpeedFactor(id, type, direction);
            Vector2 next = from + direction * Mathf.Min(speed * dt, distance - stop);
            float currentRadiusSquared = anchor.DistanceSquaredTo(from);
            if (anchor.DistanceSquaredTo(next) > Mathf.Max(radiusSquared, currentRadiusSquared)) continue;
            if (movementField != null) next = movementField.ClipMove(from, next, type.Footprint);
            if (units.Barricades is { } barricades)
                next = barricades.Traverse(units.Faction[id], type.SizeTier, type.Footprint, from, next, dt);
            if (next == from) continue;
            if (movementFlags != null) movementFlags[id] = 1;
            if (type.Shape != UnitShape.Circle) SoldierFacing.Turn(units, id, direction, turnSteps[units.Type[id]]);
            if (!deferWreckCrush) units.Wrecks?.CrushAlong(from, next, type);
            units.ForestCrushing?.Contact(from, next, type, dt);
            units.Position[id] = new Vector3(next.X, position.Y, next.Y);
            units.Grounding?.MarkMoved(id);
            units.Dirty[id] = true;
        }
    }
}
