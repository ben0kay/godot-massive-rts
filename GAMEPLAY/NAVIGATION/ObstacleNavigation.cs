// Shares static corner graphs and budgeted sector routes across soldiers.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal enum RouteOutcome : byte
{
    Direct, Following, ClearanceExit, Pending, QueueFull,
    Cooldown, Inconclusive, ExactGoalBlocked, SearchFailed, PartialFollowing, PartialHolding, TerrainDisconnected
}

internal readonly record struct RouteSteeringStatus(RouteOutcome Outcome, bool InRetryCooldown = false,
    bool SuppressedUntilContextChanges = false);

public sealed partial class ObstacleNavigation
{
    private const int MaxRouteCandidates = 256;
    private const int MaxCandidateRectangles = 2048;
    private const int DetailedTerrainThreshold = 32;
    private const int SharedEntryChecks = 6;
    private const int SharedProbeInterval = 8;
    private const int UnusedRequestUpdates = 120;
    private const int MaxOrdinarySlots = 8;
    private const int RefinementRetryFrames = 120;
    private const float CornerClearance = 0.35f;
    private const int MaxDynamicForestRouteRectangles = 128;
    private const float ArrivalDistance = 0.004f;
    private const int RetryFrames = 30;
    private const float CorridorMargin = 0.5f;
    private const float ProofInset = CorridorMargin + 0.005f;
    private const int MaxCruiseTicks = 30;

    private struct ApproachMemo
    {
        public Vector2 Start, Goal;
        // Positive PROD2 entries use the scalar for residual margin. The
        // nonzero type token binds the proof to this router's field and radius.
        public float StopOrMargin;
        public float HorizonMargin, HorizonInverseLengthSquared;
        public int HorizonProbeAfter;
        public byte HorizonType, HorizonNoProgress, HorizonProbeLevel;
        // Zero expiry means the memo has no active cruise. The anchors remain
        // owned by the original corridor proof.
        public int CruiseExpiry, CruiseVisit, CruiseTarget;
        public int ScheduledAt;
        public Vector2 CruiseDestination, CruisePrevious;
        public bool CruiseWaypoint;
        public bool Valid, Clear, HasMargin;
        public byte CertificateType;
    }
    private readonly record struct RouteKey(Vector2I From, Vector2I To, byte Type, int Detail, int Soldier, bool FiringPoint = false);
    private readonly record struct Request(RouteKey Key, Vector2 Start, Vector2 Goal, float Stop, int Frame, bool FineGrid,
        TerrainConnectivity.Admission ConnectivityAdmission);
    private readonly record struct GraphResult(Vector2[] Points, bool GoalBlocked,
        bool HasReachableCorner, bool EndsAtAttackPoint, int ValidAttackPoints);
    private readonly record struct RefinementWork(Request Request, GraphResult Initial);
    private readonly record struct PendingRequest(int Frame, int LastDemand, bool Deferred);
    private readonly record struct SharedSource(Vector2I Sector, byte Type, bool FiringPoint);
    private sealed record Route(Vector2[] Points, Vector2 Start, Vector2 Goal, float Stop, int Frame,
        bool EndsAtAttackPoint, bool Inconclusive, bool GoalBlocked, int WaitUpdates)
    {
        public Vector2[] PartialPoints { get; init; }

        // Nearby followers often ask the same route about the same target.
        public ObstacleField FinishField;
        public Vector2 FinishGoal;
        public float FinishRadius, FinishStop;
        public bool FinishClear;
    }
    private struct Follower
    {
        public Route Route;
        public int Next;
        public Vector2I GoalSector;
        public Vector2 VerifiedStart;
        public bool WaypointVerified, WaypointHasMargin, FiringPoint, PartialArrived;
        public Vector2? ClearanceExit;
    }

    private readonly ObstacleField[] fields;
    private readonly ObstacleField sourceField;
    private readonly Graph[] graphs;
    private readonly RuntimeUnitCatalog catalog;
    internal EngagementPlanner PartialEngagement { private get; set; }
    private readonly Follower[] followers;
    private readonly ApproachMemo[] approachMemos;
    private readonly int[] lastSharedProbe;
    private readonly Dictionary<SharedSource, RouteKey> sharedRoutes = new();
    private int sharedRouteHits, expiredRequests, finishReuses;
    public bool ReuseSharedRoutes { get; }
    public bool ReuseCorridors { get; set; } = true;
    public bool ReuseWaypoints { get; set; }
    public int WaypointReuses { get; private set; }
    public int CorridorReuses { get; private set; }
    private readonly Dictionary<RouteKey, Route> routes = new();
    private readonly Queue<RouteKey> cacheOrder = new();
    private readonly Queue<Request> requests = new();
    private readonly Dictionary<RouteKey, PendingRequest> pending = new();
    private readonly Queue<RefinementWork> deferredRefinements;
    private RefinementWork activeRefinement;
    private bool preferRefinement;
    private readonly float sectorSize;
    private readonly int capacity, budget;
    private readonly bool boundedTerrain;
    private RouteRefinement refinement;
    private int frame;
    private int observedUnit = -1, observedFrame = -1;
    private string observedDecision;
    private Vector2 observedStart, observedGoal;
    private int cacheRejectedDetail;
    private readonly long[] engagementOutcomes, uniqueEngagementOutcomes;
    private readonly ushort[] observedOutcomeMask;
    private int engagementFrame = -1;
    private float engagementDistance, engagementReach, engagementStop;
    private bool engagementInRange, engagementCoverBlocked, engagementTerrainBlocked, engagementForest, engagementWeaponBlocked;
    internal bool EngagementDiagnostics => engagementOutcomes != null;

    internal bool IsObservingEngagement(int id) => EngagementDiagnostics && observedUnit == id;

    internal void ObserveEngagement(int id, float distance, float reach, float stop,
        bool inRange, bool coverBlocked, bool terrainBlocked, bool insideForest, bool weaponBlocked)
    {
        if (!EngagementDiagnostics || observedUnit != id) return;
        engagementFrame = frame;
        engagementDistance = distance;
        engagementReach = reach;
        engagementStop = stop;
        engagementInRange = inRange;
        engagementCoverBlocked = coverBlocked;
        engagementTerrainBlocked = terrainBlocked;
        engagementForest = insideForest;
        engagementWeaponBlocked = weaponBlocked;
    }

    internal string DescribeObservedEngagement()
    {
        if (!EngagementDiagnostics || engagementFrame < 0 || frame - engagementFrame > 2) return "";
        string state = engagementForest ? "Inside dense forest" : engagementCoverBlocked ? "Cover blocks shot" :
            engagementTerrainBlocked ? "Terrain blocks shot" : engagementWeaponBlocked ? "Weapon check failed" : engagementInRange ? "Clear in range" : "Out of range";
        return $"\nEngagement · {state} · distance {engagementDistance:F2} / reach {engagementReach:F2} · legacy stop {engagementStop:F2}";
    }
    private int lastWaitUpdates;
    private int queueAdmissions, queueDuplicates, refinementPops;
    private int graphBuilds;
    private double graphBuildMs;
    internal bool CaptureRouting { get; set; }
    private RefinementCapture refinementCapture;
    private NodeClearanceMemo nodeClearanceMemo;
    internal bool ReuseRefinementNodeClearance { private get; init; }
    private int refinementCaptureRouter;

    internal void SetRefinementCapture(RefinementCapture capture)
    {
        refinementCapture = capture;
        if (capture != null && ReuseRefinementNodeClearance)
            capture.SetNodeMemoSize(NodeClearanceMemo.Capacity, NodeClearanceMemo.EstimatedBytes);
        refinementCaptureRouter = capture?.NextRouter() ?? 0;
        if (refinement == null) return;
        var request = activeRefinement.Request;
        var stats = capture == null ? null : RefinementProfile(request);
        if (refinement.SetCapture(capture, stats, refinementCaptureRouter, RefinementFieldSlot(request)) && stats != null)
            stats.Resumed++;
    }

    private int RefinementFieldSlot(Request request) => Array.IndexOf(fields, fields[request.Key.Type]);

    private RefinementCapture.Totals RefinementProfile(Request request)
    {
        ref readonly var type = ref catalog[request.Key.Type];
        return refinementCapture.For(new(type.Id, type.Footprint, type.SizeTier, type.MaximumSlopeDegrees,
            request.Key.Detail, request.Key.FiringPoint, request.FineGrid));
    }
    internal int CaptureLongestCompletedWait { get; set; }
    internal int CaptureSharedHits => sharedRouteHits;
    internal int CaptureFinishReuses => finishReuses;
    internal int CaptureRefinementPops => refinementPops;
    internal int CaptureGraphBuilds => graphBuilds;
    internal double CaptureGraphBuildMs => graphBuildMs;
    internal long CaptureRefinementTicks { get; private set; }
    internal long CaptureOrdinaryTicks { get; private set; }
    private int lastGraphType = -1;

    internal int OldestPendingUpdates
    {
        get
        {
            int oldest = requests.TryPeek(out var head) ? head.Frame : frame;
            if (deferredRefinements?.TryPeek(out var deferred) == true)
                oldest = Math.Min(oldest, deferred.Request.Frame);
            if (refinement != null) oldest = Math.Min(oldest, activeRefinement.Request.Frame);
            return frame - oldest;
        }
    }

