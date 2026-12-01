// Editable projectile flight and visual settings shared by ranged units.
using Godot;

namespace MassiveRts;

public enum ObstacleFireMode { RequiresDirectLineOfSight, IndirectFire }

[Tool]
[GlobalClass]
public partial class ProjectileDefinition : Resource
{
    [Export] public ObstacleFireMode ObstacleFire { get; set; }
    [Export] public bool BlocksOnObstacles { get; set; } = true;
    [Export] public Mesh VisualMesh { get; set; }
    [Export(PropertyHint.Range, "0.1,4,0.05")] public float VisualSizeMultiplier { get; set; } = 1f;
    // Visual-only opt-in; disabled by default for existing projectiles.
    [Export] public bool TintByFaction { get; set; }
    [Export] public GroundGlowStyle GroundGlow { get; set; }
    [Export] public bool UseGroundGlow { get; set; }
    [Export] public ProjectileWeight DomeImpactWeight { get; set; } = ProjectileWeight.Light;

    // Cosmetic only: a fully shield-absorbed direct hit can spawn a fading reflected tracer.
    [Export] public bool ShieldRicochetEnabled { get; set; }
    [Export] public bool UseLaunchEffects { get; set; }
    [Export(PropertyHint.Range, "0.1,1,0.05")] public float LaunchEffectScale { get; set; } = 1f;
    [Export] public bool UseFlightSmoke { get; set; }
    [Export(PropertyHint.Range, "1,200,0.1,or_greater")] public float Speed { get; set; } = 45f;
    [Export(PropertyHint.Range, "0,5,0.05,or_greater")] public float ArcHeight { get; set; } = 0.65f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float ArcHeightPerDistance { get; set; } = 0.08f;

    [ExportGroup("Radial area delivery")]
    private bool explodesOnImpact;
    [Export] public bool ExplodesOnImpact
    {
        get => explodesOnImpact;
        set
        {
            if (explodesOnImpact == value) return;
            explodesOnImpact = value;
            NotifyPropertyListChanged();
        }
    }
    [Export(PropertyHint.Range, "0.1,64,0.1,suffix:u")] public float ExplosionRadius { get; set; } = 7f;
    // Fraction of the firing unit's authored centre damage.
    [Export(PropertyHint.Range, "0,1,0.0125")] public float ExplosionEdgeFraction { get; set; } = 0.3125f;

    [ExportGroup("Impact visuals")]
    [Export] public TrailStyle LaunchTrail { get; set; }
    [Export] public SmokeStyle FlightSmokeStyle { get; set; }
    [Export] public SmokeStyle LaunchSmokeStyle { get; set; }
    [Export] public MuzzleFlashStyle LaunchMuzzleFlash { get; set; }
    [Export] public ExplosionBurstStyle ImpactBurst { get; set; }
    [Export] public ContactEffectStyle ImpactSparks { get; set; }
    [Export] public ContactEffectStyle ShieldRicochet { get; set; }
    [Export] public ShockwaveStyle ImpactShockwave { get; set; }
    [Export] public bool ShowExplosionVisuals { get; set; } = true;
    [Export] public bool CreatesImpactFire { get; set; }
    [Export(PropertyHint.Range, "0.25,30,0.25")] public float ImpactFireDuration { get; set; } = 5f;
    [Export(PropertyHint.Range, "0.15,4,0.05")] public float ImpactFireScale { get; set; } = 0.8f;
    [Export] public bool CreatesImpactCrater { get; set; }
    [Export(PropertyHint.Range, "0.25,8,0.05")] public float ImpactCraterRadius { get; set; } = 2f;
    [Export(PropertyHint.Range, "1,120,1")] public float ImpactCraterDuration { get; set; } = 25f;

    public override void _ValidateProperty(Godot.Collections.Dictionary property)
    {
        if (ExplodesOnImpact) return;
        string name = property["name"].AsString();
        if (name == nameof(ExplosionRadius) || name == nameof(ExplosionEdgeFraction))
            property["usage"] = (long)(PropertyUsageFlags.Storage | PropertyUsageFlags.ScriptVariable);
    }
}

public readonly record struct ProjectileFlight(float Speed, float ArcHeight, float ArcHeightPerDistance,
    ObstacleFireMode ObstacleFire, bool BlocksOnObstacles, float ExplosionRadius, float ExplosionEdgeFraction);

// The runtime stores zero duration for each disabled impact effect.
internal readonly record struct ProjectileImpactVisuals(float FireDuration, float FireScale, float CraterRadius, float CraterDuration, bool ShowExplosion = true, ShockwaveVisual? Shockwave = null, ExplosionBurstVisual? Burst = null, ContactEffectVisual? Sparks = null, ContactEffectVisual? Ricochet = null)
{
    internal ShockwaveVisual Ring => Shockwave ?? ShockwaveVisual.Legacy;
}
