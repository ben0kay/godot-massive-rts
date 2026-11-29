// Presents an immutable casualty report over the cached tactical terrain.
using Godot;

namespace MassiveRts;

internal sealed partial class MissionBattlefieldView : VBoxContainer
{
    private readonly OptionButton filter = new() { FocusMode = FocusModeEnum.None };
    private readonly TextureRect terrain = new(), overlay = new();
    private readonly Label totals = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
    private BattleCasualties.Report report;
    private bool dirty;
    internal bool HasReport => report != null;

    internal MissionBattlefieldView()
    {
        var header = new HBoxContainer();
        AddChild(header);
        header.AddChild(TacticalHudStyle.Label("Casualty distribution", 14, TacticalHudStyle.Text));
        header.AddChild(filter);
        filter.ItemSelected += _ => { dirty = true; RefreshMap(); };
        terrain.CustomMinimumSize = new Vector2(360, 360);
        terrain.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        terrain.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        terrain.StretchMode = TextureRect.StretchModeEnum.Scale;
        terrain.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(terrain);
        overlay.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        overlay.TextureFilter = TextureFilterEnum.Linear;
        overlay.MouseFilter = MouseFilterEnum.Ignore;
        terrain.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(totals);
    }

    internal void LoadReport(BattleCasualties.Report value)
    {
        report = value;
        dirty = true;
        terrain.Texture = value?.Terrain;
        overlay.Texture = null;
        filter.Clear();
        if (value == null) return;
        filter.AddItem("All casualties", 0);
        foreach (byte faction in Factions.DisplayOrder)
        {
            if (faction == Factions.Blue || faction == Factions.Red || value.TotalFor(faction) > 0)
                filter.AddItem($"{Factions.Name(faction)} casualties", faction + 1);
        }
        filter.Select(0);
    }

    internal void RefreshMap()
    {
        if (!dirty || report == null) return;
        dirty = false;
        const int size = BattleCasualties.Resolution;
        var counts = new int[size * size];
        int selected = filter.GetSelectedId() - 1;
        int total = selected < 0 ? report.Total : report.TotalFor(selected);
        for (int faction = 0; faction < Factions.Count; faction++)
        {
            if (selected >= 0 && selected != faction) continue;
            var cells = report.CellsFor(faction);
            for (int i = 0; i < counts.Length; i++) counts[i] += cells[i];
        }
        // Spread each casualty across nearby pixels for display without changing the report counts.
        var intensity = new float[counts.Length];
        float maximum = 0f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int deaths = counts[y * size + x];
            if (deaths == 0) continue;
            for (int dy = -3; dy <= 3; dy++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int px = x + dx, py = y + dy;
                float weight = 1f - (dx * dx + dy * dy) / 12f;
                if (weight <= 0f || (uint)px >= size || (uint)py >= size) continue;
                int index = py * size + px;
                intensity[index] += deaths * weight * weight;
                maximum = Mathf.Max(maximum, intensity[index]);
            }
        }
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        if (maximum > 0f)
            for (int i = 0; i < intensity.Length; i++)
            {
                float ratio = Mathf.Sqrt(intensity[i] / maximum);
                if (ratio <= 0f) continue;
                Color hue = new Color("de4e26").Lerp(new Color("ffe89a"), ratio);
                image.SetPixel(i % size, i / size, new Color(hue, ratio * .91f));
            }
        overlay.Texture = ImageTexture.CreateFromImage(image);
        int seconds = (int)report.Seconds;
        totals.Text = $"{total:N0} {(selected < 0 ? "total" : Factions.Name(selected))} casualties   ·   Battle time {seconds / 60:00}:{seconds % 60:00}\n" +
            $"Blue {report.TotalFor(Factions.Blue):N0}   ·   Red {report.TotalFor(Factions.Red):N0}";
    }
}
