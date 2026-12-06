// Compact authoritative soldier arrays; stable IDs survive deaths until the next reset.
using System.Collections.Generic;
using Godot;
namespace MassiveRts;

[System.Flags]
internal enum MovementSurface : byte { Road = 1, Marsh = 2, Rubble = 4 }

public sealed class UnitState
{
    internal BlockedSightCache BlockedSight { get; set; }
    public readonly Vector3[] Position;
    public readonly Vector3[] Goal;
    public readonly Vector2[] Facing;
    public readonly float[] Health, Cooldown, MoveSpeed;
    public readonly int[] Target;
    public readonly byte[] Faction, Type;
    public readonly bool[] Dirty;
    public readonly int[] FactionAlive = new int[Factions.Count];
    private byte[] completedAttacks;
    private Dictionary<int, HashSet<int>> firstHitTargets;
    private int[] nextRocketMount;
    internal bool HasIndependentPrimary { get; private set; }
    internal RoofWeaponState RoofWeapons { get; private set; }
    internal RoofWeaponState EnsureRoofWeapons() => RoofWeapons ??= new RoofWeaponState();
    internal PrimaryTurretState PrimaryTurrets { get; private set; }
    internal PrimaryTurretState EnsurePrimaryTurrets() => PrimaryTurrets ??= new PrimaryTurretState();
    internal List<int> InterceptorIds { get; private set; }

    internal int RocketMountIndex(int id) => nextRocketMount?[id] ?? 0;

    internal void AdvanceRocketMount(int id, int count) => nextRocketMount[id] = (nextRocketMount[id] + 1) % count;
    private Vector2[] turnSteps;
    private float turnStepSeconds;

    // A fixed tick shares one sine/cosine pair per directional unit type.
    internal Vector2[] TurnSteps(float dt)
    {
        turnSteps ??= new Vector2[Catalog.Count];
        if (turnStepSeconds == dt) return turnSteps;
        turnStepSeconds = dt;
        for (int i = 0; i < turnSteps.Length; i++)
        {
            ref readonly var type = ref Catalog[i];
            if (type.Shape != UnitShape.Circle)
                turnSteps[i] = SoldierFacing.TurnStep(dt, type.TurnDegreesPerSecond);
        }
        return turnSteps;
    }
    private int[] retargetAfter;

    internal int[] RetargetDeadlines(bool enabled)
    {
        if (!enabled)
        {
            retargetAfter = null;
            return null;
        }
        return retargetAfter ??= new int[Target.Length];
    }
    private byte[] targetPriorities;
    internal byte TargetPriority(int id) => targetPriorities?[id] ?? 0;
    internal static byte TierPriority(float tier) => (byte)Mathf.Clamp(Mathf.RoundToInt(tier * 2f), 2, 254);
    internal bool MatchesPriority(int id, byte priority) => priority != 0 && TierPriority(Catalog[Type[id]].SizeTier) == priority;

    internal void SetTargetPriority(int id, byte priority)
    {
        if (priority != TargetPriority(id)) AutonomousMovement?.InterruptBrain(id, MovementExperiments.BrainWake.Filter);
        if (priority != 0) targetPriorities ??= new byte[Health.Length];
        if (targetPriorities != null) targetPriorities[id] = priority;
    }

    private TagTargeting[] tagTargets;
    private readonly LivingTargetTags livingGroundTags = new();
    internal LivingTargetTags LivingAirTags { get; set; }
    internal bool HasTargetFilters => tagTargets != null;

    internal void ResetExhaustedTargeting(int id)
    {
        var filter = TagTargetingFor(id);
        if (filter.Mode != TagTargetingMode.OnlyTarget || filter.Selected == UnitTags.None) return;

        byte faction = Faction[id];
        byte type = Type[id];
        if (Catalog[type].TargetsUnits && livingGroundTags.HasEnemy(faction, filter)) return;
        if (type == RuntimeUnitCatalog.Interceptor && LivingAirTags?.HasEnemy(faction, filter) == true) return;

        SetTagTargeting(id, default);
        SetTargetPriority(id, 0);
    }

