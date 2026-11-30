// One bounded screen-space overlay for close-zoom projectile health damage.
using System.Globalization;
using Godot;

namespace MassiveRts;

internal sealed partial class DamageNumberRenderer : Node2D
{
    internal const float MaximumZoomSize = 40f;
    private const float Lifetime = .65f;
    private const int Capacity = 64, FrameLimit = 16, FontSize = 14;
    private const float TextWidth = 96f;
    private static readonly Color Ink = new("#ff5858");
    private static readonly Color Outline = new("#231517");
    private readonly record struct Indicator(Vector3 Anchor, string Text, float Age);
    private readonly Indicator[] active = new Indicator[Capacity];
    private Camera3D camera;
    private Font font;
    private Rect2 screen;
    private int count, accepted;
    private bool accepting;

    internal void Initialize(Camera3D view)
    {
        camera = view;
        font = ThemeDB.FallbackFont;
        SetProcess(false);
    }

    private bool CloseZoom => camera != null && camera.Projection == Camera3D.ProjectionType.Orthogonal &&
        camera.Size <= MaximumZoomSize;

    // Called once by the arena before its fixed simulation steps. Pausing freezes
    // age, but existing indicators still reproject when the camera pans.
    internal bool BeginFrame(float delta, bool enabled, bool paused, bool inBattle)
    {
        accepted = 0;
        if (!enabled || !inBattle || !CloseZoom)
        {
            Clear();
            return false;
        }
        screen = GetViewportRect();
        accepting = !paused;
        if (count == 0) return accepting;
        if (!paused)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                var item = active[i] with { Age = active[i].Age + Mathf.Max(0f, delta) };
                if (item.Age >= Lifetime)
                {
                    active[i] = active[--count];
                    active[count] = default;
                }
                else active[i] = item;
            }
        }
        QueueRedraw();
        return accepting;
    }

    // Reject requests before projection/formatting when the frame or pool is full.
    internal void Emit(Vector3 world, float damage)
    {
        if (!accepting || accepted >= FrameLimit || count >= Capacity ||
            !float.IsFinite(damage) || damage <= 0f) return;
        Vector3 anchor = world + Vector3.Up * .18f;
        if (camera.IsPositionBehind(anchor) || !screen.HasPoint(camera.UnprojectPosition(anchor))) return;
        string text = damage >= 1f
            ? "-" + Mathf.Round(damage).ToString("0", CultureInfo.InvariantCulture)
            : damage < .1f ? "-<0.1" : "-" + damage.ToString("0.0", CultureInfo.InvariantCulture);
        active[count++] = new Indicator(anchor, text, 0f);
        accepted++;
        if (count == 1) QueueRedraw();
    }

    internal void Clear()
    {
        accepting = false;
        accepted = 0;
        if (count == 0) return;
        System.Array.Clear(active, 0, count);
        count = 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Camera interpolation can cross the threshold after the arena's frame gate.
        if (count == 0 || font == null || !CloseZoom) return;
        Rect2 viewport = GetViewportRect();
        for (int i = 0; i < count; i++)
        {
            var item = active[i];
            if (camera.IsPositionBehind(item.Anchor)) continue;
            Vector2 point = camera.UnprojectPosition(item.Anchor);
            if (!viewport.HasPoint(point)) continue;
            float t = Mathf.Clamp(item.Age / Lifetime, 0f, 1f);
            Vector2 baseline = point + new Vector2(-TextWidth * .5f, -8f - 22f * t);
            float alpha = 1f - Mathf.SmoothStep(.32f, 1f, t);
            var edge = new Color(Outline.R, Outline.G, Outline.B, alpha);
            var ink = new Color(Ink.R, Ink.G, Ink.B, alpha);
            DrawStringOutline(font, baseline, item.Text, HorizontalAlignment.Center, TextWidth, FontSize, 2, edge);
            DrawString(font, baseline, item.Text, HorizontalAlignment.Center, TextWidth, FontSize, ink);
        }
    }
}
