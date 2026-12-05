// Fixed-capacity projectile pool with swept arrow and explosive shell impacts.
using Godot;

namespace MassiveRts;

public sealed class ProjectileSystem
{
    public readonly Vector3[] Position, Direction;
    public readonly int[] Type;
    private readonly Vector3[] origin, displacement;
    private readonly float[] elapsed, duration, arc, damage;
    private readonly byte[] sourceFaction;
    private int[] attackers;
    private WeaponHitExtras[] weaponExtras;
    private readonly int[] damageTypes;
    private readonly float[] forestDeflection;
    private uint shotRandom = 0x9E3779B9u;
    private StructureHealth[] structureTargets, firingTowers;
    private StructureShieldDomes.Dome[] deflected;
    // Allocated only when a short-barrel static weapon fires.
    private ObstacleRectangle?[] firingFootprints;
    private readonly ProjectileCatalog catalog;
    private readonly float lifetime;
    public int Count { get; private set; }
    public int Dropped { get; private set; }
    public bool Dirty { get; set; }
    // Optional presentation sink; null outside close-zoom enabled battle frames.
    internal System.Action<Vector3, float> DamageNumbers { get; set; }
    internal event System.Action<Vector3, int> ShotLaunched;
    internal event System.Action<Vector3, int> FlightSmokePuff;
    private float[] smokeDistance;
    internal event System.Action<Vector3, Vector3, float> ShellCasingRequested;
    internal void EmitShellCasing(Vector3 port, Vector3 outward, float scale) =>
        ShellCasingRequested?.Invoke(port, outward, scale);
    internal event System.Action<Vector3, float, SmokeVisual?> MuzzleSmokeRequested;
    internal void EmitMuzzleSmoke(Vector3 muzzle, float scale, SmokeVisual? style = null) => MuzzleSmokeRequested?.Invoke(muzzle, scale, style);
    internal event System.Action<Vector3, Vector3, byte, float> PrismBeamFired;
    internal void EmitPrismBeam(Vector3 from, Vector3 to, byte faction, float seconds) =>
        PrismBeamFired?.Invoke(from, to, faction, seconds);
    internal event System.Action SustainedBeamFrameStarted, SustainedBeamFrameEnded;
    internal event System.Action<Vector3, Vector3, byte, SustainedBeamVisual, bool> SustainedBeamDrawn;
    internal void BeginSustainedBeamFrame() => SustainedBeamFrameStarted?.Invoke();
    internal void EndSustainedBeamFrame() => SustainedBeamFrameEnded?.Invoke();
    internal void EmitSustainedBeam(Vector3 from, Vector3 to, byte faction, SustainedBeamVisual style, bool impact) =>
        SustainedBeamDrawn?.Invoke(from, to, faction, style, impact);
    // Visuals read the source team without exposing mutable projectile pool arrays.
    public byte FactionAt(int index) => sourceFaction[index];

    // The trail uses the same parabola as flight, evaluated backward from the current pose.
    internal Color TrailCurveAt(int index, float seconds)
    {
        float fraction = Mathf.Min(elapsed[index], seconds) / duration[index];
        Vector3 backward = -Direction[index] * fraction;
        return new Color(backward.X, backward.Y, backward.Z, 4f * arc[index] * fraction * fraction);
    }

    internal float AgeAt(int index) => elapsed[index];
    internal Vector3 MuzzleAt(int index) => origin[index];

    public ProjectileSystem(int capacity, ProjectileCatalog catalog, float lifetime)
    {
        this.catalog = catalog;
        this.lifetime = lifetime;
        Position = new Vector3[capacity]; Direction = new Vector3[capacity];
        origin = new Vector3[capacity]; displacement = new Vector3[capacity];
        elapsed = new float[capacity]; duration = new float[capacity]; arc = new float[capacity];
        damageTypes = new int[capacity];
        forestDeflection = new float[capacity];
        damage = new float[capacity]; Type = new int[capacity]; sourceFaction = new byte[capacity];
    }

    public void Fire(int shooter, int victim, UnitState units)
    {
        ref readonly UnitStats type = ref units.Catalog[units.Type[shooter]];
        if (type.HasBeam) return;
        Vector3 aim = UnitAim(units, shooter, victim, PrimaryProjectile(units, shooter, type));
        Launch(shooter, units, aim, type, intendedUnit: victim);
    }

    // Only already-authored indirect explosive primary weapons accept terrain targets.
    internal static bool CanBombard(UnitState units, int id)
    {
        ref readonly var type = ref units.Catalog[units.Type[id]];
        if (!type.Ranged || type.HasBeam || type.Outline.IsDreadnaught) return false;
        int projectile = PrimaryProjectile(units, id, type);
        if (projectile < 0) return false;
        var flight = units.Catalog.Projectiles.Flight(projectile);
        return flight.ObstacleFire == ObstacleFireMode.IndirectFire && flight.ExplosionRadius > 0;
    }

    internal bool FireAtGround(int shooter, UnitState units, Vector3 aim) =>
        CanBombard(units, shooter) && Launch(shooter, units, aim, units.Catalog[units.Type[shooter]]);

    private static int PrimaryProjectile(UnitState units, int shooter, in UnitStats type)
    {
        byte unitType = units.Type[shooter];
        if (units.Catalog.IndependentPrimary(unitType) is PrimaryTurret turret) return turret.Weapon.Projectile;
        var mounts = units.Catalog.PrimaryRockets(unitType);
        return mounts.Length == 0 ? type.ProjectileType : mounts[units.RocketMountIndex(shooter)].Projectile;
    }

    private static Vector3 UnitAim(UnitState units, int shooter, int target, int projectile)
    {
        Vector3 aim = units.Position[target];
        if (units.Catalog.Projectiles.Flight(projectile).ExplosionRadius <= 0f || units.Type[shooter] == RuntimeUnitCatalog.Tank || units.Type[shooter] == RuntimeUnitCatalog.LightTank || units.Type[shooter] == RuntimeUnitCatalog.TankDestroyer)
            aim.Y += units.Catalog[units.Type[target]].Height * 0.5f;
        return aim;
    }

