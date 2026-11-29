// Compiles optional damage and effects while retaining the existing primary weapon fields.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class WeaponDamageExtras : Resource
{
    [Export] public WeaponDamageType SecondaryType { get; set; }
    [Export(PropertyHint.Range, "0,100000,0.1")] public float SecondaryDamage { get; set; }
    [Export] public Godot.Collections.Array<WeaponEffectDefinition> Effects { get; set; } = new();

    internal WeaponHitExtras Compile()
    {
        List<CompiledWeaponEffect> effects = null;
        foreach (var effect in Effects ?? new())
        {
            if (effect == null || !Enum.IsDefined(effect.Kind)) continue;
            float chance = Clamp(effect.Chance, 0, 1);
            float amount = Clamp(effect.DamagePerSecond, 0, 100000);
            float strength = Clamp(effect.KnockbackStrength, 0, 4);
            if (chance <= 0 || (effect.Kind == WeaponEffectKind.Knockback ? strength <= 0 : amount <= 0)) continue;
            (effects ??= new()).Add(new(effect.Kind, chance, amount,
                Clamp(effect.Duration, 1f / 60, 120), Clamp(effect.TickInterval, 1f / 60, 120), strength, effect.Targets & WeaponEffectTargets.All, effect.Refresh, effect.Application));
        }
        int type = DamageRules.Migrate((int)SecondaryType);
        float secondary = DamageRules.IsActive(type)
            ? Clamp(SecondaryDamage, 0, 100000) : 0;
        return new(secondary, type, effects?.ToArray());
    }

    private static float Clamp(float value, float min, float max) =>
        float.IsFinite(value) ? Mathf.Clamp(value, min, max) : min;
}

public readonly record struct WeaponHitExtras(float Secondary, int SecondaryType, CompiledWeaponEffect[] Effects)
{
    internal bool Enabled => Secondary > 0 || Effects != null;
    internal bool HasContactPayload
    {
        get
        {
            if (Secondary > 0f) return true;
            if (Effects != null)
                foreach (var effect in Effects)
                    if (effect.Application == WeaponEffectApplication.Contact) return true;
            return false;
        }
    }
}

public readonly record struct CompiledWeaponEffect(WeaponEffectKind Kind, float Chance, float DamagePerSecond,
    float Duration, float Interval, float Strength, WeaponEffectTargets Targets = WeaponEffectTargets.All,
    WeaponEffectRefresh Refresh = WeaponEffectRefresh.RefreshDuration,
    WeaponEffectApplication Application = WeaponEffectApplication.HealthDamage)
{
    internal bool Eligible(bool healthDamage, bool shielded) =>
        Application == WeaponEffectApplication.Contact ? !shielded : healthDamage;
}
