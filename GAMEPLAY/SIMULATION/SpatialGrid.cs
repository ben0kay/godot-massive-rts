// Reused linked-cell index with candidate-bounded local enemy queries.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using BitOperations = System.Numerics.BitOperations;
using Godot;
namespace MassiveRts;

public enum PursuitReason { LiveRefresh, ScheduledAcquisition, ExtraReplacement, Preparation }

public enum ScheduledPursuitCause { NoPreviousTarget, MeleeNearLoss, MeleeFarLoss, RangedNearLoss, RangedFarLoss }

public readonly record struct PursuitSample(int Queries, long SearchTicks, int ChangedTargets);

public sealed class SpatialGrid
{
    private readonly Dictionary<Vector3I, int> overflowHeads = new();
    private readonly int[] heads, occupied;
    private readonly int halfWidth, width;
    private int occupiedCount;
    private readonly int[] next;
    private readonly float cellSize;
    private readonly Vector2[] factionMin = new Vector2[Factions.Count];
    private readonly Vector2[] factionMax = new Vector2[Factions.Count];
    private readonly OccupiedCellTree[] pursuitTrees;
    private bool pursuitTreesReady;
    private int occupiedFactions;
    public bool PrunePursuitCells { get; set; } = true;
    public int LimitedQueries { get; private set; }
    private readonly bool profileTargeting;
    internal bool CaptureTargeting { get; set; }
    public bool ProfileTargeting => profileTargeting || CaptureTargeting;
    internal int ProfiledLocalQueryCaps { get; private set; }
    public int LocalSearchQueries { get; private set; }
    public long LocalSearchTicks { get; private set; }
    public long PursuitSearchTicks { get; private set; }
    public long PursuitBuildTicks { get; private set; }

    private readonly PursuitSample[] pursuitSamples = new PursuitSample[(int)PursuitReason.Preparation];
    public PursuitSample PursuitTiming(PursuitReason reason) => pursuitSamples[(int)reason];

    private readonly PursuitSample[] scheduledPursuitSamples = new PursuitSample[5];
    public PursuitSample ScheduledPursuitTiming(ScheduledPursuitCause cause) => scheduledPursuitSamples[(int)cause];
    public int ReplacementBudgetExhaustedSteps { get; private set; }
    public int DeferredReplacements { get; private set; }
    public int PursuitBudgetDeferrals { get; private set; }
    public int PursuitDelayDeferrals { get; private set; }
    public int NearbyPursuitResults { get; private set; }
    public int NearbyPursuitResultsWithoutLocalSearch { get; private set; }

    public void RecordReplacementBudget(bool exhausted, int deferred, int pursuitBudgetDeferrals, int pursuitDelayDeferrals)
    {
        if (exhausted) ReplacementBudgetExhaustedSteps++;
        DeferredReplacements += deferred;
        PursuitBudgetDeferrals += pursuitBudgetDeferrals;
        PursuitDelayDeferrals += pursuitDelayDeferrals;
    }

    public void ResetTargetingTimings()
    {
        LocalSearchQueries = ProfiledLocalQueryCaps = 0;
        LocalSearchTicks = PursuitSearchTicks = PursuitBuildTicks = 0;
        Array.Clear(pursuitSamples);
        Array.Clear(scheduledPursuitSamples);
        ReplacementBudgetExhaustedSteps = DeferredReplacements = 0;
        PursuitBudgetDeferrals = PursuitDelayDeferrals = 0;
        NearbyPursuitResults = NearbyPursuitResultsWithoutLocalSearch = 0;
    }

    public SpatialGrid(int capacity, float size, bool profileTargeting = false)
    {
        this.profileTargeting = profileTargeting;
        next = new int[capacity];
        occupied = new int[capacity];
        cellSize = size;
        pursuitTrees = new OccupiedCellTree[Factions.Count];
        for (int i = 0; i < pursuitTrees.Length; i++) pursuitTrees[i] = new OccupiedCellTree(size);
        halfWidth = Mathf.CeilToInt(640f / size);
        width = halfWidth * 2;
        heads = new int[width * width * Factions.Count];
    }

