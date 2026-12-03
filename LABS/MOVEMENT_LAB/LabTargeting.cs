// Selects targets using the legacy slot mapping or bounded local nearest-enemy search.
using System;

namespace MassiveRts.MovementLab;

internal interface ILabTargeting
{
    string Id { get; }
    void Acquire(Span<LabUnit> units, int[][] living, int[] remaining, LabSpatialIndex grid, long tick);
}

internal class LabSlotTargeting : ILabTargeting
{
    public virtual string Id => "target.slot";
    public virtual void Acquire(Span<LabUnit> units, int[][] living, int[] remaining, LabSpatialIndex grid, long tick)
    {
        for (int id = 0; id < units.Length; id++)
        {
            ref var unit = ref units[id];
            if (unit.Health <= 0 || IsValid(units, unit.Target)) continue;
            Set(ref unit, Slot(unit, living, remaining));
        }
    }

    protected static bool IsValid(ReadOnlySpan<LabUnit> units, int target) => target >= 0 && units[target].Health > 0;
    protected static int Slot(in LabUnit unit, int[][] living, int[] remaining)
    {
        int enemy = 1 - unit.Faction;
        return remaining[enemy] == 0 ? -1 : living[enemy][unit.AliveSlot % remaining[enemy]];
    }

    protected static void Set(ref LabUnit unit, int target)
    {
        if (unit.Target == target) return;
        unit.Target = target;
        unit.HoldingPreferred = false;
        unit.TargetChanges++;
    }
}

internal sealed class LabNearestTargeting(int refreshTicks) : LabSlotTargeting
{
    public override string Id => "target.nearest-local";

    public override void Acquire(Span<LabUnit> units, int[][] living, int[] remaining, LabSpatialIndex grid, long tick)
    {
        for (int id = 0; id < units.Length; id++)
        {
            ref var unit = ref units[id];
            if (unit.Health <= 0) continue;
            int target = unit.Target;
            bool valid = IsValid(units, target);
            if (id % refreshTicks == tick % refreshTicks)
            {
                int nearby = grid.Nearest(units, unit, grid.Width * 4, 160);
                if (nearby >= 0 && (!valid || unit.Position.DistanceSquaredTo(units[nearby].Position) <
                    unit.Position.DistanceSquaredTo(units[target].Position) * .81f))
                    target = nearby;
            }
            if (!IsValid(units, target)) target = Slot(unit, living, remaining);
            Set(ref unit, target);
        }
    }
}
