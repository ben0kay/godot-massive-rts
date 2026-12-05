// Converts authored definitions into a compact lookup once per arena.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
namespace MassiveRts;

public readonly record struct ShockwaveStats(int EveryAttacks, float Radius, float Damage, float EdgeDamageFraction, bool RespectsCover);
public readonly record struct RangedRecoilStats(float Distance, float ReturnSeconds);

// Ground outline shared by the renderer and the circular simulation footprint.
public readonly record struct UnitOutline(int Sides, float RadiusX, float RadiusZ, float Rotation, bool IsChevron = false, bool IsHFrame = false, bool IsDrillRig = false, bool IsPike = false, bool IsDreadnaught = false, bool IsDeepFork = false, float ChevronBarrelScale = 1f, float ChevronBarrelElevation = 0f)
{
    private static readonly Vector2[] ChevronVertices =
    {
        new(0f, -0.40f), new(0.5f, 0.09f), new(0.5f, 0.25f),
        new(0f, -0.10f), new(-0.5f, 0.25f), new(-0.5f, 0.09f)
    };
    private static readonly Vector2[] HVertices =
    {
        new(-1f, -1f), new(-0.34f, -1f), new(-0.34f, -0.23f), new(0.34f, -0.23f),
        new(0.34f, -1f), new(1f, -1f), new(1f, 0.84f), new(0.34f, 0.84f),
        new(0.34f, 0.23f), new(-0.34f, 0.23f), new(-0.34f, 0.84f), new(-1f, 0.84f)
    };
    private static readonly Vector2[] DrillRigVertices =
    {
        new(-1f, -0.5f), new(-0.36f, -0.5f), new(0f, -1.5f), new(0.36f, -0.5f),
        new(1f, -0.5f), new(1f, 0.72f), new(-1f, 0.72f)
    };

    // The tip is forward (-Z). A wide rear bar joins the narrow spear shaft.
    private static readonly Vector2[] PikeVertices =
    {
        new(0f, -1f), new(0.24f, -0.62f), new(0.24f, 0.18f),
        new(1f, 0.18f), new(1f, 0.82f), new(-1f, 0.82f),
        new(-1f, 0.18f), new(-0.24f, 0.18f), new(-0.24f, -0.62f)
    };

    private static readonly Vector2[] DreadnaughtVertices =
    {
        new(0, -1), new(1, -0.48f), new(1, 1), new(-1, 1), new(-1, -0.48f)
    };

    private static readonly Vector2[] DeepForkVertices =
    {
        new(0.44f, -1f), new(0.82f, -1f), new(1f, -0.70f), new(1f, 0.72f),
        new(0.80f, 1f), new(-0.80f, 1f), new(-1f, 0.72f), new(-1f, -0.70f),
        new(-0.82f, -1f), new(-0.44f, -1f), new(-0.34f, 0.20f), new(0.34f, 0.20f)
    };

    public float DrillLengthFromOrigin => -DrillRigVertices[2].Y * RadiusZ;

    public float Footprint => IsChevron ? Mathf.Max(RadiusX, BarrelBack + BarrelLength) : IsDeepFork ? Mathf.Max(
        new Vector2(RadiusX * 0.82f, RadiusZ).Length(), new Vector2(RadiusX, RadiusZ * 0.72f).Length()) : IsDreadnaught ? 1f : IsDrillRig
        ? Mathf.Max(DrillLengthFromOrigin, new Vector2(RadiusX, RadiusZ * 0.72f).Length())
        : IsPike ? Mathf.Max(RadiusZ, new Vector2(RadiusX, RadiusZ * 0.82f).Length())
        : IsHFrame ? new Vector2(RadiusX, RadiusZ).Length() : Mathf.Max(RadiusX, RadiusZ);
    public float BarrelWidth => RadiusX * 0.25f;
    public float BarrelBack => RadiusZ * 0.38f;
    public float BarrelLength => (RadiusZ - BarrelBack) * ChevronBarrelScale;
    // Preserve the original full-length collision clearance while projecting the
    // elevated barrel into XZ for the editor and the real muzzle position.
    public float BarrelFront => IsChevron
        ? BarrelBack + BarrelLength * Mathf.Cos(ChevronBarrelElevation) : RadiusZ;
    public float BarrelRise => BarrelLength * Mathf.Sin(ChevronBarrelElevation);
    public Vector3 ArtilleryBarrelMount(float height) => new(0f, height * 0.32f, -BarrelBack);
    public Vector3 ArtilleryBarrelTip(float height) => new(0f, height * 0.32f + BarrelRise, -BarrelFront);

    public Vector2 Vertex(int index)
    {
        if (IsDeepFork) return DeepForkVertices[index] * new Vector2(RadiusX, RadiusZ);
        if (IsDreadnaught) return DreadnaughtVertices[index] * new Vector2(RadiusX, RadiusZ);
        if (IsPike) return PikeVertices[index] * new Vector2(RadiusX, RadiusZ);
        if (IsDrillRig) return DrillRigVertices[index] * new Vector2(RadiusX, RadiusZ);
        if (IsHFrame) return HVertices[index] * new Vector2(RadiusX, RadiusZ);
        if (IsChevron) return ChevronVertices[index] * (RadiusX * 2f);
        float angle = Rotation + Mathf.Tau * index / Sides;
        return new Vector2(Mathf.Cos(angle) * RadiusX, Mathf.Sin(angle) * RadiusZ);
    }

    public static float EffectiveSize(UnitDefinition definition) =>
        float.IsFinite(definition.SizeMultiplier) && definition.SizeMultiplier > 0f
            ? Mathf.Clamp(definition.SizeMultiplier, 0.5f, 3f) : 1f;

    public static UnitOutline FromDefinition(UnitDefinition definition, float size)
    {
        float width = float.IsFinite(definition.Width) && definition.Width > 0f ? definition.Width : 0.8f;
        float legacyRadius = float.IsFinite(definition.FootprintRadius) && definition.FootprintRadius > 0f
            ? definition.FootprintRadius : 0.57f;
        float diamondLongRadius = definition.Shape == UnitShape.Diamond
            ? Mathf.Max(width * 0.707107f, legacyRadius) * size * 0.96f : 0f;
        if (definition.Shape == UnitShape.Dreadnaught)
            return new UnitOutline(5, Mathf.Clamp(width, 2f, 20f) * size * 0.5f,
                (float.IsFinite(definition.HullLength) ? Mathf.Clamp(definition.HullLength, 3f, 30f) : 14f) * size * 0.5f, 0f, IsDreadnaught: true);
        UnitOutline outline = FromDimensions(definition.Shape, width * size, diamondLongRadius);
        if (outline.IsChevron)
        {
            float scale = float.IsFinite(definition.ArtilleryBarrelLengthMultiplier)
                ? Mathf.Clamp(definition.ArtilleryBarrelLengthMultiplier, 0.5f, 4f) : 1f;
            float elevation = float.IsFinite(definition.ArtilleryBarrelElevationDegrees)
                ? Mathf.Clamp(definition.ArtilleryBarrelElevationDegrees, 0f, 75f) : 0f;
            return outline with { ChevronBarrelScale = scale, ChevronBarrelElevation = Mathf.DegToRad(elevation) };
        }
        return outline;
    }

    private static UnitOutline FromDimensions(UnitShape shape, float width, float diamondLongRadius)
    {
        float halfWidth = width * 0.5f;
        float squareRadius = width / Mathf.Sqrt(2f);
        float triangleRadius = width / Mathf.Sqrt(3f);
        float pentagonRadius = width / (1f + Mathf.Cos(Mathf.Pi / 5f));
        return shape switch
        {
            UnitShape.Circle => new(16, halfWidth, halfWidth, 0f),
            UnitShape.Square => new(4, squareRadius, squareRadius, Mathf.Pi * 0.25f),
            UnitShape.Triangle => new(3, triangleRadius, triangleRadius, -Mathf.Pi * 0.5f),
            // Same short rear edge as Triangle, but twice the nose-to-tail length.
            UnitShape.LongTriangle => new(3, triangleRadius, triangleRadius * 2f, -Mathf.Pi * 0.5f),
            UnitShape.Diamond => new(4, Mathf.Max(halfWidth, diamondLongRadius), halfWidth, 0f),
            UnitShape.Pentagon => new(5, pentagonRadius, pentagonRadius, -Mathf.Pi * 0.5f),
            UnitShape.Chevron => new(6, halfWidth, width * 0.60f, 0f, IsChevron: true),
            // Siege Ram: 1.5x authored size plus a 17/15 length proportion factor.
            // Together these give 1.7x the previous longitudinal dimensions;
            // the same outline drives placement, rendering and circular clearance.
            UnitShape.SiegeRam => new(4, halfWidth * 1.41421356f, width * 1.12f * (17f / 15f), Mathf.Pi * 0.25f),
            UnitShape.Obliterator => new(5, halfWidth, width * 0.78f, -Mathf.Pi * 0.5f),
            UnitShape.Prism => new(6, halfWidth, width * 0.88f, -Mathf.Pi * 0.5f),
            UnitShape.DeepFork => new(DeepForkVertices.Length, halfWidth, width * 0.38f, 0f, IsDeepFork: true),
            UnitShape.Pike => new(PikeVertices.Length, halfWidth, width * 0.74f, 0f, IsPike: true),
            UnitShape.DrillRig => new(DrillRigVertices.Length, halfWidth, width * 0.70f, 0f, IsDrillRig: true),
            UnitShape.HFrame => new(12, halfWidth, width * 0.57f, 0f, IsHFrame: true),
            UnitShape.Hexagon => new(6, halfWidth, halfWidth, -Mathf.Pi * 0.5f),
            _ => throw new ArgumentOutOfRangeException(nameof(shape))
        };
    }
}