    // Zero denotes an empty cell. Stored IDs are offset by one.
    private int DenseIndex(int x, int z, int faction)
    {
        x += halfWidth;
        z += halfWidth;
        return (uint)x < (uint)width && (uint)z < (uint)width ? (z * width + x) * Factions.Count + faction : -1;
    }

    private int Head(int x, int z, int faction)
    {
        int index = DenseIndex(x, z, faction);
        if (index >= 0) return heads[index] - 1;
        return overflowHeads.TryGetValue(new Vector3I(x, z, faction), out int id) ? id : -1;
    }
    private Vector2I Cell(Vector3 p) => new(Mathf.FloorToInt(p.X / cellSize), Mathf.FloorToInt(p.Z / cellSize));
    // =========================================================
    public void Rebuild(UnitState units)
    {
        for (int i = 0; i < occupiedCount; i++) heads[occupied[i]] = 0;
        occupiedCount = 0;
        occupiedFactions = 0;
        overflowHeads.Clear();
        LimitedQueries = 0;
        pursuitTreesReady = false;
        for (int faction = 0; faction < Factions.Count; faction++)
        {
            factionMin[faction] = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            factionMax[faction] = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        }
        // Reverse insertion preserves low IDs at the head; rotating queries change their start cell.
        for (int id = units.Count - 1; id >= 0; id--)
            if (units.IsCombatant(id)) AddSoldier(units, id);
    }

    internal void AddSoldier(UnitState units, int i)
    {
        pursuitTreesReady = false;
        Vector3 position = units.Position[i];
        int faction = units.Faction[i];
        occupiedFactions |= 1 << faction;
        var point = new Vector2(position.X, position.Z);
        factionMin[faction] = factionMin[faction].Min(point);
        factionMax[faction] = factionMax[faction].Max(point);
        var cell = Cell(position);
        int index = DenseIndex(cell.X, cell.Y, faction);
        if (index >= 0)
        {
            int previous = heads[index];
            if (previous == 0) occupied[occupiedCount++] = index;
            next[i] = previous - 1;
            heads[index] = i + 1;
        }
        else
        {
            var key = new Vector3I(cell.X, cell.Y, faction);
            next[i] = overflowHeads.TryGetValue(key, out int first) ? first : -1;
            overflowHeads[key] = i;
        }
    }
    // =========================================================
    private float darknessDetectionScale = 1f;
    private float nightPursuitRange = float.PositiveInfinity;

    internal void ConfigureDarknessDetection(float darkness, BattlefieldNightConfig config)
    {
        darknessDetectionScale = 1f - darkness * config.MaximumDetectionReduction;
        nightPursuitRange = darkness > 0f ? config.NightPursuitReferenceRange * darknessDetectionScale : float.PositiveInfinity;
    }

    internal float DetectionRadius(UnitState units, int id, float daylightRadius, float contactPadding = 0f)
    {
        if (darknessDetectionScale == 1f) return daylightRadius;
        ref readonly var stats = ref units.Catalog[units.Type[id]];
        float contact = stats.Ranged ? stats.MinimumFireRange + 0.1f :
            stats.MeleeAttackRadius + units.MaxFootprint + contactPadding;
        return Mathf.Min(daylightRadius, Mathf.Max(contact, daylightRadius * darknessDetectionScale));
    }

    public int FindEnemy(UnitState units, int id, float radius, int budget, int tick, ObstacleField clearSight = null, int rank = 1, int incumbent = -1, float minimumRange = 0f, float meleeReachPadding = -1f, Vector3? guardPost = null, float guardRadius = 0f)
    {
        if (!units.Catalog[units.Type[id]].TargetsUnits) return -1;
        if (!ProfileTargeting) return SearchLocal(units, id, radius, budget, tick, clearSight, rank, incumbent, minimumRange, meleeReachPadding, guardPost, guardRadius);
        LocalSearchQueries++;
        long start = Stopwatch.GetTimestamp();
        int found = SearchLocal(units, id, radius, budget, tick, clearSight, rank, incumbent, minimumRange, meleeReachPadding, guardPost, guardRadius);
        LocalSearchTicks += Stopwatch.GetTimestamp() - start;
        return found;
    }

