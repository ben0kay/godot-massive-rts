// Draws a reusable, pannable graph of linked hexagons with host-supplied details.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class ProgressionGraph : Control
{
    internal sealed record Vertex(string Id, string Title, string Caption, Vector2 Position, Color Color);
    internal sealed record Link(string From, string To);
    private const float Radius = 78f;
    private const float MinZoom = .55f;
    private const float MaxZoom = 1.45f;
    private readonly Vertex[] vertices;
    private readonly (Vertex From, Vertex To)[] links;
    private readonly int initialIndex;
    private readonly Vector2 min, max;
    private Vector2 origin, pressPosition;
    private float zoom = 1f;
    private int selected = -1;
    private bool positioned, pressed, dragging;

    internal event Action<string> SelectionChanged;

    public ProgressionGraph(Vertex[] vertices, IEnumerable<Link> links, int initialIndex)
    {
        this.vertices = vertices;
        this.initialIndex = initialIndex;
        var byId = vertices.ToDictionary(vertex => vertex.Id, StringComparer.Ordinal);
        this.links = links.Select(link => (byId[link.From], byId[link.To])).ToArray();
        if (vertices.Length > 0)
        {
            min = new Vector2(vertices.Min(v => v.Position.X), vertices.Min(v => v.Position.Y));
            max = new Vector2(vertices.Max(v => v.Position.X), vertices.Max(v => v.Position.Y));
        }
        ClipContents = true;
        FocusMode = FocusModeEnum.All;
        Resized += Fit;
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree()) return;
            pressed = dragging = false;
            Select(-1);
        };
    }

    internal Rect2 SelectedBounds => selected < 0 ? default :
        new Rect2(origin + vertices[selected].Position * zoom - Vector2.One * (Radius * zoom),
            Vector2.One * (Radius * zoom * 2f));

    private void Fit()
    {
        if (Size.X <= 1 || Size.Y <= 1 || vertices.Length == 0) return;
        if (!positioned)
        {
            origin = Size * .5f - vertices[Math.Max(0, initialIndex)].Position;
            positioned = true;
        }
        ClampOrigin();
        QueueRedraw();
    }

    private void ClampOrigin()
    {
        var center = Size * .5f;
        origin = origin.Clamp(center - max * zoom - Vector2.One * Radius,
            center - min * zoom + Vector2.One * Radius);
    }

    public override void _Draw()
    {
        if (vertices.Length == 0) return;
        var font = GetThemeDefaultFont();
        foreach (var (from, to) in links)
        {
            var start = origin + from.Position * zoom;
            var end = origin + to.Position * zoom;
            DrawLine(start, end, to.Color.Darkened(.38f), 3f * zoom, true);
        }
        for (int i = 0; i < vertices.Length; i++)
        {
            var vertex = vertices[i];
            var center = origin + vertex.Position * zoom;
            var points = new Vector2[7];
            for (int corner = 0; corner < 6; corner++)
                points[corner] = center + Vector2.Right.Rotated(corner * Mathf.Tau / 6f) * (Radius * zoom);
            points[6] = points[0];
            DrawColoredPolygon(points[..6], vertex.Color.Darkened(i == selected ? .64f : .85f));
            DrawPolyline(points, i == selected ? vertex.Color.Lightened(.45f) : vertex.Color,
                (i == selected ? 3f : 2f) * zoom, true);
            DrawLabel(font, center, vertex.Caption, -12f, vertex.Color, 14);
            DrawLabel(font, center, vertex.Title, 12f, Colors.White, 15);
        }
        if (HasFocus()) DrawRect(new Rect2(Vector2.Zero, Size), vertices[0].Color, false, 1);
    }

    private void DrawLabel(Font font, Vector2 center, string label, float y, Color color, int size)
    {
        float width = 120f * zoom;
        int fontSize = Mathf.RoundToInt(size * zoom);
        DrawString(font, center + new Vector2(-width * .5f, y * zoom), label,
            HorizontalAlignment.Center, width, fontSize, color);
    }

    private int Hit(Vector2 position)
    {
        var point = (position - origin) / zoom;
        for (int i = 0; i < vertices.Length; i++)
        {
            var offset = (point - vertices[i].Position).Abs();
            if (offset.Y <= Radius * .8660254f && offset.X + offset.Y / Mathf.Sqrt(3f) <= Radius)
                return i;
        }
        return -1;
    }

    private void Select(int index)
    {
        if (selected == index) return;
        selected = index;
        SelectionChanged?.Invoke(index < 0 ? null : vertices[index].Id);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (vertices.Length == 0) return;
        if (input is InputEventMouseButton button)
        {
            if (button.Pressed && button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                var anchor = (button.Position - origin) / zoom;
                zoom = Mathf.Clamp(zoom * (button.ButtonIndex == MouseButton.WheelUp ? 1.12f : 1f / 1.12f),
                    MinZoom, MaxZoom);
                origin = button.Position - anchor * zoom;
                ClampOrigin();
                Select(-1);
                QueueRedraw();
                AcceptEvent();
            }
            else if (button.ButtonIndex == MouseButton.Left)
            {
                pressed = button.Pressed;
                if (pressed)
                {
                    GrabFocus();
                    pressPosition = button.Position;
                }
                else
                {
                    if (!dragging) Select(Hit(button.Position));
                    dragging = false;
                }
                AcceptEvent();
            }
        }
        else if (input is InputEventMouseMotion motion)
        {
            if (pressed && (dragging || pressPosition.DistanceSquaredTo(motion.Position) > 25f))
            {
                dragging = true;
                Select(-1);
                origin += motion.Relative;
                ClampOrigin();
                QueueRedraw();
            }
            else if (!pressed)
            {
                int index = Hit(motion.Position);
                if (index >= 0) Select(index);
            }
        }
        else if (input.IsActionPressed("ui_left") || input.IsActionPressed("ui_right") ||
            input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down"))
        {
            int step = input.IsActionPressed("ui_right") || input.IsActionPressed("ui_down") ? 1 : -1;
            int index = selected < 0 ? Math.Max(0, initialIndex) : Mathf.Clamp(selected + step, 0, vertices.Length - 1);
            origin = Size * .5f - vertices[index].Position * zoom;
            Select(index);
            QueueRedraw();
            AcceptEvent();
        }
        else if (input.IsActionPressed("ui_accept"))
        {
            Select(selected < 0 ? Math.Max(0, initialIndex) : selected);
            AcceptEvent();
        }
    }
}