    // Pursuit checks only in-range targets. Launch still checks the final shot after aiming.
    internal static bool HasTerrainSight(UnitState units, int shooter, int target, in UnitStats type)
    {
        if (units.Grounding?.Field is not { HasElevation: true } terrain) return true;
        if (type.HasBeam) return HasBeamSight(units, shooter, target, type, null);
        int projectile = PrimaryProjectile(units, shooter, type);
        if (units.Catalog.Projectiles.Flight(projectile).ObstacleFire == ObstacleFireMode.IndirectFire) return true;

        Vector3 muzzle = units.Position[shooter] + Vector3.Up * (type.Height * 0.5f);
        byte unitType = units.Type[shooter];
        if (units.Catalog.IndependentPrimary(unitType) is PrimaryTurret turret)
            muzzle = PrimaryTurretPose(units, shooter, turret) * turret.Muzzle;
        else
        {
            var mounts = units.Catalog.PrimaryRockets(unitType);
            if (mounts.Length > 0)
                muzzle += RocketMuzzleOffset(units.Facing[shooter], type.Shape, mounts[units.RocketMountIndex(shooter)].Pose);
        }
        return !TerrainBlocksShot(terrain, muzzle, UnitAim(units, shooter, target, projectile) - muzzle);
    }

    internal static bool HasBeamSight(UnitState units, int shooter, int target, in UnitStats type, ObstacleField sight) =>
        type.SustainedBeam.Enabled ? SustainedBeamCombat.HasClearAimFrom(units, units.Position[shooter], target, type, sight)
            : PrismLanceCombat.HasClearAim(units, shooter, target, type, sight);

    internal static bool UsesIndirectPrediction(UnitState units, int shooter, in UnitStats type) =>
        !type.HasBeam &&
        units.Catalog.Projectiles.Flight(PrimaryProjectile(units, shooter, type)).ObstacleFire == ObstacleFireMode.IndirectFire;

    // Predict a stationary shot from a terrain-grounded position. Launch still
    // validates the real pose, trajectory and combat state when the shot fires.
    internal static bool CanFireFrom(UnitState units, int shooter, int target, in UnitStats type,
        Vector3 from, ObstacleField sight, float obstacleHeight, bool eligibilityChecked = false)
    {
        Vector3 to = units.Position[target];
        Vector3 offset = to - from;
        units.Engagement?.CountVisibility();
        if (!eligibilityChecked && !CanPlanShotAt(units, shooter, target, type, from, offset)) return false;
        bool fast = units.EngagementFastPaths;
        bool current = fast && from == units.Position[shooter];
        if (type.HasBeam)
        {
            if (!type.SustainedBeam.Enabled && fast && OpenShotGeometry(units, sight) && from.Y >= 0f && to.Y >= 0f)
            {
                units.Engagement?.CountFastPath();
                return true;
            }
            // A side muzzle can have a clear ray even when the hull centerline is blocked.
            if (!type.SustainedBeam.SecondMuzzle.HasValue && CenterBlocked()) return false;
            if (units.Grounding?.Field != null) units.Engagement?.CountTerrain();
            return type.SustainedBeam.Enabled ? SustainedBeamCombat.HasClearAimFrom(units, from, target, type, sight)
                : PrismLanceCombat.HasClearAimFrom(units, from, target, type, sight);
        }

        byte unitType = units.Type[shooter];
        int projectile = PrimaryProjectile(units, shooter, type);
        var flight = units.Catalog.Projectiles.Flight(projectile);
        bool indirect = flight.ObstacleFire == ObstacleFireMode.IndirectFire;
        if (fast && !indirect && OpenShotGeometry(units, sight))
        {
            units.Engagement?.CountFastPath();
            return true;
        }
        if (!indirect && CenterBlocked()) return false;

        Vector3 aim = UnitAim(units, shooter, target, projectile);
        Vector3 muzzle = from + Vector3.Up * (type.Height * .5f);
        var primary = units.Catalog.IndependentPrimary(unitType);
        var mounts = units.Catalog.PrimaryRockets(unitType);
        bool turretMounted = primary.HasValue;
        Vector2 heading = default;
        if (!fast || turretMounted || mounts.Length > 0 || type.Outline.IsChevron)
        {
            heading = ObstacleField.Xz(offset).Normalized();
            if (heading == Vector2.Zero) heading = units.Facing[shooter];
        }
        if (primary is PrimaryTurret turret)
        {
            muzzle = TurretAiming.Mount(from, heading, type, turret.Weapon.Pose.Origin);
            float yaw = TurretAiming.Yaw(ObstacleField.Xz(to - muzzle));
            muzzle += TurretAiming.Rotation(yaw) * turret.Muzzle;
        }
        else
        {
            if (mounts.Length > 0)
                muzzle += RocketMuzzleOffset(heading, type.Shape, mounts[units.RocketMountIndex(shooter)].Pose);
            else if (type.Outline.IsChevron)
                muzzle = ArtilleryMuzzle(from, heading, type);
        }

        if (indirect)
        {
            var cover = sight?.WithoutDenseForest;
            if (!units.EngagementIndirectArcPrediction)
                return ClearIndirectChord(units, flight, muzzle, aim, cover, obstacleHeight);
            if (units.Engagement?.AlternativesEnabled == true && flight.ArcHeight >= 0f && flight.ArcHeightPerDistance >= 0f &&
                ClearIndirectChord(units, flight, muzzle, aim, cover, obstacleHeight)) return true;
            return ClearIndirectApproach(units, flight, muzzle, aim, cover, obstacleHeight);
        }

        Vector3 coverAim = to + Vector3.Up * (units.Catalog[units.Type[target]].Height * .5f);
        if (turretMounted && sight?.BlocksSight(muzzle, coverAim) == true) return false;
        Vector3 coverStart = turretMounted ? muzzle : from + Vector3.Up * (type.Height * .5f);
        if (units.Trenches is { } trenches)
        {
            bool blocked = trenches.BlocksFire(coverStart, coverAim, out bool queriedTerrain);
            if (queriedTerrain) units.Engagement?.CountTerrain();
            if (blocked) return false;
        }
        if (units.Grounding?.Field is not { HasElevation: true } terrain) return true;
        units.Engagement?.CountTerrain();
        return !TerrainBlocksShot(terrain, muzzle, aim - muzzle);

        bool CenterBlocked() => sight != null &&
            (current && units.BlockedSight != null
                ? units.BlockedSight.BlocksExactly(units, shooter, target, sight)
                : sight.BlocksSight(from, to));
    }

