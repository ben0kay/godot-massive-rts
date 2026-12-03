// Resolves lab overlaps in contiguous cell order while leaving targeting's index untouched.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabOptimizedSeparation : ILabSeparation, ILabSeparationMetrics
{
    public string Id => "sep.optimized-a";
    private readonly LabSeparationSettings settings;
    private readonly float minimumWidth;
    private readonly int[] starts, cellById, idBySlot;
    private readonly float[] radiusById, mobilityById, slotRadius, slotMobility;
    private readonly Vector2[] positions, corrections;
    private readonly float passCap;
    private int width, cellCount;

    public bool Profile { get; set; }
    public double GridMs { get; private set; }
    public double ClearanceMs { get; private set; }
    public double Correction { get; private set; }
    public long Blocked { get; private set; }
    public long Candidates { get; private set; }
    public long Overlaps { get; private set; }
    public long BudgetHits { get; private set; }
    public double PenetrationSum { get; private set; }
    public float PeakPenetration { get; private set; }

    public LabOptimizedSeparation(LabUnit[] units, LabUnitDefinition[] catalogue, LabSeparationSettings settings)
    {
        this.settings = settings;
        passCap = settings.Cap / settings.Passes;
        int count = units.Length;
        starts = new int[Math.Clamp(count * 8, 4096, 262144) + 1];
        cellById = new int[count];
        idBySlot = new int[count];
        radiusById = new float[count];
        mobilityById = new float[count];
        slotRadius = new float[count];
        slotMobility = new float[count];
        positions = new Vector2[count];
        corrections = new Vector2[count];
        float maxRadius = 0;
        for (int id = 0; id < count; id++)
        {
            var definition = catalogue[units[id].Type];
            radiusById[id] = definition.Radius;
            mobilityById[id] = Mathf.Max(.001f, 1 - definition.PushResistance) / definition.Weight;
            maxRadius = Mathf.Max(maxRadius, definition.Radius);
        }
        minimumWidth = 2 * maxRadius + settings.Gap;
    }

    // =========================================================
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue)
    {
        Candidates = Overlaps = BudgetHits = Blocked = 0;
        GridMs = ClearanceMs = Correction = PenetrationSum = 0;
        PeakPenetration = 0;
        for (int pass = 0; pass < settings.Passes; pass++)
        {
            long start = Profile ? Stopwatch.GetTimestamp() : 0;
            int alive = Build(units);
            if (Profile) GridMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (alive < 2) break;
            Array.Clear(corrections, 0, alive);
            Scan();

            if (Profile) start = Stopwatch.GetTimestamp();
            for (int slot = 0; slot < alive; slot++)
            {
                var push = corrections[slot].LimitLength(passCap);
                if (push == Vector2.Zero) continue;
                ref var unit = ref units[idBySlot[slot]];
                var accepted = terrain.Accept(unit.Position, push, catalogue[unit.Type]);
                unit.Position += accepted;
                unit.SeparationDisplacement += accepted;
                if (!Profile) continue;
                Correction += accepted.Length();
                if (accepted != push) Blocked++;
            }
            if (Profile) ClearanceMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }

    // =========================================================
    // Pad all sides so the scanner can visit its forward stencil without special edge cases.
    private int Build(ReadOnlySpan<LabUnit> units)
    {
        Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);
        int alive = 0;
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            var p = units[id].Position;
            min = new Vector2(Mathf.Min(min.X, p.X), Mathf.Min(min.Y, p.Y));
            max = new Vector2(Mathf.Max(max.X, p.X), Mathf.Max(max.Y, p.Y));
            alive++;
        }
        if (alive < 2) return alive;

        double inverse = 1.0 / minimumWidth;
        int originX, originY;
        while (true)
        {
            originX = (int)Math.Floor(min.X * inverse) - 1;
            originY = (int)Math.Floor(min.Y * inverse) - 1;
            width = (int)Math.Floor(max.X * inverse) - originX + 2;
            int height = (int)Math.Floor(max.Y * inverse) - originY + 2;
            if ((long)width * height < starts.Length)
            {
                cellCount = width * height;
                break;
            }
            inverse *= 2.0 / 3.0;
        }

        Array.Clear(starts, 0, cellCount + 1);
        for (int id = 0; id < units.Length; id++)
        {
            if (units[id].Health <= 0) continue;
            var p = units[id].Position;
            int x = (int)Math.Floor(p.X * inverse) - originX;
            int y = (int)Math.Floor(p.Y * inverse) - originY;
            int cell = y * width + x;
            cellById[id] = cell;
            starts[cell]++;
        }

        int sum = 0;
        for (int cell = 0; cell < cellCount; cell++)
        {
            sum += starts[cell];
            starts[cell] = sum;
        }
        starts[cellCount] = sum;
        // Reverse scatter restores ascending unit IDs within each cell.
        for (int id = units.Length - 1; id >= 0; id--)
        {
            if (units[id].Health <= 0) continue;
            int slot = --starts[cellById[id]];
            idBySlot[slot] = id;
            positions[slot] = units[id].Position;
            slotRadius[slot] = radiusById[id];
            slotMobility[slot] = mobilityById[id];
        }
        return alive;
    }

    // =========================================================
    // Own-cell successors and the four forward neighbours form two contiguous ranges.
    private void Scan()
    {
        for (int cell = 0; cell < cellCount; cell++)
        {
            int first = starts[cell], last = starts[cell + 1];
            if (last == first) continue;
            int nextEnd = starts[cell + 2];
            int rowStart = starts[cell + width - 1], rowEnd = starts[cell + width + 2];
            for (int slot = first; slot < last; slot++)
            {
                int ownStart = slot + 1;
                int count = nextEnd - ownStart + rowEnd - rowStart;
                int checkedCount = Math.Min(count, settings.Budget);
                int firstEnd = Math.Min(nextEnd, ownStart + checkedCount);
                Candidates += checkedCount;
                if (checkedCount == settings.Budget) BudgetHits++;
                Vector2 correction = corrections[slot];
                ScanRange(slot, ownStart, firstEnd, ref correction);
                ScanRange(slot, rowStart, rowStart + checkedCount - (firstEnd - ownStart), ref correction);
                corrections[slot] = correction;
            }
        }
    }

    private void ScanRange(int slot, int first, int end, ref Vector2 ownCorrection)
    {
        var position = positions[slot];
        float radius = slotRadius[slot];
        float mobility = slotMobility[slot];
        for (int other = first; other < end; other++)
        {
            Vector2 delta = positions[other] - position;
            float distanceSquared = delta.LengthSquared();
            float contact = radius + slotRadius[other] + settings.Gap;
            if (distanceSquared >= contact * contact) continue;
            float distance = Mathf.Sqrt(distanceSquared);
            float penetration = contact - distance;
            Overlaps++;
            if (Profile) PenetrationSum += penetration;
            PeakPenetration = Mathf.Max(PeakPenetration, penetration);
            Vector2 axis = distance > .00001f ? delta / distance :
                ((idBySlot[slot] ^ idBySlot[other]) & 1) == 0 ? Vector2.Right : Vector2.Down;
            var push = axis * (penetration * settings.Strength);
            float sum = mobility + slotMobility[other];
            ownCorrection -= push * (mobility / sum);
            corrections[other] += push * (slotMobility[other] / sum);
        }
    }
}
