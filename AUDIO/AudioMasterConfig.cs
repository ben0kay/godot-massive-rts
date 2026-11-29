// Defines the size and mix of the shared audio service.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class AudioMasterConfig : Resource
{
    [ExportGroup("Playback budgets")]
    [Export(PropertyHint.Range, "0,128,1")] public int WorldShots { get; set; } = 24;
    [Export(PropertyHint.Range, "0,32,1")] public int UiShots { get; set; } = 6;
    [Export(PropertyHint.Range, "0,32,1")] public int AmbienceShots { get; set; } = 6;
    [Export(PropertyHint.Range, "0,8,1")] public int MusicPlayers { get; set; } = 1;
    [Export(PropertyHint.Range, "0,1,1")] public int VoiceShots { get; set; } = 1;
    [Export(PropertyHint.Range, "0,64,1")] public int WorldLoops { get; set; } = 12;
    [Export(PropertyHint.Range, "0,32,1")] public int AmbienceLoops { get; set; } = 6;
    [Export(PropertyHint.Range, "0,256,1")] public int Emitters { get; set; } = 256;
    [Export(PropertyHint.Range, "0.05,2,0.05")] public float EmitterScanSeconds { get; set; } = .25f;
    [Export(PropertyHint.Range, "0,32,1")] public int VoiceQueue { get; set; } = 4;

    [ExportGroup("Voice ducking")]
    [Export] public bool DuckMusic { get; set; } = true;
    [Export] public bool DuckWorld { get; set; } = true;
    [Export] public bool DuckAmbience { get; set; } = true;
    [Export(PropertyHint.Range, "-30,0,0.5")] public float MusicDuckDb { get; set; } = -8;
    [Export(PropertyHint.Range, "-30,0,0.5")] public float WorldDuckDb { get; set; } = -5;
    [Export(PropertyHint.Range, "-30,0,0.5")] public float AmbienceDuckDb { get; set; } = -3;
    [Export(PropertyHint.Range, "0,2,0.05")] public float DuckAttackSeconds { get; set; } = .15f;
    [Export(PropertyHint.Range, "0,2,0.05")] public float DuckReleaseSeconds { get; set; } = .4f;

    [ExportGroup("Battlefield")]
    [Export] public bool CullDistance { get; set; } = true;
    [Export] public bool CullScreen { get; set; } = true;
    [Export] public float ScreenMargin { get; set; } = 96;
    [Export] public bool PauseWorldEffects { get; set; } = true;
}
