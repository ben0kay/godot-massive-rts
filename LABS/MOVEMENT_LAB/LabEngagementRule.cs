// Computes approach intent independently of steering, terrain, and damage.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal record struct LabGoal(Vector2 Direction, float Travel, bool Pursuit, bool Waiting = false);

internal interface ILabEngagement
{
    string Id { get; }
    void Plan(Span<LabUnit> units, ReadOnlySpan<LabUnitDefinition> catalogue, Span<LabGoal> goals, bool combat);
}

internal sealed class LabEngagementRule(bool preferred) : ILabEngagement
{
    public const float Tolerance = .001f;
    public string Id => preferred ? "engage.preferred" : "engage.direct";
    public static float Reach(in LabUnitDefinition unit, in LabUnitDefinition target) =>
        unit.Radius + target.Radius + unit.Range;

    public void Plan(Span<LabUnit> units, ReadOnlySpan<LabUnitDefinition> catalogue, Span<LabGoal> goals, bool combat)
    {
        for (int i = 0; i < units.Length; i++)
        {
            ref var unit = ref units[i];
            goals[i] = default;
            if (unit.Health <= 0 || unit.HoldPosition) continue;
            if (unit.HasDestination)
            {
                goals[i] = Toward(unit.Destination - unit.Position, 0, false);
                continue;
            }
            if (unit.Target < 0) continue;
            ref readonly var target = ref units[unit.Target];
            ref readonly var definition = ref catalogue[unit.Type];
            float contact = definition.Radius + catalogue[target.Type].Radius;
            float reach = contact + definition.Range;
            var offset = target.Position - unit.Position;
            float stop = combat ? reach : contact;
            if (preferred && combat && !unit.HoldingPreferred) stop = contact + definition.PreferredRange;
            goals[i] = Toward(offset, stop, true);
            unit.HoldingPreferred = preferred && combat && goals[i].Travel <= Tolerance;
        }
    }

    private static LabGoal Toward(Vector2 offset, float stop, bool pursuit)
    {
        float distance = offset.Length();
        return distance > Tolerance ? new(offset / distance, distance - stop, pursuit) : default;
    }
}
