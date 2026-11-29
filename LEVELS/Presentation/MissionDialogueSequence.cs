// Groups the transmissions owned by an authored mission.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class MissionDialogueSequence : Resource
{
    [Export] public Godot.Collections.Array<MissionDialogueDefinition> Entries { get; set; } = new();
}
