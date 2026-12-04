// Static XZ obstacle index shared by ground movement, visibility and projectile sweeps.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

public sealed class ObstacleField
{
    private readonly record struct Box(Vector2 Min, Vector2 Max);
    private readonly record struct Leaf(Box Bounds, Vector2? AirborneHeightRange, bool AllowInteriorEscape, ObstacleSource Source);
    private readonly record struct Node(Box Bounds, int Left, int Right, bool AllowInteriorEscape = false, ObstacleSource Source = default);
    private readonly Node[] nodes;
    private int nodeCount;
    private readonly float lowestWreckTier;
    private readonly float highestMinimumBlockingTier;
    private readonly float lowestMaximumBlockingTier = float.PositiveInfinity;
    private System.Collections.Generic.Dictionary<float, ObstacleField> tierFields;
    private readonly bool hasInteriorEscape;
    internal bool HasNaturalSlopes { get; }
    private System.Collections.Generic.Dictionary<(float Tier, float Angle), ObstacleField> movementProfiles;
    private readonly Vector2?[] airborneHeights;
    internal bool HasDynamicDenseForest => lowestMaximumBlockingTier < float.PositiveInfinity;
    internal string DescribeDeepGeometry(System.Collections.Generic.IEnumerable<(float Tier, float Slope)> profiles)
    {
        var report = new System.Text.StringBuilder("End movement geometry (compiled rectangles; source counts before profile filtering)");
        var counts = new int[Enum.GetValues<ObstacleSource>().Length];
        foreach (var area in rectangles) counts[(int)area.Source]++;
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) report.Append($" · {(ObstacleSource)i} {counts[i]:N0}");
        report.AppendLine($" · bridge openings {Bridges.Length:N0}");
        foreach (var (tier, slope) in profiles)
        {
            ObstacleField field = this;
            if (HasNaturalSlopes)
                field = movementProfiles?.TryGetValue((tier, slope), out var profileField) == true ? profileField : null;
            else if (tierFields?.TryGetValue(tier, out var filtered) == true)
                field = filtered;
            if (field == null) continue;
            int natural = 0;
            foreach (var area in field.rectangles)
                if (area.Source == ObstacleSource.NaturalSlope) natural++;
            int depth = field.RectangleCount <= 1 ? 0 : 1 + System.Numerics.BitOperations.Log2((uint)(field.RectangleCount - 1));
            report.AppendLine($"  Tier {tier}, slope {slope}° · BVH nodes/leaves {field.nodeCount:N0}/{field.RectangleCount:N0} · max depth {depth} · natural slope leaves {natural:N0}");
        }
        return report.ToString().TrimEnd();
    }

    internal int BvhNodeCount => nodeCount;
    public int RectangleCount => rectangles.Length;
    public ReadOnlySpan<ObstacleRectangle> Rectangles => rectangles;
    private readonly ObstacleRectangle[] rectangles;
    public int LosQueries { get; private set; }
    public int LosBlocks { get; private set; }
    public int ClippedMoves { get; private set; }
    public bool ProfileQueries { get; set; }

    public enum Query { Corridor, Clip, Sweep, Sight, Circle }
    public struct QuerySample
    {
        public int Calls, Timed;
        public long Ticks;
        public double Microseconds => Timed == 0 ? 0d : Ticks * 1_000_000d / Stopwatch.Frequency / Timed;
    }

    internal sealed class CaptureQueries
    {
        internal struct Totals { public long Calls, Timed, Ticks; }
        internal readonly Totals[] Samples = new Totals[5];
        internal long LosBlocked, MovesClipped;
        internal bool Active = true;
    }

    private CaptureQueries captureQueries;

    internal void SetQueryCapture(CaptureQueries capture)
    {
        if (ReferenceEquals(captureQueries, capture)) return;
        captureQueries = capture;
        BaseSight?.SetQueryCapture(capture);
        if (DenseForestSight != this) DenseForestSight?.SetQueryCapture(capture);
        if (tierFields != null)
            foreach (var field in tierFields.Values) field.SetQueryCapture(capture);
        if (movementProfiles != null)
            foreach (var field in movementProfiles.Values) field.SetQueryCapture(capture);
    }

    private readonly QuerySample[] samples = new QuerySample[5];
    public QuerySample Sample(Query query) => samples[(int)query];

    private long BeginSample(Query query)
    {
        int index = (int)query;
        bool sampleManual = ProfileQueries && (++samples[index].Calls & 63) == 1;
        bool sampleCapture = captureQueries is { Active: true } capture && (++capture.Samples[index].Calls & 63) == 1;
        return sampleManual || sampleCapture ? Stopwatch.GetTimestamp() : 0;
    }

    private void EndSample(Query query, long start)
    {
        if (start == 0) return;
        int index = (int)query;
        long elapsed = Stopwatch.GetTimestamp() - start;
        if (ProfileQueries && (samples[index].Calls & 63) == 1)
        {
            samples[index].Ticks += elapsed;
            samples[index].Timed++;
        }
        if (captureQueries is { Active: true } capture && (capture.Samples[index].Calls & 63) == 1)
        {
            capture.Samples[index].Ticks += elapsed;
            capture.Samples[index].Timed++;
        }
    }

    public float Boundary { get; }
    internal Rect2[] Bridges { get; }
    internal ObstacleField DenseForestSight { get; private init; }
    private ObstacleField BaseSight { get; init; }
    internal ObstacleField WithoutDenseForest => DenseForestSight == null ? this : BaseSight;

    internal static ObstacleField WithDenseForest(ObstacleField cover, ObstacleField forest)
    {
        if (forest == null) return cover;
        if (cover == null) return forest;
        var rectangles = new ObstacleRectangle[cover.RectangleCount + forest.RectangleCount];
        cover.Rectangles.CopyTo(rectangles);
        forest.Rectangles.CopyTo(rectangles.AsSpan(cover.RectangleCount));
        return new ObstacleField(rectangles, cover.Boundary)
        {
            BaseSight = cover, DenseForestSight = forest
        };
    }

    internal static ObstacleField CreateDenseForestSight(ObstacleRectangle[] blockers, float boundary)
    {
        if (blockers.Length == 0) return null;
        var areas = Array.ConvertAll(blockers, area => area with { AllowInteriorEscape = false });
        return new ObstacleField(areas, boundary, bridges: null, forestOnly: true);
    }

    public ObstacleField(ObstacleRectangle[] rectangles, float? boundary = null, Rect2[] bridges = null)
        : this(rectangles, boundary, bridges, false) { }

    private ObstacleField(ObstacleRectangle[] rectangles, float? boundary, Rect2[] bridges, bool forestOnly)
    {
        if (forestOnly) DenseForestSight = this;
        Bridges = bridges ?? Array.Empty<Rect2>();
        float gridSize = rectangles.Length > 0 ? rectangles[0].GridSize : DeploymentLayout.CellSize;
        Boundary = boundary ?? DeploymentLayout.CellHalfWidth(gridSize) * gridSize;
        this.rectangles = (ObstacleRectangle[])rectangles.Clone();
        lowestWreckTier = float.PositiveInfinity;
        var leaves = new Leaf[rectangles.Length];
        bool hasCustomAirborneHeight = false;
        for (int i = 0; i < leaves.Length; i++)
        {
            var area = rectangles[i];
            HasNaturalSlopes |= area.Source == ObstacleSource.NaturalSlope;
            highestMinimumBlockingTier = Mathf.Max(highestMinimumBlockingTier, area.MinimumBlockingTier);
            if (area.MaximumBlockingTierExclusive > 0f)
                lowestMaximumBlockingTier = Mathf.Min(lowestMaximumBlockingTier, area.MaximumBlockingTierExclusive);
            if (area.WreckTier > 0f) lowestWreckTier = Mathf.Min(lowestWreckTier, area.WreckTier);
            leaves[i] = new Leaf(new Box(area.Min, area.Max), area.AirborneHeightRange, area.AllowInteriorEscape, area.Source);
            hasInteriorEscape |= area.AllowInteriorEscape;
            hasCustomAirborneHeight |= area.AirborneHeightRange.HasValue;
        }
        nodes = new Node[Math.Max(0, leaves.Length * 2 - 1)];
        if (hasCustomAirborneHeight) airborneHeights = new Vector2?[nodes.Length];
        if (leaves.Length > 0) Build(leaves, 0, leaves.Length);
    }

    internal ObstacleField ForTier(float tier) => ForMovementProfile(tier, 90f);

    private ObstacleField ForLegacyTier(float tier)
    {
        if (tier <= lowestWreckTier && tier >= highestMinimumBlockingTier && tier < lowestMaximumBlockingTier) return this;
        tierFields ??= new();
        if (tierFields.TryGetValue(tier, out var cached)) return cached;
        var remaining = Array.FindAll(rectangles, area => tier >= area.MinimumBlockingTier && (area.WreckTier == 0f || area.WreckTier >= tier) &&
            (area.MaximumBlockingTierExclusive == 0f || tier < area.MaximumBlockingTierExclusive));
        return tierFields[tier] = new ObstacleField(remaining, Boundary, Bridges) { captureQueries = captureQueries };
    }

    // Sight-only callers use ForTier, which excludes slope occupancy.
    internal ObstacleField ForUnit(in UnitStats unit) =>
        ForMovementProfile(unit.SizeTier, unit.MaximumSlopeDegrees);

    internal ObstacleField ForMovementProfile(float tier, float angle)
    {
        DeepMovementCapture.Current?.FieldLookup(this, tier, HasNaturalSlopes ? angle : 90f);
        if (!HasNaturalSlopes) return ForLegacyTier(tier);
        movementProfiles ??= new();
        var key = (tier, angle);
        if (movementProfiles.TryGetValue(key, out var cached)) return cached;
        var remaining = Array.FindAll(rectangles, area =>
            area.Source == ObstacleSource.NaturalSlope ? area.SlopeProfileDegrees == angle :
            tier >= area.MinimumBlockingTier && (area.WreckTier == 0f || area.WreckTier >= tier) &&
            (area.MaximumBlockingTierExclusive == 0f || tier < area.MaximumBlockingTierExclusive));
        return movementProfiles[key] = new ObstacleField(remaining, Boundary, Bridges) { captureQueries = captureQueries };
    }

    internal static bool TouchesSweep(ObstacleRectangle area, Vector2 from, Vector2 to, float radius)
    {
        Vector2 delta = to - from;
        var box = new Box(area.Min, area.Max);
        var padding = new Vector2(radius, radius);
        if (!EnterBox(from, delta, box.Min - padding, box.Max + padding, out _)) return false;
        float hit = float.PositiveInfinity;
        TraceRoundedBox(box, from, delta, radius, ref hit);
        return hit <= 1f;
    }

    private int Build(Leaf[] leaves, int start, int count)
    {
        int index = nodeCount++;
        Box bounds = leaves[start].Bounds;
        for (int i = start + 1; i < start + count; i++)
            bounds = new Box(bounds.Min.Min(leaves[i].Bounds.Min), bounds.Max.Max(leaves[i].Bounds.Max));
        if (count == 1)
        {
            nodes[index] = new Node(bounds, -1, -1, leaves[start].AllowInteriorEscape, leaves[start].Source);
            if (airborneHeights != null) airborneHeights[index] = leaves[start].AirborneHeightRange;
        }
        else
        {
            bool splitX = bounds.Max.X - bounds.Min.X >= bounds.Max.Y - bounds.Min.Y;
            Array.Sort(leaves, start, count, ComparerForAxis(splitX));
            int half = count / 2;
            nodes[index] = new Node(bounds, Build(leaves, start, half), Build(leaves, start + half, count - half));
        }
        return index;
    }

    private static System.Collections.Generic.IComparer<Leaf> ComparerForAxis(bool x) =>
        System.Collections.Generic.Comparer<Leaf>.Create((a, b) => x
            ? (a.Bounds.Min.X + a.Bounds.Max.X).CompareTo(b.Bounds.Min.X + b.Bounds.Max.X)
            : (a.Bounds.Min.Y + a.Bounds.Max.Y).CompareTo(b.Bounds.Min.Y + b.Bounds.Max.Y));

    public void ResetCounters()
    {
        LosQueries = LosBlocks = ClippedMoves = 0;
        Array.Clear(samples);
    }
    private static Vector3 DeepPoint(Vector2 point) => new(point.X, 0f, point.Y);

    public static Vector2 Xz(Vector3 point) => new(point.X, point.Z);

    public bool IntersectsCircle(Vector2 point, float radius)
    {
        long start = BeginSample(Query.Circle);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Circle, 0, DeepPoint(point), default, radius, default);
        bool hit = nodeCount > 0 && IntersectsCircle(0, point, radius * radius, sample);
        if (sample != null) deep.EndQuery(hit);
        EndSample(Query.Circle, start);
        return hit;
    }

    // Overlay sampling shares the exact query without adding profiler samples.
    internal bool IntersectsCircleUnprofiled(Vector2 point, float radius) =>
        nodeCount > 0 && IntersectsCircle(0, point, radius * radius);

    private bool IntersectsCircle(int index, Vector2 point, float radiusSquared, DeepMovementCapture.Traversal sample = null)
    {
        ref readonly Node node = ref nodes[index];
        Vector2 closest = point.Max(node.Bounds.Min).Min(node.Bounds.Max);
        bool leaf = node.Left < 0;
        sample?.Visit(leaf);
        bool hit = !(point.DistanceSquaredTo(closest) > radiusSquared);
        if (leaf) sample?.Test(node.Source, hit);
        if (!hit)
        {
            if (sample != null) sample.Rejections++;
            return false;
        }
        if (leaf) return true;
        if (IntersectsCircle(node.Left, point, radiusSquared, sample))
        {
            if (sample != null) sample.Early++;
            return true;
        }
        return IntersectsCircle(node.Right, point, radiusSquared, sample);
    }

    public bool BlocksSight(Vector3 from, Vector3 to)
    {
        LosQueries++;
        long start = BeginSample(Query.Sight);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Sight, 0, DeepPoint(Xz(from)), DeepPoint(Xz(to)), 0f, default);
        bool blocked = Trace(Xz(from), Xz(to), 0f, true, out _, sample: sample);
        if (sample != null) deep.EndQuery(blocked);
        EndSample(Query.Sight, start);
        if (blocked)
        {
            LosBlocks++;
            if (captureQueries is { Active: true } capture) capture.LosBlocked++;
        }
        return blocked;
    }

    // =========================================================
    // A static weapon's own obstacle is ignored; every other rectangle still blocks sight.
    public bool BlocksSightExcept(Vector3 from, Vector3 to, ObstacleRectangle own)
    {
        LosQueries++;
        long start = BeginSample(Query.Sight);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Sight, 1, DeepPoint(Xz(from)), DeepPoint(Xz(to - from)), 0f,
            new Vector4(own.Min.X, own.Min.Y, own.Max.X, own.Max.Y));
        bool blocked = nodeCount > 0 && BlocksSightExcept(0, Xz(from), Xz(to - from), new Box(own.Min, own.Max), sample);
        if (sample != null) deep.EndQuery(blocked);
        EndSample(Query.Sight, start);
        if (blocked)
        {
            LosBlocks++;
            if (captureQueries is { Active: true } capture) capture.LosBlocked++;
        }
        return blocked;
    }

    private bool BlocksSightExcept(int index, Vector2 from, Vector2 delta, Box own, DeepMovementCapture.Traversal sample)
    {
        ref readonly Node node = ref nodes[index];
        bool leaf = node.Left < 0;
        sample?.Visit(leaf);
        if (!EnterBox(from, delta, node.Bounds.Min, node.Bounds.Max, out _))
        {
            if (sample != null) sample.Rejections++;
            return false;
        }
        if (leaf)
        {
            bool hit = node.Bounds != own;
            sample?.Test(node.Source, hit);
            return hit;
        }
        if (BlocksSightExcept(node.Left, from, delta, own, sample))
        {
            if (sample != null) sample.Early++;
            return true;
        }
        return BlocksSightExcept(node.Right, from, delta, own, sample);
    }

    internal float FirstSightHitExcept(Vector3 from, Vector3 segment, ObstacleRectangle own)
    {
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Sight, 2, DeepPoint(Xz(from)), DeepPoint(Xz(segment)), 0f,
            new Vector4(own.Min.X, own.Min.Y, own.Max.X, own.Max.Y));
        float nearest = 1f;
        if (nodeCount > 0) FindSightHit(0, Xz(from), Xz(segment), new Box(own.Min, own.Max), ref nearest, sample);
        if (sample != null) deep.EndQuery(nearest < 1f);
        return nearest;
    }

    private void FindSightHit(int index, Vector2 from, Vector2 delta, Box own, ref float nearest, DeepMovementCapture.Traversal sample)
    {
        ref readonly Node node = ref nodes[index];
        sample?.Visit(node.Left < 0);
        if (!EnterBox(from, delta, node.Bounds.Min, node.Bounds.Max, out float entry) || entry >= nearest)
        {
            if (sample != null) sample.Rejections++;
            return;
        }
        if (node.Left < 0)
        {
            bool hit = node.Bounds != own;
            sample?.Test(node.Source, hit);
            if (hit) nearest = entry;
            return;
        }
        FindSightHit(node.Left, from, delta, own, ref nearest, sample);
        FindSightHit(node.Right, from, delta, own, ref nearest, sample);
    }

    public Vector2 ClipMove(Vector2 from, Vector2 to, float radius) =>
        ClipMove(from, to, radius, null, 0);

    internal Vector2 ClipMove(Vector2 from, Vector2 to, float radius, MovementExperiments experiments, byte type,
        MovementExperiments.Consumer consumer = MovementExperiments.Consumer.Voluntary)
    {
        long start = BeginSample(Query.Clip);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Clip, 0, DeepPoint(from), DeepPoint(to), radius, default);
        Vector2 result;
        if (experiments != null && experiments.Certify(this, type, from, to, radius, consumer, out bool verify))
        {
            result = verify ? ClipMoveCore(from, to, radius, sample) : to;
            if (verify) experiments.Compare(result, to, consumer);
        }
        else result = ClipMoveCore(from, to, radius, sample);
        if (sample != null) deep.EndQuery(result != to);
        EndSample(Query.Clip, start);
        return result;
    }

    private Vector2 ClipMoveCore(Vector2 from, Vector2 to, float radius, DeepMovementCapture.Traversal sample)
    {
        if (from == to) return to;
        float edge = Boundary - radius;
        Vector2 delta = to - from;
        float limit = Mathf.Min(BoundaryFraction(from.X, to.X, delta.X, edge),
            BoundaryFraction(from.Y, to.Y, delta.Y, edge));
        bool hitWall = Trace(from, to, radius, false, out float hit, sample: sample) && hit <= limit;
        if (sample != null && limit < 1f && !hitWall) sample.Boundary++;
        if (!hitWall && limit >= 1f) return to;
        if (hitWall && hit == 0f && limit >= 1f && CanExitClearanceCore(from, to, radius, sample)) return to;

        ClippedMoves++;
        if (captureQueries is { Active: true } capture) capture.MovesClipped++;
        float fraction = Mathf.Max(0f, Mathf.Min(hit, limit) - 0.002f / delta.Length());
        return from + delta * fraction;
    }

    private static float BoundaryFraction(float start, float end, float delta, float edge)
    {
        if (end > edge && delta > 0f) return (edge - start) / delta;
        if (end < -edge && delta < 0f) return (-edge - start) / delta;
        return 1f;
    }

    public bool FirstHit(Vector2 from, Vector2 to, float radius, out float fraction)
    {
        long start = BeginSample(Query.Sweep);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Sweep, 0, DeepPoint(from), DeepPoint(to), radius, default);
        bool hit = Trace(from, to, radius, false, out fraction, sample: sample);
        if (sample != null) deep.EndQuery(hit);
        EndSample(Query.Sweep, start);
        return hit;
    }

    // =========================================================
    // Reuse the XZ tree while clipping the sweep to the walls' shared vertical span.
    public float AirborneHit(Vector3 from, Vector3 delta, float wallHeight)
    {
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Sweep, 1, from, delta, wallHeight, default);
        float enter = 0f, exit = 1f, first = float.PositiveInfinity;
        if (nodeCount > 0 && (airborneHeights != null || Axis(from.Y, delta.Y, 0f, wallHeight, ref enter, ref exit)))
            SearchAirborne(0, from, delta, wallHeight, enter, exit, ref first, sample);
        if (sample != null) deep.EndQuery(first <= 1f);
        return first;
    }

    private void SearchAirborne(int index, Vector3 from, Vector3 delta, float wallHeight, float enter, float exit, ref float first, DeepMovementCapture.Traversal sample)
    {
        ref readonly Node node = ref nodes[index];
        Box box = node.Bounds;
        sample?.Visit(node.Left < 0);
        if (!Axis(from.X, delta.X, box.Min.X, box.Max.X, ref enter, ref exit) || enter >= first ||
            !Axis(from.Z, delta.Z, box.Min.Y, box.Max.Y, ref enter, ref exit) || enter >= first)
        {
            if (sample != null) sample.Rejections++;
            return;
        }
        if (node.Left < 0)
        {
            if (airborneHeights == null)
            {
                sample?.Test(node.Source, true);
                first = enter;
                return;
            }
            Vector2 height = airborneHeights[index] ?? new Vector2(0f, wallHeight);
            bool hit = Axis(from.Y, delta.Y, height.X, height.Y, ref enter, ref exit);
            sample?.Test(node.Source, hit);
            if (hit && enter < first) first = enter;
            return;
        }
        SearchAirborne(node.Left, from, delta, wallHeight, enter, exit, ref first, sample);
        SearchAirborne(node.Right, from, delta, wallHeight, enter, exit, ref first, sample);
    }

    public bool BlocksCorridor(Vector2 from, Vector2 to, float radius)
    {
        long start = BeginSample(Query.Corridor);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Corridor, 0, DeepPoint(from), DeepPoint(to), radius, default);
        bool hit = Trace(from, to, radius, true, out _, sample: sample);
        if (sample != null) deep.EndQuery(hit);
        EndSample(Query.Corridor, start);
        return hit;
    }

    // A hit against an inset wall proves that small endpoint shifts still cross that wall.
    public bool CrossesWallInterior(Vector2 from, Vector2 to, float inset)
    {
        long start = BeginSample(Query.Corridor);
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Corridor, 1, DeepPoint(from), DeepPoint(to), inset, default);
        var margin = new Vector2(inset, inset);
        bool blocked = nodeCount > 0 && CrossesWallInterior(0, from, to - from, margin, sample);
        if (sample != null) deep.EndQuery(blocked);
        EndSample(Query.Corridor, start);
        return blocked;
    }

    private bool CrossesWallInterior(int index, Vector2 from, Vector2 delta, Vector2 margin, DeepMovementCapture.Traversal sample)
    {
        ref readonly Node node = ref nodes[index];
        Vector2 min = node.Bounds.Min + margin, max = node.Bounds.Max - margin;
        bool leaf = node.Left < 0;
        sample?.Visit(leaf);
        if (min.X > max.X || min.Y > max.Y)
        {
            if (sample != null) { sample.Rejections++; sample.SkippedBounds++; }
            return false;
        }
        if (!EnterBox(from, delta, min, max, out _))
        {
            if (sample != null) sample.Rejections++;
            return false;
        }
        if (leaf)
        {
            sample?.Test(node.Source, true);
            return true;
        }
        if (CrossesWallInterior(node.Left, from, delta, margin, sample))
        {
            if (sample != null) sample.Early++;
            return true;
        }
        return CrossesWallInterior(node.Right, from, delta, margin, sample);
    }

    // Rectangle expansion and closest-point distance round differently in float XZ.
    private const float ClearanceContactSkin = 0.0001f;

    internal bool HasClearanceContact(Vector2 point, float radius) =>
        IntersectsCircle(point, radius + ClearanceContactSkin);

    internal bool TryFindClearanceExit(Vector2 from, float radius, out Vector2 exit)
    {
        exit = from;
        for (int ring = 0; ring < 2; ring++)
        for (int direction = 0; direction < 8; direction++)
        {
            float step = ring == 0 ? 0.05f : radius + 0.05f;
            Vector2 to = from + Vector2.FromAngle(direction * (Mathf.Tau / 8f)) * step;
            if (HasClearanceContact(to, radius) || !CanExitClearance(from, to, radius)) continue;
            exit = to;
            return true;
        }
        if (!hasInteriorEscape) return false;
        // Newly settled wrecks can enclose a survivor's center. Probe beyond
        // their nearest face when the normal short clearance probes fail.
        foreach (var area in rectangles)
        {
            if (!area.AllowInteriorEscape || !new Rect2(area.Min, area.Max - area.Min).HasPoint(from)) continue;
            Vector2 direction = NearestFace(from, new Box(area.Min, area.Max), out float depth);
            Vector2 to = from + direction * (depth + radius + ClearanceContactSkin + 0.05f);
            if (HasClearanceContact(to, radius) || !CanExitClearance(from, to, radius)) continue;
            exit = to;
            return true;
        }
        return false;
    }

    private static Vector2 NearestFace(Vector2 point, Box box, out float depth)
    {
        float left = point.X - box.Min.X, right = box.Max.X - point.X;
        float near = point.Y - box.Min.Y, far = box.Max.Y - point.Y;
        float x = Mathf.Min(left, right), z = Mathf.Min(near, far);
        depth = Mathf.Min(x, z);
        return x <= z ? (left <= right ? Vector2.Left : Vector2.Right) :
            (near <= far ? Vector2.Up : Vector2.Down);
    }

    internal bool CanExitClearance(Vector2 from, Vector2 to, float radius)
    {
        var deep = DeepMovementCapture.Current;
        var sample = deep?.BeginQuery(this, Query.Corridor, 2, DeepPoint(from), DeepPoint(to), radius, default);
        bool clear = CanExitClearanceCore(from, to, radius, sample);
        if (sample != null) deep.EndQuery(!clear);
        return clear;
    }

    private bool CanExitClearanceCore(Vector2 from, Vector2 to, float radius, DeepMovementCapture.Traversal sample)
    {
        if (sample != null) sample.Escape++;
        float edge = Boundary - radius;
        return Mathf.Abs(to.X) <= edge && Mathf.Abs(to.Y) <= edge &&
            !Trace(from, to, radius, true, out _, allowExit: true, sample: sample);
    }

    private bool Trace(Vector2 from, Vector2 to, float radius, bool anyHit, out float fraction, bool allowExit = false, DeepMovementCapture.Traversal sample = null)
    {
        fraction = float.PositiveInfinity;
        if (nodeCount > 0) Search(0, from, to - from, radius, anyHit, ref fraction, allowExit, sample);
        return fraction <= 1f;
    }

    private void Search(int index, Vector2 from, Vector2 delta, float radius, bool anyHit, ref float first, bool allowExit, DeepMovementCapture.Traversal sample)
    {
        ref readonly Node node = ref nodes[index];
        Box box = node.Bounds;
        var padding = new Vector2(radius, radius);
        sample?.Visit(node.Left < 0);
        if (!EnterBox(from, delta, box.Min - padding, box.Max + padding, out float entry) || entry >= first)
        {
            if (sample != null) sample.Rejections++;
            return;
        }
        if (node.Left >= 0)
        {
            Search(node.Left, from, delta, radius, anyHit, ref first, allowExit, sample);
            if (!anyHit || first > 1f)
                Search(node.Right, from, delta, radius, anyHit, ref first, allowExit, sample);
            else if (sample != null) sample.Early++;
            return;
        }
        if (radius == 0f)
        {
            sample?.Test(node.Source, true);
            first = entry;
            return;
        }

        if (allowExit)
        {
            Vector2 away = from - from.Max(box.Min).Min(box.Max);
            float distanceSquared = away.LengthSquared();
            if (entry == 0f && distanceSquared == 0f && node.AllowInteriorEscape &&
                NearestFace(from, box, out _).Dot(delta) > 0f) return;
            // Ignore only the initial clearance overlap while moving away from its solid.
            float contactRadius = radius + ClearanceContactSkin;
            if (entry == 0f && distanceSquared > 0f && distanceSquared <= contactRadius * contactRadius &&
                away.Dot(delta) > 0f) return;
        }

        if (sample == null)
            TraceRoundedBox(box, from, delta, radius, ref first);
        else
        {
            float leafHit = float.PositiveInfinity;
            TraceRoundedBox(box, from, delta, radius, ref leafHit);
            sample.Test(node.Source, leafHit <= 1f);
            if (leafHit <= 1f) first = Mathf.Min(first, leafHit);
        }
    }

    private static void TraceRoundedBox(Box box, Vector2 from, Vector2 delta, float radius, ref float first)
    {
        // Two rectangular strips and four circles form the exact rounded Minkowski expansion.
        var xPad = new Vector2(radius, 0f);
        var zPad = new Vector2(0f, radius);
        if (EnterBox(from, delta, box.Min - xPad, box.Max + xPad, out float entry)) first = Mathf.Min(first, entry);
        if (EnterBox(from, delta, box.Min - zPad, box.Max + zPad, out entry)) first = Mathf.Min(first, entry);
        float lengthSquared = delta.LengthSquared();
        TestCorner(box.Min, from, delta, lengthSquared, radius, ref first);
        TestCorner(box.Max, from, delta, lengthSquared, radius, ref first);
        TestCorner(new Vector2(box.Min.X, box.Max.Y), from, delta, lengthSquared, radius, ref first);
        TestCorner(new Vector2(box.Max.X, box.Min.Y), from, delta, lengthSquared, radius, ref first);
    }

    private static void TestCorner(Vector2 center, Vector2 from, Vector2 delta, float lengthSquared, float radius, ref float first)
    {
        Vector2 offset = center - from;
        float outside = offset.LengthSquared() - radius * radius;
        if (outside <= 0f) { first = 0f; return; }
        float projection = offset.Dot(delta);
        float discriminant = projection * projection - lengthSquared * outside;
        if (projection <= 0f || lengthSquared == 0f || discriminant < 0f) return;
        float entry = outside / (projection + Mathf.Sqrt(discriminant));
        if (entry <= 1f) first = Mathf.Min(first, entry);
    }

    private static bool EnterBox(Vector2 from, Vector2 delta, Vector2 min, Vector2 max, out float entry)
    {
        entry = 0f;
        float exit = 1f;
        return Axis(from.X, delta.X, min.X, max.X, ref entry, ref exit) &&
            Axis(from.Y, delta.Y, min.Y, max.Y, ref entry, ref exit);
    }

    private static bool Axis(float from, float delta, float min, float max, ref float enter, ref float exit)
    {
        if (delta == 0f) return from >= min && from <= max;
        float a = (min - from) / delta, b = (max - from) / delta;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        exit = Mathf.Min(exit, Mathf.Max(a, b));
        return enter <= exit;
    }
}