// The reload replaces the ordinary shot interval after the final shot.
public readonly record struct WeaponMagazine(byte Size, float ReloadSeconds)
{
    internal static WeaponMagazine Compile(UnitDefinition unit, bool supported) =>
        supported && unit.MagazineSize > 0 && float.IsFinite(unit.MagazineReloadSeconds) && unit.MagazineReloadSeconds > 0f
            ? new((byte)Mathf.Clamp(unit.MagazineSize, 1, byte.MaxValue), unit.MagazineReloadSeconds)
            : default;

    internal float AfterShot(ref byte shotsFired, float interval, float fireRate = 1f)
    {
        if (Size == 0 || ++shotsFired < Size) return interval / fireRate;
        shotsFired = 0;
        return ReloadSeconds / fireRate;
    }

    internal double AverageInterval(double interval) =>
        Size == 0 ? interval : ((Size - 1) * interval + ReloadSeconds) / Size;
}

public readonly record struct UnitStats(string Id, string Name, UnitShape Shape, UnitOutline Outline, float Height,
    float Footprint, float Health, float Speed, float Damage, float Interval, float Reach,
    DamageResistances Resistances, bool Ranged, int ProjectileType, float MinimumFireRange,
    bool CleaveEnabled, float CleaveExtraReach, float CleaveCosineSquared, float CleaveSecondaryFraction, int CleaveMaxAdditionalTargets, float MeleeFacingCosineSquared, TrampleStats Trample, float AccelerationRateOverride, ShockwaveStats Shockwave, RangedRecoilStats RangedRecoil,
    int DamageType, TargetCategory AllowedTargets, TargetPreference PreferredTarget,
    float StructureDetectionRange, float TurnDegreesPerSecond, float MeleeLungeDistance, ConditionalDamage Conditional,
    float SizeTier, PrismBeamStats PrismBeam, ShieldEmitterStats ShieldEmitter, float MaximumSlopeDegrees = 90f, WeaponMagazine Magazine = default, SustainedBeamStats SustainedBeam = default,
    float UphillPenaltyMultiplier = 1f, float TerrainTiltMultiplier = 1f, BeamImpactSplashStats BeamImpactSplash = default)
{
    internal bool HasBeam => PrismBeam.Enabled || SustainedBeam.Enabled;
    internal bool DirectFire(ProjectileCatalog projectiles) =>
        !Ranged || HasBeam || projectiles.Flight(ProjectileType).ObstacleFire == ObstacleFireMode.RequiresDirectLineOfSight;

    public float AgainstUnits(float amount) => amount * Conditional.Units;
    public float AgainstStructures(float amount) => amount * Conditional.Structures;
    public int UnitDamageType => DamageType;
    public int StructureDamageType => DamageType;
    public bool TargetsUnits => (AllowedTargets & TargetCategory.Units) != 0;
    public bool TargetsStructures => (AllowedTargets & TargetCategory.Structures) != 0;
    public float MeleeAttackRadius => Footprint + CleaveExtraReach;
    public float MeleeDetectionReach => CleaveExtraReach > 0f
        ? Mathf.Max(Reach, MeleeAttackRadius + CombatSystem.MeleeContactTolerance) : Reach;
    public float AttackReach(in UnitStats defender) => Ranged ? Reach : Reach + defender.Footprint;
}

