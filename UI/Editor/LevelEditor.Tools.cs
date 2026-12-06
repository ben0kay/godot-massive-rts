// Edits the shared battlefield scene with grid brushes and reversible object operations.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rubble = Godot.Collections.Dictionary<Godot.Vector2I, int>;
using ForestFamilies = Godot.Collections.Dictionary<Godot.Vector2I, string>;
using ForestTrees = Godot.Collections.Dictionary<Godot.Vector2I, Godot.Vector3[]>;
using Cells = Godot.Collections.Array<Godot.Vector2I>;

namespace MassiveRts;

public partial class LevelEditor
{
    private enum Tool { Select, Move, Erase, Rock, Water, Forest, Elevation, Wall, Soldiers, Deployment, Citadel, Fabricator, Carbon, Camera, Defense, DeploymentLine, Bridge, ReserveEntry, RedOrders, Disruptor, FactionWall, Cliff, Aircraft, Marsh, Rubble, TieredElevation, Barricade, Road, Vent, Trench, Ruin, Undergrowth, DenseForest, GroundProp, SceneryField }
    private const float Grid = DeploymentLayout.CellSize;
    private Tool tool;
    private Node3D selected, layout;
    private LevelLayoutPreview.PlacementBatches placementBatches;
    private MeshInstance3D cursor;
    private WorldPaint paint;
    private int brushRadius = 2;
    private string forestBrushFamily = SceneryCatalog.Pine, denseForestBrushFamily;
    private ForestFamilies forestFamilies, generatedForestFamilies;
    private ForestFamilies rockTypes;
    private string rockBrushType = SceneryCatalog.RockOutcrop;
    private ForestTrees generatedForestTrees;
    private bool forestRectangle, forestBrushRegularize;
    private bool ForestBrush => tool is Tool.Forest or Tool.DenseForest;
    private GeothermalVent ventSelection;
    private float ventPlacementRadius = 7f;
    private Vector2I? previousCell;
    private (Cells Rocks, Cells Water, Cells Forest, Cells DenseForest, Cells Marsh, Cells Road, Rubble Rubble, Rubble Undergrowth, Cells Zone, ForestFamilies Families, ForestFamilies GeneratedFamilies, ForestTrees GeneratedTrees, ForestFamilies RockTypes)? beforePaint;
    private bool denseForestRectangle;
    private byte zoneFaction, strokeZoneFaction;
    private HashSet<Vector2I> rocks, water, forest, denseForest, marsh, roads, deployment;
    private bool marshRectangle, rubbleRectangle, roadRectangle;
    private int rubbleDensity = 65;
    private WorldPaint.RubbleKind rubbleKind = WorldPaint.RubbleKind.Small;
    private Rubble rubble;
    private Vector2I? sceneryRectangleStart;
    private MouseButton sceneryRectangleButton;
    private const double PaintPreviewInterval = 0.125;
    private bool paintChanged, paintPreviewPending;
    private double paintPreviewCooldown;
    private float elevationRadius = 16f, elevationStrength = 2f, elevationTarget;
    private bool setElevationHeight;
    private float yaw;
    private int unitIndex, groupSize = 1, depositCarbon = 5000;
    private bool red = true;

    // =========================================================
    private void SetTools()
    {
        SetPlacementPaletteMode();
        toolPicker.Clear();
        foreach (Tool entry in Enum.GetValues<Tool>())
        {
            if (entry is Tool.Soldiers or Tool.Defense or Tool.ReserveEntry or Tool.FactionWall or Tool.Aircraft or Tool.Rubble) continue;
            if (mode.IsAutoBattler && entry is Tool.Citadel or Tool.Fabricator or Tool.Carbon) continue;
            if (!mode.IsAutoBattler && entry is Tool.Deployment or Tool.DeploymentLine or Tool.RedOrders or Tool.Disruptor) continue;
            toolPicker.AddItem(entry switch
            {
                Tool.RedOrders => "Red orders",
                Tool.Bridge => "Draw bridge",
                Tool.DeploymentLine => "Set deployment line",
                Tool.Rock => "Paint rocks", Tool.Water => "Paint water", Tool.Forest => "Paint forest", Tool.DenseForest => "Dense Forest", Tool.Marsh => "Paint marsh", Tool.Road => "Paint road", Tool.Elevation => "Organic Elevation", Tool.TieredElevation => "Tiered Elevation", Tool.Rubble => "Ruins & Rubble",
                Tool.GroundProp => "Place ground vegetation",
                Tool.SceneryField => "Paint scenery field",
                Tool.Ruin => "Destroyed Building", Tool.Wall => "Industrial Walls", Tool.Vent => "Geothermal Vent", Tool.Trench => "Trench", Tool.Barricade => "Light Barricade", Tool.Cliff => "Cliff Painter",
                Tool.Deployment => "Paint deployment zone", Tool.Move => "Move selection",
                Tool.Camera => "Place opening camera", Tool.Carbon => "Place Carbon deposit",
                Tool.Fabricator => "Place starting Fabricator", Tool.Citadel => "Move Citadel",
                _ => entry.ToString()
            }, (int)entry);
        }
        SwitchTool(Tool.Select);
    }

    private void EnsurePaint()
    {
        paint = map.GetNodeOrNull<WorldPaint>("WorldPaint");
        if (paint == null)
        {
            paint = new WorldPaint { Name = "WorldPaint", Data = new WorldPaintData { ResourceLocalToScene = true } };
            map.AddChild(paint);
            paint.Owner = map;
        }
        paint.Data ??= new WorldPaintData { ResourceLocalToScene = true };
    }

    private void FrameEditor()
    {
        if (camera == null || runningTest != null) return;
        camera.TopDown = planView.ButtonPressed;
        camera.MapOverviewEnabled = true;
        camera.SuspendPanWhileEditingText = true;
        camera.ArrowsAlwaysPan = true;
        camera.MaximumZoomSize = map.MapSize * 1.6f;
        camera.SetOpeningView(editingReserve ? ReserveOrigin : Vector3.Zero,
            editingReserve ? RedReserveFormation.HalfWidth * 2.1f : map.MapSize * 0.95f, camera.TopDown ? 0 : 45);
    }

    private void UpdateEditorGround() => map?.UpdateGroundBounds(showGrid.ButtonPressed && !previewing);

    private void LakeBasinControls()
    {
        var bank = new OptionButton();
        bank.AddItem("Industrial bank", (int)WorldPaintData.WaterBankStyle.Industrial);
        bank.AddItem("Natural sandy bank", (int)WorldPaintData.WaterBankStyle.NaturalSandy);
        context.AddChild(bank);
        bank.Select(bank.GetItemIndex((int)paint.Data.BankStyle));
        SciFiUI.StyleButton(bank, SciFiButtonStyle.Compact);
        var recessed = new CheckBox { Text = "Recess natural lakes", ButtonPressed = paint.Data.RecessedNaturalLakes };
        context.AddChild(recessed);
        var depth = Number(context, "Lake depth", paint.Data.LakeBasinDepth, 0.5, 4, 0.1);
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        context.AddChild(status);
        var terrain = map.GetNodeOrNull<CommandTerrain>("Terrain");
        if (terrain != null)
        {
            terrain.SurfaceChanged += UpdateControls;
            status.TreeExiting += () => terrain.SurfaceChanged -= UpdateControls;
        }

        void UpdateControls()
        {
            recessed.Disabled = paint.Data.BankStyle != WorldPaintData.WaterBankStyle.NaturalSandy;
            depth.Editable = paint.Data.UsesNaturalLakeBasins;
            status.Visible = paint.Data.UsesNaturalLakeBasins;
            var basins = terrain?.LakeBasins;
            status.Text = basins == null ? "Paint a broad pond to use lake depth."
                : basins.RecessedBodies == 0 && basins.LegacyBodies > 0
                    ? "Terrain-following water on this map. Lake depth applies to recessed bodies."
                    : $"{basins.RecessedBodies} recessed · {basins.LegacyBodies} terrain-following";
            recessed.TooltipText = "Broad inland water bodies can form recessed lakes. Narrow channels and bridge crossings retain their existing surface.";
        }
        bank.ItemSelected += index =>
        {
            EndPaint();
            SetValue(paint.Data.BankStyle, (WorldPaintData.WaterBankStyle)bank.GetItemId((int)index),
                value => paint.Data.BankStyle = value, true);
            UpdateControls();
        };
        recessed.Toggled += enabled =>
        {
            EndPaint();
            SetValue(paint.Data.RecessedNaturalLakes, enabled, value => paint.Data.RecessedNaturalLakes = value, true);
            UpdateControls();
        };
        depth.ValueChanged += value =>
            SetValue(paint.Data.LakeBasinDepth, (float)value, amount => paint.Data.LakeBasinDepth = amount, true);
        UpdateControls();
    }

