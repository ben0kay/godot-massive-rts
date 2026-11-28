// Draws retreat and veteran insignia in one overlay, using only units with badges.
using Godot;

namespace MassiveRts;

internal sealed partial class BattleBadges : Node2D
{
    private const int VisibleLimit = 256;
    private static readonly Color VeteranInk = new("f4d98e");
    private static readonly Color RetreatInk = new("ffc475");
    private static readonly Vector2[] Star = BuildStar();
    private UnitState units;
    private Camera3D camera;
    private bool wasActive;

    internal void Initialize(UnitState state, Camera3D view)
    {
        units = state;
        camera = view;
        SetProcess(true);
        ZIndex = 20;
    }

    public override void _Process(double delta)
    {
        bool active = units.BattleBadgeIds.Count > 0;
        if (active || wasActive) QueueRedraw();
        wasActive = active;
    }

    public override void _Draw()
    {
        if (units == null) return;
        Rect2 screen = GetViewportRect();
        int drawn = 0, checkedCount = 0;
        foreach (int id in units.BattleBadgeIds)
        {
            if (++checkedCount > VisibleLimit * 8) break;
            if (units.Faction[id] != Factions.Blue && units.InDenseForest(units.Position[id])) continue;
            ref readonly var type = ref units.Catalog[units.Type[id]];
            Vector3 anchor = units.Position[id] + Vector3.Up * (type.Height + .35f);
            if (camera.IsPositionBehind(anchor)) continue;
            Vector2 center = camera.UnprojectPosition(anchor) - Vector2.Down * 5f;
            if (!screen.HasPoint(center)) continue;

            if (units.IsRetreating(id))
            {
                DrawCircle(center, 5.5f, new Color(.08f, .06f, .02f, .82f));
                DrawLine(center - Vector2.Down * 3f, center + Vector2.Down, RetreatInk, 1.5f, true);
                DrawCircle(center + Vector2.Down * 3f, .8f, RetreatInk, antialiased: true);
            }
            else
            {
                float glow = units.PromotionGlow(id);
                if (glow > 0f)
                    DrawArc(center, 6f + (1f - glow) * 7f, 0f, Mathf.Tau, 12,
                        new Color(.46f, .86f, 1f, glow * .6f), 1f, true);
                int rank = units.VeteranRank(id);
                bool stars = rank > 5;
                int count = stars ? rank - 5 : rank;
                float spacing = stars ? 8f : 6f;
                for (int n = 0; n < count; n++)
                {
                    Vector2 mark = stars ? center + Vector2.Right * ((n - (count - 1) * .5f) * spacing)
                        : center + Vector2.Up * (n * 4f);
                    if (stars)
                    {
                        for (int point = 0; point < Star.Length; point++)
                            DrawLine(mark + Star[point], mark + Star[(point + 1) % Star.Length], VeteranInk, 1.2f, true);
                    }
                    else
                    {
                        DrawLine(mark + new Vector2(-2, 1), mark + new Vector2(0, -2), VeteranInk, 1.4f, true);
                        DrawLine(mark + new Vector2(0, -2), mark + new Vector2(2, 1), VeteranInk, 1.4f, true);
                    }
                }
            }
            if (++drawn >= VisibleLimit) break;
        }
    }

    private static Vector2[] BuildStar()
    {
        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
            points[i] = Vector2.Up.Rotated(i * Mathf.Tau / points.Length) * (i % 2 == 0 ? 3.5f : 1.55f);
        return points;
    }
}