    // An immediate hold proof for ordinary shots on geometry with no cover or relief.
    internal static bool CanHoldOpenShot(UnitState units, int shooter, int target, in UnitStats type, ObstacleField sight)
    {
        if (!units.EngagementFastPaths || !OpenShotGeometry(units, sight)) return false;
        Vector3 from = units.Position[shooter], to = units.Position[target];
        if (type.SustainedBeam.Enabled) return false;
        if (type.PrismBeam.Enabled ? from.Y < 0f || to.Y < 0f :
            units.Catalog.Projectiles.Flight(PrimaryProjectile(units, shooter, type)).ObstacleFire == ObstacleFireMode.IndirectFire)
            return false;
        if (!CanPlanShotAt(units, shooter, target, type, from, to - from)) return false;
        units.Engagement?.CountFastPath();
        return true;
    }

    private static bool OpenShotGeometry(UnitState units, ObstacleField sight) =>
        (sight?.RectangleCount ?? 0) == 0 && units.Trenches == null && units.Grounding?.Field?.HasElevation != true;

    internal static bool CanPlanShotAt(UnitState units, int shooter, int target, in UnitStats type, Vector3 from, Vector3 offset)
    {
        float reach = units.RangedReach(shooter, from, type);
        return units.IsCombatant(target) && !units.IsAirborne(target) &&
            ObstacleField.Xz(offset).LengthSquared() >= type.MinimumFireRange * type.MinimumFireRange &&
            offset.LengthSquared() <= reach * reach && units.CanDetectGroundTarget(from, target) && !units.InDenseForest(from);
    }

    // The chord under the nominal arc is a conservative planning test.
    // Actual artillery still uses the live projectile trajectory and collision.
    private static bool ClearIndirectChord(UnitState units, in ProjectileFlight flight,
        Vector3 muzzle, Vector3 aim, ObstacleField cover, float obstacleHeight)
    {
        Vector3 path = aim - muzzle;
        bool explosive = flight.ExplosionRadius > 0f;
        if (flight.BlocksOnObstacles && cover != null &&
            (explosive ? cover.AirborneHit(muzzle, path, obstacleHeight) < .9999f : cover.BlocksSight(muzzle, aim)))
            return false;
        if (units.Grounding?.Field is not { } terrain ||
            (!explosive && units.Trenches?.MayCross(muzzle, aim) != true)) return true;
        if (!terrain.HasElevation && units.Trenches == null && muzzle.Y > 0f && aim.Y >= 0f) return true;
        units.Engagement?.CountTerrain();
        return !TerrainBlocksShot(terrain, muzzle, path);
    }

    // Sample the nominal projectile arc with a fixed number of swept segments.
    // Runtime still handles dispersion, unit hits, barricades and interception.
    private static bool ClearIndirectApproach(UnitState units, in ProjectileFlight flight,
        Vector3 muzzle, Vector3 aim, ObstacleField cover, float obstacleHeight)
    {
        const int arcSegments = 8;
        Vector3 path = aim - muzzle;
        var terrain = units.Grounding?.Field;
        float arc = Mathf.Min(flight.ArcHeight, ObstacleField.Xz(path).Length() * flight.ArcHeightPerDistance);
        bool explosive = flight.ExplosionRadius > 0f;
        if (!explosive && flight.BlocksOnObstacles && cover?.BlocksSight(muzzle, aim) == true) return false;
        bool checkCover = explosive && flight.BlocksOnObstacles && cover != null;
        bool checkTerrain = terrain != null;
        if (units.EngagementFastPaths)
        {
            checkCover &= (cover?.RectangleCount ?? 0) != 0;
            // A nonnegative arc that starts above flat ground and ends at or
            // above it has no earlier ground contact.
            if (terrain is { HasElevation: false } && units.Trenches == null &&
                muzzle.Y > 0f && aim.Y >= 0f && arc >= 0f) checkTerrain = false;
        }
        if (!checkTerrain && !checkCover)
        {
            if (units.EngagementFastPaths) units.Engagement?.CountFastPath();
            return true;
        }

        Vector3 previous = muzzle;
        for (int i = 1; i <= arcSegments; i++)
        {
            float t = i / (float)arcSegments;
            Vector3 next = muzzle + path * t + Vector3.Up * (4f * arc * t * (1f - t));
            Vector3 segment = next - previous;
            if (checkCover && cover.AirborneHit(previous, segment, obstacleHeight) < .9999f) return false;
            if (checkTerrain && (explosive || units.Trenches?.MayCross(previous, next) == true))
            {
                units.Engagement?.CountTerrain();
                if (TerrainBlocksShot(terrain, previous, segment)) return false;
            }
            previous = next;
        }
        return true;
    }

    private static bool TerrainBlocksShot(TerrainHeightField terrain, Vector3 muzzle, Vector3 path) =>
        terrain.SurfaceHit(muzzle, path, 1f) < 0.9999f;