    // Priority and fallback share the same spatial traversal and candidate budget.
    private int SearchLocal(UnitState units, int id, float radius, int budget, int tick, ObstacleField clearSight, int rank, int incumbent, float minimumRange, float meleeReachPadding, Vector3? guardPost, float guardRadius)
    {
        Vector3 position = units.Position[id];
        int enemies = EnemiesOf(units.Faction[id]);
        Vector3 searchCenter = guardPost ?? position;
        float searchRadius = guardPost.HasValue ? guardRadius : radius;
        // A disjoint XZ interval proves the spherical query cannot reach that faction.
        for (int mask = enemies; mask != 0; mask &= mask - 1)
        {
            int faction = BitOperations.TrailingZeroCount(mask);
            Vector2 min = factionMin[faction], max = factionMax[faction];
            if (searchCenter.X + searchRadius < min.X || searchCenter.X - searchRadius > max.X ||
                searchCenter.Z + searchRadius < min.Y || searchCenter.Z - searchRadius > max.Y)
                enemies &= ~(1 << faction);
        }
        if (enemies == 0) return -1;
        Vector2I center = Cell(searchCenter);
        int cells = Mathf.CeilToInt(searchRadius / cellSize), examined = 0, best = -1;
        float radiusSquared = radius * radius, bestDistance = radiusSquared;
        float minimumSquared = minimumRange * minimumRange;
        ref readonly var seeker = ref units.Catalog[units.Type[id]];
        byte priority = units.TargetPriority(id);
        TagTargeting tags = units.TagTargetingFor(id);
        bool tagged = tags.Active;
        float fireReach = tagged && seeker.Ranged ? units.RangedReach(id, seeker) : 0f;
        float fireReachSquared = fireReach * fireReach;
        int bestRank = -1;
        int maximumRank = tags.MaximumRank(priority);
        bool varied = !tagged && priority == 0 && rank > 1 && !seeker.HasBeam;
        Span<(int Id, float Distance)> ranked = varied ? stackalloc (int, float)[3] : Span<(int, float)>.Empty;
        int rankedCount = 0;
        if (varied && incumbent >= 0 && units.CanDetectGroundTarget(position, incumbent))
        {
            float distance = position.DistanceSquaredTo(units.Position[incumbent]);
            if (distance <= bestDistance &&
                (minimumSquared == 0f || ObstacleField.Xz(position).DistanceSquaredTo(ObstacleField.Xz(units.Position[incumbent])) >= minimumSquared) &&
                clearSight?.BlocksSight(position, units.Position[incumbent]) != true)
            {
                ranked[0] = (incumbent, distance);
                rankedCount = 1;
            }
        }
        // Search center outwards so dense distant cells cannot consume the entire query first.
        int firstRing = minimumRange > 0f && !guardPost.HasValue ? Mathf.FloorToInt(minimumRange / (cellSize * 1.414214f)) : 0;
        for (int ring = firstRing; ring <= cells; ring++)
        {
            if (minimumRange > 0f && !varied && bestRank == maximumRank && (maximumRank == 0 || !guardPost.HasValue))
            {
                float nextDistance = Mathf.Max(0, ring - 1) * cellSize;
                if (nextDistance * nextDistance >= bestDistance) break;
            }
            int width = ring * 2 + 1, perimeter = ring == 0 ? 1 : ring * 8;
            int start = (id + tick) % perimeter;
            for (int k = 0; k < perimeter; k++)
            {
                int edge = (k + start) % perimeter;
                int dx, dz;
                if (ring == 0) { dx = 0; dz = 0; }
                else if (edge < width) { dx = edge - ring; dz = -ring; }
                else if (edge < width + width - 1) { dx = ring; dz = edge - width - ring + 1; }
                else if (edge < width * 3 - 2) { dx = ring - 1 - (edge - (width * 2 - 1)); dz = ring; }
                else { dx = -ring; dz = ring - 1 - (edge - (width * 3 - 2)); }
                for (int mask = enemies; mask != 0; mask &= mask - 1)
                {
                    int faction = BitOperations.TrailingZeroCount(mask);
                    for (int other = Head(center.X + dx, center.Y + dz, faction); other >= 0; other = next[other])
                    {
                        if (++examined > budget) { LimitedQueries++; if (CaptureTargeting) ProfiledLocalQueryCaps++; return varied ? ChooseRank(ranked, rankedCount, rank) : best; }
                        if (units.Health[other] <= 0f || !units.CanDetectGroundTarget(position, other) || (varied && other == incumbent)) continue;
                        if (minimumSquared > 0f && ObstacleField.Xz(position).DistanceSquaredTo(ObstacleField.Xz(units.Position[other])) < minimumSquared)
                            continue;
                        float distance = position.DistanceSquaredTo(units.Position[other]);
                        if (guardPost is Vector3 post &&
                            ObstacleField.Xz(post).DistanceSquaredTo(ObstacleField.Xz(units.Position[other])) > guardRadius * guardRadius)
                            continue;
                        if (meleeReachPadding >= 0f)
                        {
                            float contact = units.Catalog[units.Type[id]].MeleeAttackRadius +
                                units.Catalog[units.Type[other]].Footprint + meleeReachPadding;
                            if (distance > contact * contact) continue;
                        }
                        if (!varied)
                        {
                            if (distance >= radiusSquared) continue;
                            int candidateRank = tagged
                                ? tags.Rank(units.Catalog.Tags(units.Type[other]), units.Catalog[units.Type[other]].SizeTier, priority)
                                : units.MatchesPriority(other, priority) ? 1 : 0;
                            if (candidateRank < 0 || candidateRank < bestRank ||
                                (candidateRank == bestRank && distance >= bestDistance) || (seeker.HasBeam
                                ? !ProjectileSystem.HasBeamSight(units, id, other, seeker, clearSight)
                                : clearSight?.BlocksSight(position, units.Position[other]) == true ||
                                  (tagged && seeker.Ranged && distance <= fireReachSquared &&
                                   !ProjectileSystem.HasTerrainSight(units, id, other, seeker)))) continue;
                            bestRank = candidateRank;
                            bestDistance = distance;
                            best = other;
                            continue;
                        }
                        if (distance > bestDistance) continue;
                        int insert = rankedCount;
                        while (insert > 0 && (distance < ranked[insert - 1].Distance ||
                            (distance == ranked[insert - 1].Distance && other < ranked[insert - 1].Id)))
                            insert--;
                        if (insert == rank || clearSight?.BlocksSight(position, units.Position[other]) == true) continue;
                        rankedCount = Mathf.Min(rankedCount + 1, rank);
                        for (int index = rankedCount - 1; index > insert; index--) ranked[index] = ranked[index - 1];
                        ranked[insert] = (other, distance);
                    }
                }
            }
        }
        return varied ? ChooseRank(ranked, rankedCount, rank) : best;
    }

