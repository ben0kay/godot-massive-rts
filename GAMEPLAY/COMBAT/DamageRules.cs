// Compiles weapon classifications and resolves typed health damage.
using System;
using Godot;

namespace MassiveRts;

public enum WeaponDamageType : byte
{
    None = 0, Melee = 1, Kinetic = 2, Explosive = 3, Energy = 4,
    Electrical = 5, Thermal = 6, Corrosive = 7
}

public sealed class DamageRules
{
    public int DamageType(string name, WeaponDamageType legacyDefault) =>
        (int)(Enum.TryParse<WeaponDamageType>(name, true, out var value) &&
            value is > WeaponDamageType.None and <= WeaponDamageType.Corrosive ? value : legacyDefault);

}

// Compiled once per definition. Null backing storage is the neutral fast path.
public readonly struct DamageResistances
{
    private readonly float[] modifiers;
    public DamageResistances(float[] authored)
    {
        modifiers = null;
        if (authored == null) return;
        for (int i = 0; i < Math.Min(authored.Length, 7); i++)
        {
            float value = float.IsFinite(authored[i]) ? Mathf.Clamp(authored[i], -100f, 200f) : 0f;
            if (value == 0f) continue;
            modifiers ??= new float[7];
            modifiers[i] = value;
        }
    }

    public float Modifier(int type) => modifiers != null && type is >= 1 and <= 7 ? modifiers[type - 1] : 0f;

    internal float Resolve(float amount, int type) =>
        modifiers == null ? Mathf.Max(0f, amount) : Mathf.Max(0f, amount) * (1f + Modifier(type) * .01f);
}

// Category, target and first-hit rules multiply only within their original attack scope.
public readonly record struct ConditionalDamage(float Units, float Structures,
    int MeleeBonusTarget, float MeleeBonusMultiplier, float FirstHitMultiplier)
{
    internal static float FromLegacyPercent(float value) =>
        float.IsFinite(value) && value >= 0f ? Mathf.Clamp(value, 0f, 1000f) * .01f : 1f;

    internal float SingleMelee(UnitState units, int attacker, int target, float amount)
    {
        float damage = amount * Units;
        if (units.Type[target] == MeleeBonusTarget) damage *= MeleeBonusMultiplier;
        if (damage > 0f && FirstHitMultiplier > 1f && units.RecordFirstHit(attacker, target))
            damage *= FirstHitMultiplier;
        return damage;
    }
}
