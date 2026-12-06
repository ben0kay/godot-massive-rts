// Runs fixed-step V-wing combat and owns the aircraft renderer for one battle.
using Godot;

namespace MassiveRts;

public partial class AirSquadron : Node3D
{
    internal const int MaxPerFaction = 64;
    private const float CruiseAltitude = 12f;
    private const float AcquireRange = 96f;
    private const float FiringAlignment = 0.978f;
    private const int BurstShots = 4;

    internal readonly record struct Flight(string UnitId, byte Faction, int Count, Vector2[] Starts, Vector2? BombOrder = null);

    internal struct Fighter
    {
        internal byte Faction;
        internal UnitDefinition Unit;
        internal int BrainType;
        internal TrailVisual Trail;
        internal SmokeVisual ExhaustSmoke, CrashSmoke;
        internal UnitTags Tags;
        internal bool CanTargetAircraft, CanBombGround;
        internal int BattleRating;
        internal float Speed, TurnRate, FireRangeSquared, ShotInterval, Damage;
        internal DamageResistances Resistances;
        internal WeaponHitExtras WeaponExtras;
        internal int DamageType;
        internal int BombType, BombsRemaining, BombTarget;
        internal Vector2? BombOrder;
        internal Vector2 BombTargetPosition, BombTargetVelocity;
        internal float BombSampleTime;
        internal int BombSampleTicks;
        internal Vector2 BombCenter, BombAxis;
        internal int Target, Shots;
        internal Vector3 CrashVelocity;
        internal float CrashSpin, CrashSmokeDelay;
        internal bool Crashing;
        internal Vector3 Position, Forward, TracerEnd;
        internal float Health, Heading, Bank, AltitudeOffset, TurnAway, Reacquire;
        internal WeaponMagazine Magazine;
        internal byte MagazineShotsFired;
        internal float ShotDelay, TracerLife, Evade, EvadeCooldown;
    }

    private Fighter[] fighters;
    internal System.ReadOnlySpan<Fighter> TacticalAircraft => fighters;
    internal UnitState.ArmyTotals ArmyStatistics(byte faction) => armyStatistics[faction];
    private readonly UnitState.ArmyTotals[] armyStatistics = new UnitState.ArmyTotals[Factions.Count];
    private AirSpatialGrid grid;
    private AirSquadronVisuals visuals;
    internal int StrategicIconCount => visuals?.StrategicIconCount ?? 0;
    internal string MeshLodStats => visuals?.MeshLodStats ?? "";
    private InterceptorLauncher interceptors;
    internal LivingTargetTags LivingTags { get; private set; }
    internal bool HasInterceptorEffects => interceptors?.HasEffects == true;
    private TerrainHeightField terrain;
    private float boundary, clearance;
    private float elapsed;
    private DamageRules damageRules;
    private DamageOverTimeTargets weaponEffects;
    private int blueAlive, redAlive, crashingCount;
    private MuzzleSmoke crashSmoke;
    private float crashAftermath;
    internal bool HasCrashes => crashingCount > 0;
    internal bool HasCrashAftermath => crashAftermath > 0f;
    internal bool DogfightActive => blueAlive > 0 && redAlive > 0;
    internal void AddPerformanceComposition(System.Collections.Generic.Dictionary<(byte Faction, string Type), int> counts)
    {
        if (fighters == null) return;
        foreach (var fighter in fighters)
        {
            if (fighter.Health <= 0f) continue;
            var key = (fighter.Faction, fighter.Unit.DisplayName);
            counts.TryGetValue(key, out int count);
            counts[key] = count + 1;
        }
    }

    internal int Alive(byte faction) => faction == Factions.Blue ? blueAlive : faction == Factions.Red ? redAlive : 0;

    internal void Initialize(Flight[] flights, float mapHalfWidth, TerrainHeightField heightField,
        float minimumAltitude, RuntimeUnitCatalog catalog)
    {
        terrain = heightField;
        boundary = mapHalfWidth - 2f;
        clearance = minimumAltitude;
        damageRules = catalog.DamageRules;
        foreach (var flight in flights)
            if (flight.Faction == Factions.Blue) blueAlive += flight.Count;
            else redAlive += flight.Count;
        fighters = new Fighter[blueAlive + redAlive];
        LivingTags = new LivingTargetTags();
        grid = new AirSpatialGrid(fighters.Length);
        int start = 0;
        foreach (var flight in flights)
        {
            SpawnFlight(start, flight, catalog);
            start += flight.Count;
        }
        visuals = new AirSquadronVisuals(fighters);
        AddChild(visuals);
        visuals.Sync(fighters, terrain);
    }

