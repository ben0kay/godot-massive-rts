// Decorative, non-authoritative strategic graphic for the Campaign HQ dashboard.
using Godot;

namespace MassiveRts;

internal sealed partial class CampaignOverviewArt : Control
{
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public override void _Draw()
    {
        var accent = SciFiUIConfig.Current.BorderColor;
        var center = Size * new Vector2(.5f, .56f);
        float radius = Mathf.Min(Size.X * .38f, Size.Y * .43f);
        if (radius <= 0) return;
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("081522"));
        DrawCircle(center, radius, new Color("102b3b"));
        for (int i = 1; i <= 3; i++)
        {
            float y = radius * (i - 2) * .45f;
            float half = Mathf.Sqrt(radius * radius - y * y);
            DrawLine(center + new Vector2(-half, y), center + new Vector2(half, y), new Color(accent, .25f));
        }
        for (int i = 1; i <= 3; i++)
        {
            float width = radius * i / 3f;
            var points = new Vector2[65];
            for (int j = 0; j < points.Length; j++)
            {
                float angle = Mathf.Tau * j / 64f;
                points[j] = center + new Vector2(Mathf.Cos(angle) * width, Mathf.Sin(angle) * radius);
            }
            DrawPolyline(points, new Color(accent, .35f), 1f, true);
        }
        DrawArc(center, radius + 8, 0, Mathf.Tau, 96, new Color(accent, .65f), 2f, true);
        DrawLine(new Vector2(12, center.Y), center - new Vector2(radius + 12, 0), new Color(accent, .4f));
        DrawLine(center + new Vector2(radius + 12, 0), new Vector2(Size.X - 12, center.Y), new Color(accent, .4f));
    }
}
