// Compiles weapon classifications and resolves typed health damage.
using System;
using Godot;

namespace MassiveRts;

public enum WeaponDamageType : byte
{
    None = 0, Melee = 1, Kinetic = 2, Energy = 4,
    Electrical = 5, Thermal = 6, Corrosive = 7
}

public sealed class DamageRules
{
    // ID 3 and the old name remain readable. Authored resistance slots are never shifted.
    internal const int LegacyExplosive = 3;
    internal static bool DamageClassificationEnabled { get; set; } = true;
    internal static bool IsActive(int type) => type is (int)WeaponDamageType.Melee or (int)WeaponDamageType.Kinetic
        or (int)WeaponDamageType.Energy or (int)WeaponDamageType.Electrical or (int)WeaponDamageType.Thermal
        or (int)WeaponDamageType.Corrosive;
    internal static bool ExplicitlyUnarmed(string name) =>
        string.Equals(name, nameof(WeaponDamageType.None), StringComparison.OrdinalIgnoreCase) || name == "0";
    internal static int Migrate(int type) => type == LegacyExplosive ? (int)WeaponDamageType.Kinetic : type;

    public int DamageType(string name, WeaponDamageType legacyDefault)
    {
        if (string.Equals(name, "Explosive", StringComparison.OrdinalIgnoreCase)) return (int)WeaponDamageType.Kinetic;
        if (Enum.TryParse<WeaponDamageType>(name, true, out var value))
        {
            int type = Migrate((int)value);
            if (type == 0 || IsActive(type)) return type;
        }
        return (int)legacyDefault;
    }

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
            if (i + 1 == DamageRules.LegacyExplosive || value == 0f) continue;
            modifiers ??= new float[7];
            modifiers[i] = value;
        }
    }

    public float Modifier(int type) => modifiers != null && DamageRules.IsActive(type) ? modifiers[type - 1] : 0f;

    internal float Resolve(float amount, int type) =>
        modifiers == null || !DamageRules.DamageClassificationEnabled ? Mathf.Max(0f, amount) : Mathf.Max(0f, amount) * (1f + Modifier(DamageRules.Migrate(type)) * .01f);
}

// Category, target and first-hit rules multiply only within their original attack scope.
public readonly record struct ConditionalDamage(float Units, float Structures,
    int MeleeBonusTarget, float MeleeBonusMultiplier, float FirstHitMultiplier,
    UnitTags BonusTargetTag = UnitTags.None, float BonusTargetMultiplier = 1f)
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