    private static int ChooseRank(ReadOnlySpan<(int Id, float Distance)> ranked, int count, int rank)
    {
        if (count == 0) return -1;
        if (count < rank) return ranked[0].Id;
        float nearLimit = Mathf.Sqrt(ranked[0].Distance) * 1.10f + 0.5f;
        return ranked[rank - 1].Distance <= nearLimit * nearLimit ? ranked[rank - 1].Id : ranked[0].Id;
    }

    // Long-range queries share a tree built once per tick, only when needed.
    public int FindPursuitEnemy(UnitState units, int id, int previous, PursuitReason reason,
        int retainedTarget = -1, float localRadius = 0f, bool searchedLocally = false) =>
        FindPursuitEnemy(units, id, previous, reason, retainedTarget, localRadius, searchedLocally, default, out _);

    internal int FindPursuitEnemy(UnitState units, int id, int previous, PursuitReason reason,
        int retainedTarget, float localRadius, bool searchedLocally, ObstacleNavigation.AttackProbe attack,
        out bool disconnectedPrevious, int excluded = -1)
    {
        disconnectedPrevious = false;
        if (!units.Catalog[units.Type[id]].TargetsUnits) return -1;
        int enemies = EnemiesOf(units.Faction[id]);
        if (enemies == 0) return -1;
        bool measure = ProfileTargeting && reason != PursuitReason.Preparation;
        long start = measure ? Stopwatch.GetTimestamp() : 0;
        if (!pursuitTreesReady)
        {
            BuildPursuitTrees();
            if (measure)
            {
                long built = Stopwatch.GetTimestamp();
                PursuitBuildTicks += built - start;
                start = built;
            }
        }
        float maximum = Mathf.Max(localRadius, nightPursuitRange);
        int best = excluded >= 0
            ? FindConnectedReplacement(units, id, enemies, maximum * maximum, attack, excluded)
            : FindNearestEnemy(units, units.Position[id], enemies, previous,
                concealment: true, maximumSquared: maximum * maximum, seeker: id);
        if (attack.Rejects(best))
        {
            disconnectedPrevious = best == retainedTarget;
            best = FindConnectedReplacement(units, id, enemies, maximum * maximum, attack, best);
        }
        if (measure)
        {
            long elapsed = Stopwatch.GetTimestamp() - start;
            PursuitSearchTicks += elapsed;
            ref PursuitSample sample = ref pursuitSamples[(int)reason];
            sample = new PursuitSample(sample.Queries + 1, sample.SearchTicks + elapsed,
                sample.ChangedTargets + (best != previous ? 1 : 0));

            float radiusSquared = localRadius * localRadius;
            if (best >= 0 && units.Position[id].DistanceSquaredTo(units.Position[best]) <= radiusSquared)
            {
                NearbyPursuitResults++;
                if (!searchedLocally) NearbyPursuitResultsWithoutLocalSearch++;
            }
            if (reason == PursuitReason.ScheduledAcquisition)
            {
                ScheduledPursuitCause cause = ScheduledPursuitCause.NoPreviousTarget;
                if (retainedTarget >= 0)
                {
                    bool near = units.Position[id].DistanceSquaredTo(units.Position[retainedTarget]) <= radiusSquared;
                    bool ranged = units.Catalog[units.Type[id]].Ranged;
                    cause = ranged
                        ? (near ? ScheduledPursuitCause.RangedNearLoss : ScheduledPursuitCause.RangedFarLoss)
                        : (near ? ScheduledPursuitCause.MeleeNearLoss : ScheduledPursuitCause.MeleeFarLoss);
                }
                ref PursuitSample scheduled = ref scheduledPursuitSamples[(int)cause];
                scheduled = new PursuitSample(scheduled.Queries + 1, scheduled.SearchTicks + elapsed, 0);
            }
        }
        return best;
    }