[Tool]
[GlobalClass]
public partial class UnitCatalog : Resource
{
    [Export] public Godot.Collections.Array<UnitDefinition> Definitions { get; set; } = new();

    [Export] public Godot.Collections.Array<UnitDefinition> Aircraft { get; set; } = new();

    [Export] public bool WeaponMagazinesEnabled { get; set; } = true;
    [Export] public bool SustainedBeamsEnabled { get; set; } = true;
    [Export] public bool SustainedBeamSecondEmittersEnabled { get; set; } = true;
    [Export] public bool BeamImpactSplashEnabled { get; set; } = true;

    public UnitRoster ReadRoster() => new(Definitions, Aircraft);

    public RuntimeUnitCatalog Compile(float movementScale) => new(ReadRoster(), movementScale, WeaponMagazinesEnabled, SustainedBeamsEnabled, BeamImpactSplashEnabled, SustainedBeamSecondEmittersEnabled);
}

public readonly record struct AuthoredUnit(UnitDefinition Definition, UnitDomain Domain)
{
    public string Id => Definition.Id;
}

public sealed class UnitRoster
{
    private readonly Dictionary<string, AuthoredUnit> byId = new(StringComparer.Ordinal);
    public IReadOnlyList<AuthoredUnit> All { get; }

    public bool TryGetUnit(string id, out AuthoredUnit entry)
    {
        entry = default;
        return id != null && byId.TryGetValue(id, out entry);
    }
    public IReadOnlyList<UnitDefinition> Ground { get; }
    public IReadOnlyList<UnitDefinition> Air { get; }

    internal UnitRoster(IEnumerable<UnitDefinition> definitions, IEnumerable<UnitDefinition> legacyAircraft)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var all = new List<AuthoredUnit>();
        var ground = new List<UnitDefinition>();
        var air = new List<UnitDefinition>();
        Add(definitions, false);
        if (legacyAircraft != null) Add(legacyAircraft, true);
        All = all.AsReadOnly();
        Ground = ground.AsReadOnly();
        Air = air.AsReadOnly();

        void Add(IEnumerable<UnitDefinition> source, bool legacyAir)
        {
            foreach (var definition in source)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.Id))
                    throw new ArgumentException("Catalogue entries require nonempty unit IDs.");
                var domain = definition.AuthoredDomain ?? (legacyAir ? UnitDomain.Air : UnitDomain.Ground);
                if (!Enum.IsDefined(domain) || (legacyAir && domain != UnitDomain.Air))
                    throw new ArgumentException($"Invalid movement domain for unit '{definition.Id}'. Legacy Aircraft entries must use Air.");
                var entry = new AuthoredUnit(definition, domain);
                if (!byId.TryAdd(entry.Id, entry))
                    throw new ArgumentException($"Duplicate unit ID '{entry.Id}'. Register it once in Definitions.");
                all.Add(entry);
                (domain == UnitDomain.Air ? air : ground).Add(definition);
            }
        }
    }
}

public readonly record struct RuntimeUnitEntry(UnitDefinition Definition, UnitDomain Domain, int TagType,
    string Name, UnitTags Tags, float SizeTier, int BattleRating, float Health, float Damage, float Interval, float Reach)
{
    public string Id { get; } = Definition.Id;
    public string Role { get; } = Definition.Role;
    public int CreditPrice { get; } = Definition.CreditPrice;
    public AuthoredUnit Identity => new(Definition, Domain);
    internal byte GroundIndex => Domain == UnitDomain.Ground
        ? (byte)TagType : throw new InvalidOperationException($"Aircraft '{Id}' has no ground index.");
}

