// Shared semantic palette and icons for weapon damage in UI.
using Godot;

namespace MassiveRts;

internal static class DamageTypePresentation
{
    internal static Color Colour(WeaponDamageType type) => new(type switch
    {
        WeaponDamageType.Melee => "9CA3AF",
        WeaponDamageType.Kinetic => "CBA46C",
        WeaponDamageType.Explosive => "E18B42",
        WeaponDamageType.Energy => "4FBDE8",
        WeaponDamageType.Electrical => "AC8DE8",
        WeaponDamageType.Thermal => "E56248",
        WeaponDamageType.Corrosive => "7CAF65",
        _ => "D0D5DC"
    });

    internal static Texture2D Icon(WeaponDamageType type) => type == WeaponDamageType.None ? null :
        GD.Load<Texture2D>($"res://UI/GameplayHUD/DamageIcons/damage_{type.ToString().ToLowerInvariant()}.svg");
}