    private int FindConnectedReplacement(UnitState units, int id, int enemies, float maximumSquared,
        ObstacleNavigation.AttackProbe attack, int excluded)
    {
        int best = -1, budget = 128;
        bool useTags = units.HasTagTargeting(id);
        for (int mask = enemies; mask != 0 && budget > 0; mask &= mask - 1)
        {
            int faction = BitOperations.TrailingZeroCount(mask);
            best = pursuitTrees[faction].FindFiltered(units, next, units.Position[id], id, best,
                maximumSquared, ref budget, attack, useTags, excluded);
        }
        return best;
    }

    internal int FindNearestGroundEnemy(UnitState units, Vector3 position, byte faction)
    {
        int enemies = EnemiesOf(faction);
        if (enemies == 0) return -1;
        if (!pursuitTreesReady) BuildPursuitTrees();
        return FindNearestEnemy(units, position, enemies, -1, concealment: units.Forest?.HasDense == true);
    }

    private void BuildPursuitTrees()
    {
        foreach (OccupiedCellTree tree in pursuitTrees) tree.Clear();
        for (int i = 0; i < occupiedCount; i++)
        {
            int index = occupied[i];
            int cell = index / Factions.Count;
            pursuitTrees[index % Factions.Count].Add(cell % width - halfWidth, cell / width - halfWidth, heads[index] - 1);
        }
        foreach (var entry in overflowHeads)
            pursuitTrees[entry.Key.Z].Add(entry.Key.X, entry.Key.Y, entry.Value);
        foreach (OccupiedCellTree tree in pursuitTrees) tree.Build();
        pursuitTreesReady = true;
    }

