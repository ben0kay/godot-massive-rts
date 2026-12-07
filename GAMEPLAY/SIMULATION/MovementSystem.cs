// Shared movement pass for live combat targets and movement-only march lanes.
using System.Diagnostics;
using Godot;
using static MassiveRts.DeepMovementCapture;
namespace MassiveRts;

public static partial class MovementSystem
{
    private const float RangedStandOffBuffer = 0.25f;
    private const float CruiseContactBuffer = 0.5f;
    private const float OpeningArrivalMargin = 0.005f;
    // =========================================================
    internal static void Step(UnitState units, BenchmarkMode mode, float dt, float separationGap,
        ref MovementProfile profile, int samplePhase, byte[] voluntaryMovement, float meleeRampSeconds, float rangedRampSeconds, TrampleSystem trample = null,
        ObstacleField obstacles = null, ObstacleNavigation navigation = null, SpatialGrid grid = null, MeleeSteering melee = null, int end = -1, int[] activeIds = null, StructureCombat structureCombat = null,
        ObstacleField separateSight = null, bool useSeparateSight = false, bool deferWreckCrush = false,
        bool weaponAwareApproaches = false, float obstacleHeight = 0f, MovementExperiments experiments = null, MovementExperiments cruise = null, float marchSeparationPush = 0f)
    {
        var catalog = units.Catalog;
        var scheduled = cruise?.UseScheduled == true ? cruise : null;
        var horizon = scheduled?.Horizon;
        bool neutralSurface = units.Forest == null &&
            units.MarshCells == null && units.HeavyRubbleCells == null && units.RoadCells == null &&
            units.Disruptors == null;
        var preparedFields = scheduled == null ? null : navigation?.PreparedFields(obstacles);
        var preparedSurfaces = scheduled?.PreparedSurfaces(units);
        var preparedGradients = scheduled?.PreparedGradients(units.Grounding?.Field);
        var barricades = units.Barricades;
        var wrecks = deferWreckCrush ? null : units.Wrecks;
        var forestCrushing = units.ForestCrushing;
        bool flatGround = scheduled != null && units.Grounding?.Field.HasElevation == false;
        var brain = units.AutonomousMovement;
        var march = cruise?.UseBrain == true ? brain : cruise?.UseMarch == true ? cruise : null;
        var core = units.CoreMovement;
        int cruiseType = cruise?.Active.Backend == MovementExperiments.MovementBackend.Cruise1 ? RuntimeUnitCatalog.Circle : -1;
        var sight = useSeparateSight ? separateSight : obstacles;
        var turnSteps = units.TurnSteps(dt);
        bool movementMode = mode == BenchmarkMode.Movement;
        float meleeRampRate = meleeRampSeconds > 0f ? 1f / meleeRampSeconds : 0f;
        float rangedRampRate = rangedRampSeconds > 0f ? 1f / rangedRampSeconds : 0f;
        int marchType = march != null ? RuntimeUnitCatalog.Circle : -1;
        bool canMarch = march != null && !movementMode && !deferWreckCrush;
        int marchValidFrom = 0;
        var marchLegs = canMarch
            ? march.MarchLegs(units.Position.Length, navigation, obstacles, out marchValidFrom) : null;
        int marchTick = march?.CruiseTick ?? 0;
        ObstacleField marchField = canMarch
            ? preparedFields?[marchType] ?? obstacles?.ForUnit(catalog[marchType]) : null;
        float maxTravelStep = canMarch ? units.MaximumTravelSpeed * dt : 0f;
        float marchSpeed = canMarch ? catalog[marchType].Speed : 0f;
        float marchContactPadding = canMarch
            ? MarchContactPadding(marchSpeed, dt, meleeRampRate, maxTravelStep, marchSeparationPush) : 0f;
        int count = end < 0 ? units.Count : end;
        var deep = DeepMovementCapture.Current;
        deep?.BeginMovement();
        for (int slot = 0; slot < count; slot++)
        {
            int i = activeIds == null ? slot : activeIds[slot];
            if (voluntaryMovement != null) voluntaryMovement[i] = 0;
            if (!units.IsCombatant(i) || units.IsAirborne(i))
            {
                if (horizon != null) navigation?.ObserveHorizonExit(i, scheduled,
                    units.Health[i] <= 0f ? HorizonCapture.ExitReason.Lifecycle : HorizonCapture.ExitReason.Intent);
                continue;
            }
            using var measured = deep?.TrackUnit(units.Type[i]) ?? default;
            if (brain != null && units.Type[i] == marchType)
            {
                ref var instruction = ref marchLegs[i];
                if (instruction.Active)
                {
                    if (marchTick < instruction.Expires && instruction.LastTick == marchTick - 1 &&
                        instruction.LastTick >= marchValidFrom &&
                        TryMarchStep(units, i, marchType, ref instruction, march, marchTick, dt, separationGap,
                            marchContactPadding, maxTravelStep, marchField, experiments,
                            melee, grid, barricades, wrecks, forestCrushing, voluntaryMovement, turnSteps[marchType],
                            neutralSurface, flatGround, preparedSurfaces, preparedGradients, measured, navigation))
                    {
                        if (brain.UseUniversalBrain && brain.CountBrain) brain.RecordGroundEnrollment(units.Type[i]);
                        march.RecordMarchVisit(candidate: true);
                        continue;
                    }
                    march.RecordMarchExit(marchTick >= instruction.Expires);
                    instruction = default;
                }
            }
            if (units.LiveOrders?.Holding(i) == true)
            {
                if (horizon != null) navigation?.ObserveHorizonExit(i, scheduled, HorizonCapture.ExitReason.OrderOrHold);
                units.MoveSpeed[i] = 0f;
                melee?.Reset(i);
                continue;
            }
            if (trample?.OverridesMovement(i) == true)
            {
                if (horizon != null) navigation?.ObserveHorizonExit(i, scheduled, HorizonCapture.ExitReason.Intent);
                melee?.Reset(i);
                continue;
            }
            bool sharedDecision = brain?.UseUniversalBrain == true && brain.OwnsGroundDecision(units, i);
            if (sharedDecision && brain.CountBrain) brain.RecordGroundEnrollment(units.Type[i]);
            bool marchCandidate = false;
            if (march != null && units.Type[i] == marchType)
            {
                marchCandidate = marchLegs != null &&
                    units.OpeningOrders?.Active(i) != true && units.LiveOrders?.Kind(i) == null &&
                    structureCombat?.Target(i)?.Destroyed != false && navigation?.IsObservingEngagement(i) != true;
                march.RecordMarchVisit(marchCandidate);
                if (brain == null && marchLegs != null)
                {
                    ref var leg = ref marchLegs[i];
                    if (leg.Expires != 0)
                    {
                        if (marchCandidate && marchTick < leg.Expires && leg.LastTick == marchTick - 1 &&
                            leg.LastTick >= marchValidFrom &&
                            TryMarchStep(units, i, marchType, ref leg, march, marchTick, dt, separationGap,
                                marchContactPadding, maxTravelStep, marchField, experiments,
                                melee, grid, barricades, wrecks, forestCrushing, voluntaryMovement, turnSteps[marchType],
                                neutralSurface, flatGround, preparedSurfaces, preparedGradients, measured))
                            continue;
                        march.RecordMarchExit(marchTick >= leg.Expires);
                        leg = default;
                    }
                }
            }
            if (sharedDecision && units.Target[i] < 0 && structureCombat == null && units.Engagement == null &&
                (units.Forest == null || !catalog[units.Type[i]].Ranged))
            {
                units.MoveSpeed[i] = 0f;
                continue;
            }
            measured.Mark(Phase.Profile);
            byte unitType = units.Type[i];
            ref readonly UnitStats type = ref catalog[unitType];
            var movementField = preparedFields != null ? preparedFields[unitType] : obstacles?.ForUnit(type);
            var opening = units.OpeningOrders;
            int target = units.Target[i];
            Vector3 destination, offset;
            float stop;
            bool hasTarget, steerMelee, detouring = false, routeCorner = false;
            bool followRoute = false, finalWaypoint = false, liveRoute = false, passingWaypoint = false;
            bool hasClearShot = false, distantInfantryPursuit = false;
            bool scheduledMove = false;
            bool directMarch = marchCandidate && navigation == null && (movementField == null || movementField.RectangleCount == 0);
            bool retainDuringRecovery = false;
            bool coreMove = core?.CoreTypeSupported(unitType) == true && core.OwnsCoreDecision(units, i);
            using var corePhysical = coreMove ? core.MeasureCorePhysical(i, unitType, samplePhase) : default;
            if (coreMove)
            {
                if (!core.TryCoreMovement(units, i, type, type.Ranged ? sight : movementField ?? sight?.WithoutDenseForest, obstacleHeight, melee,
                    measured, corePhysical, out destination, out offset, out stop, out hasTarget, out detouring))
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                routeCorner = detouring;
                steerMelee = !type.Ranged && melee != null;
                goto IntegrateMovement;
            }
            if (preparedFields != null && navigation.HasScheduledGuidance(i))
            {
                measured.Mark(Phase.CruiseGuard);
                retainDuringRecovery = scheduled.UseSafeWindow && navigation.HasDirectHorizon(i);
                if (target >= 0 && units.IsCombatant(target) && !units.IsAirborne(target) &&
                    units.Type[target] != RuntimeUnitCatalog.Dreadnaught &&
                    opening?.Active(i) != true && units.LiveOrders?.Kind(i) == null &&
                    structureCombat?.Target(i)?.Destroyed != false &&
                    (retainDuringRecovery || melee?.IsStalledOrSidestepping(i) != true))
                {
                    destination = units.Position[target];
                    Vector2 start = ObstacleField.Xz(units.Position[i]), goal = ObstacleField.Xz(destination);
                    float reach = CombatSystem.MeleeContact(type.MeleeAttackRadius, catalog[units.Type[target]].Footprint, separationGap);
                    if (OutsideCruiseContact(start, goal, reach) &&
                        (sharedDecision && brain.TryDistantDetection(units, i, target, type, separationGap, out bool detected)
                            ? detected : scheduled.CanDetectGroundTarget(units, units.Position[i], target)) &&
                        navigation.TryScheduledGuidance(i, target, start, goal, scheduled, out var waypoint, out detouring))
                    {
                        hasTarget = true;
                        steerMelee = melee != null;
                        routeCorner = detouring;
                        stop = detouring ? 0f : reach - 0.02f;
                        offset = detouring ? new Vector3(waypoint.X - start.X, 0f, waypoint.Y - start.Y) :
                            destination - units.Position[i];
                        scheduledMove = true;
                        directMarch = marchCandidate && (!detouring || brain != null);
                        measured.Route(detouring ? RouteOutcome.Following : RouteOutcome.Direct);
                        goto IntegrateMovement;
                    }
                }
                var exit = HorizonCapture.ExitReason.Unknown;
                if (horizon != null && navigation.HasScheduledGuidance(i))
                {
                    if (target < 0) exit = HorizonCapture.ExitReason.TargetReplaced;
                    else if (units.Health[target] <= 0f) exit = HorizonCapture.ExitReason.TargetDead;
                    else if (opening?.Active(i) == true || units.LiveOrders?.Kind(i) != null) exit = HorizonCapture.ExitReason.OrderOrHold;
                    else if (!units.IsCombatant(target) || units.IsAirborne(target) ||
                        units.Type[target] == RuntimeUnitCatalog.Dreadnaught || structureCombat?.Target(i)?.Destroyed == false)
                        exit = HorizonCapture.ExitReason.Intent;
                    else if (melee?.IsStalledOrSidestepping(i) == true) exit = HorizonCapture.ExitReason.Sidestep;
                    else
                    {
                        float reach = CombatSystem.MeleeContact(type.MeleeAttackRadius, catalog[units.Type[target]].Footprint, separationGap);
                        exit = OutsideCruiseContact(ObstacleField.Xz(units.Position[i]), ObstacleField.Xz(units.Position[target]), reach)
                            ? HorizonCapture.ExitReason.Detection : HorizonCapture.ExitReason.Engagement;
                    }
                }
                navigation.StopCruise(i, scheduled, exit);
                retainDuringRecovery = false;
            }

            scheduled?.RecordFullDecision();
            measured.Mark(Phase.Intent);
            bool hasOrder = opening?.Active(i) == true;
            var structure = structureCombat?.Target(i);
            bool hasStructure = structure?.Destroyed == false;
            bool detectedAtDecision = false;
            bool retained = !hasStructure && sharedDecision &&
                brain.TryDistantDetection(units, i, target, type, separationGap, out detectedAtDecision);
            bool liveTarget = retained && detectedAtDecision || target >= 0 && units.IsCombatant(target);
            hasTarget = retained ? detectedAtDecision : !hasStructure && liveTarget && (scheduled == null
                ? units.CanDetectGroundTarget(units.Position[i], target)
                : scheduled.CanDetectGroundTarget(units, units.Position[i], target));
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
            liveRoute = units.LiveOrders?.TryGoal(i, units.Position[i], out liveGoal, out liveFinal) == true;
            followRoute = !exitingForest && (hasOrder || liveRoute) && !hasTarget && !hasStructure && !movementMode;
            bool followingLastPosition = !hasTarget && !liveTarget && !movementMode && target >= 0 &&
                units.Alive > units.FactionAlive[units.Faction[i]];
            if (!exitingForest && !hasTarget && !movementMode && !followingLastPosition && !hasStructure && !followRoute)
            {
                units.MoveSpeed[i] = 0f;
                continue;
            }
            bool rangedCombat = !movementMode && type.Ranged;
            steerMelee = melee != null && !movementMode && !type.Ranged && hasTarget && !type.Outline.IsDreadnaught;
            if (!hasTarget) melee?.Reset(i);
            // Hold the firing line until there is a living target worth moving toward.
            if (!exitingForest && rangedCombat && !hasTarget && !hasStructure && !followRoute && units.MoveSpeed[i] == 0f) continue;
            finalWaypoint = liveFinal;
            destination = exitingForest ? forestExit : movementMode ? units.Goal[i] : hasStructure
                ? structureCombat.ApproachGoal(i) : followRoute ? (liveRoute ? liveGoal : opening.Goal(i, units.Position[i], type.Footprint, out finalWaypoint)) : units.Position[target];
            if (hasStructure && structureCombat.CanHit(i, type, structure, StructureCombat.Sight(type, units, sight)))
            {
                measured.Hold();
                units.MoveSpeed[i] = 0f;
                continue;
            }
            offset = destination - units.Position[i];
            passingWaypoint = followRoute && !finalWaypoint;
            stop = exitingForest || hasStructure || passingWaypoint ? 0f : followRoute ? Mathf.Max(0.2f, type.Footprint * 0.7f) : 0.2f;
            if (liveRoute && finalWaypoint && followRoute)
                stop = units.LiveOrders.ArrivalStop(i, stop);
            measured.Mark(Phase.Range);
            bool firingPoint = false, canSchedule = false, canReuseHorizon = false;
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
                if (units.Type[i] == cruiseType && !type.Ranged && hasTarget && !movementMode && !hasOrder &&
                    !liveRoute && !units.IsAirborne(target) &&
                    units.LiveOrders?.IsFocus(i) != true && melee?.IsStalledOrSidestepping(i) != true)
                {
                    float cruiseRange = reach + 0.5f;
                    distantInfantryPursuit = ObstacleField.Xz(offset).LengthSquared() > cruiseRange * cruiseRange;
                }
                canReuseHorizon = preparedFields != null && hasTarget && !movementMode && !hasOrder && !liveRoute &&
                    !type.Ranged && (unitType == RuntimeUnitCatalog.Circle || unitType == RuntimeUnitCatalog.Square) &&
                    units.LiveOrders?.Kind(i) == null && !units.IsAirborne(target) &&
                    units.Type[target] != RuntimeUnitCatalog.Dreadnaught &&
                    OutsideCruiseContact(ObstacleField.Xz(units.Position[i]), ObstacleField.Xz(destination), reach);
                canSchedule = canReuseHorizon && melee?.IsStalledOrSidestepping(i) != true;
                bool inRange = hasTarget && (rangedCombat || obstacles != null) && distanceSquared <= reach * reach;
                bool useWeaponApproach = weaponAwareApproaches && hasTarget && rangedCombat && !inside && movementField != null && !units.IsAirborne(target);
                var engagement = useWeaponApproach && units.Engagement is { } planner ? planner : null;
                bool observe = navigation?.IsObservingEngagement(i) == true && hasTarget;
                bool openShot = useWeaponApproach && inRange && ProjectileSystem.CanHoldOpenShot(units, i, target, type, sight);
                float sightRange = steerMelee ? reach + 0.075f : reach;
                // Water is transparent to projectile sight but still separates melee targets.
                var attackSight = type.Ranged ? sight : movementField ?? sight?.WithoutDenseForest;
                bool blockedInRange, terrainBlocked;
                using (deep?.Attribute(Caller.WeaponVisibility) ?? default)
                {
                    blockedInRange = !openShot && attackSight != null && distanceSquared <= sightRange * sightRange &&
                        (type.DirectFire(units.Catalog.Projectiles)) &&
                        (hasTarget && units.BlockedSight != null
                            ? units.BlockedSight.Blocks(units, i, target, attackSight)
                            : attackSight.BlocksSight(units.Position[i], destination));
                    terrainBlocked = !openShot && rangedCombat && !inside && !blockedInRange &&
                        ObstacleField.Xz(offset).LengthSquared() <= reach * reach &&
                        !ProjectileSystem.HasTerrainSight(units, i, target, type);
                }
                hasClearShot = !inside && inRange && !blockedInRange && !terrainBlocked;
                stop = !hasTarget || inside || terrainBlocked ? 0f :
                    rangedCombat ? reach - Mathf.Min(RangedStandOffBuffer, reach * 0.15f) : reach - 0.02f;
                if (observe)
                    navigation.ObserveEngagement(i, Mathf.Sqrt(distanceSquared), reach, stop,
                        inRange, blockedInRange, terrainBlocked, inside, false);
                measured.Mark(Phase.Hold);
                bool holding = false;
                if (steerMelee)
                {
                    bool sample = (i & (MovementProfile.SampleStride - 1)) == samplePhase;
                    long start = sample ? Stopwatch.GetTimestamp() : 0;
                    using (deep?.Attribute(Caller.Melee) ?? default)
                        holding = melee.Hold(i, target, distanceSquared, reach, blockedInRange);
                    if (sample) profile.HoldTicks += Stopwatch.GetTimestamp() - start;
                }
                if (holding)
                {
                    measured.Hold();
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                measured.Mark(Phase.Approach);
                if (engagement != null)
                {
                    bool trouble = blockedInRange || terrainBlocked ||
                        (!hasClearShot && engagement.RouteObstructed(i, target));
                    using var pursuit = deep?.Attribute(Caller.DirectPursuit) ?? default;
                    var intent = engagement.StraightApproach(units, i, target, type, movementField, sight,
                        reach - Mathf.Min(RangedStandOffBuffer, reach * .15f), obstacleHeight,
                        hasClearShot, trouble, out var point);
                    deep?.Approach(intent);
                    if (intent == EngagementIntent.FiringPoint)
                    {
                        destination = point;
                        offset = point - units.Position[i];
                        firingPoint = true;
                        hasClearShot = false;
                        stop = 0f;
                    }
                }
                if (rangedCombat && hasClearShot &&
                    (units.MoveSpeed[i] == 0f || (type.PrismBeam.Enabled && units.PrismCharge(i) > 0f)))
                {
                    measured.Hold();
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
            }
            if (liveRoute && followRoute && finalWaypoint && ObstacleField.Xz(offset).LengthSquared() <= stop * stop)
            {
                units.LiveOrders.Arrive(i);
                units.MoveSpeed[i] = 0;
                continue;
            }
            measured.Mark(Phase.Steering);
            if (navigation != null)
            {
                if (hasClearShot && offset.X * offset.X + offset.Z * offset.Z <= stop * stop)
                {
                    measured.Hold();
                    if (steerMelee) melee.ResetSidestep(i);
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
                Vector2 start = ObstacleField.Xz(units.Position[i]), goal = ObstacleField.Xz(destination);
                var cruiseOwner = distantInfantryPursuit && !firingPoint &&
                    navigation.CruiseMatchesField(units.Type[i], movementField) ? cruise : null;
                RouteSteeringStatus routeStatus = default;
                bool cruising = cruiseOwner != null && navigation.TryCruise(i, target, start, goal, cruiseOwner, out routeStatus);
                long geometryBefore = canSchedule && deep != null ? deep.CorridorGeometry : -1;
                Vector2 waypoint = cruising ? goal : navigation.Steer(i, units.Type[i], start, goal,
                    hasTarget || liveRoute && finalWaypoint ? stop : 0f, out detouring, out routeCorner,
                    out routeStatus, firingPoint, pursuit: hasTarget && !hasOrder && !liveRoute ? units : null,
                    pursuitTarget: target, cruise: cruiseOwner, horizon: canReuseHorizon ? scheduled : null);
                if (canSchedule)
                {
                    navigation.ScheduleGuidance(i, target, unitType, start, goal, routeStatus.Outcome, scheduled, geometryBefore);
                    scheduledMove = true;
                    retainDuringRecovery = scheduled.UseSafeWindow && navigation.HasDirectHorizon(i);
                }
                directMarch = marchCandidate && (routeStatus.Outcome == RouteOutcome.Direct ||
                    brain != null && routeStatus.Outcome == RouteOutcome.Following);
                measured.Route(routeStatus.Outcome);
                if (!firingPoint && weaponAwareApproaches && rangedCombat && hasTarget && !inside && !units.IsAirborne(target))
                    units.Engagement?.ObservePursuit(i, target, routeStatus.Outcome);
                if (firingPoint) units.Engagement?.ObserveFiringRoute(units, i, target, ObstacleField.Xz(destination), routeStatus.Outcome);
                if (detouring)
                {
                    if (steerMelee) melee.ResetSidestep(i);
                    if (hasClearShot)
                    {
                        measured.Hold();
                        units.MoveSpeed[i] = 0f;
                        continue;
                    }
                    offset = new Vector3(waypoint.X - units.Position[i].X, 0f, waypoint.Y - units.Position[i].Z);
                    stop = 0f;
                }
            }
        IntegrateMovement:
            measured.Mark(Phase.Direction);
            offset.Y = 0f;
            bool marchingInLane = movementMode && offset.Z == 0f;
            float distance = marchingInLane ? Mathf.Abs(offset.X) : offset.Length();
            bool finishingRoute = followRoute && finalWaypoint && !detouring && distance <= stop + OpeningArrivalMargin;
            if (distance <= stop || finishingRoute)
            {
                if (hasClearShot) measured.Hold();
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
            measured.Request();
            bool keepMoving = routeCorner || (passingWaypoint && !detouring);
            float remaining = distance - stop;
            bool skipSurface = neutralSurface && scheduled?.UseSafeWindow == true;
            float topSpeed = skipSurface ? type.Speed : units.TravelSpeed(i, type, preparedSurfaces);
            if (skipSurface && horizon != null) horizon.SurfaceLookupsAvoided++;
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
            Vector3 directHeading = direction;
            measured.Mark(Phase.Sidestep);
            if (steerMelee)
            {
                if (!detouring && distance > stop + 0.10f)
                {
                    bool sample = (i & (MovementProfile.SampleStride - 1)) == samplePhase;
                    long start = sample ? Stopwatch.GetTimestamp() : 0;
                    using (deep?.Attribute(Caller.Melee) ?? default)
                        direction = melee.Steer(units, grid, movementField, i, direction, type.Footprint, travel, units.MaximumTravelSpeed * dt);
                    if (sample)
                    {
                        profile.SidestepTicks += Stopwatch.GetTimestamp() - start;
                        profile.SidestepCalls++;
                        if (direction == Vector3.Zero) profile.BlockedSidesteps++;
                    }
                }
                else melee.ResetSidestep(i);
                if (!retainDuringRecovery && (distantInfantryPursuit || scheduledMove) && (direction == Vector3.Zero || melee.IsStalledOrSidestepping(i)))
                    navigation?.StopCruise(i, cruise, HorizonCapture.ExitReason.Sidestep);
                if (direction == Vector3.Zero)
                {
                    units.MoveSpeed[i] = 0f;
                    continue;
                }
            }
            measured.Mark(Phase.Facing);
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
            measured.Mark(Phase.Slope);
            float slopeFactor = flatGround ? 1f : units.SlopeSpeedFactor(i, type, ObstacleField.Xz(direction), preparedGradients);
            travel = Mathf.Min(speed * dt * slopeFactor, remaining) * headingFactor;
            Vector3 next = units.Position[i] + direction * travel;
            measured.Mark(Phase.Clip);
            bool clipped = false;
            if (movementField != null)
            {
                Vector2 from = ObstacleField.Xz(units.Position[i]);
                Vector2 desired = ObstacleField.Xz(next);
                Vector2 safe = retainDuringRecovery && scheduled.UseSafeWindow &&
                    navigation.CoversHorizonStep(i, desired, scheduled.CruiseTick)
                    ? scheduled.AcceptHorizonStep(movementField, from, desired, type.Footprint)
                    : movementField.ClipMove(from, desired, type.Footprint, experiments, unitType);
                if (safe != desired)
                {
                    clipped = true;
                    if (distantInfantryPursuit || scheduledMove) navigation?.StopCruise(i, cruise, HorizonCapture.ExitReason.Clip);
                    if (coreMove && direction == directHeading && safe == from) core.ObstructCoreInstruction(i);
                    measured.Clip(safe == from);
                    travel = from.DistanceTo(safe);
                    speed = travel / (dt * slopeFactor);
                    next.X = safe.X;
                    next.Z = safe.Y;
                }
            }
            measured.Mark(Phase.Apply);
            if (!movementMode) units.MoveSpeed[i] = !keepMoving && travel >= remaining ? 0f : speed;
            if (voluntaryMovement != null && travel > 0.00001f && (type.Ranged || travel >= advanceSpeed * dt * slopeFactor * 0.5f))
                voluntaryMovement[i] = 1;
            // Combat owns robot Circle facing when close enough to swing.
            bool turnCircle = units.CircleUsesFacing && (!hasTarget || detouring ||
                next.DistanceSquaredTo(destination) > (stop + 0.35f) * (stop + 0.35f));
            if (travel > 0.00001f && (type.Shape != UnitShape.Circle || turnCircle) && !type.Outline.IsDreadnaught)
                SoldierFacing.Turn(units, i, new Vector2(direction.X, direction.Z), turnSteps[units.Type[i]]);
            Vector2 adjusted = ApplyMovementEffects(units, i, type, ObstacleField.Xz(units.Position[i]),
                ObstacleField.Xz(next), dt, barricades, wrecks, forestCrushing, measured);
            bool slowedByBarricade = directMarch && adjusted != ObstacleField.Xz(next);
            next.X = adjusted.X;
            next.Z = adjusted.Y;
            measured.Mark(Phase.Apply);
            if (scheduledMove && !retainDuringRecovery && next == units.Position[i]) navigation.StopCruise(i, scheduled, HorizonCapture.ExitReason.Progress);
            if (deep != null && next != units.Position[i]) measured.Moved();
            if (coreMove && !hasTarget && adjusted != ObstacleField.Xz(units.Position[i]))
                core.RecordCoreDeadMovement(units, target);
            units.Position[i] = next;
            if (flatGround && scheduled.UseSafeWindow && next.Y == 0f)
            {
                if (horizon != null) horizon.FlatGroundingMarksAvoided++;
            }
            else units.Grounding?.MarkMoved(i);
            units.Dirty[i] = true;
            if (directMarch && hasTarget && type.Shape == UnitShape.Circle && !type.Ranged &&
                (!detouring || navigation.HasBrainWaypoint(i)) &&
                (brain == null || !type.Trample.Enabled && !type.HasBeam && !type.Outline.IsDreadnaught &&
                    catalog.IndependentPrimary(unitType) == null) &&
                !clipped && !slowedByBarricade && direction == directHeading && topSpeed == type.Speed &&
                type.Speed > 0f && units.MoveSpeed[i] == type.Speed &&
                !units.IsAirborne(target) && units.Type[target] != RuntimeUnitCatalog.Dreadnaught &&
                melee?.IsStalledOrSidestepping(i) != true &&
                OutsideMarchContact(units, target, ObstacleField.Xz(next), type, separationGap, marchContactPadding) &&
                (brain == null || !BrainNearEnemies(units, grid, i, next, type, separationGap, marchContactPadding + maxTravelStep)))
            {
                const int interval = MovementExperiments.MarchLeg.BrainTicks;
                int lifetime = brain == null ? MovementExperiments.MarchLeg.MaxTicks - (i & 3) :
                    interval - (marchTick % interval + interval - i % interval) % interval;
                marchLegs[i] = new MovementExperiments.MarchLeg(ObstacleField.Xz(direction), target,
                    marchTick + lifetime, marchTick, brain == null ? default : ObstacleField.Xz(destination),
                    Navigating: detouring, Active: brain != null);
                navigation?.StopCruise(i, scheduled, HorizonCapture.ExitReason.March);
                march.RecordMarchIssue();
            }
        }
    }

    private static bool OutsideCruiseContact(Vector2 start, Vector2 goal, float reach)
    {
        float threshold = reach + CruiseContactBuffer;
        return start.DistanceSquaredTo(goal) > threshold * threshold;
    }
}
