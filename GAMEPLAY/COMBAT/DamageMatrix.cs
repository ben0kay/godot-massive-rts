// Loads archived DMG1 resources for compatibility.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class DamageMatrix : Resource
{
    public const string DefaultPath = "res://GAMEPLAY/COMBAT/DefaultDamageMatrix.tres";
    [Export] public string[] DamageTypes { get; set; } = new[] { "Standard" };
    [Export] public string[] ArmourClasses { get; set; } = new[] { "Light" };
    // Row-major in DamageTypes order, with one column per ArmourClasses entry.
    [Export] public float[] Effectiveness { get; set; } = Array.Empty<float>();
}
