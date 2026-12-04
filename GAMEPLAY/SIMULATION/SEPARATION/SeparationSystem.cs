// Resolves local XZ overlap using a bounded, cell-ordered counting-sort grid.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

public enum SeparationMode { Off, Normal, Hard = 3 }

public readonly record struct AlliedYieldSettings(float ClearanceFraction, float PairCap, float MeleeShare, float ExitCap);

public enum SeparationBackend { Original, ParallelA3 }

public sealed partial class SeparationSystem
{
    private const float Slop = 0.025f;
    // Bound the grid scan even when a few soldiers are far apart.
    private const int MaxGridCells = 1 << 20;

    // Indexed by soldier id.
    private const byte RangedRole = 1, FactionMask = (Factions.MaxCount - 1) << 1, VoluntaryMove = Factions.MaxCount << 1;
    private readonly int[] cellOfId;
    private byte[] slotFlags;
    private bool[] rangedByType = Array.Empty<bool>();
    private Vector2[] yieldPush;
    private bool yieldEnabled;
    private TrampleSystem trample;
    private AlliedYieldSettings yieldSettings;
    // Indexed by slot, which is the soldier's position in cell order. Neighbours are adjacent in memory.
    private readonly int[] slotId, slotContacts;
    private readonly float[] slotTier;
    private readonly float[] slotX, slotZ, slotRadius, slotPushX, slotPushZ;

    private int[] cellStart = Array.Empty<int>();
    private bool weighted, enemyContact, regularContact;
    private byte[] factions, passOverTypes;
    private RuntimeUnitCatalog passOverCatalog;
    private float[] footprintByType = Array.Empty<float>();
    private int gridWidth, gridCells;
    private Accumulator primary;
    private readonly struct WholeScan { }
    private readonly struct PartitionedScan { }
    private readonly struct StandardPairs { }
    private readonly struct WalkerPairs { }

    private struct PairStats
    {
        public long Candidates;
        public double Penetration;
        public int Overlaps, BudgetHits, YieldSkipped, YieldPushed, ExitCapped;
        public float MaxPenetration;

        public void Add(in PairStats other)
        {
            Candidates += other.Candidates;
            Penetration += other.Penetration;
            Overlaps += other.Overlaps;
            BudgetHits += other.BudgetHits;
            YieldSkipped += other.YieldSkipped;
            YieldPushed += other.YieldPushed;
            ExitCapped += other.ExitCapped;
            MaxPenetration = MathF.Max(MaxPenetration, other.MaxPenetration);
        }
    }

    private struct Accumulator(float[] x, float[] z, int[] contacts)
    {
        public readonly float[] X = x, Z = z;
        public readonly int[] Contacts = contacts;
        public Vector2[] Yield;
        public PairStats Stats;

        public void Clear(int alive, bool yielding)
        {
            Array.Clear(X, 0, alive);
            Array.Clear(Z, 0, alive);
            Array.Clear(Contacts, 0, alive);
            if (yielding) Array.Clear(Yield, 0, alive);
        }
    }

    public int YieldSkipped => primary.Stats.YieldSkipped;
    public int YieldPushed => primary.Stats.YieldPushed;
    public int ExitCapped => primary.Stats.ExitCapped;
    public int OverlapPairs => primary.Stats.Overlaps;
    internal bool MovedSoldiers { get; private set; }
    public int BudgetHits => primary.Stats.BudgetHits;
    public float MaxPenetration => primary.Stats.MaxPenetration;
    public float MeanPenetration => OverlapPairs > 0 ? (float)(primary.Stats.Penetration / OverlapPairs) : 0f;
    internal double ProfilePenetrationSum => primary.Stats.Penetration;
    public float CandidatesPerSoldier { get; private set; }
    internal long ProfileCandidateTotal => primary.Stats.Candidates;
    internal int ProfileSoldierPasses { get; private set; }
    internal int Capacity => slotId.Length;

    public SeparationSystem(int capacity)
    {
        cellOfId = new int[capacity];
        slotId = new int[capacity];
        slotTier = new float[capacity];
        slotContacts = new int[capacity];
        slotX = new float[capacity];
        slotZ = new float[capacity];
        slotRadius = new float[capacity];
        slotPushX = new float[capacity];
        slotPushZ = new float[capacity];
        primary = new(slotPushX, slotPushZ, slotContacts);
    }

