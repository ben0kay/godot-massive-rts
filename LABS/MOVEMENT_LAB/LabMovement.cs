// Supplies interchangeable batch movement strategies for the isolated lab.
using System;
using Godot;

namespace MassiveRts.MovementLab;

internal readonly record struct LabMove(Vector2 Offset, float Distance, float Reach,
    Vector2 Intention, Vector2 Displacement, bool Advancing, bool HoldingPreferred);

internal abstract class LabMovement
{
    private const float ArrivalTolerance = .001f;
    private static readonly LabMovement Baseline = new DirectPursuit();
    public static readonly LabMovement[] Options = { Baseline, new PreferredRange() };

    public abstract string Name { get; }
    public abstract void Plan(ReadOnlySpan<LabUnit> units, Span<LabMove> proposals, bool combat, float dt);

    // =========================================================
    // Both strategies measure centre distance and include both unit footprints in reach.
    private static LabMove Measure(in LabUnit unit, in LabUnit target, in LabUnitDefinition definition, bool combat)
    {
        Vector2 offset = target.Position - unit.Position;
        float contact = definition.Radius + LabUnits.Catalogue[target.Type].Radius;
        return new LabMove(offset, offset.Length(), combat ? contact + definition.Range : contact,
            Vector2.Zero, Vector2.Zero, false, false);
    }

    private static LabMove Advance(LabMove move, float stop, float step)
    {
        var intention = move.Offset / move.Distance;
        // Both units can advance in a tick. Limit each proposal to half the excess distance.
        var displacement = intention * Mathf.Min(step, (move.Distance - stop) * .5f + .0005f);
        return move with { Intention = intention, Displacement = displacement, Advancing = true };
    }

    private sealed class DirectPursuit : LabMovement
    {
        public override string Name => "Direct pursuit (baseline)";

        public override void Plan(ReadOnlySpan<LabUnit> units, Span<LabMove> proposals, bool combat, float dt)
        {
            for (int id = 0; id < units.Length; id++)
            {
                ref readonly var unit = ref units[id];
                if (unit.Health <= 0 || unit.Target < 0) continue;
                ref readonly var definition = ref LabUnits.Catalogue[unit.Type];
                var move = Measure(unit, units[unit.Target], definition, combat);
                proposals[id] = move.Distance > move.Reach + ArrivalTolerance
                    ? Advance(move, move.Reach, definition.Speed * dt)
                    : move;
            }
        }
    }

    private sealed class PreferredRange : LabMovement
    {
        public override string Name => "Preferred range";

        public override void Plan(ReadOnlySpan<LabUnit> units, Span<LabMove> proposals, bool combat, float dt)
        {
            if (!combat)
            {
                Baseline.Plan(units, proposals, false, dt);
                return;
            }

            for (int id = 0; id < units.Length; id++)
            {
                ref readonly var unit = ref units[id];
                if (unit.Health <= 0 || unit.Target < 0) continue;
                ref readonly var definition = ref LabUnits.Catalogue[unit.Type];
                var move = Measure(unit, units[unit.Target], definition, true);
                // Enter the hold at preferred range. A held unit resumes only beyond weapon reach.
                float stop = unit.HoldingPreferred ? move.Reach :
                    move.Reach - (definition.Range - definition.PreferredRange);
                proposals[id] = move.Distance > stop + ArrivalTolerance
                    ? Advance(move, stop, definition.Speed * dt)
                    : move with { HoldingPreferred = true };
            }
        }
    }
}
