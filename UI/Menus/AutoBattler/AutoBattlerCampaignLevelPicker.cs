// Presents registered AutoBattler levels as cards and delegates opening their briefings.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerCampaignLevelPicker : GridContainer
{
    public AutoBattlerCampaignLevelPicker(CampaignCatalog catalog, PlayerProfile profile,
        Func<string, string, bool> isComplete, Action<string, string> brief)
    {
        Columns = 3;
        int spacing = UIMasterConfig.Current.Spacing;
        AddThemeConstantOverride("h_separation", spacing);
        AddThemeConstantOverride("v_separation", spacing);
        Resized += () => Columns = Size.X >= 850f ? 3 : Size.X >= 550f ? 2 : 1;
        var missions = catalog.OrderedMissions();
        var first = missions.FirstOrDefault(entry => entry.Level.Enabled);
        int order = 0;
        foreach (var (campaign, level) in missions)
        {
            bool missing = level.Enabled && !MenuNavigation.SceneExists(level.ScenePath);
            bool playable = level.Enabled && !missing && CampaignCatalog.IsMissionAvailable(campaign, level, profile, first);
            string state = !level.Enabled ? "Coming soon" : missing ? "Scene unavailable" :
                isComplete(campaign.Id, level.Id) ? "Complete" : !playable ? "Locked" : "Available";

            var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
            AddChild(panel);
            var card = new VBoxContainer();
            panel.AddChild(card);
            card.AddChild(MenuLayout.Label($"Mission {++order:D2} · {CampaignCatalog.BattleType(campaign.Id)}", muted: true));
            var button = UIButtonFactory.Create(level.MenuName, () => brief(campaign.Id, level.Id), UIButtonStyle.Primary);
            button.Disabled = !playable;
            if (missing) button.TooltipText = level.ScenePath;
            card.AddChild(button);
            card.AddChild(MenuLayout.Label(state, muted: true));
            if (!string.IsNullOrWhiteSpace(level.Description))
                card.AddChild(MenuLayout.Label(level.Description, muted: true));
        }
        if (order == 0) AddChild(MenuLayout.Label("No missions are registered.", muted: true));
    }
}