    // Each pass gets a share of the tick-wide cap. Their combined displacement stays within the cap.
    public void Step(UnitState units, int passes, float gap, int neighbourBudget, float tickPushCap, int tick, byte[] voluntaryMovement = null, AlliedYieldSettings settings = default, TrampleSystem trample = null, ObstacleField obstacles = null, bool weightedSeparation = true, bool strongEnemyContact = false, bool regularSeparation = true, bool profile = false) =>
        Step(null, units, passes, gap, neighbourBudget, tickPushCap, tick, voluntaryMovement, settings,
            trample, obstacles, weightedSeparation, strongEnemyContact, regularSeparation, profile);

    internal void Step(MovementExperiments experiments, UnitState units, int passes, float gap, int neighbourBudget, float tickPushCap, int tick, byte[] voluntaryMovement = null, AlliedYieldSettings settings = default, TrampleSystem trample = null, ObstacleField obstacles = null, bool weightedSeparation = true, bool strongEnemyContact = false, bool regularSeparation = true, bool profile = false)
    {
        MovedSoldiers = false;
        primary.Stats = default;
        LastPass = default;
        enemyContact = strongEnemyContact;
        regularContact = regularSeparation;
        factions = units.Faction;
        passOverCatalog = units.WalkerPassOverActive ? units.Catalog : null;
        passOverTypes = passOverCatalog != null ? units.Type : null;
        yieldEnabled = regularContact && voluntaryMovement != null;
        weighted = weightedSeparation;
        this.trample = trample;
        CandidatesPerSoldier = 0f;
        ProfileSoldierPasses = 0;
        if (units.Count == 0 || passes <= 0) return;

        CacheFootprints(units);
        if (yieldEnabled)
        {
            slotFlags ??= new byte[cellOfId.Length];
            yieldPush ??= new Vector2[cellOfId.Length];
            primary.Yield = yieldPush;
            yieldSettings = settings with { PairCap = settings.PairCap / passes, ExitCap = settings.ExitCap / passes };
        }
        float cellWidth = Mathf.Max(0.1f, units.MaxFootprint * 2f + gap);
        float passCap = tickPushCap / passes;
        float gapLimit = enemyContact ? gap : gap - Slop;
        int aliveTotal = 0;

        for (int pass = 0; pass < passes; pass++)
        {
            long stamp = profile ? Stopwatch.GetTimestamp() : 0;
            int alive = Build(units, cellWidth, yieldEnabled ? voluntaryMovement : null);
            if (profile) LastPass.Grid += Milliseconds(stamp);
            aliveTotal += alive;
            if (alive < 2) break;
            long beforeCandidates = primary.Stats.Candidates;
            int lanes = SelectLanes(alive, neighbourBudget, profile);
            stamp = profile ? Stopwatch.GetTimestamp() : 0;
            primary.Clear(alive, yieldEnabled);
            if (profile) LastPass.Clear += Milliseconds(stamp);
            if (lanes == 1 || !TryParallelScan(lanes, alive, gapLimit, neighbourBudget, tick + pass, profile))
            {
                stamp = profile ? Stopwatch.GetTimestamp() : 0;
                ScanPairs<WholeScan>(gapLimit, neighbourBudget, tick + pass, ref primary, 0, alive);
                if (profile)
                {
                    LastPass.Scan += Milliseconds(stamp);
                    LastPass.Candidates[0] += primary.Stats.Candidates - beforeCandidates;
                }
                LastPass.Serial++;
                LastPass.Effective = Math.Max(1, LastPass.Effective);
            }
            stamp = profile ? Stopwatch.GetTimestamp() : 0;
            Apply(units, alive, passCap, obstacles, regularSeparation ? experiments : null);
            if (profile) LastPass.Apply += Milliseconds(stamp);
        }
        ProfileSoldierPasses = aliveTotal;
        if (aliveTotal > 0) CandidatesPerSoldier = (float)primary.Stats.Candidates / aliveTotal;
    }

    private void CacheFootprints(UnitState units)
    {
        int types = units.Catalog.Count;
        if (footprintByType.Length == types) return;
        footprintByType = new float[types];
        rangedByType = new bool[types];
        for (int t = 0; t < types; t++)
        {
            footprintByType[t] = units.Catalog[t].Footprint;
            rangedByType[t] = units.Catalog[t].Ranged;
        }
    }