    internal string DescribeQueue()
    {
        int active = refinement == null ? 0 : 1;
        Graph graph = lastGraphType >= 0 ? graphs[lastGraphType] : null;
        string lastGraph = graph == null ? "—" :
            $"{catalog[lastGraphType].Id} · {graph.BuildMs:F3} ms · {graph.CandidateCount} candidates · PortalOnly {graph.PortalOnly}";
        int deferred = deferredRefinements?.Count ?? 0;
        string engagement = !EngagementDiagnostics ? "" : "\nSteering outcomes · " +
            string.Join(" · ", Array.ConvertAll(Enum.GetValues<RouteOutcome>(),
                outcome => $"{outcome} {engagementOutcomes[(int)outcome]:N0} calls / {uniqueEngagementOutcomes[(int)outcome]:N0} units"));
        return $"Queue {QueueDepth:N0}/{capacity:N0} · ordinary {QueueDepth - active - deferred:N0} · deferred {deferred:N0} · active {active} · oldest {OldestPendingUpdates:N0} updates\n" +
            $"Admissions / duplicates / overflow {queueAdmissions:N0} / {queueDuplicates:N0} / {QueueFullWaits:N0}\n" +
            $"Shared route hits / expired requests {sharedRouteHits:N0} / {expiredRequests:N0}\n" +
            $"Repeated route-end checks reused {finishReuses:N0}\n" +
            $"Completed wait last / max {lastWaitUpdates:N0} / {MaxWaitFrames:N0} updates\n" +
            $"Live graphs {graphBuilds:N0} · {graphBuildMs:F3} ms total · last {lastGraph}\n" +
            $"Refinement starts / solved / inconclusive {RefinementsStarted:N0} / {RefinementsResolved:N0} / {RefinementsLimited:N0} · pops {refinementPops:N0}{engagement}";
    }

    internal string DescribeObservedRoute()
    {
        string state = ObservedRouteState;
        if (observedFrame < 0 || frame - observedFrame > 2) return state;
        string detail = observedRequest is RouteKey key
            ? $" · {DetailName(key.Detail)}" : "";
        if (observedRequest is RouteKey request)
        {
            if (pending.TryGetValue(request, out var admitted))
                detail += $" · age {frame - admitted.Frame:N0} updates";
            else if (routes.TryGetValue(request, out var result))
                detail += $" · completed wait {result.WaitUpdates:N0} updates";
        }
        if (cacheRejectedDetail >= 0) detail += $" · unusable {DetailName(cacheRejectedDetail)} cache";
        return $"{state}{detail}\nRoute start {observedStart:F1} · goal {observedGoal:F1}";
    }

    private static string DetailName(int detail) => detail switch
    {
        0 => "sector", 1 => "fine sector", 2 => "individual", _ => "structure"
    };
    private RouteKey? observedRequest;

    internal void ObserveUnit(int id)
    {
        if (observedUnit == id) return;
        observedUnit = id;
        observedFrame = engagementFrame = -1;
        observedRequest = null;
        observedDecision = null;
    }

    internal string ObservedRouteState
    {
        get
        {
            if (observedFrame < 0 || frame - observedFrame > 2) return "No recent steering · check order, target or combat hold";
            if (observedRequest is RouteKey key)
            {
                if (refinement != null && activeRefinement.Request.Key == key)
                    return "Refining route";
                if (pending.TryGetValue(key, out var queued))
                    return queued.Deferred ? "Waiting for refinement" : "Waiting for route";
                if (observedDecision == "Waiting for route" && routes.TryGetValue(key, out var result))
                    return result.Inconclusive ? "Refinement inconclusive" :
                        result.GoalBlocked ? "Exact goal blocked for footprint" :
                        result.Points == null ? "Route search failed" : "Route ready · awaiting steering";
            }
            return observedDecision;
        }
    }
    public int RefinementsStarted { get; private set; }
    public int RefinementsResolved { get; private set; }
    public int RefinementsLimited { get; private set; }
    public int QueueDepth => pending.Count;
    internal int QueueCapacity => capacity;
    public int CacheHits { get; private set; }
    public int CacheMisses { get; private set; }
    public int FailedRoutes { get; private set; }
    public int RoutesBuilt { get; private set; }
    public int MaxWaitFrames { get; private set; }
    public int RouteWaits { get; private set; }
    public int CachedRouteStalls { get; private set; }
    public int QueueFullWaits { get; private set; }
    public string LastIndividualFailure { get; private set; } = "";

    public ObstacleNavigation(ObstacleField field, RuntimeUnitCatalog catalog, int soldiers,
        float sectorSize, int capacity, int budget, bool deferGraphs = false, bool boundedTerrain = false,
        bool independentRouteScheduling = false, bool reuseSharedRoutes = true, bool engagementDiagnostics = false)
    {
        this.catalog = catalog;
        sourceField = field;
        if (engagementDiagnostics)
        {
            engagementOutcomes = new long[Enum.GetValues<RouteOutcome>().Length];
            uniqueEngagementOutcomes = new long[engagementOutcomes.Length];
            observedOutcomeMask = new ushort[soldiers];
        }
        ReuseSharedRoutes = reuseSharedRoutes;
        if (ReuseSharedRoutes)
        {
            lastSharedProbe = new int[soldiers];
            Array.Fill(lastSharedProbe, -1);
        }
        this.boundedTerrain = boundedTerrain || field.HasNaturalSlopes;
        if (this.boundedTerrain && independentRouteScheduling) deferredRefinements = new();
        fields = new ObstacleField[catalog.Count];
        this.sectorSize = sectorSize;
        this.capacity = capacity;
        this.budget = budget;
        graphs = new Graph[catalog.Count];
        for (int i = 0; i < graphs.Length; i++)
        {
            fields[i] = field.ForUnit(catalog[i]);
            if (!deferGraphs && !this.boundedTerrain) BuildGraph((byte)i);
        }
        followers = new Follower[soldiers];
        approachMemos = new ApproachMemo[soldiers];
    }

    // LOAD0 preserves legacy eager graph coverage while allowing the startup
    // owner to present progress between graphs. Bounded mode remains lazy.
    internal ObstacleField PreparedMovementField(int type) => fields[type];

    internal int StartupGraphCount => boundedTerrain ? 0 : graphs.Length;

    internal void PrepareStartupGraph(int type)
    {
        if (boundedTerrain || (uint)type >= (uint)graphs.Length) return;
        graphs[type] ??= new Graph(fields[type], catalog[type].Footprint, false);
    }

    internal readonly record struct StartupProfile(int FieldId, int Rectangles, int Nodes,
        double? GraphMs, int Candidates, long PairChecks, long MatrixBytes);

    internal StartupProfile[] ReadStartupProfiles()
    {
        var identities = new Dictionary<ObstacleField, int>();
        var result = new StartupProfile[fields.Length];
        for (int type = 0; type < fields.Length; type++)
        {
            var field = fields[type];
            if (!identities.TryGetValue(field, out int id))
            {
                id = identities.Count + 1;
                identities.Add(field, id);
            }
            var graph = graphs[type];
            int count = graph?.CandidateCount ?? 0;
            result[type] = new StartupProfile(id, field.RectangleCount, field.BvhNodeCount,
                graph?.BuildMs, count, (long)count * (count - 1) / 2, (long)count * count * sizeof(float));
        }
        return result;
    }

    public void ResetCounters()
    {
        CacheHits = CacheMisses = FailedRoutes = RoutesBuilt = MaxWaitFrames = CorridorReuses = WaypointReuses = 0;
        RouteWaits = CachedRouteStalls = QueueFullWaits = 0;
        RefinementsStarted = RefinementsResolved = RefinementsLimited = 0;
        sharedRouteHits = expiredRequests = finishReuses = 0;
        queueAdmissions = queueDuplicates = refinementPops = lastWaitUpdates = graphBuilds = 0;
        graphBuildMs = 0;
        CaptureRefinementTicks = CaptureOrdinaryTicks = 0;
        if (engagementOutcomes != null)
        {
            Array.Clear(engagementOutcomes);
            Array.Clear(uniqueEngagementOutcomes);
            Array.Clear(observedOutcomeMask);
        }
        lastGraphType = -1;
    }

    // =========================================================
    // Build a one-shot snapshot from the current field and existing graph buffers.
    internal static string DescribeTerrain(ObstacleField field, ObstacleNavigation navigation, WorldPaint paint, bool boundedOptIn)
    {
        var report = new System.Text.StringBuilder(boundedOptIn
            ? "Terrain navigation · bounded routing enabled\n" : "Terrain navigation · legacy routing\n");
        if (!string.IsNullOrEmpty(paint?.NavigationPaintReport)) report.AppendLine(paint.NavigationPaintReport);
        report.AppendLine(ReadMovementField(field)?.Format("Live movement field") ?? "No live movement field.");
        if (navigation == null) return report.Append("No live route graph or queue.").ToString();
        report.AppendLine($"Cache hit / miss {navigation.CacheHits:N0} / {navigation.CacheMisses:N0} · completed / failed {navigation.RoutesBuilt:N0} / {navigation.FailedRoutes:N0}");
        report.AppendLine(navigation.DescribeQueue());
        report.AppendLine("Per type: candidates after clearance / unique positions · pair checks · matrix bytes · graph build ms");
        int built = 0;
        for (int i = 0; i < navigation.graphs.Length; i++)
        {
            var graph = navigation.graphs[i];
            if (graph == null) continue;
            built++;
            int count = graph.CandidateCount;
            report.AppendLine($"{navigation.catalog[i].Id}: {count:N0} / {graph.UniqueCandidateCount():N0} · {(long)count * (count - 1) / 2:N0} · {(long)count * count * sizeof(float):N0} · {graph.BuildMs:F3}{(graph.PortalOnly ? " · refinement fallback (candidate budget)" : "")}");
        }
        return report.Append($"Graphs built: {built} / {navigation.graphs.Length}").ToString();
    }

    internal readonly record struct MovementFieldSummary(int Rectangles, int Bridges, int[] SourceCounts)
    {
        internal string Format(string title = "Movement field")
        {
            var report = new System.Text.StringBuilder($"{title}: {Rectangles:N0} rectangles · {Bridges:N0} bridges");
            foreach (var source in Enum.GetValues<ObstacleSource>())
                if (SourceCounts[(int)source] > 0) report.Append($" · {source} {SourceCounts[(int)source]:N0}");
            return report.ToString();
        }
    }