    private int FindNearestEnemy(UnitState units, Vector3 position, int enemies, int previous, bool concealment = false, float maximumSquared = float.PositiveInfinity, int seeker = -1)
    {
        int best = previous >= 0 && concealment && !units.CanDetectGroundTarget(position, previous) ? -1 : previous;
        bool filtered = seeker >= 0 && units.HasTagTargeting(seeker);
        int budget = 128;
        for (int mask = enemies; mask != 0; mask &= mask - 1)
        {
            int faction = BitOperations.TrailingZeroCount(mask);
            if (filtered)
            {
                best = pursuitTrees[faction].FindFiltered(units, next, position, seeker, best, maximumSquared, ref budget);
                if (budget == 0) break;
                continue;
            }
            int found = pursuitTrees[faction].FindNearest(units, next, position, best, PrunePursuitCells, concealment, maximumSquared);
            if (found >= 0) best = found;
        }
        return best;
    }

    private int EnemiesOf(int faction) => occupiedFactions & ~(1 << faction);

    // A broadphase wakeup only. Combat still tests actual distance and visibility.
    internal bool HasOpposingCells(Vector3 position, float radius, byte faction)
    {
        int enemies = EnemiesOf(faction);
        for (int mask = enemies; mask != 0; mask &= mask - 1)
        {
            int enemy = BitOperations.TrailingZeroCount(mask);
            var low = factionMin[enemy];
            var high = factionMax[enemy];
            if (position.X + radius < low.X || position.X - radius > high.X ||
                position.Z + radius < low.Y || position.Z - radius > high.Y)
                enemies &= ~(1 << enemy);
        }
        if (enemies == 0) return false;

        var extent = new Vector3(radius, 0f, radius);
        var candidates = new CandidateCursor(this, Cell(position - extent), Cell(position + extent), enemies);
        return candidates.MoveNext();
    }

    // Enumerate opposing pre-movement cells without allocating a candidate list.
    public CandidateCursor GetCandidates(Vector3 center, float radius, int sourceFaction)
    {
        Vector3 extent = new(radius, 0f, radius);
        return new CandidateCursor(this, Cell(center - extent), Cell(center + extent), EnemiesOf(sourceFaction));
    }

    public CandidateCursor GetNearbySoldiers(Vector3 center, float radius)
    {
        Vector3 extent = new(radius, 0f, radius);
        return new CandidateCursor(this, Cell(center - extent), Cell(center + extent), occupiedFactions);
    }

    internal CandidateCursor GetNearbyAllies(Vector2 center, float radius, byte faction)
    {
        Vector3 position = new(center.X, 0f, center.Y);
        Vector3 extent = new(radius, 0f, radius);
        return new CandidateCursor(this, Cell(position - extent), Cell(position + extent), occupiedFactions & (1 << faction));
    }

    public struct CandidateCursor
    {
        private readonly SpatialGrid grid;
        private readonly Vector2I min, max;
        private readonly int enemies;
        private int x, z, nextId, remainingFactions;
        public int Current { get; private set; }

        internal CandidateCursor(SpatialGrid grid, Vector2I min, Vector2I max, int enemies)
        {
            this.grid = grid;
            this.min = min;
            this.max = max;
            this.enemies = enemies;
            x = min.X;
            z = min.Y;
            remainingFactions = enemies;
            nextId = Current = -1;
        }

        public bool MoveNext()
        {
            if (enemies == 0) return false;
            while (nextId < 0)
            {
                if (remainingFactions == 0)
                {
                    if (x == max.X) { x = min.X; z++; }
                    else x++;
                    remainingFactions = enemies;
                }
                if (z > max.Y) return false;
                int faction = BitOperations.TrailingZeroCount(remainingFactions);
                remainingFactions &= remainingFactions - 1;
                nextId = grid.Head(x, z, faction);
            }
            Current = nextId;
            nextId = grid.next[Current];
            return true;
        }
    }