    private void SpawnFlight(int start, Flight flight, RuntimeUnitCatalog catalog)
    {
        var (unitId, faction, count, starts, bombOrder) = flight;
        ref readonly var stats = ref catalog.AircraftStats(unitId);
        catalog.TryGetUnit(unitId, out var entry);
        // Register only payloads actually used in this battle, in flight spawn order.
        int bombType = stats.BombProjectile != null ? catalog.Projectiles.Register(stats.BombProjectile) : -1;
        float maximumHealth = stats.Health;
        ref var total = ref armyStatistics[faction];
        total.Strength += (long)count * stats.BattleRating;
        total.Health += count * (double)maximumHealth;
        total.DeployedMaxHealth += count * (double)maximumHealth;
        float direction = faction == Factions.Blue ? 1f : -1f;
        int columns = Mathf.Min(8, count);
        float spacing = Mathf.Min(3.6f, boundary / 10f);
        for (int i = 0; i < count; i++)
        {
            int id = start + i;
            float offset = (id * 0.618034f % 1f) * 2f - 1f;
            float x = (i % columns - (columns - 1) * 0.5f) * spacing;
            float z = -direction * Mathf.Min(boundary - 3f, Mathf.Min(24f, boundary * 0.53f) + i / columns * spacing);
            if (i < starts.Length)
            {
                x = Mathf.Clamp(starts[i].X, -boundary, boundary);
                z = Mathf.Clamp(starts[i].Y, -boundary, boundary);
            }
            float heading = direction > 0f ? 0f : Mathf.Pi;
            if (i < starts.Length && x * x + z * z > 1f)
                heading = Mathf.Atan2(-x, -z);
            LivingTags.Add(faction, entry.Tags);
            fighters[id] = new Fighter
            {
                Trail = stats.Trail, ExhaustSmoke = stats.ExhaustSmoke, CrashSmoke = stats.CrashSmoke,
                Unit = entry.Definition, BrainType = entry.TagType, Tags = entry.Tags, Faction = faction, BombType = bombType,
                BombOrder = bombOrder, BombTarget = -1, Health = maximumHealth, Target = -1,
                CanTargetAircraft = stats.CanTargetAircraft, CanBombGround = stats.CanBombGround,
                BattleRating = stats.BattleRating, Speed = stats.Speed, TurnRate = stats.TurnRate,
                FireRangeSquared = stats.FireRangeSquared, ShotInterval = stats.ShotInterval, Magazine = stats.Magazine,
                Damage = stats.Damage, DamageType = stats.DamageType, Resistances = stats.Resistances,
                WeaponExtras = stats.WeaponExtras,
                Position = new Vector3(x, CruiseHeight(x, z) + offset, z),
                Heading = heading, Forward = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)),
                AltitudeOffset = offset, Reacquire = (id % 12) * 0.015f
            };
        }
    }

    internal void Step(float delta, UnitState ground, SpatialGrid groundGrid, ProjectileSystem projectiles, ShockwaveRenderer impacts)
    {
        elapsed += delta;
        if (HasCrashes) AdvanceCrashes(delta, ground, groundGrid, impacts);
        weaponEffects?.Step(this, delta);
        grid.Rebuild(fighters);
        if (HasInterceptorEffects || (ground?.InterceptorIds != null && blueAlive + redAlive > 0))
        {
            interceptors ??= new InterceptorLauncher(this);
            interceptors.Step(delta, ground, fighters, grid, damageRules, terrain);
        }
        var brain = ground?.AutonomousMovement;
        if (brain?.UseUniversalBrain != true) brain = null;
        for (int id = 0; id < fighters.Length; id++)
        {
            ref Fighter fighter = ref fighters[id];
            if (fighter.Health <= 0f) continue;
            bool enrolled = brain != null && !fighter.BombOrder.HasValue;
            bool decision = enrolled && brain.BrainDue(id);
            if (brain?.CountBrain == true) brain.RecordBrainVisit(fighter.BrainType, enrolled, decision, aircraft: true);
            fighter.TracerLife -= delta;
            fighter.Reacquire -= delta;
            fighter.EvadeCooldown -= delta;
            fighter.Evade -= delta;
            int target = fighter.Target;
            bool valid = target >= 0;
            if (fighter.BombType < 0 && (!enrolled || decision))
            {
                if (enrolled) brain.RecordBrainWork(fighter.BrainType, detection: valid);
                valid = valid && fighters[target].Health > 0f &&
                    fighter.Position.DistanceSquaredTo(fighters[target].Position) <= AcquireRange * AcquireRange * 1.5f;
                if (!valid && fighter.Reacquire <= 0f && DogfightActive && fighter.CanTargetAircraft)
                {
                    if (enrolled) brain.RecordBrainWork(fighter.BrainType, local: true);
                    target = fighter.Target = grid.FindEnemy(fighters, id, AcquireRange);
                    fighter.Reacquire = 0.21f + (id % 7) * 0.013f;
                    valid = target >= 0;
                }
                if (enrolled && !valid) fighter.Target = -1;
            }

            Vector3 goal = valid ? fighters[target].Position + fighters[target].Forward * 5f : Vector3.Zero;
            if (fighter.BombType >= 0)
                valid = TryBombGoal(ref fighter, id, ground, groundGrid, delta, out goal,
                    enrolled ? brain : null, !enrolled || decision);
            float distanceToEdge = boundary - Mathf.Max(Mathf.Abs(fighter.Position.X), Mathf.Abs(fighter.Position.Z));
            bool nearEdge = distanceToEdge < 18f;
            fighter.TurnAway -= delta;
            Vector3 aim = goal - fighter.Position;
            float wanted = Mathf.Atan2(aim.X, aim.Z);
            if (nearEdge && (fighter.BombType < 0 ||
                fighter.Position.X * Mathf.Sin(fighter.Heading) + fighter.Position.Z * Mathf.Cos(fighter.Heading) > 0f))
                wanted = Mathf.Atan2(-fighter.Position.X, -fighter.Position.Z);
            else if (fighter.TurnAway > 0f || fighter.BombsRemaining > 0)
                wanted = fighter.Heading;
            else if (!valid)
                wanted += 0.9f;
            else if (fighter.Evade > 0f)
                wanted += id % 2 == 0 ? 0.65f : -0.65f;

            float difference = Mathf.Wrap(wanted - fighter.Heading, -Mathf.Pi, Mathf.Pi);
            float turn = Mathf.Clamp(difference, -fighter.TurnRate * delta, fighter.TurnRate * delta);
            fighter.Heading = Mathf.Wrap(fighter.Heading + turn, -Mathf.Pi, Mathf.Pi);
            fighter.Bank = Mathf.MoveToward(fighter.Bank, -turn / (fighter.TurnRate * delta) * 0.52f, delta * 2.4f);
            Vector3 forward = new Vector3(Mathf.Sin(fighter.Heading), 0f, Mathf.Cos(fighter.Heading));

            float dip = fighter.TurnAway > 0f ? 0.8f : valid ? -0.55f : 0f;
            float wave = Mathf.Sin(elapsed * 1.2f + id * 1.9f) * 0.4f;
            Vector3 next = fighter.Position + forward * ((fighter.Speed + (id % 5 - 2) * 0.45f) * delta);
            next.X = Mathf.Clamp(next.X, -boundary, boundary);
            next.Z = Mathf.Clamp(next.Z, -boundary, boundary);
            float height = CruiseHeight(next.X, next.Z);
            float ahead = CruiseHeight(next.X + forward.X * 10f, next.Z + forward.Z * 10f);
            next.Y = Mathf.Max(height - 2f, Mathf.MoveToward(fighter.Position.Y,
                Mathf.Max(height, ahead) + fighter.AltitudeOffset + wave + dip, delta * 6f));
            fighter.Forward = (next - fighter.Position).Normalized();
            if (fighter.Forward.LengthSquared() < 0.01f) fighter.Forward = forward;
            fighter.Position = next;

            fighter.ShotDelay -= delta;
            if (fighter.BombType >= 0)
            {
                UpdateBombRun(ref fighter, goal, valid, forward, projectiles);
                continue;
            }
            if (!valid || nearEdge || fighter.TurnAway > 0f || fighters[target].Health <= 0f)
            {
                fighter.Shots = 0;
                continue;
            }
            ref Fighter enemy = ref fighters[target];
            Vector3 toEnemy = enemy.Position - fighter.Position;
            float distance = toEnemy.LengthSquared();
            if (distance < 24f || (distance < 100f && forward.Dot(toEnemy) < 0f))
            {
                fighter.TurnAway = 0.85f;
                fighter.Shots = 0;
                continue;
            }
            if (distance > fighter.FireRangeSquared || fighter.Forward.Dot(toEnemy.Normalized()) < FiringAlignment)
            {
                fighter.Shots = 0;
                continue;
            }
            if (fighter.ShotDelay > 0f) continue;

            fighter.TracerEnd = enemy.Position;
            fighter.TracerLife = 0.075f;
            ApplyDamage(target, fighter.Damage, fighter.DamageType, fighter.WeaponExtras);
            if (enemy.Health > 0f && enemy.EvadeCooldown <= 0f)
            {
                enemy.Evade = 0.22f;
                enemy.EvadeCooldown = 2.8f;
            }
            fighter.ShotDelay = fighter.Magazine.AfterShot(ref fighter.MagazineShotsFired, fighter.ShotInterval);
            if (++fighter.Shots >= BurstShots || enemy.Health <= 0f)
            {
                fighter.Shots = 0;
                fighter.TurnAway = 0.92f;
            }
        }
        visuals.RecordTrails(fighters, delta);
    }

    internal BattleCasualties CasualtyRecorder { get; set; }

    private void BeginCrash(ref Fighter fighter, int id)
    {
        CasualtyRecorder?.Record(fighter.Faction, fighter.Position);
        ref var total = ref armyStatistics[fighter.Faction];
        total.Casualties++;
        total.Strength -= fighter.BattleRating;
        if (fighter.Faction == Factions.Blue) blueAlive--;
        else redAlive--;
        LivingTags.Remove(fighter.Faction, fighter.Tags);
        fighter.Crashing = true;
        fighter.CrashVelocity = new Vector3(Mathf.Sin(fighter.Heading) * fighter.Speed * 0.78f,
            -2.8f, Mathf.Cos(fighter.Heading) * fighter.Speed * 0.78f);
        fighter.CrashSpin = id % 3 == 0 ? (id % 2 == 0 ? 5f : -5f) : 0f;
        fighter.TracerLife = 0f;
        fighter.CrashSmokeDelay = 0f;
        crashingCount++;
        crashSmoke ??= new MuzzleSmoke(this, MuzzleSmoke.DefaultWind);
    }

    private void AdvanceCrashes(float delta, UnitState ground, SpatialGrid groundGrid, ShockwaveRenderer impacts)
    {
        for (int i = 0; i < fighters.Length; i++)
        {
            ref var fighter = ref fighters[i];
            if (!fighter.Crashing) continue;
            fighter.CrashVelocity.Y -= 17f * delta;
            Vector3 from = fighter.Position;
            Vector3 next = from + fighter.CrashVelocity * delta;
            next.X = Mathf.Clamp(next.X, -boundary, boundary);
            next.Z = Mathf.Clamp(next.Z, -boundary, boundary);
            Vector3 travel = next - from;
            float groundY = terrain?.At(next.X, next.Z) ?? 0f;
            float hit = terrain?.SurfaceHit(from, travel, 1f) ?? float.PositiveInfinity;
            if (hit <= 1f || next.Y <= groundY)
            {
                Vector3 impact = hit <= 1f ? from + travel * Mathf.Clamp(hit, 0f, 1f) : next;
                impact.Y = terrain?.At(impact.X, impact.Z) ?? 0f;
                bool heavy = fighter.CanBombGround;
                float radius = heavy ? 5f : 3f;
                if (groundGrid != null)
                    AreaDamage.Radial(ground, groundGrid, fighter.Faction, impact, radius,
                        heavy ? 38f : 22f, 0.35f, ground.MaximumTravelSpeed * delta,
                        damageType: (int)WeaponDamageType.Kinetic);
                impacts?.Emit(impact, radius, impact + Vector3.Up * 0.25f, fighter.Faction, structureChips: true);
                impacts?.EmitScorch(impact, radius, terrain);
                crashSmoke.Emit(impact, style: fighter.CrashSmoke);
                crashAftermath = 2.6f;
                fighter.Crashing = false;
                crashingCount--;
                continue;
            }

            fighter.Position = next;
            fighter.Forward = travel.Normalized();
            fighter.Bank = fighter.CrashSpin == 0f ? Mathf.MoveToward(fighter.Bank, 0.2f, delta) :
                fighter.Bank + fighter.CrashSpin * delta;
            fighter.CrashSmokeDelay -= delta;
            if (fighter.CrashSmokeDelay > 0f) continue;
            crashSmoke.Emit(next - fighter.Forward, style: fighter.CrashSmoke);
            fighter.CrashSmokeDelay = 0.075f / fighter.CrashSmoke.EmissionRate;
        }
    }

    internal void AdvanceCrashEffects(float delta)
    {
        crashAftermath = Mathf.Max(0f, crashAftermath - delta);
        crashSmoke?.Advance(delta);
    }

    // Automatic runs follow a living ground unit. Manual orders retain their exact map point.
    private static bool TryBombGoal(ref Fighter fighter, int id, UnitState ground, SpatialGrid groundGrid,
        float delta, out Vector3 goal, MovementExperiments brain, bool decide)
    {
        if (fighter.BombOrder is { } order)
        {
            goal = new Vector3(order.X, 0f, order.Y);
            return true;
        }

        goal = Vector3.Zero;
        int previous = fighter.BombTarget;
        int target = previous;
        if (ground == null || (uint)target >= (uint)ground.Count || !ground.IsCombatant(target) ||
            ground.IsAirborne(target))
        {
            target = -1;
            if (previous >= 0)
            {
                fighter.BombsRemaining = 0;
                if (brain == null) fighter.Reacquire = 0f;
                else brain.RecordBrainWork(fighter.BrainType, interruption: true);
            }
        }

        if (decide && fighter.BombsRemaining == 0 && fighter.TurnAway <= 0f && ground != null &&
            groundGrid != null && fighter.Reacquire <= 0f)
        {
            brain?.RecordBrainWork(fighter.BrainType, pursuit: true);
            target = groundGrid.FindNearestGroundEnemy(ground, fighter.Position, fighter.Faction);
            if (target >= 0 && ground.IsAirborne(target)) target = -1;
            fighter.Reacquire = 0.46f + (id % 9) * 0.021f;
        }

        fighter.BombTarget = target;
        if (target < 0) return false;
        goal = ground.Position[target];
        Vector2 position = ObstacleField.Xz(goal);
        if (target != previous)
        {
            fighter.BombTargetVelocity = Vector2.Zero;
            fighter.BombTargetPosition = position;
            fighter.BombSampleTicks = 0;
            fighter.BombSampleTime = 0f;
        }
        else
        {
            fighter.BombSampleTime += delta;
            if (++fighter.BombSampleTicks >= 5 && fighter.BombSampleTime > 0f)
            {
                Vector2 velocity = (position - fighter.BombTargetPosition) / fighter.BombSampleTime;
                fighter.BombTargetVelocity = velocity.LimitLength(ground.MaximumTravelSpeed);
                fighter.BombTargetPosition = position;
                fighter.BombSampleTicks = 0;
                fighter.BombSampleTime = 0f;
            }
        }
        return true;
    }

    private void UpdateBombRun(ref Fighter fighter, Vector3 goal, bool valid,
        Vector3 forward, ProjectileSystem projectiles)
    {
        if (fighter.ShotDelay > 0f) return;
        if (fighter.BombsRemaining == 0)
        {
            if (!valid || fighter.TurnAway > 0f) return;
            Vector2 route = ObstacleField.Xz(goal - fighter.Position);
            Vector2 heading = ObstacleField.Xz(forward);
            if (route.LengthSquared() > fighter.FireRangeSquared) return;
            if (route.Dot(heading) < 3f || route.Normalized().Dot(heading) < 0.94f)
            {
                // Extend a missed approach before banking back onto the same spot.
                if (route.LengthSquared() < 12f * 12f) fighter.TurnAway = 1.8f;
                return;
            }
            fighter.BombCenter = ObstacleField.Xz(goal);
            fighter.BombAxis = heading;
            fighter.BombsRemaining = 3;
        }

        Vector3 muzzle = fighter.Position - Vector3.Up * 0.35f;
        Vector2 point;
        if (fighter.BombOrder.HasValue)
        {
            point = fighter.BombCenter + fighter.BombAxis * ((2 - fighter.BombsRemaining) * 3.2f);
        }
        else
        {
            // Match the payload's straight-flight timing and lead the sampled ground motion.
            float flightSeconds = muzzle.DistanceTo(goal) / projectiles.FlightSpeed(fighter.BombType);
            Vector2 lead = fighter.BombTargetVelocity * flightSeconds;
            float spread = fighter.BombsRemaining == 3 ? 0f : fighter.BombsRemaining == 2 ? -3.2f : 3.2f;
            point = ObstacleField.Xz(goal) + lead + fighter.BombAxis * spread;
        }
        point = point.Clamp(Vector2.One * -boundary, Vector2.One * boundary);
        float groundY = terrain?.At(point.X, point.Y) ?? 0f;
        if (!projectiles.LaunchFrom(muzzle, new Vector3(point.X, groundY, point.Y),
            fighter.Faction, fighter.BombType, fighter.Damage, fighter.DamageType, extras: fighter.WeaponExtras)) return;
        fighter.ShotDelay = fighter.ShotInterval;
        if (--fighter.BombsRemaining == 0)
        {
            fighter.BombOrder = null;
            fighter.BombTarget = -1;
            fighter.Reacquire = 0f;
            fighter.TurnAway = 2.4f;
        }
    }

    private float CruiseHeight(float x, float z) => Mathf.Max(clearance, (terrain?.At(x, z) ?? 0f) + CruiseAltitude);

    // Towers and infantry share the bounded guided-missile pool.
    internal bool TryLaunchTowerMissile(Vector3 center, Vector3 muzzle, StructureHealth source,
        in BuildingStats stats)
    {
        if (fighters == null || (source.Faction == Factions.Blue ? redAlive : source.Faction == Factions.Red ? blueAlive : blueAlive + redAlive) == 0 ||
            interceptors?.HasCapacity == false) return false;
        int target = grid.FindEnemy(fighters, center, source.Faction, stats.MaximumRange,
            stats.MinimumRange, horizontal: true);
        if (target < 0) return false;
        interceptors ??= new InterceptorLauncher(this);
        return interceptors.TryLaunch(muzzle, Vector3.Up, target, source.Faction,
            stats.Damage, stats.DamageType, stats.AirDefense.VisualScale, source, stats.Extras, stats.InterceptorTrail);
    }

    internal bool IsAlive(int target) => (uint)target < (uint)fighters.Length && fighters[target].Health > 0f;

    internal void ApplyDamage(int target, float damage, int damageType, WeaponHitExtras extras = default,
        StructureHealth source = null)
    {
        ref var enemy = ref fighters[target];
        if (enemy.Health <= 0f) return;
        float previous = enemy.Health;
        enemy.Health -= enemy.Resistances.Resolve(damage, damageType);
        if (extras.Secondary > 0f) enemy.Health -= enemy.Resistances.Resolve(extras.Secondary, extras.SecondaryType);
        armyStatistics[enemy.Faction].Health += (double)Mathf.Max(0f, enemy.Health) - previous;
        if (enemy.Health <= 0f) BeginCrash(ref enemy, target);
        else if (extras.Effects != null)
        {
            weaponEffects ??= new DamageOverTimeTargets();
            foreach (var effect in extras.Effects)
                if ((effect.Targets & WeaponEffectTargets.Aircraft) != 0 && effect.Kind != WeaponEffectKind.Knockback &&
                    effect.Eligible(enemy.Health < previous, false) && weaponEffects.Roll(effect.Chance))
                    weaponEffects.Apply(target, effect, source);
        }
    }

    internal void SyncVisuals()
    {
        visuals.Sync(fighters, terrain);
        interceptors?.Sync();
    }
}
