// Moves only soldiers with active orders, using shared obstacle routing when needed.
using System;
using Godot;

namespace MassiveRts;

internal sealed class CommandMovement
{
    // Speed up only the Fabricator's first gate-to-exit leg; normal orders use authored speed.
    private const float FabricatorExitSpeedMultiplier = 1.5f;
    public const int SquadSize = 20;
    public const int DefaultColumns = 5;
    private readonly UnitState units;
    private readonly bool boundedTerrainNavigation, independentRouteScheduling, reuseSharedRoutes, engagementDiagnostics, reuseRefinementNodeClearance;
    private readonly int[] active;
    private readonly bool[] ordered, hasExit, pursuing, attackMove, engaged;
    private readonly Vector3[] exits, engagementGoals;
    private int activeCount;
    public int ActiveCount => activeCount;
    public float MapHalfWidth { get; }
    public bool OnMap(Vector3 point, float radius = 0f) =>
        Mathf.Abs(point.X) + radius <= MapHalfWidth && Mathf.Abs(point.Z) + radius <= MapHalfWidth;
    private ObstacleField field;
    private ObstacleNavigation navigation;
    private bool deferObstacleGraphs;

    public CommandMovement(UnitState units, float mapHalfWidth, bool boundedTerrainNavigation,
        bool independentRouteScheduling, bool reuseSharedRoutes, bool engagementDiagnostics = false, bool reuseRefinementNodeClearance = false)
    {
        this.units = units;
        this.boundedTerrainNavigation = boundedTerrainNavigation;
        this.independentRouteScheduling = independentRouteScheduling;
        this.reuseSharedRoutes = reuseSharedRoutes;
        this.engagementDiagnostics = engagementDiagnostics;
        this.reuseRefinementNodeClearance = reuseRefinementNodeClearance;
        MapHalfWidth = mapHalfWidth;
        int capacity = units.Position.Length;
        active = new int[capacity];
        ordered = new bool[capacity];
        hasExit = new bool[capacity];
        pursuing = new bool[capacity];
        attackMove = new bool[capacity];
        engaged = new bool[capacity];
        engagementGoals = new Vector3[capacity];
        exits = new Vector3[capacity];
    }

    public void SetObstacles(ObstacleField obstacles, bool deferGraphs = false)
    {
        field = obstacles;
        deferObstacleGraphs = deferGraphs;
        navigation = null;
    }

    internal string DescribeTerrainNavigation(WorldPaint paint, bool boundedOptIn) =>
        ObstacleNavigation.DescribeTerrain(field, navigation, paint, boundedOptIn);

    internal ObstacleNavigation StructureNavigation() =>
        field == null ? null : (navigation ??= CreateNavigation());

    internal void PrepareBridgeRoutes()
    {
        if (field?.Bridges.Length > 0)
            navigation ??= CreateNavigation();
    }

    private ObstacleNavigation CreateNavigation() =>
        new(field, units.Catalog, active.Length, 12f, 128, 4, deferObstacleGraphs,
            boundedTerrainNavigation, independentRouteScheduling, reuseSharedRoutes, engagementDiagnostics)
        {
            ReuseRefinementNodeClearance = reuseRefinementNodeClearance,
            PartialEngagement = units.Engagement is { PartialApproachesEnabled: true } planner ? planner : null
        };

    internal static (Vector3 Front, Vector3 Right, int Columns) DragFormation(
        Vector3 start, Vector3 end, int count, float spacing)
    {
        Vector3 line = end - start;
        line.Y = 0;
        Vector3 right = line.Normalized();
        float radius = (spacing - .3f) * .5f;
        int columns = Mathf.Clamp(1 + Mathf.FloorToInt((line.Length() - radius * 2) / spacing), 1, count);
        return ((start + end) * .5f + right.Cross(Vector3.Up) * radius, right, columns);
    }

    public static Vector3 Slot(Vector3 front, Vector3 right, int columns, int index, int count, float spacing)
    {
        int row = index / columns;
        int rankSize = Mathf.Min(columns, count - row * columns);
        return front + right * ((index % columns - (rankSize - 1) * 0.5f) * spacing)
            + right.Cross(Vector3.Up) * (row * spacing);
    }

    public void Issue(ReadOnlySpan<int> ids, Vector3 front, Vector3 right, int columns, float spacing, bool attack = false)
    {
        for (int i = 0; i < ids.Length; i++)
            IssueOne(ids[i], Slot(front, right, columns, i, ids.Length, spacing), attack);
    }

    // Explicit freeform destinations use the existing move-order checks and state.
    public void IssueSlots(ReadOnlySpan<int> ids, ReadOnlySpan<Vector3> goals, bool attack = false)
    {
        for (int i = 0; i < ids.Length && i < goals.Length; i++)
            IssueOne(ids[i], goals[i], attack);
    }