    internal TagTargeting TagTargetingFor(int id) => tagTargets?[id] ?? default;
    internal bool HasTagTargeting(int id) => TagTargetingFor(id).Active;

    internal bool SetTagTargeting(int id, TagTargeting settings)
    {
        if (settings == TagTargetingFor(id)) return false;
        AutonomousMovement?.InterruptBrain(id, MovementExperiments.BrainWake.Filter);
        tagTargets ??= new TagTargeting[Target.Length];
        tagTargets[id] = settings;
        if (Target[id] >= 0 && RejectsTags(id, Target[id]) && LiveOrders?.IsFocus(id) != true)
            Target[id] = -1;
        return true;
    }

    internal bool RejectsTags(int id, int target) => TagTargetingFor(id).Rejects(Catalog.Tags(Type[target]));

    internal int TagPriority(int id, int target) => TagTargetingFor(id).Rank(
        Catalog.Tags(Type[target]), Catalog[Type[target]].SizeTier, TargetPriority(id));

    public int Count;
    internal EngagementPlanner Engagement { get; set; }
    internal bool EngagementFastPaths { get; set; }
    internal bool EngagementCurrentShotPrediction { get; set; }
    internal bool EngagementIndirectArcPrediction { get; set; }
    internal OpeningOrders OpeningOrders { get; set; }
    internal StructureShieldDomes StructureDomes { get; } = new();
    internal UnitEffectLod EffectLod { get; set; }
    internal ForestCover Forest { get; set; }
    internal ForestCrushing ForestCrushing { get; set; }
    internal bool CircleUsesFacing { get; init; }

    internal bool InDenseForest(Vector3 position) => Forest?.IsDense(position) == true;

    internal float ForestRangeMultiplier(Vector3 position) => Forest?.Contains(position) == true ? 0.65f : 1f;

    internal float RangedReach(Vector3 position, in UnitStats stats) => stats.Reach * ForestRangeMultiplier(position);

    internal RallyPulse Rally { get; private set; }
    internal float AttackMultiplier(int id) => Rally?.Multiplier(id) ?? 1f;
    internal float DamageMultiplier(int id) => AttackMultiplier(id) * (1f + VeteranRank(id) * .03f);

    internal BattleMorale Morale { get; init; }
    internal bool VeterancyEnabled { get; init; }
    internal System.Action<int, int> UnitPromoted { get; set; }
    private int[] kills;
    private byte[] ranks;
    private bool[] retreating;
    private ulong[] promotedAt;
    internal readonly HashSet<int> BattleBadgeIds = new();
    internal readonly int[] Escaped = new int[Factions.Count];
    private static readonly byte[] PromotionKills = { 5, 25, 35, 45, 55, 65, 75, 85, 95, 100 };

    internal int KillCount(int id) => kills?[id] ?? 0;
    internal int VeteranRank(int id) => ranks?[id] ?? 0;
    internal float PromotionGlow(int id)
    {
        ulong started = promotedAt?[id] ?? 0;
        return started == 0 ? 0 : Mathf.Clamp(1f - (Time.GetTicksMsec() - started) / 650f, 0f, 1f);
    }

    internal bool IsRetreating(int id) => retreating?[id] == true;
    internal LiveTacticalOrders LiveOrders { get; set; }
    internal MovementExperiments AutonomousMovement { get; set; }

    internal bool IsCombatant(int id) => Health[id] > 0f && !IsRetreating(id);

    private DamageOverTimeTargets weaponEffects;
    internal void StepWeaponEffects(float delta, ShockwaveRenderer visuals)
    {
        if (weaponEffects == null) return;
        weaponEffects.Step(this, delta);
        visuals?.SampleLivingBurns(weaponEffects, this, delta);
    }

