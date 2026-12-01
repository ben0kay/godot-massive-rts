// Inspector-authored static defense settings, independent of soldier definitions.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class BuildingDefinition : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public TrailStyle InterceptorTrail { get; set; }
    [Export] public SmokeStyle WeaponSmoke { get; set; }
    [Export] public SmokeStyle DamageSmoke { get; set; }
    [Export] public GroundGlowStyle LaunchGroundGlow { get; set; }
    [Export] public MuzzleFlashStyle WeaponMuzzleFlash { get; set; }
    [Export] public BuildingVisualProvider VisualProvider { get; set; }
    [Export] public bool DirectProjectile { get; set; }
    // Negative keeps the existing mode-specific availability.
    [Export] public int FortressBuildOrder { get; set; } = -1;
    [Export] public int Width { get; set; } = 2;
    [Export] public int Depth { get; set; } = 2;
    [Export] public float MinimumRange { get; set; } = 4f;
    [Export] public float MaximumRange { get; set; } = 30f;
    [Export(PropertyHint.Range, "1,50000,1,or_greater")] public float Health { get; set; } = 1000f;
    [Export] public float[] DamageResistancePercent { get; set; } = System.Array.Empty<float>();

    // Deprecated serialized fields retained for loading older definitions.
    [Export] public string ArmourClass { get; set; } = "Fortified";
    [Export(PropertyHint.Range, "0,1,0.01")] public float Armour { get; set; }
    [Export] public WeaponDamageExtras DamageExtras { get; set; }
    [Export] public string DamageType { get; set; } = "Standard";
    // Beam weapons deal Damage per second, with recovery equal to 1 / ShotsPerSecond.
    [Export] public float Damage { get; set; } = 12f;
    [ExportGroup("Beam Burning")]
    [Export] public bool BurningEnabled { get; set; }
    [Export] public float BurnDamagePerSecond { get; set; } = 2f;
    [Export] public float BurnDuration { get; set; } = 3f;
    [Export] public float BurnTickInterval { get; set; } = .5f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float BurnChance { get; set; } = 1f;
    [ExportGroup("")]
    [Export] public float ShotsPerSecond { get; set; } = 2f;
    [Export] public float TurretDegreesPerSecond { get; set; } = 360f;
    [Export] public float BeamSeconds { get; set; } = 3f;

    [ExportGroup("Projectile weapon")]
    // Null uses a sustained beam; rocket towers use the existing pooled projectile.
    [Export] public ProjectileDefinition Projectile { get; set; }
    [Export(PropertyHint.Range, "0,5,0.05")] public float ImpactDispersionRadius { get; set; }
    [Export(PropertyHint.Range, "0.5,4,0.05")] public float ProjectileVisualScale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.5,3,0.05")] public float ProjectileArcScale { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.5,8,0.1")] public float ExplosionRadiusMultiplier { get; set; } = 1f;
    [Export] public bool AttacksSoldiers { get; set; } = true;
    [Export] public bool RequiresLineOfSight { get; set; } = true;
    // Presentation only; guided missiles and continuous beams do not eject shells.
    [Export] public bool EjectShellCasings { get; set; }
    [Export(PropertyHint.Range, "0.1,3,0.05")] public float ShellCasingScale { get; set; } = 0.4f;
    [ExportGroup("Proximity mine")]
    [Export] public bool ProximityMine { get; set; }
    [Export(PropertyHint.Range, "0.05,5,0.05")] public float MineActivationDelay { get; set; } = 0.5f;
    [Export(PropertyHint.Range, "0.1,10,0.1")] public float MineBlastRadius { get; set; } = 2.5f;
    [Export(PropertyHint.Range, "0,1,0.05")] public float MineEdgeDamageFraction { get; set; } = 0.3f;
    [ExportGroup("Guided anti-air")]
    // Zero magazine disables AA. One round is a slow heavy interceptor.
    [Export(PropertyHint.Range, "0,12,1")] public int AirMissileMagazine { get; set; }
    [Export(PropertyHint.Range, "0.1,30,0.1")] public float AirMissileReloadSeconds { get; set; } = 8f;
    [Export(PropertyHint.Range, "0.5,3,0.1")] public float AirMissileVisualScale { get; set; } = 1f;
    [ExportGroup("Shield field")]
    [Export(PropertyHint.Range, "0,1000000,1")] public int CreditValue { get; set; }
    [Export] public int BuildCost { get; set; } = 1000;
    [Export] public bool ShieldEmitterEnabled { get; set; }
    [Export] public float ShieldRadius { get; set; } = 14f;
    [Export] public float ShieldCapacity { get; set; } = 20f;
    [Export] public float ShieldRegenerationPerSecond { get; set; } = 4f;
    [Export] public float ShieldDecayPerSecond { get; set; } = 2f;

}
