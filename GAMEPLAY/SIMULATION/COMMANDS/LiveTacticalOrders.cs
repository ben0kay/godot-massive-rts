// Stores battle-local tactical orders and feeds the existing targeting and movement passes.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal enum LiveOrder { Move, AttackMove, Halt, Guard, Return, Counterattack, Pincer, Focus, Auto, StandGround, GuardArea, Bombard }

internal sealed class LiveTacticalOrders
{
    internal const int MaxWaypoints = 12;
    internal sealed record Route(Vector3[] Points, Vector3 Center, float ArrivalRadius = 0);
    private sealed class Entry
    {
        public LiveOrder Kind;
        public Route Route;
        public Vector3 Anchor, Offset, LastPosition;
        public int Leg, Target = -1;
        public StructureHealth Structure;
        public float Stalled;
        public bool Contact;
        public float StopRadius;
    }

    private readonly UnitState units;
    private readonly Dictionary<int, Entry> active = new();
    private readonly Queue<int> waiting = new();
    private readonly Dictionary<int, (LiveOrder Kind, Route Route, int Target, StructureHealth Structure, Vector3 Offset, float StopRadius)> pending = new();
    private readonly List<int> expired = new();
    public IEnumerable<int> Members => active.Keys;
    public LiveOrder? Kind(int id) => active.TryGetValue(id, out var entry) ? entry.Kind : null;

    public LiveTacticalOrders(UnitState units) => this.units = units;

    public bool Controls(int id) => units.Faction[id] == Factions.Blue && units.IsCombatant(id) && !units.IsAirborne(id);

    public int Count => active.Count;

    public void Queue(int id, LiveOrder kind, Route route, int target, StructureHealth structure,
        Vector3? assignedOffset = null, float stopRadius = 0)
    {
        if (!pending.ContainsKey(id)) waiting.Enqueue(id);
        Vector3 offset = assignedOffset ?? (route == null ? Vector3.Zero : (units.Position[id] - route.Center) * .72f);
        offset.Y = 0;
        pending[id] = (kind, route, target, structure, offset, stopRadius);
    }

    // Pending replacements take precedence; extending a route never resets its current leg.
    internal bool TryWaypointRoute(int id, out Route route, out Vector3 offset)
    {
        route = null;
        offset = default;
        if (pending.TryGetValue(id, out var queued))
        {
            if (queued.Kind is not (LiveOrder.Move or LiveOrder.AttackMove)) return false;
            route = queued.Route;
            offset = queued.Offset;
        }
        else if (active.TryGetValue(id, out var entry) && entry.Kind is LiveOrder.Move or LiveOrder.AttackMove)
        {
            route = entry.Route;
            offset = entry.Offset;
        }
        return route != null;
    }

    internal void ExtendWaypointRoute(int id, Route route)
    {
        if (pending.TryGetValue(id, out var queued))
            pending[id] = (queued.Kind, route, queued.Target, queued.Structure, queued.Offset, queued.StopRadius);
        else if (active.TryGetValue(id, out var entry))
        {
            entry.Route = route;
            entry.Stalled = 0;
        }
    }

    public bool Feedback(int id, out (Route Route, StructureHealth Structure, int Target) group,
        out Vector3 point, out LiveOrder kind, out int leg)
    {
        group = default;
        point = default;
        kind = default;
        leg = 0;
        if (pending.TryGetValue(id, out var queued))
        {
            if (queued.Route == null) return false;
            kind = queued.Kind;
            group = (queued.Route, null, -1);
            point = units.OnTerrain(queued.Route.Points[0] + queued.Offset);
            return true;
        }
        if (!active.TryGetValue(id, out var entry)) return false;
        kind = entry.Kind;
        if (kind == LiveOrder.Focus && FocusValid(entry))
        {
            group = (null, entry.Structure, entry.Target);
            if (entry.Structure == null)
                point = units.Position[entry.Target] + Vector3.Up * units.Catalog[units.Type[entry.Target]].Height * .55f;
            else
            {
                Vector2 center = (entry.Structure.Area.Min + entry.Structure.Area.Max) * .5f;
                point = units.OnTerrain(new Vector3(center.X, 0, center.Y)) + Vector3.Up;
            }
            return true;
        }
        if (entry.Route == null) return false;
        group = (entry.Route, null, -1);
        leg = entry.Leg;
        point = units.OnTerrain(entry.Route.Points[leg] + entry.Offset);
        return true;
    }