    private void IssueOne(int id, Vector3 goal, bool attack)
    {
        ref readonly var stats = ref units.Catalog[units.Type[id]];
        float radius = stats.Footprint;
        if (units.Health[id] <= 0 || !OnMap(goal, radius) ||
            field?.ForUnit(stats).IntersectsCircle(ObstacleField.Xz(goal), radius) == true) return;
        units.Engagement?.Invalidate(id);
        SetGoal(id, goal);
        attackMove[id] = attack;
        units.Target[id] = -1;
    }

    public void SetGoal(int id, Vector3 goal, Vector3? exit = null)
    {
        pursuing[id] = attackMove[id] = engaged[id] = false;
        units.Goal[id] = units.OnTerrain(goal);
        hasExit[id] = exit.HasValue;
        exits[id] = exit.GetValueOrDefault();
        if (ordered[id]) return;
        ordered[id] = true;
        active[activeCount++] = id;
    }

    internal void SetEngagementGoal(int id, Vector3 goal)
    {
        if (ordered[id] && !pursuing[id] && !attackMove[id] && !engaged[id] && !hasExit[id] && units.Goal[id] == goal) return;
        SetGoal(id, goal);
    }

    public bool HasCommand(int id) => ordered[id] && !pursuing[id];

    public bool IsAttackMove(int id) => ordered[id] && attackMove[id];

    public void Engage(int id, Vector3 goal)
    {
        if (IsAttackMove(id))
        {
            engagementGoals[id] = goal;
            engaged[id] = true;
        }
        else SetPursuitGoal(id, goal);
    }

    public void Disengage(int id)
    {
        engaged[id] = false;
        EndPursuit(id);
    }

    public void SetPursuitGoal(int id, Vector3 goal)
    {
        if (HasCommand(id)) return;
        SetGoal(id, goal);
        pursuing[id] = true;
    }

    public void EndPursuit(int id)
    {
        if (pursuing[id]) SetGoal(id, units.Position[id]);
    }

    public bool Step(float delta)
    {
        if (navigation?.QueueDepth > 0) navigation.BuildQueuedRoutes();
        else navigation?.AdvanceFrame();
        if (activeCount == 0) return false;
        bool changed = false;
        var turnSteps = units.TurnSteps(delta);
        for (int i = activeCount - 1; i >= 0; i--)
        {
            int id = active[i];
            if (units.IsAirborne(id)) continue;
            Vector3 previous = units.Position[id];
            ref readonly var stats = ref units.Catalog[units.Type[id]];
            Vector2 start = ObstacleField.Xz(previous);
            // Separation can displace a soldier before it lands exactly on a shared exit.
            float exitTolerance = Mathf.Max(0.1f, stats.Footprint);
            if (hasExit[id] && start.DistanceSquaredTo(ObstacleField.Xz(exits[id])) <= exitTolerance * exitTolerance)
                hasExit[id] = false;
            Vector3 goal = hasExit[id] ? exits[id] : engaged[id] ? engagementGoals[id] : units.Goal[id];
            Vector2 waypoint = ObstacleField.Xz(goal);
            bool arrived = start.IsEqualApprox(waypoint);
            if (units.Health[id] <= 0 || arrived && !hasExit[id] && !engaged[id])
            {
                ordered[id] = pursuing[id] = attackMove[id] = engaged[id] = false;
                active[i] = active[--activeCount];
                continue;
            }
            if (arrived) continue;

            byte type = units.Type[id];
            var movementField = field?.ForUnit(stats);
            if (movementField?.BlocksCorridor(start, waypoint, stats.Footprint) == true)
            {
                navigation ??= CreateNavigation();
                Vector2 destination = waypoint;
                bool firingPoint = units.Engagement?.IsAcceptedFiringGoal(id, destination) == true;
                waypoint = navigation.Steer(id, type, start, destination, 0, out _, out _, out var routeStatus, firingPoint);
                if (firingPoint)
                    units.Engagement.ObserveFiringRoute(units, id, units.Target[id], destination, routeStatus.Outcome);
            }
            float speed = units.TravelSpeed(id, stats) * (hasExit[id] ? FabricatorExitSpeedMultiplier : 1f);
            if (units.Grounding != null) speed *= units.SlopeSpeedFactor(id, stats, (waypoint - start).Normalized());
            Vector2 next = start.MoveToward(waypoint, speed * delta);
            if (movementField != null) next = movementField.ClipMove(start, next, stats.Footprint);
            if (units.Barricades is { } barricades)
                next = barricades.Traverse(units.Faction[id], stats.SizeTier, stats.Footprint, start, next, delta);
            if (next == start) continue;
            units.Wrecks?.CrushAlong(start, next, stats);
            if (!units.IsAirborne(id)) units.ForestCrushing?.Contact(start, next, stats, delta);
            units.Position[id] = new Vector3(next.X, previous.Y, next.Y);
            units.Grounding?.MarkMoved(id);
            if (stats.Shape != UnitShape.Circle)
                SoldierFacing.Turn(units, id, (next - start).Normalized(), turnSteps[type]);
            units.Dirty[id] = true;
            changed = true;
        }
        return changed;
    }
}
