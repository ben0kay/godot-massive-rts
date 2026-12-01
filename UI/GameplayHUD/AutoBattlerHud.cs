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
    private Label testArmyCost;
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
    private readonly VBoxContainer missionOverview, missionMetrics, missionUnitBreakdown;
    private readonly ScrollContainer missionOverviewScroll;
    private readonly MissionBattlefieldView missionBattlefield;
    private BattleMedalsView battleMedals;
    private readonly Button battlefieldTab, overviewTab;
    private readonly Action refreshReserve;
    private readonly Dictionary<byte, (Button Button, Label Count)> roster = new();

    public AutoBattlerHud(string title, (byte Type, string Name, UnitOutline Outline)[] choices,
        Action<byte> select, Action<int> brush, Action clear, Action start,
        Action reset, Action leave, Func<byte, int> maxReserve,
        Func<byte, int> reserved, Action<byte, int> reserve, Action<float> arrivalSeconds,
        Action<float> densityChanged, CheckButton circleMeshToggle, bool skirmish = false, bool battlefieldReport = false, Func<byte, UnitDefinition> definitionFor = null,
        UnitDefinition[] deploymentAircraft = null, Action<UnitDefinition> selectAircraft = null)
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

        // All tactical results share the same frame, even without a casualty map.
        {
            missionReport = new ColorRect { Color = new Color(0.02f, 0.04f, 0.07f, .78f), Visible = false };
            AddChild(missionReport);
            missionReport.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var reportFrame = new MarginContainer
            {
                AnchorLeft = .10f, AnchorRight = .90f, AnchorTop = .055f, AnchorBottom = .945f,
                MouseFilter = Control.MouseFilterEnum.Stop
            };
            missionReport.AddChild(reportFrame);
            var reportBody = TacticalHudStyle.Panel(reportFrame, TacticalHudStyle.Silver);
            reportBody.AddThemeConstantOverride("separation", 12);
            reportBody.AddChild(TacticalHudStyle.Label(title, 15, TacticalHudStyle.Silver));
            missionOutcome = TacticalHudStyle.Label("", 36, TacticalHudStyle.Text);
            reportBody.AddChild(missionOutcome);
            if (battlefieldReport)
            {
                var tabs = new HBoxContainer();
                reportBody.AddChild(tabs);
                overviewTab = TacticalHudStyle.Button("Overview", "Battle summary and top performers", () => SelectReportTab(false));
                battlefieldTab = TacticalHudStyle.Button("Battlefield", "Casualty distribution", () => SelectReportTab(true));
                overviewTab.CustomMinimumSize = battlefieldTab.CustomMinimumSize = new Vector2(150, 32);
                tabs.AddChild(overviewTab);
                tabs.AddChild(battlefieldTab);
            }
            missionSummary = TacticalHudStyle.Label("", 18, TacticalHudStyle.Text);
            missionSummary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            reportBody.AddChild(missionSummary);
            missionOverviewScroll = new ScrollContainer
            {
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
            };
            reportBody.AddChild(missionOverviewScroll);
            missionOverview = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            missionOverview.AddThemeConstantOverride("separation", 12);
            missionOverviewScroll.AddChild(missionOverview);
            missionMetrics = new VBoxContainer();
            missionOverview.AddChild(missionMetrics);
            var reportColumns = new HBoxContainer();
            reportColumns.AddThemeConstantOverride("separation", 12);
            missionOverview.AddChild(reportColumns);
            var forces = TacticalHudStyle.Panel(reportColumns, TacticalHudStyle.Silver);
            forces.GetParent<Control>().SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            forces.AddThemeConstantOverride("separation", 8);
            forces.AddChild(TacticalHudStyle.Label("FORCE STATUS", 14, TacticalHudStyle.Silver));
            missionDetail = TacticalHudStyle.Label("", 16, TacticalHudStyle.Text);
            missionDetail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            forces.AddChild(missionDetail);
            missionPerformers = TacticalHudStyle.Panel(reportColumns, Factions.Color(Factions.Blue));
            missionPerformers.GetParent<Control>().SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            missionPerformers.GetParent<Control>().SizeFlagsStretchRatio = 1.3f;
            missionPerformers.AddThemeConstantOverride("separation", 5);
            missionUnitBreakdown = TacticalHudStyle.Panel(missionOverview, TacticalHudStyle.Silver);
            if (battlefieldReport)
            {
                missionBattlefield = new MissionBattlefieldView { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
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
        placementShell.AddThemeConstantOverride("separation", 3);
        unitPage = new VBoxContainer();
        unitPage.AddThemeConstantOverride("separation", 4);
        placementShell.AddChild(unitPage);

        var actions = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkEnd, MouseFilter = Control.MouseFilterEnum.Ignore };
        footer.AddChild(actions);
        int tileCount = choices.Length + (deploymentAircraft?.Length ?? 0);
        void LayoutFooter()
        {
            // Give the two-row roster priority over the action column.
            // On smaller windows the action strip moves beneath the dock.
            float rosterWidth = Math.Max(0, (tileCount + 1) / 2 * 86 - 4);
            bool narrow = deployment.Size.X < Math.Max(1050f, rosterWidth + 390f);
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
        UIButtonFactory.ApplyDeploymentCompact(reserveToggle);
        actionButtons.AddChild(reserveToggle);
        var clearButton = UIButtonFactory.Create("Clear", clear, UIButtonStyle.Compact);
        UIButtonFactory.ApplyDeploymentCompact(clearButton);
        actionButtons.AddChild(clearButton);
        fight = UIButtonFactory.Create("Fight", start, UIButtonStyle.Primary);
        UIButtonFactory.ApplyDeploymentCompact(fight);
        actionButtons.AddChild(fight);
        settings.AddChild(circleMeshToggle);

        if (choices.Length == 0)
        {
            reserveToggle.Text = "Options";
            unitPage.AddChild(MenuLayout.Label(skirmish ? "No eligible preset units." : "No eligible units. Recruit at Headquarters.", muted: true));
            return;
        }

        // Left-aligned tool strip: mode, brush sizes and density on one line
        // whenever the viewport has room; HFlow wraps on small windows.
        var tools = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Begin };
        tools.AddThemeConstantOverride("h_separation", 10);
        tools.AddThemeConstantOverride("v_separation", 3);
        unitPage.AddChild(tools);
        DeploymentOrderControls = new VBoxContainer();
        tools.AddChild(DeploymentOrderControls);
        var brushSettings = new VBoxContainer();
        tools.AddChild(brushSettings);
        UnitPlacementBar.AddBrushSettings(brushSettings, brush, densityChanged, inline: true);

        const int tileWidth = 82, tileHeight = 44, tileGap = 4;
        int columns = (tileCount + 1) / 2;
        int rows = (tileCount + columns - 1) / columns;
        var list = new ScrollContainer { FollowFocus = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        unitPage.AddChild(list);
        var grid = new GridContainer { Columns = columns, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", tileGap);
        grid.AddThemeConstantOverride("v_separation", tileGap);
        list.AddChild(grid);
        void SizeRoster()
        {
            float width = deployment.Size.X;
            float required = columns * (tileWidth + tileGap) - tileGap;
            // Use the available footer width rather than the old 55% cap.
            float actionSpace = footer.Vertical ? 0f : Mathf.Max(310f, actions.GetCombinedMinimumSize().X) + 12f;
            float available = Mathf.Max(0f, width - 32f - 24f - actionSpace - 4f);
            float desired = Mathf.Max(600f, required);
            float height = rows * tileHeight + (rows - 1) * tileGap;
            // Keep two rows and allow scrolling only if their minimum width cannot fit.
            list.CustomMinimumSize = new Vector2(Mathf.Min(desired, available),
                height + (available < required ? 16f : 2f));
        }
        deployment.Resized += SizeRoster;
        actions.MinimumSizeChanged += SizeRoster;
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
            UIButtonFactory.ApplyDeploymentCompact(button, tileWidth);
            button.CustomMinimumSize = new Vector2(tileWidth, tileHeight);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.AddThemeStyleboxOverride("pressed", selected);
            button.AddThemeStyleboxOverride("hover_pressed", selected);
            if (roster.Count == 0) button.SetPressedNoSignal(true);
            grid.AddChild(button);

            var tile = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center };
            tile.AddThemeConstantOverride("separation", 3);
            button.AddChild(tile);
            tile.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = Control.MouseFilterEnum.Ignore };
            var definition = definitionFor?.Invoke(choice.Type);
            if (definition != null) icon.SetUnit(definition);
            else icon.SetOutline(choice.Outline);
            icon.CustomMinimumSize = new Vector2(34, 30);
            tile.AddChild(icon);
            var count = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text);
            tile.AddChild(count);
            roster.Add(choice.Type, (button, count));
        }

        // Test-only aircraft share the two-row roster rather than adding tool-strip rows.
        foreach (var unit in deploymentAircraft ?? Array.Empty<UnitDefinition>())
        {
            var button = UIButtonFactory.Create(unit.DisplayName.Replace(" ", "\n"), () => selectAircraft?.Invoke(unit), UIButtonStyle.Compact);
            button.AccessibilityName = $"Paint {unit.DisplayName}";
            button.TooltipText = $"Paint {unit.DisplayName}";
            button.ToggleMode = true;
            button.ButtonGroup = group;
            UIButtonFactory.ApplyDeploymentCompact(button, tileWidth);
            button.CustomMinimumSize = new Vector2(tileWidth, tileHeight);
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.AddThemeStyleboxOverride("pressed", selected);
            button.AddThemeStyleboxOverride("hover_pressed", selected);
            grid.AddChild(button);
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

    internal void ShowTestArmyCost(long credits, long unpriced)
    {
        if (testArmyCost == null)
        {
            testArmyCost = TacticalHudStyle.Label("", 13, new Color("e9ca83"), HorizontalAlignment.Right);
            testArmyCost.MouseFilter = Control.MouseFilterEnum.Pass;
            testArmyCost.TooltipText = "Estimated Credits for deployed Blue troops, aircraft and reserved reinforcements. Units without a configured price are excluded. Test Clash remains unlimited.";
            unitPage.AddChild(testArmyCost);
            unitPage.MoveChild(testArmyCost, 0);
        }
        TacticalHudStyle.Set(testArmyCost, $"BLUE ARMY COST: {credits:N0} Credits" +
            (unpriced > 0 ? $"  ·  {unpriced:N0} unpriced" : ""));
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
        battleMedals?.Hide();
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
    internal void ShowMissionReport(string outcome, string reason, int seconds, int blueLosses, int enemyLosses,
        string detail, IReadOnlyList<(string Name, int Kills)> performers,
        IReadOnlyList<(string Name, int Deployed, int Alive, long Kills)> unitBreakdown, BattleCasualties.Report battlefield,
        IReadOnlyList<MedalResult> medals, bool testResults)
    {
        bool victory = outcome == "Victory";
        missionOutcome.Text = outcome;
        missionOutcome.AddThemeColorOverride("font_color", Factions.Color(victory ? Factions.Blue : Factions.Red).Lightened(.35f));
        missionSummary.Text = reason;
        missionDetail.Text = detail;
        if (battleMedals == null)
        {
            battleMedals = new BattleMedalsView();
            missionOverview.AddChild(battleMedals);
            missionOverview.MoveChild(battleMedals, 0);
        }
        battleMedals.ShowResults(medals, testResults);
        PopulateReportMetrics(seconds, blueLosses, enemyLosses);
        PopulateUnitBreakdown(unitBreakdown);
        foreach (Node child in missionPerformers.GetChildren())
        {
            missionPerformers.RemoveChild(child);
            child.QueueFree();
        }
        missionPerformers.AddChild(TacticalHudStyle.Label("TOP BLUE PERFORMERS", 14, TacticalHudStyle.Silver));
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

    // =========================================================
    // Populate once from the completed battle snapshot.
    private static void ClearReportChildren(Node parent)
    {
        foreach (Node child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void PopulateReportMetrics(int seconds, int blueLosses, int enemyLosses)
    {
        ClearReportChildren(missionMetrics);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        missionMetrics.AddChild(row);
        AddMetric("BATTLE TIME", $"{seconds / 60:00}:{seconds % 60:00}", TacticalHudStyle.Text);
        AddMetric("BLUE CASUALTIES", $"{blueLosses:N0}", Factions.Color(Factions.Blue).Lightened(.35f));
        AddMetric("ENEMY CASUALTIES", $"{enemyLosses:N0}", Factions.Color(Factions.Red).Lightened(.35f));
        AddMetric("CASUALTY EXCHANGE", blueLosses == 0 ? "—" : $"{(double)enemyLosses / blueLosses:0.00}:1", TacticalHudStyle.Text);

        void AddMetric(string label, string value, Color color)
        {
            var card = TacticalHudStyle.Panel(row, TacticalHudStyle.Silver);
            card.GetParent<Control>().SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            card.AddChild(TacticalHudStyle.Label(label, 12, TacticalHudStyle.Silver));
            card.AddChild(TacticalHudStyle.Label(value, 25, color));
        }
    }

    private void PopulateUnitBreakdown(IReadOnlyList<(string Name, int Deployed, int Alive, long Kills)> rows)
    {
        ClearReportChildren(missionUnitBreakdown);
        missionUnitBreakdown.AddChild(TacticalHudStyle.Label("BLUE GROUND FORCE BREAKDOWN", 14, TacticalHudStyle.Silver));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 24);
        grid.AddThemeConstantOverride("v_separation", 5);
        missionUnitBreakdown.AddChild(grid);
        AddRow("Unit type", "Deployed", "On field", "Credited kills", TacticalHudStyle.Silver);
        foreach (var unit in rows)
            AddRow(unit.Name, $"{unit.Deployed:N0}", $"{unit.Alive:N0}", $"{unit.Kills:N0}", TacticalHudStyle.Text);
        if (rows.Count == 0)
            missionUnitBreakdown.AddChild(TacticalHudStyle.Label("No Blue ground units deployed.", 14, TacticalHudStyle.Text));

        void AddRow(string name, string deployed, string alive, string kills, Color color)
        {
            var type = TacticalHudStyle.Label(name, 15, color);
            type.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            grid.AddChild(type);
            foreach (string value in new[] { deployed, alive, kills })
            {
                var cell = TacticalHudStyle.Label(value, 15, color, HorizontalAlignment.Right);
                cell.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                grid.AddChild(cell);
            }
        }
    }

    private void SelectReportTab(bool battlefield)
    {
        missionOverviewScroll.Visible = !battlefield;
        missionOverviewScroll.ScrollVertical = 0;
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
