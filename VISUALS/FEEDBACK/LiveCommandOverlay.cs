// Draws selection, shared route previews and a capped set of order badges.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class LiveCommandOverlay : Node2D
{
    private readonly UnitState units;
    private readonly Camera3D camera;
    private readonly BenchmarkConfig config;
    private readonly HashSet<int> selection;
    private readonly Func<(Vector2? Drag, LiveTacticalOrders.Route[] Routes, bool Running)> state;
    private static readonly Color Ink = new("96e2ff");
    private bool hadContent;
    private readonly SelectedUnitRange selectedRange = new();
    internal Func<float> SelectionSeparationGap { get; set; }
    internal Func<int, StructureHealth> CurrentStructureTarget { get; set; }
    private Vector3 pingPoint;
    private ulong pingTime;
    private bool hasPing;
    private readonly Dictionary<(LiveTacticalOrders.Route Route, StructureHealth Structure, int Target, int Leg, LiveOrder Kind), (Vector3 From, Vector3 To, int Count, LiveOrder Kind)> lines = new();
    internal Action<LiveCommandOverlay> Gesture { get; set; }

    internal void Ping(Vector3 point)
    {
        pingPoint = point;
        pingTime = Time.GetTicksMsec();
        hasPing = true;
    }

    public LiveCommandOverlay(UnitState units, Camera3D camera, BenchmarkConfig config, HashSet<int> selection,
        Func<(Vector2?, LiveTacticalOrders.Route[], bool)> state)
    {
        this.units = units;
        this.camera = camera;
        this.config = config;
        this.selection = selection;
        this.state = state;
        ZIndex = 19;
    }

    public override void _Process(double delta)
    {
        var (_, _, running) = state();
        bool active = IsVisibleInTree() && running &&
            (hasPing || selection.Count > 0 || config.LiveCommandIcons && units.LiveOrders?.Count > 0 || state().Drag.HasValue);
        if (active || hadContent) QueueRedraw();
        hadContent = active;
    }

    public override void _Draw()
    {
        var (drag, routes, running) = state();
        if (!running || units.LiveOrders == null) return;
        if (selection.Count == 1)
            foreach (int id in selection)
                if (units.LiveOrders.Controls(id))
                {
                    selectedRange.Draw(this, camera, units, id, SelectionSeparationGap?.Invoke() ?? config.SeparationGap);
                    if (config.ShowSelectedCombatTarget) DrawCombatTarget(id);
                }
        if (drag.HasValue)
        {
            var rect = new Rect2(drag.Value, GetViewport().GetMousePosition() - drag.Value).Abs();
            DrawRect(rect, new Color(Ink, .12f));
            DrawRect(rect, Ink, false, 1.2f);
        }
        if (routes != null)
            foreach (var route in routes)
            {
                Vector2 from = camera.UnprojectPosition(route.Center);
                foreach (var point in route.Points)
                {
                    Vector2 end = camera.UnprojectPosition(point);
                    DrawDashedLine(from, end, Ink, 2, 8);
                    Vector2 forward = (end - from).Normalized();
                    DrawLine(end, end - forward * 9 + forward.Orthogonal() * 4, Ink, 2, true);
                    DrawLine(end, end - forward * 9 - forward.Orthogonal() * 4, Ink, 2, true);
                    from = end;
                }
            }
        DrawOrderLines();
        if (hasPing)
        {
            float age = (Time.GetTicksMsec() - pingTime) / 1000f;
            if (age >= 1f) hasPing = false;
            else DrawGroundRing(pingPoint, .65f + age * 3, new Color(Colors.White, 1 - age));
        }
        Gesture?.Invoke(this);
        int limit = config.LiveCommandIconLimit;
        int selected = 0, checkedCount = 0;
        foreach (int id in selection)
        {
            if (++checkedCount > limit * 8 || selected >= limit) break;
            if (!units.LiveOrders.Controls(id) || !TryProject(units.Position[id], out var center)) continue;
            DrawArc(center, 7, 0, Mathf.Tau, 14, new Color(Ink, .72f), 1, true);
            selected++;
        }
        if (!config.LiveCommandIcons) return;
        int drawn = 0;
        checkedCount = 0;
        foreach (int id in units.LiveOrders.Members)
        {
            if (++checkedCount > limit * 8 || drawn >= limit) break;
            if (!units.LiveOrders.Controls(id)) continue;
            var anchor = units.Position[id] + Vector3.Up * (units.Catalog[units.Type[id]].Height + .45f);
            if (!TryProject(anchor, out var center)) continue;
            center += Vector2.Right * 9;
            string glyph = units.LiveOrders.Kind(id) switch
            {
                LiveOrder.Move => "↑", LiveOrder.AttackMove => "↗", LiveOrder.Halt => "■", LiveOrder.Guard => "◇",
                LiveOrder.Return => "↶", LiveOrder.Counterattack => "⇥", LiveOrder.Pincer => "⇉",
                LiveOrder.Focus => "⊕", LiveOrder.Bombard => "◎", LiveOrder.StandGround => "▣",
                LiveOrder.GuardArea => "◈", _ => ""
            };
            int size = Mathf.RoundToInt(12 * config.LiveCommandIconScale);
            DrawCircle(center, size * .52f, new Color("081929dd"));
            DrawString(ThemeDB.FallbackFont, center + new Vector2(-size * .36f, size * .33f), glyph,
                fontSize: size, modulate: Ink);
            drawn++;
        }
    }

    // =========================================================
    // Show the selected unit's acquired primary target, not a new search or a firing prediction.
    private void DrawCombatTarget(int id)
    {
        if (!units.IsCombatant(id) || units.LiveOrders.SuppressWeapons(id) || units.LiveOrders.Kind(id) == LiveOrder.Bombard) return;
        Vector3 origin = units.Position[id] + Vector3.Up * (units.Catalog[units.Type[id]].Height * .55f);
        Vector3 destination;
        var structure = CurrentStructureTarget?.Invoke(id);
        int target = units.Target[id];
        if (structure?.Destroyed == false && structure.Faction != units.Faction[id])
        {
            Vector2 center = (structure.Area.Min + structure.Area.Max) * .5f;
            destination = units.OnTerrain(new Vector3(center.X, 0, center.Y)) + Vector3.Up;
        }
        else
        {
            structure = null;
            if (target < 0 || target >= units.Count || !units.IsCombatant(target) ||
                units.Faction[target] == units.Faction[id]) return;
            destination = units.Position[target] + Vector3.Up * (units.Catalog[units.Type[target]].Height * .55f);
        }
        // An explicit Focus order already draws a red line to the same target.
        if (units.LiveOrders.IsFocus(id) &&
            units.LiveOrders.Feedback(id, out var focus, out _, out var kind, out _) && kind == LiveOrder.Focus &&
            (structure != null ? focus.Structure == structure : focus.Structure == null && focus.Target == target)) return;
        if (camera.IsPositionBehind(origin) || camera.IsPositionBehind(destination)) return;
        Vector2 from = camera.UnprojectPosition(origin), to = camera.UnprojectPosition(destination);
        Color color = new(1f, .30f, .30f, .85f);
        DrawDashedLine(from, to, new Color(color, .55f), 1.5f, 7f);
        Vector2 delta = to - from;
        if (delta.LengthSquared() > 100f)
        {
            Vector2 forward = delta.Normalized(), side = forward.Orthogonal();
            Vector2 tip = to - forward * 8f;
            DrawLine(tip - forward * 10f + side * 5f, tip, color, 2f, true);
            DrawLine(tip - forward * 10f - side * 5f, tip, color, 2f, true);
            DrawDirectionArrow(from, to, color, (Time.GetTicksMsec() % 1500UL) / 1500f);
        }
        DrawArc(to, 8f, 0f, Mathf.Tau, 20, color, 1.3f, true);
    }

    // =========================================================
    // Average sampled soldiers by their shared route or authoritative target.
    private void DrawOrderLines()
    {
        lines.Clear();
        int inspected = 0;
        foreach (int id in selection)
        {
            if (++inspected > 1024) break;
            if (!units.LiveOrders.Controls(id) || !units.LiveOrders.Feedback(id, out var group, out var target, out var kind, out int leg))
                continue;
            var key = (group.Route, group.Structure, group.Target, leg, kind);
            if (!lines.TryGetValue(key, out var line) && lines.Count >= 16) continue;
            lines[key] = (line.From + units.Position[id] + Vector3.Up * .4f, line.To + target, line.Count + 1, kind);
        }
        ulong now = Time.GetTicksMsec();
        float pulse = .55f + .27f * Mathf.Sin(now * .008f);
        float directionPhase = (now % 1500UL) / 1500f;
        foreach (var (key, line) in lines)
        {
            Vector3 origin = line.From / line.Count;
            Vector3 destination = line.To / line.Count;
            if (camera.IsPositionBehind(origin) || camera.IsPositionBehind(destination)) continue;
            Vector2 from = camera.UnprojectPosition(origin), to = camera.UnprojectPosition(destination);
            bool focus = line.Kind == LiveOrder.Focus;
            Color color = OrderColor(line.Kind, pulse);
            DrawOrderSegment(from, to, color, line.Kind, line.Count > 1 ? 2 : 1);
            DrawDirectionArrow(from, to, color, directionPhase);
            if (key.Route is { } route && route.Points.Length > 1)
            {
                Vector3 offset = destination - route.Points[key.Leg];
                DrawWaypoint(to, key.Leg + 1, color);
                for (int i = key.Leg + 1; i < route.Points.Length; i++)
                {
                    Vector3 point = route.Points[i] + offset;
                    if (camera.IsPositionBehind(point)) break;
                    Vector2 next = camera.UnprojectPosition(point);
                    DrawOrderSegment(to, next, color, line.Kind, 1);
                    DrawWaypoint(next, i + 1, color);
                    to = next;
                }
            }
            if (focus)
            {
                DrawArc(to, 9, 0, Mathf.Tau, 20, color, 1.4f, true);
                DrawLine(to - Vector2.Right * 12, to + Vector2.Right * 12, color, 1, true);
                DrawLine(to - Vector2.Up * 12, to + Vector2.Up * 12, color, 1, true);
            }
            else if (line.Kind == LiveOrder.Bombard)
                DrawGroundRing(destination, 2.7f, new Color("ffc57b"));
        }
    }

    private static Color OrderColor(LiveOrder kind, float pulse) => kind switch
    {
        LiveOrder.Focus => new Color(1f, .28f, .3f, pulse),
        LiveOrder.AttackMove => new Color(.98f, .68f, .30f, .55f),
        LiveOrder.Pincer => new Color(.36f, .78f, .88f, .55f),
        LiveOrder.GuardArea or LiveOrder.Return => new Color(.46f, .80f, .56f, .52f),
        LiveOrder.StandGround => new Color(.70f, .76f, .95f, .50f),
        LiveOrder.Bombard => new Color(1f, .53f, .29f, .55f),
        _ => new Color(.85f, .90f, .96f, .42f)
    };

    private void DrawOrderSegment(Vector2 from, Vector2 to, Color color, LiveOrder kind, float width)
    {
        if (kind is LiveOrder.AttackMove or LiveOrder.Pincer or LiveOrder.GuardArea or LiveOrder.Return or LiveOrder.Bombard)
            DrawDashedLine(from, to, color, width, 8f);
        else DrawLine(from, to, color, width, true);
    }

    private void DrawWaypoint(Vector2 point, int number, Color color)
    {
        if (!GetViewportRect().HasPoint(point)) return;
        DrawCircle(point, 9, new Color("102333dd"), antialiased: true);
        DrawArc(point, 9, 0, Mathf.Tau, 16, new Color(color, .8f), 1, true);
        string text = number.ToString();
        var font = ThemeDB.FallbackFont;
        float width = font.GetStringSize(text, fontSize: 10).X;
        DrawString(font, point + new Vector2(-width * .5f, 4), text, fontSize: 10, modulate: new Color(color, .9f));
    }

    // One faint travelling chevron per existing shared line, not per unit.
    private void DrawDirectionArrow(Vector2 from, Vector2 to, Color color, float phase)
    {
        Vector2 delta = to - from;
        float distance = delta.Length();
        if (distance < 14f) return;
        Vector2 forward = delta / distance;
        Vector2 side = forward.Orthogonal();
        float length = Mathf.Min(12f, distance * .25f);
        float width = length * .48f;
        Vector2 tip = from.Lerp(to, phase);
        // Fade at the ends so the repeated animation never visibly jumps back.
        float envelope = Mathf.SmoothStep(0f, .12f, phase) *
            (1f - Mathf.SmoothStep(.85f, 1f, phase));
        Color tint = new(color, .46f * envelope);
        Vector2 back = tip - forward * length;
        DrawLine(back + side * width, tip, tint, 1.6f, true);
        DrawLine(back - side * width, tip, tint, 1.6f, true);
    }

    internal void DrawGroundRing(Vector3 center, float radius, Color color)
    {
        if (camera.IsPositionBehind(center)) return;
        Vector2 previous = GroundPoint(0);
        for (int i = 1; i <= 16; i++)
        {
            Vector2 next = GroundPoint(i * Mathf.Tau / 16);
            DrawLine(previous, next, color, 1.2f, true);
            previous = next;
        }

        Vector2 GroundPoint(float angle)
        {
            Vector3 point = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            return camera.UnprojectPosition(units.OnTerrain(point) + Vector3.Up * .09f);
        }
    }

    internal void DrawRadial(Vector2 center, string[] labels, int selected, Func<int, string> disabled, string hint)
    {
        DrawCircle(center, 118, new Color("091928ee"), antialiased: true);
        DrawArc(center, 118, 0, Mathf.Tau, 60, Ink, 1.5f, true);
        DrawCircle(center, 27, new Color("172e44"));
        var font = ThemeDB.FallbackFont;
        const int size = 12;
        for (int i = 0; i < labels.Length; i++)
        {
            float angle = -Mathf.Pi / 2 + i * Mathf.Tau / labels.Length;
            float half = Mathf.Pi / labels.Length;
            Vector2 divider = new(Mathf.Cos(angle + half), Mathf.Sin(angle + half));
            DrawLine(center + divider * 27, center + divider * 118, new Color(Ink, .24f), 1, true);
            Color tint = disabled(i) != null ? new Color("7990a2") : i == selected ? Colors.White : Ink;
            if (i == selected)
                DrawArc(center, 112, angle - half + .04f, angle + half - .04f, 18, tint, 4, true);
            Vector2 place = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 75;
            float width = font.GetStringSize(labels[i], fontSize: size).X;
            DrawString(font, place + new Vector2(-width / 2, 4), labels[i], fontSize: size, modulate: tint);
        }
        float textWidth = font.GetStringSize(hint, fontSize: size).X;
        Vector2 tip = center + new Vector2(-textWidth / 2, 128);
        DrawRect(new Rect2(tip - new Vector2(7, 0), new Vector2(textWidth + 14, 22)), new Color("091928ee"));
        DrawString(font, tip + Vector2.Down * 15, hint, fontSize: size, modulate: Colors.White);
    }

    private bool TryProject(Vector3 point, out Vector2 screen)
    {
        screen = camera.UnprojectPosition(point);
        return !camera.IsPositionBehind(point) && GetViewportRect().HasPoint(screen);
    }
}
