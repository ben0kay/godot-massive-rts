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
            (selection.Count > 0 || config.LiveCommandIcons && units.LiveOrders?.Count > 0 || state().Drag.HasValue);
        if (active || hadContent) QueueRedraw();
        hadContent = active;
    }

    public override void _Draw()
    {
        var (drag, routes, running) = state();
        if (!running || units.LiveOrders == null) return;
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
                LiveOrder.Return => "↶", LiveOrder.Counterattack => "⇥", LiveOrder.Flank => "↪", LiveOrder.Pincer => "⇉",
                LiveOrder.Focus => "⊕", _ => ""
            };
            int size = Mathf.RoundToInt(12 * config.LiveCommandIconScale);
            DrawCircle(center, size * .52f, new Color("081929dd"));
            DrawString(ThemeDB.FallbackFont, center + new Vector2(-size * .36f, size * .33f), glyph,
                fontSize: size, modulate: Ink);
            drawn++;
        }
        if (units.LiveOrders.FocusPoint() is { } focus && TryProject(focus, out var mark))
        {
            DrawArc(mark, 12, 0, Mathf.Tau, 24, Ink, 2, true);
            DrawLine(mark - Vector2.Right * 17, mark + Vector2.Right * 17, Ink, 1, true);
            DrawLine(mark - Vector2.Up * 17, mark + Vector2.Up * 17, Ink, 1, true);
        }
    }

    private bool TryProject(Vector3 point, out Vector2 screen)
    {
        screen = camera.UnprojectPosition(point);
        return !camera.IsPositionBehind(point) && GetViewportRect().HasPoint(screen);
    }
}
