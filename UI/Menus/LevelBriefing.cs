// Shows the selected campaign map and authored forces before deploying into gameplay.
using System;
using System.Linq;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public partial class LevelBriefing : Control
{
    internal CampaignDefinition Campaign { get; init; }
    internal LevelDefinition Level { get; init; }
    internal PackedScene MapScene { get; init; }
    private Label status;
    private Button deploy;
    private SkirmishArmyBudget armyBudget;
    private long redEstimatedStrength;
    private HFlowContainer blueRosterGrid;
    private Label blueRosterTotal, blueRosterEmpty;
    private ScrollContainer blueRosterScroll;
    private Control armyTransferOverlay;
    private const int MaxTransferIcons = 20;
    private static readonly Lazy<UnitRoster> BriefingRoster = new(() => EntityCreditPricing.LoadUnits().ReadRoster());
    private static readonly Color BriefingCyan = new("35cde9");
    private static readonly Color BriefingMuted = new("86afc3");
    private static readonly Color BriefingInk = new("08131f");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bool skirmish = CampaignCatalog.IsSkirmish(Campaign.Id);
        var background = new ColorRect { Color = skirmish ? new Color("050e18") : new Color("#121a25"),
            MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 24);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", skirmish ? 14 : 16);
        margin.AddChild(body);
        if (skirmish) BuildBriefingHeader(body);
        else AddLabel(body, $"{Campaign.DisplayName}   /   {Level.MenuName}", 30);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", skirmish ? 22 : 24);
        body.AddChild(columns);
        var preview = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = skirmish ? 1.25f : 2f };
        if (skirmish)
            preview.AddThemeStyleboxOverride("panel", BriefingBox(new Color("071725"), BriefingCyan, 12, 18));
        columns.AddChild(preview);
        if (skirmish) AttachBriefingFrame(preview, SciFiFrameStyle.Preview, BriefingCyan, extendGlow: true);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        columns.AddChild(scroll);
        var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddThemeConstantOverride("separation", skirmish ? 14 : 12);
        scroll.AddChild(details);

        var instance = MapScene.Instantiate();
        if (instance is CommandSandbox map)
        {
            if (skirmish && map.AutoBattlerRules is { } rules)
            {
                var mapPanel = new VBoxContainer();
                mapPanel.AddThemeConstantOverride("separation", 9);
                preview.AddChild(mapPanel);
                var mapHeader = new HBoxContainer();
                mapPanel.AddChild(mapHeader);
                var mapTitle = TacticalHudStyle.Label("TACTICAL MAP", 14, BriefingCyan);
                mapTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                mapHeader.AddChild(mapTitle);
                mapHeader.AddChild(TacticalHudStyle.Label("TOP-DOWN RECON", 12, BriefingMuted));
                BuildMapPreview(mapPanel, map, Campaign, Level, square: true);
                BuildMapLegend(mapPanel, map, rules);
                bool budgetMode = rules.SkirmishMode == AutoBattlerRules.ArmySelectionMode.CreditBudget;
                AddSkirmishBriefing(details, map, rules, budgetMode);
                if (budgetMode) AddArmyBuilder(columns, map);
            }
            else
            {
                BuildMapPreview(preview, map, Campaign, Level);
                AddForces(details, map);
            }
        }
        else
        {
            instance.Free();
            preview.AddChild(new Label { Text = "Map preview unavailable", HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center });
            AddLabel(details, "Enemy forces", 22);
            AddLabel(details, "No enemy roster available.", 16);
            AddLabel(details, "Player starting forces", 22);
            AddLabel(details, "No starting roster available.", 16);
        }
        if (!string.IsNullOrWhiteSpace(Level.Description))
        {
            if (skirmish)
            {
                var notes = BriefingPanel(details, BriefingCyan, sciFi: true);
                notes.AddChild(TacticalHudStyle.Label("MISSION NOTES", 14, BriefingMuted));
                AddLabel(notes, Level.Description, 16);
            }
            else AddLabel(details, Level.Description, 16);
        }

        if (CampaignCatalog.IsMission(Campaign.Id))
            details.AddChild(UIButtonFactory.Create("Headquarters Recruitment",
                () => Navigate(() => MenuNavigation.OpenHeadquarters(this, recruitment: true))));
        else if (!CampaignCatalog.IsSkirmish(Campaign.Id))
        {
            var upgrades = UIButtonFactory.Create("Upgrades / Recruit", () => { }, UIButtonStyle.Secondary);
            upgrades.Disabled = true;
            upgrades.TooltipText = "Coming soon";
            details.AddChild(upgrades);
        }
        status = AddLabel(body, "", 16);
        status.Hide();

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 16);
        body.AddChild(actions);
        var back = UIButtonFactory.Create(skirmish ? "‹  BACK" : "Back", Back, UIButtonStyle.Secondary);
        deploy = UIButtonFactory.Create(skirmish ? "DEPLOY  »" : "DEPLOY", Deploy, UIButtonStyle.Primary);
        if (skirmish)
        {
            StyleBriefingButton(back, primary: false, sciFi: true);
            StyleBriefingButton(deploy, primary: true, sciFi: true);
        }
        actions.AddChild(back);
        if (skirmish) actions.AddChild(BriefingRail());
        else actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        actions.AddChild(deploy);
        deploy.Disabled = armyBudget != null;
        if (deploy.Disabled) back.GrabFocus();
        else deploy.GrabFocus();
    }

    // =========================================================
    // Render the authored scene once, without running the battle simulation.
    internal static void BuildMapPreview(Control panel, CommandSandbox map, CampaignDefinition campaign, LevelDefinition level, bool square = false)
    {
        var frame = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(frame);
        var viewport = new SubViewport { Size = square ? new Vector2I(960, 960) : new Vector2I(960, 720), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true };
        frame.AddChild(viewport);
        map.AuthoringPreview = true;
        map.LevelSettings = level;
        viewport.AddChild(map);
        map.UpdateGroundBounds();
        try { map.GetNodeOrNull<WorldPaint>("WorldPaint")?.Compile(); }
        catch (InvalidOperationException error) { GD.PushWarning(error.Message); }
        LevelLayoutPreview.Build(map, redOnly: CampaignCatalog.IsTactical(campaign.Id), concealMines: true);

        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal,
            Size = map.MapSize * 1.08f, Far = 18000f };
        viewport.AddChild(camera);
        camera.Position = Vector3.Up * 8000f;
        camera.LookAt(Vector3.Zero, Vector3.Forward);
        camera.MakeCurrent();
        frame.Texture = viewport.GetTexture();
        viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private void AddSkirmishBriefing(Container details, CommandSandbox map, AutoBattlerRules rules, bool budgetMode)
    {
        Color blue = Factions.Color(Factions.Blue);
        Color red = Factions.Color(Factions.Red);
        var objective = BriefingPanel(details, BriefingCyan, sciFi: true);
        objective.AddChild(TacticalHudStyle.Label("◎  PRIMARY OBJECTIVE", 15, BriefingCyan));
        var objectiveText = AddLabel(objective, ObjectiveText(Campaign.Id), 19);
        objectiveText.AddThemeColorOverride("font_color", TacticalHudStyle.Text);

        var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
        var redForces = new SkirmishForceEstimate(map, catalog);
        redEstimatedStrength = redForces.Strength;
        var units = catalog.ReadRoster().Ground.Where(unit => unit != null).ToArray();
        AddRoster(details, "RED STARTING FORCES", red, redForces.Entries
            .Where(entry => entry.Unit != null).Select(entry => (entry.Unit, entry.Starting)), sciFi: true);
        AddOtherEnemyRosters(details, AuthoredGroundGroups(map), sciFi: true);
        long reserve = redForces.Entries.Sum(entry => entry.Reserve);
        if (reserve > 0) AddLabel(details, $"Red reinforcements  {reserve:N0} · {redForces.ReserveStrength:N0} estimated strength", 14);
        int defenses = redForces.Defenses;
        if (defenses > 0)
            AddLabel(details, $"{defenses:N0} starting defenses · Bring units that can attack structures.", 14);

        if (budgetMode)
        {
            (blueRosterGrid, blueRosterTotal, blueRosterEmpty) = BuildRoster(details, "BLUE STARTING FORCES", blue, sciFi: true);
            blueRosterScroll = details.GetParent<ScrollContainer>();
        }

        var allowed = rules.AllowedBlueUnitIds ?? Array.Empty<string>();
        if (!budgetMode) AddRoster(details, "YOUR PRESET ARMY", blue, units
            .Where(unit => allowed.Length == 0 || allowed.Contains(unit.Id))
            .Select(unit => (unit, rules.SkirmishArmy.TryGetValue(unit.Id, out int count) ? (long)count : 0L)), sciFi: true);

        if (CampaignCatalog.BattleType(Campaign.Id) == "Clash")
        {
            var support = BriefingPanel(details, BriefingCyan, sciFi: true);
            support.AddChild(TacticalHudStyle.Label("✚  SUPPORT ABILITIES", 15, BriefingCyan));
            support.AddChild(TacticalHudStyle.Label("EDITOR TEST CLASH", 12, BriefingMuted));
            var abilities = new HFlowContainer();
            abilities.AddThemeConstantOverride("h_separation", 8);
            abilities.AddThemeConstantOverride("v_separation", 6);
            support.AddChild(abilities);
            AddAbility(abilities, "◆  Precision Airstrike", "Bombards a marked position.");
            AddAbility(abilities, "✚  Repair Pod", "Deploys drones to repair allies.");
        }
    }

    private void AddArmyBuilder(Container columns, CommandSandbox map)
    {
        armyBudget = new SkirmishArmyBudget(map, SkirmishArmyBudget.DefaultArenaCapacity);
        armyTransferOverlay = new Control { MouseFilter = MouseFilterEnum.Ignore, ZIndex = 20 };
        AddChild(armyTransferOverlay);
        armyTransferOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var builder = BriefingPanel(columns, BriefingCyan, sciFi: true, extendGlow: true);
        builder.GetParent<Control>().SizeFlagsHorizontal = SizeFlags.ExpandFill;
        builder.GetParent<Control>().SizeFlagsStretchRatio = 1.45f;
        builder.AddChild(TacticalHudStyle.Label("BUILD BLUE ARMY", 16, BriefingCyan));
        var creditGreen = new Color("79e4a6");
        var summary = new HFlowContainer();
        builder.AddChild(summary);
        var balance = TacticalHudStyle.Label("", 17, creditGreen);
        var totals = TacticalHudStyle.Label("", 14, BriefingMuted);
        summary.AddChild(balance);
        summary.AddChild(totals);
        var strength = new HFlowContainer();
        builder.AddChild(strength);
        Color blue = Factions.Color(Factions.Blue).Lightened(.35f);
        Color red = Factions.Color(Factions.Red).Lightened(.3f);
        var blueStrength = TacticalHudStyle.Label("", 14, blue);
        strength.AddChild(blueStrength);
        strength.AddChild(TacticalHudStyle.Label($"Red {redEstimatedStrength:N0}", 14, red));
        var ratio = TacticalHudStyle.Label("", 13, BriefingMuted);
        strength.AddChild(ratio);
        var meter = new ProgressBar { ShowPercentage = false, MaxValue = 1,
            Step = .001, CustomMinimumSize = new Vector2(0, 6) };
        meter.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = red.Darkened(.55f) });
        meter.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = blue.Darkened(.2f) });
        builder.AddChild(meter);
        builder.AddChild(TacticalHudStyle.Label("Estimated strength · Defenses excluded", 12, BriefingMuted));
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        builder.AddChild(scroll);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(list);

        void Refresh()
        {
            balance.Text = $"{armyBudget.Credits - armyBudget.Spent:N0} / {armyBudget.Credits:N0} CR left";
            totals.Text = $"{armyBudget.Spent:N0} spent  ·  {armyBudget.Selected:N0} units";
            blueRosterTotal.Text = armyBudget.Selected.ToString("N0");
            blueRosterEmpty.Visible = armyBudget.Selected == 0;
            blueRosterGrid.Visible = armyBudget.Selected > 0;
            blueStrength.Text = $"Blue {armyBudget.Strength:N0}";
            ratio.Text = redEstimatedStrength > 0 ? $"{armyBudget.Strength / (double)redEstimatedStrength:P0} of Red" : "No Red unit rating";
            long combined = armyBudget.Strength + redEstimatedStrength;
            meter.Visible = combined > 0;
            meter.Value = combined > 0 ? armyBudget.Strength / (double)combined : 0;
            if (deploy != null) deploy.Disabled = armyBudget.Selected == 0;
        }

        var priceColumn = new List<Label>();
        var quantityColumn = new List<Label>();
        var costColumn = new List<Label>();

        // Each card has its own row, so share column widths across the available offers.
        static void MatchColumnWidths(List<Label> column)
        {
            if (column.Count == 0) return;
            float width = column.Max(label => label.GetCombinedMinimumSize().X);
            foreach (var label in column)
                label.CustomMinimumSize = new Vector2(width, 0);
        }

        foreach (var offer in armyBudget.Offers)
        {
            var (icon, slider, count, cost, unitPrice) = AddArmyOfferRow(list, offer.Unit, offer.Unit.DisplayName,
                offer.Unit.Role, offer.Price, offer.Unavailable, armyBudget.Maximum(offer), sciFi: true);
            if (slider == null) continue;
            priceColumn.Add(unitPrice);
            quantityColumn.Add(count);
            costColumn.Add(cost);
            var (tile, rosterIcon, rosterCount) = AddRosterChip(blueRosterGrid, offer.Unit, 0, Factions.Color(Factions.Blue), sciFi: true);
            tile.Hide();
            int committedQuantity = armyBudget.Quantity(offer.Unit.Id);
            bool dragging = false;
            Vector2? lastVisibleRosterCenter = null;

            // =========================================================
            // Mouse drags commit one visual transfer, not one per ValueChanged event.
            slider.DragStarted += () => dragging = true;
            slider.DragEnded += _ =>
            {
                dragging = false;
                int quantity = armyBudget.Quantity(offer.Unit.Id);
                int delta = quantity - committedQuantity;
                committedQuantity = quantity;
                if (delta != 0)
                    QueueArmyTransfer(offer.Unit, icon, rosterIcon, tile, scroll, delta, lastVisibleRosterCenter);
                lastVisibleRosterCenter = null;
            };
            slider.ValueChanged += value =>
            {
                int quantity = Math.Min((int)value, armyBudget.Maximum(offer));
                slider.SetValueNoSignal(quantity);
                // Remember the disappearing tile's position before hiding it on a refund to zero.
                if (quantity == 0 && tile.Visible && VisibleInScroll(rosterIcon, blueRosterScroll))
                    lastVisibleRosterCenter = rosterIcon.GetGlobalRect().GetCenter();
                armyBudget.SetQuantity(offer.Unit.Id, quantity);
                count.Text = $"×{quantity:N0}";
                cost.Text = $"{offer.Cost(quantity):N0} CR";
                if (count.GetMinimumSize().X > count.CustomMinimumSize.X) MatchColumnWidths(quantityColumn);
                if (cost.GetMinimumSize().X > cost.CustomMinimumSize.X) MatchColumnWidths(costColumn);
                rosterCount.Text = $"×{quantity:N0}";
                tile.Visible = quantity > 0;
                Refresh();

                // A track click may change the value before DragStarted. Defer baseline
                // synchronization so keyboard changes stay live without masquerading as a drag.
                if (!dragging)
                    Callable.From(() =>
                    {
                        if (!dragging) committedQuantity = armyBudget.Quantity(offer.Unit.Id);
                    }).CallDeferred();
            };
        }
        MatchColumnWidths(priceColumn);
        MatchColumnWidths(quantityColumn);
        MatchColumnWidths(costColumn);
        Refresh();
        try { armyBudget.ValidateMap(); }
        catch (InvalidOperationException error) { AddLabel(builder, error.Message, 14); }
    }

    // =========================================================
    // Shared Skirmish and Campaign purchase row. The caller owns the budget
    // and purchase semantics; the slider track retains its original range.
    internal static (UnitPlacementBar.UnitSilhouette Icon, HSlider Slider, Label Count, Label Cost, Label Price)
        AddArmyOfferRow(Container list, UnitDefinition unit, string displayName, string role,
            int price, string unavailable, int maximum, bool sciFi = false)
    {
        var creditGreen = new Color("79e4a6");
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", BriefingBox(new Color("101f2c"), BriefingMuted.Darkened(.35f), 5, 6));
        list.AddChild(card);
        if (sciFi) AttachBriefingFrame(card, SciFiFrameStyle.Minimal, BriefingCyan);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        card.AddChild(row);
        var icon = new UnitPlacementBar.UnitSilhouette();
        if (unit != null) SetUnitThumbnail(icon, unit);
        icon.CustomMinimumSize = new Vector2(28, 24);
        row.AddChild(icon);
        var name = new Label { Text = displayName, CustomMinimumSize = new Vector2(130, 0),
            ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            TooltipText = $"{displayName}\n{role}" };
        name.AddThemeFontSizeOverride("font_size", 14);
        row.AddChild(name);
        if (unavailable != null)
        {
            row.AddChild(TacticalHudStyle.Label(unavailable, 13, BriefingMuted));
            return (icon, null, null, null, null);
        }

        var unitPrice = TacticalHudStyle.Label($"{price:N0} CR/u", 12, creditGreen, HorizontalAlignment.Right);
        row.AddChild(unitPrice);
        var slider = new HSlider { Step = 1, Scrollable = false, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(56, 0), MaxValue = maximum,
            AccessibilityName = $"{displayName} quantity",
            TooltipText = $"Each unit costs {price:N0} Credits. The remaining budget limits how many you can add." };
        slider.Editable = maximum > 0;
        row.AddChild(slider);
        if (sciFi) SciFiUI.StyleSlider(slider);
        var count = TacticalHudStyle.Label("×0", 15, TacticalHudStyle.Text, HorizontalAlignment.Right);
        count.CustomMinimumSize = new Vector2(44, 0);
        row.AddChild(count);
        var cost = TacticalHudStyle.Label("0 CR", 14, creditGreen, HorizontalAlignment.Right);
        cost.CustomMinimumSize = new Vector2(72, 0);
        row.AddChild(cost);
        return (icon, slider, count, cost, unitPrice);
    }

    private static void AddAbility(Container parent, string title, string description)
    {
        var chip = new PanelContainer { TooltipText = description, MouseFilter = MouseFilterEnum.Pass };
        chip.AddThemeStyleboxOverride("panel", BriefingBox(new Color("102b3d"), BriefingCyan.Darkened(.35f), 7, 8));
        chip.AddChild(TacticalHudStyle.Label(title, 14, TacticalHudStyle.Text));
        parent.AddChild(chip);
        AttachBriefingFrame(chip, SciFiFrameStyle.Card, BriefingCyan);
    }

    internal static CommandUnitPlacement[] AuthoredGroundGroups(CommandSandbox map) =>
        map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren().OfType<CommandUnitPlacement>()
            .Where(group => group.Unit != null).ToArray() ?? Array.Empty<CommandUnitPlacement>();

    private static void AddOtherEnemyRosters(Container parent, CommandUnitPlacement[] groups, bool sciFi = false)
    {
        foreach (byte faction in Factions.DisplayOrder)
        {
            if (faction == Factions.Blue || faction == Factions.Red) continue;
            var roster = groups.Where(group => (byte)group.Faction == faction).GroupBy(group => group.Unit.Id)
                .Select(entry => (entry.First().Unit, entry.Sum(group => (long)group.SoldierCount))).ToArray();
            if (roster.Length > 0)
                AddRoster(parent, $"{Factions.Name(faction).ToUpperInvariant()} STARTING FORCES", Factions.Color(faction), roster, sciFi: sciFi);
        }
    }

    private static void AddRoster(Container parent, string title, Color color,
        IEnumerable<(UnitDefinition Unit, long Count)> roster, bool sciFi = false)
    {
        var entries = roster.Where(entry => entry.Count > 0).ToArray();
        var (grid, total, empty) = BuildRoster(parent, title, color, sciFi: sciFi);
        total.Text = entries.Sum(entry => entry.Count).ToString("N0");
        empty.Visible = entries.Length == 0;
        grid.Visible = entries.Length > 0;
        foreach (var (unit, count) in entries) AddRosterChip(grid, unit, count, color, sciFi: sciFi);
    }

    // =========================================================
    // Shared enemy, preset and live purchased-army roster treatment.
    internal static (HFlowContainer Grid, Label Total, Label Empty) BuildRoster(Container parent, string title, Color color, bool scrollRoster = false, bool sciFi = false)
    {
        var panel = BriefingPanel(parent, color, sciFi: sciFi);
        var heading = new HBoxContainer();
        heading.AddThemeConstantOverride("separation", 8);
        panel.AddChild(heading);
        var name = TacticalHudStyle.Label("◈  " + title, 16, color.Lightened(.35f));
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(name);
        var total = TacticalHudStyle.Label("0", 25, TacticalHudStyle.Text);
        heading.AddChild(total);
        var empty = AddLabel(panel, "No starting units", 14);
        var grid = new HFlowContainer { Visible = false };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 5);
        if (scrollRoster)
        {
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 48) };
            panel.AddChild(scroll);
            grid.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            scroll.AddChild(grid);
        }
        else panel.AddChild(grid);
        return (grid, total, empty);
    }

    private static void SetUnitThumbnail(UnitPlacementBar.UnitSilhouette icon, UnitDefinition unit)
    {
        var domain = BriefingRoster.Value.TryGetUnit(unit.Id, out var entry) ? entry.Domain : unit.Domain;
        icon.SetCatalogueUnit(new AuthoredUnit(unit, domain));
    }

    private static string GroundUnitName(UnitRoster roster, string id) =>
        roster.TryGetUnit(id, out var unit) && unit.Domain == UnitDomain.Ground ? unit.Definition.DisplayName : id;

    internal static (PanelContainer Tile, UnitPlacementBar.UnitSilhouette Icon, Label Quantity) AddRosterChip(
        HFlowContainer grid, UnitDefinition unit, long count, Color color, bool detailed = false, bool sciFi = false)
    {
        var normal = BriefingBox(BriefingInk.Lerp(color, .12f), color.Darkened(.36f), 4, 7);
        var hover = BriefingBox(BriefingInk.Lerp(color, .25f), color.Lightened(.3f), 4, 7);
        var tile = new PanelContainer { TooltipText = unit.DisplayName, MouseFilter = MouseFilterEnum.Pass,
            CustomMinimumSize = detailed ? new Vector2(176, 46) : new Vector2(100, 38) };
        // Preserve the faction-specific fill and hover feedback beneath the shared edge.
        if (sciFi && SciFiUIConfig.Current.EnableSciFiEffects)
        {
            PrepareBriefingFrameBox(normal, SciFiFrameStyle.Card);
            PrepareBriefingFrameBox(hover, SciFiFrameStyle.Card);
        }
        tile.AddThemeStyleboxOverride("panel", normal);
        tile.MouseEntered += () => tile.AddThemeStyleboxOverride("panel", hover);
        tile.MouseExited += () => tile.AddThemeStyleboxOverride("panel", normal);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 4);
        tile.AddChild(row);
        var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
        SetUnitThumbnail(icon, unit);
        icon.SetColor(color);
        row.AddChild(icon);
        var quantity = TacticalHudStyle.Label($"×{count:N0}", 14, TacticalHudStyle.Text, HorizontalAlignment.Right);
        quantity.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (detailed)
        {
            icon.CustomMinimumSize = new Vector2(38, 30);
            var labels = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            labels.AddThemeConstantOverride("separation", 0);
            row.AddChild(labels);
            var name = TacticalHudStyle.Label(unit.DisplayName, 13, TacticalHudStyle.Text);
            name.ClipText = true;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            labels.AddChild(name);
            quantity.HorizontalAlignment = HorizontalAlignment.Left;
            labels.AddChild(quantity);
            tile.TooltipText = $"{unit.DisplayName}\n{unit.Role}\nTier {unit.SizeTier:0.#} · {count * (long)unit.BattleRating:N0} total strength";
        }
        else row.AddChild(quantity);
        grid.AddChild(tile);
        if (sciFi && SciFiUIConfig.Current.EnableSciFiEffects)
            SciFiUI.AttachFrame(tile, SciFiFrameStyle.Card, color, showFill: false, extendGlow: false);
        return (tile, icon, quantity);
    }

    // =========================================================
    // Transfers are presentation-only and use a non-interactive overlay above both scroll columns.
    private static bool VisibleInScroll(Control control, ScrollContainer scroll) =>
        control.IsVisibleInTree() && scroll.GetGlobalRect().HasPoint(control.GetGlobalRect().GetCenter());

    private void QueueArmyTransfer(UnitDefinition unit, Control builderIcon, Control rosterIcon,
        Control tile, ScrollContainer builderScroll, int delta, Vector2? removedCenter)
    {
        // A newly shown/wrapped chip needs a container layout pass before its endpoint is read.
        var layout = CreateTween();
        layout.TweenInterval(.035);
        layout.TweenCallback(Callable.From(() =>
        {
            if (!VisibleInScroll(builderIcon, builderScroll)) return;
            Vector2 rosterCenter;
            if (tile.Visible && VisibleInScroll(rosterIcon, blueRosterScroll))
                rosterCenter = rosterIcon.GetGlobalRect().GetCenter();
            else if (delta < 0 && removedCenter.HasValue &&
                     blueRosterScroll.GetGlobalRect().HasPoint(removedCenter.Value))
                rosterCenter = removedCenter.Value;
            else if (VisibleInScroll(blueRosterTotal, blueRosterScroll))
                rosterCenter = blueRosterTotal.GetGlobalRect().GetCenter();
            else return;

            Vector2 builderCenter = builderIcon.GetGlobalRect().GetCenter();
            var inverse = armyTransferOverlay.GetGlobalTransform().AffineInverse();
            Vector2 from = inverse * (delta > 0 ? builderCenter : rosterCenter);
            Vector2 to = inverse * (delta > 0 ? rosterCenter : builderCenter);
            int count = Math.Min(Math.Clamp((Math.Abs(delta) + 9) / 10, 1, 5),
                MaxTransferIcons - armyTransferOverlay.GetChildCount());
            for (int i = 0; i < count; i++)
            {
                var moving = new UnitPlacementBar.UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
                SetUnitThumbnail(moving, unit);
                moving.SetColor(Factions.Color(Factions.Blue).Lightened(.15f));
                armyTransferOverlay.AddChild(moving);
                moving.Size = new Vector2(28, 24);
                Vector2 half = moving.Size * .5f;
                moving.PivotOffset = half;
                moving.Scale = Vector2.One * .78f;
                moving.Position = from - half;
                moving.Modulate = new Color(1f, 1f, 1f, 0f);
                var tween = moving.CreateTween();
                tween.TweenInterval(i * .055);
                tween.TweenProperty(moving, "modulate:a", .95f, .045);
                tween.Parallel().TweenProperty(moving, "position", to - half, .38)
                    .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
                tween.Parallel().TweenProperty(moving, "modulate:a", 0f, .12).SetDelay(.26);
                tween.TweenCallback(Callable.From(moving.QueueFree));
            }
        }));
    }

    // =========================================================
    // Local briefing treatment: keep shared HUD and other menu screens unchanged.
    private static StyleBoxFlat BriefingBox(Color fill, Color edge, int padding, int bevel)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill, BorderColor = new Color(edge, .8f),
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 2,
            CornerRadiusTopLeft = bevel, CornerRadiusBottomRight = bevel, CornerDetail = 1,
            ContentMarginLeft = padding + 4, ContentMarginRight = padding + 4,
            ContentMarginTop = padding, ContentMarginBottom = padding,
            AntiAliasing = true
        };
        return box;
    }

    // The shared glow owns the edge. Keep the local navy/faction-tinted fill
    // and explicit content margins; match the shared chamfer on all corners.
    private static void PrepareBriefingFrameBox(StyleBoxFlat box, SciFiFrameStyle preset)
    {
        float scale = preset switch
        {
            SciFiFrameStyle.Window => 1f,
            SciFiFrameStyle.Header => .55f,
            SciFiFrameStyle.Preview => .85f,
            SciFiFrameStyle.Card => .6f,
            SciFiFrameStyle.Minimal => .35f,
            _ => .8f
        };
        box.SetCornerRadiusAll(Mathf.RoundToInt(SciFiUIConfig.Current.CornerChamfer * scale));
        box.BorderColor = Colors.Transparent;
    }

    internal static void AttachBriefingFrame(PanelContainer host, SciFiFrameStyle preset, Color accent, bool extendGlow = false)
    {
        if (!SciFiUIConfig.Current.EnableSciFiEffects) return;
        if (host.GetThemeStylebox("panel") is StyleBoxFlat original)
        {
            var fill = (StyleBoxFlat)original.Duplicate();
            PrepareBriefingFrameBox(fill, preset);
            host.AddThemeStyleboxOverride("panel", fill);
        }
        // Cyan chrome inherits the shared default; faction-specific panels keep
        // explicit accents. Dense lists use in-bounds glow to respect clipping.
        Color? overrideAccent = accent == BriefingCyan ? null : accent;
        SciFiUI.AttachFrame(host, preset, accent: overrideAccent, showFill: false, extendGlow: extendGlow);
    }

    internal static VBoxContainer BriefingPanel(Container parent, Color accent, bool sciFi = false,
        SciFiFrameStyle preset = SciFiFrameStyle.Panel, bool extendGlow = false)
    {
        var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", BriefingBox(BriefingInk.Lerp(accent, .065f), accent, 10, 12));
        var contents = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        contents.AddThemeConstantOverride("separation", 6);
        frame.AddChild(contents);
        parent.AddChild(frame);
        if (sciFi) AttachBriefingFrame(frame, preset, accent, extendGlow);
        return contents;
    }

    private void BuildBriefingHeader(Container parent)
    {
        var header = BriefingPanel(parent, BriefingCyan, sciFi: true, preset: SciFiFrameStyle.Window, extendGlow: true);
        var title = new HBoxContainer();
        title.AddThemeConstantOverride("separation", 16);
        header.AddChild(title);
        var mark = TacticalHudStyle.Label("//", 30, BriefingCyan);
        mark.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        title.AddChild(mark);
        var mode = TacticalHudStyle.Label($"SKIRMISHES / {Campaign.DisplayName.ToUpperInvariant()}", 15, BriefingMuted);
        mode.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        title.AddChild(mode);
        title.AddChild(TacticalHudStyle.Label("/", 24, BriefingCyan.Darkened(.35f)));
        var levelName = TacticalHudStyle.Label(Level.MenuName.ToUpperInvariant(), 28, TacticalHudStyle.Text);
        levelName.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        title.AddChild(levelName);
        title.AddChild(BriefingRail());
    }

    private static Control BriefingRail()
    {
        return new ColorRect
        {
            Color = BriefingCyan.Darkened(.65f),
            CustomMinimumSize = new Vector2(0, 2),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore
        };
    }

    private static void BuildMapLegend(Container parent, CommandSandbox map, AutoBattlerRules rules)
    {
        var footer = BriefingPanel(parent, BriefingCyan.Darkened(.35f), sciFi: true, preset: SciFiFrameStyle.Header);
        var legend = new HFlowContainer();
        legend.AddThemeConstantOverride("h_separation", 14);
        legend.AddThemeConstantOverride("v_separation", 4);
        footer.AddChild(legend);
        legend.AddChild(TacticalHudStyle.Label($"▧  MAP SIZE  {map.MapSize:0} × {map.MapSize:0}", 13, TacticalHudStyle.Text));
        if (!rules.MultiFactionDeployment && rules.LineAxis != AutoBattlerRules.DeploymentAxis.Disabled)
            legend.AddChild(TacticalHudStyle.Label("│  Deployment divider", 13, BriefingMuted));
        var groups = AuthoredGroundGroups(map);
        foreach (byte faction in Factions.DisplayOrder)
            if (faction == Factions.Red || (faction != Factions.Blue && groups.Any(group => (byte)group.Faction == faction)))
                legend.AddChild(TacticalHudStyle.Label($"▪  {Factions.Name(faction)} starting positions", 13,
                    Factions.Color(faction).Lightened(.35f)));
    }

    internal static void StyleBriefingButton(Button button, bool primary, bool sciFi = false)
    {
        var accent = primary ? BriefingCyan : BriefingMuted;
        var fill = primary ? new Color("10465b") : new Color("112536");
        var normal = BriefingBox(fill, accent, 10, 15);
        var hover = BriefingBox(fill.Lightened(.14f), accent.Lightened(.2f), 10, 15);
        var pressed = BriefingBox(fill.Darkened(.18f), accent, 10, 15);
        var focus = BriefingBox(Colors.Transparent, accent.Lightened(.25f), 10, 15);
        focus.DrawCenter = false;
        focus.SetBorderWidthAll(2);
        if (primary)
        {
            normal.ShadowColor = new Color(BriefingCyan, .24f);
            normal.ShadowSize = 5;
            hover.ShadowColor = new Color(BriefingCyan, .36f);
            hover.ShadowSize = 7;
        }
        button.CustomMinimumSize = new Vector2(primary ? 190 : 120, 52);
        button.AddThemeFontSizeOverride("font_size", primary ? 23 : 17);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("hover_pressed", pressed);
        button.AddThemeStyleboxOverride("focus", focus);
        if (sciFi)
            SciFiUI.StyleButton(button, primary ? SciFiButtonStyle.Primary : SciFiButtonStyle.Secondary);
    }

    internal static string ObjectiveText(string campaignId) => CampaignCatalog.BattleType(campaignId) switch
    {
        "Offense" => "Destroy the Red Citadel.",
        "Defense" => "Protect the Blue Citadel and repel the Red assault.",
        _ => "Eliminate enemy soldiers and defenses."
    };

    private void AddForces(Container details, CommandSandbox map)
    {
        var groups = AuthoredGroundGroups(map);
        long Count(CommandUnitPlacement.Team team) => groups.Where(group => group.Faction == team).Sum(group => (long)group.SoldierCount);

        AddLabel(details, "Enemy forces", 22);
        if (!CampaignCatalog.IsTactical(Campaign.Id))
            AddLabel(details, $"Starting units: {Count(CommandUnitPlacement.Team.Red):N0}", 16);
        var defenses = map.GetNodeOrNull<Node3D>("StartingDefenses")?.GetChildren().OfType<CommandLaserPlacement>()
            .Where(defense => !defense.EffectiveDefinition.ProximityMine).ToArray() ?? Array.Empty<CommandLaserPlacement>();
        int redDefenses = defenses.Count(defense => defense.Red);
        if (redDefenses > 0) AddLabel(details, $"Starting defenses: {redDefenses:N0}", 16);
        if (map.AutoBattlerRules == null)
        {
            long reinforcements = map.WaveDefinitions.Where(wave => wave != null)
                .Sum(wave => wave.Enemies.Values.Sum(count => (long)count));
            AddLabel(details, $"Incoming waves: {map.WaveDefinitions.Count:N0} · {reinforcements:N0} units", 16);
        }

        if (CampaignCatalog.IsTactical(Campaign.Id) && map.AutoBattlerRules is AutoBattlerRules rules)
        {
            AddRoster(details, "RED STARTING FORCES", Factions.Color(Factions.Red),
                groups.Where(group => group.Faction == CommandUnitPlacement.Team.Red).GroupBy(group => group.Unit.Id)
                    .Select(entry => (entry.First().Unit, entry.Sum(group => (long)group.SoldierCount))));
            AddOtherEnemyRosters(details, groups);
            AddLabel(details, "Objective", 22);
            AddLabel(details, ObjectiveText(Campaign.Id), 16);
            if (redDefenses > 0) AddLabel(details, "Deploy units that can attack structures to destroy Red defenses.", 16);
            AddLabel(details, "Owned army", 22);
            var allowed = rules.AllowedBlueUnitIds ?? Array.Empty<string>();
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
            if (allowed.Length > 0)
            {
                var roster = catalog.ReadRoster();
                var names = allowed.Select(id => GroundUnitName(roster, id));
                AddLabel(details, "Map allows: " + string.Join(", ", names), 16);
            }
            try
            {
                var owned = AutoBattlerCampaignStore.Open(ProfileStore.Selected.Id, out _);
                bool any = false;
                foreach (var unit in catalog.ReadRoster().Ground)
                {
                    if (unit == null || owned.Owned(unit.Id) == 0 || (allowed.Length > 0 && !allowed.Contains(unit.Id))) continue;
                    AddLabel(details, $"{unit.DisplayName} × {owned.Owned(unit.Id):N0}", 16);
                    any = true;
                }
                if (!any) AddLabel(details, "No eligible soldiers owned. Visit Headquarters to recruit.", 16);
            }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                AddLabel(details, error.Message, 16);
            }
            return;
        }

        AddLabel(details, "Player starting forces", 22);
        if (map.AutoBattlerRules is AutoBattlerRules legacyRules)
        {
            AddLabel(details, $"Deployment allowance: {legacyRules.BlueUnitLimit:N0} units", 16);
            var allowed = legacyRules.AllowedBlueUnitIds;
            if (allowed.Length > 0)
            {
                var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
                var roster = catalog.ReadRoster();
                var names = allowed.Select(id => GroundUnitName(roster, id));
                AddLabel(details, "Available units: " + string.Join(", ", names), 16);
            }
            return;
        }

        long blue = Count(CommandUnitPlacement.Team.Blue) + (map.SpawnDefaultBlueSquad ? CommandMovement.SquadSize : 0);
        AddLabel(details, $"Starting units: {blue:N0}", 16);
        foreach (var roster in groups.Where(group => group.Faction == CommandUnitPlacement.Team.Blue)
                     .GroupBy(group => group.Unit.DisplayName))
            AddLabel(details, $"{roster.Key} × {roster.Sum(group => (long)group.SoldierCount):N0}", 16);
        if (map.SpawnDefaultBlueSquad) AddLabel(details, $"Default infantry squad × {CommandMovement.SquadSize:N0}", 16);
        AddLabel(details, $"Starting defenses: {defenses.Count(defense => !defense.Red):N0}", 16);
        AddLabel(details, $"Starting Carbon: {map.StartingCarbon:N0}", 16);
    }

    private static Label AddLabel(Control parent, string text, int size)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(label);
        return label;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Back();
    }

    private void Back() => Navigate(() => MenuNavigation.ReturnToCampaign(this, Campaign.Id));

    private void Deploy() => Navigate(() => LevelLauncher.Launch(this, Campaign.Id, Level.Id, armyBudget?.CopySelection()));

    private void Navigate(Action action)
    {
        try { action(); }
        catch (InvalidOperationException error)
        {
            status.Text = error.Message;
            status.Show();
        }
    }
}
