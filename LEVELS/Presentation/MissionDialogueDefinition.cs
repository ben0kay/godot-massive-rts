// Describes a single authored mission transmission and its trigger.
using Godot;

namespace MassiveRts;

public enum MissionDialogueTrigger
{
    DeploymentStarted, BattleStarted, BattleElapsedTime, MissionEvent, ReinforcementsArrived, MissionVictory, MissionDefeat
}

[GlobalClass]
public partial class MissionDialogueDefinition : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string Speaker { get; set; } = "";
    [Export(PropertyHint.MultilineText)] public string Text { get; set; } = "";
    [Export] public AudioDefinition VoiceDefinition { get; set; }
    [Export] public string VoiceCueId { get; set; } = "";
    [Export(PropertyHint.Range, "0,100,1")] public int Priority { get; set; } = 65;
    [Export] public MissionDialogueTrigger TriggerType { get; set; }
    [Export(PropertyHint.Range, "0,3600,0.1")] public double TriggerSeconds { get; set; }
    [Export] public string TriggerEventId { get; set; } = "";
    [Export] public bool OncePerAttempt { get; set; } = true;
    [Export] public bool Interruptible { get; set; } = true;
    [Export] public bool ResumeAfterInterrupt { get; set; }
    [Export(PropertyHint.Range, "-1,60,0.1")] public float MinimumHoldSeconds { get; set; } = -1;
    [Export(PropertyHint.Range, "0,120,1")] public float CharactersPerSecond { get; set; }
    [Export(PropertyHint.Range, "0,120,0.1")] public float ExpirationSeconds { get; set; }
}
