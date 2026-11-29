// Defines editable AutoBattler recruitment prices and initial availability.
using Godot;

namespace MassiveRts;

[GlobalClass]
public partial class AutoBattlerRecruitmentConfig : Resource
{
    [Export] public string[] RecruitableUnitIds { get; set; } = System.Array.Empty<string>();
    [Export] public string[] InitiallyAvailable { get; set; } = System.Array.Empty<string>();
}
