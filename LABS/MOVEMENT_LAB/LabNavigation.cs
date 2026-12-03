// Maps engagement directions to route directions. Direct and disabled avoidance own no scratch state.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal interface ILabNavigation
{
    string Id { get; }
    void Route(ReadOnlySpan<LabUnit> units, Span<LabGoal> goals, ILabTerrain terrain);
}

internal sealed class LabDirectNavigation : ILabNavigation
{
    public string Id => "nav.direct";
    public void Route(ReadOnlySpan<LabUnit> units, Span<LabGoal> goals, ILabTerrain terrain) { }
}

internal interface ILabAvoidance
{
    string Id { get; }
    void Steer(ReadOnlySpan<LabUnit> units, Span<LabGoal> goals, LabSpatialIndex index);
}

internal sealed class LabNoAvoidance : ILabAvoidance
{
    public string Id => "avoid.none";
    public void Steer(ReadOnlySpan<LabUnit> units, Span<LabGoal> goals, LabSpatialIndex index) { }
}