    internal void ApplyLegacyBurn(int target, in BurningStats burn, StructureHealth source)
    {
        weaponEffects ??= new DamageOverTimeTargets();
        if (weaponEffects.Roll(burn.Chance, legacy: true))
            weaponEffects.Apply(target, new CompiledWeaponEffect(WeaponEffectKind.Burning, burn.Chance,
                burn.DamagePerSecond, burn.Duration, burn.Interval, 0f), source);
    }

    internal void WeaponHit(StructureHealth target, float primary, int type, in WeaponHitExtras extras,
        float scale = 1f, StructureHealth source = null)
    {
        float before = target.Health;
        target.Damage(primary, type, extras.Secondary * scale, extras.SecondaryType);
        if (target.Destroyed || extras.Effects == null) return;
        weaponEffects ??= new DamageOverTimeTargets();
        foreach (var effect in extras.Effects)
            if ((effect.Targets & WeaponEffectTargets.Structures) != 0 && effect.Kind != WeaponEffectKind.Knockback &&
                effect.Eligible(target.Health < before, false) && weaponEffects.Roll(effect.Chance))
                weaponEffects.Apply(-1, effect, source, structure: target);
    }

    internal void WeaponHit(int target, float primary, int type, in WeaponHitExtras extras, float scale = 1f,
        bool melee = false, Vector2 direction = default, float heavyStrength = 0f, int attacker = -1,
        Vector2 deathImpulse = default, StructureHealth source = null, bool skipTierOneWreck = false)
    {
        if ((uint)attacker < (uint)Count && (uint)target < (uint)Count)
        {
            ref readonly var conditional = ref Catalog[Type[attacker]];
            var bonus = conditional.Conditional;
            if (bonus.BonusTargetTag != UnitTags.None && Catalog.HasTag(Type[target], bonus.BonusTargetTag))
            {
                primary *= bonus.BonusTargetMultiplier;
                scale *= bonus.BonusTargetMultiplier;
            }
        }
        if (!extras.Enabled)
        {
            Damage(target, primary, type, melee, direction, heavyStrength, attacker, deathImpulse, skipTierOneWreck: skipTierOneWreck);
            return;
        }
        if ((uint)target >= (uint)Count || !IsCombatant(target)) return;
        float before = Health[target];
        bool shielded = Shields?.IsProtecting(target) == true;
        Damage(target, primary, type, melee, direction, heavyStrength, attacker, deathImpulse,
            extras.Secondary * scale, extras.SecondaryType, skipTierOneWreck: skipTierOneWreck);
        if (!IsCombatant(target) || extras.Effects == null) return;
        weaponEffects ??= new DamageOverTimeTargets();
        bool reacted = heavyStrength > 0f || shielded;
        foreach (var effect in extras.Effects)
        {
            if ((effect.Targets & WeaponEffectTargets.Soldiers) == 0 || !effect.Eligible(Health[target] < before, shielded) ||
                !weaponEffects.Roll(effect.Chance)) continue;
            if (effect.Kind == WeaponEffectKind.Knockback)
            {
                if (reacted) continue;
                float tier = Catalog[Type[target]].SizeTier;
                var impact = HitFeedback?.HeavyImpact;
                Vector2 away = direction != Vector2.Zero ? direction : (uint)attacker < (uint)Count
                    ? ObstacleField.Xz(Position[target] - Position[attacker]) : Vector2.Zero;
                if (impact?.IncludesTier(tier) == true && away != Vector2.Zero)
                    impact.Register(this, target, tier, away, effect.Strength);
                reacted = true;
            }
            else weaponEffects.Apply(target, effect, source, attacker);
        }
    }

