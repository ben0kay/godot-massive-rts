// Stores battle-local tactical orders and feeds the existing targeting and movement passes.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal enum LiveOrder { Move, AttackMove, Halt, Guard, Return, Counterattack, Flank, Pincer, Focus, Auto }

internal sealed class LiveTacticalOrders
{
    internal sealed record Route(Vector3[] Points, Vector3 Center);
    private sealed class Entry
    {
        public LiveOrder Kind;
        public Route Route;
        public Vector3 Anchor, Offset, LastPosition;
        public int Leg, Target = -1;
        public StructureHealth Structure;
        public float Stalled;
        public bool Contact;
    }

    private readonly UnitState units;
    private readonly Dictionary<int, Entry> active = new();
    private readonly Queue<int> waiting = new();
    private readonly Dictionary<int, (LiveOrder Kind, Route Route, int Target, StructureHealth Structure, Vector3 Offset)> pending = new();
    private int lastFocus = -1;
    private StructureHealth lastStructure;
    private readonly List<int> expired = new();
    public IEnumerable<int> Members => active.Keys;
    public LiveOrder? Kind(int id) => active.TryGetValue(id, out var entry) ? entry.Kind : null;

    public LiveTacticalOrders(UnitState units) => this.units = units;

    public bool Controls(int id) => units.Faction[id] == Factions.Blue && units.IsCombatant(id) && !units.IsAirborne(id);

    public int Count => active.Count;

    public void Queue(int id, LiveOrder kind, Route route, int target, StructureHealth structure)
    {
        if (!pending.ContainsKey(id)) waiting.Enqueue(id);
        Vector3 offset = route == null ? Vector3.Zero : (units.Position[id] - route.Center) * .72f;
        offset.Y = 0;
        pending[id] = (kind, route, target, structure, offset);
        if (kind != LiveOrder.Focus) return;
        lastFocus = target;
        lastStructure = structure;
    }

    public Vector3? FocusPoint()
    {
        if (lastStructure?.Destroyed == false)
        {
            Vector2 point = (lastStructure.Area.Min + lastStructure.Area.Max) / 2;
            return units.OnTerrain(new Vector3(point.X, 0, point.Y)) + Vector3.Up * 2;
        }
        return lastFocus >= 0 && units.IsCombatant(lastFocus)
            ? units.Position[lastFocus] + Vector3.Up * units.Catalog[units.Type[lastFocus]].Height : null;
    }

    // =========================================================
    // Apply orders on simulation ticks. Old orders remain valid until their replacements arrive.
    public void Advance(float dt, int budget, StructureCombat structures)
    {
        while (budget-- > 0 && waiting.TryDequeue(out int id))
        {
            pending.Remove(id, out var command);
            if (!Controls(id)) continue;
            units.OpeningOrders?.Cancel(id);
            units.Target[id] = -1;
            structures?.SetTarget(id, null);
            units.MoveSpeed[id] = 0;
            if (command.Kind == LiveOrder.Auto) { active.Remove(id); continue; }
            Vector3 anchor = units.Position[id];
            active[id] = new Entry
            {
                Kind = command.Kind, Anchor = anchor, LastPosition = anchor, Route = command.Route,
                Offset = command.Offset,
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
            if (entry.Kind != LiveOrder.Focus && entry.Route == null) continue;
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
            if (entry.Stalled >= 12f) expired.Add(id);
        }
        foreach (int id in expired) Clear(id, structures);
        if (lastFocus >= 0 || lastStructure != null)
        {
            bool focusing = false;
            foreach (var entry in active.Values)
                if (entry.Kind == LiveOrder.Focus && entry.Target == lastFocus && entry.Structure == lastStructure)
                { focusing = true; break; }
            if (!focusing && waiting.Count == 0) { lastFocus = -1; lastStructure = null; }
        }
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
        if (entry.Kind is LiveOrder.Move or LiveOrder.Flank or LiveOrder.Pincer) return true;
        ref readonly var stats = ref units.Catalog[units.Type[id]];
        float reach = stats.Ranged ? units.RangedReach(id, stats) :
            stats.MeleeAttackRadius + units.MaxFootprint;
        float radius = entry.Kind == LiveOrder.Halt ? reach : Mathf.Max(reach, 10);
        bool guard = entry.Kind is LiveOrder.Guard or LiveOrder.Return or LiveOrder.Counterattack;
        int target = stats.TargetsUnits ? grid.FindEnemy(units, id, radius, config.QueryCandidateLimit, tick,
            stats.DirectFire(units.Catalog.Projectiles) ? sight : null, minimumRange: stats.MinimumFireRange,
            guardPost: guard ? entry.Anchor : null, guardRadius: radius) : -1;
        units.Target[id] = target;
        if (entry.Kind == LiveOrder.Counterattack)
        {
            if (target >= 0) entry.Contact = true;
            else if (entry.Contact) active.Remove(id);
        }
        return true;
    }

    public bool SuppressWeapons(int id) => Kind(id) is LiveOrder.Move or LiveOrder.Flank or LiveOrder.Pincer;
    public bool IsFocus(int id) => Kind(id) == LiveOrder.Focus;
    public bool Holding(int id) => Kind(id) == LiveOrder.Halt;

    // =========================================================
    // Supply a destination to shared obstacle navigation and movement.
    public bool TryGoal(int id, Vector3 position, out Vector3 goal, out bool final)
    {
        goal = default;
        final = true;
        if (!active.TryGetValue(id, out var entry)) return false;
        if (entry.Kind == LiveOrder.Return)
        {
            goal = entry.Anchor;
            return true;
        }
        if (entry.Route == null) return false;
        var route = entry.Route.Points;
        while (entry.Leg + 1 < route.Length && HorizontalDistance(position, route[entry.Leg] + entry.Offset) <= 2f)
            entry.Leg++;
        goal = route[entry.Leg] + entry.Offset;
        final = entry.Leg + 1 == route.Length;
        return true;
    }

    public void Arrive(int id)
    {
        if (active.TryGetValue(id, out var entry) && entry.Route != null) active.Remove(id);
    }

    private void Clear(int id, StructureCombat structures)
    {
        active.Remove(id);
        units.Target[id] = -1;
        structures?.SetTarget(id, null);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b) =>
        ObstacleField.Xz(a).DistanceTo(ObstacleField.Xz(b));
}
