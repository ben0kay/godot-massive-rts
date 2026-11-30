// Composes the AutoBattler level picker and recruitment page around one profile save.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerCampaignHeadquarters : Control
{
    internal bool OpenRecruitment { get; init; }
    internal bool OpenMissions { get; init; }
    private PlayerProfile profile;
    private AutoBattlerCampaignState state;
    private AutoBattlerRecruitment recruitment;
    private Label summary, status;
    private enum Page { Headquarters, Missions, Army }
    private Button headquartersTab, missionsTab, armyTab;
    private VBoxContainer armyPage;
    private HFlowContainer rosterRows;
    private Label rosterTotal, rosterEmpty;
    private ScrollContainer rosterScroll;
    private Control headquartersPage, missionsPage;
    private AutoBattlerRecruitmentPage recruitmentPage;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var config = UIMasterConfig.Current;
        var cosmetics = SciFiUIConfig.Current;
        var background = new ColorRect { Color = cosmetics.EnableSciFiEffects ? new Color("050e18") : config.Background,
            MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, config.Margin);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", config.Spacing);
        margin.AddChild(body);

        var header = new PanelContainer();
        header.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        body.AddChild(header);
        LevelBriefing.AttachBriefingFrame(header, SciFiFrameStyle.Window, cosmetics.BorderColor, extendGlow: true);
        var headerContent = new VBoxContainer();
        header.AddChild(headerContent);
        var title = MenuLayout.Label("Campaign HQ");
        title.AddThemeFontSizeOverride("font_size", config.HeadingSize);
        if (cosmetics.EnableSciFiEffects)
            title.AddThemeColorOverride("font_color", cosmetics.BorderColor);
        headerContent.AddChild(title);
        summary = MenuLayout.Label("", muted: true);
        headerContent.AddChild(summary);

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", config.Spacing);
        body.AddChild(tabs);
        headquartersTab = UIButtonFactory.Create("Headquarters", () => SelectPage(Page.Headquarters), UIButtonStyle.Primary);
        missionsTab = UIButtonFactory.Create("Missions", () => SelectPage(Page.Missions));
        armyTab = UIButtonFactory.Create("Army", () => SelectPage(Page.Army));
        var tabGroup = new ButtonGroup();
        foreach (var tab in new[] { headquartersTab, missionsTab, armyTab })
        {
            tab.ToggleMode = true;
            tab.ButtonGroup = tabGroup;
            tab.Disabled = true;
            tabs.AddChild(tab);
            SciFiUI.StyleButton(tab, SciFiButtonStyle.Secondary);
        }

        var researchTab = UIButtonFactory.Create("Research · Coming soon", () => { });
        researchTab.Disabled = true;
        tabs.AddChild(researchTab);
        SciFiUI.StyleButton(researchTab, SciFiButtonStyle.Secondary);

        var pages = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(pages);

        status = MenuLayout.Label("", muted: true);
        body.AddChild(status);
        status.Hide();
        var back = UIButtonFactory.Create("Back to Main", Back);
        body.AddChild(back);
        SciFiUI.StyleButton(back, SciFiButtonStyle.Secondary);
        back.GrabFocus();

        Run(() =>
        {
            profile = ProfileStore.Selected ?? throw new InvalidOperationException("Choose a profile to open Headquarters.");
            recruitment = new AutoBattlerRecruitment();
            state = AutoBattlerCampaignStore.Open(profile.Id, out bool recovered);
            var legacy = CampaignProgressStore.Load(profile.Id, out bool legacyRecovered);
            headquartersPage = BuildHeadquarters(() => SelectPage(Page.Missions), () => SelectPage(Page.Army));
            pages.AddChild(headquartersPage);
            missionsPage = new AutoBattlerCampaignLevelPicker(CampaignCatalog.Load(), profile,
                (campaignId, levelId) => legacy.IsComplete(campaignId, levelId) ||
                    (campaignId == AutoBattlerCampaignStore.CampaignId && state.CompletedLevelIds.Contains(levelId)),
                (campaignId, levelId) => Run(() => LevelLauncher.Brief(this, campaignId, levelId)));
            pages.AddChild(missionsPage);
            armyPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            armyPage.AddThemeConstantOverride("separation", 8);
            pages.AddChild(armyPage);
            (rosterRows, rosterTotal, rosterEmpty) = LevelBriefing.BuildRoster(armyPage,
                "OWNED ROSTER", Factions.Color(Factions.Blue), scrollRoster: true, sciFi: true);
            rosterScroll = rosterRows.GetParent<ScrollContainer>();
            rosterEmpty.Text = "No troops owned yet. Recruit below to build your army.";
            armyPage.Resized += FitRoster;
            recruitmentPage = new AutoBattlerRecruitmentPage(recruitment, Recruit);
            recruitmentPage.SizeFlagsVertical = SizeFlags.ExpandFill;
            armyPage.AddChild(recruitmentPage);
            Refresh();
            headquartersTab.Disabled = missionsTab.Disabled = armyTab.Disabled = false;
            SelectPage(OpenRecruitment ? Page.Army : OpenMissions ? Page.Missions : Page.Headquarters);
            (OpenRecruitment ? armyTab : OpenMissions ? missionsTab : headquartersTab).GrabFocus();
            if (recovered || legacyRecovered) Report("Recovered campaign data from the previous backup.");
        });
    }

    private static Control BuildHeadquarters(Action openMissions, Action openArmy)
    {
        var panel = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        LevelBriefing.AttachBriefingFrame(panel, SciFiFrameStyle.Panel, SciFiUIConfig.Current.BorderColor);
        var actions = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        panel.AddChild(actions);
        actions.AddChild(UIButtonFactory.CreateSciFi("View Missions", openMissions, SciFiButtonStyle.Primary));
        actions.AddChild(UIButtonFactory.CreateSciFi("Manage Army", openArmy, SciFiButtonStyle.Secondary));
        return panel;
    }

    private void SelectPage(Page page)
    {
        headquartersPage.Visible = page == Page.Headquarters;
        missionsPage.Visible = page == Page.Missions;
        armyPage.Visible = page == Page.Army;
        headquartersTab.SetPressedNoSignal(page == Page.Headquarters);
        missionsTab.SetPressedNoSignal(page == Page.Missions);
        armyTab.SetPressedNoSignal(page == Page.Army);
        if (page == Page.Army) FitRoster();
    }

    private void RefreshRoster()
    {
        foreach (Node child in rosterRows.GetChildren())
        {
            rosterRows.RemoveChild(child);
            child.QueueFree();
        }

        var owned = state.OwnedUnits.Where(entry => entry.Value > 0)
            .OrderBy(entry => recruitment.Name(entry.Key), StringComparer.OrdinalIgnoreCase).ToArray();
        rosterTotal.Text = $"{owned.Sum(entry => (long)entry.Value):N0} units  ·  {owned.Sum(entry => (long)entry.Value * recruitment.Rating(entry.Key)):N0} strength";
        rosterEmpty.Visible = owned.Length == 0;
        rosterRows.Visible = rosterScroll.Visible = owned.Length > 0;
        foreach (var entry in owned)
        {
            var unit = recruitment.FindUnit(entry.Key);
            if (unit != null)
                LevelBriefing.AddRosterChip(rosterRows, unit, entry.Value, Factions.Color(Factions.Blue), detailed: true, sciFi: true);
            else
            {
                var tile = new PanelContainer { CustomMinimumSize = new Vector2(176, 46), TooltipText = entry.Key };
                tile.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
                var label = TacticalHudStyle.Label($"{entry.Key} ×{entry.Value:N0}", 13, TacticalHudStyle.Text);
                label.ClipText = true;
                tile.AddChild(label);
                rosterRows.AddChild(tile);
                LevelBriefing.AttachBriefingFrame(tile, SciFiFrameStyle.Card, Factions.Color(Factions.Blue));
            }
        }
        FitRoster();
    }

    // Keep the roster above recruitment, wrapping across the full width.
    // On narrow viewports or unusually large rosters, scroll after three rows.
    private void FitRoster()
    {
        if (rosterScroll == null || rosterRows == null) return;
        int columns = Math.Max(1, (int)((armyPage.Size.X - 54) / 182));
        int rows = Math.Clamp((rosterRows.GetChildCount() + columns - 1) / columns, 1, 3);
        rosterScroll.CustomMinimumSize = new Vector2(0, rows * 52);
    }

    private void Recruit(Dictionary<string, int> selection) => Run(() =>
    {
        state = AutoBattlerCampaignStore.RecruitBatch(profile.Id, recruitment, selection);
        recruitmentPage.ClearSelection();
        Refresh();
        long units = selection.Where(entry => entry.Key != DisruptorGrid.Id).Sum(entry => (long)entry.Value);
        int tiles = selection.GetValueOrDefault(DisruptorGrid.Id);
        Report($"Recruited {units:N0} soldiers" + (tiles > 0 ? $" and purchased {tiles:N0} Disruptor tiles." : "."));
    });

    private void Refresh()
    {
        long owned = state.OwnedUnits.Values.Sum(count => (long)count);
        long rating = state.OwnedUnits.Sum(entry => (long)entry.Value * recruitment.Rating(entry.Key));
        summary.Text = $"{profile.Name}   ·   Credits {state.Credits:N0}   ·   Owned soldiers {owned:N0}   ·   Estimated strength {rating:N0}";
        recruitmentPage.Refresh(state);
        RefreshRoster();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Back();
    }

    private void Back() => Run(() => MenuNavigation.Open(this, MenuNavigation.Main));

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            Report(error.Message);
        }
    }

    private void Report(string message)
    {
        status.Text = message;
        status.Show();
    }
}