    private void CreditKill(int attacker, int victim, bool creditInactiveAttacker = false)
    {
        if ((!VeterancyEnabled && LiveOrders == null) || (uint)attacker >= (uint)Count ||
            (!creditInactiveAttacker && !IsCombatant(attacker)) || Faction[attacker] == Faction[victim]) return;
        kills ??= new int[Health.Length];
        int total = ++kills[attacker];
        if (!VeterancyEnabled) return;
        ranks ??= new byte[Health.Length];
        int rank = ranks[attacker];
        if (rank == PromotionKills.Length) return;
        float tier = Catalog[Type[attacker]].SizeTier;
        float tiersAboveOne = Mathf.Max(0f, tier - 1f);
        float tierMultiplier = 1f + tiersAboveOne * (.5f + .05f * tiersAboveOne);
        int required = 2 * Mathf.CeilToInt(PromotionKills[rank] * tierMultiplier);
        if (total < required) return;
        ranks[attacker]++;
        promotedAt ??= new ulong[Health.Length];
        promotedAt[attacker] = Time.GetTicksMsec();
        BattleBadgeIds.Add(attacker);
        UnitPromoted?.Invoke(attacker, rank + 1);
    }

    internal void BeginRetreat(int id)
    {
        retreating ??= new bool[Health.Length];
        retreating[id] = true;
        livingGroundTags.Remove(Faction[id], Catalog.Tags(Type[id]));
        Target[id] = -1;
        SetPrismCharge(id, 0f);
        if (sustainedBeamStates != null) sustainedBeamStates[id] = default;
        if (secondBeamRays != null) secondBeamRays[id] = default;
        PrimaryTurrets?.Remove(id);
        RoofWeapons?.Remove(id);
        ArmyStatistics[Faction[id]].Strength -= Catalog.BattleRating(Type[id]);
        BattleBadgeIds.Add(id);
    }

    internal void FinishRetreat(int id)
    {
        byte faction = Faction[id];
        ref var total = ref ArmyStatistics[faction];
        total.Health -= Health[id];
        Health[id] = 0f;
        FactionAlive[faction]--;
        Alive--;
        Escaped[faction]++;
        Shields?.RemoveRecipient(id);
        firstHitTargets?.Remove(id);
        if (Catalog[Type[id]].HasBeam) groundBeamAlive--;
        BattleBadgeIds.Remove(id);
        Dirty[id] = true;
    }
    internal float RangedReach(int id, in UnitStats stats) => RangedReach(id, Position[id], stats);
    internal float RangedReach(int id, Vector3 position, in UnitStats stats) =>
        RangedReach(position, stats) * AttackMultiplier(id);

    internal DisruptorGrid Disruptors { get; set; }

    internal HashSet<Vector2I> MarshCells { get; set; }

    internal TrenchField Trenches { get; set; }
    private float trenchClock;
    private float[] trenchRevealUntil;

    internal void AdvanceTrenchClock(float delta)
    {
        if (Trenches != null) trenchClock += delta;
    }

    internal bool CanDetectGroundTarget(Vector3 observer, int target)
    {
        if (IsRetreating(target)) return false;
        if (InDenseForest(Position[target]) && !InDenseForest(observer)) return false;
        var concealment = TargetTrench(target);
        return concealment == null || Trenches.Occupied(observer, includeRamps: true) == concealment;
    }

    internal bool CanDetectGroundTargetFromOutsideTrench(int target) => !IsRetreating(target) && !InDenseForest(Position[target]) && TargetTrench(target) == null;

    internal TerrainTrench TargetTrench(int target)
    {
        if (Trenches == null || Catalog[Type[target]].SizeTier > 1f || IsAirborne(target) ||
            (trenchRevealUntil != null && trenchRevealUntil[target] > trenchClock)) return null;
        return Trenches.Occupied(Position[target]);
    }

    internal void RevealFromTrench(int id)
    {
        if (Trenches == null || Catalog[Type[id]].SizeTier > 1f || Trenches.Occupied(Position[id]) == null) return;
        trenchRevealUntil ??= new float[Position.Length];
        trenchRevealUntil[id] = trenchClock + 2f;
    }

