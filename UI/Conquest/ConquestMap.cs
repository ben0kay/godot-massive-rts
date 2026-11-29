// Draws the strategic continent and translates map input into territory and commander selections.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal partial class ConquestMap : Control
{
    private sealed record Shape(ConquestTerritory Territory, Vector2[] Polygon, Vector2[] Border);
    private readonly Shape[] shapes = ConquestWorld.Territories.Values.Select(territory =>
        new Shape(territory, territory.Outline.ToArray(), territory.Outline.Append(territory.Outline[0]).ToArray())).ToArray();
    private readonly HashSet<string> destinations = new();
    private ConquestCampaign campaign;
    private string selectedTerritory;
    private string selectedArmy;
    private float zoom = 1;
    private Vector2 pan;
    private bool dragging;

    public event Action<string> TerritorySelected;
    public event Action<string> ArmySelected;

    private float ScaleFactor => Mathf.Max(.01f,
        Mathf.Min(Size.X / ConquestWorld.Size.X, Size.Y / ConquestWorld.Size.Y) * zoom);
    private Vector2 Offset => (Size - ConquestWorld.Size * ScaleFactor) / 2 + pan;

    public override void _Ready()
    {
        ClipContents = true;
        MouseExited += () => dragging = false;
        Resized += ClampPan;
    }

    public void SetCampaign(ConquestCampaign value, string territoryId, string armyId)
    {
        campaign = value;
        selectedTerritory = territoryId;
        selectedArmy = armyId;
        destinations.Clear();
        if (armyId != null && value.Armies.TryGetValue(armyId, out var army))
            foreach (string neighbor in ConquestWorld.Territories[army.TerritoryId].Neighbors)
                if (value.MoveBlocked(armyId, neighbor) == null) destinations.Add(neighbor);
        QueueRedraw();
    }

    public void ResetView()
    {
        zoom = 1;
        pan = Vector2.Zero;
        QueueRedraw();
    }

    // =========================================================
    // Draw only on selection, state, viewport or camera changes.
    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("101d29"));
        for (int x = 24; x < Size.X; x += 32)
            for (int y = 24; y < Size.Y; y += 32)
                DrawCircle(new Vector2(x, y), 1, new Color("203241"));
        if (campaign == null) return;

        DrawSetTransform(Offset, 0, Vector2.One * ScaleFactor);
        Font font = ThemeDB.FallbackFont;
        foreach (var shape in shapes)
        {
            var territory = shape.Territory;
            var owner = campaign.Owners[territory.Id];
            Color fill = territory.Biome switch
            {
                ConquestBiome.Volcanic => new Color("58434a"),
                ConquestBiome.Woodland => new Color("314d43"),
                ConquestBiome.Wetlands => new Color("315358"),
                ConquestBiome.Highlands => new Color("4b5158"),
                _ => new Color("52513d")
            };
            if (owner != ConquestFaction.Neutral) fill = fill.Lerp(FactionColor(owner), .35f);
            bool reachable = destinations.Contains(territory.Id);
            if (reachable) fill = fill.Lightened(.12f);
            DrawColoredPolygon(shape.Polygon, fill);
        }
        foreach (var shape in shapes)
            DrawPolyline(shape.Border, new Color("101d29"), 3, true);

        foreach (var shape in shapes)
        {
            var territory = shape.Territory;
            bool pending = campaign.Pending?.TerritoryId == territory.Id;
            bool selected = selectedTerritory == territory.Id;
            if (selected || pending || destinations.Contains(territory.Id))
            {
                Color edge = pending ? new Color("ffb56c") : selected ? new Color("edf6fc") : new Color("82daca");
                DrawPolyline(shape.Border, edge, selected || pending ? 3 : 1.5f, true);
            }

            var center = territory.Center;
            string owner = campaign.Owners[territory.Id].ToString();
            if (campaign.SiteAt(territory.Id)?.Fabricator == true) owner += " · Fabricator";
            DrawString(font, center + new Vector2(-88, -10), territory.Name,
                HorizontalAlignment.Center, 176, 18, new Color("edf6fc"));
            DrawString(font, center + new Vector2(-88, 12), pending ? "Encounter pending" : owner,
                HorizontalAlignment.Center, 176, 13,
                pending ? new Color("ffcc96") : FactionColor(campaign.Owners[territory.Id]).Lightened(.35f));
        }
        foreach (var (army, point) in Markers())
        {
            Color edge = army.Id == selectedArmy ? Colors.White : FactionColor(army.Faction);
            DrawCircle(point, 14, new Color("111f2c"), antialiased: true);
            DrawArc(point, 13, 0, Mathf.Tau, 24, edge, 2, true);
            DrawColoredPolygon(new[] { point + new Vector2(0, -7), point + new Vector2(6, 0),
                point + new Vector2(0, 7), point + new Vector2(-6, 0) }, edge);
        }
    }

    private IEnumerable<(ConquestArmy Army, Vector2 Position)> Markers()
    {
        foreach (var group in campaign.Armies.Values.GroupBy(army => army.TerritoryId))
        {
            Vector2 center = ConquestWorld.Territories[group.Key].Center + new Vector2(0, 34);
            float x = -(group.Count() - 1) * 16;
            foreach (var army in group)
            {
                yield return (army, center + new Vector2(x, 0));
                x += 32;
            }
        }
    }

    internal static Color FactionColor(ConquestFaction faction) => faction switch
    {
        ConquestFaction.Blue => new Color("63b3f9"),
        ConquestFaction.Red => new Color("f17379"),
        _ => new Color("b5bcc9")
    };

    // =========================================================
    // Use the same camera transform for rendering, marker hits and polygon picking.
    public override void _GuiInput(InputEvent input)
    {
        if (campaign == null) return;
        if (input is InputEventMouseMotion motion && dragging)
        {
            pan += motion.Relative;
            ClampPan();
            AcceptEvent();
        }
        if (input is not InputEventMouseButton mouse) return;
        if (mouse.ButtonIndex is MouseButton.Right or MouseButton.Middle)
        {
            dragging = mouse.Pressed;
            AcceptEvent();
            return;
        }
        if (!mouse.Pressed) return;
        Vector2 worldPoint = (mouse.Position - Offset) / ScaleFactor;
        if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        {
            zoom = Mathf.Clamp(zoom * (mouse.ButtonIndex == MouseButton.WheelUp ? 1.15f : 1 / 1.15f), 1, 3.5f);
            pan += mouse.Position - (Offset + worldPoint * ScaleFactor);
            ClampPan();
            AcceptEvent();
        }
        else if (mouse.ButtonIndex == MouseButton.Left)
        {
            foreach (var (army, point) in Markers())
            {
                if (worldPoint.DistanceSquaredTo(point) > 14 * 14) continue;
                ArmySelected?.Invoke(army.Id);
                AcceptEvent();
                return;
            }
            foreach (var shape in shapes)
            {
                if (!Geometry2D.IsPointInPolygon(worldPoint, shape.Polygon)) continue;
                TerritorySelected?.Invoke(shape.Territory.Id);
                break;
            }
            AcceptEvent();
        }
    }

    private void ClampPan()
    {
        var limit = ((ConquestWorld.Size * ScaleFactor - Size) / 2).Max(Vector2.Zero);
        pan = pan.Clamp(-limit, limit);
        QueueRedraw();
    }
}
