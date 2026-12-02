// Shared movement pass for live combat targets and movement-only march lanes.
using System.Diagnostics;
using Godot;
namespace MassiveRts;

public static class MovementSystem
{
    private const float RangedStandOffBuffer = 0.25f;
    private const float OpeningArrivalMargin = 0.005f;
    // =========================================================
    internal static void Step(UnitState units, BenchmarkMode mode, float dt, float separationGap,
        ref MovementProfile profile, int samplePhase, byte[] voluntaryMovement, float meleeRampSeconds, float rangedRampSeconds, TrampleSystem trample = null,
        ObstacleField obstacles = null, ObstacleNavigation navigation = null, SpatialGrid grid = null, MeleeSteering melee = null, int end = -1, int[] activeIds = null, StructureCombat structureCombat = null,
        ObstacleField separateSight = null, bool useSeparateSight = false, bool deferWreckCrush = false,
        bool weaponAwareApproaches = false, float obstacleHeight = 0f)
    {
        var catalog = units.Catalog;
        var sight = useSeparateSight ? separateSight : obstacles;
        var turnSteps = units.TurnSteps(dt);
        bool movementMode = mode == BenchmarkMode.Movement;
        float meleeRampRate = meleeRampSeconds > 0f ? 1f / meleeRampSeconds : 0f;
        float rangedRampRate = rangedRampSeconds > 0f ? 1f / rangedRampSeconds : 0f;
        int count = end < 0 ? units.Count : end;
        for (int slot = 0; slot < count; slot++)
        {
            int i = activeIds == null ? slot : activeIds[slot];
            if (voluntaryMovement != null) voluntaryMovement[i] = 0;
            if (!units.IsCombatant(i) || units.IsAirborne(i)) continue;
            if (units.LiveOrders?.Holding(i) == true)
            {
                units.MoveSpeed[i] = 0f;
                melee?.Reset(i);
                continue;
            }
            if (trample?.OverridesMovement(i) == true)
            {
                melee?.Reset(i);
                continue;
            }
            var movementField = obstacles?.ForUnit(catalog[units.Type[i]]);
            ref readonly UnitStats type = ref catalog[units.Type[i]];
            var opening = units.OpeningOrders;
            bool hasOrder = opening?.Active(i) == true;
            int target = units.Target[i];
            var structure = structureCombat?.Target(i);
            bool hasStructure = structure?.Destroyed == false;
            bool liveTarget = target >= 0 && units.IsCombatant(target);
            bool hasTarget = !hasStructure && liveTarget && units.CanDetectGroundTarget(units.Position[i], target);
            Vector3 forestExit = default;
            bool inside = !movementMode && type.Ranged && units.InDenseForest(units.Position[i]);
            bool exitingForest = inside && !hasStructure &&
                (!hasTarget || units.InDenseForest(units.Position[target])) &&
                units.Forest.TryDenseExit(units.Position[i], out forestExit);
            if (exitingForest) hasTarget = false;
            if (!hasTarget) units.Engagement?.Invalidate(i);
            if (hasOrder && opening.Holding(i))
            {
                units.MoveSpeed[i] = 0f;
                continue;
            }
            bool liveFinal = true;
            Vector3 liveGoal = default;
            bool liveRoute = units.LiveOrders?.TryGoal(i, units.Position[i], out liveGoal, out liveFinal) == true;
            bool followRoute = !exitingForest && (hasOrder || liveRoute) && !hasTarget && !hasStructure && !movementMode;
            bool followingLastPosition = !hasTarget && !liveTarget && !movementMode && target >= 0 &&
                units.Alive > units.FactionAlive[units.Faction[i]];
            if (!exitingForest && !hasTarget && !movementMode && !followingLastPosition && !hasStructure && !followRoute)
            {
                units.MoveSpeed[i] = 0f;
                continue;
            }
            bool rangedCombat = !movementMode && type.Ranged;
            bool steerMelee = melee != null && !movementMode && !type.Ranged && hasTarget && !type.Outline.IsDreadnaught;
            if (!hasTarget) melee?.Reset(i);
            // Hold the firing line until there is a living target worth moving toward.
            if (!exitingForest && rangedCombat && !hasTarget && !hasStructure && !followRoute && units.MoveSpeed[i] == 0f) continue;
            bool finalWaypoint = liveFinal;
            Vector3 destination = exitingForest ? forestExit : movementMode ? units.Goal[i] : hasStructure
                ? structureCombat.ApproachGoal(i) : followRoute ? (liveRoute ? liveGoal : opening.Goal(i, units.Position[i], type.Footprint, out finalWaypoint)) : units.Position[target];
            if (hasStructure && structureCombat.CanHit(i, type, structure, StructureCombat.Sight(type, units, sight)))
            {
                units.MoveSpeed[i] = 0f;
                continue;
            }
            Vector3 offset = destination - units.Position[i];
            bool passingWaypoint = followRoute && !finalWaypoint;
            float stop = exitingForest || hasStructure || passingWaypoint ? 0f : followRoute ? Mathf.Max(0.2f, type.Footprint * 0.7f) : 0.2f;
            if (liveRoute && finalWaypoint && followRoute)
                stop = units.LiveOrders.ArrivalStop(i, stop);
            bool hasClearShot = false, firingPoint = false;
            if (hasTarget)
            {
                ref readonly UnitStats defender = ref catalog[units.Type[target]];
                float reach = type.Ranged ? units.RangedReach(i, type) :
                    CombatSystem.MeleeContact(type.MeleeAttackRadius, defender.Footprint, separationGap);
                float distanceSquared = offset.LengthSquared();
                if (units.LiveOrders?.IsFocus(i) == true && type.MinimumFireRange > 0 &&
                    ObstacleField.Xz(offset).LengthSquared() < type.MinimumFireRange * type.MinimumFireRange)
                {
                    Vector2 away = -ObstacleField.Xz(offset).Normalized();
                    if (away == Vector2.Zero) away = Vector2.Right;
                    destination = units.Position[i] + new Vector3(away.X, 0, away.Y) * (type.MinimumFireRange + 1f);
                    offset = destination - units.Position[i];
                    hasTarget = false;
                }
                bool inRange = hasTarget && (rangedCombat || obstacles != null) && distanceSquared <= reach * reach;
                bool useWeaponApproach = weaponAwareApproaches && hasTarget && rangedCombat && !inside && movementField != null;
                var engagement = useWeaponApproach && units.Engagement is { PlansApproaches: true } planner ? planner : null;
                bool fast = useWeaponApproach && units.EngagementFastPaths;
                bool observe = navigation?.IsObservingEngagement(i) == true && hasTarget;
                bool deferredProbes = fast && engagement?.UsesCache == true;
                if (fast && inRange && ProjectileSystem.CanHoldOpenShot(units, i, target, type, sight))
                {
                    units.MoveSpeed[i] = 0f;
                    if (observe)
                        navigation.ObserveEngagement(i, Mathf.Sqrt(distanceSquared), reach, 0f, true, false, false, false, false);
                    continue;
                }
                float sightRange = steerMelee ? reach + 0.075f : reach;
                // Water is transparent to projectile sight but still separates melee targets.
                var attackSight = type.Ranged ? sight : movementField ?? sight?.WithoutDenseForest;
                bool blockedInRange = (!deferredProbes || observe) && attackSight != null && distanceSquared <= sightRange * sightRange &&
                    (type.DirectFire(units.Catalog.Projectiles)) &&
                    (hasTarget && units.BlockedSight != null
                        ? units.BlockedSight.Blocks(units, i, target, attackSight)
                        : attackSight.BlocksSight(units.Position[i], destination));
                bool terrainBlocked = (!deferredProbes || observe) && rangedCombat && !inside && !blockedInRange &&
                    ObstacleField.Xz(offset).LengthSquared() <= reach * reach &&
                    !ProjectileSystem.HasTerrainSight(units, i, target, type);
                hasClearShot = !inside && inRange && !blockedInRange && !terrainBlocked;
                if (useWeaponApproach && engagement == null && hasClearShot)
                    hasClearShot = ProjectileSystem.CanFireFrom(units, i, target, type, units.Position[i], sight, obstacleHeight);
                stop = !hasTarget || inside || terrainBlocked ? 0f :
                    rangedCombat ? reach - Mathf.Min(RangedStandOffBuffer, reach * 0.15f) : reach - 0.02f;
                if (observe)
                    navigation.ObserveEngagement(i, Mathf.Sqrt(distanceSquared), reach, stop,
                        inRange, blockedInRange, terrainBlocked, inside, useWeaponApproach && engagement == null && inRange && !hasClearShot);
                bool holding = false;
                if (steerMelee)
                {
                    bool sample = (i & (MovementProfile.SampleStride - 1)) == samplePhase;
                    long start = sample ? Stopwatch.GetTimestamp() : 0;
                    holding = melee.Hold(i, target, distanceSquared, reach, blockedInRange);
                    if (sample) profile.HoldTicks += Stopwatch.GetTimestamp() - start;
                }
                if (holding)
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                if (engagement != null)
                {
                    var intent = engagement.StraightApproach(units, i, target, type, movementField, sight,
                        reach - Mathf.Min(RangedStandOffBuffer, reach * .15f), obstacleHeight, deferredProbes ? inRange : hasClearShot,
                        units.MoveSpeed[i] == 0f || (type.PrismBeam.Enabled && units.PrismCharge(i) > 0f), out var point);
                    if (intent == EngagementIntent.Hold || (intent == EngagementIntent.Deferred && engagement.UsesCache))
                    {
                        units.MoveSpeed[i] = 0f;
                        continue;
                    }
                    if (intent == EngagementIntent.FiringPoint)
                    {
                        destination = point;
                        offset = point - units.Position[i];
                        firingPoint = true;
                    }
                    if (intent != EngagementIntent.Deferred)
                    {
                        hasClearShot = false;
                        stop = 0f;
                    }
                }
                else if (type.PrismBeam.Enabled && rangedCombat && hasClearShot && units.PrismCharge(i) > 0f)
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                if (rangedCombat && hasClearShot && (units.MoveSpeed[i] == 0f || (fast && engagement == null)))
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                if (useWeaponApproach && engagement == null)
                {
                    float standOff = reach - Mathf.Min(RangedStandOffBuffer, reach * 0.15f);
                    if (TryFiringPoint(units, i, target, type, movementField, sight, standOff, obstacleHeight, out var point))
                    {
                        destination = point;
                        offset = point - units.Position[i];
                        firingPoint = true;
                    }
                    else if (hasClearShot)
                    {
                        units.MoveSpeed[i] = 0f;
                        continue;
                    }
                    // Keep exact pursuit as the fallback until alternative-position search is enabled.
                    stop = 0f;
                }
            }
            if (liveRoute && followRoute && finalWaypoint && ObstacleField.Xz(offset).LengthSquared() <= stop * stop)
            {
                units.LiveOrders.Arrive(i);
                units.MoveSpeed[i] = 0;
                continue;
            }
            bool detouring = false, routeCorner = false;
            if (navigation != null)
            {
                if (hasClearShot && offset.X * offset.X + offset.Z * offset.Z <= stop * stop)
                {
                    if (steerMelee) melee.ResetSidestep(i);
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                Vector2 waypoint = navigation.Steer(i, units.Type[i], ObstacleField.Xz(units.Position[i]),
                    ObstacleField.Xz(destination), hasTarget || liveRoute && finalWaypoint ? stop : 0f,
                    out detouring, out routeCorner, out _, firingPoint);
                if (detouring)
                {
                    if (steerMelee) melee.ResetSidestep(i);
                    if (hasClearShot)
                    {
                        units.MoveSpeed[i] = 0f;
                        continue;
                    }
                    offset = new Vector3(waypoint.X - units.Position[i].X, 0f, waypoint.Y - units.Position[i].Z);
                    stop = 0f;
                }
            }
            offset.Y = 0f;
            bool marchingInLane = movementMode && offset.Z == 0f;
            float distance = marchingInLane ? Mathf.Abs(offset.X) : offset.Length();
            bool finishingRoute = followRoute && finalWaypoint && !detouring && distance <= stop + OpeningArrivalMargin;
            if (distance <= stop || finishingRoute)
            {
                if (finishingRoute)
                {
                    if (liveRoute) units.LiveOrders.Arrive(i);
                    else opening.CompleteRoute(i);
                }
                if (steerMelee) melee.ResetSidestep(i);
                // Movement-only mode continuously marches back and forth along separate lanes.
                if (movementMode && !detouring) units.Goal[i].X = -units.Goal[i].X;
                else units.MoveSpeed[i] = 0f;
                continue;
            }
            bool keepMoving = routeCorner || (passingWaypoint && !detouring);
            float remaining = distance - stop;
            float topSpeed = units.TravelSpeed(i, type);
            if (followRoute && !liveRoute) topSpeed = Mathf.Min(topSpeed, opening.CruiseSpeed(i));
            float advanceSpeed = topSpeed;
            float speed = advanceSpeed;
            float rampRate = type.Ranged ? rangedRampRate : meleeRampRate;
            float accelerationRate = type.AccelerationRateOverride > 0f ? type.AccelerationRateOverride : rampRate;
            if (!movementMode && accelerationRate > 0f)
            {
                advanceSpeed = Mathf.Min(topSpeed, units.MoveSpeed[i] + topSpeed * accelerationRate * dt);
                // Limit speed near the stopping point. Most soldiers can skip the square root.
                float brakingSpeedSquared = 2f * topSpeed * rampRate * remaining;
                speed = !keepMoving && rampRate > 0f && advanceSpeed * advanceSpeed > brakingSpeedSquared
                    ? Mathf.Sqrt(brakingSpeedSquared) : advanceSpeed;
            }
            float travel = Mathf.Min(speed * dt, remaining);
            Vector3 direction = marchingInLane
                ? (offset.X < 0f ? Vector3.Left : Vector3.Right)
                : offset / distance;
            if (steerMelee)
            {
                if (!detouring && distance > stop + 0.10f)
                {
                    bool sample = (i & (MovementProfile.SampleStride - 1)) == samplePhase;
                    long start = sample ? Stopwatch.GetTimestamp() : 0;
                    direction = melee.Steer(units, grid, movementField, i, direction, type.Footprint, travel, units.MaximumTravelSpeed * dt);
                    if (sample)
                    {
                        profile.SidestepTicks += Stopwatch.GetTimestamp() - start;
                        profile.SidestepCalls++;
                        if (direction == Vector3.Zero) profile.BlockedSidesteps++;
                    }
                }
                else melee.ResetSidestep(i);
                if (direction == Vector3.Zero)
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
            }
            float headingFactor = 1f;
            if (type.Outline.IsDreadnaught)
            {
                Vector2 intended = ObstacleField.Xz(direction);
                SoldierFacing.Turn(units, i, intended, turnSteps[units.Type[i]]);
                Vector2 heading = units.Facing[i];
                headingFactor = Mathf.Max(0f, heading.Dot(intended));
                direction = new Vector3(heading.X, 0f, heading.Y);
                units.Dirty[i] = true;
            }
            float slopeFactor = units.SlopeSpeedFactor(i, type, ObstacleField.Xz(direction));
            travel = Mathf.Min(speed * dt * slopeFactor, remaining) * headingFactor;
            Vector3 next = units.Position[i] + direction * travel;
            if (movementField != null)
            {
                Vector2 from = ObstacleField.Xz(units.Position[i]);
                Vector2 desired = ObstacleField.Xz(next);
                Vector2 safe = movementField.ClipMove(from, desired, type.Footprint);
                if (safe != desired)
                {
                    travel = from.DistanceTo(safe);
                    speed = travel / (dt * slopeFactor);
                    next.X = safe.X;
                    next.Z = safe.Y;
                }
            }
            if (!movementMode) units.MoveSpeed[i] = !keepMoving && travel >= remaining ? 0f : speed;
            if (voluntaryMovement != null && travel > 0.00001f && (type.Ranged || travel >= advanceSpeed * dt * slopeFactor * 0.5f))
                voluntaryMovement[i] = 1;
            // Combat owns robot Circle facing when close enough to swing.
            bool turnCircle = units.CircleUsesFacing && (!hasTarget || detouring ||
                next.DistanceSquaredTo(destination) > (stop + 0.35f) * (stop + 0.35f));
            if (travel > 0.00001f && (type.Shape != UnitShape.Circle || turnCircle) && !type.Outline.IsDreadnaught)
                SoldierFacing.Turn(units, i, new Vector2(direction.X, direction.Z), turnSteps[units.Type[i]]);
            if (units.Barricades is { } barricades)
            {
                Vector2 adjusted = barricades.Traverse(units.Faction[i], type.SizeTier, type.Footprint,
                    ObstacleField.Xz(units.Position[i]), ObstacleField.Xz(next), dt);
                next.X = adjusted.X;
                next.Z = adjusted.Y;
            }
            if (!deferWreckCrush) units.Wrecks?.CrushAlong(ObstacleField.Xz(units.Position[i]), ObstacleField.Xz(next), type);
            units.ForestCrushing?.Contact(ObstacleField.Xz(units.Position[i]), ObstacleField.Xz(next), type, dt);
            units.Position[i] = next;
            units.Grounding?.MarkMoved(i);
            units.Dirty[i] = true;
        }
    }

    // Validate the one straight-in standoff point. Point routing separately
    // verifies the swept corridor or a detour using the unit's movement profile.
    internal static bool TryFiringPoint(UnitState units, int id, int target, in UnitStats type,
        ObstacleField movement, ObstacleField sight, float standOff, float obstacleHeight, out Vector3 point)
    {
        units.Engagement?.CountFiringPoint();
        Vector3 from = units.Position[id], enemy = units.Position[target];
        Vector2 toward = ObstacleField.Xz(enemy - from);
        float distance = toward.Length();
        float heightDelta = enemy.Y - from.Y;
        float horizontalStop = Mathf.Max(type.MinimumFireRange + .005f,
            Mathf.Sqrt(Mathf.Max(0f, standOff * standOff - heightDelta * heightDelta)));
        if (distance <= horizontalStop || distance <= .00001f)
        {
            point = default;
            return false;
        }

        Vector2 endpoint = ObstacleField.Xz(enemy) - toward * (horizontalStop / distance);
        float edge = movement.Boundary - type.Footprint;
        point = default;
        if (Mathf.Abs(endpoint.X) > edge || Mathf.Abs(endpoint.Y) > edge ||
            movement.IntersectsCircle(endpoint, type.Footprint)) return false;

        point = units.OnTerrain(new Vector3(endpoint.X, from.Y, endpoint.Y));
        return ProjectileSystem.CanFireFrom(units, id, target, type, point, sight, obstacleHeight);
    }
}
