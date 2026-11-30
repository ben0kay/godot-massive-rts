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
        var cosmetics = SciFiUIConfig.Current;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", config.Spacing);

        var sidebar = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f };
        if (cosmetics.EnableSciFiEffects)
        {
            var operations = LevelBriefing.BriefingPanel(this, cosmetics.BorderColor, sciFi: true);
            var operationsFrame = operations.GetParent<Control>();
            operationsFrame.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            operationsFrame.SizeFlagsStretchRatio = 1f;
            sidebar.SizeFlagsVertical = SizeFlags.ExpandFill;
            operations.AddChild(sidebar);
        }
        else AddChild(sidebar);
        var operationsTitle = MenuLayout.Label("Operations", muted: true);
        if (cosmetics.EnableSciFiEffects) operationsTitle.AddThemeColorOverride("font_color", cosmetics.BorderColor);
        sidebar.AddChild(operationsTitle);
        var list = MenuLayout.ScrollList(sidebar, expand: true);
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 3f
        };
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        AddChild(panel);
        LevelBriefing.AttachBriefingFrame(panel, SciFiFrameStyle.Panel, cosmetics.BorderColor, extendGlow: true);

        var detail = new VBoxContainer();
        detail.AddThemeConstantOverride("separation", config.Spacing);
        panel.AddChild(detail);
        var briefingTitle = MenuLayout.Label("Command Briefing", muted: true);
        if (cosmetics.EnableSciFiEffects) briefingTitle.AddThemeColorOverride("font_color", cosmetics.BorderColor);
        detail.AddChild(briefingTitle);
        var title = MenuLayout.Label("");
        title.AddThemeFontSizeOverride("font_size", config.HeadingSize);
        detail.AddChild(title);
        var status = MenuLayout.Label("", muted: true);
        detail.AddChild(status);
        var message = MenuLayout.ScrollList(detail);
        var messageScroll = (ScrollContainer)message.GetParent();
        messageScroll.CustomMinimumSize = new Vector2(0, 88);
        var description = MenuLayout.Label("");
        message.AddChild(description);

        var preview = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        if (cosmetics.EnableSciFiEffects)
        {
            // Keep the frame outside the preview content, which is rebuilt when
            // selecting a mission. Never clear the shared decoration with the map.
            var previewHost = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            var previewBox = UIButtonFactory.Box(new Color("071725"), cosmetics.BorderColor, 7);
            previewHost.AddThemeStyleboxOverride("panel", previewBox);
            detail.AddChild(previewHost);
            LevelBriefing.AttachBriefingFrame(previewHost, SciFiFrameStyle.Preview, cosmetics.BorderColor);
            previewHost.AddChild(preview);
        }
        else detail.AddChild(preview);
        var objective = MenuLayout.Label("");
        detail.AddChild(objective);
        var intel = MenuLayout.Label("", muted: true);
        detail.AddChild(intel);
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
        SciFiUI.StyleButton(briefing, SciFiButtonStyle.Primary);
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
            // Locked missions remain selectable for inspection, not disabled.
            // The native toggle state highlights the currently selected mission.
            SciFiUI.StyleButton(button, i == next ? SciFiButtonStyle.Primary : SciFiButtonStyle.Secondary,
                accent: entry.Available ? (Color?)null : config.MutedText.Darkened(.30f));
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
            messageScroll.Visible = !string.IsNullOrWhiteSpace(description.Text);
            intel.Hide();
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
                    var forces = LevelBriefing.AuthoredGroundGroups(map).Where(group => group.IsAuthoredEnemy)
                        .GroupBy(group => group.Faction).OrderBy(group => group.Key)
                        .Select(group => $"{Factions.Name((byte)group.Key)} {group.Sum(formation => (long)formation.SoldierCount):N0}");
                    string contacts = string.Join(" · ", forces);
                    intel.Text = $"Battlefield {map.MapSize:0} × {map.MapSize:0}" +
                        (contacts.Length > 0 ? $"   ·   Authored enemy ground forces  {contacts}" : "");
                    intel.Show();
                    LevelBriefing.BuildMapPreview(preview, map, entry.Campaign, entry.Level);
                    return;
                }
                instance?.Free();
            }
            preview.AddChild(MenuLayout.Label("Map preview unavailable", muted: true));
        }
    }
}