    // Counting sort of living soldiers into a dense, padded row-major grid.
    // The one-cell padding ring means the forward stencil never needs bounds checks.
    private int Build(UnitState units, float cellWidth, byte[] voluntaryMovement)
    {
        int count = units.Count;
        Vector3[] position = units.Position;
        float[] health = units.Health;
        byte[] type = units.Type;

        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        int alive = 0;
        for (int id = 0; id < count; id++)
        {
            if (health[id] <= 0 || units.IsAirborne(id)) continue;
            Vector3 p = position[id];
            if (p.X < minX) minX = p.X;
            if (p.X > maxX) maxX = p.X;
            if (p.Z < minZ) minZ = p.Z;
            if (p.Z > maxZ) maxZ = p.Z;
            alive++;
        }
        if (alive < 2) return alive;

        double inverse, originX, originZ;
        int width, height;
        int gridBudget = Math.Min(MaxGridCells, Math.Max(4096, alive * 8));
        while (true)
        {
            inverse = 1.0 / cellWidth;
            // Rebase the array without sliding the cell boundaries as armies move.
            originX = Math.Floor(minX * inverse);
            originZ = Math.Floor(minZ * inverse);
            double requiredWidth = Math.Floor(maxX * inverse) - originX + 3;
            double requiredHeight = Math.Floor(maxZ * inverse) - originZ + 3;
            if (requiredWidth * requiredHeight <= gridBudget)
            {
                width = (int)requiredWidth;
                height = (int)requiredHeight;
                break;
            }
            cellWidth *= 1.5f;
        }
        int cells = width * height;
        if (cellStart.Length < cells + 1) cellStart = new int[Math.Min(MaxGridCells + 1, cells + 1 + (cells >> 2))];
        else Array.Clear(cellStart, 0, cells + 1);

        for (int id = 0; id < count; id++)
        {
            if (health[id] <= 0 || units.IsAirborne(id)) continue;
            Vector3 p = position[id];
            int cx = (int)(Math.Floor(p.X * inverse) - originX) + 1;
            int cz = (int)(Math.Floor(p.Z * inverse) - originZ) + 1;
            int cell = cz * width + cx;
            cellOfId[id] = cell;
            cellStart[cell]++;
        }

        // Inclusive prefix sum gives each cell's END. Scattering in reverse with a pre-decrement
        // leaves cellStart[c] as the cell's START, and cellStart[c + 1] as its end.
        int run = 0;
        for (int c = 0; c < cells; c++) { run += cellStart[c]; cellStart[c] = run; }
        cellStart[cells] = run;

        for (int id = count - 1; id >= 0; id--)
        {
            if (health[id] <= 0 || units.IsAirborne(id)) continue;
            int slot = --cellStart[cellOfId[id]];
            Vector3 p = position[id];
            slotId[slot] = id;
            slotX[slot] = p.X;
            slotZ[slot] = p.Z;
            slotRadius[slot] = footprintByType[type[id]];
            slotTier[slot] = units.Catalog[type[id]].SizeTier;
            if (voluntaryMovement != null)
            {
                slotFlags[slot] = (byte)((units.Faction[id] << 1) |
                    (rangedByType[type[id]] ? RangedRole : 0) |
                    (voluntaryMovement[id] != 0 ? VoluntaryMove : 0));
            }
        }
        gridWidth = width;
        gridCells = cells;
        return alive;
    }

    // Forward half-stencil: rest of own cell, cell (+1,0), and the three cells above ((-1,+1),(0,+1),(+1,+1)).
    // In row-major order the first two are contiguous in slot order, and so are the three above,
    // so each soldier scans exactly two linear ranges and every cross-cell pair is seen once.
    private void ScanPairs<T>(float gapLimit, int budget, int salt, ref Accumulator output, int firstSlot, int endSlot) where T : struct
    {
        if (passOverCatalog == null) Scan<T, StandardPairs>(gapLimit, budget, salt, ref output, firstSlot, endSlot);
        else Scan<T, WalkerPairs>(gapLimit, budget, salt, ref output, firstSlot, endSlot);
    }