    internal bool FireAtStructure(int shooter, UnitState units, Vector3 aim, StructureHealth target)
    {
        int index = Count;
        if (!Launch(shooter, units, aim, units.Catalog[units.Type[shooter]], intendedStructure: target)) return false;
        structureTargets ??= new StructureHealth[Position.Length];
        structureTargets[index] = target;
        return true;
    }

    private static Vector3 RocketMuzzleOffset(Vector2 heading, UnitShape shape, Transform3D pose) =>
        MountedRocket.HullBasis(heading, shape) * (pose * MountedRocket.Muzzle);

    private static Vector3 ArtilleryMuzzle(Vector3 from, Vector2 heading, in UnitStats type)
    {
        Vector3 tip = type.Outline.ArtilleryBarrelTip(type.Height);
        return from + new Vector3(-heading.X * tip.Z, type.Height * .5f + tip.Y, -heading.Y * tip.Z);
    }

    private static Transform3D PrimaryTurretPose(UnitState units, int id, in PrimaryTurret turret) =>
        new(TurretAiming.Rotation(units.EnsurePrimaryTurrets().WorldYaw(units, id, turret)),
            TurretAiming.Mount(units, id, turret.Weapon.Pose.Origin));

    internal static bool TurretHasSight(UnitState units, int id, in PrimaryTurret turret, Vector3 aim,
        ObstacleField sight, ObstacleRectangle? target = null)
    {
        if (units.Catalog.Projectiles.Flight(turret.Weapon.Projectile).ObstacleFire == ObstacleFireMode.IndirectFire)
            return true;
        Vector3 muzzle = PrimaryTurretPose(units, id, turret) * turret.Muzzle;
        if (target.HasValue)
        {
            if (sight?.FirstSightHitExcept(muzzle, aim - muzzle, target.Value) < .999f) return false;
        }
        else if (sight?.BlocksSight(muzzle, aim) == true) return false;
        return units.Trenches?.BlocksFire(muzzle, aim) != true;
    }

    private bool Launch(int shooter, UnitState units, Vector3 aim, in UnitStats type,
        int intendedUnit = -1, StructureHealth intendedStructure = null)
    {
        bool againstStructure = intendedStructure != null;
        if (type.HasBeam) return false;
        if (units.InDenseForest(units.Position[shooter])) return false;
        var mounts = units.Catalog.PrimaryRockets(units.Type[shooter]);
        int projectile = type.ProjectileType;
        float shotDamage = type.Damage;
        int damageType = type.DamageType;
        var extras = units.Catalog.WeaponExtras(units.Type[shooter]);
        Vector3 muzzle = units.Position[shooter] + Vector3.Up * (type.Height * 0.5f);
        var primary = units.Catalog.IndependentPrimary(units.Type[shooter]);
        Transform3D turretPose = default;
        if (primary is PrimaryTurret turret)
        {
            turretPose = PrimaryTurretPose(units, shooter, turret);
            muzzle = turretPose * turret.Muzzle;
            projectile = turret.Weapon.Projectile;
            shotDamage = turret.Weapon.Damage;
            damageType = turret.Weapon.DamageType;
            extras = turret.Weapon.Extras;
        }
        else if (mounts.Length > 0)
        {
            var mount = mounts[units.RocketMountIndex(shooter)];
            muzzle += RocketMuzzleOffset(units.Facing[shooter], type.Shape, mount.Pose);
            projectile = mount.Projectile;
            shotDamage = mount.Damage;
            damageType = mount.DamageType;
            extras = mount.Extras;
        }
        else if (type.Outline.IsChevron)
            muzzle = ArtilleryMuzzle(units.Position[shooter], units.Facing[shooter], type);
        var definition = units.Catalog.Definition(units.Type[shooter]);
        float spread = Mathf.Clamp(definition.AimSpreadDegrees, 0f, 15f);
        if (spread > 0f && !againstStructure)
            aim = muzzle + (aim - muzzle).Rotated(Vector3.Up, Mathf.DegToRad(spread * (NextShotRoll() * 2f - 1f)));
        int slot = Count;
        bool launched = LaunchFrom(muzzle, aim, units.Faction[shooter], projectile,
            (againstStructure ? type.AgainstStructures(shotDamage) : type.AgainstUnits(shotDamage)) * units.DamageMultiplier(shooter),
            damageType, attacker: shooter,
            groundUnits: units, intendedUnit: intendedUnit, intendedStructure: intendedStructure,
            extras: extras,
            extraScale: extras.Secondary > 0f
                ? (againstStructure ? type.AgainstStructures(1f) : type.AgainstUnits(1f)) * units.DamageMultiplier(shooter) : 1f,
            impactDispersionRadius: definition.ImpactDispersionRadius);
        if (launched)
        {
            units.RevealFromTrench(shooter);
            if ((units.Type[shooter] == RuntimeUnitCatalog.Tank || units.Type[shooter] == RuntimeUnitCatalog.LightTank || units.Type[shooter] == RuntimeUnitCatalog.TankDestroyer) && MuzzleSmokeRequested != null)
            {
                Vector2 heading = units.Facing[shooter];
                Vector3 lateral = new(-heading.Y, 0f, heading.X);
                Vector3 smokeBase = units.Position[shooter] -
                    new Vector3(heading.X, 0f, heading.Y) * (type.Outline.RadiusZ * .38f);
                Vector3 trackOffset = lateral * (type.Outline.RadiusX * .55f);
                EmitMuzzleSmoke(units.OnTerrain(smokeBase + trackOffset) + Vector3.Up * .18f, .85f, units.Catalog.WeaponSmoke(units.Type[shooter]));
                EmitMuzzleSmoke(units.OnTerrain(smokeBase - trackOffset) + Vector3.Up * .18f, .85f, units.Catalog.WeaponSmoke(units.Type[shooter]));
            }
        }
        if (launched && !againstStructure)
            forestDeflection[slot] = Mathf.Clamp(definition.ForestDeflectionChance, 0f, 1f);
        if (launched && (primary?.EjectCasings ?? definition.EjectShellCasings) && ShellCasingRequested != null &&
            units.EffectLod?.AllowsEmission(units.Type[shooter], UnitCosmeticEffect.ShellCasing) != false)
        {
            if (primary is PrimaryTurret mounted)
                EmitShellCasing(turretPose * mounted.CasingPort,
                    turretPose.Basis * new Vector3(1f, 0f, .25f), mounted.CasingScale);
            else
            {
                // Generic ground-unit fallback: receiver side, not the muzzle.
                Vector3 forward = aim - muzzle;
                forward.Y = 0f;
                forward = forward.Normalized();
                if (forward.LengthSquared() > 0.001f)
                {
                    Vector3 side = forward.Cross(Vector3.Up);
                    Vector3 port = units.Position[shooter] + Vector3.Up * (type.Height * 0.70f)
                        + side * Mathf.Clamp(type.Outline.RadiusX * 0.8f, 0.12f, 2f);
                    EmitShellCasing(port, side - forward * 0.25f, definition.ShellCasingScale);
                }
            }
        }
        if (launched && mounts.Length > 1) units.AdvanceRocketMount(shooter, mounts.Length);
        return launched;
    }

