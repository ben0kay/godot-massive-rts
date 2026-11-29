// Registers shared sound definitions by stable cue ID.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class AudioCatalog : Resource
{
    [Export] public Godot.Collections.Array<AudioDefinition> Sounds { get; set; } = new();
}
