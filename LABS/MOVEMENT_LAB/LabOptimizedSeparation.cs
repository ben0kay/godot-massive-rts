// Resolves lab overlaps in contiguous cell order while leaving targeting's index untouched.
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed partial class LabOptimizedSeparation : ILabSeparation, ILabSeparationMetrics
{
    public const string OriginalId = "sep.optimized-a";
    public const string A1Id = "sep.optimized-a.1";
    public const string A2Id = "sep.optimized-a.2";

    public const string A3Id = "sep.optimized-a.3";
    public const string A31Id = "sep.optimized-a.3.1";
    internal enum Version { Original, A1, A2, A3, A31 }
    private readonly struct OriginalScan { }
    private readonly struct CullScan { }
    private readonly struct ParallelScan { }
    private readonly struct UniformScan { }
    private readonly struct MixedScan { }
    private readonly struct SolidPairs { }
    private readonly struct PassOverPairs { }
    private readonly record struct PairMath(float Contact, float ContactSquared, float OwnWeight, float OtherWeight);

    private readonly record struct CellBounds(Vector2 Min, Vector2 Max, float Radius);

    public string Id => version switch { Version.A1 => A1Id, Version.A2 => A2Id, Version.A3 => A3Id, Version.A31 => A31Id, _ => OriginalId };
    internal static bool UsesParallelWorkers(string id) => id is A3Id or A31Id;
    internal static bool SupportsPassOver(string id) => id is OriginalId or A1Id or A3Id or A31Id;
    private readonly Version version;
    private readonly PairMath uniformPair;
    private readonly PairMath[] pairs;
    private readonly bool[] passOverPairs;
    private readonly int[] slotType;
    private readonly int typeCount;
    private readonly CellBounds[] cellBounds;
    private readonly byte[] clearNeighborMasks;
    private const int MinimumPairsForBoundsTest = 4;
    private readonly LabSeparationSettings settings;
    private readonly float minimumWidth;
    private readonly int[] starts, cellById, idBySlot;
    private readonly float[] radiusById, mobilityById, slotRadius, slotMobility;
    private readonly Vector2[] positions, corrections;
    private readonly float passCap, passCapSquared;
    private int width, cellCount;

    public bool Profile { get; set; }
    public double GridMs { get; private set; }
    public double ScanMs { get; private set; }
    public double BoundsMs { get; private set; }
    public long RejectedCandidates { get; private set; }
    public double ClearanceMs { get; private set; }
    public double Correction { get; private set; }
    public long Blocked { get; private set; }
    public long Candidates { get; private set; }
    public long Overlaps { get; private set; }
    public long BudgetHits { get; private set; }
    public double PenetrationSum { get; private set; }
    public float PeakPenetration { get; private set; }

    public LabOptimizedSeparation(LabUnit[] units, LabUnitDefinition[] catalogue, LabSeparationSettings settings,
        Version version = Version.Original, int workerCount = 0, bool[] passOverPairs = null)
    {
        this.version = version;
        this.settings = settings;
        this.passOverPairs = passOverPairs;
        typeCount = catalogue.Length;
        passCap = settings.Cap / settings.Passes;
        int count = units.Length;
        starts = new int[Math.Clamp(count * 8, 4096, 262144) + 1];
        cellById = new int[count];
        idBySlot = new int[count];
        if (version != Version.A1)
        {
            radiusById = new float[count];
            mobilityById = new float[count];
            slotRadius = new float[count];
            slotMobility = new float[count];
        }
        if (version == Version.A2)
        {
            cellBounds = new CellBounds[starts.Length - 1];
            clearNeighborMasks = new byte[cellBounds.Length];
        }
        positions = new Vector2[count];
        corrections = new Vector2[count];
        float maxRadius = 0;
        for (int id = 0; id < count; id++)
        {
            var definition = catalogue[units[id].Type];
            if (version != Version.A1)
            {
                radiusById[id] = definition.Radius;
                mobilityById[id] = Mobility(definition);
            }
            maxRadius = Mathf.Max(maxRadius, definition.Radius);
        }
        minimumWidth = 2 * maxRadius + settings.Gap;
        if (version is Version.A3 or Version.A31) InitializeWorkers(count, workerCount);
        if (passOverPairs != null) slotType = new int[count];
        if (version != Version.A1 || count == 0) return;

        passCapSquared = passCap * passCap;
        var first = catalogue[units[0].Type];
        float firstMobility = Mobility(first);
        bool uniform = true;
        foreach (ref readonly var unit in units.AsSpan())
        {
            if (unit.Type == units[0].Type) continue;
            var definition = catalogue[unit.Type];
            if (definition.Radius == first.Radius && Mobility(definition) == firstMobility) continue;
            uniform = false;
            break;
        }
        if (uniform && passOverPairs == null)
        {
            uniformPair = BuildPair(first.Radius, first.Radius, firstMobility, firstMobility);
            return;
        }

        slotType ??= new int[count];
        pairs = new PairMath[typeCount * typeCount];
        for (int own = 0; own < typeCount; own++)
        {
            var definition = catalogue[own];
            float mobility = Mobility(definition);
            for (int other = 0; other < typeCount; other++)
            {
                var neighbor = catalogue[other];
                pairs[own * typeCount + other] = BuildPair(definition.Radius, neighbor.Radius, mobility, Mobility(neighbor));
            }
        }
    }

    private static float Mobility(in LabUnitDefinition definition) =>
        Mathf.Max(.001f, 1 - definition.PushResistance) / definition.Weight;

    private PairMath BuildPair(float radius, float otherRadius, float mobility, float otherMobility)
    {
        float contact = radius + otherRadius + settings.Gap;
        float sum = mobility + otherMobility;
        return new(contact, contact * contact, mobility / sum, otherMobility / sum);
    }

    // =========================================================
    public void Step(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue)
    {
        if (version == Version.Original) Step<OriginalScan>(units, terrain, catalogue);
        else if (version == Version.A2) Step<CullScan>(units, terrain, catalogue);
        else if (version is Version.A3 or Version.A31) Step<ParallelScan>(units, terrain, catalogue);
        else if (pairs == null) Step<UniformScan>(units, terrain, catalogue);
        else Step<MixedScan>(units, terrain, catalogue);
    }

    private void Step<T>(LabUnit[] units, ILabTerrain terrain, LabUnitDefinition[] catalogue) where T : struct
    {
        Candidates = Overlaps = BudgetHits = Blocked = 0;
        GridMs = ScanMs = ClearanceMs = Correction = PenetrationSum = 0;
        PeakPenetration = 0;
        if (typeof(T) == typeof(ParallelScan) && Profile)
        {
            ParallelStats = default;
            Array.Clear(workerCandidateCounts);
        }
        if (typeof(T) == typeof(CullScan))
        {
            BoundsMs = 0;
            RejectedCandidates = 0;
        }
        for (int pass = 0; pass < settings.Passes; pass++)
        {
            long start = Profile ? Stopwatch.GetTimestamp() : 0;
            int alive = Build<T>(units);
            if (alive >= 2 && passOverPairs != null && typeof(T) != typeof(MixedScan))
                for (int slot = 0; slot < alive; slot++) slotType[slot] = units[idBySlot[slot]].Type;
            if (Profile) GridMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (alive < 2) break;
            if (typeof(T) != typeof(ParallelScan)) Array.Clear(corrections, 0, alive);
            if (typeof(T) == typeof(CullScan))
            {
                if (Profile) start = Stopwatch.GetTimestamp();
                BuildClearNeighborMasks();
                if (Profile) BoundsMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            if (typeof(T) == typeof(ParallelScan)) ScanParallel(alive);
            else
            {
                if (Profile) start = Stopwatch.GetTimestamp();
                if (passOverPairs == null) Scan<T, SolidPairs>();
                else Scan<T, PassOverPairs>();
                if (Profile) ScanMs += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            if (Profile) start = Stopwatch.GetTimestamp();
            for (int slot = 0; slot < alive; slot++)
            {
                var push = corrections[slot];
                if ((typeof(T) != typeof(UniformScan) && typeof(T) != typeof(MixedScan)) ||
                    push.LengthSquared() >= passCapSquared)
                    push = push.LimitLength(passCap);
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
    private int Build<T>(ReadOnlySpan<LabUnit> units) where T : struct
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
            if (typeof(T) == typeof(OriginalScan) || typeof(T) == typeof(CullScan) || typeof(T) == typeof(ParallelScan))
            {
                slotRadius[slot] = radiusById[id];
                slotMobility[slot] = mobilityById[id];
            }
            else if (typeof(T) == typeof(MixedScan)) slotType[slot] = units[id].Type;
        }
        return alive;
    }

    // =========================================================
    // Summarize the current pass only. Positions can change when its corrections are applied.
    private void BuildClearNeighborMasks()
    {
        for (int cell = 0; cell < cellCount; cell++)
        {
            int first = starts[cell], end = starts[cell + 1];
            if (first == end) continue;
            Vector2 min = positions[first], max = min;
            float radius = slotRadius[first];
            for (int slot = first + 1; slot < end; slot++)
            {
                var p = positions[slot];
                min = new Vector2(Mathf.Min(min.X, p.X), Mathf.Min(min.Y, p.Y));
                max = new Vector2(Mathf.Max(max.X, p.X), Mathf.Max(max.Y, p.Y));
                radius = Mathf.Max(radius, slotRadius[slot]);
            }
            cellBounds[cell] = new(min, max, radius);
        }

        for (int cell = 0; cell < cellCount; cell++)
        {
            int occupants = starts[cell + 1] - starts[cell];
            if (occupants == 0) continue;
            int nextRow = cell + width - 1;
            byte mask = 0;
            if (CanRejectNeighbor(cell, cell + 1, occupants)) mask |= 1;
            for (int offset = 0; offset < 3; offset++)
                if (CanRejectNeighbor(cell, nextRow + offset, occupants)) mask |= (byte)(2 << offset);
            clearNeighborMasks[cell] = mask;
        }
    }

    private bool CanRejectNeighbor(int cell, int neighbor, int occupants)
    {
        int neighbors = starts[neighbor + 1] - starts[neighbor];
        if (neighbors == 0 || (long)occupants * neighbors < MinimumPairsForBoundsTest) return false;
        ref readonly var a = ref cellBounds[cell];
        ref readonly var b = ref cellBounds[neighbor];
        // The axis gaps bound every constituent delta from below, and the maximum radii
        // bound every contact distance from above using the original float operations.
        Vector2 gap = new(
            Mathf.Max(0, Mathf.Max(b.Min.X - a.Max.X, a.Min.X - b.Max.X)),
            Mathf.Max(0, Mathf.Max(b.Min.Y - a.Max.Y, a.Min.Y - b.Max.Y)));
        float contact = a.Radius + b.Radius + settings.Gap;
        return gap.LengthSquared() >= contact * contact;
    }

    // =========================================================
    // Own-cell successors and the four forward neighbours form two contiguous ranges.
    private void Scan<T, TPair>(ScanWorker worker = null) where T : struct where TPair : struct
    {
        int firstCell = typeof(T) == typeof(ParallelScan) ? cellById[idBySlot[worker.First]] : 0;
        int endSlot = typeof(T) == typeof(ParallelScan) ? worker.End : starts[cellCount];
        var output = typeof(T) == typeof(ParallelScan) ? worker.Corrections : corrections;
        for (int cell = firstCell; cell < cellCount; cell++)
        {
            int first = starts[cell], last = starts[cell + 1];
            if (last == first) continue;
            if (typeof(T) == typeof(ParallelScan) && first >= endSlot) break;
            int nextEnd = starts[cell + 2];
            int nextRow = cell + width - 1;
            int rowStart = starts[nextRow], rowEnd = starts[nextRow + 3];
            byte clearMask = typeof(T) == typeof(CullScan) ? clearNeighborMasks[cell] : (byte)0;
            int slotStart = typeof(T) == typeof(ParallelScan) ? Math.Max(first, worker.First) : first;
            int slotEnd = typeof(T) == typeof(ParallelScan) ? Math.Min(last, endSlot) : last;
            for (int slot = slotStart; slot < slotEnd; slot++)
            {
                int ownStart = slot + 1;
                int checkedCount = CandidateCount(ownStart, nextEnd, rowEnd - rowStart);
                int firstEnd = Math.Min(nextEnd, ownStart + checkedCount);
                if (Profile)
                {
                    if (typeof(T) == typeof(ParallelScan))
                    {
                        worker.Candidates += checkedCount;
                        if (checkedCount == settings.Budget) worker.BudgetHits++;
                    }
                    else
                    {
                        Candidates += checkedCount;
                        if (checkedCount == settings.Budget) BudgetHits++;
                    }
                }
                Vector2 correction = output[slot];
                int secondEnd = rowStart + checkedCount - (firstEnd - ownStart);
                if (typeof(T) == typeof(CullScan) && clearMask != 0)
                    ScanCulled(slot, last, firstEnd, nextRow, secondEnd, clearMask, ref correction);
                else if (typeof(T) == typeof(OriginalScan) || typeof(T) == typeof(CullScan) || typeof(T) == typeof(ParallelScan))
                {
                    ScanRange<T, TPair>(slot, ownStart, firstEnd, ref correction, output, worker);
                    ScanRange<T, TPair>(slot, rowStart, secondEnd, ref correction, output, worker);
                }
                else
                {
                    ScanOptimizedRange<T, TPair>(slot, ownStart, firstEnd, ref correction);
                    ScanOptimizedRange<T, TPair>(slot, rowStart, secondEnd, ref correction);
                }
                output[slot] = correction;
            }
        }
    }

    // The original budget endpoints are computed before culling. Rejected slots still
    // consume budget, and retained slots are scanned in their original order.
    private void ScanCulled(int slot, int ownEnd, int firstEnd, int nextRow, int secondEnd,
        byte clearMask, ref Vector2 correction)
    {
        if ((clearMask & 1) == 0)
            ScanRange(slot, slot + 1, firstEnd, ref correction);
        else
        {
            ScanRange(slot, slot + 1, Math.Min(ownEnd, firstEnd), ref correction);
            if (Profile) RejectedCandidates += Math.Max(0, firstEnd - ownEnd);
        }

        int first = starts[nextRow];
        if ((clearMask & 14) == 0)
        {
            ScanRange(slot, first, secondEnd, ref correction);
            return;
        }

        for (int offset = 0; offset < 3 && first < secondEnd; offset++)
        {
            int end = Math.Min(starts[nextRow + offset + 1], secondEnd);
            if ((clearMask & (2 << offset)) == 0) ScanRange(slot, first, end, ref correction);
            else if (Profile) RejectedCandidates += end - first;
            first = end;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int CandidateCount(int ownStart, int nextEnd, int nextRowCount) =>
        Math.Min(nextEnd - ownStart + nextRowCount, settings.Budget);

    private void ScanRange(int slot, int first, int end, ref Vector2 ownCorrection) =>
        ScanRange<OriginalScan, SolidPairs>(slot, first, end, ref ownCorrection, corrections, null);

    private void ScanRange<T, TPair>(int slot, int first, int end, ref Vector2 ownCorrection,
        Vector2[] output, ScanWorker worker) where T : struct where TPair : struct
    {
        var position = positions[slot];
        float radius = slotRadius[slot];
        float mobility = slotMobility[slot];
        int row = typeof(TPair) == typeof(PassOverPairs) ? slotType[slot] * typeCount : 0;
        for (int other = first; other < end; other++)
        {
            if (typeof(TPair) == typeof(PassOverPairs) && passOverPairs[row + slotType[other]]) continue;
            Vector2 delta = positions[other] - position;
            float distanceSquared = delta.LengthSquared();
            float contact = radius + slotRadius[other] + settings.Gap;
            if (distanceSquared >= contact * contact) continue;
            float distance = Mathf.Sqrt(distanceSquared);
            float penetration = contact - distance;
            if (Profile)
            {
                if (typeof(T) == typeof(ParallelScan)) worker.RecordOverlap(penetration);
                else RecordOverlap(penetration);
            }
            Vector2 axis = distance > .00001f ? delta / distance :
                ((idBySlot[slot] ^ idBySlot[other]) & 1) == 0 ? Vector2.Right : Vector2.Down;
            var push = axis * (penetration * settings.Strength);
            float sum = mobility + slotMobility[other];
            ownCorrection -= push * (mobility / sum);
            output[other] += push * (slotMobility[other] / sum);
        }
    }

    // The JIT specializes the two value-type scan modes. A uniform run never reads a pair table.
    private void ScanOptimizedRange<T, TPair>(int slot, int first, int end, ref Vector2 ownCorrection)
        where T : struct where TPair : struct
    {
        var position = positions[slot];
        int pairRow = typeof(T) == typeof(MixedScan) ? slotType[slot] * typeCount : 0;
        for (int other = first; other < end; other++)
        {
            if (typeof(TPair) == typeof(PassOverPairs) && passOverPairs[pairRow + slotType[other]]) continue;
            Vector2 delta = positions[other] - position;
            float distanceSquared = delta.LengthSquared();
            PairMath pair = typeof(T) == typeof(MixedScan) ? pairs[pairRow + slotType[other]] : uniformPair;
            if (distanceSquared >= pair.ContactSquared) continue;
            float distance = Mathf.Sqrt(distanceSquared);
            float penetration = pair.Contact - distance;
            if (Profile) RecordOverlap(penetration);
            Vector2 axis = distance > .00001f ? delta / distance :
                ((idBySlot[slot] ^ idBySlot[other]) & 1) == 0 ? Vector2.Right : Vector2.Down;
            var push = axis * (penetration * settings.Strength);
            ownCorrection -= push * pair.OwnWeight;
            corrections[other] += push * pair.OtherWeight;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RecordOverlap(float penetration)
    {
        Overlaps++;
        PenetrationSum += penetration;
        PeakPenetration = Mathf.Max(PeakPenetration, penetration);
    }
}