    internal GeothermalHazards Geothermal { get; set; }
    internal bool IsAirborne(int id) => Geothermal?.IsAirborne(id) == true;
    internal BarricadeField Barricades { get; set; }
    internal HashSet<Vector2I> HeavyRubbleCells { get; set; }
    internal float HeavyRubbleSpeed { get; set; } = 0.75f;

    internal HashSet<Vector2I> RoadCells { get; set; }
    internal float RoadSpeedMultiplier { get; set; } = 1f;

    internal float TravelSpeed(int id, in UnitStats stats, Dictionary<Vector2I, MovementSurface> prepared = null)
    {
        Vector3 position = Position[id];
        float surfaceScale = Forest?.Contains(position) == true ? 0.65f : 1f;
        if (MarshCells != null || HeavyRubbleCells != null || RoadCells != null)
        {
            var cell = new Vector2I(Mathf.FloorToInt(position.X / WorldPaint.CellSize),
                Mathf.FloorToInt(position.Z / WorldPaint.CellSize));
            MovementSurface flags = default;
            if (prepared != null) prepared.TryGetValue(cell, out flags);
            else
            {
                if (HeavyRubbleCells?.Contains(cell) == true) flags |= MovementSurface.Rubble;
                if (MarshCells?.Contains(cell) == true) flags |= MovementSurface.Marsh;
                if (RoadCells?.Contains(cell) == true) flags |= MovementSurface.Road;
            }
            if ((flags & MovementSurface.Rubble) != 0) surfaceScale = Mathf.Min(surfaceScale, HeavyRubbleSpeed);
            if ((flags & MovementSurface.Marsh) != 0)
                surfaceScale = Mathf.Min(surfaceScale, PaintedTerrainProfiles.Marsh.SpeedScale(stats.SizeTier));
            if ((flags & MovementSurface.Road) != 0) surfaceScale *= RoadSpeedMultiplier;
        }
        return stats.Speed * surfaceScale * (Disruptors?.SpeedScale(position, Faction[id]) ?? 1f);
    }

    private const float DownhillBonus = 0.10f;
    internal float MaximumTravelSpeed => Catalog.MaxSpeed * (RoadCells == null ? 1f : RoadSpeedMultiplier) * (Grounding == null ? 1f : 1f + DownhillBonus);

    private const float SlopeGradeDeadZone = 0.02f;
    private const float MaxUphillSlowdownAngleDegrees = 20f;
    private static readonly float UphillDeadZoneAngle = Mathf.Atan(SlopeGradeDeadZone);
    private static readonly float UphillCapAngle = Mathf.DegToRad(MaxUphillSlowdownAngleDegrees);
    private static readonly float UphillCapGrade = Mathf.Tan(UphillCapAngle);

    // Use the incline in the direction of travel. Contouring a hillside stays neutral.
    internal float SlopeSpeedFactor(int id, in UnitStats stats, Vector2 direction,
        Dictionary<Vector2I, Vector2[]> gradients = null)
    {
        if (Grounding == null) return 1f;
        float grade = Grounding.Field.Grade(Position[id], direction, gradients);
        if (grade <= -SlopeGradeDeadZone)
            return 1f + Mathf.Min(1f, (-grade - SlopeGradeDeadZone) / 0.33f) * DownhillBonus;
        if (grade <= SlopeGradeDeadZone) return 1f;

        float amount = grade >= UphillCapGrade ? 1f :
            (Mathf.Atan(grade) - UphillDeadZoneAngle) / (UphillCapAngle - UphillDeadZoneAngle);
        float cap = Mathf.Lerp(0.20f, 0.50f, Mathf.Clamp((stats.SizeTier - 1f) / 3f, 0f, 1f));
        return 1f - amount * cap * stats.UphillPenaltyMultiplier;
    }

    private float[] prismCharge;
    private int[] chargingIds, chargingSlots;
    internal int ChargingCount { get; private set; }
    internal int ChargingId(int slot) => chargingIds[slot];
    internal float PrismCharge(int id) => prismCharge?[id] ?? 0f;