    internal static MovementFieldSummary? ReadMovementField(ObstacleField field)
    {
        if (field == null) return null;
        var counts = new int[Enum.GetValues<ObstacleSource>().Length];
        foreach (var area in field.Rectangles) counts[(int)area.Source]++;
        return new MovementFieldSummary(field.RectangleCount, field.Bridges.Length, counts);
    }

    public void AdvanceFrame() => frame++;

    public void BuildQueuedRoutes()
    {
        frame++;
        if (deferredRefinements == null) BuildLegacyRoutes();
        else BuildIndependentRoutes();
    }

    // =========================================================
    // A cold graph gets its own update. When both lanes have work, each
    // uses at most half of its standalone allowance.
    private void BuildIndependentRoutes()
    {
        bool hasOrdinary = requests.TryPeek(out var head);
        if (hasOrdinary && !IsExpired(head) && graphs[head.Key.Type] == null)
        {
            BuildGraph(head.Key.Type);
            return;
        }

        bool hasRefinement = refinement != null || deferredRefinements.Count > 0;
        int ordinarySlots = Math.Min(budget, MaxOrdinarySlots);
        int refinementPopsPerUpdate = RouteRefinement.PopsPerUpdate;
        if (hasOrdinary && hasRefinement)
        {
            if (ordinarySlots == 1)
            {
                preferRefinement = !preferRefinement;
                if (preferRefinement) ordinarySlots = 0;
                else refinementPopsPerUpdate = 0;
            }
            else
            {
                ordinarySlots /= 2;
                refinementPopsPerUpdate /= 2;
            }
        }

        // Publish this slice before ordinary completions so a ready result is
        // available immediately, with the same completion-order cache eviction.
        if (hasRefinement && refinementPopsPerUpdate > 0)
        {
            var work = refinement == null ? deferredRefinements.Dequeue() : activeRefinement;
            if (DropExpired(work.Request))
            {
                if (refinement?.Profile is { } abandoned) abandoned.Dropped++;
                else if (refinementCapture != null) RefinementProfile(work.Request).Dropped++;
                refinement = null;
                activeRefinement = default;
            }
            else
            {
                if (refinement == null) StartRefinement(work);
                if (StepRefinement(refinementPopsPerUpdate, out var points, out var partial))
                    CompleteRoute(work.Request, work.Initial with { Points = points }, inconclusive: points == null, partialPoints: partial);
            }
        }

        for (int i = 0; i < ordinarySlots && requests.TryPeek(out var request); i++)
        {
            if (DropExpired(request))
            {
                requests.Dequeue();
                continue;
            }
            if (graphs[request.Key.Type] == null) break;
            requests.Dequeue();
            var result = SearchGraph(request);
            if (NeedsRefinement(result))
            {
                deferredRefinements.Enqueue(new RefinementWork(request, result));
                pending[request.Key] = pending[request.Key] with { Deferred = true };
            }
            else CompleteRoute(request, result, inconclusive: false);
        }
    }

    // =========================================================
    // Preserve the original cadence for unbounded fields and the comparison toggle.
    private void BuildLegacyRoutes()
    {
        bool builtGraph = false;
        for (int i = 0; i < budget && requests.TryPeek(out var request); i++)
        {
            if (DropExpired(request))
            {
                requests.Dequeue();
                if (refinement?.Profile is { } abandoned) abandoned.Dropped++;
                refinement = null;
                activeRefinement = default;
                continue;
            }
            byte type = request.Key.Type;
            if (graphs[type] == null)
            {
                if (builtGraph) break;
                BuildGraph(type);
                builtGraph = true;
            }

            var result = refinement == null ? SearchGraph(request) : activeRefinement.Initial;
            if (refinement == null && NeedsRefinement(result))
                StartRefinement(new RefinementWork(request, result));

            Vector2[] partial = null;
            bool usedRefinement = refinement != null;
            if (usedRefinement)
            {
                if (!StepRefinement(RouteRefinement.PopsPerUpdate, out var points, out partial)) break;
                result = result with { Points = points };
            }
            requests.Dequeue();
            CompleteRoute(request, result, inconclusive: usedRefinement && result.Points == null, partialPoints: partial);
            if (usedRefinement) break;
        }
    }

    // Each consumer renews its shared key through normal steering. Expiry is
    // checked only for work already selected by the existing queue budgets.
    private bool IsExpired(Request request) =>
        ReuseSharedRoutes && request.Key.Detail != 3 &&
        frame - pending[request.Key].LastDemand > UnusedRequestUpdates;

    private bool DropExpired(Request request)
    {
        if (!IsExpired(request)) return false;
        pending.Remove(request.Key);
        expiredRequests++;
        return true;
    }

    private void BuildGraph(byte type)
    {
        var graph = graphs[type] = new Graph(fields[type], catalog[type].Footprint, boundedTerrain);
        graphBuilds++;
        graphBuildMs += graph.BuildMs;
        lastGraphType = type;
    }

    private GraphResult SearchGraph(Request request)
    {
        if (!CaptureRouting) return SearchGraphCore(request);
        long started = Stopwatch.GetTimestamp();
        var result = SearchGraphCore(request);
        CaptureOrdinaryTicks += Stopwatch.GetTimestamp() - started;
        return result;
    }

    private GraphResult SearchGraphCore(Request request)
    {
        var field = fields[request.Key.Type];
        var graph = graphs[request.Key.Type];
        // Exact point goals that cannot fit are conclusively blocked for this footprint.
        if (boundedTerrain && request.Stop <= 0f && !Fits(field, request.Goal, graph.Radius))
            return new GraphResult(null, true, false, false, 0);

        var points = graph.FindRoute(field, request.Start, request.Goal, request.Stop, out bool hasReachableCorner,
            out bool endsAtAttackPoint, out int validAttackPoints);
        return new GraphResult(points, false, hasReachableCorner, endsAtAttackPoint, validAttackPoints);
    }

    private bool NeedsRefinement(GraphResult result) =>
        boundedTerrain && !result.GoalBlocked && result.Points == null;

    private void StartRefinement(RefinementWork work)
    {
        using var attribution = DeepMovementCapture.Current?.Attribute(DeepMovementCapture.Caller.Refinement) ?? default;
        activeRefinement = work;
        Connectivity?.ObserveRefinement(work.Request.ConnectivityAdmission);
        byte type = work.Request.Key.Type;
        var stats = refinementCapture == null ? null : RefinementProfile(work.Request);
        if (stats != null)
        {
            int age = frame - work.Request.Frame;
            stats.Started++;
            stats.QueueSum += age;
            stats.QueueMax = Math.Max(stats.QueueMax, age);
            stats.QueueDepthMax = Math.Max(stats.QueueDepthMax, QueueDepth);
        }
        long started = CaptureRouting ? Stopwatch.GetTimestamp() : 0;
        refinement = new RouteRefinement(fields[type], work.Request, graphs[type],
            PartialEngagement != null && work.Request.Key.FiringPoint && work.Request.Stop == 0f,
            refinementCapture, stats, refinementCaptureRouter, stats == null ? 0 : RefinementFieldSlot(work.Request),
            ReuseRefinementNodeClearance ? (nodeClearanceMemo ??= new NodeClearanceMemo()) : null);
        if (started != 0)
        {
            long elapsed = Stopwatch.GetTimestamp() - started;
            CaptureRefinementTicks += elapsed;
            if (stats != null) stats.Ticks += elapsed;
        }
        RefinementsStarted++;
    }

    private bool StepRefinement(int popAllowance, out Vector2[] points, out Vector2[] partial)
    {
        partial = null;
        int before = refinement.Popped;
        long started = CaptureRouting ? Stopwatch.GetTimestamp() : 0;
        using var attribution = DeepMovementCapture.Current?.Attribute(DeepMovementCapture.Caller.Refinement) ?? default;
        bool finished = refinement.Step(popAllowance, out points);
        long elapsed = started == 0 ? 0 : Stopwatch.GetTimestamp() - started;
        if (started != 0) CaptureRefinementTicks += elapsed;
        int pops = refinement.Popped - before;
        refinementPops += pops;
        if (refinement.Profile is { } stats)
        {
            stats.Pops += pops;
            stats.Ticks += elapsed;
            if (finished)
            {
                if (points == null) stats.Inconclusive++;
                else stats.Solved++;
            }
        }
        if (!finished) return false;

        if (points == null && PartialEngagement != null)
            partial = refinement.TryBuildPartial(PartialEngagement);
        refinement = null;
        activeRefinement = default;
        if (points == null) RefinementsLimited++;
        else RefinementsResolved++;
        return true;
    }

    private void CompleteRoute(Request request, GraphResult result, bool inconclusive, Vector2[] partialPoints = null)
    {
        pending.Remove(request.Key);
        if (result.Points == null && request.Key.Soldier >= 0 && request.Key.Detail == 2)
        {
            var field = fields[request.Key.Type];
            float radius = graphs[request.Key.Type].Radius;
            bool overlaps = field.IntersectsCircle(request.Start, radius);
            bool contact = overlaps || field.HasClearanceContact(request.Start, radius);
            bool foundExit = false;
            if (contact && field.TryFindClearanceExit(request.Start, radius, out Vector2 exit))
            {
                followers[request.Key.Soldier].ClearanceExit = exit;
                foundExit = true;
            }
            LastIndividualFailure = $"Unit {request.Key.Soldier} {request.Start} → {request.Goal} · overlap {overlaps} · edge contact {contact} · exit found {foundExit} · reachable corner {result.HasReachableCorner} · valid attack points {result.ValidAttackPoints}";
        }
        if (!routes.ContainsKey(request.Key))
        {
            if (routes.Count == capacity)
            {
                var evicted = cacheOrder.Dequeue();
                if (ReuseSharedRoutes) ForgetSharedRoute(evicted);
                routes.Remove(evicted);
            }
            cacheOrder.Enqueue(request.Key);
        }
        lastWaitUpdates = frame - request.Frame;
        if (CaptureRouting) CaptureLongestCompletedWait = Math.Max(CaptureLongestCompletedWait, lastWaitUpdates);
        routes[request.Key] = new Route(result.Points, request.Start, request.Goal, request.Stop, frame,
            result.EndsAtAttackPoint, inconclusive, result.GoalBlocked, lastWaitUpdates) { PartialPoints = partialPoints };
        if (ReuseSharedRoutes && request.Key.Detail != 3)
        {
            if (result.Points?.Length > 0)
                sharedRoutes[SourceFor(request.Key)] = request.Key;
            else ForgetSharedRoute(request.Key);
        }
        if (result.Points == null && !inconclusive) FailedRoutes++;
        RoutesBuilt++;
        MaxWaitFrames = Math.Max(MaxWaitFrames, lastWaitUpdates);
    }

