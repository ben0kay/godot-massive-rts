// Presents the profile campaign and commits validated actions before refreshing the strategic map.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class ConquestScreen : Control
{
    [Export] public ConquestPresentation Presentation { get; set; } = new();
    private ConquestStore store;
    private PanelContainer territoryFrame;
    private Label biomeIcon;
    private Button openProduction;
    private Button openTransfer;
    private Button openConstruction;
    private Button openRecruit;
    private AcceptDialog productionDialog;
    private AcceptDialog transferDialog;
    private AcceptDialog constructionDialog;
    private AcceptDialog recruitDialog;
    private ConquestCampaign campaign;
    private IReadOnlyDictionary<string, string> units;
    private IReadOnlyDictionary<string, int> ratings;
    private Label siteDetails;
    private OptionButton production;
    private OptionButton transferUnit;
    private SpinBox transferCount;
    private Button build;
    private Button produce;
    private Button recruit;
    private Button toArmy;
    private Button toGarrison;
    private Button resolve;
    private string territoryId;
    private string armyId;
    private ConquestMap map;
    private Label turn;
    private Label territory;
    private Label orders;
    private Label roster;
    private Label status;
    private Button stationed;
    private PanelContainer armyFrame;
    private Button endTurn;
    private Button move;
    private Button cancelEncounter;

    // =========================================================
    // Build shared menu controls around a clipped strategic viewport.
    public override void _Ready()
    {
        if (ProfileStore.Selected == null)
        {
            Callable.From(() => MenuNavigation.Open(this, MenuNavigation.Boot)).CallDeferred();
            return;
        }

        map = new ConquestMap(Presentation) { MouseFilter = MouseFilterEnum.Stop };
        map.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(map);
        map.TerritorySelected += SelectTerritory;
        map.ArmySelected += SelectArmy;
        BuildInterface();

        Run(() =>
        {
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres")
                ?? throw new InvalidOperationException("Unit catalogue unavailable.");
            var definitions = catalog.ReadRoster().All.Select(entry => entry.Definition).Where(unit => unit != null).ToArray();
            units = definitions.ToDictionary(unit => unit.Id, unit =>
                string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.Id : unit.DisplayName, StringComparer.Ordinal);
            ratings = definitions.ToDictionary(unit => unit.Id, unit => unit.BattleRating, StringComparer.Ordinal);
            if (ConquestCampaign.Recipes.Any(recipe => !units.ContainsKey(recipe.UnitId)))
                throw new InvalidOperationException("The unit catalogue is missing a Conquest recipe unit.");
            store = new ConquestStore(ProfileStore.Selected.Id, ratings);
            foreach (var recipe in ConquestCampaign.Recipes)
                production.AddItem($"{recipe.Count} {units[recipe.UnitId]} · " +
                    (recipe.Credits is int cost ? $"{cost:N0} CR" : "Price unconfigured"));
            production.Select(0);
            campaign = store.Open(out bool recovered);
            var army = campaign.Armies.Values.FirstOrDefault(army => army.Faction == ConquestFaction.Blue);
            armyId = campaign.Pending == null ? army?.Id : campaign.ActiveFaction == ConquestFaction.Blue
                ? campaign.Pending.AttackerId : campaign.Pending.DefenderId;
            territoryId = campaign.Pending?.TerritoryId ?? army?.TerritoryId ?? ConquestWorld.Territories.Keys.First();
            Refresh();
            if (recovered) status.Text = "Recovered Conquest from the previous backup.";
        });
    }

    // =========================================================
    // A command strip and bottom dock overlay the viewport without trapping map input.
    private void BuildInterface()
    {
        var toolbar = new HBoxContainer();
        Dock(toolbar, LayoutPreset.TopWide);
        var heading = TacticalHudStyle.Label("◆   CONQUEST", 24, new Color("a7dfff"));
        toolbar.AddChild(heading);
        turn = TacticalHudStyle.Label("", 16, TacticalHudStyle.Text, HorizontalAlignment.Center);
        turn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        toolbar.AddChild(turn);
        toolbar.AddChild(UIButtonFactory.Create("Reset View", map.ResetView, UIButtonStyle.Compact));
        toolbar.AddChild(UIButtonFactory.Create("Campaign", Back, UIButtonStyle.Compact));
        endTurn = UIButtonFactory.Create("End Turn  »", EndTurn, UIButtonStyle.Primary);
        endTurn.Disabled = true;
        toolbar.AddChild(endTurn);

        var dock = new HBoxContainer();
        Dock(dock, LayoutPreset.BottomWide);
        var left = Panel(dock, 258, out territoryFrame);
        territoryFrame.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        var title = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        left.AddChild(title);
        biomeIcon = TacticalHudStyle.Label("◆", 24, TacticalHudStyle.Silver);
        title.AddChild(biomeIcon);
        territory = MenuLayout.Label("");
        territory.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.AddChild(territory);
        siteDetails = MenuLayout.Label("", muted: true);
        left.AddChild(siteDetails);
        stationed = UIButtonFactory.Create("Inspect Commander", () =>
        {
            var here = campaign.ArmyAt(territoryId);
            if (here != null) SelectArmy(here.Id);
        }, UIButtonStyle.Compact);
        stationed.Hide();
        left.AddChild(stationed);

        var center = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkEnd, MouseFilter = MouseFilterEnum.Ignore
        };
        dock.AddChild(center);
        var actionContent = Panel(center, 0, out _);
        orders = MenuLayout.Label("", muted: true);
        actionContent.AddChild(orders);
        var actions = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        actions.AddThemeConstantOverride("h_separation", 6);
        actionContent.AddChild(actions);
        move = ActionButton(actions, "Move Army", Move, UIButtonStyle.Primary);
        cancelEncounter = ActionButton(actions, "Withdraw Attack", CancelEncounter);
        resolve = ActionButton(actions, "Auto-resolve", Resolve, UIButtonStyle.Primary);
        openProduction = ActionButton(actions, "Produce Units", () => ShowDialog(productionDialog));
        openConstruction = ActionButton(actions, "Build Fabricator", () => ShowDialog(constructionDialog));
        openRecruit = ActionButton(actions, "Recruit Commander", () => ShowDialog(recruitDialog));
        openTransfer = ActionButton(actions, "Transfer Units", () => ShowDialog(transferDialog));
        status = MenuLayout.Label("", muted: true);
        actionContent.AddChild(status);
        center.AddChild(TacticalHudStyle.Label("Right/middle drag or WASD  ·  Scroll zoom  ·  Q/E rotate", 13,
            TacticalHudStyle.Silver, HorizontalAlignment.Center));

        var right = Panel(dock, 238, out armyFrame);
        armyFrame.SizeFlagsVertical = SizeFlags.ShrinkEnd;
        right.AddChild(TacticalHudStyle.Label("COMMANDER", 14, TacticalHudStyle.Silver));
        var rosterScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 134), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        right.AddChild(rosterScroll);
        roster = MenuLayout.Label("");
        roster.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        rosterScroll.AddChild(roster);
        armyFrame.Hide();
        BuildManagement();
    }

    private void Dock(HBoxContainer row, LayoutPreset preset)
    {
        var frame = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(preset);
        if (preset == LayoutPreset.BottomWide) frame.GrowVertical = GrowDirection.Begin;
        frame.AddThemeStyleboxOverride("panel", Frame(new Color("4c8ab4"), .88f));
        frame.AddChild(row);
        row.MouseFilter = MouseFilterEnum.Ignore;
        row.AddThemeConstantOverride("separation", 9);
    }

    private static VBoxContainer Panel(Container parent, float width, out PanelContainer frame)
    {
        frame = new PanelContainer { CustomMinimumSize = new Vector2(width, 0), MouseFilter = MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", Frame(new Color("467293"), .76f));
        parent.AddChild(frame);
        var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        frame.AddChild(content);
        return content;
    }

    private static StyleBoxFlat Frame(Color accent, float opacity) => new()
    {
        BgColor = new Color(.033f, .064f, .098f, opacity), BorderColor = accent,
        BorderWidthTop = 1, BorderWidthBottom = 2, BorderWidthLeft = 1, BorderWidthRight = 1,
        CornerRadiusTopLeft = 12, CornerRadiusBottomRight = 12, CornerDetail = 1,
        ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 7, ContentMarginBottom = 7
    };

    private static Button ActionButton(Container container, string text, Action action, UIButtonStyle style = UIButtonStyle.Compact)
    {
        var button = UIButtonFactory.Create(text, action, style);
        button.Hide();
        container.AddChild(button);
        return button;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
    }

    private void Back() => Run(() => MenuNavigation.Open(this, MenuNavigation.Main));

    private void SelectTerritory(string id)
    {
        territoryId = id;
        status.Text = "";
        Refresh();
    }

    private void SelectArmy(string id)
    {
        armyId = id;
        SelectTerritory(campaign.Armies[id].TerritoryId);
    }

    private void Move()
    {
        bool defended = campaign.IsDefended(territoryId, campaign.ActiveFaction);
        var target = ConquestWorld.Territories[territoryId];
        bool capture = campaign.Owners[territoryId] != campaign.ActiveFaction;
        Update(() => campaign.Move(armyId, territoryId), defended
            ? $"Encounter registered at {target.Name}."
            : capture ? $"Captured {target.Name}." : $"Moved to {target.Name}.");
    }

    private void CancelEncounter()
    {
        string origin = campaign.Pending.OriginId;
        Update(campaign.CancelEncounter, "Encounter canceled. The commander is ready to move.", origin);
    }

    // =========================================================
    // Publish a new view only after the action and its save both succeed.
    private void Update(Func<ConquestCampaign> action, string message, string selection = null) => Run(() =>
    {
        var next = action();
        store.Save(next);
        campaign = next;
        territoryId = selection ?? territoryId;
        if (next.Pending != null) territoryId = next.Pending.TerritoryId;
        if (armyId != null && !next.Armies.ContainsKey(armyId)) armyId = null;
        armyId ??= next.Armies.Values.FirstOrDefault(army => army.Faction == ConquestFaction.Blue)?.Id;
        Refresh();
        status.Text = message;
        if (map.ModalOpen)
        {
            // Show the saved queue, roster, and status beside the map after committing.
            constructionDialog.Hide();
            productionDialog.Hide();
            recruitDialog.Hide();
            transferDialog.Hide();
        }
    });

    private void Refresh()
    {
        map.SetCampaign(campaign, territoryId, armyId);
        turn.Text = $"Turn {campaign.Turn} · {campaign.ActiveFaction}\n{campaign.BlueCredits:N0} cr (+{campaign.Income(ConquestFaction.Blue):N0}/round)  |  {campaign.Armies.Values.Count(army => army.Faction == ConquestFaction.Blue)} commanders";
        var selected = ConquestWorld.Territories[territoryId];
        territory.Text = $"{selected.Name}\n{campaign.Owners[territoryId]} · {selected.Biome}";
        var tint = ConquestMap.FactionColor(campaign.Owners[territoryId]);
        territory.AddThemeColorOverride("font_color", tint);
        territoryFrame.AddThemeStyleboxOverride("panel", Frame(tint.Darkened(.22f), .87f));
        biomeIcon.Text = selected.Biome switch
        {
            ConquestBiome.Volcanic => "▲", ConquestBiome.Highlands => "◭",
            ConquestBiome.Woodland => "♠", ConquestBiome.Wetlands => "≈", _ => "▰"
        };
        biomeIcon.AddThemeColorOverride("font_color", ConquestGeography.BiomeColor(selected.Biome).Lightened(.32f));
        stationed.Visible = campaign.ArmyAt(territoryId) is { } here && here.Id != armyId;

        var active = armyId == null ? null : campaign.Armies[armyId];
        armyFrame.Visible = active != null;
        if (active != null)
        {
            long total = active.Roster.Values.Sum(count => (long)count);
            roster.Text = $"{active.Name} · {active.Faction}\n{ConquestWorld.Territories[active.TerritoryId].Name} · {total:N0} units\n" +
                $"Movement {active.MovesLeft}/{ConquestCampaign.MovementAllowance}\n" +
                string.Join("\n", active.Roster.Select(entry => $"{units[entry.Key]}  ×{entry.Value:N0}"));
        }

        string blocked = campaign.MoveBlocked(armyId, territoryId);
        bool defended = campaign.IsDefended(territoryId, campaign.ActiveFaction);
        move.Text = defended ? "Attack Territory" : "Move Army";
        move.Visible = active?.Faction == ConquestFaction.Blue && territoryId != active.TerritoryId && campaign.Pending == null;
        move.TooltipText = blocked ?? "";
        move.Disabled = blocked != null || campaign.ActiveFaction != ConquestFaction.Blue;
        orders.Text = blocked ?? (defended ? "Defended territory. Moving here starts an encounter." : "Adjacent territory is within movement range.");
        if (campaign.Pending is { } pending)
        {
            var (attack, defense) = campaign.BattleStrengths(pending, ratings);
            string defenderName = pending.DefenderId == null ? "Territory defenses" : campaign.Armies[pending.DefenderId].Name;
            orders.Text = $"Battle at {ConquestWorld.Territories[pending.TerritoryId].Name}\n" +
                $"{campaign.Armies[pending.AttackerId].Name} vs {defenderName}\n" +
                $"Attack {attack:N0} · Defense {defense:N0}\nLosing troops are eliminated. Ties favor the defender.";
        }
        else if (active?.Faction == ConquestFaction.Blue && active.MovesLeft > 0 &&
            territoryId == active.TerritoryId && campaign.Victor == ConquestFaction.Neutral)
            orders.Text = "Select an outlined destination to issue a move order.";
        else if (campaign.Victor != ConquestFaction.Neutral)
            orders.Text = $"{campaign.Victor} wins the campaign.";
        if (campaign.Pending == null && campaign.LastBattle is { } result)
            orders.Text += $"\n\nLast battle · {ConquestWorld.Territories[result.TerritoryId].Name}\n" +
                $"{result.Winner} won · Losses {result.AttackerLosses:N0} attacking, {result.DefenderLosses:N0} defending";

        endTurn.Disabled = campaign.Pending != null || campaign.Victor != ConquestFaction.Neutral;
        resolve.Visible = campaign.Pending != null;
        cancelEncounter.Visible = campaign.Pending != null && campaign.ActiveFaction == ConquestFaction.Blue;
        RefreshManagement();
    }

    private void EndTurn() => Update(() => campaign.EndTurn(ratings), "Red acted. Check the map for changes or a pending attack.");

    private void Resolve()
    {
        var encounter = campaign.Pending;
        Update(() => campaign.Resolve(encounter.Id, ratings), "Battle resolved.", encounter.TerritoryId);
    }

    // =========================================================
    // Keep economic orders and transfers in the selected territory's inspector.
    private void BuildManagement()
    {
        constructionDialog = Dialog("Build Fabricator", out var construction);
        construction.AddChild(MenuLayout.Label($"Cost {ConquestCampaign.FabricatorCost:N0} Credits. Construction completes next round.", muted: true));
        build = UIButtonFactory.Create("Queue Construction", () =>
            Update(() => campaign.QueueOrder(territoryId, null), "Fabricator queued."));
        construction.AddChild(build);

        productionDialog = Dialog("Produce Units", out var productionContent);
        productionContent.AddChild(MenuLayout.Label("Select a batch. Units arrive in the local garrison next round.", muted: true));
        production = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        production.ItemSelected += _ => RefreshManagementButtons();
        productionContent.AddChild(production);
        produce = UIButtonFactory.Create("Queue Unit Batch", () =>
            Update(() => campaign.QueueOrder(territoryId, SelectedRecipe()), "Unit batch queued."));
        productionContent.AddChild(produce);

        recruitDialog = Dialog("Recruit Commander", out var recruitment);
        recruitment.AddChild(MenuLayout.Label($"Cost {ConquestCampaign.CommanderCost:N0} Credits. The local garrison forms the new army.", muted: true));
        recruit = UIButtonFactory.Create("Recruit Commander", () =>
            Update(() => campaign.Recruit(territoryId), "Commander recruited from the garrison."));
        recruitment.AddChild(recruit);

        transferDialog = Dialog("Transfer Units", out var transfers);
        transferUnit = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false };
        transferUnit.ItemSelected += _ => RefreshManagementButtons();
        transfers.AddChild(transferUnit);
        transferCount = new SpinBox { MinValue = 1, MaxValue = 100_000, Step = 1, Value = 1 };
        transferCount.ValueChanged += _ => RefreshManagementButtons();
        transfers.AddChild(transferCount);
        toArmy = UIButtonFactory.Create("Transfer to Army", () => Transfer(true));
        transfers.AddChild(toArmy);
        toGarrison = UIButtonFactory.Create("Transfer to Garrison", () => Transfer(false));
        transfers.AddChild(toGarrison);
    }

    private AcceptDialog Dialog(string title, out VBoxContainer content)
    {
        var dialog = new AcceptDialog { Title = title, Exclusive = true };
        AddChild(dialog);
        dialog.GetOkButton().Text = "Close";
        dialog.VisibilityChanged += () => map.ModalOpen =
            constructionDialog?.Visible == true || productionDialog?.Visible == true ||
            recruitDialog?.Visible == true || transferDialog?.Visible == true;
        content = new VBoxContainer { CustomMinimumSize = new Vector2(365, 0) };
        dialog.AddChild(content);
        return dialog;
    }

    private static void ShowDialog(AcceptDialog dialog) => dialog.PopupCentered();

    private ConquestRecipe SelectedRecipe() => ConquestCampaign.Recipes[production.Selected];
    private string TransferUnitId() => transferUnit.GetItemMetadata(transferUnit.Selected).AsString();

    private void Transfer(bool toField) => Update(
        () => campaign.Transfer(territoryId, TransferUnitId(), (int)transferCount.Value, toField), "Troops transferred.");

    private void RefreshManagement()
    {
        var site = campaign.SiteAt(territoryId);
        string queue = site?.Order is { } order
            ? $"\nQueued for next round · {(order.UnitId == null ? "Fabricator" : units[order.UnitId])}"
            : "";
        string garrison = site?.Garrison.Count > 0
            ? string.Join(", ", site.Garrison.Select(entry => $"{entry.Value:N0} {units[entry.Key]}"))
            : "Empty";
        int income = campaign.Owners[territoryId] == ConquestFaction.Neutral ? 0 : ConquestCampaign.IncomeAt(territoryId);
        siteDetails.Text = $"Income {income:N0} cr/round · {(site?.Fabricator == true ? "Fabricator active" : "No Fabricator")}" +
            queue + $"\nGarrison · {garrison}";

        bool blue = campaign.Owners[territoryId] == ConquestFaction.Blue;
        var army = campaign.ArmyAt(territoryId);
        openConstruction.Visible = blue && site?.Fabricator != true;
        openProduction.Visible = blue && site?.Fabricator == true;
        openRecruit.Visible = blue && site?.Fabricator == true && army == null;
        openTransfer.Visible = blue && army != null;
        string previous = transferUnit.Selected < 0 ? null : TransferUnitId();
        transferUnit.Clear();
        if (blue && army != null)
            foreach (string id in army.Roster.Keys.Concat(site?.Garrison.Keys.AsEnumerable() ?? Enumerable.Empty<string>())
                         .Distinct().OrderBy(id => units[id], StringComparer.Ordinal))
            {
                int index = transferUnit.ItemCount;
                int field = army.Roster.GetValueOrDefault(id);
                int reserve = site?.Garrison.GetValueOrDefault(id) ?? 0;
                transferUnit.AddItem($"{units[id]} · Army {field:N0} / Garrison {reserve:N0}");
                transferUnit.SetItemMetadata(index, id);
                if (id == previous) transferUnit.Select(index);
            }
        if (transferUnit.Selected < 0 && transferUnit.ItemCount > 0) transferUnit.Select(0);
        RefreshManagementButtons();
    }

    private void RefreshManagementButtons()
    {
        if (campaign == null) return;
        bool blueTurn = campaign.ActiveFaction == ConquestFaction.Blue;
        string management = blueTurn ? campaign.ManagementBlocked(territoryId) : "Red's turn.";
        SetBlocked(openConstruction, blueTurn ? campaign.OrderBlocked(territoryId, null) : "Red's turn.");
        SetBlocked(openProduction, management ?? (campaign.SiteAt(territoryId)?.Order != null ? "This territory already has a queued order." : null));
        SetBlocked(openRecruit, blueTurn ? campaign.RecruitBlocked(territoryId) : "Red's turn.");
        SetBlocked(openTransfer, management);
        SetBlocked(build, blueTurn ? campaign.OrderBlocked(territoryId, null) : "Red's turn.");
        SetBlocked(produce, !blueTurn || production.Selected < 0 ? "Production unavailable." :
            campaign.OrderBlocked(territoryId, SelectedRecipe()));
        SetBlocked(recruit, blueTurn ? campaign.RecruitBlocked(territoryId) : "Red's turn.");
        string id = transferUnit.Selected < 0 ? null : TransferUnitId();
        int count = (int)transferCount.Value;
        SetBlocked(toArmy, !blueTurn || id == null ? "Transfer unavailable." : campaign.TransferBlocked(territoryId, id, count, true));
        SetBlocked(toGarrison, !blueTurn || id == null ? "Transfer unavailable." : campaign.TransferBlocked(territoryId, id, count, false));
    }

    private static void SetBlocked(Button button, string reason)
    {
        button.Disabled = reason != null;
        button.TooltipText = reason ?? "";
    }

    private void Run(Action action)
    {
        if (!IsInsideTree()) return;
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            status.Text = error.Message;
        }
    }
}
