// Authors one optional weapon effect and its damage-over-time timing.
using Godot;

namespace MassiveRts;

public enum WeaponEffectKind { Burning, Corrosion, Knockback }
[System.Flags]
public enum WeaponEffectTargets { None = 0, Soldiers = 1, Aircraft = 2, Structures = 4, All = 7 }
public enum WeaponEffectRefresh { RefreshDuration, KeepExisting }

public enum WeaponEffectApplication { HealthDamage, Contact }

[GlobalClass]
public partial class WeaponEffectDefinition : Resource
{
    [Export] public WeaponEffectApplication Application { get; set; }
    [Export] public WeaponEffectKind Kind { get; set; }
    [Export] public WeaponEffectTargets Targets { get; set; } = WeaponEffectTargets.All;
    [Export] public WeaponEffectRefresh Refresh { get; set; }
    [Export(PropertyHint.Range, "0,1,0.01")] public float Chance { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,100000,0.1")] public float DamagePerSecond { get; set; }
    [Export(PropertyHint.Range, "0.0167,120,0.01")] public float Duration { get; set; } = 3f;
    [Export(PropertyHint.Range, "0.0167,120,0.01")] public float TickInterval { get; set; } = .25f;
    [Export(PropertyHint.Range, "0,4,0.05")] public float KnockbackStrength { get; set; } = 1f;
}