public sealed class RuntimeUnitCatalog
{
    public const string CircleId = "circle_infantry", SquareId = "square_infantry", TriangleId = "triangle_archer",
        DiamondId = "diamond_cavalry", PentagonId = "pentagon_elite", HexagonId = "hexagon_siege", ChevronId = "chevron_artillery", BreacherId = "h_breacher",
        LongTriangleId = "long_triangle_marksman", WorkerId = "worker", PikemanId = "pikeman", DreadnaughtId = "dreadnaught", TwinRocketLauncherId = "twin_rocket_launcher", PrismLanceId = "prism_lance", MobileGeneratorId = "mobile_generator", ObliteratorId = "obliterator", SiegeRamId = "siege_ram", InterceptorId = "interceptor_infantry", RallyCommanderId = "rally_commander", TankId = "tank", LightTankId = "light_tank", TankDestroyerId = "tank_destroyer", JackalId = "jackal", StriderId = "strider", AntiTankInfantryId = "anti_tank_infantry", MonolithId = "monolith";
    // Explicit dense mapping. Save files store IDs and never depend on these indices.
    public const byte Circle = 0, Square = 1, Triangle = 2, Diamond = 3, Pentagon = 4, Hexagon = 5, Chevron = 6, Breacher = 7, LongTriangle = 8, Worker = 9, Pikeman = 10, Dreadnaught = 11, TwinRocketLauncher = 12, PrismLance = 13, MobileGenerator = 14, Obliterator = 15, SiegeRam = 16, Interceptor = 17, RallyCommander = 18, Tank = 19, LightTank = 20, TankDestroyer = 21, Jackal = 22, Strider = 23, AntiTankInfantry = 24, Monolith = 25;
    private static readonly string[] OrderedIds = { CircleId, SquareId, TriangleId, DiamondId, PentagonId, HexagonId, ChevronId, BreacherId, LongTriangleId, WorkerId, PikemanId, DreadnaughtId, TwinRocketLauncherId, PrismLanceId, MobileGeneratorId, ObliteratorId, SiegeRamId, InterceptorId, RallyCommanderId, TankId, LightTankId, TankDestroyerId, JackalId, StriderId, AntiTankInfantryId, MonolithId };
    private readonly UnitStats[] stats = new UnitStats[OrderedIds.Length];
    private readonly UnitTags[] tags;
    private readonly Dictionary<string, RuntimeUnitEntry> entriesById = new(StringComparer.Ordinal);
    private readonly AirUnitStats[] airStats;
    private readonly int[] battleRatings = new int[OrderedIds.Length];
    private readonly Dictionary<string, byte> indices = new(StringComparer.Ordinal);
    public DamageRules DamageRules { get; }
    public ProjectileCatalog Projectiles { get; }
    internal bool SustainedBeamsEnabled { get; }
    private readonly MountedRocket[][] primaryRockets = new MountedRocket[OrderedIds.Length][];
    private readonly MountedRocket[][] independentRockets = new MountedRocket[OrderedIds.Length][];
    private readonly SmokeVisual[] weaponSmoke = new SmokeVisual[OrderedIds.Length];
    internal SmokeVisual WeaponSmoke(int type) => weaponSmoke[type];
    private readonly WeaponHitExtras[] weaponExtras = new WeaponHitExtras[OrderedIds.Length];
    internal WeaponHitExtras WeaponExtras(int type) => weaponExtras[type];
    internal WeaponHitExtras DreadnaughtGunExtras { get; private set; }
    internal TrailVisual InterceptorTrail { get; private set; } = TrailVisual.Legacy;
    internal WeaponHitExtras InterceptorExtras { get; private set; }
    private readonly UnitDefinition[] definitionsByType = new UnitDefinition[OrderedIds.Length];
    internal MountedRocket[] PrimaryRockets(int type) => primaryRockets[type];
    private readonly PrimaryTurret?[] primaryTurrets = new PrimaryTurret?[OrderedIds.Length];
    private readonly RoofWeapon?[] roofWeapons = new RoofWeapon?[OrderedIds.Length];
    internal RoofWeapon? RoofWeaponFor(int type) => roofWeapons[type];
    internal PrimaryTurret? IndependentPrimary(int type) => primaryTurrets[type];
    internal MountedRocket[] IndependentRockets(int type) => independentRockets[type];
    internal UnitDefinition Definition(int type) => definitionsByType[type];
    internal (int Projectile, Vector4 Min, Vector4 Max, float Interval, float Damage) DreadnaughtGuns { get; }

    private readonly bool[] passOverPairs;

    internal bool HasCrowdPassOverPairs => passOverPairs != null;

    // Ground type indices only.
    internal bool IgnoresCrowdPair(int first, int second) =>
        passOverPairs != null && (uint)first < (uint)GroundCount && (uint)second < (uint)GroundCount
        && passOverPairs[first * GroundCount + second];

    public int Count => GroundCount;
    public int GroundCount => stats.Length;
    public int AirCount => airStats.Length;
    public int AllCount => entriesById.Count;
    public IReadOnlyList<RuntimeUnitEntry> All { get; }
    public IReadOnlyList<RuntimeUnitEntry> Ground { get; }
    public IReadOnlyList<RuntimeUnitEntry> Air { get; }

    public bool TryGetUnit(string id, out RuntimeUnitEntry entry)
    {
        entry = default;
        return id != null && entriesById.TryGetValue(id, out entry);
    }

    internal ref readonly AirUnitStats AircraftStats(string id)
    {
        if (!TryGetUnit(id, out var entry) || entry.Domain != UnitDomain.Air)
            throw new ArgumentException($"Aircraft '{id}' is missing from the compiled catalogue.");
        return ref airStats[entry.TagType - GroundCount];
    }
    public float MaxSpeed { get; }
    public float MaxFootprint { get; }
    public bool HasRangedRecoil { get; }
    public ref readonly UnitStats this[int index] => ref stats[index];
    // Tag type indices extend the ground index space with the authored aircraft catalogue.
    public bool TryResolveTagType(string id, out int type)
    {
        bool found = TryGetUnit(id, out var entry);
        type = found ? entry.TagType : -1;
        return found;
    }

    public UnitTags Tags(int type) => tags[type];
    public bool HasTag(int type, UnitTags tag) => tag != UnitTags.None && HasAllTags(type, tag);
    public bool HasAnyTags(int type, UnitTags mask) => (Tags(type) & mask) != 0;
    public bool HasAllTags(int type, UnitTags mask) => (Tags(type) & mask) == mask;

    internal int BattleRating(byte type) => battleRatings[type];
    public bool TryResolve(string id, out byte index)
    {
        index = 0;
        return id != null && indices.TryGetValue(id, out index);
    }

    public RuntimeUnitCatalog(IEnumerable<UnitDefinition> definitions, float movementScale,
        Godot.Collections.Array<UnitDefinition> aircraft = null)
        : this(new UnitRoster(definitions, aircraft), movementScale) { }

