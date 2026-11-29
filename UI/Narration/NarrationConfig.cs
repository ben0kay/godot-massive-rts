// Inspector defaults for battlefield transmissions.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class NarrationConfig : Resource
{
    [Export] public float CharactersPerSecond { get; set; } = 34;
    [Export] public float HoldSeconds { get; set; } = 5;
    [Export] public float FadeInSeconds { get; set; } = .18f;
    [Export] public float FadeOutSeconds { get; set; } = .30f;
    [Export] public float Width { get; set; } = 420;
    [Export] public float Height { get; set; } = 136;
    [Export] public float RightMargin { get; set; } = 18;
    [Export] public bool MatchSpeechDuration { get; set; } = true;
}