    internal float FlightSpeed(int type) => catalog.Flight(type).Speed;

    internal bool LaunchFrom(Vector3 muzzle, Vector3 aim, byte faction, int projectileType, float amount, int damageType, ObstacleRectangle? firingFootprint = null, StructureHealth firingTower = null, int attacker = -1,
        UnitState groundUnits = null, int intendedUnit = -1, StructureHealth intendedStructure = null,
        WeaponHitExtras extras = default, float extraScale = 1f, float impactDispersionRadius = 0f,
        TerrainHeightField impactTerrain = null)
    {
        if (amount <= 0f && !extras.HasContactPayload) return false;
        if (Count == Position.Length) { Dropped++; return false; }
        ProjectileFlight flight = catalog.Flight(projectileType);
        if (flight.ObstacleFire == ObstacleFireMode.IndirectFire &&
            float.IsFinite(impactDispersionRadius) && impactDispersionRadius > 0f)
        {
            float angle = NextShotRoll() * Mathf.Tau;
            float radius = Mathf.Min(impactDispersionRadius, 5f) * Mathf.Sqrt(NextShotRoll());
            aim.X += Mathf.Cos(angle) * radius;
            aim.Z += Mathf.Sin(angle) * radius;
            aim.Y = (impactTerrain ?? groundUnits?.Grounding?.Field)?.At(aim.X, aim.Z) ?? aim.Y;
        }
        Vector3 path = aim - muzzle;
        bool directGroundFire = groundUnits != null && flight.ObstacleFire == ObstacleFireMode.RequiresDirectLineOfSight;
        // Test the actual muzzle-to-aim line before accepting any direct ground shot.
        if (directGroundFire && groundUnits.Grounding?.Field is { HasElevation: true } terrain &&
            TerrainBlocksShot(terrain, muzzle, path))
            return false;

        int i = Count++;
        if (smokeDistance != null) smokeDistance[i] = 0f;
        if (attacker >= 0) attackers ??= new int[Position.Length];
        if (attackers != null) attackers[i] = attacker + 1;
        if (firingFootprint.HasValue) firingFootprints ??= new ObstacleRectangle?[Position.Length];
        if (firingFootprints != null) firingFootprints[i] = firingFootprint;
        if (firingTower != null) firingTowers ??= new StructureHealth[Position.Length];
        if (firingTowers != null) firingTowers[i] = firingTower;
        origin[i] = Position[i] = muzzle;
        displacement[i] = path;
        float distance = path.Length();
        float horizontal = new Vector2(path.X, path.Z).Length();
        arc[i] = Mathf.Min(flight.ArcHeight, horizontal * flight.ArcHeightPerDistance);
        duration[i] = Mathf.Max(0.0001f, distance / flight.Speed);
        elapsed[i] = 0;
        Direction[i] = path + Vector3.Up * (4f * arc[i]);
        // Snapshot direct-fire damage before flight, including any subsequent splash.
        if (directGroundFire && attacker >= 0)
        {
            float elevation = intendedStructure != null ? ElevationCombat.AgainstStructure(groundUnits, attacker, intendedStructure)
                : intendedUnit >= 0 ? ElevationCombat.AgainstUnit(groundUnits, attacker, intendedUnit) : 1f;
            amount *= elevation;
            extraScale *= elevation;
        }
        if (extras.Enabled) weaponExtras ??= new WeaponHitExtras[Position.Length];
        if (weaponExtras != null) weaponExtras[i] = extras with { Secondary = extras.Secondary * extraScale };
        damage[i] = amount;
        forestDeflection[i] = 0f;
        damageTypes[i] = damageType;
        Type[i] = projectileType;
        sourceFaction[i] = faction;
        Dirty = true;
        ShotLaunched?.Invoke(muzzle, projectileType);
        return true;
    }