    public bool TryBombard(int id, out Vector3 point)
    {
        point = default;
        if (!active.TryGetValue(id, out var entry) || entry.Kind != LiveOrder.Bombard) return false;
        point = entry.Route.Points[0];
        return true;
    }

    public float ArrivalStop(int id, float fallback) =>
        active.TryGetValue(id, out var entry) ? Mathf.Max(fallback, entry.StopRadius) : fallback;

    // =========================================================
    // Apply orders on simulation ticks. Old orders remain valid until their replacements arrive.
    public void Advance(float dt, int budget, StructureCombat structures)
    {
        while (budget-- > 0 && waiting.TryDequeue(out int id))
        {
            pending.Remove(id, out var command);
            if (!Controls(id)) continue;
            units.AutonomousMovement?.InterruptBrain(id, MovementExperiments.BrainWake.Command);
            units.CoreMovement?.ClearCoreInstruction(id);
            units.OpeningOrders?.Cancel(id);
            units.Target[id] = -1;
            structures?.SetTarget(id, null);
            units.MoveSpeed[id] = 0;
            units.Engagement?.Invalidate(id);
            if (command.Kind == LiveOrder.Auto) { active.Remove(id); continue; }
            Vector3 anchor = units.Position[id];
            active[id] = new Entry
            {
                Kind = command.Kind, Anchor = anchor, LastPosition = anchor, Route = command.Route,
                Offset = command.Offset, StopRadius = command.StopRadius,
                Target = command.Target, Structure = command.Structure
            };
        }

        expired.Clear();
        foreach (var (id, entry) in active)
        {
            if (!Controls(id) || (entry.Kind == LiveOrder.Focus && !FocusValid(entry)))
            {
                expired.Add(id);
                continue;
            }
            if (entry.Kind == LiveOrder.Bombard || (entry.Kind != LiveOrder.Focus && entry.Route == null)) continue;
            var position = units.Position[id];
            if (ObstacleField.Xz(position).DistanceSquaredTo(ObstacleField.Xz(entry.LastPosition)) > .25f)
            {
                entry.LastPosition = position;
                entry.Stalled = 0;
            }
            else if ((entry.Kind != LiveOrder.AttackMove || units.Target[id] < 0) &&
                entry.Kind != LiveOrder.Auto)
                entry.Stalled += dt;
            // Allow sustained legal fire. Progress or a shot resets the unreachable timeout.
            if (entry.Kind == LiveOrder.Focus && units.Cooldown[id] > 0f) entry.Stalled = 0;
            if (entry.Route?.ArrivalRadius > 0 && entry.Stalled >= 1.25f &&
                HorizontalDistance(position, entry.Route.Points[^1]) <= entry.Route.ArrivalRadius + 1f)
                expired.Add(id);
            else if (entry.Stalled >= 12f) expired.Add(id);
        }
        foreach (int id in expired) Clear(id, structures);
    }

    private bool FocusValid(Entry entry) => entry.Structure != null ? !entry.Structure.Destroyed :
        entry.Target >= 0 && entry.Target < units.Count && units.IsCombatant(entry.Target) &&
        units.Faction[entry.Target] != Factions.Blue && !units.IsAirborne(entry.Target);

    public bool OverridesStructure(int id, StructureCombat structures, ObstacleField sight,
        ObstacleField obstacles, int tick, ObstacleNavigation navigation)
    {
        if (!active.TryGetValue(id, out var entry)) return false;
        if (entry.Kind == LiveOrder.Focus && entry.Structure != null)
        {
            ref readonly var stats = ref units.Catalog[units.Type[id]];
            if (!structures.TryPrioritize(id, stats, entry.Structure, StructureCombat.Sight(stats, units, sight),
                obstacles, tick, navigation, true))
                structures.SetTarget(id, null);
        }
        else if (entry.Kind is LiveOrder.Halt or LiveOrder.Guard or LiveOrder.Return or LiveOrder.Counterattack or LiveOrder.AttackMove)
        {
            ref readonly var stats = ref units.Catalog[units.Type[id]];
            if (units.Target[id] < 0 && stats.TargetsStructures && stats.AgainstStructures(stats.Damage) > 0)
                structures.Acquire(id, stats, StructureCombat.Reach(stats), true, false, obstacles,
                    StructureCombat.Sight(stats, units, sight), tick);
            else structures.SetTarget(id, null);
        }
        return true;
    }

