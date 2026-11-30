// Global unit wreck gameplay switches; sampled when a new battle creates its wreck field.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class WreckConfig : Resource
{
    internal const string DefaultPath = "res://GAMEPLAY/NAVIGATION/WreckConfig.tres";

    [Export] public bool UnitWreckCollision { get; set; } = false;
    [Export] public bool UnitWreckCrushing { get; set; } = true;

    internal static WreckConfig Load() => GD.Load<WreckConfig>(DefaultPath) ?? new();
}