    public void Step(UnitState units, SpatialGrid grid, BenchmarkConfig config, float dt, float separationPadding, ObstacleField obstacles = null, ShockwaveRenderer rings = null)
    {
        if (Count == 0) return;
        Dirty = true;
        float movementPadding = units.MaximumTravelSpeed * dt + separationPadding;
        for (int i = Count - 1; i >= 0; i--)
        {
            float endTime = Mathf.Min(duration[i], lifetime);
            elapsed[i] = Mathf.Min(elapsed[i] + dt, endTime);
            float t = elapsed[i] / duration[i];
            Vector3 next = origin[i] + displacement[i] * t + Vector3.Up * (4f * arc[i] * t * (1f - t));
            Vector3 segment = next - Position[i];
            ProjectileFlight flight = catalog.Flight(Type[i]);
            bool indirect = flight.ObstacleFire == ObstacleFireMode.IndirectFire;
            var flightSight = indirect ? obstacles?.WithoutDenseForest :
                flight.BlocksOnObstacles ? obstacles : obstacles?.DenseForestSight;
            if (deflected?[i] is { } deflectingDome)
            {
                if (elapsed[i] >= endTime)
                {
                    EmitFlightSmoke(i, next);
                    DomeBurst(i, units, grid, movementPadding, rings, flight, next, deflectingDome);
                    Remove(i);
                }
                else { EmitFlightSmoke(i, next); Position[i] = next; }
                continue;
            }

            var barricades = units.Barricades;
            float barricadeHit = float.PositiveInfinity;
            Vector2I? barricade = barricades?.FirstProjectileHit(sourceFaction[i], Position[i], segment, out barricadeHit);
            var dome = units.StructureDomes.FirstHit(sourceFaction[i], Position[i], segment, out float domeHit);
            if (structureTargets?[i] is StructureHealth structure)
            {
                if (structure.Destroyed)
                {
                    Remove(i);
                    continue;
                }
                float wall = flight.BlocksOnObstacles || !indirect
                    ? flightSight?.FirstSightHitExcept(Position[i], segment, structure.Area) ?? 1f : 1f;
                if (barricade is { } wallCell && barricadeHit <= wall && barricadeHit < domeHit)
                {
                    EmitFlightSmoke(i, Position[i] + segment * Mathf.Clamp(barricadeHit, 0f, 1f));
                    barricades.Damage(wallCell, damage[i]);
                    Remove(i);
                    continue;
                }
                if (dome != null && domeHit <= wall)
                {
                    Intercept(i, units, grid, movementPadding, rings, flight, segment, domeHit, dome);
                    continue;
                }
                if (wall < 1f)
                {
                    EmitFlightSmoke(i, Position[i] + segment * Mathf.Clamp(wall, 0f, 1f));
                    Remove(i);
                    continue;
                }
                if (elapsed[i] >= duration[i])
                {
                    float before = structure.Health;
                    var extras = weaponExtras?[i] ?? default;
                    units.WeaponHit(structure, damage[i], damageTypes[i], extras, source: firingTowers?[i]);
                    if (DamageNumbers != null && structure.Health < before)
                        DamageNumbers(next, before - structure.Health);
                    Vector3 ground = next;
                    ground.Y = units.Grounding?.Field?.At(next.X, next.Z) ?? 0f;
                    var visual = catalog.ImpactVisuals(Type[i]);
                    if (visual.ShowExplosion)
                        rings?.EmitImpact(ground, flight.ExplosionRadius, visual.Ring, next, sourceFaction[i],
                            structureChips: structure.Health < before, burst: visual.Burst);
                    rings?.EmitProjectileGroundImpact(ground, flight.ExplosionRadius, units.Grounding?.Field, visual);
                }
            }
            else if (flight.ExplosionRadius > 0f)
            {
                if (ImpactShell(i, units, grid, config, movementPadding, flightSight, rings, flight, segment, dome, domeHit, barricade, barricadeHit))
                    continue;
            }
            else
            {
                float wallHit = float.PositiveInfinity;
                bool blocked;
                if (firingFootprints?[i] is ObstacleRectangle own)
                {
                    float end = flight.BlocksOnObstacles || !indirect
                        ? flightSight?.FirstSightHitExcept(Position[i], segment, own) ?? 1f : 1f;
                    end = PiercingBeam.ClipTerrain(units.Grounding?.Field, Position[i], segment, end);
                    blocked = end < 1f;
                    if (blocked) wallHit = end;
                }
                else
                    blocked = flightSight != null && (flight.BlocksOnObstacles || !indirect) &&
                        flightSight.FirstHit(ObstacleField.Xz(Position[i]), ObstacleField.Xz(next), 0f, out wallHit);
                if (firingFootprints?[i] == null && units.Trenches is { } trenches &&
                    trenches.MayCross(Position[i], next))
                {
                    float terrainHit = units.Grounding?.Field.SurfaceHit(Position[i], segment, 1f) ?? float.PositiveInfinity;
                    if (terrainHit < wallHit) { wallHit = terrainHit; blocked = true; }
                }
                float contactFraction = wallHit;
                int victim = wallHit > 0f
                    ? grid.FirstProjectileHit(units, sourceFaction[i], Position[i], segment, config.ProjectileHitRadius, movementPadding, out contactFraction, wallHit,
                        config.UseHeightAwareProjectileCollision ? config.ProjectileVerticalTolerance : null)
                    : -1;
                if (barricade is { } lightWall && barricadeHit <= wallHit && barricadeHit < domeHit &&
                    (victim < 0 || barricadeHit <= contactFraction))
                {
                    barricades.Damage(lightWall, damage[i]);
                    Remove(i);
                    continue;
                }
                if (dome != null && domeHit <= wallHit && (victim < 0 || domeHit <= contactFraction))
                {
                    Intercept(i, units, grid, movementPadding, rings, flight, segment, domeHit, dome);
                    continue;
                }
                if (victim >= 0 || blocked)
                {
                    if (victim >= 0)
                    {
                        var forest = units.Forest;
                        if (forestDeflection[i] > 0f && forest?.Contains(units.Position[victim]) == true &&
                            NextShotRoll() < forestDeflection[i])
                            forest.DropLeaves(units.Position[victim] + Vector3.Up * units.Catalog[units.Type[victim]].Height * 0.65f);
                        else
                        {
                            float before = units.Health[victim];
                            Vector3 ricochetSize = rings != null ? catalog.RicochetSize(Type[i]) : Vector3.Zero;
                            float shieldBefore = ricochetSize != Vector3.Zero ? units.Shields?.Amount(victim) ?? 0f : 0f;
                            var weight = catalog.DomeWeight(Type[i]);
                            if (weight == ProjectileWeight.Heavy)
                                units.WeaponHit(victim, damage[i], damageTypes[i], weaponExtras?[i] ?? default, direction: ObstacleField.Xz(segment), heavyStrength: 1f, attacker: (attackers?[i] ?? 0) - 1, deathImpulse: FlatDeathImpulse(segment), source: firingTowers?[i], skipTierOneWreck: true);
                            else units.WeaponHit(victim, damage[i], damageTypes[i], weaponExtras?[i] ?? default, direction: ObstacleField.Xz(segment), attacker: (attackers?[i] ?? 0) - 1, source: firingTowers?[i],
                                skipTierOneWreck: weight != ProjectileWeight.Light);
                            if (DamageNumbers != null && units.Health[victim] < before &&
                                (units.Faction[victim] == Factions.Blue || !units.InDenseForest(units.Position[victim])))
                                DamageNumbers(Position[i] + segment * Mathf.Clamp(contactFraction, 0f, 1f), before - units.Health[victim]);
                            if (rings != null)
                            {
                                Vector3 contact = Position[i] + segment * Mathf.Clamp(contactFraction, 0f, 1f);
                                ref readonly var target = ref units.Catalog[units.Type[victim]];
                                if (units.Health[victim] < before)
                                    rings.EmitBulletImpact(contact, target.Footprint, catalog.ImpactVisuals(Type[i]).Sparks);
                                else if (shieldBefore > 0f && (units.Shields?.Amount(victim) ?? 0f) < shieldBefore)
                                    rings.EmitShieldRicochet(contact, segment,
                                        units.Position[victim] + Vector3.Up * (target.Height * 0.5f),
                                        Mathf.Max(config.ProjectileHitRadius, target.Footprint),
                                        sourceFaction[i], ricochetSize, catalog.ImpactVisuals(Type[i]).Ricochet);
                            }
                            if (units.Health[victim] <= 0f && firingTowers?[i] is { } tower) tower.Kills++;
                        }
                    }
                    Remove(i);
                    continue;
                }
            }
            EmitFlightSmoke(i, next);
            if (elapsed[i] >= endTime)
            {
                Remove(i);
                continue;
            }
            Position[i] = next;
            Direction[i] = displacement[i] + Vector3.Up * (4f * arc[i] * (1f - 2f * t));
        }
    }

