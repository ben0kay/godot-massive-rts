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
        endTurn = UIButtonFactory.Create("End Turn", () => Update(campaign.EndTurn, "Movement restored."), UIButtonStyle.Primary);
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

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(275, 0) };
        panel.AddThemeStyleboxOverride("panel", MenuLayout.PanelStyle);
        body.AddChild(panel);
        var details = new VBoxContainer();
        details.AddThemeConstantOverride("separation", 10);
        panel.AddChild(details);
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
        status = MenuLayout.Label("", muted: true);
        content.AddChild(status);

        Run(() =>
        {
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres")
                ?? throw new InvalidOperationException("Unit catalogue unavailable.");
            units = catalog.Definitions.Where(unit => unit != null).ToDictionary(unit => unit.Id, unit =>
                string.IsNullOrWhiteSpace(unit.DisplayName) ? unit.Id : unit.DisplayName, StringComparer.Ordinal);
            store = new ConquestStore(ProfileStore.Selected.Id, units);
            campaign = store.Open(out bool recovered);
            var army = campaign.Armies.Values.FirstOrDefault(army => army.Faction == campaign.ActiveFaction);
            armyId = campaign.Pending?.AttackerId ?? army?.Id;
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
        var defender = campaign.HostileAt(territoryId, campaign.ActiveFaction);
        var target = ConquestWorld.Territories[territoryId];
        bool capture = campaign.Owners[territoryId] != campaign.ActiveFaction;
        Update(() => campaign.Move(armyId, territoryId), defender != null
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
        Refresh();
        status.Text = message;
    });

    private void Refresh()
    {
        map.SetCampaign(campaign, territoryId, armyId);
        turn.Text = $"Turn {campaign.Turn}  ·  {campaign.ActiveFaction}";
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
        var defender = campaign.HostileAt(territoryId, campaign.ActiveFaction);
        move.Text = defender == null ? "Move Commander" : "Register Encounter";
        move.Disabled = blocked != null;
        orders.Text = campaign.Pending is { } pending
            ? $"Pending encounter at {ConquestWorld.Territories[pending.TerritoryId].Name}\n" +
              $"{campaign.Armies[pending.AttackerId].Name} vs {campaign.Armies[pending.DefenderId].Name}\n" +
              "Battle resolution is planned for a later phase. Cancel to resume orders."
            : blocked ?? (defender == null ? "Adjacent territory is within movement range." : $"Defended by {defender.Name}.");
        endTurn.Disabled = campaign.Pending != null;
        cancelEncounter.Visible = campaign.Pending != null;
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
