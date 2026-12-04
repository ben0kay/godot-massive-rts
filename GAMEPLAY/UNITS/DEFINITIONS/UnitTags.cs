// Stable authored classification bits shared by ground units and aircraft.
using System;

namespace MassiveRts;

[Flags]
public enum UnitTags : ushort
{
    None = 0,
    Infantry = 1 << 0,
    Vehicle = 1 << 1,
    Tank = 1 << 2,
    Aircraft = 1 << 3,
    Melee = 1 << 4,
    Ranged = 1 << 5,
    Fighter = 1 << 6,
    Support = 1 << 7,
    AntiAir = 1 << 8,
    Walker = 1 << 9
}
