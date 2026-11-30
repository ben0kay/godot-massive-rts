// Presents the registered mission sequence and previews only the selected map.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerCampaignLevelPicker : HBoxContainer
{
    public AutoBattlerCampaignLevelPicker(CampaignCatalog catalog, PlayerProfile profile,
        Func<string, string, bool> isComplete, Action<string, string> brief)
    {
        var config = UIMasterConfig.Current;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", config.Spacing);

        var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2(270, 0) };
        AddChild(sidebar);
        var list = MenuLayout.ScrollList(sidebar, expand: true);
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        AddChild(panel);

        var detail = new VBoxContainer();
        detail.AddThemeConstantOverride("separation", config.Spacing);
        panel.AddChild(detail);
        var title = MenuLayout.Label("");
        title.AddThemeFontSizeOverride("font_size", config.HeadingSize);
        detail.AddChild(title);
        var status = MenuLayout.Label("", muted: true);
        detail.AddChild(status);
        var preview = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        detail.AddChild(preview);
        var text = MenuLayout.ScrollList(detail);
        text.GetParent<ScrollContainer>().CustomMinimumSize = new Vector2(0, 102);
        var objective = MenuLayout.Label("");
        text.AddChild(objective);
        var description = MenuLayout.Label("", muted: true);
        text.AddChild(description);
        var missions = catalog.OrderedMissions();
        var first = missions.FirstOrDefault(entry => entry.Level.Enabled);
        var entries = missions.Select(entry =>
        {
            var (campaign, level) = entry;
            bool exists = level.Enabled && MenuNavigation.SceneExists(level.ScenePath);
            bool available = exists && CampaignCatalog.IsMissionAvailable(campaign, level, profile, first);
            bool completed = isComplete(campaign.Id, level.Id);
            string state = !level.Enabled ? "Coming soon" : !exists ? "Scene unavailable" :
                completed ? "Completed" : available ? "Available" : "Locked";
            return (Campaign: campaign, Level: level, Available: available, Completed: completed, State: state);
        }).ToArray();
        int next = Array.FindIndex(entries, entry => entry.Available && !entry.Completed);
        int selected = -1;
        var briefing = UIButtonFactory.Create("Mission Briefing", OpenBriefing, UIButtonStyle.Primary);
        detail.AddChild(briefing);
        briefing.Disabled = true;

        if (entries.Length == 0)
        {
            title.Text = "No missions are registered.";
            return;
        }

        var group = new ButtonGroup();
        var buttons = new Button[entries.Length];
        for (int i = 0; i < entries.Length; i++)
        {
            int index = i;
            var entry = entries[i];
            string category = CampaignCatalog.BattleType(entry.Campaign.Id);
            var button = UIButtonFactory.Create($"Mission {i + 1:D2} · {entry.Level.MenuName}\n{category} · {(i == next ? "Next mission" : entry.State)}",
                () => Select(index), i == next ? UIButtonStyle.Primary : UIButtonStyle.Secondary);
            button.Alignment = HorizontalAlignment.Left;
            button.ClipText = true;
            button.TooltipText = entry.Level.MenuName;
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.CustomMinimumSize = new Vector2(0, 58);
            buttons[i] = button;
            list.AddChild(button);
        }
        int availableIndex = Array.FindIndex(entries, entry => entry.Available);
        Select(next >= 0 ? next : Mathf.Max(0, availableIndex));

        void OpenBriefing()
        {
            if (selected < 0 || !entries[selected].Available) return;
            var entry = entries[selected];
            brief(entry.Campaign.Id, entry.Level.Id);
        }

        void Select(int index)
        {
            if (selected == index) return;
            selected = index;
            buttons[index].SetPressedNoSignal(true);
            var entry = entries[index];
            title.Text = entry.Level.MenuName;
            status.Text = $"Mission {index + 1:D2} · {CampaignCatalog.BattleType(entry.Campaign.Id)} · {entry.State}";
            objective.Text = LevelBriefing.ObjectiveText(entry.Campaign.Id);
            description.Text = entry.Level.Description ?? "";
            description.Visible = !string.IsNullOrWhiteSpace(description.Text);
            briefing.Disabled = !entry.Available;

            foreach (Node child in preview.GetChildren())
            {
                preview.RemoveChild(child);
                child.QueueFree();
            }
            if (entry.Available)
            {
                var instance = GD.Load<PackedScene>(entry.Level.ScenePath)?.Instantiate();
                if (instance is CommandSandbox map)
                {
                    LevelBriefing.BuildMapPreview(preview, map, entry.Campaign, entry.Level);
                    return;
                }
                instance?.Free();
            }
            preview.AddChild(MenuLayout.Label("Map preview unavailable", muted: true));
        }
    }
}
