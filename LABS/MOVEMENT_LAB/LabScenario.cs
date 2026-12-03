// Defines deterministic formation and order presets independently of combat rules.
using Godot;

namespace MassiveRts.MovementLab;

internal enum LabScenario
{
    InfantryBlocks, InfantryVsRanged, RangedDuel, MixedTanks, TankThroughAllies, Stationary,
    MarchingColumns, DenseMelee, SurroundTarget, NarrowPassage, TwoWayPassage, ContinuousMarch, WalkerPassage
}

internal readonly record struct LabDeployment(int Columns, float Spacing, float Density, float Distance);

internal static class LabScenarios
{
    public static readonly string[] Names = { "Opposing infantry blocks", "Infantry vs stationary ranged", "Ranged vs ranged",
        "Mixed infantry and tanks", "Tank through allied infantry", "Stationary armies", "Opposing marching columns",
        "Dense melee", "Surround a heavy target", "Narrow passage", "Two-way passage", "Continuous march", "Walker passage and solid blockers" };

    public static bool FixedOrders(LabScenario scenario) => scenario is LabScenario.TankThroughAllies or LabScenario.Stationary
        or LabScenario.MarchingColumns or LabScenario.NarrowPassage or LabScenario.TwoWayPassage or LabScenario.ContinuousMarch or LabScenario.WalkerPassage;

    public static void Order(ref LabUnit unit, LabScenario scenario, float extent)
    {
        unit.HoldPosition = scenario == LabScenario.Stationary ||
            ((scenario is LabScenario.InfantryVsRanged or LabScenario.SurroundTarget) && unit.Faction == 1) ||
            (scenario == LabScenario.TankThroughAllies && unit.Type != 4) ||
            (scenario == LabScenario.NarrowPassage && unit.Faction == 1) ||
            (scenario == LabScenario.WalkerPassage && unit.Type is 4 or LabUnits.ShortWalker);
        if (!FixedOrders(scenario) || unit.HoldPosition) return;
        float direction = unit.Faction == 0 ? 1 : -1;
        unit.Destination = new Vector2(scenario is LabScenario.NarrowPassage or LabScenario.TwoWayPassage
            ? direction * 1.2f : unit.Position.X, direction * (extent - 5));
        unit.HasDestination = true;
    }
}