    internal bool SetPrismCharge(int id, float seconds)
    {
        if (PrismCharge(id) == seconds) return false;
        if (prismCharge == null)
        {
            prismCharge = new float[Health.Length];
            chargingIds = new int[Health.Length];
            chargingSlots = new int[Health.Length];
        }
        if (seconds == 0f)
        {
            int slot = chargingSlots[id];
            int moved = chargingIds[--ChargingCount];
            chargingIds[slot] = moved;
            chargingSlots[moved] = slot;
        }
        else if (prismCharge[id] == 0f)
        {
            chargingSlots[id] = ChargingCount;
            chargingIds[ChargingCount++] = id;
        }
        prismCharge[id] = seconds;
        return Dirty[id] = true;
    }

    internal struct ArmyTotals
    {
        internal long Strength;
        // Cumulative max HP of every deployed unit, retained after death or retreat.
        internal double Health, DeployedMaxHealth;
        internal int Casualties;
    }
    internal ArmyTotals[] ArmyStatistics { get; set; }

    public float MaxFootprint { get; private set; }
    public int Alive { get; private set; }
    internal bool HasStructureAttackers { get; private set; }
    internal bool HasMeleeLunge { get; private set; }
    private byte[] magazineShotsFired;
    private int groundBeamAlive;
    internal bool HasGroundBeam => groundBeamAlive > 0;
    private SustainedBeamState[] sustainedBeamStates;
    internal ref SustainedBeamState BeamState(int id)
    {
        sustainedBeamStates ??= new SustainedBeamState[Health.Length];
        return ref sustainedBeamStates[id];
    }

    private SustainedBeamRayState[] secondBeamRays;
    internal ref SustainedBeamRayState SecondBeamRay(int id)
    {
        secondBeamRays ??= new SustainedBeamRayState[Health.Length];
        return ref secondBeamRays[id];
    }

    // Appends a stable soldier ID when the preallocated state has room.
    public int TrySpawn(byte type, byte faction, Vector3 position)
    {
        if (Count == Position.Length) return -1;
        int id = Count++;
        Type[id] = type;
        Faction[id] = faction;
        Position[id] = Goal[id] = OnTerrain(position);
        Health[id] = Catalog[type].Health;
        Target[id] = -1;
        Dirty[id] = true;
        RegisterSpawn(id, faction, type);
        return id;
    }

    public Vector3 OnTerrain(Vector3 point)
    {
        if (Grounding != null) point.Y = Grounding.Field.At(point.X, point.Z);
        return point;
    }

    public void RegisterSpawn(int id, byte faction, byte type)
    {
        AutonomousMovement?.InterruptBrain(id);
        FactionAlive[faction]++;
        Alive++;
        livingGroundTags.Add(faction, Catalog.Tags(type));
        ref readonly var stats = ref Catalog[type];
        if (ArmyStatistics != null)
        {
            ref var total = ref ArmyStatistics[faction];
            total.Strength += Catalog.BattleRating(type);
            total.Health += Health[id];
            total.DeployedMaxHealth += stats.Health;
        }
        if (Catalog.PrimaryRockets(type).Length > 1) nextRocketMount ??= new int[Health.Length];
        HasStructureAttackers |= stats.TargetsStructures;
        HasIndependentPrimary |= Catalog.IndependentPrimary(type).HasValue;
        HasMeleeLunge |= stats.MeleeLungeDistance > 0f;
        if (stats.Magazine.Size > 0) (magazineShotsFired ??= new byte[Health.Length])[id] = 0;
        if (stats.HasBeam) groundBeamAlive++;
        if (stats.SustainedBeam.Enabled && sustainedBeamStates != null) sustainedBeamStates[id] = default;
        if (secondBeamRays != null) secondBeamRays[id] = default;
        if (type == RuntimeUnitCatalog.RallyCommander) (Rally ??= new RallyPulse(Health.Length)).AddCommander(id);
        if (type == RuntimeUnitCatalog.Interceptor) (InterceptorIds ??= new List<int>()).Add(id);
        if (stats.ShieldEmitter.Enabled)
        {
            Shields ??= new ShieldSystem(Health.Length);
            Shields.AddMobile(id, stats.ShieldEmitter);
        }
        MaxFootprint = Mathf.Max(MaxFootprint, stats.Footprint);
    }
    // Unit, structure and bombard targets all spend shots from the same primary weapon.
    internal void SetPrimaryCooldown(int id, in UnitStats type, float fireRate = 1f)
    {
        Cooldown[id] = type.Magazine.Size == 0 ? type.Interval / fireRate :
            type.Magazine.AfterShot(ref magazineShotsFired[id], type.Interval, fireRate);
    }

