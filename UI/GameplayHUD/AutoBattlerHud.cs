// Presents deployment, preparation, combat and results for player-facing AutoBattler.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class AutoBattlerHud : CanvasLayer
{
    private readonly VBoxContainer body = new();
    private readonly Control deployment = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Label deploymentStatus = TacticalHudStyle.Label("", 14, TacticalHudStyle.Text, HorizontalAlignment.Right);
    private VBoxContainer placementShell;
    private VBoxContainer unitPage;
    private Label trapStatus;
    internal VBoxContainer DeploymentOrderControls { get; private set; }
    private readonly Label status = MenuLayout.Label("", muted: true);
    private readonly Label blueRating = TacticalHudStyle.Label("", 15, Factions.Color(Factions.Blue).Lightened(.35f));
    private readonly Label redRating = TacticalHudStyle.Label("", 15, Factions.Color(Factions.Red).Lightened(.35f));
    private readonly Control strengthFrame;
    private readonly Button reserveToggle;
    private readonly Label result = MenuLayout.Label("");
    private readonly Button fight, retry;
    private readonly Control missionReport;
    private readonly Label missionOutcome, missionSummary, missionDetail, missionError;
    private readonly VBoxContainer missionPerformers;
    private readonly VBoxContainer missionOverview;
    private readonly MissionBattlefieldView missionBattlefield;
    private readonly Button battlefieldTab, overviewTab;
    private readonly Action refreshReserve;
    private readonly Dictionary<byte, (Button Button, Label Count)> roster = new();

    public AutoBattlerHud(string title, (byte Type, string Name, UnitOutline Outline)[] choices,
        Action<byte> select, Action<int> brush, Action clear, Action start,
        Action reset, Action leave, Func<byte, int> maxReserve,
        Func<byte, int> reserved, Action<byte, int> reserve, Action<float> arrivalSeconds,
        Action<float> densityChanged, CheckButton circleMeshToggle, bool skirmish = false, bool battlefieldReport = false)
    {
        Layer = 3;
        var panel = new PanelContainer { Position = new Vector2(16, 16), CustomMinimumSize = new Vector2(360, 0), Visible = false };
        panel.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(UIMasterConfig.Current.Panel,
            UIMasterConfig.Current.Accent.Darkened(0.6f), 12));
        AddChild(panel);
        panel.AddChild(body);
        body.AddThemeConstantOverride("separation", 8);
        body.AddChild(MenuLayout.Label(title));
        body.AddChild(result);
        body.AddChild(status);
        retry = UIButtonFactory.Create("Retry Deployment", reset, UIButtonStyle.Primary);
        body.AddChild(retry);
        string leaveText = skirmish ? "Back to Skirmishes" : "Headquarters";
        body.AddChild(UIButtonFactory.Create(leaveText, leave));

        if (!skirmish || battlefieldReport)
        {
            missionReport = new ColorRect { Color = new Color(0.02f, 0.04f, 0.07f, .78f), Visible = false };
            AddChild(missionReport);
            missionReport.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var reportCenter = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            missionReport.AddChild(reportCenter);
            reportCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var reportBody = TacticalHudStyle.Panel(reportCenter, TacticalHudStyle.Silver);
            reportBody.CustomMinimumSize = new Vector2(440, 0);
            reportBody.AddThemeConstantOverride("separation", 9);
            reportBody.AddChild(TacticalHudStyle.Label(title, 15, TacticalHudStyle.Silver));
            missionOutcome = TacticalHudStyle.Label("", 36, TacticalHudStyle.Text);
            reportBody.AddChild(missionOutcome);
            if (battlefieldReport)
            {
                var tabs = new HBoxContainer();
                reportBody.AddChild(tabs);
                overviewTab = TacticalHudStyle.Button("Overview", "Battle summary and top performers", () => SelectReportTab(false));
                battlefieldTab = TacticalHudStyle.Button("Battlefield", "Casualty distribution", () => SelectReportTab(true));
                tabs.AddChild(overviewTab);
                tabs.AddChild(battlefieldTab);
            }
            missionOverview = new VBoxContainer();
            reportBody.AddChild(missionOverview);
            missionSummary = TacticalHudStyle.Label("", 15, TacticalHudStyle.Text);
            missionOverview.AddChild(missionSummary);
            missionDetail = TacticalHudStyle.Label("", 13, TacticalHudStyle.Silver);
            missionOverview.AddChild(missionDetail);
            missionPerformers = TacticalHudStyle.Panel(missionOverview, Factions.Color(Factions.Blue));
            if (battlefieldReport)
            {
                missionBattlefield = new MissionBattlefieldView();
                reportBody.AddChild(missionBattlefield);
                missionBattlefield.Hide();
            }
            missionError = TacticalHudStyle.Label("", 13, Factions.Color(Factions.Red).Lightened(.4f));
            reportBody.AddChild(missionError);
            var reportActions = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            reportBody.AddChild(reportActions);
            reportActions.AddChild(UIButtonFactory.Create("Retry Deployment", reset, UIButtonStyle.Compact));
            reportActions.AddChild(UIButtonFactory.Create(leaveText, leave, UIButtonStyle.Primary));
        }

        AddChild(deployment);
        deployment.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var top = new HBoxContainer { OffsetLeft = 16, OffsetTop = 12, MouseFilter = Control.MouseFilterEnum.Ignore };
        deployment.AddChild(top);
        var back = UIButtonFactory.Create("‹", leave, UIButtonStyle.Compact);
        back.TooltipText = leaveText;
        back.AccessibilityName = leaveText;
        top.AddChild(back);
        var titlePanel = TacticalHudStyle.Panel(top, TacticalHudStyle.Silver);
        titlePanel.AddChild(TacticalHudStyle.Label($"{title}   ·   Deploy Blue forces", 16, TacticalHudStyle.Text));

        var center = new CenterContainer { AnchorRight = 1f, OffsetTop = 12, MouseFilter = Control.MouseFilterEnum.Ignore };
        deployment.AddChild(center);
        var strengthRow = new HBoxContainer();
        var strengthPanel = TacticalHudStyle.Panel(center, TacticalHudStyle.Silver);
        strengthFrame = strengthPanel.GetParent<Control>();
        strengthFrame.MouseFilter = Control.MouseFilterEnum.Pass;
        strengthPanel.AddChild(strengthRow);
        strengthRow.AddThemeConstantOverride("separation", 12);
        strengthRow.AddChild(blueRating);
        strengthRow.AddChild(TacticalHudStyle.Label("Strength", 14, TacticalHudStyle.Silver));
        strengthRow.AddChild(redRating);
        deployment.MoveChild(top, -1);

        var footer = new BoxContainer
        {
            AnchorTop = 1f, AnchorBottom = 1f, AnchorRight = 1f, OffsetLeft = 16, OffsetRight = -16,
            OffsetTop = -14, OffsetBottom = -14, GrowVertical = Control.GrowDirection.Begin,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        footer.AddThemeConstantOverride("separation", 12);
        deployment.AddChild(footer);
        var dockCenter = new CenterContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore };
        footer.AddChild(dockCenter);
        placementShell = TacticalHudStyle.Panel(dockCenter, TacticalHudStyle.Silver);
        placementShell.GetParent<Control>().MouseFilter = Control.MouseFilterEnum.Stop;
        placementShell.AddThemeConstantOverride("separation", 6);
        unitPage = new VBoxContainer();
        placementShell.AddChild(unitPage);

        var actions = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore };
        footer.AddChild(actions);
        void LayoutFooter()
        {
            bool narrow = deployment.Size.X < 1050f;
            footer.Vertical = narrow;
            dockCenter.SizeFlagsHorizontal = narrow ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill;
            actions.SizeFlagsHorizontal = narrow ? Control.SizeFlags.ShrinkEnd : Control.SizeFlags.Fill;
            center.OffsetTop = deployment.Size.X < 760f ? 54f : 12f;
        }
        deployment.Resized += LayoutFooter;
        LayoutFooter();
        var settings = TacticalHudStyle.Panel(actions, TacticalHudStyle.Silver);
        var settingsFrame = settings.GetParent<Control>();
        settingsFrame.MouseFilter = Control.MouseFilterEnum.Stop;
        settingsFrame.Hide();
        var actionButtons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        deploymentStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        actions.AddChild(deploymentStatus);
        actions.AddChild(actionButtons);
        actionButtons.MouseFilter = Control.MouseFilterEnum.Ignore;
        reserveToggle = UIButtonFactory.Create("Reserves · 0", () => settingsFrame.Visible = !settingsFrame.Visible, UIButtonStyle.Compact);
        actionButtons.AddChild(reserveToggle);
        actionButtons.AddChild(UIButtonFactory.Create("Clear", clear, UIButtonStyle.Compact));
        fight = UIButtonFactory.Create("Fight", start, UIButtonStyle.Primary);
        actionButtons.AddChild(fight);
        settings.AddChild(circleMeshToggle);

        if (choices.Length == 0)
        {
            reserveToggle.Text = "Options";
            unitPage.AddChild(MenuLayout.Label(skirmish ? "No eligible preset units." : "No eligible units. Recruit at Headquarters.", muted: true));
            return;
        }

        var tools = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Center };
        unitPage.AddChild(tools);
        DeploymentOrderControls = new VBoxContainer();
        tools.AddChild(DeploymentOrderControls);
        var brushSettings = new VBoxContainer();
        tools.AddChild(brushSettings);
        UnitPlacementBar.AddBrushSettings(brushSettings, brush, densityChanged, inline: true);

        var list = new ScrollContainer { FollowFocus = true, VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        unitPage.AddChild(list);
        var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        list.AddChild(row);
        int visibleTiles = Math.Min(choices.Length, 8);
        void SizeRoster()
        {
            float width = deployment.Size.X;
            float budget = width < 1050f ? width - 64f : width * .55f;
            list.CustomMinimumSize = new Vector2(Mathf.Min(Mathf.Max(660f, visibleTiles * 89f), Mathf.Max(0f, budget)), 58f);
        }
        deployment.Resized += SizeRoster;
        SizeRoster();
        var group = new ButtonGroup();
        var selected = UIButtonFactory.Box(new Color("153347"), new Color("68d9fb"), 4);
        foreach (var choice in choices)
        {
            var button = UIButtonFactory.Create("", () => select(choice.Type), UIButtonStyle.Compact);
            button.AccessibilityName = choice.Name;
            button.TooltipText = choice.Name;
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.CustomMinimumSize = new Vector2(85, 42);
            button.AddThemeStyleboxOverride("pressed", selected);
            button.AddThemeStyleboxOverride("hover_pressed", selected);
            if (roster.Count == 0) button.SetPressedNoSignal(true);
            row.AddChild(button);

            var tile = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center };
            button.AddChild(tile);
            tile.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = Control.MouseFilterEnum.Ignore };
            icon.SetOutline(choice.Outline);
            tile.AddChild(icon);
            var count = TacticalHudStyle.Label("", 14, TacticalHudStyle.Text);
            tile.AddChild(count);
            roster.Add(choice.Type, (button, count));
        }

        var reserveType = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var choice in choices) reserveType.AddItem(choice.Name, choice.Type);
        settings.AddChild(reserveType);
        var reserveRow = new HBoxContainer();
        settings.AddChild(reserveRow);
        reserveRow.AddChild(TacticalHudStyle.Label("Units", 14, TacticalHudStyle.Silver));
        var quantity = new SpinBox { Step = 1, CustomMinimumSize = new Vector2(85, 34) };
        reserveRow.AddChild(quantity);
        reserveRow.AddChild(TacticalHudStyle.Label("Arrival", 14, TacticalHudStyle.Silver));
        var delay = new SpinBox { MinValue = 0, MaxValue = 299, Step = 1, Value = 30, Suffix = "s" };
        reserveRow.AddChild(delay);
        delay.TooltipText = "Reserve arrival time after Fight";
        delay.ValueChanged += seconds => arrivalSeconds((float)seconds);
        quantity.TooltipText = "Soldiers of this type assigned to the reserve wave";
        quantity.ValueChanged += value =>
        {
            byte type = (byte)reserveType.GetSelectedId();
            int count = Math.Min((int)value, maxReserve(type));
            quantity.SetValueNoSignal(count);
            reserve(type, count);
        };
        void RefreshReserve()
        {
            byte type = (byte)reserveType.GetSelectedId();
            int maximum = maxReserve(type);
            quantity.MaxValue = Math.Max(quantity.MaxValue, maximum);
            quantity.SetValueNoSignal(reserved(type));
            quantity.MaxValue = maximum;
        }
        reserveType.ItemSelected += _ => RefreshReserve();
        refreshReserve = RefreshReserve;
    }

    internal void AddDisruptorControls(int owned, Action<bool> activate)
    {
        if (owned <= 0) return;
        var tabs = new HBoxContainer();
        placementShell.AddChild(tabs);
        placementShell.MoveChild(tabs, 0);
        unitPage.Visible = roster.Count > 0;
        var defenses = new VBoxContainer { Visible = roster.Count == 0 };
        placementShell.AddChild(defenses);
        defenses.AddChild(MenuLayout.Label("Traps"));
        var choose = new CheckButton
        {
            Text = DisruptorGrid.Name,
            Icon = DisruptorGridVisual.PickerIcon,
            TooltipText = "Drag to place. Right-drag to erase. Slows and damages enemies crossing the tiles."
        };
        choose.Toggled += enabled => activate(enabled);
        defenses.AddChild(choose);
        trapStatus = MenuLayout.Label($"{owned:N0} tiles available", muted: true);
        defenses.AddChild(trapStatus);

        var group = new ButtonGroup();
        if (roster.Count > 0) AddTab("Units", true, () =>
        {
            choose.ButtonPressed = false;
            defenses.Hide();
            unitPage.Show();
        });
        AddTab("Defenses", roster.Count == 0, () =>
        {
            unitPage?.Hide();
            defenses.Show();
        });

        void AddTab(string title, bool selected, Action action)
        {
            var button = UIButtonFactory.Create(title, action, UIButtonStyle.Compact);
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.SetPressedNoSignal(selected);
            tabs.AddChild(button);
        }
    }

    internal void ReportDisruptors(string message)
    {
        if (trapStatus != null) trapStatus.Text = message;
    }

    internal void ShowDeployment(Func<byte, (int Available, string Detail)> counts, long blue, long red,
        long reserveCount, string detail, string blocked)
    {
        missionReport?.Hide();
        if (missionBattlefield?.HasReport == true) missionBattlefield.LoadReport(null);
        body.GetParent<Control>().Hide();
        deployment.Show();
        refreshReserve?.Invoke();
        foreach (var row in roster)
        {
            var (available, tooltip) = counts(row.Key);
            row.Value.Count.Text = $"×{available:N0}";
            row.Value.Button.TooltipText = $"{row.Value.Button.AccessibilityName} · {available:N0} available\n{tooltip}";
        }
        blueRating.Text = $"BLUE {blue:N0}";
        redRating.Text = $"RED {red:N0}";
        strengthFrame.TooltipText = detail;
        if (roster.Count > 0) reserveToggle.Text = $"Reserves · {reserveCount:N0} ▾";
        fight.Disabled = blocked != null;
        Report(blocked);
    }

    internal void ShowPreparing()
    {
        deployment.Hide();
        body.GetParent<Control>().Position = new Vector2(16, 16);
        body.GetParent<Control>().Show();
        result.Hide();
        retry.Hide();
        Report("Preparing both armies…");
    }

    internal void ShowBattle()
    {
        deployment.Hide();
        body.GetParent<Control>().Hide();
    }

    internal void ShowResult(string outcome, string detail)
    {
        body.GetParent<Control>().Position = new Vector2(16, 154);
        body.GetParent<Control>().Show();
        result.Text = outcome + "\n" + detail;
        result.Show();
        retry.Show();
        Report(null);
    }

    // =========================================================
    internal void ShowMissionReport(string outcome, string reason, int seconds, int blueLosses, int redLosses,
        string detail, IReadOnlyList<(string Name, int Kills)> performers, BattleCasualties.Report battlefield)
    {
        bool victory = outcome == "Victory";
        missionOutcome.Text = outcome;
        missionOutcome.AddThemeColorOverride("font_color", Factions.Color(victory ? Factions.Blue : Factions.Red).Lightened(.35f));
        missionSummary.Text = reason;
        missionDetail.Text = $"Battle time {seconds / 60:00}:{seconds % 60:00}   ·   Casualties  Blue {blueLosses:N0} / Red {redLosses:N0}\n{detail}";
        foreach (Node child in missionPerformers.GetChildren())
        {
            missionPerformers.RemoveChild(child);
            child.QueueFree();
        }
        missionPerformers.AddChild(TacticalHudStyle.Label("TOP BLUE PERFORMERS", 12, TacticalHudStyle.Silver));
        if (performers.Count == 0)
            missionPerformers.AddChild(TacticalHudStyle.Label("No individual kills recorded.", 14, TacticalHudStyle.Text));
        for (int i = 0; i < performers.Count; i++)
        {
            var (name, kills) = performers[i];
            var row = new HBoxContainer();
            missionPerformers.AddChild(row);
            var nameLabel = TacticalHudStyle.Label($"{i + 1}.  {name}", 15, TacticalHudStyle.Text);
            nameLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(nameLabel);
            row.AddChild(TacticalHudStyle.Label($"{kills:N0} {(kills == 1 ? "kill" : "kills")}", 15,
                Factions.Color(Factions.Blue).Lightened(.35f), HorizontalAlignment.Right));
            var bar = new ProgressBar
            {
                ShowPercentage = false, MaxValue = performers[0].Kills, Value = kills,
                CustomMinimumSize = new Vector2(0, 4), MouseFilter = Control.MouseFilterEnum.Ignore
            };
            bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = Factions.Color(Factions.Blue) });
            bar.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color("203444") });
            missionPerformers.AddChild(bar);
        }
        deployment.Hide();
        body.GetParent<Control>().Hide();
        missionBattlefield?.LoadReport(battlefield);
        SelectReportTab(false);
        missionReport.Show();
        Report(null);
    }

    private void SelectReportTab(bool battlefield)
    {
        missionOverview.Visible = !battlefield;
        if (missionBattlefield == null) return;
        missionBattlefield.Visible = battlefield;
        if (battlefield) missionBattlefield.RefreshMap();
        overviewTab.Disabled = !battlefield;
        battlefieldTab.Disabled = battlefield || !missionBattlefield.HasReport;
    }

    internal void Report(string message)
    {
        deploymentStatus.Text = message ?? "";
        deploymentStatus.Visible = message != null;
        status.Text = message ?? "";
        status.Visible = message != null;
        if (missionError != null)
        {
            missionError.Text = message ?? "";
            missionError.Visible = message != null;
        }
    }
}