    // =========================================================
    // Resolve the first contact before querying the explosion radius.
    private bool ImpactShell(int index, UnitState units, SpatialGrid grid, BenchmarkConfig config,
        float movementPadding, ObstacleField obstacles, ShockwaveRenderer rings, ProjectileFlight flight, Vector3 segment,
        StructureShieldDomes.Dome dome, float domeHit, Vector2I? barricade, float barricadeHit)
    {
        Vector3 from = Position[index];
        var terrain = units.Grounding?.Field;
        float hit = flight.BlocksOnObstacles
            ? obstacles?.WithoutDenseForest?.AirborneHit(from, segment, config.ObstacleHeight) ?? float.PositiveInfinity
            : float.PositiveInfinity;
        if (obstacles?.DenseForestSight is { } forest &&
            forest.FirstHit(ObstacleField.Xz(from), ObstacleField.Xz(from + segment), 0f, out float forestHit))
            hit = Mathf.Min(hit, forestHit);
        float groundHit = terrain != null
            ? terrain.SurfaceHit(from, segment, Mathf.Min(hit, 1f))
            : (from.Y + segment.Y <= 0f && segment.Y < 0f ? Mathf.Clamp(-from.Y / segment.Y, 0f, 1f) : float.PositiveInfinity);
        hit = Mathf.Min(hit, groundHit);
        int directVictim = grid.FirstProjectileHit(units, sourceFaction[index], from, segment, config.ProjectileHitRadius,
            movementPadding, out float firstHit, hit,
            config.UseHeightAwareProjectileCollision ? config.ProjectileVerticalTolerance : null);
        hit = firstHit;
        if (barricade is { } wallCell && barricadeHit <= hit && barricadeHit < domeHit)
        {
            EmitFlightSmoke(index, from + segment * Mathf.Clamp(barricadeHit, 0f, 1f));
            units.Barricades.Damage(wallCell, damage[index]);
            Remove(index);
            return true;
        }
        if (dome != null && domeHit <= hit)
        {
            Intercept(index, units, grid, movementPadding, rings, flight, segment, domeHit, dome);
            // Intercept owns removal or reinitializes this slot for the short deflected flight.
            return true;
        }
        // Completing the flight lands at the recorded ground aim point. Expiring in flight does not explode.
        if (hit > 1f && elapsed[index] < duration[index]) return false;
        Vector3 impact = from + segment * Mathf.Min(hit, 1f);
        EmitFlightSmoke(index, impact);
        int kills = AreaDamage.Radial(units, grid, sourceFaction[index], impact, flight.ExplosionRadius,
            damage[index], flight.ExplosionEdgeFraction, movementPadding, damageType: damageTypes[index],
            heavyProjectile: catalog.DomeWeight(Type[index]) == ProjectileWeight.Heavy,
            skipTierOneWreck: catalog.DomeWeight(Type[index]) != ProjectileWeight.Light,
            trajectory: segment, directVictim: directVictim, attacker: (attackers?[index] ?? 0) - 1, extras: weaponExtras?[index] ?? default, source: firingTowers?[index], damageNumbers: DamageNumbers);
        if (firingTowers?[index] is { } tower) tower.Kills += kills;
        Vector3 burstOrigin = impact;
        impact.Y = terrain?.At(impact.X, impact.Z) ?? 0f;
        var visual = catalog.ImpactVisuals(Type[index]);
        if (visual.ShowExplosion) rings?.EmitImpact(impact, flight.ExplosionRadius, visual.Ring, burstOrigin, sourceFaction[index], burst: visual.Burst);
        rings?.EmitProjectileGroundImpact(impact, flight.ExplosionRadius, terrain, visual);
        Remove(index);
        return true;
    }