    internal bool WalkerPassOverRequested { get; init; }
    internal bool WalkerPassOverActive { get; set; }
    public RuntimeUnitCatalog Catalog { get; }
    public HitFeedbackSystem HitFeedback { get; }
    public RangedRecoilSystem RangedRecoil { get; }
    public TerrainGrounding Grounding { get; }
    internal ElevationCombat ElevationDamage { get; init; } = ElevationCombat.Default;
    internal bool ElevationDamageEnabled { get; set; } = true;
    public UnitState(int capacity, RuntimeUnitCatalog catalog, HitFeedbackSystem hitFeedback = null, TerrainHeightField terrain = null, RangedRecoilSystem rangedRecoil = null)
    {
        Catalog = catalog;
        HitFeedback = hitFeedback;
        RangedRecoil = rangedRecoil;
        if (terrain != null) Grounding = new TerrainGrounding(terrain, capacity);
        Position = new Vector3[capacity]; Goal = new Vector3[capacity];
        Facing = new Vector2[capacity];
        Health = new float[capacity]; Cooldown = new float[capacity]; MoveSpeed = new float[capacity];
        Target = new int[capacity]; Faction = new byte[capacity]; Type = new byte[capacity];
        Dirty = new bool[capacity];
    }
    // =========================================================
    public bool IsShockwaveAttack(int id, int cadence)
    {
        completedAttacks ??= new byte[Health.Length];
        if (++completedAttacks[id] < cadence) return false;
        completedAttacks[id] = 0;
        return true;
    }

    public DeathFeedbackSystem DeathFeedback { get; set; }
    internal WreckField Wrecks { get; set; }
    internal ShieldSystem Shields { get; private set; }

    internal void AddShieldTower(StructureHealth tower, ShieldEmitterStats stats)
    {
        Shields ??= new ShieldSystem(Health.Length);
        Shields.AddTower(tower, stats);
    }

    // Stable soldier IDs let an attacker remember each defender for its lifetime.
    internal bool RecordFirstHit(int attacker, int defender)
    {
        firstHitTargets ??= new Dictionary<int, HashSet<int>>();
        if (!firstHitTargets.TryGetValue(attacker, out var targets))
        {
            targets = new HashSet<int>();
            firstHitTargets.Add(attacker, targets);
        }
        return targets.Add(defender);
    }

    internal void RestoreHealth(int id, float amount)
    {
        if ((uint)id >= (uint)Count || Health[id] <= 0f || amount <= 0f || !float.IsFinite(amount)) return;
        float restored = Mathf.Min(amount, Catalog[Type[id]].Health - Health[id]);
        if (restored <= 0f) return;
        Health[id] += restored;
        if (ArmyStatistics != null) ArmyStatistics[Faction[id]].Health += restored;
        Dirty[id] = true;
    }