    // Hold for a verified route when the direct corridor is blocked.
    public Vector2 Steer(int id, byte type, Vector2 start, Vector2 goal, float stop,
        out bool detouring, out bool routeCorner) =>
        Steer(id, type, start, goal, stop, out detouring, out routeCorner, out _);

    internal ObstacleField[] PreparedFields(ObstacleField source) => source == sourceField ? fields : null;

    internal bool HasScheduledGuidance(int id) => approachMemos[id].CruiseExpiry != 0;

    internal void ScheduleGuidance(int id, int target, byte type, Vector2 start, Vector2 goal,
        RouteOutcome outcome, MovementExperiments cruise, long geometryBefore)
    {
        ref ApproachMemo memo = ref approachMemos[id];
        float radius = catalog[type].Footprint + ProofInset;
        var field = fields[type];
        ref Follower follower = ref followers[id];
        bool waypoint = outcome == RouteOutcome.Following;
        if (observedUnit == id) return;
        if (waypoint)
        {
            if (!ReuseWaypoints || !CanScheduleWaypoint(in follower) ||
                !InsideBoundary(field, follower.VerifiedStart, radius) ||
                !InsideBoundary(field, follower.Route.Points[follower.Next], radius) ||
                !CanReuseWaypoint(follower, start, follower.Route.Points[follower.Next])) return;
        }
        else if (outcome == RouteOutcome.Direct && ReuseCorridors && cruise.UseSafeWindow &&
            memo.HorizonMargin > 0f && memo.HorizonType == type &&
            WithinHorizonTube(in memo, start) && WithinHorizonTube(in memo, goal))
        {
            memo.HorizonNoProgress = 0;
        }
        else if (outcome != RouteOutcome.Direct || !ReuseCorridors ||
            memo.CertificateType != 0 || !memo.Valid || !memo.Clear || !memo.HasMargin ||
            !WithinLegacyMargin(in memo, start, goal) ||
            !InsideBoundary(field, memo.Start, radius) || !InsideBoundary(field, memo.Goal, radius)) return;

        memo.CruiseTarget = target;
        memo.CruiseVisit = memo.ScheduledAt = cruise.CruiseTick;
        memo.CruiseExpiry = cruise.CruiseTick + MaxCruiseTicks - (id & 7);
        memo.CruiseWaypoint = waypoint;
        memo.CruiseDestination = goal;
        memo.CruisePrevious = start;
        cruise.RecordCruiseRenewal();
        cruise.Horizon?.Issue(id, waypoint, memo.CruiseExpiry - memo.ScheduledAt,
            waypoint || memo.HorizonMargin == 0f ? CorridorMargin : memo.HorizonMargin,
            geometryBefore < 0 ? -1 : DeepMovementCapture.Current.CorridorGeometry - geometryBefore);
    }

    private static bool CanScheduleWaypoint(in Follower follower) =>
        follower.WaypointVerified && follower.WaypointHasMargin && !follower.FiringPoint &&
        follower.ClearanceExit == null && follower.Route is { Points: { } points, EndsAtAttackPoint: false } &&
        follower.Next < points.Length;

    // A BRAIN1 march owns the tactical expiry while the router owns corner advancement.
    internal bool HasBrainWaypoint(int id) =>
        ReuseWaypoints && CanScheduleWaypoint(in followers[id]) && followers[id].Route.PartialPoints == null;

    internal bool TryBrainWaypoint(int id, byte type, Vector2 start, out Vector2 waypoint)
    {
        waypoint = default;
        ref var follower = ref followers[id];
        if (!HasBrainWaypoint(id)) return false;
        var points = follower.Route.Points;
        int next = follower.Next;
        while (next < points.Length && start.DistanceSquaredTo(points[next]) <= ArrivalDistance * ArrivalDistance)
            next++;
        if (next == points.Length) return false;
        var field = fields[type];
        waypoint = points[next];
        if (next == follower.Next && CanReuseWaypoint(follower, start, waypoint)) return true;

        float radius = catalog[type].Footprint;
        if (field.BlocksCorridor(start, waypoint, radius)) return false;
        if (DeepMovementCapture.Current is { } deep) deep.WaypointsAdvanced += next - follower.Next;
        RememberWaypoint(field, ref follower, next, start, waypoint, radius);
        return true;
    }

    internal bool TryScheduledGuidance(int id, int target, Vector2 start, Vector2 goal,
        MovementExperiments cruise, out Vector2 waypoint, out bool detouring)
    {
        ref ApproachMemo memo = ref approachMemos[id];
        waypoint = goal;
        detouring = memo.CruiseWaypoint;
        int tick = cruise.CruiseTick;
        bool due = tick >= memo.CruiseExpiry;
        bool strong = !detouring && memo.HorizonMargin > 0f;
        bool hit = !due && ReuseCorridors && memo.ScheduledAt >= cruise.CruiseStartTick &&
            memo.CruiseVisit == tick - 1 && memo.CruiseTarget == target && observedUnit != id;
        if (hit && detouring)
        {
            ref Follower follower = ref followers[id];
            hit = ReuseWaypoints && CanScheduleWaypoint(in follower) &&
                goal.DistanceSquaredTo(memo.CruiseDestination) < CorridorMargin * CorridorMargin &&
                follower.GoalSector == Sector(goal, sectorSize);
            if (hit)
            {
                waypoint = follower.Route.Points[follower.Next];
                hit = start.DistanceSquaredTo(waypoint) > ArrivalDistance * ArrivalDistance &&
                    CanReuseWaypoint(follower, start, waypoint);
            }
        }
        else if (hit)
        {
            ref Follower follower = ref followers[id];
            hit = follower.Route == null && follower.ClearanceExit == null &&
                (strong ? cruise.UseSafeWindow && WithinHorizonTube(in memo, start) && WithinHorizonTube(in memo, goal) :
                    WithinLegacyMargin(in memo, start, goal));
        }

        // Include crowd corrections in the observed progress. A blocked or pushed-back
        // soldier re-enters normal routing instead of waiting for its scheduled refresh.
        if (hit)
        {
            bool advancing = (start - memo.CruisePrevious).Dot(waypoint - start) > 0f;
            if (strong)
            {
                memo.HorizonNoProgress = advancing ? (byte)0 : (byte)(memo.HorizonNoProgress + 1);
                hit = memo.HorizonNoProgress < 4;
                if (hit && !advancing && cruise.Horizon != null) cruise.Horizon.RecoveryRetained++;
            }
            else hit = advancing;
        }
        cruise.RecordCruiseAttempt(hit, !hit && !due);
        cruise.RecordScheduled(hit, detouring, hit ? 0 : tick - memo.ScheduledAt, due);
        if (!hit)
        {
            var horizon = cruise.Horizon;
            if (horizon != null)
                horizon.Exit(id, memo.ScheduledAt, tick, detouring,
                    ScheduledExit(id, target, start, goal, tick, cruise.CruiseStartTick));
            memo.CruiseExpiry = 0;
            return false;
        }

        memo.CruiseVisit = tick;
        memo.CruisePrevious = start;
        if (detouring) WaypointReuses++;
        else CorridorReuses++;
        Finish(id, waypoint, new(detouring ? RouteOutcome.Following : RouteOutcome.Direct), out _);
        return true;
    }

    private HorizonCapture.ExitReason ScheduledExit(int id, int target, Vector2 start, Vector2 goal, int tick, int epoch)
    {
        ref readonly var memo = ref approachMemos[id];
        ref readonly var follower = ref followers[id];
        if (tick >= memo.CruiseExpiry) return HorizonCapture.ExitReason.Scheduled;
        if (!ReuseCorridors || memo.CruiseWaypoint && !ReuseWaypoints) return HorizonCapture.ExitReason.FieldOrProfile;
        if (memo.ScheduledAt < epoch) return HorizonCapture.ExitReason.Intent;
        if (memo.CruiseVisit != tick - 1) return HorizonCapture.ExitReason.MissedVisit;
        if (memo.CruiseTarget != target) return HorizonCapture.ExitReason.TargetReplaced;
        if (observedUnit == id) return HorizonCapture.ExitReason.Intent;
        float limit = CorridorMargin * CorridorMargin;
        if (memo.CruiseWaypoint)
        {
            if (!CanScheduleWaypoint(in follower)) return HorizonCapture.ExitReason.Route;
            if (goal.DistanceSquaredTo(memo.CruiseDestination) >= limit) return HorizonCapture.ExitReason.TargetEndpoint;
            if (follower.GoalSector != Sector(goal, sectorSize)) return HorizonCapture.ExitReason.Route;
            var waypoint = follower.Route.Points[follower.Next];
            if (start.DistanceSquaredTo(waypoint) <= ArrivalDistance * ArrivalDistance) return HorizonCapture.ExitReason.Route;
            if (!CanReuseWaypoint(follower, start, waypoint)) return HorizonCapture.ExitReason.SoldierEndpoint;
        }
        else
        {
            if (follower.Route != null || follower.ClearanceExit != null) return HorizonCapture.ExitReason.Route;
            if (memo.HorizonMargin > 0f)
            {
                if (!WithinHorizonTube(in memo, start)) return HorizonCapture.ExitReason.SoldierEndpoint;
                if (!WithinHorizonTube(in memo, goal)) return HorizonCapture.ExitReason.TargetEndpoint;
            }
            else
            {
                if (memo.Start.DistanceSquaredTo(start) >= limit) return HorizonCapture.ExitReason.SoldierEndpoint;
                if (memo.Goal.DistanceSquaredTo(goal) >= limit) return HorizonCapture.ExitReason.TargetEndpoint;
            }
        }
        return HorizonCapture.ExitReason.Progress;
    }

