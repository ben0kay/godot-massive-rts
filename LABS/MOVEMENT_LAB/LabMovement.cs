// Converts engagement goals into movement proposals in batch.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal interface ILabMovement
{
    string Id { get; }
    void Plan(ReadOnlySpan<LabUnit> units, ReadOnlySpan<LabUnitDefinition> catalogue,
        ReadOnlySpan<LabGoal> goals, Span<Vector2> proposals, float dt);
}

internal sealed class LabDirectMovement(bool legacy) : ILabMovement
{
    public string Id => legacy ? "move.half-distance" : "move.clamped";

    public void Plan(ReadOnlySpan<LabUnit> units, ReadOnlySpan<LabUnitDefinition> catalogue,
        ReadOnlySpan<LabGoal> goals, Span<Vector2> proposals, float dt)
    {
        for (int i = 0; i < units.Length; i++)
        {
            ref readonly var goal = ref goals[i];
            float step = 0;
            if (!goal.Waiting && goal.Travel > LabEngagementRule.Tolerance)
            {
                float maximumStep = catalogue[units[i].Type].Speed * dt;
                float remaining = goal.Travel;
                if (goal.Pursuit)
                {
                    if (legacy) remaining = remaining * .5f + .0005f;
                    else
                    {
                        int target = units[i].Target;
                        if (target >= 0 && !goals[target].Waiting && goals[target].Travel > LabEngagementRule.Tolerance)
                        {
                            float targetStep = Mathf.Min(goals[target].Travel, catalogue[units[target].Type].Speed * dt);
                            float closure = Mathf.Max(0, goal.Direction.Dot(-goals[target].Direction)) * targetStep;
                            if (closure > 0 && maximumStep + closure > remaining)
                                remaining *= maximumStep / (maximumStep + closure);
                        }
                    }
                }
                step = Mathf.Min(maximumStep, remaining);
            }
            proposals[i] = goal.Direction * step;
        }
    }
}