    public void Damage(int id, float damage, int damageType = 0, bool melee = false, Vector2 heavyDirection = default, float heavyStrength = 0f, int attacker = -1, Vector2 deathImpulse = default,
        float secondaryDamage = 0f, int secondaryType = 0, bool creditInactiveAttacker = false, bool skipTierOneWreck = false)
    {
        if (id < 0 || id >= Count || !IsCombatant(id)) return;
        float previous = Health[id];
        ref readonly var defender = ref Catalog[Type[id]];
        float resolved = Mathf.Max(0f, damage);
        var impact = heavyStrength > 0f ? HitFeedback?.HeavyImpact : null;
        bool react = impact != null && impact.IncludesTier(defender.SizeTier) &&
            Shields?.IsProtecting(id) != true;
        if (secondaryDamage > 0f && DamageRules.IsActive(DamageRules.Migrate(secondaryType)))
        {
            float total = resolved + secondaryDamage;
            float remaining = Shields?.Absorb(id, total) ?? total;
            if (!DamageRules.DamageClassificationEnabled) resolved = remaining;
            else
            {
                float fraction = remaining / total;
                resolved = defender.Resistances.Resolve(resolved * fraction, damageType) +
                    defender.Resistances.Resolve(secondaryDamage * fraction, secondaryType);
            }
        }
        else
        {
            resolved = Shields?.Absorb(id, resolved) ?? resolved;
            resolved = defender.Resistances.Resolve(resolved, damageType);
        }
        Health[id] = Mathf.Max(0, previous - resolved);
        if (ArmyStatistics != null) ArmyStatistics[Faction[id]].Health -= previous - Health[id];
        if (Health[id] == 0)
        {
            CreditKill(attacker, id, creditInactiveAttacker);
            RecordDeath(id, deathImpulse, skipTierOneWreck);
        }
        else if (Health[id] < previous)
        {
            HitFeedback?.OnHit(id, melee);
            if (react) impact.Register(this, id, defender.SizeTier, heavyDirection, heavyStrength);
            Dirty[id] = true;
        }
    }

    internal void Kill(int id)
    {
        if (!IsCombatant(id)) return;
        if (ArmyStatistics != null) ArmyStatistics[Faction[id]].Health -= Health[id];
        Health[id] = 0;
        RecordDeath(id);
    }

    internal BattleCasualties CasualtyRecorder { get; set; }

    private void RecordDeath(int id, Vector2 deathImpulse = default, bool skipTierOneWreck = false)
    {
        Engagement?.Invalidate(id);
        CasualtyRecorder?.Record(Faction[id], Position[id]);
        BattleBadgeIds.Remove(id);
        if (Type[id] == RuntimeUnitCatalog.RallyCommander) Morale?.CommanderDied(id);
        PrimaryTurrets?.Remove(id);
        RoofWeapons?.Remove(id);
        FactionAlive[Faction[id]]--;
        Alive--;
        livingGroundTags.Remove(Faction[id], Catalog.Tags(Type[id]));
        if (ArmyStatistics != null)
        {
            ref var total = ref ArmyStatistics[Faction[id]];
            total.Strength -= Catalog.BattleRating(Type[id]);
            total.Casualties++;
        }
        Shields?.RemoveRecipient(id);
        firstHitTargets?.Remove(id);
        if (Catalog[Type[id]].HasBeam) groundBeamAlive--;
        if (Catalog[Type[id]].PrismBeam.Enabled) SetPrismCharge(id, 0f);
        if (sustainedBeamStates != null) sustainedBeamStates[id] = default;
        if (secondBeamRays != null) secondBeamRays[id] = default;
        bool wreck = Wrecks?.TryAdd(Position[id], Type[id], Facing[id]) == true;
        bool cosmeticWreck = !wreck && !(skipTierOneWreck && Catalog[Type[id]].SizeTier <= 1f) && Wrecks?.TryAddCosmetic(Position[id], Type[id], Facing[id]) == true;
        if (!wreck || deathImpulse != Vector2.Zero)
            DeathFeedback?.Emit(Position[id], Type[id], Faction[id], Facing[id], Catalog[Type[id]], Grounding?.Field,
                deathImpulse, allowFragments: !wreck && !cosmeticWreck);
        Dirty[id] = true;
    }
}