    internal void ObserveHorizonExit(int id, MovementExperiments cruise, HorizonCapture.ExitReason reason)
    {
        ref readonly var memo = ref approachMemos[id];
        if (memo.CruiseExpiry != 0 && memo.ScheduledAt >= cruise.CruiseStartTick)
            cruise.Horizon?.Exit(id, memo.ScheduledAt, cruise.CruiseTick, memo.CruiseWaypoint, reason);
    }

    internal (int Direct, int Waypoint) ObserveHorizonBoundary(UnitState units, MovementExperiments cruise,
        HorizonCapture capture, int tick, bool replacing)
    {
        int direct = 0, waypoint = 0;
        for (int id = 0; id < units.Count; id++)
        {
            ref readonly var memo = ref approachMemos[id];
            if (memo.CruiseExpiry == 0 || memo.ScheduledAt < cruise.CruiseStartTick ||
                capture.WasClosed(id, memo.ScheduledAt)) continue;
            HorizonCapture.ExitReason? reason = !units.IsCombatant(id) ? HorizonCapture.ExitReason.Lifecycle :
                replacing ? HorizonCapture.ExitReason.FieldOrProfile :
                memo.CruiseVisit < tick - 1 ? HorizonCapture.ExitReason.MissedVisit : null;
            if (reason is { } exit)
                capture.Exit(id, memo.ScheduledAt, tick, memo.CruiseWaypoint, exit);
            else if (memo.CruiseWaypoint) waypoint++;
            else direct++;
        }
        return (direct, waypoint);
    }

    internal bool CruiseMatchesField(byte type, ObstacleField field) =>
        ReuseCorridors && fields[type] == field;

    internal bool TryCruise(int id, int target, Vector2 start, Vector2 goal, MovementExperiments cruise,
        out RouteSteeringStatus status)
    {
        status = default;
        ref ApproachMemo memo = ref approachMemos[id];
        int tick = cruise.CruiseTick;
        ref Follower follower = ref followers[id];
        bool active = memo.CruiseExpiry != 0;
        bool hit = active && tick < memo.CruiseExpiry && memo.CruiseExpiry - MaxCruiseTicks >= cruise.CruiseStartTick &&
            memo.CruiseVisit == tick - 1 && memo.CruiseTarget == target &&
            follower.Route == null && follower.ClearanceExit == null && observedUnit != id &&
            WithinLegacyMargin(in memo, start, goal);
        cruise.RecordCruiseAttempt(hit, active && !hit);
        if (!hit)
        {
            memo.CruiseExpiry = 0;
            return false;
        }

        memo.CruiseVisit = tick;
        CorridorReuses++;
        // Direct Steer already cleared this follower when it issued the proof.
        Finish(id, goal, new(RouteOutcome.Direct), out status);
        return true;
    }

    internal void StopCruise(int id, MovementExperiments cruise,
        HorizonCapture.ExitReason reason = HorizonCapture.ExitReason.Unknown)
    {
        ref ApproachMemo memo = ref approachMemos[id];
        if (memo.CruiseExpiry == 0) return;
        if (cruise.UseScheduled)
        {
            cruise.RecordScheduled(false, false, cruise.CruiseTick - memo.ScheduledAt, false);
            if (cruise.Horizon != null) ObserveHorizonExit(id, cruise, reason);
        }
        memo.CruiseExpiry = 0;
        cruise.RecordCruiseExit();
    }

    private static bool WithinLegacyMargin(in ApproachMemo memo, Vector2 start, Vector2 goal) =>
        memo.Start.DistanceSquaredTo(start) < CorridorMargin * CorridorMargin &&
        memo.Goal.DistanceSquaredTo(goal) < CorridorMargin * CorridorMargin;

    internal bool CoreFiringPointDisconnected(byte type, Vector2 from, Vector2 goal)
    {
        var profile = new TerrainConnectivity.Profile(fields[type], catalog[type].Footprint);
        return Connectivity?.Check(profile, from, goal, 0f, attack: false, out _) == TerrainConnectivity.Result.Disconnected;
    }

    // Probe through the production queue while keeping the current follower if the new route is pending.
    internal RouteOutcome PlanCoreRoute(int id, byte type, Vector2 start, Vector2 goal, float stop,
        bool retainFollower, out Vector2 waypoint, out int requestsQueued, out int pendingReuses, out bool reused)
    {
        var retained = followers[id];
        reused = retainFollower && retained.ClearanceExit == null && retained.Route is { Points: { } points } route &&
            retained.Next < points.Length && CanFinish(fields[type], route, goal, catalog[type].Footprint, stop);
        if (reused)
        {
            waypoint = default;
            requestsQueued = pendingReuses = 0;
            return RouteOutcome.Following;
        }
        followers[id] = new Follower { ClearanceExit = retained.ClearanceExit };
        int before = queueAdmissions, duplicatesBefore = queueDuplicates;
        waypoint = Steer(id, type, start, goal, stop, out _, out _, out var status, retainInstruction: true);
        requestsQueued = queueAdmissions - before;
        pendingReuses = queueDuplicates - duplicatesBefore;
        if (status.Outcome is not (RouteOutcome.Direct or RouteOutcome.Following))
            followers[id] = retained;
        return status.Outcome;
    }

    // The shared follower owns the route and current corner. The physical pass still sweeps each step.
    internal bool TryCoreCorner(int id, Vector2 start, out Vector2 waypoint)
    {
        ref var follower = ref followers[id];
        var points = follower.Route?.Points;
        if (points != null)
        {
            while (follower.Next < points.Length)
            {
                waypoint = points[follower.Next];
                if (start.DistanceSquaredTo(waypoint) > ArrivalDistance * ArrivalDistance) return true;
                follower.Next++;
            }
        }
        waypoint = default;
        return false;
    }

