// Connects the AutoBattler authoring palette to existing Level Editor tools.
using System;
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
    private UnitPaletteFilter unitFilter;
    private VBoxContainer editorBrushControls;
    private HBoxContainer editorBrushSizes;
    private readonly ButtonGroup paletteTools = new();

    private void BuildPlacementPalette()
    {
        placementPalette = new UnitPlacementBar { Visible = false };
        interfaceRoot.AddChild(placementPalette);
        var body = placementPalette.BuildShell(194);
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
        var choices = unitRoster.All;
        int unitCardCount = choices.Count;
        int towers = defenseDefinitions.Length;
        var unitPage = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        picker.AddChild(unitPage);
        GridContainer unitGrid = null;
        unitFilter = new UnitPaletteFilter(unitPage, count =>
            unitGrid.Columns = Math.Max(1, (count + 1) / 2));
        placementPalette.BuildCards(unitPage, unitCardCount, (unitCardCount + 1) / 2,
                i => choices[i].Definition.DisplayName,
                i => UnitPlacementBar.Stats(choices[i].Definition.Health, choices[i].Definition.Damage),
                (icon, i) =>
                {
                    var choice = choices[i];
                    if (choice.Domain == UnitDomain.Ground) groundFactionIcons.Add(icon);
                    icon.SetCatalogueUnit(choice);
                    icon.SetColor(enemy);
                }, i => UnitPlacementSelection.Dispatch(choices[i], SelectGroundBrush, SelectAircraftBrush),
                paletteTools, selectFirst: false, configureCard: (card, i) => unitFilter.Add(choices[i], card),
                tierFor: i => choices[i].Definition.SizeTier, configureGrid: grid => unitGrid = grid);
        palettePages = new[]
        {
            unitPage,
            BuildDefenses(),
            BuildTerrain(),
            BuildScenery(),
            ToolPage(new[] { "Deployment Zones", "Deployment Line", "Opening Camera" },
                new[] { Tool.Deployment, Tool.DeploymentLine, Tool.Camera }),
            simulation
        };
        BuildZonePaintBar(picker);
        // Mode-specific filtering and the initial page run after OpenMap assigns mode.

        Control BuildTerrain() => ToolPage(
            new[] { "Water", TerrainCatalog.Marsh.Name, TerrainCatalog.Road.Name, "Organic Elevation", "Tiered Elevation", "Bridge",
                "Industrial Walls", "Cliff Painter", "Trench" },
            new[] { Tool.Water, Tool.Marsh, Tool.Road, Tool.Elevation, Tool.TieredElevation, Tool.Bridge,
                Tool.Wall, Tool.Cliff, Tool.Trench });

        Control BuildScenery()
        {
            var entries = SceneryCatalog.All.Where(item => item.Brush != null &&
                (item.Placement is SceneryPlacement.ForestCell or SceneryPlacement.RockCell ||
                SceneryCatalog.DecorativeProp(item.Id) != null || item.Field?.Visual?.ClusterProvider != null)).ToArray();
            var tools = new (string Name, Tool Tool, System.Func<Node3D, Aabb> Preview)[]
            {
                ("Dense Forest", Tool.DenseForest, root => AddForestPreview(root, SceneryCatalog.Pine, 3)),
                ("Undergrowth", Tool.Undergrowth, root => AddPreviewPart(root, UndergrowthMeshes.Get(UndergrowthMeshes.Shape.Grass),
                    Transform3D.Identity, new Color("#70aa50"))),
                ("Destroyed Building", Tool.Ruin, root => AddPreviewPart(root, WreckField.SharedHuskMesh(),
                    Transform3D.Identity, Colors.White)),
                ("Geothermal Vent", Tool.Vent, root => AddPreviewPart(root,
                    GeothermalFormationMesh.Get(0, SceneryTier.Full), Transform3D.Identity, Colors.White))
            };
            int count = entries.Length + tools.Length;
            return placementPalette.BuildCards(picker, count, count,
                i => i < entries.Length ? entries[i].Brush : tools[i - entries.Length].Name, _ => null,
                (icon, i) =>
                {
                    if (i >= entries.Length) icon.SetMeshPreview(tools[i - entries.Length].Preview);
                    else if (entries[i].Placement == SceneryPlacement.ForestCell)
                        icon.SetMeshPreview(root => AddForestPreview(root, entries[i].Id, 1));
                    else if (entries[i].Field?.Visual?.ClusterProvider != null)
                        icon.SetMeshPreview(root => AddPreviewPart(root, entries[i].Field.Visual.ClusterProvider(0, 0),
                            Transform3D.Identity, Colors.White));
                    else icon.SetMeshPreview(root => AddPreviewPart(root, entries[i].MeshProvider(0),
                        Transform3D.Identity, entries[i].Decoration?.Tint ?? Colors.White));
                }, i =>
                {
                    if (i >= entries.Length) PickPaletteTool(tools[i - entries.Length].Tool);
                    else if (entries[i].Placement == SceneryPlacement.RockCell)
                    {
                        rockBrushType = entries[i].Id;
                        PickPaletteTool(Tool.Rock);
                    }
                    else if (entries[i].Placement == SceneryPlacement.FieldCell)
                    {
                        fieldBrushAsset = entries[i];
                        PickPaletteTool(Tool.SceneryField);
                    }
                    else if (entries[i].Placement == SceneryPlacement.DecorativeCell)
                    {
                        groundPropAsset = entries[i];
                        PickPaletteTool(Tool.GroundProp);
                    }
                    else
                    {
                        EndPaint();
                        forestBrushFamily = entries[i].Id;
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

    // Build a representative tree or grove from the same meshes and palette used in battle.
    private static Aabb AddForestPreview(Node3D root, string family, int count)
    {
        int variant = SceneryCatalog.Variant(family);
        var appearance = SceneryCatalog.Appearance(variant);
        var palette = SceneryCatalog.Tree(variant).Palette;
        Aabb bounds = default;
        for (int i = 0; i < count; i++)
        {
            uint seed = unchecked(0x539D0180u + (uint)i * 0xA511E9B3u);
            uint shape = TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(seed));
            var dimensions = appearance.Sample(seed, shape, count > 1);
            var origin = count == 1 ? Vector3.Zero : new Vector3((i - 1) * .92f, 0, i == 1 ? -.62f : .24f);
            var trunk = new Transform3D(Basis.FromScale(dimensions.TrunkScale), origin + Vector3.Up * dimensions.TrunkY);
            var crown = new Transform3D(Basis.FromScale(dimensions.CrownScale), origin + Vector3.Up * dimensions.CrownY);
            var treeBounds = AddPreviewPart(root, ForestCover.VariantTrunk(variant, 0), trunk, Colors.White)
                .Merge(AddPreviewPart(root, ForestCover.VariantMesh(variant, 0), crown, palette.Sample(seed, shape, default)));
            bounds = i == 0 ? treeBounds : bounds.Merge(treeBounds);
        }
        return bounds;
    }

    private static Aabb AddPreviewPart(Node3D root, Mesh mesh, Transform3D transform, Color tint)
    {
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh, UseColors = true, InstanceCount = 1 };
        batch.SetInstanceTransform(0, Transform3D.Identity);
        batch.SetInstanceColor(0, tint);
        root.AddChild(new MultiMeshInstance3D { Multimesh = batch, Transform = transform,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return transform * mesh.GetAabb();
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

    private void SelectGroundBrush(string id)
    {
        int index = Array.FindIndex(units, unit => unit.Id == id);
        if (index < 0) return;
        unitIndex = index;
        PickPaletteTool(Tool.Soldiers);
    }

    private void SelectAircraftBrush(UnitDefinition definition)
    {
        EndAircraftStroke();
        if (editingReserve) ToggleReserveGrid();
        aircraftBrush = definition;
        PickPaletteTool(Tool.Aircraft);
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
        unitFilter.Refresh(choice => choice.Domain != UnitDomain.Air || AutoBattlerRules.SupportsAircraft(mode.CampaignId));
        offenseCitadel.Visible = CampaignCatalog.IsOffense(mode.CampaignId) || CampaignCatalog.IsDefense(mode.CampaignId);

        if (!offenseCitadel.Visible && paletteDefenseIndex == defenseDefinitions.Length) paletteDefenseIndex = 0;
        toolsHeading.Text = legacy ? "Map tools" : "Tool settings";
        toolPicker.Visible = legacyUnitPicker.Visible = legacyDefenseHeading.Visible = defensePicker.Visible =
            legacyUnitDivider.Visible = legacyDefenseDivider.Visible = legacy;
        if (!legacy) ShowPalettePage(0);
    }
}
