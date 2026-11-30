// Connects the AutoBattler authoring palette to existing Level Editor tools.
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class LevelEditor
{
    private UnitPlacementBar placementPalette;
    private Control[] palettePages;
    private Button[] paletteTabs;
    private Button paletteSelect, paletteMove, paletteErase, paletteRedOrders;
    private int paletteDefenseIndex;
    private byte enemyPaintFaction = Factions.Red;
    private byte SoldierPaintFaction => mode.IsAutoBattler
        ? (editingReserve ? Factions.Red : enemyPaintFaction)
        : (red ? Factions.Red : Factions.Blue);
    private OptionButton factionPicker, zoneFactionPicker;
    private HBoxContainer zonePaintBar;
    private CheckButton multiFactionToggle;
    private SpinBox zoneBrushRadius;
    private bool zoneRectangle;
    private readonly List<UnitPlacementBar.UnitSilhouette> groundFactionIcons = new();
    private Button offenseCitadel;
    private readonly List<Button> aircraftCards = new();
    private VBoxContainer editorBrushControls;
    private HBoxContainer editorBrushSizes;
    private readonly ButtonGroup paletteTools = new();

    private void BuildPlacementPalette()
    {
        placementPalette = new UnitPlacementBar { Visible = false };
        interfaceRoot.AddChild(placementPalette);
        var body = placementPalette.BuildShell(154);
        var header = new HBoxContainer();
        body.AddChild(header);
        string[] tabs = { "Units", "Defenses", "Terrain", "Scenery", "Setup", "Simulation" };
        paletteTabs = new Button[tabs.Length];
        var tabGroup = new ButtonGroup();
        for (int i = 0; i < tabs.Length; i++)
        {
            int page = i;
            var tab = Button(header, tabs[i], () =>
            {
                if (editingReserve && page != 0) ToggleReserveGrid();
                ShowPalettePage(page);
                PickPaletteTool(Tool.Select);
            });
            tab.ToggleMode = true;
            tab.ButtonGroup = tabGroup;
            paletteTabs[i] = tab;
        }

        header.AddChild(new VSeparator());
        factionPicker = new OptionButton { TooltipText = "Faction for painted enemy ground units" };
        foreach (byte faction in Factions.DisplayOrder)
        {
            if (faction == Factions.Blue) continue;
            factionPicker.AddItem(Factions.Name(faction), faction);
            if (faction == enemyPaintFaction) factionPicker.Select(factionPicker.ItemCount - 1);
        }
        factionPicker.ItemSelected += index =>
        {
            enemyPaintFaction = (byte)factionPicker.GetItemId((int)index);
            RefreshFactionPicker();
            UpdateTool();
        };
        header.AddChild(factionPicker);
        header.AddChild(new VSeparator());
        paletteSelect = AddPaletteAction(header, "Select", Tool.Select);
        paletteMove = AddPaletteAction(header, "Move", Tool.Move);
        paletteErase = AddPaletteAction(header, "Erase", Tool.Erase);

        reserveGridButton = Button(header, "Back to battlefield", ToggleReserveGrid);
        reserveGridButton.Hide();
        var simulation = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin };
        body.AddChild(simulation);
        Button(simulation, "Reinforcement settings", ShowReinforcementSettings);
        Button(simulation, "Red staging", ToggleReserveGrid);
        Button(simulation, "Red entry preview", () =>
        {
            previewReserveEntry = !previewReserveEntry || tool != Tool.ReserveEntry;
            PickPaletteTool(previewReserveEntry ? Tool.ReserveEntry : Tool.Select);
            if (previewReserveEntry) FrameEditor();
            RefreshLayout();
        });

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 12);
        body.AddChild(columns);
        editorBrushControls = new VBoxContainer { CustomMinimumSize = new Vector2(240, 0) };
        columns.AddChild(editorBrushControls);
        var paintModes = new HBoxContainer();
        editorBrushControls.AddChild(paintModes);
        var paintModeGroup = new ButtonGroup();
        AddPaintMode("Brush", SoldierPaintMode.Brush);
        AddPaintMode("Rectangle", SoldierPaintMode.Rectangle);
        paletteRedOrders = AddPaletteAction(paintModes, "Select Red", Tool.RedOrders);
        AddPaintMode("Formation", SoldierPaintMode.Formation);
        editorBrushSizes = UnitPlacementBar.AddBrushSettings(editorBrushControls,
            size => editorBrushSize = size, value => densityScale = value, densityScale);
        editorBrushSizes.Hide();

        void AddPaintMode(string label, SoldierPaintMode paintMode)
        {
            var button = UIButtonFactory.Create(label, () => SelectPaintMode(paintMode), UIButtonStyle.Compact);
            button.ToggleMode = true;
            button.ButtonGroup = paintModeGroup;
            button.SetPressedNoSignal(paintMode == soldierPaintMode);
            paintModes.AddChild(button);
        }

        void SelectPaintMode(SoldierPaintMode paintMode)
        {
            soldierPaintMode = paintMode;
            rectangleStart = null;
            editorBrushSizes.Visible = paintMode == SoldierPaintMode.Brush;
            if (tool != Tool.Soldiers) PickPaletteTool(Tool.Soldiers);
            else UpdateTool();
        }

        var picker = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        columns.AddChild(picker);
        body.RemoveChild(simulation);
        picker.AddChild(simulation);
        Color enemy = Factions.Color(Factions.Red);
        int unitCardCount = units.Length + aircraft.Length;
        int towers = defenseDefinitions.Length;
        palettePages = new[]
        {
            placementPalette.BuildCards(picker, unitCardCount, (unitCardCount + 1) / 2,
                i => (i < units.Length ? units[i] : aircraft[i - units.Length]).DisplayName,
                i =>
                {
                    var unit = i < units.Length ? units[i] : aircraft[i - units.Length];
                    return UnitPlacementBar.Stats(unit.Health, unit.Damage);
                }, (icon, i) =>
                {
                    if (i < units.Length)
                    {
                        groundFactionIcons.Add(icon);
                        icon.SetUnit(units[i]);
                        icon.SetColor(enemy);
                        return;
                    }
                    icon.SetAircraft(aircraft[i - units.Length]);
                    icon.SetColor(enemy);
                }, i =>
                {
                    if (i >= units.Length)
                    {
                        EndAircraftStroke();
                        if (editingReserve) ToggleReserveGrid();
                        aircraftBrush = aircraft[i - units.Length];
                        PickPaletteTool(Tool.Aircraft);
                        return;
                    }
                    unitIndex = i;
                    PickPaletteTool(Tool.Soldiers);
                }, paletteTools, selectFirst: false, configureCard: (card, i) =>
                {
                    if (i >= units.Length) aircraftCards.Add(card);
                }, tierFor: i => (i < units.Length ? units[i] : aircraft[i - units.Length]).SizeTier),
            BuildDefenses(),
            BuildTerrain(),
            ToolPage(new[] { "Destroyed Building" }, new[] { Tool.Ruin }),
            ToolPage(new[] { "Deployment Zones", "Deployment Line", "Opening Camera" },
                new[] { Tool.Deployment, Tool.DeploymentLine, Tool.Camera }),
            simulation
        };
        BuildZonePaintBar(picker);
        ShowPalettePage(0);

        Control BuildTerrain()
        {
            var brushes = SceneryCatalog.All.Where(item => item.Brush != null &&
                item.Placement is SceneryPlacement.ForestCell or SceneryPlacement.RockCell).ToArray();
            var other = new (string Name, Tool Tool)[]
            {
                ("Dense Forest", Tool.DenseForest), ("Undergrowth", Tool.Undergrowth),
                ("Water", Tool.Water), ("Marsh", Tool.Marsh), ("Road", Tool.Road), ("Organic Elevation", Tool.Elevation),
                ("Tiered Elevation", Tool.TieredElevation), ("Bridge", Tool.Bridge), ("Industrial Walls", Tool.Wall),
                ("Cliff Painter", Tool.Cliff), ("Geothermal Vent", Tool.Vent), ("Trench", Tool.Trench)
            };
            int count = brushes.Length + other.Length;
            return placementPalette.BuildCards(picker, count, count, i => i < brushes.Length ? brushes[i].Brush :
                other[i - brushes.Length].Name, _ => null, null, i =>
                {
                    if (i >= brushes.Length) PickPaletteTool(other[i - brushes.Length].Tool);
                    else if (brushes[i].Placement == SceneryPlacement.RockCell) PickPaletteTool(Tool.Rock);
                    else
                    {
                        EndPaint();
                        forestBrushFamily = brushes[i].Id;
                        PickPaletteTool(Tool.Forest);
                    }
                }, paletteTools, selectFirst: false);
        }

        Control BuildDefenses()
        {
            int wall = towers;
            int disruptor = towers + 1;
            int citadel = towers + 2;
            int barricade = towers + 3;
            return placementPalette.BuildCards(picker, towers + 4, (towers + 5) / 2,
                i => i < towers ? defenseDefinitions[i].DisplayName :
                    i == wall ? "Faction Wall" : i == barricade ? "Light Barricade" : i == disruptor ? DisruptorGrid.Name : "Citadel",
                i => i < towers ? UnitPlacementBar.Stats(defenseDefinitions[i].Health,
                    (defenseDefinitions[i].AttacksSoldiers || defenseDefinitions[i].AirMissileMagazine > 0) ? defenseDefinitions[i].Damage : 0f) : null,
                (icon, i) =>
                {
                    icon.SetColor(enemy);
                    if (i == disruptor) icon.SetTexture(DisruptorGridVisual.PickerIcon);
                    else if (i >= towers) icon.SetWall();
                    else
                    {
                        var defense = defenseDefinitions[i];
                        if (defense.ProximityMine || (!defense.AttacksSoldiers && !defense.ShieldEmitterEnabled && defense.AirMissileMagazine == 0)) icon.SetWall();
                        else icon.SetDefense(defense.Projectile != null, defense.ShieldEmitterEnabled, defense.DirectProjectile, defense.AirMissileMagazine > 0 ? defense.VisualProvider?.AirSocketCount ?? 1 : 0);
                    }
                },
                i =>
                {
                    if (i == barricade) PickPaletteTool(Tool.Barricade);
                    else if (i == wall) PickPaletteTool(Tool.FactionWall);
                    else if (i == disruptor) PickPaletteTool(Tool.Disruptor);
                    else
                    {
                        paletteDefenseIndex = i == citadel ? defenseDefinitions.Length : i;
                        PickPaletteTool(Tool.Defense);
                    }
                }, paletteTools, selectFirst: false, configureCard: (card, i) =>
                {
                    if (i == citadel) offenseCitadel = card;
                });
        }

        Control ToolPage(string[] labels, Tool[] options) =>
            placementPalette.BuildCards(picker, labels.Length, labels.Length, i => labels[i],
                _ => null, null, i => PickPaletteTool(options[i]), paletteTools, selectFirst: false);
    }

    private Button AddPaletteAction(HBoxContainer row, string text, Tool action)
    {
        var button = Button(row, text, () => PickPaletteTool(action));
        button.ToggleMode = true;
        button.ButtonGroup = paletteTools;
        return button;
    }

    private void ShowPalettePage(int page)
    {
        paletteTabs[page].ButtonPressed = true;
        editorBrushControls.Visible = page == 0;
        RefreshFactionPicker();
        RefreshZonePaintBar();
        for (int i = 0; i < palettePages.Length; i++) palettePages[i].Visible = i == page;
    }

    private void BuildZonePaintBar(VBoxContainer parent)
    {
        zonePaintBar = new HBoxContainer();
        parent.AddChild(zonePaintBar);
        multiFactionToggle = new CheckButton { Text = "Multi-faction deployment" };
        zonePaintBar.AddChild(multiFactionToggle);
        multiFactionToggle.Toggled += enabled =>
        {
            EndPaint();
            var rules = map.AutoBattlerRules;
            SetValue(rules.MultiFactionDeployment, enabled, value =>
            {
                rules.MultiFactionDeployment = value;
                RefreshZonePaintBar();
            });
        };

        zoneFactionPicker = new OptionButton { TooltipText = "Faction whose deployment zone will be painted" };
        foreach (byte faction in Factions.DisplayOrder)
        {
            zoneFactionPicker.AddItem(Factions.Name(faction), faction);
            if (faction == zoneFaction) zoneFactionPicker.Select(zoneFactionPicker.ItemCount - 1);
        }
        zoneFactionPicker.ItemSelected += index =>
        {
            EndPaint();
            zoneFaction = (byte)zoneFactionPicker.GetItemId((int)index);
        };
        zonePaintBar.AddChild(zoneFactionPicker);

        var modes = new ButtonGroup();
        AddMode("Brush", false);
        AddMode("Rectangle", true);
        zoneBrushRadius = new SpinBox { MinValue = 1, MaxValue = 14, Value = brushRadius, Prefix = "Radius", Suffix = "cells" };
        zoneBrushRadius.ValueChanged += value => brushRadius = (int)value;
        zonePaintBar.AddChild(zoneBrushRadius);

        void AddMode(string text, bool rectangle)
        {
            var button = Button(zonePaintBar, text, () =>
            {
                EndPaint();
                zoneRectangle = rectangle;
                RefreshZonePaintBar();
            });
            button.ToggleMode = true;
            button.ButtonGroup = modes;
            button.SetPressedNoSignal(rectangle == zoneRectangle);
        }
    }

    private void RefreshZonePaintBar()
    {
        if (zonePaintBar == null) return;
        var rules = map?.AutoBattlerRules;
        zonePaintBar.Visible = rules != null && paletteTabs[4].ButtonPressed && tool == Tool.Deployment;
        multiFactionToggle.SetPressedNoSignal(rules?.MultiFactionDeployment == true);
        zoneFactionPicker.Visible = rules?.MultiFactionDeployment == true;
        zoneBrushRadius.Visible = !zoneRectangle;
        zoneBrushRadius.SetValueNoSignal(brushRadius);
    }

    private void RefreshFactionPicker()
    {
        if (factionPicker == null) return;
        factionPicker.Visible = mode.IsAutoBattler && !editingReserve && paletteTabs[0].ButtonPressed;
        Color color = Factions.Color(SoldierPaintFaction);
        foreach (var icon in groundFactionIcons) icon.SetColor(color);
    }

    private void PickPaletteTool(Tool next)
    {
        if (next == Tool.RedOrders && editingReserve) ToggleReserveGrid();
        if (next != Tool.Move) selected = null;
        SwitchTool(next);
    }

    private void SyncPaletteTool(Tool next)
    {
        switch (next)
        {
            case Tool.RedOrders: paletteRedOrders.ButtonPressed = true; break;
            case Tool.Select: paletteSelect.ButtonPressed = true; break;
            case Tool.Move: paletteMove.ButtonPressed = true; break;
            case Tool.Erase: paletteErase.ButtonPressed = true; break;
        }
    }

    private void SetPlacementPaletteMode()
    {
        bool legacy = !mode.IsAutoBattler;
        foreach (var card in aircraftCards) card.Visible = AutoBattlerRules.SupportsAircraft(mode.CampaignId);
        offenseCitadel.Visible = CampaignCatalog.IsOffense(mode.CampaignId) || CampaignCatalog.IsDefense(mode.CampaignId);

        if (!offenseCitadel.Visible && paletteDefenseIndex == defenseDefinitions.Length) paletteDefenseIndex = 0;
        toolsHeading.Text = legacy ? "Map tools" : "Tool settings";
        toolPicker.Visible = legacyUnitPicker.Visible = legacyDefenseHeading.Visible = defensePicker.Visible =
            legacyUnitDivider.Visible = legacyDefenseDivider.Visible = legacy;
        if (!legacy) ShowPalettePage(0);
    }
}