    internal Vector2 Steer(int id, byte type, Vector2 start, Vector2 goal, float stop,
        out bool detouring, out bool routeCorner, out RouteSteeringStatus status, bool firingPoint = false, UnitState pursuit = null, int pursuitTarget = -1, MovementExperiments cruise = null, MovementExperiments horizon = null, bool retainInstruction = false)
    {
        var field = fields[type];
        float radius = catalog[type].Footprint;
        ref Follower follower = ref followers[id];
        bool observe = observedUnit == id;
        if (observe) cacheRejectedDetail = -1;
        routeCorner = false;
        var deep = DeepMovementCapture.Current;
        if (deep != null) deep.FullSteerCalls++;
        var result = new RouteSteeringStatus(RouteOutcome.Following);
        if (follower.ClearanceExit is Vector2 exit)
        {
            if (field.HasClearanceContact(start, radius) && field.CanExitClearance(start, exit, radius))
            {
                detouring = routeCorner = true;
                Record("Leaving obstacle clearance");
                return Finish(id, exit, new(RouteOutcome.ClearanceExit), out status);
            }
            follower = default;
        }
        // Retained instructions need only the route proof, with no per-visit memo or margin.
        if (retainInstruction ? CanApproach(field, start, goal, radius, stop, checkBoundary: true) :
            CanApproachSoldier(field, id, type, start, goal, radius, stop, pursuit != null && !firingPoint,
                cruise, pursuitTarget, horizon))
        {
            follower = default;
            detouring = false;
            Record("Direct route clear");
            return Finish(id, goal, new(RouteOutcome.Direct), out status);
        }

        using var followingSample = deep?.MeasureRouting(following: true) ?? default;
        using var following = deep?.Attribute(DeepMovementCapture.Caller.RouteFollowing) ?? default;
        detouring = true;
        Record("Following detour");
        Vector2I goalSector = Sector(goal, sectorSize);
        Route previousPartial = follower.Route?.PartialPoints != null ? follower.Route : null;
        if (previousPartial != null && (!firingPoint || previousPartial.Goal != goal))
        {
            PartialEngagement?.CountPartial(PartialMetric.Invalidated);
            follower = default;
        }
        if (follower.Route?.Points != null && follower.FiringPoint == firingPoint && (firingPoint || follower.Route.EndsAtAttackPoint
            ? CanFinish(field, follower.Route, goal, radius, stop)
            : follower.GoalSector == goalSector || CanFinish(field, follower.Route, goal, radius, stop)))
        {
            follower.GoalSector = goalSector;
            Vector2[] points = follower.Route.Points;
            while (follower.Next < points.Length &&
                start.DistanceSquaredTo(points[follower.Next]) <= ArrivalDistance * ArrivalDistance)
            {
                if (deep != null) deep.WaypointsAdvanced++;
                follower.Next++;
                follower.WaypointVerified = false;
            }
            if (deep != null && ReuseWaypoints && follower.WaypointVerified && follower.Next < points.Length)
                deep.WaypointAttempts++;
            if (ReuseWaypoints && follower.WaypointVerified && follower.Next < points.Length &&
                CanReuseWaypoint(follower, start, points[follower.Next]))
            {
                WaypointReuses++;
                routeCorner = true;
                return Finish(id, points[follower.Next], result, out status);
            }
            int last = Math.Min(points.Length - 1, follower.Next + 3);
            for (int next = last; next >= follower.Next; next--)
            {
                if (field.BlocksCorridor(start, points[next], radius)) continue;
                RememberWaypoint(field, ref follower, next, start, points[next], radius);
                routeCorner = true;
                return Finish(id, points[next], result, out status);
            }
            // Separation may leave a soldier with only the previous corner reachable.
            if (follower.Next > 0 && follower.Next < points.Length &&
                !field.BlocksCorridor(start, points[follower.Next - 1], radius))
            {
                RememberWaypoint(field, ref follower, follower.Next - 1, start, points[follower.Next - 1], radius);
                routeCorner = true;
                return Finish(id, points[follower.Next], result, out status);
            }
        }
        if (previousPartial == null || !firingPoint || previousPartial.Goal != goal) follower = default;

        Vector2I sourceSector = Sector(start, sectorSize);
        // Probe the existing cache at most once per unit in a staggered window.
        // Share only same-type routes, and validate both attachment and finish.
        if (ReuseSharedRoutes && sharedRoutes.Count != 0 && (frame & (SharedProbeInterval - 1)) == (id & (SharedProbeInterval - 1)) &&
            lastSharedProbe[id] != frame)
        {
            lastSharedProbe[id] = frame;
            if (TrySharedRoute(sourceSector, type, field, start, goal, radius, stop, firingPoint,
                out var shared, out int entry) ||
                TrySharedRoute(AdjacentSource(start, sourceSector), type, field, start, goal, radius, stop, firingPoint,
                    out shared, out entry))
            {
                CacheHits++;
                sharedRouteHits++;
                Record("Following shared route");
                follower = new Follower { Route = shared, Next = entry, GoalSector = goalSector, FiringPoint = firingPoint };
                if (!retainInstruction) RememberWaypoint(field, ref follower, entry, start, shared.Points[entry], radius);
                routeCorner = true;
                return Finish(id, shared.Points[entry], result, out status);
            }
        }

        // A pending complete request remains owned by the normal queue.
        // A latched partial never enqueues replacement work for the same goal.
        if (follower.Route?.PartialPoints != null)
        {
            if (TryFollowPartial(field, id, start, goal, radius, ref follower, out var partialStep, out var partialStatus))
            {
                routeCorner = partialStatus == RouteOutcome.PartialFollowing && partialStep != follower.Route.PartialPoints[^1];
                if (observe) Record(DescribePartialStep(partialStatus, follower.Route.PartialPoints[^1]));
                return Finish(id, partialStep, new(partialStatus), out status);
            }
            PartialEngagement?.CountPartial(PartialMetric.Invalidated);
            follower = default;
        }

        for (int detail = 0; detail < 3; detail++)
        {
            bool individual = detail == 2;
            var key = detail == 0 ? new RouteKey(sourceSector, goalSector, type, detail, -1, firingPoint) :
                new RouteKey(Sector(start, .5f), Sector(goal, .5f), type, detail, individual ? id : -1, firingPoint);
            if (routes.TryGetValue(key, out Route route))
            {
                Vector2[] points = route.Points;
                if (points != null && points.Length != 0 && CanFinish(field, route, goal, radius, stop))
                {
                    int next = 0;
                    while (next < points.Length &&
                        start.DistanceSquaredTo(points[next]) <= ArrivalDistance * ArrivalDistance)
                        next++;
                    if (next < points.Length && !field.BlocksCorridor(start, points[next], radius))
                    {
                        CacheHits++;
                        if (observe) Record($"Following {DetailName(detail)} cached route");
                        follower = new Follower { Route = route, Next = next, GoalSector = goalSector, FiringPoint = firingPoint };
                        if (!retainInstruction) RememberWaypoint(field, ref follower, next, start, points[next], radius);
                        routeCorner = true;
                        return Finish(id, points[next], result, out status);
                    }
                }
                if (firingPoint && route.PartialPoints != null && route.Goal == goal &&
                    !pending.ContainsKey(key) && start.DistanceSquaredTo(route.Start) <= 1f)
                {
                    follower = new Follower { Route = route, FiringPoint = true, GoalSector = goalSector };
                    if (TryFollowPartial(field, id, start, goal, radius, ref follower, out var partialStep, out var partialStatus))
                    {
                        PartialEngagement?.CountPartial(PartialMetric.Attached);
                        routeCorner = partialStatus == RouteOutcome.PartialFollowing && partialStep != route.PartialPoints[^1];
                        if (observe) Record(DescribePartialStep(partialStatus, route.PartialPoints[^1]), key);
                        return Finish(id, partialStep, new(partialStatus), out status);
                    }
                    follower = default;
                    PartialEngagement?.CountPartial(PartialMetric.Rejected);
                }
                if (observe) cacheRejectedDetail = detail;
                // Even a half-unit sector can straddle a rock corner or shoreline.
                // An unusable shared result must not freeze another soldier in that sector.
                if (!individual)
                {
                    // Identical endpoints in the fine sector share a single backed-off retry.
                    if (detail == 1 && route.Inconclusive && start.DistanceSquaredTo(route.Start) < 0.0064f &&
                        goal.DistanceSquaredTo(route.Goal) < 0.0064f && Mathf.Abs(stop - route.Stop) < 0.08f)
                    {
                        if (frame - route.Frame >= RefinementRetryFrames)
                            RequestRoute(key, fineGrid: true);
                        else
                        {
                            result = new(RouteOutcome.Inconclusive, InRetryCooldown: true);
                            Record("Refinement inconclusive · retry cooldown", key);
                        }
                        break;
                    }
                    continue;
                }
                bool retryCooldown = frame - route.Frame < (route.Inconclusive ? RefinementRetryFrames : RetryFrames);
                bool unchangedFailure = !route.Inconclusive && points == null &&
                    start.DistanceSquaredTo(route.Start) < 0.0064f && goal.DistanceSquaredTo(route.Goal) < 0.0064f &&
                    Mathf.Abs(stop - route.Stop) < 0.08f;
                if (retryCooldown || unchangedFailure)
                {
                    CacheMisses++;
                    CachedRouteStalls++;
                    Record(route.Inconclusive ? "Refinement inconclusive · retry cooldown" :
                        route.GoalBlocked ? "Exact goal blocked for footprint" :
                        points == null ? (unchangedFailure ? "Cached unsuccessful search · waiting for context change" : "Cached unsuccessful search · retry cooldown") :
                        "Cached route unusable · retry cooldown", key);
                    RouteOutcome outcome = route.Inconclusive ? RouteOutcome.Inconclusive :
                        route.GoalBlocked ? RouteOutcome.ExactGoalBlocked :
                        points == null ? RouteOutcome.SearchFailed : RouteOutcome.Cooldown;
                    return Finish(id, start, new(outcome, retryCooldown, unchangedFailure), out status);
                }

                // Keep the existing key and its representative endpoints stable while pending.
                RequestRoute(key, route.Inconclusive);
                break;
            }
            RequestRoute(key);
            break;
        }
        CacheMisses++;
        RouteWaits++;
        return Finish(id, start, result, out status);

        void RequestRoute(RouteKey key, bool fineGrid = false)
        {
            var admission = TerrainConnectivity.Admission.NotChecked;
            if (Connectivity != null && pursuit != null && !firingPoint && !pending.ContainsKey(key) &&
                ConnectivityAttack(pursuit, id).RejectsRoute(pursuitTarget, stop, out admission))
            {
                result = new(RouteOutcome.TerrainDisconnected);
                Record("Terrain connectivity · attack area disconnected", key);
                return;
            }
            bool admitted = QueueRoute(key, start, goal, stop, fineGrid, admission);
            result = new(admitted ? RouteOutcome.Pending : RouteOutcome.QueueFull);
            Record(admitted ? "Waiting for route" : "Route queue full", key);
        }

        void Record(string decision, RouteKey? key = null)
        {
            if (!observe) return;
            observedFrame = frame;
            observedStart = start;
            observedGoal = goal;
            observedDecision = decision;
            observedRequest = key;
        }
    }

    private Vector2 Finish(int id, Vector2 waypoint, RouteSteeringStatus result, out RouteSteeringStatus status)
    {
        status = result;
        if (engagementOutcomes != null)
        {
            int outcome = (int)result.Outcome;
            engagementOutcomes[outcome]++;
            ushort bit = (ushort)(1 << outcome);
            if ((observedOutcomeMask[id] & bit) == 0)
            {
                observedOutcomeMask[id] |= bit;
                uniqueEngagementOutcomes[outcome]++;
            }
        }
        return waypoint;
    }

    // Towers can try another face after an inconclusive search. A pending answer
    // keeps the existing approach origin while the shared queue works.
    internal bool? ProbeStructureRoute(int id, byte type, Vector2 start, Vector2 goal, out bool inconclusive)
    {
        static Vector2I Exact(Vector2 point) =>
            new(BitConverter.SingleToInt32Bits(point.X), BitConverter.SingleToInt32Bits(point.Y));

        inconclusive = false;
        var key = new RouteKey(Exact(start), Exact(goal), type, 3, id);
        if (!routes.TryGetValue(key, out Route route))
        {
            QueueRoute(key, start, goal, 0f);
            return null;
        }
        if (!route.Inconclusive) return route.Points != null;
        if (pending.ContainsKey(key)) return null;
        if (frame - route.Frame >= RefinementRetryFrames)
        {
            QueueRoute(key, start, goal, 0f, fineGrid: true);
            return null;
        }
        inconclusive = true;
        return null;
    }

    private SharedSource SourceFor(RouteKey key) => new(key.Detail == 0 ? key.From :
        Sector(new Vector2(key.From.X + .5f, key.From.Y + .5f) * .5f, sectorSize), key.Type, key.FiringPoint);

    private void ForgetSharedRoute(RouteKey key)
    {
        if (key.Detail == 3) return;
        var source = SourceFor(key);
        if (sharedRoutes.TryGetValue(source, out var indexed) && indexed == key)
            sharedRoutes.Remove(source);
    }