    internal CandidateCursor GetSegmentCandidates(Vector3 from, Vector3 segment, float padding, int sourceFaction)
    {
        Vector3 end = from + segment;
        var min = Cell(new Vector3(Mathf.Min(from.X, end.X) - padding, 0, Mathf.Min(from.Z, end.Z) - padding));
        var max = Cell(new Vector3(Mathf.Max(from.X, end.X) + padding, 0, Mathf.Max(from.Z, end.Z) + padding));
        return new CandidateCursor(this, min, max, EnemiesOf(sourceFaction));
    }

    // Search pre-movement cells padded by the maximum distance a soldier moved this tick.
    public int FirstProjectileHit(UnitState units, int sourceFaction, Vector3 from, Vector3 segment,
        float radius, float movementPadding, out float fraction, float before = float.PositiveInfinity,
        float? verticalTolerance = null)
    {
        float padding = Mathf.Max(radius, units.MaxFootprint) + movementPadding;
        bool heightAware = verticalTolerance.HasValue;
        float tolerance = verticalTolerance.GetValueOrDefault();
        float lengthSquared = segment.LengthSquared();
        double horizontalLengthSquared = (double)segment.X * segment.X + (double)segment.Z * segment.Z;
        double endY = (double)from.Y + segment.Y;
        double lowY = Math.Min(from.Y, endY), highY = Math.Max(from.Y, endY);
        fraction = before;
        int hit = -1;
        var candidates = GetSegmentCandidates(from, segment, padding, sourceFaction);
        while (candidates.MoveNext())
        {
            int id = candidates.Current;
            if (!units.IsCombatant(id)) continue;
            ref readonly UnitStats type = ref units.Catalog[units.Type[id]];
            float hitRadius = Mathf.Max(radius, type.Footprint);
            Vector3 position = units.Position[id];
            float entry;
            if (heightAware)
            {
                double bottom = (double)position.Y - tolerance;
                double top = (double)position.Y + type.Height + tolerance;
                if (lowY > top || highY < bottom) continue;
                entry = CylinderEntry(from, segment, position, hitRadius, bottom, top, horizontalLengthSquared, fraction);
            }
            else
            {
                Vector3 relative = position + Vector3.Up * (type.Height * 0.5f) - from;
                float outside = relative.LengthSquared() - hitRadius * hitRadius;
                entry = 0f;
                if (outside > 0f)
                {
                    float projection = relative.Dot(segment);
                    float discriminant = projection * projection - lengthSquared * outside;
                    if (lengthSquared <= 0f || projection <= 0f || discriminant < 0f) continue;
                    entry = (projection - Mathf.Sqrt(discriminant)) / lengthSquared;
                    if (entry > 1f) continue;
                }
            }
            if (entry >= fraction) continue;
            fraction = entry;
            hit = id;
            if (entry == 0f) return hit;
        }
        return hit;
    }

    // Intersect the height slab and horizontal circle intervals within the remaining sweep.
    private static float CylinderEntry(Vector3 from, Vector3 segment, Vector3 center, float radius,
        double bottom, double top, double horizontalLengthSquared, float before)
    {
        double enter = 0d, exit = Math.Min(1d, before);
        if (segment.Y != 0f)
        {
            double a = (bottom - from.Y) / segment.Y, b = (top - from.Y) / segment.Y;
            enter = Math.Max(enter, Math.Min(a, b));
            exit = Math.Min(exit, Math.Max(a, b));
            if (enter > exit) return float.PositiveInfinity;
        }

        double x = (double)center.X - from.X, z = (double)center.Z - from.Z;
        double radiusSquared = (double)radius * radius;
        if (horizontalLengthSquared == 0d)
            return x * x + z * z <= radiusSquared ? (float)enter : float.PositiveInfinity;

        double projection = x * segment.X + z * segment.Z;
        double cross = x * segment.Z - z * segment.X;
        double discriminant = horizontalLengthSquared * radiusSquared - cross * cross;
        if (discriminant < 0d) return float.PositiveInfinity;
        double extent = Math.Sqrt(discriminant);
        enter = Math.Max(enter, (projection - extent) / horizontalLengthSquared);
        exit = Math.Min(exit, (projection + extent) / horizontalLengthSquared);
        return enter <= exit ? (float)enter : float.PositiveInfinity;
    }
}
