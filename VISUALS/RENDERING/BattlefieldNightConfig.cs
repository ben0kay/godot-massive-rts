// Shared artistic and detection tuning for battlefield darkness.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class BattlefieldNightConfig : Resource
{
    [Export(PropertyHint.Range, "0,1,0.01")] public float SunMultiplier { get; set; } = 0.30f;
    [Export(PropertyHint.Range, "0,1,0.01")] public float AmbientMultiplier { get; set; } = 0.25f;
    [Export] public Color MoonlightTint { get; set; } = new(0.48f, 0.66f, 1f);
    [Export(PropertyHint.Range, "0,1,0.01")] public float UnshadedMultiplier { get; set; } = 0.06f;
    [Export(PropertyHint.Range, "1,5000,1")] public float NightPursuitReferenceRange { get; set; } = 80f;
    [Export(PropertyHint.Range, "0,0.9,0.01")] public float MaximumDetectionReduction { get; set; } = 0.40f;
}
