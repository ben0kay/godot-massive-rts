// Supplies production geometry and attachment data for the building catalog.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class ShieldBuildingVisual : BuildingVisualProvider
{
    internal override bool GroundedBase => true;
    internal override bool ShieldTint => true;
    protected override Mesh CreateBase() => ShieldGeneratorMeshes.Create();
}
