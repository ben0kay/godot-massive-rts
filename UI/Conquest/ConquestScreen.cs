// Presents the profile campaign and commits validated actions before refreshing the strategic map.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class ConquestScreen : Control
{
    private ConquestStore store;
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
    private VBoxContainer stationed;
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

        var content = MenuLayout.Create(this, "Conquest", ProfileStore.Selected.Name, wide: true);
        var toolbar = new HBoxContainer();
        content.AddChild(toolbar);
        var back = UIButtonFactory.Create("Back to Campaign", Back, UIButtonStyle.Compact);
        toolbar.AddChild(back);
        back.GrabFocus();
        turn = MenuLayout.Label("");
        turn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        turn.VerticalAlignment = VerticalAlignment.Center;
        turn.HorizontalAlignment = HorizontalAlignment.Center;
        toolbar.AddChild(turn);
        endTurn = UIButtonFactory.Create("End Turn", EndTurn, UIButtonStyle.Primary);
        endTurn.Disabled = true;
        toolbar.AddChild(endTurn);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 16);
        content.AddChild(body);
        var mapColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddChild(mapColumn);
        map = new ConquestMap { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(320, 380) };
        mapColumn.AddChild(map);
        map.TerritorySelected += SelectTerritory;
        map.ArmySelected += SelectArmy;
        var mapControls = new HBoxContainer();
        mapColumn.AddChild(mapControls);
        var help = MenuLayout.Label("Click to inspect · Right or middle drag to pan · Scroll to zoom", muted: true);
        help.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        help.VerticalAlignment = VerticalAlignment.Center;
        mapControls.AddChild(help);
        mapControls.AddChild(UIButtonFactory.Create("Reset View", map.ResetView, UIButtonStyle.Compact));

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(350, 0) };
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        body.AddChild(panel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        panel.AddChild(scroll);
        var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(details);
        territory = MenuLayout.Label("");
        details.AddChild(territory);
        stationed = new VBoxContainer();
        details.AddChild(stationed);
        details.AddChild(new HSeparator());
        roster = MenuLayout.Label("");
        details.AddChild(roster);
        orders = MenuLayout.Label("", muted: true);
        details.AddChild(orders);
        move = UIButtonFactory.Create("Move Commander", Move, UIButtonStyle.Primary);
        move.Disabled = true;
        details.AddChild(move);
        cancelEncounter = UIButtonFactory.Create("Cancel Encounter", CancelEncounter);
        cancelEncounter.Hide();
        details.AddChild(cancelEncounter);
        resolve = UIButtonFactory.Create("Auto-resolve", Resolve, UIButtonStyle.Primary);
        resolve.Hide();
        details.AddChild(resolve);
        BuildManagement(details);
        status = MenuLayout.Label("", muted: true);
        content.AddChild(status);

        Run(() =>
        {
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres")
                ?? throw new InvalidOperationException("Unit catalogue unavailable.");
            var definitions = catalog.Definitions.Concat(catalog.Aircraft).Where(unit => unit != null).ToArray();
            units = definitions.ToDictionary(unit => unit.Id, unit =>
                string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.Id : unit.DisplayName, StringComparer.Ordinal);
            ratings = definitions.ToDictionary(unit => unit.Id, unit => unit.BattleRating, StringComparer.Ordinal);
            if (ConquestCampaign.Recipes.Any(recipe => !units.ContainsKey(recipe.UnitId)))
                throw new InvalidOperationException("The unit catalogue is missing a Conquest recipe unit.");
            store = new ConquestStore(ProfileStore.Selected.Id, ratings);
            foreach (var recipe in ConquestCampaign.Recipes)
                production.AddItem($"{recipe.Count} {units[recipe.UnitId]} · {recipe.Credits:N0} cr");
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

    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Back();
        }
    }

    private void Back() => Run(() => MenuNavigation.Open(this, MenuNavigation.Campaign));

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
    });

    private void Refresh()
    {
        map.SetCampaign(campaign, territoryId, armyId);
        turn.Text = $"Turn {campaign.Turn} · {campaign.ActiveFaction}  |  {campaign.BlueCredits:N0} Credits (+{campaign.Income(ConquestFaction.Blue):N0}/round)";
        var selected = ConquestWorld.Territories[territoryId];
        territory.Text = $"{selected.Name}\n{campaign.Owners[territoryId]} · {selected.Biome}";
        territory.AddThemeColorOverride("font_color", ConquestMap.FactionColor(campaign.Owners[territoryId]));
        foreach (var child in stationed.GetChildren())
        {
            stationed.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var army in campaign.Armies.Values.Where(army => army.TerritoryId == territoryId))
        {
            var button = UIButtonFactory.Create(army.Name, () => SelectArmy(army.Id), UIButtonStyle.Compact);
            button.Disabled = army.Id == armyId;
            stationed.AddChild(button);
        }

        var active = armyId == null ? null : campaign.Armies[armyId];
        roster.Text = active == null ? "Select a commander to inspect its roster." :
            $"{active.Name} · {active.Faction}\n{ConquestWorld.Territories[active.TerritoryId].Name}\n" +
            (active.Faction == campaign.ActiveFaction ? $"Movement  {active.MovesLeft}/{ConquestCampaign.MovementAllowance}\n" : "") +
            string.Join("\n", active.Roster.Select(entry => $"{units[entry.Key]}  ×{entry.Value:N0}"));

        string blocked = campaign.MoveBlocked(armyId, territoryId);
        bool defended = campaign.IsDefended(territoryId, campaign.ActiveFaction);
        move.Text = defended ? "Attack Territory" : "Move Commander";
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
    private void BuildManagement(VBoxContainer details)
    {
        details.AddChild(new HSeparator());
        siteDetails = MenuLayout.Label("", muted: true);
        details.AddChild(siteDetails);
        build = UIButtonFactory.Create($"Build Fabricator · {ConquestCampaign.FabricatorCost} cr",
            () => Update(() => campaign.QueueOrder(territoryId, null), "Fabricator queued."), UIButtonStyle.Compact);
        details.AddChild(build);
        production = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        production.ItemSelected += _ => RefreshManagementButtons();
        details.AddChild(production);
        produce = UIButtonFactory.Create("Queue Unit Batch", () =>
            Update(() => campaign.QueueOrder(territoryId, SelectedRecipe()), "Unit batch queued."), UIButtonStyle.Compact);
        details.AddChild(produce);
        recruit = UIButtonFactory.Create($"Recruit Commander · {ConquestCampaign.CommanderCost} cr",
            () => Update(() => campaign.Recruit(territoryId), "Commander recruited from the garrison."), UIButtonStyle.Compact);
        details.AddChild(recruit);
        transferUnit = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, FitToLongestItem = false };
        transferUnit.ItemSelected += _ => RefreshManagementButtons();
        details.AddChild(transferUnit);
        transferCount = new SpinBox { MinValue = 1, MaxValue = 100_000, Step = 1, Value = 1 };
        transferCount.ValueChanged += _ => RefreshManagementButtons();
        details.AddChild(transferCount);
        toArmy = UIButtonFactory.Create("Transfer to Army", () => Transfer(true), UIButtonStyle.Compact);
        details.AddChild(toArmy);
        toGarrison = UIButtonFactory.Create("Transfer to Garrison", () => Transfer(false), UIButtonStyle.Compact);
        details.AddChild(toGarrison);
        foreach (var control in new Control[] { build, production, produce, recruit, transferUnit, transferCount, toArmy, toGarrison })
            control.Hide();
    }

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
        build.Visible = blue && site?.Fabricator != true;
        production.Visible = produce.Visible = recruit.Visible = blue && site?.Fabricator == true;
        transferUnit.Visible = transferCount.Visible = toArmy.Visible = toGarrison.Visible = blue && army != null;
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
