// Central tuning resource for the benchmark, including explicit workload limits.
using Godot;
namespace MassiveRts;

[GlobalClass]
public partial class BenchmarkConfig : Resource
{
    public const float Sim60StepSeconds = 1f / 60f;
    public const float Sim30StepSeconds = 1f / 30f;
    public const float TargetingStepSeconds = Sim30StepSeconds;

    [Export] public WeaponDamageExtras AirstrikeDamageExtras { get; set; }

    [ExportGroup("Scheduling")]
    [Export] public int MaxSoldiers { get; set; } = 100000;
    [Export] public int SpawnPerFrame { get; set; } = 4000;
    [Export] public float TickSeconds { get; set; } = Sim60StepSeconds;
    [Export] public int MaxStepsPerFrame { get; set; } = 5;
    [ExportGroup("Movement and targeting")]
    [Export] public float CellSize { get; set; } = 6f;
    [Export] public int QueryCandidateLimit { get; set; } = 96;
    // Counted on the 30 Hz acquisition clock.
    [Export] public int TargetRefreshTicks { get; set; } = 6;
    [Export(PropertyHint.Range, "0,0.6,0.01")] public float MeleeAccelerationSeconds { get; set; } = 0.15f;
    [Export(PropertyHint.Range, "0,0.6,0.01")] public float RangedAccelerationSeconds { get; set; } = 0.32f;
    [ExportGroup("Terrain benchmark")]
    [Export(PropertyHint.Range, "0.5,8,0.5")] public float PlateauRise { get; set; } = 4f;
    [Export(PropertyHint.Range, "16,64,1")] public float PlateauShoulder { get; set; } = 20f;
    [ExportGroup("Elevation combat")]
    [Export] public bool ElevationDamageEnabled { get; set; } = true;
    [Export(PropertyHint.Range, "0,1,0.01")] public float ElevationUphillPenalty { get; set; } = ElevationCombat.UphillPenalty;
    [Export(PropertyHint.Range, "0,1,0.01")] public float ElevationDownhillBonus { get; set; } = ElevationCombat.DownhillBonus;
    [Export(PropertyHint.Range, "0,100,0.1")] public float ElevationDeadZone { get; set; } = ElevationCombat.DeadZone;
    [Export(PropertyHint.Range, "0,100,0.1")] public float ElevationFullHeight { get; set; } = ElevationCombat.FullHeight;
    internal ElevationCombat ElevationDamage => new(ElevationUphillPenalty, ElevationDownhillBonus, ElevationDeadZone, ElevationFullHeight);
    [ExportGroup("Obstacles")]
    [Export(PropertyHint.Range, "0.2,8,0.1")] public float ObstacleHeight { get; set; } = 1f;
    [Export] public Color ObstacleTint { get; set; } = new(0.31f, 0.33f, 0.36f);
    [Export(PropertyHint.Range, "4,32,1")] public float RouteSectorSize { get; set; } = 12f;
    [Export(PropertyHint.Range, "64,8192,1")] public int RouteCacheCapacity { get; set; } = 2048;
    [Export(PropertyHint.Range, "1,64,1")] public int RoutesPerFrame { get; set; } = 8;
    [ExportGroup("Separation")]
    [Export(PropertyHint.Range, "0,0.25,0.01")] public float SeparationGap { get; set; } = 0.05f;
    [Export(PropertyHint.Range, "1,128,1")] public int SeparationNeighbourBudget { get; set; } = 32;
    // Authored displacement per 1/30 second, scaled to the core step at runtime.
    [Export(PropertyHint.Range, "0.01,1,0.01")] public float SeparationMaxPushPerTick { get; set; } = 0.35f;
    [ExportGroup("Allied crowd yielding")]
    [Export(PropertyHint.Range, "0,1,0.05")] public float AlliedRangedClearanceFraction { get; set; } = 0.5f;
    [Export(PropertyHint.Range, "0,0.25,0.01")] public float AlliedRangedYieldPairCap { get; set; } = 0.06f;
    [Export(PropertyHint.Range, "0,1,0.05")] public float AlliedRangedYieldMeleeShare { get; set; } = 0.7f;
    [Export(PropertyHint.Range, "0,0.25,0.01")] public float AlliedRangedExitPairCap { get; set; } = 0.06f;
    [ExportGroup("Live tactical commands")]
    [Export(PropertyHint.Range, "0.1,1,0.01")] public float LiveRadialHoldSeconds { get; set; } = .35f;
    [Export(PropertyHint.Range, "2,30,1")] public float LiveFormationDragPixels { get; set; } = 8;
    [Export] public bool MissionDeploymentTargetPriority { get; set; } = true;
    [Export] public bool SkirmishDeploymentTargetPriority { get; set; } = true;
    [Export] public bool MissionLiveTargetPriority { get; set; } = true;
    [Export] public bool SkirmishLiveTargetPriority { get; set; } = true;
    [Export] public bool MissionCasualtyReport { get; set; } = true;
    [Export] public bool SkirmishCasualtyReport { get; set; } = true;
    [Export] public bool MissionLiveCommands { get; set; } = true;
    [Export] public bool SkirmishLiveCommands { get; set; } = true;
    [Export(PropertyHint.Range, "16,4096,16")] public int LiveCommandAssignments { get; set; } = 256;
    [Export(PropertyHint.Range, "8,180,1")] public float LiveFlankOffset { get; set; } = 28;
    [Export] public bool LiveCommandIcons { get; set; } = true;
    [Export] public bool ShowSelectedCombatTarget { get; set; } = true;
    [Export(PropertyHint.Range, "16,512,1")] public int LiveCommandIconLimit { get; set; } = 128;
    [Export(PropertyHint.Range, "0.5,2,0.05")] public float LiveCommandIconScale { get; set; } = 1;
    [ExportGroup("Feedback")]
    [Export] public HitFeedbackSettings HitFeedback { get; set; } = new();
    [ExportGroup("Projectiles")]
    [Export] public int MaxProjectiles { get; set; } = 30000;
    [Export] public float ProjectileLifetime { get; set; } = 4f;
    [Export] public float ProjectileHitRadius { get; set; } = 0.8f;
    [Export] public bool UseHeightAwareProjectileCollision { get; set; } = true;
    [Export(PropertyHint.Range, "0,0.5,0.01")] public float ProjectileVerticalTolerance { get; set; } = 0.05f;
}
public enum BenchmarkMode { RenderingOnly, Movement, Melee, Ranged }
public enum Deployment { OpposingLines, DenseClusters, DistributedBattlefield, LayeredRanks, CavalryPincer, WedgeVsShield, Encirclement, ThreeWayClash, MixedRoster }
