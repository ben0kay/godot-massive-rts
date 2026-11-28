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

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var background = new ColorRect { Color = new Color("#121a25"), MouseFilter = MouseFilterEnum.Ignore };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 24);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 16);
        margin.AddChild(body);
        bool skirmish = CampaignCatalog.IsSkirmish(Campaign.Id);
        if (skirmish)
        {
            var header = TacticalHudStyle.Panel(body, TacticalHudStyle.Silver);
            var title = new HBoxContainer();
            title.AddThemeConstantOverride("separation", 18);
            header.AddChild(title);
            var mode = TacticalHudStyle.Label($"SKIRMISHES / {Campaign.DisplayName.ToUpperInvariant()}", 16, TacticalHudStyle.Silver);
            mode.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            title.AddChild(mode);
            title.AddChild(TacticalHudStyle.Label(Level.MenuName, 28, TacticalHudStyle.Text));
        }
        else AddLabel(body, $"{Campaign.DisplayName}   /   {Level.MenuName}", 30);

        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 24);
        body.AddChild(columns);
        var preview = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = skirmish ? 1.25f : 2f };
        if (skirmish)
            preview.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("091725"), TacticalHudStyle.Silver.Darkened(.5f), 8));
        columns.AddChild(preview);
        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        columns.AddChild(scroll);
        var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(details);

        var instance = MapScene.Instantiate();
        if (instance is CommandSandbox map)
        {
            if (skirmish && map.AutoBattlerRules is { } rules)
            {
                var mapPanel = new VBoxContainer();
                preview.AddChild(mapPanel);
                BuildMapPreview(mapPanel, map);
                string divider = rules.LineAxis == AutoBattlerRules.DeploymentAxis.Disabled ? "" : "   ·   Deployment divider";
                AddLabel(mapPanel, $"Map size  {map.MapSize:0} × {map.MapSize:0}{divider}   ·   Red starting positions", 14);
                AddSkirmishBriefing(details, map, rules);
            }
            else
            {
                BuildMapPreview(preview, map);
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
        if (!string.IsNullOrWhiteSpace(Level.Description)) AddLabel(details, Level.Description, 16);

        if (CampaignCatalog.IsTactical(Campaign.Id) && !CampaignCatalog.IsSkirmish(Campaign.Id))
            details.AddChild(UIButtonFactory.Create("Headquarters Recruitment",
                () => Navigate(() => MenuNavigation.OpenHeadquarters(this, CampaignCatalog.Load().Campaigns.First(
                    entry => entry.Id == AutoBattlerCampaignStore.CampaignId), recruitment: true))));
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
        body.AddChild(actions);
        actions.AddChild(UIButtonFactory.Create("Back", Back, UIButtonStyle.Secondary));
        actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var deploy = UIButtonFactory.Create("DEPLOY", Deploy, UIButtonStyle.Primary);
        actions.AddChild(deploy);
        deploy.GrabFocus();
    }

    // =========================================================
    // Render the authored scene once, without running the battle simulation.
    private void BuildMapPreview(Control panel, CommandSandbox map)
    {
        var frame = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(frame);
        var viewport = new SubViewport { Size = new Vector2I(960, 720), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, GuiDisableInput = true };
        AddChild(viewport);
        map.AuthoringPreview = true;
        map.LevelSettings = Level;
        viewport.AddChild(map);
        map.UpdateGroundBounds();
        try { map.GetNodeOrNull<WorldPaint>("WorldPaint")?.Compile(); }
        catch (InvalidOperationException error) { GD.PushWarning(error.Message); }
        LevelLayoutPreview.Build(map, redOnly: CampaignCatalog.IsTactical(Campaign.Id));

        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal,
            Size = map.MapSize * 1.08f, Far = 18000f };
        viewport.AddChild(camera);
        camera.Position = Vector3.Up * 8000f;
        camera.LookAt(Vector3.Zero, Vector3.Forward);
        camera.MakeCurrent();
        frame.Texture = viewport.GetTexture();
        viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private void AddSkirmishBriefing(Container details, CommandSandbox map, AutoBattlerRules rules)
    {
        Color blue = Factions.Color(Factions.Blue);
        Color red = Factions.Color(Factions.Red);
        var objective = TacticalHudStyle.Panel(details, TacticalHudStyle.Silver);
        objective.AddChild(TacticalHudStyle.Label("PRIMARY OBJECTIVE", 15, TacticalHudStyle.Silver));
        AddLabel(objective, ObjectiveText(), 18);

        var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
        var enemy = map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren().OfType<CommandUnitPlacement>()
            .Where(group => group.Unit != null && group.Faction == CommandUnitPlacement.Team.Red)
            .GroupBy(group => group.Unit.Id)
            .ToDictionary(group => group.Key, group => group.Sum(placement => (long)placement.SoldierCount))
            ?? new Dictionary<string, long>();
        var units = catalog.Definitions.Where(unit => unit != null).ToArray();
        AddRoster(details, "ENEMY FORCES", red, units.Select(unit =>
            (unit, enemy.GetValueOrDefault(unit.Id) + rules.ReadAircraftStarts(Factions.Red, unit.Id).LongLength)));
        int defenses = map.GetNodeOrNull<Node3D>("StartingDefenses")?.GetChildren().OfType<CommandLaserPlacement>()
            .Count(defense => defense.Red) ?? 0;
        if (defenses > 0)
            AddLabel(details, $"{defenses:N0} starting defenses · Bring units that can attack structures.", 14);

        var allowed = rules.AllowedBlueUnitIds ?? Array.Empty<string>();
        AddRoster(details, "YOUR PRESET ARMY", blue, units
            .Where(unit => allowed.Length == 0 || allowed.Contains(unit.Id))
            .Select(unit => (unit, rules.SkirmishArmy.TryGetValue(unit.Id, out int count) ? (long)count : 0L)));

        if (CampaignCatalog.BattleType(Campaign.Id) == "Clash")
        {
            var support = TacticalHudStyle.Panel(details, TacticalHudStyle.Silver);
            support.AddChild(TacticalHudStyle.Label("SUPPORT ABILITIES · EDITOR TEST CLASH", 14, TacticalHudStyle.Silver));
            var abilities = new HFlowContainer();
            support.AddChild(abilities);
            AddAbility(abilities, "◆  Precision Airstrike", "Bombards a marked position.");
            AddAbility(abilities, "✚  Repair Pod", "Deploys drones to repair allies.");
        }
    }

    private static void AddAbility(Container parent, string title, string description)
    {
        var chip = new PanelContainer { TooltipText = description, MouseFilter = MouseFilterEnum.Pass };
        chip.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("112739"), TacticalHudStyle.Silver.Darkened(.55f), 5));
        chip.AddChild(TacticalHudStyle.Label(title, 14, TacticalHudStyle.Text));
        parent.AddChild(chip);
    }

    private static void AddRoster(Container parent, string title, Color color,
        IEnumerable<(UnitDefinition Unit, long Count)> roster)
    {
        var entries = roster.Where(entry => entry.Count > 0).ToArray();
        var panel = TacticalHudStyle.Panel(parent, color);
        var heading = new HBoxContainer();
        panel.AddChild(heading);
        var name = TacticalHudStyle.Label(title, 15, color.Lightened(.35f));
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(name);
        heading.AddChild(TacticalHudStyle.Label(entries.Sum(entry => entry.Count).ToString("N0"), 17, TacticalHudStyle.Text));
        if (entries.Length == 0)
        {
            AddLabel(panel, "No starting units", 14);
            return;
        }

        var grid = new HFlowContainer();
        grid.AddThemeConstantOverride("h_separation", 4);
        grid.AddThemeConstantOverride("v_separation", 4);
        panel.AddChild(grid);
        var normal = UIButtonFactory.Box(new Color("0d2030"), new Color("284351"), 3);
        var hover = UIButtonFactory.Box(new Color("183449"), color.Lightened(.25f), 3);
        foreach (var (unit, count) in entries)
        {
            var tile = new PanelContainer { TooltipText = unit.DisplayName, MouseFilter = MouseFilterEnum.Pass,
                CustomMinimumSize = new Vector2(94, 36) };
            tile.AddThemeStyleboxOverride("panel", normal);
            tile.MouseEntered += () => tile.AddThemeStyleboxOverride("panel", hover);
            tile.MouseExited += () => tile.AddThemeStyleboxOverride("panel", normal);
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 0);
            tile.AddChild(row);
            var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
            icon.SetAircraft(unit);
            icon.SetColor(color);
            row.AddChild(icon);
            var quantity = TacticalHudStyle.Label($"×{count:N0}", 14, TacticalHudStyle.Text, HorizontalAlignment.Right);
            quantity.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(quantity);
            grid.AddChild(tile);
        }
    }

    private string ObjectiveText() => CampaignCatalog.BattleType(Campaign.Id) switch
    {
        "Offense" => "Destroy the Red Citadel.",
        "Defense" => "Protect the Blue Citadel and repel the Red assault.",
        _ => "Eliminate Red soldiers and defenses."
    };

    private void AddForces(Control details, CommandSandbox map)
    {
        var groups = map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren().OfType<CommandUnitPlacement>()
            .Where(group => group.Unit != null).ToArray() ?? Array.Empty<CommandUnitPlacement>();
        long Count(CommandUnitPlacement.Team team) => groups.Where(group => group.Faction == team).Sum(group => (long)group.SoldierCount);

        AddLabel(details, "Enemy forces", 22);
        AddLabel(details, $"Starting units: {Count(CommandUnitPlacement.Team.Red):N0}", 16);
        var defenses = map.GetNodeOrNull<Node3D>("StartingDefenses")?.GetChildren().OfType<CommandLaserPlacement>()
            .ToArray() ?? Array.Empty<CommandLaserPlacement>();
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
            foreach (var enemy in groups.Where(group => group.Faction == CommandUnitPlacement.Team.Red)
                         .GroupBy(group => group.Unit.DisplayName))
                AddLabel(details, $"{enemy.Key} × {enemy.Sum(group => (long)group.SoldierCount):N0}", 16);
            AddLabel(details, "Objective", 22);
            AddLabel(details, ObjectiveText(), 16);
            if (redDefenses > 0) AddLabel(details, "Deploy units that can attack structures to destroy Red defenses.", 16);
            AddLabel(details, "Owned army", 22);
            var allowed = rules.AllowedBlueUnitIds ?? Array.Empty<string>();
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
            if (allowed.Length > 0)
            {
                var names = allowed.Select(id => catalog.Definitions.FirstOrDefault(unit => unit?.Id == id)?.DisplayName ?? id);
                AddLabel(details, "Map allows: " + string.Join(", ", names), 16);
            }
            try
            {
                var owned = AutoBattlerCampaignStore.Open(ProfileStore.Selected.Id, out _);
                bool any = false;
                foreach (var unit in catalog.Definitions)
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
                var names = allowed.Select(id => catalog.Definitions.FirstOrDefault(unit => unit?.Id == id)?.DisplayName ?? id);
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

    private void Deploy() => Navigate(() => LevelLauncher.Launch(this, Campaign.Id, Level.Id));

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
