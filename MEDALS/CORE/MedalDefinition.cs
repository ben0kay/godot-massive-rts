// Stores player-facing metadata and the reusable rule for one universal medal.
using Godot;

namespace MassiveRts;

[GlobalClass]
public sealed partial class MedalDefinition : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Description { get; set; } = "";
    [Export] public Texture2D Icon { get; set; }
    [Export] public int DisplayOrder { get; set; }
    [Export] public bool Enabled { get; set; } = true;
    [Export] public bool RequiresVictory { get; set; } = true;
    [Export] public MedalRule Rule { get; set; }
}