    private void Scan<T, TPair>(float gapLimit, int budget, int salt, ref Accumulator output, int firstSlot, int endSlot)
        where T : struct where TPair : struct
    {
        int w = gridWidth;
        int[] start = cellStart;
        float[] sx = slotX, sz = slotZ, sr = slotRadius;

        for (int c = typeof(T) == typeof(PartitionedScan) ? cellOfId[slotId[firstSlot]] : 0; c < gridCells; c++)
        {
            int cellBegin = start[c], cellEnd = start[c + 1];
            if (typeof(T) == typeof(PartitionedScan) && cellBegin >= endSlot) break;
            if (cellBegin == cellEnd) continue;
            int endA = start[c + 2];
            int startB = start[c + w - 1], endB = start[c + w + 2];
            int lenB = endB - startB;

            int beginSlot = typeof(T) == typeof(PartitionedScan) ? Math.Max(cellBegin, firstSlot) : cellBegin;
            int end = typeof(T) == typeof(PartitionedScan) ? Math.Min(cellEnd, endSlot) : cellEnd;
            for (int i = beginSlot; i < end; i++)
            {
                float xi = sx[i], zi = sz[i], reach = sr[i] + gapLimit;
                int firstA = i + 1;
                int lenA = endA - firstA;
                int total = lenA + lenB;

                if (total <= budget)
                {
                    output.Stats.Candidates += total;
                    ScanRange<TPair>(i, firstA, endA, xi, zi, reach, ref output);
                    ScanRange<TPair>(i, startB, endB, xi, zi, reach, ref output);
                    continue;
                }

                // Keep the same cyclic window, but split it into contiguous ranges.
                output.Stats.BudgetHits++;
                output.Stats.Candidates += budget;
                uint hash = unchecked((uint)slotId[i] * 2654435761u + (uint)salt * 40503u);
                int index = (int)(hash % (uint)total);
                int left = budget;
                while (left > 0)
                {
                    bool inFirstRange = index < lenA;
                    int first = inFirstRange ? firstA + index : startB + index - lenA;
                    int length = Math.Min(left, (inFirstRange ? lenA : total) - index);
                    ScanRange<TPair>(i, first, first + length, xi, zi, reach, ref output);
                    left -= length;
                    index += length;
                    if (index == total) index = 0;
                }
            }
        }
    }

    private void ScanRange<TPair>(int i, int first, int end, float xi, float zi, float reach, ref Accumulator output) where TPair : struct
    {
        float[] sx = slotX, sz = slotZ, sr = slotRadius;
        int type = typeof(TPair) == typeof(WalkerPairs) ? passOverTypes[slotId[i]] : 0;
        for (int j = first; j < end; j++)
        {
            float dx = xi - sx[j], dz = zi - sz[j];
            float limit = reach + sr[j];
            float d2 = dx * dx + dz * dz;
            if (!(limit > 0f && d2 < limit * limit)) continue;
            if (typeof(TPair) == typeof(WalkerPairs) && passOverCatalog.IgnoresCrowdPair(type, passOverTypes[slotId[j]]))
                continue;
            Resolve(i, j, dx, dz, d2, limit, ref output);
        }
    }

    private void Resolve(int i, int j, float dx, float dz, float d2, float limit, ref Accumulator output)
    {
        bool strong = enemyContact && factions[slotId[i]] != factions[slotId[j]];
        if (!strong)
        {
            if (!regularContact || trample?.IgnoreSeparation(slotId[i], slotId[j]) == true) return;
            if (enemyContact)
            {
                limit -= Slop;
                if (limit <= 0f || d2 >= limit * limit) return;
            }
        }
        if (yieldEnabled)
        {
            byte a = slotFlags[i], b = slotFlags[j];
            int difference = a ^ b;
            // Gate the exception on faction before considering the two roles.
            if ((difference & FactionMask) == 0 && (difference & RangedRole) != 0)
            {
                ResolveAlliedPair(i, j, dx, dz, d2, limit, a, b, ref output);
                return;
            }
        }

        float distance = MathF.Sqrt(d2);
        float nx, nz;
        if (distance > 0.00001f)
        {
            float inverse = 1f / distance;
            nx = dx * inverse;
            nz = dz * inverse;
        }
        else
        {
            Vector2 d = CoincidentDirection(slotId[i], slotId[j]);
            nx = d.X;
            nz = d.Y;
        }
        float penetration = limit - distance;
        float correction = strong ? penetration + MathF.Min(penetration * 0.35f, Slop) : penetration;
        float radiusA = slotRadius[i], radiusB = slotRadius[j];
        // The larger body takes a smaller share of the same overlap correction.
        float pushA = correction * TierAwareShare(i, j,
            !weighted || radiusA == radiusB ? 0.5f : radiusB / (radiusA + radiusB));
        float pushB = correction - pushA;
        output.X[i] += nx * pushA; output.Z[i] += nz * pushA; output.Contacts[i]++;
        output.X[j] -= nx * pushB; output.Z[j] -= nz * pushB; output.Contacts[j]++;

        output.Stats.Overlaps++;
        output.Stats.Penetration += penetration;
        if (penetration > output.Stats.MaxPenetration) output.Stats.MaxPenetration = penetration;
    }