    public bool Acquire(int id, SpatialGrid grid, BenchmarkConfig config, ObstacleField sight, int tick)
    {
        if (!active.TryGetValue(id, out var entry)) return false;
        if (entry.Kind == LiveOrder.Focus)
        {
            units.Target[id] = entry.Target;
            return true;
        }
        if (TravellingSilently(entry.Kind) || entry.Kind == LiveOrder.Bombard) return true;
        ref readonly var stats = ref units.Catalog[units.Type[id]];
        float reach = stats.Ranged ? units.RangedReach(id, stats) :
            stats.MeleeAttackRadius + units.MaxFootprint;
        float radius = entry.Kind == LiveOrder.Halt ? reach : Mathf.Max(reach, 10);
        bool guard = entry.Kind is LiveOrder.Guard or LiveOrder.Return or LiveOrder.Counterattack;
        int target = stats.TargetsUnits ? grid.FindEnemy(units, id, grid.DetectionRadius(units, id, radius), config.QueryCandidateLimit, tick,
            StructureCombat.Sight(stats, units, sight), minimumRange: stats.MinimumFireRange,
            guardPost: guard ? entry.Anchor : null, guardRadius: radius) : -1;
        units.Target[id] = target;
        if (entry.Kind == LiveOrder.Counterattack)
        {
            if (target >= 0) entry.Contact = true;
            else if (entry.Contact) active.Remove(id);
        }
        return true;
    }

    private static bool TravellingSilently(LiveOrder? kind) =>
        kind is LiveOrder.Move or LiveOrder.Pincer or LiveOrder.StandGround or LiveOrder.GuardArea;
    public bool SuppressWeapons(int id) => TravellingSilently(Kind(id));
    public bool IsFocus(int id) => Kind(id) == LiveOrder.Focus;
    public bool Holding(int id) => Kind(id) == LiveOrder.Halt;

    // =========================================================
    // Supply a destination to shared obstacle navigation and movement.
    public bool TryGoal(int id, Vector3 position, out Vector3 goal, out bool final)
    {
        goal = default;
        final = true;
        if (!active.TryGetValue(id, out var entry)) return false;
        if (entry.Kind == LiveOrder.Bombard)
        {
            ref readonly var stats = ref units.Catalog[units.Type[id]];
            goal = entry.Route.Points[0];
            Vector2 delta = ObstacleField.Xz(goal - position);
            float distance = delta.Length();
            float min = stats.MinimumFireRange;
            float max = units.RangedReach(id, stats);
            if (distance >= min && distance <= max) { goal = position; return true; }
            Vector2 dir = distance > .001f ? delta / distance : Vector2.Right;
            float advance = distance > max ? distance - max * .96f : distance - min - .5f;
            goal = position + new Vector3(dir.X, 0, dir.Y) * advance;
            return true;
        }
        if (entry.Kind == LiveOrder.Return)
        {
            goal = entry.Anchor;
            return true;
        }
        if (entry.Route == null) return false;
        var route = entry.Route.Points;
        // Cluster orders need individual arrival radii at intermediate waypoints too,
        // otherwise a large army can jam around one exact point.
        float passingRadius = entry.Route.ArrivalRadius > 0 ? Mathf.Max(2f, entry.StopRadius) : 2f;
        while (entry.Leg + 1 < route.Length && HorizontalDistance(position, route[entry.Leg] + entry.Offset) <= passingRadius)
        {
            entry.Leg++;
            entry.Stalled = 0;
        }
        goal = route[entry.Leg] + entry.Offset;
        final = entry.Leg + 1 == route.Length;
        return true;
    }

    public void Arrive(int id)
    {
        if (!active.TryGetValue(id, out var entry) || entry.Route == null || entry.Kind == LiveOrder.Bombard) return;
        units.Engagement?.Invalidate(id);
        if (entry.Kind is LiveOrder.StandGround or LiveOrder.GuardArea)
        {
            entry.Anchor = units.OnTerrain(entry.Route.Points[^1] + entry.Offset);
            entry.Kind = entry.Kind == LiveOrder.StandGround ? LiveOrder.Halt : LiveOrder.Return;
            entry.Route = null;
            return;
        }
        active.Remove(id);
    }

    private void Clear(int id, StructureCombat structures)
    {
        units.Engagement?.Invalidate(id);
        active.Remove(id);
        units.Target[id] = -1;
        structures?.SetTarget(id, null);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b) =>
        ObstacleField.Xz(a).DistanceTo(ObstacleField.Xz(b));
}