    internal RuntimeUnitCatalog(UnitRoster roster, float movementScale, bool magazinesEnabled = true, bool sustainedBeamsEnabled = true, bool beamImpactSplashEnabled = true, bool sustainedBeamSecondEmittersEnabled = true)
    {
        SustainedBeamsEnabled = sustainedBeamsEnabled;
        tags = new UnitTags[OrderedIds.Length + roster.Air.Count];
        airStats = new AirUnitStats[roster.Air.Count];
        DamageRules = new DamageRules();
        Projectiles = new ProjectileCatalog(movementScale);
        var byId = roster.Ground.ToDictionary(definition => definition.Id, StringComparer.Ordinal);
        // Older custom catalogues can keep their five authored definitions.
        if (byId.Count == Hexagon && !byId.ContainsKey(HexagonId))
        {
            var hexagon = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/HexagonSiege.tres");
            if (hexagon != null) byId.Add(HexagonId, hexagon);
        }
        // Custom catalogues authored before ART1 retain their existing overrides.
        if (byId.Count == Chevron && !byId.ContainsKey(ChevronId))
        {
            var artillery = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/ChevronArtillery.tres");
            if (artillery != null) byId.Add(ChevronId, artillery);
        }
        if (byId.Count == Breacher && !byId.ContainsKey(BreacherId))
        {
            var breacher = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/HBreacher.tres");
            if (breacher != null) byId.Add(BreacherId, breacher);
        }
        // Pre-marksman saved/custom catalogues can continue loading unchanged.
        if (byId.Count == LongTriangle && !byId.ContainsKey(LongTriangleId))
        {
            var marksman = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/LongTriangleMarksman.tres");
            if (marksman != null) byId.Add(LongTriangleId, marksman);
        }
        if (byId.Count == Worker && !byId.ContainsKey(WorkerId))
        {
            var worker = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Worker.tres");
            if (worker != null) byId.Add(WorkerId, worker);
        }
        if (byId.Count == Pikeman && !byId.ContainsKey(PikemanId))
        {
            var pikeman = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Pikeman.tres");
            if (pikeman != null) byId.Add(PikemanId, pikeman);
        }
        if (!byId.ContainsKey(DreadnaughtId))
        {
            var definition = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Dreadnaught.tres");
            if (definition != null) byId.Add(DreadnaughtId, definition);
        }
        if (!byId.ContainsKey(TwinRocketLauncherId))
        {
            var definition = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/TwinRocketLauncher.tres");
            if (definition != null) byId.Add(TwinRocketLauncherId, definition);
        }
        if (!byId.ContainsKey(PrismLanceId))
        {
            var definition = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/PrismLance.tres");
            if (definition != null) byId.Add(PrismLanceId, definition);
        }
        if (!byId.ContainsKey(MobileGeneratorId))
        {
            var definition = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/MobileGenerator.tres");
            if (definition != null) byId.Add(MobileGeneratorId, definition);
        }
        if (!byId.ContainsKey(ObliteratorId))
        {
            var definition = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Obliterator.tres");
            if (definition != null) byId.Add(ObliteratorId, definition);
        }
        if (!byId.ContainsKey(SiegeRamId))
        {
            var ram = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/SiegeRam.tres");
            if (ram != null) byId.Add(SiegeRamId, ram);
        }
        if (!byId.ContainsKey(InterceptorId))
        {
            var interceptor = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Interceptor.tres");
            if (interceptor != null) byId.Add(InterceptorId, interceptor);
        }
        if (!byId.ContainsKey(RallyCommanderId))
        {
            var commander = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/RallyCommander.tres");
            if (commander != null) byId.Add(RallyCommanderId, commander);
        }
        if (!byId.ContainsKey(TankId))
        {
            var tank = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Tank.tres");
            if (tank != null) byId.Add(TankId, tank);
        }
        if (!byId.ContainsKey(LightTankId))
        {
            var lightTank = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/LightTank.tres");
            if (lightTank != null) byId.Add(LightTankId, lightTank);
        }
        if (!byId.ContainsKey(TankDestroyerId))
        {
            var destroyer = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/TankDestroyer.tres");
            if (destroyer != null) byId.Add(TankDestroyerId, destroyer);
        }
        if (!byId.ContainsKey(JackalId))
        {
            var jackal = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Jackal.tres");
            if (jackal != null) byId.Add(JackalId, jackal);
        }
        if (!byId.ContainsKey(StriderId))
        {
            var strider = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Strider.tres");
            if (strider != null) byId.Add(StriderId, strider);
        }
        if (!byId.ContainsKey(AntiTankInfantryId))
        {
            var infantry = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/AntiTankInfantry.tres");
            if (infantry != null) byId.Add(AntiTankInfantryId, infantry);
        }
        if (!byId.ContainsKey(MonolithId))
        {
            var monolith = GD.Load<UnitDefinition>("res://GAMEPLAY/UNITS/DEFINITIONS/Monolith.tres");
            if (monolith != null) byId.Add(MonolithId, monolith);
        }
        if (byId.Count != Count) throw new ArgumentException($"The catalogue requires {Count} unit definitions.");
        bool hasRangedRecoil = false;
        for (byte i = 0; i < Count; i++)
        {
            string id = OrderedIds[i];
            if (!byId.TryGetValue(id, out UnitDefinition d)) throw new ArgumentException($"Missing unit definition {id}.");
            if (!Enum.IsDefined(d.Shape) || !Enum.IsDefined(d.Style)) throw new ArgumentException($"Invalid shape or attack style for {id}.");
            float size = UnitOutline.EffectiveSize(d);
            UnitOutline outline = UnitOutline.FromDefinition(d, size);
            float footprint = outline.Footprint;
            if (outline.IsDreadnaught != (i == Dreadnaught))
                throw new ArgumentException("The Dreadnaught shape belongs to the dreadnaught unit definition.");
            if (i == Dreadnaught)
                DreadnaughtGuns = (Projectiles.Register(d.Projectile), d.TurretMinimumRanges, d.TurretMaximumRanges,
                    ClampStat(d.TurretShotInterval, 0.05f, 5f, 0.15f), ClampStat(d.TurretDamage, 0f, 200f, 3f));
            definitionsByType[i] = d;
            weaponSmoke[i] = d.WeaponSmoke?.Compile() ?? SmokeVisual.Legacy;
            tags[i] = d.Tags;
            weaponExtras[i] = d.DamageExtras?.Compile() ?? default;
            if (i == Dreadnaught) DreadnaughtGunExtras = d.TurretDamageExtras?.Compile() ?? default;
            if (i == Interceptor)
            {
                InterceptorExtras = d.InterceptorDamageExtras?.Compile() ?? default;
                InterceptorTrail = d.InterceptorTrail?.Compile() ?? TrailVisual.Legacy;
            }
            var sustained = SustainedBeamStats.Compile(d, size, sustainedBeamSecondEmittersEnabled);
            var primary = new List<MountedRocket>();
            var independent = new List<MountedRocket>();
            foreach (var mount in d.RocketMounts ?? new())
            {
                if (mount is { IndependentAim: true, AttachToPrimaryTurret: true, Projectile: not null })
                {
                    if (roofWeapons[i].HasValue) throw new ArgumentException($"Unit {id} has multiple roof weapons.");
                    roofWeapons[i] = new RoofWeapon(CompileMount(mount, d, size),
                        mount.MuzzleOffset * size, Mathf.DegToRad(ClampStat(mount.RotationSpeed, 1f, 720f, 240f)),
                        Mathf.DegToRad(ClampStat(mount.AlignmentTolerance, .1f, 90f, 5f)));
                    continue;
                }
                if (mount is { IndependentAim: true, ReplacePrimaryWeapon: true } &&
                    d.Style == AttackStyle.Ranged && !d.PrismBeamEnabled)
                {
                    if (primaryTurrets[i].HasValue) throw new ArgumentException($"Unit {id} has multiple primary weapons.");
                    var weapon = CompileMount(mount, d, size);
                    primaryTurrets[i] = new PrimaryTurret(weapon, Mathf.DegToRad(mount.YawDegrees),
                        Mathf.DegToRad(ClampStat(mount.RotationSpeed, 1f, 720f, 100f)),
                        Mathf.DegToRad(ClampStat(mount.RotationArc, 0f, 360f, 360f) * .5f),
                        Mathf.DegToRad(ClampStat(mount.AlignmentTolerance, .1f, 90f, 3f)),
                        mount.FireWhileMoving, d.AllowedTargets & mount.AllowedTargets,
                        mount.MuzzleOffset * size, mount.CasingPortOffset * size,
                        mount.EjectShellCasings || d.EjectShellCasings,
                        ClampStat(mount.CasingScale < 0f ? d.ShellCasingScale : mount.CasingScale, .1f, 4f, 1f),
                        mount.BarrelRecoilEnabled ? ClampStat(mount.RecoilDistance, 0f, 4f, .24f) * size : 0f,
                        ClampStat(mount.RecoilRecoverySeconds, .05f, 2f, .32f));
                    continue;
                }
                if (mount == null || (mount.IndependentAim && mount.Projectile == null && !mount.TwinMinigunModel))
                    continue;
                var destination = mount.IndependentAim ? independent : primary;
                destination.Add(CompileMount(mount, d, size));
            }
            // Older custom Dreadnaught definitions still carry the original cannon fields.
            if (i == Dreadnaught && independent.Count == 0 && d.TurretRocketProjectile != null)
            {
                independent.Add(CompileMount(new RocketMount
                {
                    IndependentAim = true, Position = Vector3.Up * (Positive(d.Height, 2.2f) * 0.9f),
                    ModelScale = new Vector3(0.52f, 0.48f, 2.05f),
                    Projectile = d.TurretRocketProjectile, MinimumRange = d.TurretRocketMinimumRange,
                    MaximumRange = d.TurretRocketMaximumRange, Interval = d.TurretRocketInterval,
                    Damage = d.TurretRocketDamage
                }, d, size));
            }
            var turret = primaryTurrets[i];
            primaryRockets[i] = turret.HasValue ? Array.Empty<MountedRocket>() : primary.ToArray();
            independentRockets[i] = independent.ToArray();
            bool combat = d.AllowedTargets != TargetCategory.None;
            bool ranged = combat && d.Style == AttackStyle.Ranged;
            bool beam = ranged && (d.PrismBeamEnabled || sustained.Enabled);
            var prism = new PrismBeamStats(ranged && d.PrismBeamEnabled,
                ClampStat(d.PrismChargeSeconds, 0.05f, 20f, 3f),
                ClampStat(d.PrismBeamRadius, 0.01f, 2f, 0.25f),
                Mathf.Clamp(d.PrismMaxHits, 1, PrismBeamStats.MaxHitCapacity),
                ClampStat(d.PrismFlashSeconds, 0.02f, 1f, 0.18f));
            float reach = turret?.Weapon.MaximumRange ?? (!beam && ranged && primary.Count > 0 ? primary[0].MaximumRange : Positive(d.Reach, 1.6f));
            if (!ranged) reach *= size;
            float angle = float.IsFinite(d.CleaveAngleDegrees) ? Mathf.Clamp(d.CleaveAngleDegrees, 1f, 180f) : 100f;
            float cosine = Mathf.Max(0f, Mathf.Cos(Mathf.DegToRad(angle * 0.5f)));
            float facingCosine = Mathf.Max(0f, Mathf.Cos(Mathf.DegToRad(ClampStat(d.MeleeFacingAngleDegrees, 1f, 180f, 100f) * 0.5f)));
            float secondary = float.IsFinite(d.CleaveSecondaryFraction) ? Mathf.Clamp(d.CleaveSecondaryFraction, 0f, 1f) : 0.65f;
            var trample = new TrampleStats(d.TrampleEnabled && combat && d.Style == AttackStyle.Melee,
                ClampStat(d.TrampleRunUp, 0.5f, 10f, 2f),
                ClampStat(d.TrampleDistance, 0.5f, 12f, 5.5f),
                ClampStat(d.TrampleEfficiency, 0.1f, 4f, 1f),
                ClampStat(d.TrampleDamageMultiplier, 0f, 4f, 1.35f),
                ClampStat(d.ChargeResistance, 0.01f, 4f, 0.30f),
                Mathf.Clamp(d.TrampleMaxHits, 1, 6));
            float accelerationSeconds = ClampStat(d.AccelerationSecondsOverride, 0f, 5f, 0f);
            int shockwaveCadence = !combat || ranged ? 0 : Mathf.Clamp(d.ShockwaveEveryAttacks, 0, byte.MaxValue);
            float shockwaveDamage = Positive(d.ShockwaveDamage, 50f);
            var recoil = new RangedRecoilStats(ranged && d.RangedRecoilEnabled
                    ? ClampStat(d.RangedRecoilDistance, 0f, 4f, 0.12f) : 0f,
                ClampStat(d.RangedRecoilReturnSeconds, 0.05f, 2f, 0.18f));
            hasRangedRecoil |= recoil.Distance > 0f;
            var shockwave = new ShockwaveStats(shockwaveCadence,
                ClampStat(Positive(d.ShockwaveBaseRadius, 4f), 0.1f, 64f, 4f) * size,
                shockwaveDamage, d.EffectiveShockwaveOuterDamage(shockwaveDamage) / shockwaveDamage, d.ShockwaveRespectsCover);
            stats[i] = new UnitStats(id, string.IsNullOrWhiteSpace(d.DisplayName) ? id : d.DisplayName, d.Shape,
                outline, Positive(d.Height, 1.1f) * size, footprint, Positive(d.Health, 100f), Positive(d.Speed, 5f) * movementScale,
                combat ? turret?.Weapon.Damage ?? (MassiveRts.DamageRules.ExplicitlyUnarmed(d.DamageType) ? 0f : Positive(d.Damage, 20f)) : 0f,
                turret?.Weapon.Interval ?? (!beam && ranged && primary.Count > 0 ? primary[0].Interval : Positive(d.Interval, 0.9f)), reach,
                new DamageResistances(d.DamageResistancePercent), ranged,
                ranged && !beam ? turret?.Weapon.Projectile ?? (primary.Count == 0 ? Projectiles.Register(d.Projectile) : primary[0].Projectile) : -1,
                ranged ? turret?.Weapon.MinimumRange ?? (!beam && primary.Count > 0 ? primary[0].MinimumRange : ClampStat(d.MinimumFireRange, 0f, reach, 0f)) : 0f,
                d.CleaveEnabled && d.Style == AttackStyle.Melee, d.EffectiveCleaveExtraReach, cosine * cosine, secondary, Mathf.Clamp(d.CleaveMaxAdditionalTargets, 0, UnitDefinition.MaxCleaveAdditionalTargets),
                facingCosine * facingCosine, trample,
                accelerationSeconds > 0f ? 1f / accelerationSeconds : 0f, shockwave, recoil,
                combat ? turret?.Weapon.DamageType ?? DamageRules.DamageType(d.DamageType, !ranged ? WeaponDamageType.Melee :
                    WeaponDamageType.Energy)
                    : (int)WeaponDamageType.None, beam ? d.AllowedTargets & TargetCategory.Units : turret?.Targets ?? d.AllowedTargets, d.PreferredTarget,
                ClampStat(d.StructureDetectionRange, 0f, 100f, 12f), ClampStat(d.TurnDegreesPerSecond, 0f, 720f, 0f),
                ranged ? 0f : ClampStat(d.MeleeLungeDistance, 0f, 1f, 0f),
                new ConditionalDamage(ConditionalDamage.FromLegacyPercent(d.UnitDamagePercent),
                    ConditionalDamage.FromLegacyPercent(d.StructureDamagePercent), Array.IndexOf(OrderedIds, d.MeleeBonusTargetId),
                    ClampStat(d.MeleeBonusMultiplier, 1f, 10f, 1f),
                    combat && !ranged && !d.CleaveEnabled ? ClampStat(d.FirstHitMultiplier, 1f, 10f, 1f) : 1f,
                    d.DamageBonusTargetTag, ClampStat(d.DamageBonusTargetMultiplier, 1f, 10f, 1f)),
                CompileSizeTier(d.SizeTier), prism,
                ShieldEmitterStats.Compile(d.ShieldEmitterEnabled, d.ShieldRadius, d.ShieldCapacity,
                    d.ShieldRegenerationPerSecond, d.ShieldDecayPerSecond), ClampStat(d.MaximumSlopeDegrees, 0f, 90f, 90f),
                WeaponMagazine.Compile(d, magazinesEnabled && ranged && !prism.Enabled && !outline.IsDreadnaught), sustained,
                ClampStat(d.UphillPenaltyPercent, 0f, 100f, 100f) / 100f,
                ClampStat(d.TerrainTiltPercent, 0f, 100f, 100f) / 100f,
                BeamImpactSplashStats.Compile(d, beam && beamImpactSplashEnabled));
            battleRatings[i] = Mathf.Clamp(d.BattleRating, 0, UnitDefinition.MaxBattleRating);
            indices.Add(id, i);
            MaxSpeed = Mathf.Max(MaxSpeed, stats[i].Speed);
            MaxFootprint = Mathf.Max(MaxFootprint, footprint);
        }
        var groundEntries = new RuntimeUnitEntry[GroundCount];
        for (int i = 0; i < GroundCount; i++)
        {
            ref readonly var unit = ref stats[i];
            var entry = new RuntimeUnitEntry(definitionsByType[i], UnitDomain.Ground, i, unit.Name, tags[i],
                unit.SizeTier, battleRatings[i], unit.Health, unit.Damage, unit.Interval, unit.Reach);
            groundEntries[i] = entry;
            entriesById.Add(unit.Id, entry);
        }
        var airEntries = new RuntimeUnitEntry[AirCount];
        for (int i = 0; i < AirCount; i++)
        {
            var unit = roster.Air[i];
            int tagType = GroundCount + i;
            if (unit.PassOverMaximumTier != 0f)
                GD.PushWarning($"Unit '{unit.Id}': PassOverMaximumTier must be zero for aircraft.");
            var compiled = airStats[i] = AirUnitStats.Compile(unit, DamageRules, magazinesEnabled);
            var entry = new RuntimeUnitEntry(unit, UnitDomain.Air, tagType,
                string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.Id : unit.DisplayName, unit.Tags,
                CompileSizeTier(unit.SizeTier), compiled.BattleRating, compiled.Health,
                compiled.Damage, compiled.ShotInterval, unit.Reach);
            tags[tagType] = entry.Tags;
            airEntries[i] = entry;
            if (!entriesById.TryAdd(unit.Id, entry))
                throw new ArgumentException($"Aircraft ID '{unit.Id}' conflicts with a legacy ground definition.");
        }
        Ground = Array.AsReadOnly(groundEntries);
        Air = Array.AsReadOnly(airEntries);
        // Keep authored presentation order and append ground compatibility defaults.
        All = roster.All.Select(unit => entriesById[unit.Id])
            .Concat(groundEntries.Where(entry => !roster.TryGetUnit(entry.Id, out _))).ToList().AsReadOnly();

        passOverPairs = CompilePassOverPairs();
        HasRangedRecoil = hasRangedRecoil;
        if (Array.TrueForAll(stats, type => type.Ranged)) throw new ArgumentException("The catalogue needs a melee unit.");
    }