    private float TierAwareShare(int i, int j, float share)
    {
        if (!RuntimeUnitCatalog.CanShove(slotTier[j], slotTier[i])) return 0f;
        if (!RuntimeUnitCatalog.CanShove(slotTier[i], slotTier[j])) return 1f;
        return share;
    }

    private void ResolveAlliedPair(int i, int j, float dx, float dz, float d2, float fullLimit, byte a, byte b, ref Accumulator output)
    {
        bool firstIsMelee = (a & RangedRole) == 0;
        byte melee = firstIsMelee ? a : b;
        byte archer = firstIsMelee ? b : a;
        bool yielding = (melee & VoluntaryMove) != 0 && (archer & VoluntaryMove) == 0;
        float limit = yielding ? Mathf.Min(fullLimit, (slotRadius[i] + slotRadius[j]) * yieldSettings.ClearanceFraction) : fullLimit;
        if (d2 >= limit * limit)
        {
            output.Stats.YieldSkipped++;
            return;
        }

        float distance = MathF.Sqrt(d2);
        Vector2 direction = distance > 0.00001f
            ? new Vector2(dx / distance, dz / distance)
            : CoincidentDirection(slotId[i], slotId[j]);
        float penetration = limit - distance;
        float pairCap = yielding ? yieldSettings.PairCap : yieldSettings.ExitCap;
        float share = yielding ? (firstIsMelee ? yieldSettings.MeleeShare : 1f - yieldSettings.MeleeShare) : 0.5f;
        share = TierAwareShare(i, j, share);
        Vector2 correction = direction * Mathf.Min(penetration, pairCap);
        output.Yield[i] += correction * share;
        output.Yield[j] -= correction * (1f - share);
        if (yielding) output.Stats.YieldPushed++;
        else if (penetration > pairCap) output.Stats.ExitCapped++;
    }

    private static Vector2 CoincidentDirection(int id, int other)
    {
        uint low = (uint)Math.Min(id, other), high = (uint)Math.Max(id, other);
        uint hash = unchecked((low * 73856093u) ^ (high * 19349663u));
        float angle = (hash & 255u) * (Mathf.Tau / 256f);
        var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        return id < other ? direction : -direction;
    }

    private void Apply(UnitState units, int alive, float cap, ObstacleField obstacles, MovementExperiments experiments)
    {
        float capSquared = cap * cap;
        var deep = DeepMovementCapture.Current;
        for (int s = 0; s < alive; s++)
        {
            float px = slotPushX[s], pz = slotPushZ[s];
            int contacts = slotContacts[s];
            // Same contact damping as before: full response for isolated pairs, averaged when packed.
            if (contacts > 2)
            {
                float damp = 2f / contacts;
                px *= damp;
                pz *= damp;
            }
            if (yieldEnabled)
            {
                px += yieldPush[s].X;
                pz += yieldPush[s].Y;
            }
            float lengthSquared = px * px + pz * pz;
            if (lengthSquared == 0f) continue;
            if (lengthSquared > capSquared)
            {
                float scale = cap / MathF.Sqrt(lengthSquared);
                px *= scale;
                pz *= scale;
            }
            int id = slotId[s];
            Vector3 position = units.Position[id];
            position.X += px;
            position.Z += pz;
            bool clipped = false;
            if (obstacles != null)
            {
                long fieldStart = deep?.BeginSeparationField() ?? 0;
                byte type = units.Type[id];
                var field = obstacles.ForUnit(units.Catalog[type]);
                deep?.EndSeparationField(fieldStart);
                Vector2 safe = field.ClipMove(ObstacleField.Xz(units.Position[id]), ObstacleField.Xz(position),
                    footprintByType[type], experiments, type, MovementExperiments.Consumer.Separation);
                if (deep != null) clipped = safe != ObstacleField.Xz(position);
                position.X = safe.X;
                position.Z = safe.Y;
            }
            units.Wrecks?.CrushAlong(ObstacleField.Xz(units.Position[id]), ObstacleField.Xz(position), units.Catalog[units.Type[id]]);
            bool applied = position != units.Position[id];
            deep?.Correction(clipped, applied);
            MovedSoldiers |= applied;
            units.Position[id] = position;
            units.Grounding?.MarkMoved(id);
            units.Dirty[id] = true;
        }
    }
}