    private Vector2I AdjacentSource(Vector2 start, Vector2I source)
    {
        Vector2 offset = start - ((Vector2)source + Vector2.One * .5f) * sectorSize;
        return source + (Mathf.Abs(offset.X) >= Mathf.Abs(offset.Y)
            ? new Vector2I(offset.X < 0 ? -1 : 1, 0)
            : new Vector2I(0, offset.Y < 0 ? -1 : 1));
    }

    private bool TrySharedRoute(Vector2I source, byte type, ObstacleField field,
        Vector2 start, Vector2 goal, float radius, float stop, bool firingPoint, out Route route, out int entry)
    {
        entry = -1;
        route = null;
        if (!sharedRoutes.TryGetValue(new SharedSource(source, type, firingPoint), out var key) ||
            !routes.TryGetValue(key, out route) || !InsideBoundary(field, start, radius) ||
            !CanFinish(field, route, goal, radius, stop))
            return false;

        // Check forward entries first. For long routes sample the end and
        // midpoint, then try the first four waypoints.
        var points = route.Points;
        for (int check = Math.Min(points.Length, SharedEntryChecks) - 1; check >= 0; check--)
        {
            int index = check;
            if (points.Length > SharedEntryChecks)
            {
                if (check == SharedEntryChecks - 1) index = points.Length - 1;
                else if (check == SharedEntryChecks - 2) index = points.Length / 2;
            }
            Vector2 point = points[index];
            if (start.DistanceSquaredTo(point) <= ArrivalDistance * ArrivalDistance ||
                field.BlocksCorridor(start, point, radius)) continue;
            entry = index;
            return true;
        }
        return false;
    }

    private bool CanFinish(ObstacleField field, Route route, Vector2 goal, float radius, float stop)
    {
        if (ReferenceEquals(route.FinishField, field) && route.FinishGoal == goal &&
            route.FinishRadius == radius && route.FinishStop == stop)
        {
            finishReuses++;
            return route.FinishClear;
        }

        Vector2 last = route.Points[^1];
        bool clear = route.EndsAtAttackPoint
            ? stop > 0f && last.DistanceSquaredTo(goal) <= stop * stop &&
                (goal == route.Goal || !field.BlocksCorridor(last, goal, 0f))
            : CanApproach(field, last, goal, radius, stop, boundedTerrain);
        route.FinishField = field;
        route.FinishGoal = goal;
        route.FinishRadius = radius;
        route.FinishStop = stop;
        route.FinishClear = clear;
        return clear;
    }

    private static bool CanReuseWaypoint(Follower follower, Vector2 start, Vector2 waypoint)
    {
        if (start == follower.VerifiedStart) return true;
        if (!follower.WaypointHasMargin) return false;
        Vector2 segment = waypoint - follower.VerifiedStart;
        float lengthSquared = segment.LengthSquared();
        if (lengthSquared <= 0f) return false;
        Vector2 offset = start - follower.VerifiedStart;
        float progress = Mathf.Clamp(offset.Dot(segment) / lengthSquared, 0f, 1f);
        return (offset - segment * progress).LengthSquared() <= CorridorMargin * CorridorMargin;
    }

    private void RememberWaypoint(ObstacleField field, ref Follower follower, int index, Vector2 start, Vector2 waypoint, float radius)
    {
        follower.Next = index;
        follower.WaypointVerified = ReuseWaypoints;
        if (!ReuseWaypoints) return;
        follower.VerifiedStart = start;
        if (DeepMovementCapture.Current is { } deep && field.RectangleCount != 0) deep.WaypointMarginProbes++;
        follower.WaypointHasMargin = !field.BlocksCorridor(start, waypoint, radius + ProofInset);
    }

    private bool CanApproachSoldier(ObstacleField field, int id, byte type, Vector2 start, Vector2 goal, float radius, float stop, bool allowCertificate, MovementExperiments cruise, int target, MovementExperiments horizon)
    {
        var deep = DeepMovementCapture.Current;
        using var directSample = deep?.MeasureRouting(following: false) ?? default;
        using var attribution = deep?.Attribute(DeepMovementCapture.Caller.DirectPursuit) ?? default;
        ref ApproachMemo memo = ref approachMemos[id];
        var experiment = CorridorCertificates;
        bool enabled = allowCertificate && experiment?.Active == true;
        int retry = memo.HorizonProbeAfter;
        byte level = memo.HorizonProbeLevel;
        if (ReuseCorridors && horizon?.UseSafeWindow == true &&
            TryProveHorizon(field, ref memo, type, start, goal, radius, horizon, ref retry, ref level))
            return true;

        byte token = type == byte.MaxValue ? (byte)0 : (byte)(type + 1);
        if (ReuseCorridors)
        {
            if (deep != null) deep.CorridorAttempts++;
            if (memo.CertificateType == 0 && memo.Valid &&
                ((memo.Start == start && memo.Goal == goal && memo.StopOrMargin == stop) ||
                 (memo.HasMargin && memo.Start.DistanceSquaredTo(start) <= CorridorMargin * CorridorMargin &&
                  memo.Goal.DistanceSquaredTo(goal) <= CorridorMargin * CorridorMargin)))
            {
                CorridorReuses++;
                if (enabled) experiment.ExistingMemoHit();
                return memo.Clear;
            }
        }

        bool keepCertificate = ReuseCorridors && token != 0;
        float oldMargin = keepCertificate && memo.CertificateType == token ? memo.StopOrMargin : 0f;
        if (enabled && experiment.TryClear(field, start, goal, radius, stop, keepCertificate,
            oldMargin, memo.Start, memo.Goal, out float margin, out bool reused))
        {
            if (reused) CorridorReuses++;
            else if (keepCertificate)
                memo = new ApproachMemo { Start = start, Goal = goal, StopOrMargin = margin, CertificateType = token,
                    HorizonProbeAfter = retry, HorizonProbeLevel = level };
            return true;
        }

        if (!ReuseCorridors) return CanApproach(field, start, goal, radius, stop);
        bool clear = CanApproach(field, start, goal, radius, stop);
        // Enlarged clearance proves the whole segment is clear. An inset wall hit
        // proves that even the shorter approach plus its sightline cannot pass.
        if (deep != null && field.RectangleCount != 0)
        {
            if (clear) deep.DirectPositiveMarginProbes++;
            else deep.DirectNegativeMarginProbes++;
        }
        bool hasMargin = clear ? !field.BlocksCorridor(start, goal, radius + ProofInset)
            : field.CrossesWallInterior(start, goal, ProofInset);
        memo = new ApproachMemo { Start = start, Goal = goal, StopOrMargin = stop, Valid = true, Clear = clear, HasMargin = hasMargin,
            HorizonProbeAfter = retry, HorizonProbeLevel = level };
        if (cruise != null && clear && hasMargin &&
            InsideBoundary(field, start, radius + ProofInset) && InsideBoundary(field, goal, radius + ProofInset))
        {
            memo.CruiseExpiry = cruise.CruiseTick + MaxCruiseTicks;
            memo.CruiseVisit = cruise.CruiseTick;
            memo.CruiseTarget = target;
            cruise.RecordCruiseRenewal();
        }
        return clear;
    }

    // An enemy can stand closer to a wall than a larger attacker can. Test the firing
    // position before the enemy center, and require the remaining line to be unobstructed.
    private static bool CanApproach(ObstacleField field, Vector2 from, Vector2 goal, float radius, float stop, bool checkBoundary = false) =>
        CanApproach(field, from, goal, radius, stop, out _, checkBoundary);

    private static bool CanApproach(ObstacleField field, Vector2 from, Vector2 goal, float radius, float stop,
        out bool directClear, bool checkBoundary = false)
    {
        directClear = (!checkBoundary || InsideBoundary(field, goal, radius)) &&
            !field.BlocksCorridor(from, goal, radius);
        if (directClear) return true;
        if (stop <= 0f) return false;
        float distance = from.DistanceTo(goal);
        Vector2 end = distance > stop ? goal.Lerp(from, stop / distance) : from;
        return (!checkBoundary || InsideBoundary(field, end, radius)) &&
            !field.BlocksCorridor(from, end, radius) && !field.BlocksCorridor(end, goal, 0f);
    }

    private bool QueueRoute(RouteKey key, Vector2 start, Vector2 goal, float stop, bool fineGrid = false,
        TerrainConnectivity.Admission admission = TerrainConnectivity.Admission.NotChecked)
    {
        if (pending.TryGetValue(key, out var existing))
        {
            if (ReuseSharedRoutes && existing.LastDemand != frame)
                pending[key] = existing with { LastDemand = frame };
            queueDuplicates++;
            return true;
        }
        if (pending.Count >= capacity)
        {
            QueueFullWaits++;
            return false;
        }
        pending.Add(key, new PendingRequest(frame, frame, Deferred: false));
        queueAdmissions++;
        requests.Enqueue(new Request(key, start, goal, stop, frame, fineGrid, admission));
        return true;
    }

    private static Vector2I Sector(Vector2 point, float size) =>
        new(Mathf.FloorToInt(point.X / size), Mathf.FloorToInt(point.Y / size));

    private sealed class Graph
    {
        public float Radius { get; }
        internal double BuildMs { get; }
        internal bool PortalOnly { get; }
        internal (Vector2 Start, Vector2 End)[] Bridges { get; }
        internal int CandidateCount => points.Length;
        internal int UniqueCandidateCount() => new HashSet<Vector2>(points).Count;
        private readonly bool bounded;
        private readonly Vector2[] points;
        private readonly float[,] edges;
        private readonly float[] distances;
        private readonly int[] previous;
        private readonly bool[] visited;