    private bool[] CompilePassOverPairs()
    {
        if (Array.TrueForAll(definitionsByType, unit => unit.PassOverMaximumTier == 0f))
            return null;

        var caps = new float[GroundCount];
        for (int i = 0; i < GroundCount; i++)
        {
            var definition = definitionsByType[i];
            float cap = definition.PassOverMaximumTier;
            if (cap != 0f && (!float.IsFinite(cap) || cap < 0f || cap >= stats[i].SizeTier
                || !float.IsFinite(definition.SizeTier) || cap >= definition.SizeTier))
            {
                GD.PushWarning($"Unit '{definition.Id}': PassOverMaximumTier must be zero or finite, positive and below its size tier. Crowd exemption is disabled for this unit.");
                cap = -1f; // Invalid units are ineligible on both sides of the rule.
            }
            caps[i] = cap;
        }

        bool[] pairs = null;
        for (int i = 0; i < GroundCount; i++)
        {
            if (caps[i] <= 0f) continue;
            for (int j = 0; j < GroundCount; j++)
            {
                if (caps[j] != 0f || stats[j].SizeTier > caps[i]) continue;
                pairs ??= new bool[GroundCount * GroundCount];
                pairs[i * GroundCount + j] = pairs[j * GroundCount + i] = true;
            }
        }
        return pairs;
    }

