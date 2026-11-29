// Compiles weapon classifications and preserves independent percentage Armour.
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

    public int ArmourClass(string name) => name switch { "Medium" => 1, "Heavy" => 2, "Fortified" => 3, _ => 0 };
    public string ArmourName(int armour) => armour switch { 1 => "Medium", 2 => "Heavy", 3 => "Fortified", _ => "Light" };
    public static float Resolve(float damage, float damageTaken) => Mathf.Max(0f, damage * damageTaken);
}