    private void Intercept(int index, UnitState units, SpatialGrid grid, float movementPadding,
        ShockwaveRenderer rings, ProjectileFlight flight, Vector3 segment, float fraction, StructureShieldDomes.Dome dome)
    {
        Vector3 point = Position[index] + segment * fraction;
        EmitFlightSmoke(index, point);
        Vector3 normal = dome.Normal(point);
        var weight = catalog.DomeWeight(Type[index]);
        dome.Absorb(point, weight);
        if (weight == ProjectileWeight.Light)
        {
            // Give the cosmetic ricochet the true surface normal of the flattened dome.
            rings?.EmitShieldRicochet(point, segment, point - normal, 1f, sourceFaction[index], catalog.DomeTracerSize(Type[index]), catalog.ImpactVisuals(Type[index]).Ricochet);
            Remove(index);
            return;
        }
        if (weight == ProjectileWeight.Heavy || flight.ExplosionRadius <= 0f)
        {
            DomeBurst(index, units, grid, movementPadding, rings, flight, point, dome);
            Remove(index);
            return;
        }

        Vector3 direction = segment.Normalized();
        Vector3 reflected = direction - 2f * direction.Dot(normal) * normal;
        deflected ??= new StructureShieldDomes.Dome[Position.Length];
        deflected[index] = dome;
        origin[index] = Position[index] = point;
        elapsed[index] = 0f;
        duration[index] = 0.14f;
        arc[index] = 0f;
        displacement[index] = Direction[index] = (reflected + normal * 0.35f).Normalized() * 1.7f;
    }

    // The horizontal component of the normalized impact vector encodes incidence angle.
    internal static Vector2 FlatDeathImpulse(Vector3 trajectory) =>
        ObstacleField.Xz(trajectory.Normalized());

    private void DomeBurst(int index, UnitState units, SpatialGrid grid, float movementPadding,
        ShockwaveRenderer rings, ProjectileFlight flight, Vector3 point, StructureShieldDomes.Dome dome)
    {
        if (flight.ExplosionRadius <= 0f) return;
        int kills = AreaDamage.Radial(units, grid, sourceFaction[index], point, flight.ExplosionRadius,
            damage[index], flight.ExplosionEdgeFraction, movementPadding, damageType: damageTypes[index],
            protectedDomeCenter: dome.Center, protectedDomeRadius: dome.Radius,
            heavyProjectile: catalog.DomeWeight(Type[index]) == ProjectileWeight.Heavy,
            skipTierOneWreck: catalog.DomeWeight(Type[index]) != ProjectileWeight.Light,
            trajectory: Direction[index], attacker: (attackers?[index] ?? 0) - 1, extras: weaponExtras?[index] ?? default, source: firingTowers?[index], damageNumbers: DamageNumbers);
        if (firingTowers?[index] is { } tower) tower.Kills += kills;
        var visual = catalog.ImpactVisuals(Type[index]);
        if (visual.ShowExplosion)
            rings?.EmitImpact(point, flight.ExplosionRadius, visual.Ring, point, sourceFaction[index], burst: visual.Burst);
    }

    private float NextShotRoll()
    {
        shotRandom ^= shotRandom << 13;
        shotRandom ^= shotRandom >> 17;
        shotRandom ^= shotRandom << 5;
        return (shotRandom >> 8) * (1f / 16777216f);
    }

    // Place smoke at distance-spaced points along confirmed swept segments only.
    // The visual callback has no effect on projectile collision or simulation RNG.
    private void EmitFlightSmoke(int index, Vector3 end)
    {
        var emit = FlightSmokePuff;
        int type = Type[index];
        if (emit == null || !catalog.UsesFlightSmoke(type)) return;
        Vector3 from = Position[index], segment = end - from;
        float length = segment.Length();
        if (length < .0001f) return;
        smokeDistance ??= new float[Position.Length];
        float spacing = Mathf.Max(.48f, catalog.FlightSmokeDiameter(type) * 1.1f) / catalog.FlightSmoke(type).EmissionRate;
        float carry = smokeDistance[index];
        float distance = spacing - carry;
        for (int n = 0; distance <= length && n < 8; n++, distance += spacing)
            emit(from + segment * (distance / length), type);
        smokeDistance[index] = (carry + length) % spacing;
    }

    private void Remove(int index)
    {
        int last = --Count;
        if (smokeDistance != null) smokeDistance[index] = smokeDistance[last];
        if (deflected != null)
        {
            deflected[index] = deflected[last];
            deflected[last] = null;
        }
        if (structureTargets != null)
        {
            structureTargets[index] = structureTargets[last];
            structureTargets[last] = null;
        }
        if (firingFootprints != null)
        {
            firingFootprints[index] = firingFootprints[last];
            firingFootprints[last] = null;
        }
        if (firingTowers != null)
        {
            firingTowers[index] = firingTowers[last];
            firingTowers[last] = null;
        }
        if (weaponExtras != null)
        {
            weaponExtras[index] = weaponExtras[last];
            weaponExtras[last] = default;
        }
        if (index == last) return;
        Position[index] = Position[last]; Direction[index] = Direction[last];
        origin[index] = origin[last]; displacement[index] = displacement[last];
        elapsed[index] = elapsed[last]; duration[index] = duration[last]; arc[index] = arc[last];
        damageTypes[index] = damageTypes[last];
        forestDeflection[index] = forestDeflection[last];
        if (attackers != null) attackers[index] = attackers[last];
        damage[index] = damage[last]; Type[index] = Type[last]; sourceFaction[index] = sourceFaction[last];
    }
}