    private MountedRocket CompileMount(RocketMount mount, UnitDefinition unit, float size)
    {
        int projectile = Projectiles.Register(mount.Projectile ?? unit.Projectile, mount.ProjectileScale,
            mount.SplashRadiusOverride, mount.SplashEdgeFractionOverride, arcScale: mount.ArcScale);
        float defaultReach = mount.TwinMinigunModel ? 30f : mount.IndependentAim && !mount.ReplacePrimaryWeapon ? 38f : Positive(unit.Reach, 1.6f);
        float maximum = Positive(mount.MaximumRange, defaultReach);
        float minimum = mount.MinimumRange >= 0f ? mount.MinimumRange :
            mount.TwinMinigunModel ? 3f : mount.IndependentAim && !mount.ReplacePrimaryWeapon ? 7f : unit.MinimumFireRange;
        float interval = Positive(mount.Interval, mount.TwinMinigunModel ? Positive(unit.TurretShotInterval, 0.15f) :
            mount.IndependentAim && !mount.ReplacePrimaryWeapon ? 3f : Positive(unit.Interval, 0.9f));
        float damage = mount.Damage >= 0f ? mount.Damage :
            mount.TwinMinigunModel ? ClampStat(unit.TurretDamage, 0f, 200f, 3f) : Positive(unit.Damage, 20f);
        const WeaponDamageType fallback = WeaponDamageType.Kinetic;
        int damageType = DamageRules.DamageType(mount.DamageType,
            mount.Projectile == null && !mount.TwinMinigunModel && unit.Style == AttackStyle.Ranged
                ? (WeaponDamageType)DamageRules.DamageType(unit.DamageType, fallback) : fallback);
        return new MountedRocket(MountedRocket.LocalPose(mount, size), projectile,
            damageType == (int)WeaponDamageType.None ? 0f : damage, ClampStat(minimum, 0f, maximum, 0f), maximum, interval, mount.TwinMinigunModel, damageType, mount.DamageExtras?.Compile() ?? default);
    }

    // A full two-tier gap anchors the heavier unit against contact from the lighter one.
    internal static bool CanShove(float moverTier, float defenderTier) => defenderTier - moverTier < 2f;

    private static float CompileSizeTier(float tier) =>
        float.IsFinite(tier) && tier >= 1f ? (float)(Math.Round(tier * 2d, MidpointRounding.AwayFromZero) / 2d) : 1f;

    private static float ClampStat(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : fallback;

    private static float Positive(float value, float fallback) => float.IsFinite(value) && value > 0 ? value : fallback;
}