        public Graph(ObstacleField field, float radius, bool bounded)
        {
            long buildStart = System.Diagnostics.Stopwatch.GetTimestamp();
            Radius = radius;
            this.bounded = bounded;
            // Fragmented dynamic forest may produce many small blockers. Keep the
            // exact collision field, while bounding its contribution to the all-pairs graph.
            int dynamicAreas = 0;
            if (!bounded && field.HasDynamicDenseForest)
                foreach (var rectangle in field.Rectangles)
                    if (rectangle.MaximumBlockingTierExclusive > 0f) dynamicAreas++;
            var corners = new List<Vector2>(bounded ? MaxRouteCandidates :
                (field.Rectangles.Length - dynamicAreas + Mathf.Min(dynamicAreas, MaxDynamicForestRouteRectangles)) * 4);
            bool simplify = bounded && field.RectangleCount > DetailedTerrainThreshold;
            var unique = simplify ? new HashSet<Vector2>() : null;
            var portals = bounded ? new List<(Vector2, Vector2)>() : null;
            bool unsupportedBridges = bounded && field.Bridges.Length > WorldPaint.MaxBridges;
            if (simplify && !unsupportedBridges) AddBridges();
            int reserved = corners.Count;
            PortalOnly = unsupportedBridges || (bounded && field.RectangleCount > MaxCandidateRectangles);
            int dynamicIndex = 0;
            foreach (ObstacleRectangle rectangle in field.Rectangles)
            {
                if (PortalOnly) break;
                if (dynamicAreas > MaxDynamicForestRouteRectangles && rectangle.MaximumBlockingTierExclusive > 0f)
                {
                    int previousSample = dynamicIndex * MaxDynamicForestRouteRectangles / dynamicAreas;
                    dynamicIndex++;
                    if (previousSample == dynamicIndex * MaxDynamicForestRouteRectangles / dynamicAreas) continue;
                }
                Vector2 min = rectangle.Min, max = rectangle.Max;
                AddTerrainCorner(min, new Vector2(-1, -1), rectangle.Source);
                AddTerrainCorner(max, new Vector2(1, 1), rectangle.Source);
                AddTerrainCorner(new Vector2(min.X, max.Y), new Vector2(-1, 1), rectangle.Source);
                AddTerrainCorner(new Vector2(max.X, min.Y), new Vector2(1, -1), rectangle.Source);
                if (bounded && corners.Count > MaxRouteCandidates) PortalOnly = true;
            }

            if (PortalOnly) corners.RemoveRange(reserved, corners.Count - reserved);
            if (!simplify && !unsupportedBridges) AddBridges();
            Bridges = portals?.ToArray();

            points = corners.ToArray();
            int count = points.Length;
            edges = new float[count, count];
            for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count; j++)
            {
                float distance = field.BlocksCorridor(points[i], points[j], radius)
                    ? float.PositiveInfinity : points[i].DistanceTo(points[j]);
                edges[i, j] = edges[j, i] = distance;
            }
            distances = new float[count];
            previous = new int[count];
            visited = new bool[count];
            BuildMs = System.Diagnostics.Stopwatch.GetElapsedTime(buildStart).TotalMilliseconds;

            void AddTerrainCorner(Vector2 corner, Vector2 direction, ObstacleSource source)
            {
                if (simplify && (source is ObstacleSource.Rock or ObstacleSource.Water or ObstacleSource.NaturalSlope) &&
                    IsStraightOrInterior(corner, direction)) return;
                if (TryCorner(field, corner, direction, out Vector2 point)) AddPoint(point);
            }

            bool IsStraightOrInterior(Vector2 vertex, Vector2 outward)
            {
                // The opposite quadrant belongs to this rectangle. Exactly one filled
                // quadrant beside it is a straight edge; preserve turns and kissing corners.
                Vector2 delta = outward * .01f;
                bool x = field.IntersectsCircle(vertex + new Vector2(delta.X, -delta.Y), 0f);
                bool y = field.IntersectsCircle(vertex + new Vector2(-delta.X, delta.Y), 0f);
                bool diagonal = field.IntersectsCircle(vertex + delta, 0f);
                return x && y && diagonal || !diagonal && (x != y);
            }

            void AddPoint(Vector2 point)
            {
                if (unique == null || unique.Add(point)) corners.Add(point);
            }

            void AddBridges()
            {
                foreach (Rect2 bridge in field.Bridges)
                {
                    Vector2 center = bridge.GetCenter();
                    // Cache only approaches whose cross-section fits this catalogue footprint.
                    if (bridge.Size.X >= bridge.Size.Y)
                        AddBridgeApproaches(bridge.Size.Y, center, new Vector2(bridge.Size.X * 0.5f, 0f));
                    if (bridge.Size.Y >= bridge.Size.X)
                        AddBridgeApproaches(bridge.Size.X, center, new Vector2(0f, bridge.Size.Y * 0.5f));
                }
            }

            void AddBridgeApproaches(float width, Vector2 center, Vector2 halfSpan)
            {
                if (width <= radius * 2f) return;
                Vector2 a = center - halfSpan, b = center + halfSpan;
                float edge = field.Boundary - radius;
                if (Mathf.Abs(a.X) >= edge || Mathf.Abs(a.Y) >= edge || Mathf.Abs(b.X) >= edge ||
                    Mathf.Abs(b.Y) >= edge || field.BlocksCorridor(a, b, radius)) return;
                // At most 32 authored bridges, each with up to four points. Small
                // graphs contribute at most 128 other points; large graphs reserve these first.
                AddPoint(a);
                AddPoint(b);
                portals?.Add((a, b));
            }
        }

        private bool TryCorner(ObstacleField field, Vector2 corner, Vector2 direction, out Vector2 point)
        {
            float edge = field.Boundary - Radius - 0.005f;
            point = default;
            if (edge <= 0f) return false;
            var bounds = Vector2.One * edge;
            point = (corner + direction * (Radius + CornerClearance)).Clamp(-bounds, bounds);
            if (field.IntersectsCircle(point, Radius))
            {
                // A stepped bank or map edge can consume the usual waypoint margin.
                point = (corner + direction * (Radius + 0.025f)).Clamp(-bounds, bounds);
                if (field.IntersectsCircle(point, Radius)) return false;
            }
            return true;
        }

        // Solve once for a shared request. Distances are seeded by all corners reachable from the start.
        public Vector2[] FindRoute(ObstacleField field, Vector2 start, Vector2 goal, float stop,
            out bool hasReachableCorner, out bool endsAtAttackPoint, out int validAttackPoints)
        {
            endsAtAttackPoint = false;
            validAttackPoints = 0;
            Array.Clear(visited);
            Array.Fill(previous, -1);
            hasReachableCorner = false;
            for (int i = 0; i < points.Length; i++)
            {
                bool blocked = (bounded && !InsideBoundary(field, start, Radius)) ||
                    field.BlocksCorridor(start, points[i], Radius);
                distances[i] = blocked ? float.PositiveInfinity : start.DistanceTo(points[i]);
                hasReachableCorner |= !blocked;
            }
            float bestDistance = float.PositiveInfinity;
            int end = -1;
            for (int step = 0; step < points.Length; step++)
            {
                int current = -1;
                float distance = bestDistance;
                for (int i = 0; i < points.Length; i++)
                {
                    if (visited[i] || distances[i] >= distance) continue;
                    current = i;
                    distance = distances[i];
                }
                if (current < 0) break;
                visited[current] = true;
                float total = distance + Mathf.Max(0f, points[current].DistanceTo(goal) - stop);
                if (total < bestDistance && CanApproach(field, points[current], goal, Radius, stop, bounded))
                {
                    bestDistance = total;
                    end = current;
                }
                for (int i = 0; i < points.Length; i++)
                {
                    float through = distance + edges[current, i];
                    if (visited[i] || through >= distances[i]) continue;
                    distances[i] = through;
                    previous[i] = current;
                }
            }
            if (end < 0)
            {
                if (stop <= 0.01f) return null;
                if (!TryFindAttackPoint(field, start, goal, stop, out end, out Vector2 attackPoint,
                    out validAttackPoints)) return null;
                endsAtAttackPoint = true;
                return BuildPath(end, attackPoint);
            }
            return BuildPath(end);
        }

        // The ordinary search already settled the reachable corners when it found no finish.
        // Only those failed requests pay for the eight alternate bearings.
        private bool TryFindAttackPoint(ObstacleField field, Vector2 start, Vector2 goal, float stop,
            out int end, out Vector2 attackPoint, out int validAttackPoints)
        {
            const int bearings = 8;
            float angle = (start - goal).Angle();
            float edge = field.Boundary - Radius;
            float best = float.PositiveInfinity;
            end = -1;
            attackPoint = default;
            validAttackPoints = 0;
            for (int a = 0; a < bearings; a++)
            {
                Vector2 point = goal + Vector2.FromAngle(angle + a * (Mathf.Tau / bearings)) * (stop - 0.01f);
                if (Mathf.Abs(point.X) > edge || Mathf.Abs(point.Y) > edge ||
                    field.IntersectsCircle(point, Radius) || field.BlocksCorridor(point, goal, 0f)) continue;
                validAttackPoints++;

                float direct = start.DistanceTo(point);
                if (direct >= best) continue;
                if ((!bounded || InsideBoundary(field, start, Radius)) && !field.BlocksCorridor(start, point, Radius))
                {
                    best = direct;
                    end = -1;
                    attackPoint = point;
                    continue;
                }
                for (int i = 0; i < points.Length; i++)
                {
                    if (!visited[i] || distances[i] >= best) continue;
                    float cost = distances[i] + points[i].DistanceTo(point);
                    if (cost >= best || field.BlocksCorridor(points[i], point, Radius)) continue;
                    best = cost;
                    end = i;
                    attackPoint = point;
                }
            }
            return float.IsFinite(best);
        }

        private Vector2[] BuildPath(int end, Vector2? attackPoint = null)
        {
            int length = attackPoint.HasValue ? 1 : 0;
            for (int i = end; i >= 0; i = previous[i]) length++;
            var path = new Vector2[length];
            if (attackPoint.HasValue) path[--length] = attackPoint.Value;
            for (int i = end; i >= 0; i = previous[i]) path[--length] = points[i];
            return path;
        }
    }
}