    private ObstacleField EditorSlopeField()
    {
        if (map.LevelSettings?.EnableNaturalSlopeMovement != true ||
            GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) is not { EnableNaturalSlopeMovement: true } settings)
            return null;
        placementCatalog ??= GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres").Compile(1f);
        return map.CompileSlopeField(paint, placementCatalog, settings);
    }

    private bool TryEditorSlopeField(out ObstacleField field)
    {
        field = null;
        try { field = EditorSlopeField(); }
        catch (InvalidOperationException error)
        {
            SetStatus(error.Message);
            return false;
        }
        return true;
    }

    private void RefreshSlopeWarnings()
    {
        try
        {
            var field = EditorSlopeField();
            NaturalSlopeMovement.ValidateAuthored(map, placementCatalog, field);
        }
        catch (InvalidOperationException error) { SetStatus(error.Message); }
    }

    private bool FormationFitsSlope(Node3D node, Vector3 center)
    {
        if (node is not CommandUnitPlacement group) return true;
        if (!TryEditorSlopeField(out var slopes)) return false;
        if (slopes == null || !placementCatalog.TryResolve(group.Unit?.Id, out byte type)) return true;
        var unit = placementCatalog[type];
        var profile = slopes.ForUnit(unit);
        float yaw = group.IsInsideTree() ? group.GlobalRotation.Y : group.Rotation.Y;
        foreach (var point in group.PositionsAt(center, yaw, unit.Footprint))
            if (profile.IntersectsCircle(ObstacleField.Xz(point), unit.Footprint))
            {
                SetStatus($"This position is too steep for {unit.Name}.");
                return false;
            }
        return true;
    }

    private void RefreshMap(bool terrainChanged = false)
    {
        if (terrainChanged || paint?.Data?.UsesNaturalLakeBasins == true)
            map.GetNodeOrNull<CommandTerrain>("Terrain")?.Rebuild(force: terrainChanged);
        var terrain = map.GetNodeOrNull<CommandTerrain>("Terrain");
        if (terrain != null)
            foreach (Node child in terrain.GetChildren())
                if (child is GeothermalVent vent) vent.Seat(terrain.Field);
        foreach (var ruin in BuildingRuin.AuthoredOn(map)) PlaceAt(ruin, ruin.GlobalPosition);
        UpdateEditorGround();
        map.ReadAuthoredWalls(updateVisuals: true);
        paint.Compile();
        RefreshLayout();
        RefreshRedDisruptors();
        if (workingElevation == null && beforePaint == null) RefreshSlopeWarnings();
    }

    private void RefreshPlacement(Node3D node)
    {
        if ((node is CommandUnitPlacement or CommandLaserPlacement) && !previewReserveEntry)
        {
            RefreshPlacementBatches();
            if (node is CommandLaserPlacement) paint.RebuildUndergrowth();
            RefreshStrength();
        }
        else RefreshMap(node is TerrainHill or TerrainCliff or TerrainTrench);
    }

    private void RefreshPlacementBatches()
    {
        if (editingReserve) ReserveContainer().Position = ReserveOrigin;
        if (placementBatches == null)
        {
            var root = new Node3D { Name = "PlacementBatches" };
            map.AddChild(root, false, InternalMode.Back);
            placementBatches = new LevelLayoutPreview.PlacementBatches(root);
        }
        placementBatches.Refresh(map, redOnly: false, formationContainer: UnitContainerName);
    }

    private void RefreshLayout()
    {
        if (layout != null)
        {
            map.RemoveChild(layout);
            layout.QueueFree();
        }
        RefreshPlacementBatches();
        RefreshAircraftPreview();
        layout = LevelLayoutPreview.Build(map, formationContainer: UnitContainerName, decorationsOnly: true);
        if (editingReserve) DrawReserveGrid(layout);
        else if (previewReserveEntry) DrawReserveEntry(layout);
        RefreshStrength();
        if (editingReserve) return;
        if (map.GetNodeOrNull<Node3D>("StartingFabricators") is Node3D fabricators)
            foreach (var child in fabricators.GetChildren())
                if (child is Node3D marker)
                {
                    var model = CommandStructure.MakePreview();
                    model.Visible = true;
                    layout.AddChild(model);
                    model.GlobalPosition = new Vector3(marker.GlobalPosition.X, Surface(marker.GlobalPosition), marker.GlobalPosition.Z);
                }
        if (map.GetNodeOrNull<Marker3D>("CameraStart") is Marker3D opening)
        {
            var label = new Label3D { Text = "Opening camera", FontSize = 28, PixelSize = 0.07f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true };
            layout.AddChild(label);
            label.GlobalPosition = new Vector3(opening.GlobalPosition.X, Surface(opening.GlobalPosition) + 2f, opening.GlobalPosition.Z);
            label.Visible = !previewing;
        }
    }

    // =========================================================
    private void UpdateTool()
    {
        rectangleStart = null;
        RefreshFactionPicker();
        RefreshZonePaintBar();
        if (IsInstanceValid(ventSelection)) ventSelection.ShowRadius(false);
        ventSelection = tool is Tool.Select or Tool.Move ? selected as GeothermalVent : null;
        ventSelection?.ShowRadius(true);
        foreach (var section in new[] { mapToolsContext, unitContext, defenseContext })
            foreach (var child in section.GetChildren())
            {
                section.RemoveChild(child);
                child.QueueFree();
            }
        context = tool switch
        {
            Tool.Soldiers or Tool.Aircraft => unitContext,
            Tool.Defense => defenseContext,
            _ => mapToolsContext
        };
        if (ventSelection != null) VentSettings(ventSelection);
        switch (tool)
        {
            case Tool.Trench:
                TrenchControls();
                break;
            case Tool.Vent:
                Number(context, "Eruption radius", ventPlacementRadius, 1, 20, 0.5)
                    .ValueChanged += value => ventPlacementRadius = (float)value;
                Heading(context, "Click to place a geothermal vent. Select it to adjust the eruption cycle.", 15);
                break;
            case Tool.Aircraft:
                BuildAircraftControls();
                break;
            case Tool.Disruptor:
                Heading(context, "Drag to place a Disruptor Grid line. Right-drag to erase.", 15);
                break;
            case Tool.RedOrders:
                Heading(context, CampaignCatalog.IsOffense(mode.CampaignId) ? "Box-select Red units and assign Guard, Hard Guard, or Auto Attack." :
                    "Drag a box around Red units, then assign Move or Wait.", 15);
                break;
            case Tool.Select:
            case Tool.Move:
                Heading(context, selected == null ? "Click an object to select it." : $"Selected · {selected.Name}", 15);
                if (selected != null)
                {
                    Button(context, "Move selected", () => SwitchTool(Tool.Move));
                    Button(context, "Delete selected", () => RemoveObject(selected));
                    EditSelected(selected);
                }
                break;
            case Tool.Bridge:
                Heading(context, "Drag to place a bridge. Right-click to erase or cancel a drag.", 15);
                break;
            case Tool.GroundProp:
                GroundPropControls();
                break;
            case Tool.SceneryField:
                FieldBrushControls();
                break;
            case Tool.Rock:
            case Tool.Water:
            case Tool.Forest:
            case Tool.DenseForest:
            case Tool.Marsh:
            case Tool.Road:
            case Tool.Undergrowth:
            case Tool.Rubble:
            case Tool.Deployment:
            case Tool.Erase:
                if (tool == Tool.Rock)
                {
                    var rockPicker = new OptionButton();
                    foreach (var rock in SceneryCatalog.RockBrushes) rockPicker.AddItem(rock.Name);
                    rockPicker.Select(Array.FindIndex(SceneryCatalog.RockBrushes, rock => rock.Id == rockBrushType));
                    rockPicker.ItemSelected += index => rockBrushType = SceneryCatalog.RockBrushes[(int)index].Id;
                    context.AddChild(rockPicker);
                }
                if (tool == Tool.Water) LakeBasinControls();
                if (tool == Tool.Rubble) RubbleControls();
                if (tool == Tool.Undergrowth) UndergrowthControls();
                if (ForestBrush)
                {
                    var familyPicker = new OptionButton();
                    context.AddChild(familyPicker);
                    if (tool == Tool.DenseForest) familyPicker.AddItem("Map default / existing species");
                    foreach (var item in SceneryCatalog.ForestBrushes) familyPicker.AddItem(item.Name);
                    string selectedFamily = tool == Tool.DenseForest ? denseForestBrushFamily : forestBrushFamily;
                    int offset = tool == Tool.DenseForest ? 1 : 0;
                    int selectedIndex = Array.FindIndex(SceneryCatalog.ForestBrushes, item => item.Id == selectedFamily);
                    familyPicker.Select(Math.Max(0, selectedIndex + offset));
                    familyPicker.ItemSelected += index =>
                    {
                        EndPaint();
                        string family = index < offset ? null : SceneryCatalog.ForestBrushes[(int)index - offset].Id;
                        if (tool == Tool.DenseForest) denseForestBrushFamily = family;
                        else forestBrushFamily = family;
                    };
                    SciFiUI.StyleButton(familyPicker, SciFiButtonStyle.Compact);
                    if (tool == Tool.Forest)
                    {
                        var regularize = new CheckBox { Text = "Convert to regular forest", ButtonPressed = forestBrushRegularize };
                        context.AddChild(regularize);
                        regularize.Toggled += enabled => { EndPaint(); forestBrushRegularize = enabled; };
                    }
                }
                if (ForestBrush || tool is Tool.Marsh or Tool.Road)
                {
                    var rectangle = new CheckBox { Text = "Rectangle fill", ButtonPressed = tool == Tool.DenseForest ? denseForestRectangle : tool == Tool.Forest ? forestRectangle : tool == Tool.Road ? roadRectangle : marshRectangle };
                    context.AddChild(rectangle);
                    rectangle.Toggled += enabled =>
                    {
                        EndPaint();
                        if (tool == Tool.DenseForest) denseForestRectangle = enabled;
                        else if (tool == Tool.Forest) forestRectangle = enabled;
                        else if (tool == Tool.Road) roadRectangle = enabled;
                        else marshRectangle = enabled;
                    };
                }
                if (tool != Tool.Deployment)
                    Number(context, "Brush radius (cells)", brushRadius, 1, 14).ValueChanged += value => brushRadius = (int)value;
                Heading(context, tool == Tool.Erase ? "Click object to remove it.\nDrag over paint to erase it." : "Drag to paint. Right-drag to erase.", 15);
                break;
            case Tool.Cliff:
                Number(context, "Cliff height", cliffRise, 1, 80, 0.5).ValueChanged += value => cliffRise = (float)value;
                Heading(context, "Click points around the plateau. Click the first point to close. Right-click to cancel or remove a cliff.", 15);
                break;
            case Tool.TieredElevation:
                TieredElevationControls();
                break;
            case Tool.Elevation:
                var elevationMode = new OptionButton();
                elevationMode.AddItem("Raise / Lower");
                elevationMode.AddItem("Set Height");
                elevationMode.Select(setElevationHeight ? 1 : 0);
                context.AddChild(elevationMode);
                elevationMode.ItemSelected += choice =>
                {
                    EndElevation();
                    setElevationHeight = choice == 1;
                    UpdateTool();
                };
                Number(context, "Radius", elevationRadius, 4, 128).ValueChanged += value => elevationRadius = (float)value;
                if (setElevationHeight)
                {
                    Number(context, "Target height (0 = map baseline)", elevationTarget, -80, 80, 0.1)
                        .ValueChanged += value => elevationTarget = (float)value;
                    Heading(context, "Left-click to level the brush area with a smooth slope around it.", 15);
                }
                else
                {
                    Number(context, "Strength", elevationStrength, 0.1, 20, 0.1).ValueChanged += value => elevationStrength = (float)value;
                    Heading(context, "Left-click or drag to raise. Right-click or drag to lower.", 15);
                }
                break;
            case Tool.ReserveEntry:
                Heading(context, "Click near a battlefield edge to set the Red entry.", 15);
                break;
            case Tool.FactionWall:
            case Tool.Barricade:
            case Tool.Wall:
                Choice(context, "Paint mode", new[] { "1×1 Brush", "Line", "Rectangle Fill" },
                    (int)wallPaintMode, index => { CancelWallStroke(); wallPaintMode = (WallPaintMode)index; });
                if (tool is Tool.FactionWall or Tool.Barricade)
                {
                    Choice(context, "Faction", new[] { "Blue", "Red" }, factionWallRed ? 1 : 0,
                        index => { CancelWallStroke(); factionWallRed = index == 1; });
                    if (tool == Tool.FactionWall) Number(context, "Wall height", paint.Data.FactionWallHeight, 0.5, 80, 0.5).ValueChanged += value =>
                        SetWallValue(paint.Data.FactionWallHeight, (float)value, height => paint.Data.FactionWallHeight = height);
                }
                else
                    Number(context, "Wall height", paint.Data.IndustrialWallHeight, 0.5, 80, 0.5).ValueChanged += value =>
                        SetWallValue(paint.Data.IndustrialWallHeight, (float)value, height => paint.Data.IndustrialWallHeight = height);
                Heading(context, "Left-drag to paint. Right-drag to erase.", 15);
                break;
            case Tool.DeploymentLine:
                DeploymentLineTools();
                break;
            case Tool.Defense:
                Heading(context, SelectedDefense.ProximityMine ? "Click or drag to paint concealed mines." : "Click the map to place this defense.", 15);
                if (!mode.IsAutoBattler) Choice(context, "Faction", new[] { "Blue", "Red" }, redTower ? 1 : 0, index => redTower = index == 1);
                break;
            case Tool.Soldiers:
                if (mode.IsAutoBattler)
                {
                    if (soldierPaintMode == SoldierPaintMode.Formation)
                        Number(context, "Soldiers per formation", groupSize, 1, 256).ValueChanged += value => groupSize = (int)value;
                    Number(context, "Facing (degrees)", yaw, -180, 360).ValueChanged += value => yaw = (float)value;
                    Heading(context, soldierPaintMode switch
                    {
                        SoldierPaintMode.Brush => "Click to paint. Right-click to erase.",
                        SoldierPaintMode.Rectangle => "Drag to fill. Ctrl-drag for even spacing. Right-drag to erase.",
                        _ => "Click to place a formation."
                    }, 15);
                    break;
                }
                Choice(context, "Placement", new[] { "Formation", "Rectangle fill" }, fillRectangle ? 1 : 0,
                    index => { fillRectangle = index == 1; UpdateTool(); });
                if (!mode.IsAutoBattler)
                    UnitPicker(context, unitIndex, index => unitIndex = index);
                if (!mode.IsAutoBattler)
                    Choice(context, "Faction", new[] { "Blue", "Red" }, red ? 1 : 0, index => red = index == 1);
                if (fillRectangle)
                    Number(context, "Density scale (lower is denser)", densityScale, 0, 3, 0.05).ValueChanged += value => densityScale = (float)value;
                else Number(context, "Soldiers per formation", groupSize, 1, 256).ValueChanged += value => groupSize = (int)value;
                Number(context, "Facing (degrees)", yaw, -180, 360).ValueChanged += value => yaw = (float)value;
                Heading(context, fillRectangle ? "Drag to fill. Right-drag to erase." : "Click to place a formation.", 15);
                break;
            case Tool.Carbon:
                Number(context, "Initial Carbon", depositCarbon, 0, 1000000).ValueChanged += value => depositCarbon = (int)value;
                break;
            case Tool.Camera:
                Number(context, "Opening yaw", yaw, -180, 360).ValueChanged += value => yaw = (float)value;
                var zoom = Number(context, "Opening zoom", map.OpeningCameraSize, 30, 1800);
                zoom.ValueChanged += value => SetValue(map.OpeningCameraSize, (float)value, size => map.OpeningCameraSize = size);
                break;
        }
    }

    private void VentSettings(GeothermalVent vent)
    {
        Heading(context, "Geothermal Vent", 17);
        Number(context, "Rock formation (0–2)", vent.AppearanceVariant, 0, 2, 1).ValueChanged += value =>
            SetValue(vent.AppearanceVariant, (int)value, variant => vent.AppearanceVariant = variant);
        Number(context, "Eruption radius", vent.EffectiveRadius, 1, 20, 0.5).ValueChanged += value =>
            SetValue(vent.Radius, (float)value, radius => { vent.Radius = radius; vent.ShowRadius(vent == ventSelection); });
        Number(context, "Dormant seconds", vent.Rest, 0.25, 120, 0.25).ValueChanged += value =>
            SetValue(vent.DormantSeconds, (float)value, seconds => vent.DormantSeconds = seconds);
        Number(context, "Warning seconds", vent.Warning, 0, 30, 0.25).ValueChanged += value =>
            SetValue(vent.WarningSeconds, (float)value, seconds => vent.WarningSeconds = seconds);
        Number(context, "Eruption seconds", vent.Burst, 0.1, 15, 0.1).ValueChanged += value =>
            SetValue(vent.EruptionSeconds, (float)value, seconds => vent.EruptionSeconds = seconds);
        Number(context, "Initial cycle offset", vent.InitialOffset, -120, 120, 0.25).ValueChanged += value =>
            SetValue(vent.InitialOffset, (float)value, offset => vent.InitialOffset = offset);
        Number(context, "Launch strength", vent.Power, 0.1, 3, 0.05).ValueChanged += value =>
            SetValue(vent.Strength, (float)value, strength => vent.Strength = strength);
        Number(context, "Eruption damage", vent.Damage, 0, 1000).ValueChanged += value =>
            SetValue(vent.EruptionDamage, (float)value, damage => vent.EruptionDamage = damage);
        Heading(context, "Eruption preview", 15);
        if (SceneryLodSettings.Current.EnableGeothermalEffects)
        {
            Button(context, "Preview warning + eruption", () => vent.StartEffectPreview(true));
            Button(context, "Preview eruption", () => vent.StartEffectPreview(false));
            Button(context, "Stop / dormant", vent.StopEffectPreview);
        }
        else Heading(context, "Geothermal effects disabled in scenery settings.", 12);
    }

    private BoxMesh squareCursor;
    private CylinderMesh elevationCursor;

    private void SwitchTool(Tool next)
    {
        EndPaint();
        CancelBridge();
        CancelWallStroke();
        CancelCliffStroke();
        if (cursor?.Mesh is BoxMesh box && squareCursor != box)
        {
            squareCursor = box;
            elevationCursor = new CylinderMesh
            {
                TopRadius = 0.5f, BottomRadius = 0.5f, Height = 0.035f,
                RadialSegments = 48, Material = box.Material
            };
        }
        if (cursor != null)
        {
            cursor.Mesh = (next is Tool.Elevation or Tool.Vent) || (next == Tool.TieredElevation && !tierRectangle) ? elevationCursor : squareCursor;
            cursor.Hide();
        }
        redDisruptorLine.Cancel();
        PreviewRedDisruptors(Array.Empty<Vector2I>());
        CloseRedOrders();
        tool = next;
        if (tool == Tool.RedOrders && !editingReserve) OpenRedOrders();
        toolPicker.Select(toolPicker.GetItemIndex((int)next));
        if (next != Tool.Defense && !mode.IsAutoBattler) defensePicker.Select(0);
        if (mode.IsAutoBattler) SyncPaletteTool(next);
        UpdateTool();
    }

    private void EditSelected(Node3D node)
    {
        switch (node)
        {
            case CommandUnitPlacement group:
                UnitPicker(context, Array.IndexOf(units, units.FirstOrDefault(unit => unit.Id == group.Unit?.Id)),
                    index => SetValue(group.Unit, units[index], value => group.Unit = value));
                if (group.PaintedOffsets.Length == 0) Number(context, "Formation count", group.Count, 1, 256).ValueChanged += value =>
                    SetValue(group.Count, (int)value, count => group.Count = count);
                Number(context, "Facing", group.RotationDegrees.Y, -180, 360).ValueChanged += value =>
                    SetValue(group.RotationDegrees, new Vector3(0, (float)value, 0), rotation => group.RotationDegrees = rotation);
                break;
            case TerrainHill hill:
                Number(context, "Radius", hill.Radius, 8, 256).ValueChanged += value =>
                    SetValue(hill.Radius, (float)value, radius => hill.Radius = radius, true);
                Number(context, "Rise", hill.Rise, 0, 80).ValueChanged += value =>
                    SetValue(hill.Rise, (float)value, rise => hill.Rise = rise, true);
                break;
            case CarbonDeposit deposit:
                Number(context, "Initial Carbon", deposit.InitialCarbon, 0, 1000000).ValueChanged += value =>
                    SetValue(deposit.InitialCarbon, (int)value, amount => deposit.InitialCarbon = amount);
                break;
            case MeshInstance3D wall when wall.Mesh is BoxMesh box && wall.GetScript().AsGodotObject() != null:
                var dimensions = box.Size;
                void Resize(int axis, float size)
                {
                    Vector3 old = ((BoxMesh)wall.Mesh).Size;
                    Vector3 next = old;
                    next[axis] = size;
                    SetValue(old, next, dimension =>
                    {
                        wall.Set("wall_size", dimension);
                        PlaceAt(wall, wall.GlobalPosition);
                    });
                }
                Number(context, "Width", dimensions.X, 1, 500).ValueChanged += value => Resize(0, (float)value);
                Number(context, "Height", dimensions.Y, 0.5, 80, 0.5).ValueChanged += value => Resize(1, (float)value);
                Number(context, "Depth", dimensions.Z, 1, 500).ValueChanged += value => Resize(2, (float)value);
                break;
        }
    }

    // =========================================================
    private Vector2I? lastMinePaintCell;
    private bool minePaintActive;

    public override void _UnhandledInput(InputEvent input)
    {
        if (reviewWeather != null || map == null || !map.Visible || runningTest != null) return;
        if (input is InputEventKey { Pressed: true, Echo: false, CtrlPressed: true, Keycode: Key.Z } key)
        {
            ApplyHistory(!key.ShiftPressed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (previewing) return;
        if (debugRobots?.HandlePaint(input) == true)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.Aircraft && !editingReserve && HandleAircraftPaint(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.Disruptor && !editingReserve)
        {
            if (HandleRedDisruptors(input)) GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.RedOrders)
        {
            if (redOrderOverlay?.Handle(input) == true) GetViewport().SetInputAsHandled();
            return;
        }
        if (editingReserve && input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } reserveClick &&
            (tool is Tool.Select or Tool.Move or Tool.Erase) && WorldPoint(reserveClick.Position, out var reservePoint))
        {
            var group = ReserveContainer().GetChildren().OfType<CommandUnitPlacement>().FirstOrDefault(item =>
                item.Unit != null && item.Positions(UnitOutline.FromDefinition(item.Unit, UnitOutline.EffectiveSize(item.Unit)).Footprint)
                    .Any(point => point.DistanceSquaredTo(reservePoint) <= 2f));
            if (tool == Tool.Erase && group != null) RemoveObject(group);
            else if (tool == Tool.Move && selected is CommandUnitPlacement formation)
            {
                var destination = Snap(reservePoint);
                if (FitsStagingFormation(formation, destination))
                    SetValue(formation.Position, destination - ReserveOrigin, at => formation.Position = at);
                else SetStatus("Keep the full formation within the staging grid.");
            }
            else { selected = group; UpdateTool(); }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (editingReserve && tool is not Tool.Soldiers) return;
        if ((tool is Tool.Wall or Tool.FactionWall or Tool.Barricade) && HandleWallPaint(input)) return;
        if (tool == Tool.Bridge && HandleBridge(input)) return;
        if (tool == Tool.Trench && HandleTrench(input)) return;
        if ((tool == Tool.Deployment && zoneRectangle || tool == Tool.Forest && forestRectangle || tool == Tool.DenseForest && denseForestRectangle || tool == Tool.Marsh && marshRectangle || tool == Tool.Rubble && rubbleRectangle || tool == Tool.Road && roadRectangle || tool == Tool.Undergrowth && undergrowthRectangle) && HandleSceneryRectangle(input)) return;
        if (tool == Tool.Elevation && HandleElevation(input)) return;
        if (tool == Tool.TieredElevation && HandleTieredElevation(input)) return;
        if (tool == Tool.Cliff && HandleCliffPaint(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.Soldiers)
        {
            bool handled = mode.IsAutoBattler && soldierPaintMode == SoldierPaintMode.Brush
                ? HandleSoldierBrush(input)
                : (mode.IsAutoBattler ? soldierPaintMode == SoldierPaintMode.Rectangle : fillRectangle) && HandleSoldierRectangle(input);
            if (handled)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (input is InputEventMouseMotion motion)
        {
            if (WorldPoint(motion.Position, out var point))
            {
                ShowCursor(point);
                if (minePaintActive && tool == Tool.Defense && SelectedDefense.ProximityMine &&
                    (motion.ButtonMask & MouseButtonMask.Left) != 0 && lastMinePaintCell != Cell(point))
                {
                    lastMinePaintCell = Cell(point);
                    try { Place(point); }
                    catch (Exception error) { GD.PushError($"Mine placement failed: {error}"); SetStatus(error.Message); }
                    GetViewport().SetInputAsHandled();
                }
                if (beforePaint != null) PaintTo(Cell(point), (motion.ButtonMask & MouseButtonMask.Right) != 0);
            }
            else { cursor.Hide(); previousCell = null; }
        }
        if (input is not InputEventMouseButton mouse || mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
        if (!mouse.Pressed)
        {
            minePaintActive = false;
            lastMinePaintCell = null;
            EndPaint();
            return;
        }
        if (!WorldPoint(mouse.Position, out var hit)) return;
        if (tool == Tool.SceneryField)
        {
            EditFieldBrush(Cell(hit), mouse.ButtonIndex == MouseButton.Right);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.GroundProp)
        {
            EditGroundProp(Cell(hit), mouse.ButtonIndex == MouseButton.Right);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool == Tool.Erase && mouse.ButtonIndex == MouseButton.Left && EraseBridge(Cell(hit)))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (tool is Tool.Rock or Tool.Water or Tool.Forest or Tool.DenseForest or Tool.Marsh or Tool.Road or Tool.Rubble or Tool.Undergrowth or Tool.Deployment ||
            (tool == Tool.Erase && (mouse.ButtonIndex == MouseButton.Right || Pick(hit) == null)))
        {
            BeginPaint();
            PaintTo(Cell(hit), mouse.ButtonIndex == MouseButton.Right);
        }
        else if (mouse.ButtonIndex == MouseButton.Left)
        {
            try
            {
                Place(hit);
                minePaintActive = tool == Tool.Defense && SelectedDefense.ProximityMine;
                lastMinePaintCell = minePaintActive ? Cell(hit) : null;
            }
            catch (Exception error)
            {
                GD.PushError($"Map placement failed: {error}");
                SetStatus(error.Message);
            }
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        if (reviewWeather != null)
        {
            reviewWeather.Advance((float)delta);
            reviewWeather.Lightning.Advance((float)delta, paused: false);
            return;
        }
        UpdateElevation(delta);
        if (minePaintActive && !Input.IsMouseButtonPressed(MouseButton.Left)) { minePaintActive = false; lastMinePaintCell = null; }
        if (sceneryRectangleStart.HasValue && !Input.IsMouseButtonPressed(sceneryRectangleButton)) CancelSceneryRectangle();
        if (aircraftStroke != null && !Input.IsMouseButtonPressed(aircraftStrokeButton)) EndAircraftStroke();
        if (bridgeStart.HasValue && !Input.IsMouseButtonPressed(MouseButton.Left)) CancelBridge();
        if (wallStrokeStart.HasValue && !Input.IsMouseButtonPressed(wallStrokeButton)) CancelWallStroke();
        if (paintPreviewCooldown > 0) paintPreviewCooldown -= delta;
        if (paintPreviewPending && paintPreviewCooldown <= 0) PublishPaintPreview();
        if (rectangleStart != null && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right))
            rectangleStart = null;
        if (beforePaint != null && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right))
            EndPaint();
    }

    private bool WorldPoint(Vector2 screen, out Vector3 point)
    {
        var origin = camera.ProjectRayOrigin(screen);
        var direction = camera.ProjectRayNormal(screen);
        float height = 0;
        point = Vector3.Zero;
        for (int step = 0; step < 6; step++)
        {
            point = origin + direction * ((height - origin.Y) / direction.Y);
            height = Surface(point);
        }
        point.Y = height;
        if (!editingReserve && map.GetNodeOrNull<CommandTerrain>("Terrain")?.Field is { } terrain &&
            terrain.TryPlateauRay(origin, direction, out var cap) && cap.Y > point.Y) point = cap;
        Vector3 local = point - PaintOrigin;
        return Mathf.Abs(local.X) < PaintHalfWidth && Mathf.Abs(local.Z) < PaintHalfWidth;
    }

    private float Surface(Vector3 point) =>
        editingReserve ? 0f : map.GetNodeOrNull<CommandTerrain>("Terrain")?.SampleHeight(point.X, point.Z) ?? 0f;

    private static Vector2I Cell(Vector3 point) => new(Mathf.FloorToInt(point.X / Grid), Mathf.FloorToInt(point.Z / Grid));

    private Vector3 Snap(Vector3 point)
    {
        if (!snap.ButtonPressed) return point;
        var cell = Cell(point);
        return new Vector3((cell.X + 0.5f) * Grid, point.Y, (cell.Y + 0.5f) * Grid);
    }

    private void ShowCursor(Vector3 point)
    {
        bool brush = tool is Tool.Wall or Tool.Rock or Tool.Water or Tool.Forest or Tool.DenseForest or Tool.Marsh or Tool.Road or Tool.Rubble or Tool.Undergrowth or Tool.Deployment or Tool.Erase or Tool.SceneryField;
        var position = brush ? new Vector3((Cell(point).X + 0.5f) * Grid, 0, (Cell(point).Y + 0.5f) * Grid) : Snap(point);
        position.Y = Surface(position) + 0.13f;
        cursor.GlobalPosition = position;
        cursor.Scale = tool switch
        {
            Tool.Wall => new(Grid, 1, Grid),
            Tool.Vent => new(ventPlacementRadius * 2f, 1f, ventPlacementRadius * 2f),
            Tool.Citadel or Tool.Ruin => new(10, 1, 10),
            Tool.GroundProp => new(Grid, .1f, Grid),
            Tool.SceneryField => new(Grid * (2 * fieldBrushRadius - 1), .1f, Grid * (2 * fieldBrushRadius - 1)),
            Tool.Defense => TowerCursor(),
            Tool.Carbon or Tool.Fabricator => new(6, 1, 6),
            _ when brush => new(Grid * (brushRadius * 2 - 1), 1, Grid * (brushRadius * 2 - 1)),
            _ => Vector3.One * 1.5f
        };
        cursor.Show();
    }

    // =========================================================
    private void BeginPaint()
    {
        EndPaint();
        strokeZoneFaction = map.AutoBattlerRules?.MultiFactionDeployment == true ? zoneFaction : Factions.Blue;
        beforePaint = (paint.Data.RockCells, paint.Data.WaterCells, paint.Data.ForestCells, paint.Data.DenseForestCells, paint.Data.MarshCells, paint.Data.RoadCells, paint.Data.RubbleCells, paint.Data.UndergrowthCells, map.AutoBattlerRules?.ZoneCells(strokeZoneFaction), paint.Data.ForestFamilies, paint.Data.GeneratedForestFamilies, paint.Data.GeneratedForestTrees, paint.Data.RockTypes);
        rocks = new(paint.Data.RockCells);
        rockTypes = new(paint.Data.RockTypes);
        water = new(paint.Data.WaterCells);
        forest = new(paint.Data.ForestCells);
        forestFamilies = new(paint.Data.ForestFamilies);
        generatedForestFamilies = new(paint.Data.GeneratedForestFamilies);
        generatedForestTrees = new(paint.Data.GeneratedForestTrees);
        denseForest = new(paint.Data.DenseForestCells);
        marsh = new(paint.Data.MarshCells);
        roads = new(paint.Data.RoadCells);
        undergrowth = new Rubble(paint.Data.UndergrowthCells);
        rubble = new();
        foreach (var entry in paint.Data.RubbleCells) rubble.Add(entry.Key, entry.Value);
        deployment = map.AutoBattlerRules == null ? new() : new(map.AutoBattlerRules.ZoneCells(strokeZoneFaction));
        paintChanged = paintPreviewPending = false;
        paintPreviewCooldown = 0;
    }

    private void PaintTo(Vector2I cell, bool erase)
    {
        if (previousCell == cell) return;
        var from = previousCell ?? cell;
        int steps = Math.Max(Math.Abs(cell.X - from.X), Math.Abs(cell.Y - from.Y));
        bool changed = false;
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0 : i / (float)steps;
            var center = new Vector2I(Mathf.RoundToInt(Mathf.Lerp(from.X, cell.X, t)), Mathf.RoundToInt(Mathf.Lerp(from.Y, cell.Y, t)));
            for (int z = 1 - brushRadius; z < brushRadius; z++)
            for (int x = 1 - brushRadius; x < brushRadius; x++)
            {
                var next = center + new Vector2I(x, z);
                if (x * x + z * z >= brushRadius * brushRadius || !paint.Contains(next)) continue;
                if (tool == Tool.Erase || (erase && tool == Tool.Rock) || (!erase && tool == Tool.Water))
                {
                    changed |= rocks.Remove(next);
                    changed |= rockTypes.Remove(next);
                }
                if (tool == Tool.Erase || (erase && tool == Tool.Water)) changed |= water.Remove(next);
                if (tool == Tool.Erase) changed |= forest.Remove(next);
                if (tool == Tool.Erase || ((tool is Tool.Rock or Tool.Water) && !erase)) changed |= denseForest.Remove(next);
                if (ForestBrush) changed |= PaintForestCell(next, erase, tool == Tool.DenseForest);
                if (tool == Tool.Erase || ((tool is Tool.Rock or Tool.Water) && !erase))
                {
                    changed |= forestFamilies.Remove(next);
                    changed |= generatedForestFamilies.Remove(next);
                    changed |= generatedForestTrees.Remove(next);
                }
                if (tool == Tool.Erase || (erase && tool == Tool.Marsh)) changed |= marsh.Remove(next);
                if (tool == Tool.Erase || (erase && tool == Tool.Deployment)) changed |= deployment.Remove(next);
                if (tool is Tool.Road or Tool.Erase) changed |= PaintRoadCell(next, erase || tool == Tool.Erase);
                if (tool is Tool.Undergrowth or Tool.Erase) changed |= PaintUndergrowth(next, erase || tool == Tool.Erase);
                if (tool is Tool.Rubble or Tool.Erase) changed |= PaintRubbleCell(next, erase || tool == Tool.Erase);
                if (erase || tool == Tool.Erase) continue;
                if (tool is Tool.Rock or Tool.Water) changed |= rubble.Remove(next);
                if (tool == Tool.Marsh && !water.Contains(next) && !rocks.Contains(next)) changed |= marsh.Add(next);
                if (tool is Tool.Rock or Tool.Water)
                {
                    changed |= marsh.Remove(next);
                    changed |= roads.Remove(next);
                }
                if (tool == Tool.Rock)
                {
                    changed |= forest.Remove(next);
                    changed |= water.Remove(next);
                    changed |= rocks.Add(next);
                    if (rockBrushType == paint.Data.DefaultRockType) changed |= rockTypes.Remove(next);
                    else if (!rockTypes.TryGetValue(next, out string priorRock) || priorRock != rockBrushType)
                    {
                        rockTypes[next] = rockBrushType;
                        changed = true;
                    }
                }
                if (tool == Tool.Water) { changed |= forest.Remove(next); changed |= water.Add(next); }
                if (tool == Tool.Deployment) changed |= PaintDeploymentCell(next, erase: false);
            }
        }
        previousCell = cell;
        if (!changed) return;
        paintPreviewPending = true;
        if (paintPreviewCooldown <= 0) PublishPaintPreview();
    }

    // =========================================================
    private void RubbleControls()
    {
        var variants = new OptionButton();
        variants.AddItem("Small rubble", (int)WorldPaint.RubbleKind.Small);
        variants.AddItem("Heavy rubble", (int)WorldPaint.RubbleKind.Heavy);
        variants.AddItem("Structural ruins", (int)WorldPaint.RubbleKind.Ruin);
        variants.Select((int)rubbleKind - 1);
        variants.ItemSelected += index => { EndPaint(); rubbleKind = (WorldPaint.RubbleKind)variants.GetItemId((int)index); };
        context.AddChild(variants);
        Number(context, "Density (%)", rubbleDensity, 1, 100).ValueChanged += value => rubbleDensity = (int)value;
        var rectangle = new CheckBox { Text = "Rectangle fill", ButtonPressed = rubbleRectangle };
        rectangle.Toggled += enabled => { EndPaint(); rubbleRectangle = enabled; };
        context.AddChild(rectangle);
    }

    private bool PaintRubbleCell(Vector2I cell, bool erase)
    {
        if (erase) return rubble.Remove(cell);
        if (rocks.Contains(cell) || water.Contains(cell) || WorldPaint.RubbleSeed(cell) % 100u >= (uint)rubbleDensity) return false;
        int variant = (int)rubbleKind;
        if (rubble.TryGetValue(cell, out int old) && old == variant) return false;
        rubble[cell] = variant;
        return true;
    }

    private bool HandleSceneryRectangle(InputEvent input)
    {
        if (input is InputEventMouseMotion motion && sceneryRectangleStart is { } origin)
        {
            if (WorldPoint(motion.Position, out var point))
            {
                var area = RectangleArea(origin, Cell(point));
                Vector2 center = (area.Min + area.Max) * 0.5f;
                var at = new Vector3(center.X, 0f, center.Y);
                at.Y = Surface(at) + 0.15f;
                cursor.GlobalPosition = at;
                cursor.Scale = new Vector3(area.Width * Grid, 1f, area.Depth * Grid);
                cursor.Show();
            }
            else cursor.Hide();
            return true;
        }
        if (input is not InputEventMouseButton mouse || mouse.ButtonIndex is not (MouseButton.Left or MouseButton.Right))
            return false;
        if (mouse.Pressed)
        {
            if (sceneryRectangleStart == null && WorldPoint(mouse.Position, out var point) && paint.Contains(Cell(point)))
            {
                sceneryRectangleStart = Cell(point);
                sceneryRectangleButton = mouse.ButtonIndex;
                ShowCursor(point);
                cursor.Scale = new Vector3(Grid, 1f, Grid);
            }
        }
        else if (sceneryRectangleStart is { } start && mouse.ButtonIndex == sceneryRectangleButton)
        {
            CancelSceneryRectangle();
            if (WorldPoint(mouse.Position, out var point)) FillSceneryRectangle(start, Cell(point), mouse.ButtonIndex == MouseButton.Right);
        }
        GetViewport().SetInputAsHandled();
        return true;
    }

    private void CancelSceneryRectangle()
    {
        if (sceneryRectangleStart == null) return;
        sceneryRectangleStart = null;
        cursor?.Hide();
    }

    private bool PaintRoadCell(Vector2I cell, bool erase) =>
        erase ? roads.Remove(cell) : !rocks.Contains(cell) && !water.Contains(cell) && roads.Add(cell);

    private bool PaintForestCell(Vector2I cell, bool erase, bool denseBrush)
    {
        if (erase)
        {
            bool removed = denseForest.Remove(cell);
            if (!denseBrush) removed |= forest.Remove(cell);
            if (removed)
            {
                forestFamilies.Remove(cell);
                generatedForestFamilies.Remove(cell);
                generatedForestTrees.Remove(cell);
            }
            return removed;
        }
        bool changed = rocks.Remove(cell) | water.Remove(cell);
        bool wasDense = denseForest.Contains(cell);
        bool regularizing = !denseBrush && forestBrushRegularize && wasDense;
        if (denseBrush)
        {
            changed |= forest.Remove(cell);
            changed |= denseForest.Add(cell);
        }
        else
        {
            if (forestBrushRegularize) changed |= denseForest.Remove(cell);
            if (!denseForest.Contains(cell)) changed |= forest.Add(cell);
        }

        string family = denseBrush ? denseForestBrushFamily : forestBrushFamily;
        if (wasDense != denseForest.Contains(cell))
            changed |= generatedForestTrees.Remove(cell);
        if (!regularizing && family != null)
        {
            changed |= generatedForestFamilies.Remove(cell);
            changed |= generatedForestTrees.Remove(cell);
            if (!forestFamilies.TryGetValue(cell, out string previous) || previous != family)
            {
                forestFamilies[cell] = family;
                changed = true;
            }
        }
        return changed;
    }

    private bool PaintDeploymentCell(Vector2I cell, bool erase)
    {
        if (erase) return deployment.Remove(cell);
        var center = new Vector3((cell.X + 0.5f) * Grid, 0f, (cell.Y + 0.5f) * Grid);
        return map.AutoBattlerRules.AllowsSide(center, Grid * 0.5f, blue: true) && deployment.Add(cell);
    }

    private void FillSceneryRectangle(Vector2I start, Vector2I end, bool erase)
    {
        BeginPaint();
        var area = RectangleArea(start, end);
        for (int z = area.Z; z < area.Z + area.Depth; z++)
        for (int x = area.X; x < area.X + area.Width; x++)
        {
            var cell = new Vector2I(x, z);
            if (!paint.Contains(cell)) continue;
            if (tool == Tool.Deployment) paintPreviewPending |= PaintDeploymentCell(cell, erase);
            else if (ForestBrush) paintPreviewPending |= PaintForestCell(cell, erase, tool == Tool.DenseForest);
            else if (tool == Tool.Undergrowth) paintPreviewPending |= PaintUndergrowth(cell, erase);
            else if (tool == Tool.Rubble) paintPreviewPending |= PaintRubbleCell(cell, erase);
            else if (tool == Tool.Road) paintPreviewPending |= PaintRoadCell(cell, erase);
            else if (erase) paintPreviewPending |= marsh.Remove(cell);
            else if (!rocks.Contains(cell) && !water.Contains(cell)) paintPreviewPending |= marsh.Add(cell);
        }
        EndPaint();
    }

    // Mouse motion can arrive much faster than the renderer can replace forest batches.
    private void PublishPaintPreview()
    {
        if (!paintPreviewPending || beforePaint is not { } previous) return;
        paintPreviewPending = false;
        paintPreviewCooldown = PaintPreviewInterval;
        string terrainError = tool == Tool.Undergrowth ? null : paint.TerrainValidationError(new(rocks), new(water));
        int forestLimit = Math.Min(ForestBatchSettings.ForestCellCeiling,
            Math.Max(ForestBatchSettings.ForestCellLimit, previous.Forest.Count + previous.DenseForest.Count));
        bool forestOverBudget = forest.Count + denseForest.Count > forestLimit;
        if (terrainError != null || undergrowth.Count > WorldPaint.MaxPaintedCells || forestOverBudget ||
            !WorldPaint.ValidDenseForest(denseForest) ||
            marsh.Count > WorldPaint.MaxPaintedCells || roads.Count > WorldPaint.MaxPaintedCells || !WorldPaint.ValidRubble(rubble) || deployment.Count > WorldPaint.MaxPaintedCells)
        {
            beforePaint = null;
            previousCell = null;
            SetPaint(previous, strokeZoneFaction, refreshLayout: tool is Tool.Deployment or Tool.Erase or Tool.Rubble, undergrowthOnly: tool == Tool.Undergrowth, forestBrush: ForestBrush);
            SetStatus(terrainError ?? (forestOverBudget
                ? $"Stroke exceeded the {forestLimit:N0}-cell forest limit and was reverted."
                : "Stroke exceeded the paint budget (up to 48 structural ruins) and was reverted."));
            return;
        }
        paintChanged = true;
        var rubbleSnapshot = new Rubble();
        foreach (var entry in rubble) rubbleSnapshot.Add(entry.Key, entry.Value);
        SetPaint((Sorted(rocks), Sorted(water), Sorted(forest), Sorted(denseForest), Sorted(marsh), Sorted(roads), rubbleSnapshot, new Rubble(undergrowth), Sorted(deployment), new ForestFamilies(forestFamilies),
            new ForestFamilies(generatedForestFamilies), new ForestTrees(generatedForestTrees), new ForestFamilies(rockTypes)), strokeZoneFaction,
            refreshLayout: tool is Tool.Deployment or Tool.Erase or Tool.Rubble, undergrowthOnly: tool == Tool.Undergrowth, forestBrush: ForestBrush);
    }

    private static Cells Sorted(HashSet<Vector2I> cells) => new(cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X));

    private void EndPaint()
    {
        CancelSceneryRectangle();
        CancelTrench();
        EndAircraftStroke();
        EndElevation();
        PublishPaintPreview();
        if (beforePaint is not { } previous) return;
        beforePaint = null;
        previousCell = null;
        if (!paintChanged) return;
        (Cells, Cells, Cells, Cells, Cells, Cells, Rubble, Rubble, Cells, ForestFamilies, ForestFamilies, ForestTrees, ForestFamilies) next = (paint.Data.RockCells, paint.Data.WaterCells, paint.Data.ForestCells, paint.Data.DenseForestCells, paint.Data.MarshCells, paint.Data.RoadCells, paint.Data.RubbleCells, paint.Data.UndergrowthCells, map.AutoBattlerRules?.ZoneCells(strokeZoneFaction), paint.Data.ForestFamilies, paint.Data.GeneratedForestFamilies, paint.Data.GeneratedForestTrees, paint.Data.RockTypes);
        bool refreshLayout = tool is Tool.Deployment or Tool.Erase or Tool.Rubble;
        bool undergrowthOnly = tool == Tool.Undergrowth;
        byte faction = strokeZoneFaction;
        bool forestBrush = ForestBrush;
        Remember(() => SetPaint(previous, faction, refreshLayout, undergrowthOnly, forestBrush),
            () => SetPaint(next, faction, refreshLayout, undergrowthOnly, forestBrush));
        RefreshSlopeWarnings();
    }

    private void SetPaint((Cells Rocks, Cells Water, Cells Forest, Cells DenseForest, Cells Marsh, Cells Road, Rubble Rubble, Rubble Undergrowth, Cells Zone, ForestFamilies Families, ForestFamilies GeneratedFamilies, ForestTrees GeneratedTrees, ForestFamilies RockTypes) cells, byte faction, bool refreshLayout = true, bool undergrowthOnly = false, bool forestBrush = false)
    {
        if (undergrowthOnly)
        {
            paint.Data.UndergrowthCells = cells.Undergrowth;
            paint.RebuildUndergrowth();
            return;
        }
        if (forestBrush && paint.Data.RockCells.SequenceEqual(cells.Rocks) &&
            paint.Data.WaterCells.SequenceEqual(cells.Water))
        {
            paint.Data.ForestCells = cells.Forest;
            paint.Data.DenseForestCells = cells.DenseForest;
            paint.Data.ForestFamilies = cells.Families;
            paint.Data.GeneratedForestFamilies = cells.GeneratedFamilies;
            paint.Data.GeneratedForestTrees = cells.GeneratedTrees;
            paint.RebuildForest();
            return;
        }
        paint.Data.ForestFamilies = cells.Families;
        paint.Data.GeneratedForestFamilies = cells.GeneratedFamilies;
        paint.Data.GeneratedForestTrees = cells.GeneratedTrees;
        if (paint.Data.UndergrowthCells != cells.Undergrowth) paint.Data.UndergrowthCells = cells.Undergrowth;
        paint.Data.RockTypes = cells.RockTypes;
        paint.Data.RockCells = cells.Rocks;
        paint.Data.WaterCells = cells.Water;
        paint.Data.ForestCells = cells.Forest;
        paint.Data.DenseForestCells = cells.DenseForest;
        paint.Data.MarshCells = cells.Marsh;
        paint.Data.RoadCells = cells.Road;
        bool rubbleChanged = paint.Data.RubbleCells.Count != cells.Rubble.Count ||
            cells.Rubble.Any(entry => !paint.Data.RubbleCells.TryGetValue(entry.Key, out int variant) || variant != entry.Value);
        paint.Data.RubbleCells = cells.Rubble;
        if (refreshLayout) map.AutoBattlerRules?.SetZoneCells(faction, cells.Zone);
        map.GetNodeOrNull<CommandTerrain>("Terrain")?.Rebuild(force: false);
        if (refreshLayout || previewReserveEntry || rubbleChanged) RefreshMap();
        else
        {
            paint.Compile();
            if (beforePaint == null) RefreshSlopeWarnings();
        }
    }

    // =========================================================
    private IEnumerable<Node3D> Objects()
    {
        foreach (string path in new[] { "Obstacles", "Terrain", "StartingUnits", "Resources", "StartingFabricators", "StartingDefenses", BuildingRuin.Container })
            if (map.GetNodeOrNull<Node3D>(path) is Node3D container)
                foreach (var child in container.GetChildren())
                    if (child is Node3D node) yield return node;
        foreach (string path in new[] { "Citadel", "CameraStart", "HostileFabricator" })
            if (map.GetNodeOrNull<Node3D>(path) is Node3D node) yield return node;
    }

    private Node3D Pick(Vector3 point)
    {
        Node3D nearest = null;
        float best = float.PositiveInfinity;
        foreach (var node in Objects())
        {
            var offset = point - node.GlobalPosition;
            float distance = new Vector2(offset.X, offset.Z).Length();
            bool hit = node switch
            {
                MeshInstance3D mesh when mesh.Mesh is BoxMesh => (mesh.GlobalTransform * mesh.GetAabb()).HasPoint(
                    new Vector3(point.X, mesh.GlobalPosition.Y, point.Z)),
                CommandUnitPlacement group when group.PaintedOffsets.Length > 0 => distance <= 4 ||
                    group.Positions(0).Any(position => new Vector2(position.X - point.X, position.Z - point.Z).LengthSquared() <= 4),
                TerrainHill hill => distance <= Mathf.Min(8, hill.Radius),
                GeothermalVent vent => distance <= vent.PickRadius,
                BuildingRuin ruin => ruin.BoundsAt(ruin.GlobalPosition).HasPoint(ObstacleField.Xz(point)),
                TerrainTrench trench => trench.Floor.HasPoint(ObstacleField.Xz(point)),
                _ => distance <= (node.Name == "Citadel" ? 7 : 4)
            };
            if (hit && distance < best) { best = distance; nearest = node; }
        }
        return nearest;
    }

    private void Place(Vector3 hit)
    {
        Vector3 point = Snap(hit);
        switch (tool)
        {
            case Tool.Select:
                selected = Pick(hit);
                UpdateTool();
                return;
            case Tool.Move:
                if (selected == null) { selected = Pick(hit); UpdateTool(); }
                else Move(selected, point);
                return;
            case Tool.Erase:
                RemoveObject(Pick(hit));
                return;
            case Tool.Citadel:
                Move(map.GetNode<Node3D>("Citadel"), point);
                return;
            case Tool.DeploymentLine:
                SetLine(map.AutoBattlerRules.LineAxis == AutoBattlerRules.DeploymentAxis.Disabled
                    ? AutoBattlerRules.DeploymentAxis.Z : map.AutoBattlerRules.LineAxis, point);
                return;
            case Tool.Camera:
                var marker = map.GetNode<Marker3D>("CameraStart");
                var oldTransform = marker.Transform;
                var next = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), new Vector3(point.X, 0, point.Z));
                SetValue(oldTransform, next, value => marker.Transform = value);
                return;
        }
        Node3D node;
        string parent;
        switch (tool)
        {
            case Tool.ReserveEntry:
                SetReserveEntry(point);
                return;
            case Tool.Soldiers:
                var formation = LoadNode<CommandUnitPlacement>("res://GAMEPLAY/DEPLOYMENT/COMMAND/CommandUnitPlacement.tscn");
                formation.Unit = units[unitIndex];
                formation.Faction = (CommandUnitPlacement.Team)SoldierPaintFaction;
                formation.Count = groupSize;
                formation.RotationDegrees = new Vector3(0, yaw, 0);
                node = formation; parent = UnitContainerName;
                break;
            case Tool.Defense:
                node = new CommandLaserPlacement { Name = "Defense", Definition = SelectedDefense, Red = mode.IsAutoBattler ? !CampaignCatalog.IsDefense(mode.CampaignId) : redTower };
                parent = "StartingDefenses";
                break;
            case Tool.Ruin:
                if (Objects().OfType<BuildingRuin>().Count() >= WreckField.Capacity)
                {
                    SetStatus($"A map supports up to {WreckField.Capacity} destroyed buildings.");
                    return;
                }
                node = new BuildingRuin { Name = "DestroyedBuilding" };
                parent = BuildingRuin.Container;
                break;
            case Tool.Vent:
                if (Objects().OfType<GeothermalVent>().Count() >= GeothermalVent.MaxPerMap)
                {
                    SetStatus($"A map supports up to {GeothermalVent.MaxPerMap} vents.");
                    return;
                }
                node = new GeothermalVent { Name = "GeothermalVent", Radius = ventPlacementRadius,
                    AppearanceVariant = (int)((unchecked((uint)Mathf.RoundToInt(point.X * 13f) * 73856093u ^
                        (uint)Mathf.RoundToInt(point.Z * 13f) * 19349663u)) % 3u) };
                parent = "Terrain";
                break;
            case Tool.Fabricator:
                if (!map.HasNode("StartingFabricators"))
                {
                    var starting = new Node3D { Name = "StartingFabricators" };
                    map.AddChild(starting);
                    starting.Owner = map;
                }
                node = new Marker3D { Name = "Fabricator" };
                parent = "StartingFabricators";
                break;
            case Tool.Carbon:
                var deposit = LoadNode<CarbonDeposit>("res://WORLD/RESOURCES/CARBON/CarbonDeposit.tscn");
                deposit.InitialCarbon = depositCarbon;
                node = deposit; parent = "Resources";
                break;
            default: return;
        }
        if (!TryAddPlacement(node, parent, point)) node.Free();
    }

    private bool TryAddPlacement(Node3D node, string parent, Vector3 point)
    {
        if (node is BuildingRuin ruin && !RuinSiteClear(ruin, point)) return false;
        if (node is CommandLaserPlacement tower)
        {
            point = tower.SnapCenter(point);
            if (!TowerSiteClear(tower, point)) return false;
            if (Objects().Count(item => item is CommandLaserPlacement) >= CommandSandbox.MaxStartingTowers)
            {
                SetStatus($"A level supports up to {CommandSandbox.MaxStartingTowers} starting defense towers.");
                return false;
            }
        }
        if (parent != RedReserveFormation.ContainerName && !FormationFitsSlope(node, point)) return false;
        if (parent != RedReserveFormation.ContainerName && !FitsPresetSide(node, point))
        {
            SetStatus("Place the entire formation or defense inside its allowed deployment area.");
            return false;
        }
        if (parent == RedReserveFormation.ContainerName && node is CommandUnitPlacement reserve &&
            reserve.Unit != null && !FitsStagingFormation(reserve, point))
        {
            SetStatus("Keep the full formation within the staging grid.");
            return false;
        }
        if (map.GetNodeOrNull<Node3D>(parent) is not Node3D container)
        {
            container = new Node3D { Name = parent };
            map.AddChild(container);
            container.Owner = map;
        }
        Vector3 stagingPosition = parent == RedReserveFormation.ContainerName ? point - ReserveOrigin : Vector3.Zero;
        void Add()
        {
            container.AddChild(node, true);
            node.Owner = map;
            if (parent == RedReserveFormation.ContainerName) node.Position = stagingPosition;
            else PlaceAt(node, point);
            RefreshPlacement(node);
        }
        void Remove()
        {
            container.RemoveChild(node);
            if (selected == node) selected = null;
            RefreshPlacement(node);
        }
        detached.Add(node);
        Add();
        Remember(Remove, Add);
        return true;
    }

    private bool RuinSiteClear(BuildingRuin ruin, Vector3 point)
    {
        var bounds = ruin.BoundsAt(point);
        if (ruin.Fits(point, map.MapSize * .5f) && !Objects().OfType<BuildingRuin>()
            .Any(other => other != ruin && bounds.Intersects(other.BoundsAt(other.GlobalPosition)))) return true;
        SetStatus("Keep the destroyed building inside the map and clear of other ruins.");
        return false;
    }

    private void Move(Node3D node, Vector3 point)
    {
        if (node is BuildingRuin ruin && !RuinSiteClear(ruin, point)) return;
        if (node is TerrainTrench) { SetStatus("Erase and redraw to relocate a trench."); return; }
        if (node is CommandLaserPlacement tower)
        {
            point = tower.SnapCenter(point);
            if (!TowerSiteClear(tower, point)) return;
        }
        if (!editingReserve && !FormationFitsSlope(node, point)) return;
        if (!FitsPresetSide(node, point))
        {
            SetStatus("Move the entire enemy formation or defense onto its faction’s side.");
            return;
        }
        Vector3 old = node.GlobalPosition;
        void Apply(Vector3 at)
        {
            PlaceAt(node, at);
            RefreshPlacement(node);
        }
        Apply(point);
        Remember(() => { node.GlobalPosition = old; RefreshPlacement(node); }, () => Apply(point));
    }

    private void PlaceAt(Node3D node, Vector3 point)
    {
        point.Y = node is TerrainHill || node.Name == "CameraStart" ? 0 : Surface(point);
        if (node is MeshInstance3D mesh && mesh.Mesh is BoxMesh box) point.Y += box.Size.Y * 0.5f;
        node.GlobalPosition = point;
    }

    private void RemoveObject(Node3D node)
    {
        if (node == null) return;
        if (node.Name == "Citadel" || node.Name == "CameraStart")
        {
            SetStatus("Move this required marker with the Move tool.");
            return;
        }
        var parent = node.GetParent();
        int index = node.GetIndex();
        void Remove() { parent.RemoveChild(node); selected = null; RefreshPlacement(node); }
        void Restore()
        {
            parent.AddChild(node, true);
            parent.MoveChild(node, index);
            node.Owner = map;
            RefreshPlacement(node);
        }
        detached.Add(node);
        Remove();
        Remember(Restore, Remove);
        UpdateTool();
    }

    private static T LoadNode<T>(string path) where T : Node3D => GD.Load<PackedScene>(path).Instantiate<T>();

    private void SetValue<T>(T old, T value, Action<T> setter, bool terrainChanged = false)
    {
        if (EqualityComparer<T>.Default.Equals(old, value)) return;
        void Apply(T item) { setter(item); RefreshMap(terrainChanged); }
        Apply(value);
        Remember(() => Apply(old), () => Apply(value));
    }

    private void Remember(Action back, Action forward)
    {
        var rules = map.AutoBattlerRules;
        if (rules?.RedOpeningOrders.Length > 0 && tool != Tool.RedOrders)
        {
            var before = rules.RedOpeningOrders;
            var remaining = rules.ReadRedOrders();
            var orders = new Dictionary<SoldierPlacement, DeploymentOrderOverlay.Order>();
            foreach (var soldier in AuthoredRedSoldiers())
                if (remaining.TryGetValue(AutoBattlerRules.RedOrderKey(soldier.Position()), out var order))
                    orders[soldier] = order;
            var after = AutoBattlerRules.WriteRedOrders(orders);
            if (before.Length != after.Length)
            {
                rules.RedOpeningOrders = after;
                var undoEdit = back;
                var redoEdit = forward;
                back = () => { undoEdit(); rules.RedOpeningOrders = before; };
                forward = () => { redoEdit(); rules.RedOpeningOrders = after; };
            }
        }
        undo.Push((back, forward));
        redo.Clear();
        RefreshHistoryButtons();
        dirty = true;
        SetStatus();
    }

    private void ApplyHistory(bool back)
    {
        if (runningTest != null || map == null) return;
        EndPaint();
        CancelBridge();
        CancelWallStroke();
        CancelCliffStroke();
        rectangleStart = null;
        var from = back ? undo : redo;
        var to = back ? redo : undo;
        if (!from.TryPop(out var edit)) return;
        if (back) edit.Undo(); else edit.Redo();
        if (tool == Tool.RedOrders) { CloseRedOrders(); OpenRedOrders(); }
        to.Push(edit);
        RefreshHistoryButtons();
        UpdateTool();
        dirty = true;
        SetStatus();
    }
}
