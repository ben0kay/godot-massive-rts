// Provides the new-level choice and previews procedural terrain before opening the map.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class LevelEditor
{
    private BattlefieldWeather reviewWeather;

    // =========================================================
    private void ChooseNewLevel()
    {
        if (selectedCampaignId == null) return;
        var adapter = LevelEditorMode.Supported.Single(entry => entry.CampaignId == selectedCampaignId);
        var dialog = NewLevelDialog("New Level", out var content);
        Button(content, "Blank", () =>
        {
            dialog.Hide();
            dialog.QueueFree();
            Open(null);
        });
        Button(content, "Procedural", () =>
        {
            dialog.Hide();
            dialog.QueueFree();
            ShowProceduralSetup(adapter);
        });
        dialog.PopupCentered();
    }

    private AcceptDialog NewLevelDialog(string title, out VBoxContainer content)
    {
        var dialog = new AcceptDialog { Title = title, Exclusive = true, Transient = true };
        content = new VBoxContainer();
        dialog.AddChild(content);
        interfaceRoot.AddChild(dialog);
        dialog.GetOkButton().Hide();
        dialog.Canceled += dialog.QueueFree;
        return dialog;
    }

    // =========================================================
    private void ShowProceduralSetup(LevelEditorMode adapter)
    {
        var dialog = NewLevelDialog("Procedural Level", out var content);
        Vector2 viewport = GetViewport().GetVisibleRect().Size;
        // Responsive target size, never a minimum inherited from the preview.
        int dialogWidth = Mathf.Max(1, (int)viewport.X - 12);
        int dialogHeight = Mathf.Max(1, (int)viewport.Y - 36);
        bool randomizing = false;
        bool wide = dialogWidth >= 1120;
        dialog.Theme = ProceduralTheme();
        // Keep the compact local typography and native edit/menu styles. UI-FX1
        // adds the shared effects only to the controls that opt in below.
        var cosmetics = SciFiUIConfig.Current;
        content.Theme = dialog.Theme;
        SciFiUI.ApplyTheme(content, cosmetics);
        if (cosmetics.EnableSciFiEffects)
        {
            // The native dialog owns its title/close button. Draw the glowing
            // window shell inside it, with room for the frame and its halo.
            SciFiUI.AttachFrame(content, SciFiFrameStyle.Window, config: cosmetics, showFill: false, extendGlow: false);
            var inset = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            foreach (string edge in new[] { "left", "right", "top", "bottom" })
                inset.AddThemeConstantOverride("margin_" + edge, 10);
            content.AddChild(inset);
            content = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill };
            inset.AddChild(content);
        }
        content.AddThemeConstantOverride("separation", 10);
        var titleBar = ProceduralPanel(content, new Color("102b40"), ProceduralAccent, 8, 12, SciFiFrameStyle.Header);
        var titleRow = new HBoxContainer();
        titleBar.AddChild(titleRow);
        var title = Heading(titleRow, "//  PROCEDURAL LEVEL", 21);
        title.AddThemeColorOverride("font_color", ProceduralAccent);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var subtitle = Heading(titleRow, "WORLD GENERATION", 12);
        subtitle.AddThemeColorOverride("font_color", UIMasterConfig.Current.MutedText);
        subtitle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var masterPanel = ProceduralPanel(content, new Color("10283b"), ProceduralAccent.Darkened(.42f), 5, 8, SciFiFrameStyle.Header);
        var masterRow = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Begin };
        masterRow.AddThemeConstantOverride("h_separation", 10);
        masterRow.AddThemeConstantOverride("v_separation", 4);
        masterPanel.AddChild(masterRow);
        var masterTitle = Heading(masterRow, "MASTER SETTINGS", 13);
        masterTitle.AddThemeColorOverride("font_color", ProceduralAccent);
        masterTitle.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        // Tabs only change the visible settings page. Controls and the preview
        // candidate remain alive for the entire setup/review session.
        var tabRow = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.Begin };
        tabRow.AddThemeConstantOverride("h_separation", 5);
        tabRow.AddThemeConstantOverride("v_separation", 4);
        content.AddChild(tabRow);
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        content.AddChild(body);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = wide ? .75f : 1.05f,
            FollowFocus = true
        };
        body.AddChild(scroll);
        var settingsPages = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(settingsPages);
        var tabGroup = new ButtonGroup();
        var pages = new List<VBoxContainer>();
        VBoxContainer Page(string name)
        {
            bool first = pages.Count == 0;
            var page = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Visible = first };
            page.AddThemeConstantOverride("separation", 8);
            pages.Add(page);
            settingsPages.AddChild(page);
            var tab = new Button
            {
                Text = name, ToggleMode = true, ButtonGroup = tabGroup, ButtonPressed = first,
                CustomMinimumSize = new Vector2(wide ? 122 : 84, 34)
            };
            tabRow.AddChild(tab);
            SciFiUI.StyleButton(tab, SciFiButtonStyle.Secondary, config: cosmetics);
            tab.Pressed += () =>
            {
                foreach (var item in pages) item.Visible = item == page;
                scroll.ScrollVertical = 0;
            };
            return page;
        }
        var form = Page("Terrain");
        var liquidForm = Page("Liquids");
        var forestForm = Page("Forests");
        var rockForm = Page("Rocks");
        var sceneryForm = Page("Scenery");
        var habitatForm = Page("Habitat");

        VBoxContainer Section(VBoxContainer parent, string title, bool expanded = false)
        {
            var panel = ProceduralPanel(parent, new Color("0b1d2c"), ProceduralAccent.Darkened(.52f), 6, 8);
            var header = new Button { Text = (expanded ? "▾  " : "▸  ") + title.ToUpperInvariant(),
                Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None };
            header.AddThemeFontSizeOverride("font_size", 14);
            header.AddThemeColorOverride("font_color", ProceduralAccent);
            header.AddThemeStyleboxOverride("normal", ProceduralBox(new Color("12354c"), ProceduralAccent.Darkened(.56f), 5, 5));
            panel.AddChild(header);
            SciFiUI.StyleButton(header, SciFiButtonStyle.Compact, config: cosmetics);
            header.AddThemeColorOverride("font_color", ProceduralAccent);
            var fields = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Visible = expanded };
            fields.AddThemeConstantOverride("separation", 4);
            panel.AddChild(fields);
            header.Pressed += () =>
            {
                fields.Visible = !fields.Visible;
                header.Text = (fields.Visible ? "▾  " : "▸  ") + title.ToUpperInvariant();
            };
            return fields;
        }

        HBoxContainer Field(VBoxContainer parent, string text, string tooltip = "")
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            parent.AddChild(row);
            var label = Heading(row, text, 13);
            label.CustomMinimumSize = new Vector2(126, 0);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            label.TooltipText = tooltip;
            return row;
        }

        SpinBox CompactNumber(VBoxContainer parent, string text, double value, double min, double max, double step = 1, string tooltip = "")
        {
            var row = Field(parent, text, tooltip);
            var number = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = value,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, TooltipText = tooltip };
            row.AddChild(number);
            return number;
        }

        var climateFields = Section(form, "Climate & environment", expanded: true);
        var climateRow = Field(climateFields, "Climate");
        var climate = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        foreach (var definition in ClimateCatalog.All)
        {
            climate.AddItem(definition.Name);
        }
        ClimateDefinition SelectedClimate() => ClimateCatalog.All[climate.Selected];
        climateRow.AddChild(climate);
        var terrainRow = Field(climateFields, "Base terrain");
        var baseTerrain = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        terrainRow.AddChild(baseTerrain);
        var snowFields = new VBoxContainer();
        climateFields.AddChild(snowFields);
        var snow = Percentage(snowFields, "Snow coverage", "", "Approximate ground snow mask strength.", initial: 85);
        // Reuse the existing collapsible Terrain tab, with independent controls for both overlays.
        var compositionFields = Section(form, "Terrain composition");
        (OptionButton Asset, HSlider Coverage, HSlider Size, HSlider Blend, HSlider Opacity, HSlider Variation) Layer(
            string title, int coverage, int patchSize)
        {
            var fields = Section(compositionFields, title, expanded: true);
            var asset = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            Field(fields, "Terrain").AddChild(asset);
            return (asset,
                Percentage(fields, "Coverage", "%", "Approximate region coverage before opacity and upper-layer overlap.", initial: coverage),
                Percentage(fields, "Patch size", "%", "Higher values produce larger irregular regions relative to the map.", initial: patchSize),
                Percentage(fields, "Edge blending", "%", "Softens irregular region boundaries.", initial: 65),
                Percentage(fields, "Opacity", "%", "Layer appearance strength. The ground stays opaque.", initial: 100),
                Percentage(fields, "Opacity variation", "%", "Natural region-to-region opacity variation.", initial: 35));
        }
        var firstLayer = Layer("Layer 1", 35, 60);
        var secondLayer = Layer("Layer 2", 15, 35);
        var compositionControls = new[] { firstLayer, secondLayer };
        string SelectedLayer(OptionButton picker) => picker.Selected > 0
            ? picker.GetItemMetadata(picker.Selected).AsString() : "";
        void PopulateLayers()
        {
            var definition = TerrainCatalog.ForStyle((CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId());
            for (int i = 0; i < compositionControls.Length; i++)
            {
                var layer = compositionControls[i];
                string previous = SelectedLayer(layer.Asset);
                layer.Asset.Clear();
                layer.Asset.AddItem("Disabled");
                var slot = i == 0 ? TerrainLayerSlots.Layer1 : TerrainLayerSlots.Layer2;
                foreach (var entry in TerrainCatalog.Eligible(SelectedClimate().Tags, slot)
                    .Where(entry => definition.CanBlend(entry, slot, SelectedClimate().Tags)))
                {
                    layer.Asset.AddItem(entry.Name);
                    int index = layer.Asset.ItemCount - 1;
                    layer.Asset.SetItemMetadata(index, entry.Id);
                    layer.Asset.GetPopup().SetItemTooltip(index, entry.Description);
                }
                int selected = 0;
                for (int j = 1; j < layer.Asset.ItemCount; j++)
                    if (layer.Asset.GetItemMetadata(j).AsString() == previous) { selected = j; break; }
                layer.Asset.Select(selected);
                layer.Asset.Disabled = layer.Asset.ItemCount <= 1;
                RefreshLayerControls(layer);
            }
        }
        void RefreshLayerControls((OptionButton Asset, HSlider Coverage, HSlider Size, HSlider Blend, HSlider Opacity, HSlider Variation) layer)
        {
            bool enabled = layer.Asset.Selected > 0;
            foreach (var slider in new[] { layer.Coverage, layer.Size, layer.Blend, layer.Opacity, layer.Variation })
                slider.Editable = enabled;
        }
        TerrainLayerSettings ReadLayer((OptionButton Asset, HSlider Coverage, HSlider Size, HSlider Blend, HSlider Opacity, HSlider Variation) layer) =>
            TerrainLayerSettings.Create(SelectedLayer(layer.Asset), new Vector4((float)layer.Coverage.Value / 100f,
                (float)layer.Size.Value / 100f, (float)layer.Blend.Value / 100f, (float)layer.Opacity.Value / 100f),
                (float)layer.Variation.Value / 100f);

        void PopulateTerrain(CommandSandbox.BaseTerrainStyle preferred)
        {
            var definition = SelectedClimate();
            climate.TooltipText = definition.Description;
            var style = definition.SupportsTerrain(preferred) ? preferred : definition.DefaultTerrain;
            TerrainCatalog.PopulateBaseOptions(baseTerrain, definition.TerrainStyles, style);
            snowFields.Visible = definition.Snow;
            PopulateLayers();
        }
        var initialStyle = (CommandSandbox.BaseTerrainStyle)newLevelTerrain.GetSelectedId();
        var initialClimate = ClimateCatalog.Resolve(null, initialStyle);
        climate.Select(Enumerable.Range(0, ClimateCatalog.All.Count)
            .First(index => ClimateCatalog.All[index].Id == initialClimate.Id));
        PopulateTerrain(initialStyle);
        var general = Section(form, "Map & terrain", expanded: true);
        var layoutRow = Field(general, "Layout");
        var preset = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        preset.AddItem("Open Plains", (int)ProceduralBattlefield.Layout.OpenPlains);
        preset.AddItem("River Divide", (int)ProceduralBattlefield.Layout.RiverDivide);
        preset.AddItem("Mountain Pass", (int)ProceduralBattlefield.Layout.MountainPass);
        preset.AddItem("Cliffs", (int)ProceduralBattlefield.Layout.Cliffs);
        layoutRow.AddChild(preset);
        var seedRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        masterRow.AddChild(seedRow);
        Heading(seedRow, "Seed", 13).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var seed = new SpinBox { MinValue = int.MinValue, MaxValue = int.MaxValue, Step = 1, Value = 1,
            CustomMinimumSize = new Vector2(155, 0) };
        seedRow.AddChild(seed);
        var randomize = Button(seedRow, "↻", () => seed.Value = Random.Shared.Next());
        randomize.CustomMinimumSize = new Vector2(30, 0);
        randomize.TooltipText = "Randomize seed";
        SciFiUI.StyleButton(randomize, SciFiButtonStyle.Compact, config: cosmetics);
        var sizeRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        masterRow.AddChild(sizeRow);
        Heading(sizeRow, "Map size", 13).SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var size = new SpinBox { MinValue = ProceduralBattlefield.MinSize, MaxValue = ProceduralBattlefield.MaxSize,
            Step = 4, Value = 256, CustomMinimumSize = new Vector2(105, 0),
            TooltipText = "Width and depth share the same value; maps are square." };
        sizeRow.AddChild(size);
        var trueRandom = new Button { Text = "TRUE RANDOM",
            TooltipText = "Randomize seed and all generation sliders and numeric settings across tabs, keeping map size, climate and layout choices. Refreshes the preview." };
        masterRow.AddChild(trueRandom);
        SciFiUI.StyleButton(trueRandom, SciFiButtonStyle.Primary, config: cosmetics);
        const string elevationHint = "Vertical strength of hills and valleys (0–24). Descriptions are approximate; shape, flatness, ruggedness, map size and seed affect actual terrain.";
        var elevationRow = Field(general, "Elevation", elevationHint);
        var relief = new SpinBox { MinValue = 0, MaxValue = 24, Step = 1, Value = 0,
            CustomMinimumSize = new Vector2(76, 0), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            TooltipText = elevationHint };
        elevationRow.AddChild(relief);
        string[] elevationDescriptions =
        {
            "Completely flat", "Barely noticeable", "Very subtle", "Subtle undulations",
            "Gentle undulations", "Low rolling terrain", "Small hills", "Gentle hills",
            "Rolling hills", "Moderate hills", "Defined hills", "Pronounced hills",
            "Strong elevation", "High hills", "Large hills", "Steep hill terrain",
            "Rugged terrain", "High ridges", "Mountainous terrain", "Strong mountain relief",
            "Very high relief", "Extreme relief", "Dramatic mountains", "Severe relief", "Maximum relief"
        };
        var elevationDescription = Heading(elevationRow, elevationDescriptions[0], 12);
        elevationDescription.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        elevationDescription.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        elevationDescription.ClipText = true;
        elevationDescription.AddThemeColorOverride("font_color", UIMasterConfig.Current.MutedText);
        void RefreshElevationDescription(double value)
        {
            elevationDescription.Text = elevationDescriptions[Math.Clamp((int)value, 0, elevationDescriptions.Length - 1)];
            elevationDescription.TooltipText = elevationDescription.Text + ". " + elevationHint;
        }
        RefreshElevationDescription(relief.Value);
        relief.ValueChanged += RefreshElevationDescription;
        var shapeRow = Field(general, "Elevation shape", "Gentle rolling uses broad, irregular contours and softer flat-area transitions.");
        var heightShape = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        heightShape.AddItem("Hills and ridges", (int)ProceduralBattlefield.ElevationShape.HillsAndRidges);
        heightShape.AddItem("Gentle rolling", (int)ProceduralBattlefield.ElevationShape.GentleRolling);
        shapeRow.AddChild(heightShape);
        SciFiUI.StyleButton(heightShape, SciFiButtonStyle.Compact, config: cosmetics);
        var worldScaleTerrain = new CheckBox
        {
            Text = "World-scale terrain",
            TooltipText = "Uses the hill widths of a 1024 map. Smaller maps show a smaller section of the landscape. Layout and flatness still fit the selected map."
        };
        general.AddChild(worldScaleTerrain);
        SciFiUI.StyleButton(worldScaleTerrain, SciFiButtonStyle.Compact, config: cosmetics);
        var elevationSpread = Percentage(general, "Elevation spread", "",
            "Widens hills, valleys and flatness regions without boosting relief. 100% samples features at 4.5× their original width.");
        var terrainSmoothness = Percentage(general, "Terrain smoothness", "",
            "Rounds broad crests and valleys, reduces fine elevation detail and softens the edges of flat regions.");
        var elevatedPlateaus = Percentage(general, "Elevated plateaus", "",
            "Widens flat shelves and hilltops at different heights. Higher settings concentrate the height change between shelves.", initial: 0);
        var ruggedness = Percentage(general, "Terrain ruggedness", "",
            "Sharpens ridges and hill faces within the existing elevation range. 0% keeps the original terrain shape.", initial: 30);
        var flatCoverage = Percentage(general, "Flatness coverage", " of map",
            "Reserves broad flat areas before generating hills. Includes mandatory flat fortress and river landings. 100% flattens the base terrain, not separate cliffs.", initial: 65);
        var naturalCliffOptions = Section(form, "Natural cliffs", expanded: true);
        var naturalCliffs = new CheckBox { Text = "Natural cliffs and unit slope limits", ButtonPressed = true,
            TooltipText = "Analyze final slopes and opt the generated map into unit slope limits when enabled in simulation settings." };
        naturalCliffOptions.AddChild(naturalCliffs);
        SciFiUI.StyleButton(naturalCliffs, SciFiButtonStyle.Compact, config: cosmetics);
        var slopeProfile = new OptionButton();
        slopeProfile.AddItem("Custom preview angle");
        var slopeUnits = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres").ReadRoster().Ground;
        foreach (var unit in slopeUnits)
            slopeProfile.AddItem(string.IsNullOrEmpty(unit.DisplayName) ? unit.Id : unit.DisplayName);
        slopeProfile.Select(0);
        naturalCliffOptions.AddChild(slopeProfile);
        SciFiUI.StyleButton(slopeProfile, SciFiButtonStyle.Compact, config: cosmetics);
        const string slopeHint = "Preview threshold in degrees. Steeper triangles are highlighted after elevation and flatness shaping. This setting does not change heights or unit movement.";
        var slopeRow = Field(naturalCliffOptions, "Preview angle", slopeHint);
        var maximumSlope = new HSlider { MinValue = 15, MaxValue = 75, Step = 5, Value = 40,
            CustomMinimumSize = new Vector2(42, 24), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Scrollable = false, TooltipText = slopeHint };
        slopeRow.AddChild(maximumSlope);
        SciFiUI.StyleSlider(maximumSlope, config: cosmetics);
        var slopeValue = Heading(slopeRow, "40°", 13);
        slopeValue.CustomMinimumSize = new Vector2(44, 0);
        slopeValue.HorizontalAlignment = HorizontalAlignment.Center;
        slopeValue.TooltipText = slopeHint;
        maximumSlope.ValueChanged += _ => slopeValue.Text = $"{PreviewSlope():0.#}°";
        bool globalSlopeMovement = GD.Load<SimulationSettings>(SimulationSettings.DefaultPath)?.EnableNaturalSlopeMovement == true;
        var slopeNote = Heading(naturalCliffOptions, globalSlopeMovement
            ? "Movement uses each unit's slope limit on opted-in maps."
            : "Preview only while slope movement is off in simulation settings.", 12);
        slopeNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        slopeNote.AddThemeColorOverride("font_color", UIMasterConfig.Current.MutedText);
        var liquidOptions = Section(liquidForm, "Liquid settings", expanded: true);
        var liquidCoverage = Percentage(liquidOptions, "Liquid coverage", " of map",
            "Target additional liquid area, independent of the River Divide preset. Zero disables additional bodies.", maximum: 25);
        var liquidSize = Percentage(liquidOptions, "Liquid body size", "",
            "Low values create smaller pools; high values create larger bodies at the same coverage target.", initial: 40);
        var liquidShape = Percentage(liquidOptions, "Liquid elongation", "",
            "0% rounded ponds; 50% elongated pools; 100% long, narrow river-like bodies.");
        var lakeIrregularity = Percentage(liquidOptions, "Body irregularity", "",
            "Adds asymmetric shores and coves to extra lakes and channels. Zero preserves the original outline.", initial: 25);
        var lakeBranching = Percentage(liquidOptions, "Branching", "",
            "Extends connected tapered fingers of water from the main body.", initial: 15);
        var shapeHint = Heading(liquidOptions, "Rounded ponds  ←  shape  →  narrow rivers", 11);
        shapeHint.AddThemeColorOverride("font_color", UIMasterConfig.Current.MutedText);
        var shoreOptions = Section(liquidForm, "Shoreline appearance", expanded: true);
        var bankStyle = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Natural sandy banks have no retaining walls. Water gameplay stays unchanged." };
        bankStyle.AddItem("Industrial walls", (int)WorldPaintData.WaterBankStyle.Industrial);
        bankStyle.AddItem("Natural sandy", (int)WorldPaintData.WaterBankStyle.NaturalSandy);
        bankStyle.Select(1);
        Field(shoreOptions, "Bank style").AddChild(bankStyle);
        var shoreWidth = Percentage(shoreOptions, "Shoreline width", "",
            "Width of sand outside the water: 0 to 6 world units.", initial: 50);
        var shoreBlend = Percentage(shoreOptions, "Shoreline blending", "",
            "Higher values fade the sand more gradually into the surrounding terrain.", initial: 65);
        void RefreshShoreControls()
        {
            bool natural = bankStyle.GetSelectedId() == (int)WorldPaintData.WaterBankStyle.NaturalSandy;
            shoreWidth.Editable = shoreBlend.Editable = natural;
        }
        RefreshShoreControls();
        var forestOptions = Section(forestForm, "Forest settings", expanded: true);
        var treeRow = Field(forestOptions, "Forest pattern");
        var trees = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        trees.AddItem("Scattered Groves", (int)ProceduralBattlefield.ForestPattern.Groves);
        trees.AddItem("Large Forest", (int)ProceduralBattlefield.ForestPattern.LargeForest);
        trees.AddItem("Mixed Woodland", (int)ProceduralBattlefield.ForestPattern.MixedWoodland);
        trees.AddItem("Twin Woodlands", (int)ProceduralBattlefield.ForestPattern.TwinWoodlands);
        trees.AddItem("Forest Belt", (int)ProceduralBattlefield.ForestPattern.ForestBelt);
        trees.AddItem("Peripheral Woodland", (int)ProceduralBattlefield.ForestPattern.PeripheralWoodland);
        var forestPatternTips = new[]
        {
            "Original scattered woodland patches.",
            "Original sweeping large woodland.",
            "One dominant woodland with several smaller separate groves.",
            "Two broad woodland regions with an open corridor between them.",
            "A winding band of woodland crossing the map.",
            "Woodland concentrated near map edges with an open middle."
        };
        for (int i = 0; i < forestPatternTips.Length; i++)
            trees.GetPopup().SetItemTooltip(i, forestPatternTips[i]);
        treeRow.AddChild(trees);
        HSlider Percentage(VBoxContainer parent, string title, string suffix, string tooltip, int maximum = 100, int initial = 0, double step = 1, int minimum = 0)
        {
            string hint = suffix.Length == 0 ? tooltip : $"Percentage{suffix}. {tooltip}";
            var row = Field(parent, title, hint);
            var slider = new HSlider { MinValue = minimum, MaxValue = maximum, Step = step, Value = initial,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Scrollable = false, TooltipText = hint };
            slider.CustomMinimumSize = new Vector2(42, 24);
            row.AddChild(slider);
            SciFiUI.StyleSlider(slider, config: cosmetics);
            var valueBox = new PanelContainer { CustomMinimumSize = new Vector2(44, 0), TooltipText = hint };
            valueBox.AddThemeStyleboxOverride("panel", ProceduralBox(new Color("081522"), ProceduralAccent.Darkened(.65f), 3, 3));
            row.AddChild(valueBox);
            var valueText = Heading(valueBox, $"{initial}%", 13);
            valueText.HorizontalAlignment = HorizontalAlignment.Center;
            slider.ValueChanged += value => valueText.Text = step < 1 ? $"{value:0.0}%" : $"{(int)value}%";
            return slider;
        }
        var forest = Percentage(forestOptions, "Forest coverage", " of map",
            "Target total woodland coverage, including any dense forest.");
        var forestBudgetNote = Heading(forestOptions, "", 12);
        forestBudgetNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        void RefreshForestBudget()
        {
            double cellsAcross = size.Value / WorldPaint.CellSize;
            int budget = ForestBatchSettings.ForestCellLimit;
            double maximum = Math.Min(1, budget / (cellsAcross * cellsAcross));
            forestBudgetNote.Text = $"{forest.Value:0}% requested · {maximum:P2} maximum from the {budget:N0}-cell budget";
        }
        forest.ValueChanged += _ => RefreshForestBudget();
        size.ValueChanged += _ => RefreshForestBudget();
        RefreshForestBudget();
        var scatterOptions = Section(forestForm, "Scattered Trees", expanded: true);
        var scatteredTrees = Percentage(scatterOptions, "Scattered tree amount", "",
            "Decorative trees with no forest floor or combat penalties. Heavy units can crush them. Zero disables.");
        var scatterDetails = new VBoxContainer();
        scatterOptions.AddChild(scatterDetails);
        var scatterDependency = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scatterDependency.AddItem("Yes");
        scatterDependency.AddItem("No");
        scatterDependency.Select(0);
        Field(scatterDetails, "Depend on forest coverage",
            "Yes uses woodland edges and nearby species. No places trees on open terrain, even with no forest.").AddChild(scatterDependency);
        var scatterSpeciesRow = Field(scatterDetails, "Tree species", "Independent scatter can use any living tree species.");
        var scatterSpecies = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scatterSpeciesRow.AddChild(scatterSpecies);
        foreach (var tree in ScatteredTreeDistribution.Species)
        {
            scatterSpecies.AddItem(tree.Name);
            scatterSpecies.SetItemMetadata(scatterSpecies.ItemCount - 1, tree.Id);
        }
        scatterSpecies.Select(0);
        var scatterClusters = Percentage(scatterDetails, "Cluster size", "",
            "Zero spreads individual trees out. Higher values group the same population into small groves. Forest-dependent 25% preserves the original edge pattern.",
            initial: (int)(ScatteredTreeDistribution.LegacyClustering * 100f));
        void RefreshScatterControls()
        {
            scatterDetails.Visible = scatteredTrees.Value > 0;
            scatterSpeciesRow.Visible = scatterDependency.Selected == 1;
        }
        RefreshScatterControls();
        scatteredTrees.ValueChanged += _ => RefreshScatterControls();
        var clearingFrequency = Percentage(forestOptions, "Clearing frequency", "",
            "Open meadows inside sufficiently large connected woodlands (150+ cells). Zero disables.");
        var clearingSize = Percentage(forestOptions, "Clearing size", "",
            "Preferred opening size, reduced if a woodland cannot safely contain it.", initial: 40);
        var clearingIrregularity = Percentage(forestOptions, "Clearing irregularity", "",
            "Rounded openings versus naturally uneven outlines.", initial: 60);
        var denseForest = Percentage(forestOptions, "Dense forest", " of forest",
            "Convert this share of existing woodland into dense forest without increasing total forest coverage.");
        var coreShape = Percentage(forestOptions, "Core shape following", "",
            "0% favours compact pockets; 100% follows the deepest parts of each forest, including long narrow interiors.", initial: 85);
        var coreIrregularity = Percentage(forestOptions, "Core irregularity", "",
            "Adds seeded variation to dense woodland boundaries. Zero keeps the ranking smooth.", initial: 25);
        var coreDistribution = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Allocate dense forest to the largest woodland first, proportionally by area, or seed every sufficiently large woodland." };
        coreDistribution.AddItem("Largest woodland first", (int)ProceduralBattlefield.DenseCoreDistribution.LargestFirst);
        coreDistribution.AddItem("Proportional", (int)ProceduralBattlefield.DenseCoreDistribution.Proportional);
        coreDistribution.AddItem("Every woodland", (int)ProceduralBattlefield.DenseCoreDistribution.EveryWoodland);
        coreDistribution.Select(1);
        Field(forestOptions, "Core distribution").AddChild(coreDistribution);
        void RefreshCoreControls()
        {
            bool active = denseForest.Value > 0;
            coreShape.Editable = coreIrregularity.Editable = active;
            coreDistribution.Disabled = !active;
        }
        denseForest.ValueChanged += _ => RefreshCoreControls();
        RefreshCoreControls();
        var deadTrees = Percentage(forestOptions, "Dead trees", " of trees", "Seeded proportion of bare trees.", initial: 0);
        var speciesRow = Field(forestOptions, "Forest species");
        var species = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        speciesRow.AddChild(species);
        string SelectedSpeciesId() => species.Selected > 0 ? species.GetItemMetadata(species.Selected).AsString() : null;
        SceneryDefinition SelectedForest() => ClimateCatalog.ResolveForest(SelectedClimate(), SelectedSpeciesId());
        void PopulateSpecies()
        {
            string previous = SelectedSpeciesId();
            var definition = SelectedClimate();
            species.Clear();
            species.AddItem("Climate default");
            int selected = 0;
            foreach (var tree in ClimateCatalog.Eligible(definition, SceneryCategory.Trees))
            {
                species.AddItem(tree.Name);
                int index = species.ItemCount - 1;
                species.SetItemMetadata(index, tree.Id);
                if (tree.Id == previous) selected = index;
            }
            species.Select(selected);
        }
        var distributionRow = Field(forestOptions, "Species distribution");
        var distribution = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        distribution.AddItem("Single species");
        distribution.AddItem("Regional woodlands");
        distribution.Select(0);
        distributionRow.AddChild(distribution);
        bool Regional() => distribution.Selected == 1;

        var regionFields = new VBoxContainer();
        forestOptions.AddChild(regionFields);
        var poolFields = new VBoxContainer();
        regionFields.AddChild(poolFields);
        var excludedSpecies = new HashSet<string>(StringComparer.Ordinal);
        var eligibleSpecies = Array.Empty<SceneryDefinition>();
        var diversity = Percentage(regionFields, "Species diversity", "", "Limits how many enabled species can form regions.", initial: 100);
        var regionSize = Percentage(regionFields, "Region size", "", "Sets the spacing of regions inside large woodlands.", initial: 60);
        var blending = Percentage(regionFields, "Species blending", "", "Mixes neighboring species along region edges.", initial: 10);
        SceneryDefinition[] SelectedPool() => eligibleSpecies.Where(tree => !excludedSpecies.Contains(tree.Id)).ToArray();

        void PopulateSpeciesPool()
        {
            eligibleSpecies = WoodlandRegions.EligiblePool(SelectedClimate(), null);
            excludedSpecies.IntersectWith(eligibleSpecies.Select(tree => tree.Id));
            foreach (Node child in poolFields.GetChildren())
            {
                poolFields.RemoveChild(child);
                child.QueueFree();
            }
            foreach (var tree in eligibleSpecies)
            {
                var choice = new CheckBox { Text = tree.Name, ButtonPressed = !excludedSpecies.Contains(tree.Id) };
                poolFields.AddChild(choice);
                SciFiUI.StyleButton(choice, SciFiButtonStyle.Compact);
                choice.Toggled += enabled =>
                {
                    if (enabled) excludedSpecies.Remove(tree.Id);
                    else excludedSpecies.Add(tree.Id);
                    RefreshAppearanceControls();
                    Invalidate();
                };
            }
        }
        var forestSnow = new VBoxContainer();
        forestOptions.AddChild(forestSnow);
        var snowTrees = Percentage(forestSnow, "Snow-covered trees", " of trees", "Snow on live and dead trees.", initial: 100);
        var autumnFields = new VBoxContainer { Visible = false };
        forestOptions.AddChild(autumnFields);
        var autumnCoverage = Percentage(autumnFields, "Autumn coverage", " of living trees", "Share of living trees using seasonal colours.", initial: 50);
        var autumnProgression = Percentage(autumnFields, "Autumn progression", "", "Position in the selected tree species’ seasonal palette.", initial: 50);
        var autumnVariation = Percentage(autumnFields, "Colour variation", "", "Spread around the selected autumn progression.", initial: 65);
        var autumnSwatches = new HBoxContainer();
        autumnSwatches.AddThemeConstantOverride("separation", 0);
        autumnFields.AddChild(autumnSwatches);
        var swatches = new ColorRect[48];
        for (int i = 0; i < swatches.Length; i++)
        {
            swatches[i] = new ColorRect { CustomMinimumSize = new Vector2(1, 9),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
            autumnSwatches.AddChild(swatches[i]);
        }
        SeasonalFoliage Foliage() => new((float)autumnCoverage.Value / 100f, (float)autumnProgression.Value / 100f,
            (float)autumnVariation.Value / 100f);
        void RefreshSwatches()
        {
            if (!autumnFields.Visible) return;
            var foliage = Foliage();
            var palette = Regional()
                ? SelectedPool().FirstOrDefault(tree => tree.SeasonalFoliage)?.Palette : SelectedForest().Palette;
            if (palette == null) return;
            var colors = Enumerable.Range(0, swatches.Length)
                .Select(i => palette.Sample((uint)i, 0, foliage)).OrderByDescending(color => color.H).ToArray();
            for (int i = 0; i < swatches.Length; i++) swatches[i].Color = colors[i];
        }
        void RefreshAppearanceControls()
        {
            var definition = SelectedClimate();
            var tree = SelectedForest();
            bool regional = Regional();
            speciesRow.Visible = !regional;
            regionFields.Visible = regional;
            var activeSpecies = regional ? SelectedPool() : new[] { tree };
            forestSnow.Visible = definition.Snow && (activeSpecies.Any(ClimateCatalog.SupportsSnowyTrees) || deadTrees.Value > 0);
            autumnFields.Visible = activeSpecies.Any(item => ClimateCatalog.ShowsSeasonalFoliage(definition, item));
            species.TooltipText = species.Selected == 0
                ? $"Climate default: {ClimateCatalog.DefaultForest(definition).Name}" : tree.Description;
            RefreshSwatches();
        }
        foreach (var slider in new[] { autumnCoverage, autumnProgression, autumnVariation })
            slider.ValueChanged += _ => RefreshSwatches();
        var rockOptions = Section(rockForm, "Rock settings", expanded: true);
        var rockType = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        Field(rockOptions, "Rock appearance").AddChild(rockType);
        var rockSnowFields = new VBoxContainer();
        rockOptions.AddChild(rockSnowFields);
        var rockSnow = Percentage(rockSnowFields, "Rock snow coverage", "", "Snow accumulation on exposed rock tops; zero keeps bare stone.", initial: 85);
        void PopulateRockTypes()
        {
            string previous = rockType.Selected >= 0 ? (string)rockType.GetItemMetadata(rockType.Selected) : "";
            rockType.Clear();
            rockType.AddItem("Original Rock Outcrop");
            rockType.SetItemMetadata(0, "");
            int selectedRock = 0;
            foreach (var rock in ClimateCatalog.Eligible(SelectedClimate(), SceneryCategory.Rocks))
            {
                if (rock.Rock == null || rock.Id == SceneryCatalog.RockOutcrop) continue;
                int index = rockType.ItemCount;
                rockType.AddItem(rock.Name);
                rockType.SetItemMetadata(index, rock.Id);
                if (rock.Id == previous) selectedRock = index;
            }
            if (rockType.ItemCount > 1)
            {
                int index = rockType.ItemCount;
                rockType.AddItem("Mixed formations");
                rockType.SetItemMetadata(index, "*");
                if (previous == "*") selectedRock = index;
            }
            rockType.Select(selectedRock);
            rockSnowFields.Visible = SelectedClimate().Snow && SceneryLodSettings.Current.EnableRockSnow;
        }
        PopulateRockTypes();
        var rockPattern = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rockPattern.AddItem("Natural Pockets", (int)RockPocketDistribution.Pattern.NaturalPockets);
        rockPattern.AddItem("Clustered Pockets", (int)RockPocketDistribution.Pattern.ClusteredPockets);
        rockPattern.AddItem("Mixed Pockets", (int)RockPocketDistribution.Pattern.MixedPockets);
        rockPattern.AddItem("Rocky Trails", (int)RockPocketDistribution.Pattern.RockyTrails);
        rockPattern.AddItem("Peripheral Pockets", (int)RockPocketDistribution.Pattern.PeripheralPockets);
        Field(rockOptions, "Rock distribution").AddChild(rockPattern);
        var rock = Percentage(rockOptions, "Outcrop density", "",
            "Number of connected obstacle pockets, not percentage of land.", initial: 20);
        var rockSize = Percentage(rockOptions, "Pocket size", "",
            "Typical formation footprint; capped even on large maps.", initial: 30);
        var rockVariation = Percentage(rockOptions, "Size variation", "",
            "Mix smaller and larger pockets.", initial: 50);
        var rockSeparation = Percentage(rockOptions, "Pocket separation", "",
            "Minimum open space between main rock pockets.", initial: 65);
        var rockRidge = Percentage(rockOptions, "Ridge tendency", "",
            "Stretch pockets into narrow ridges without joining formations.", initial: 20);
        var rockIrregularity = Percentage(rockOptions, "Irregularity", "",
            "Coherent variation of pocket outlines.", initial: 40);
        var rockFringe = Percentage(rockOptions, "Outcrop fringe", "",
            "Detached satellite groups and smaller outer rocks, with open gaps.");
        var fringeSpread = Percentage(rockOptions, "Fringe spread", "",
            "How far detached rocks extend from actual outcrop edges.", initial: 50);
        var rockNoise = Percentage(rockOptions, "Isolated rocks", "",
            "Rare independent groups of one to three obstacle cells; capped density, not literal coverage.",
            maximum: 5, step: .1);
        var habitatOptions = Section(habitatForm, "Habitat-aware placement", expanded: true);
        var habitatEnabled = new CheckBox { Text = "Habitat-aware placement", ButtonPressed = false,
            TooltipText = "Favour natural habitats for decorative props. Off preserves the original scatter." };
        habitatOptions.AddChild(habitatEnabled);
        var habitatInfluence = Percentage(habitatOptions, "Habitat influence", "",
            "Zero preserves the original scatter. Higher values favour each asset's preferred habitat.", initial: 80);
        habitatInfluence.Editable = false;
        var habitatWidths = Section(habitatForm, "Habitat distances", expanded: true);
        var habitatDefaults = new HabitatAnalysisSettings();
        var woodlandWidth = HabitatWidth("Woodland edge", habitatDefaults.WoodlandEdgeWidth,
            "Distance inside or outside the forest boundary, measured between paint cell centres.");
        var waterWidth = HabitatWidth("Water edge", habitatDefaults.WaterEdgeWidth,
            "Distance from a water cell on land. Does not permit placement in water.");
        var rockWidth = HabitatWidth("Rock proximity", habitatDefaults.RockProximity,
            "Distance from a large rock cell on land. Does not permit placement on rocks.");

        HSlider HabitatWidth(string name, float initial, string tooltip)
        {
            var row = Field(habitatWidths, name, tooltip);
            var slider = new HSlider { MinValue = 0, MaxValue = HabitatAnalysisSettings.MaxProximityWidth,
                Step = 1, Value = initial, Scrollable = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = tooltip };
            row.AddChild(slider);
            SciFiUI.StyleSlider(slider, config: cosmetics);
            var value = Heading(row, $"{initial:0} u", 13);
            value.CustomMinimumSize = new Vector2(44, 0);
            value.HorizontalAlignment = HorizontalAlignment.Center;
            slider.ValueChanged += number => value.Text = $"{number:0} u";
            return slider;
        }
        var resetHabitatWidths = new Button { Text = "Reset habitat distances" };
        habitatWidths.AddChild(resetHabitatWidths);
        SciFiUI.StyleButton(resetHabitatWidths, SciFiButtonStyle.Compact, config: cosmetics);

        var fieldControls = SceneryCatalog.All.Where(item => item.Field?.Visual?.ClusterProvider != null &&
            item.Field.Generation != null).Select(item =>
        {
            var section = Section(sceneryForm, item.Name, expanded: true);
            var amount = Percentage(section, "Amount", "", "Zero disables this field. Higher values request more separate patches within its sparse coverage ceiling.");
            var patchSize = Percentage(section, "Patch size", "", "Changes patch dimensions; 50% uses the asset's authored sizes.", initial: 50);
            var edge = Percentage(section, "Edge irregularity", "", "Higher values produce more rounded, uneven field outlines.", initial: Mathf.RoundToInt(item.Field.Generation.EdgeIrregularity * 100f));
            var growth = item.Field.Visual.Growth;
            HSlider density = null, falloff = null, variation = null, height = null;
            if (growth?.SupportsDensity == true)
            {
                density = GrowthSlider("Plant density", "Changes plant count within each occupied cell. The lowest setting is sparse.",
                    growth.MinimumDensity, growth.MaximumDensity, growth.Defaults.X);
                if (growth.SupportsEdgeFalloff)
                    falloff = GrowthSlider("Edge falloff", "Thins plants over the outer two cells of a patch.", 0f, 1f, 0f);
                if (growth.SupportsVariation)
                    variation = GrowthSlider("Density variation", "Adds broad areas of thicker and thinner plants within each patch.", 0f, 1f, 0f);
            }
            if (growth?.SupportsHeight == true)
                height = GrowthSlider("Plant height", "Scales plants vertically within the field.",
                    growth.MinimumHeight, growth.MaximumHeight, growth.Defaults.Y);
            var appearanceSliders = new[] { density, height, falloff, variation }.Where(slider => slider != null).ToArray();
            var sliders = new[] { amount, patchSize, edge }.Concat(appearanceSliders).ToArray();
            var availability = Heading(section, "", 12);
            availability.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            availability.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            return (Asset: item, Amount: amount, Size: patchSize, Edge: edge, Availability: availability,
                AppearanceSliders: appearanceSliders, Sliders: sliders, ReadAppearance: (Func<Vector4>)ReadAppearance);

            Vector4 ReadAppearance()
            {
                var defaults = growth?.Defaults ?? new Vector4(0f, 1f, 0f, 0f);
                return new Vector4(Read(density, defaults.X), Read(height, defaults.Y),
                    Read(falloff, defaults.Z), Read(variation, defaults.W));

                static float Read(HSlider slider, float fallback) => slider == null ? fallback : (float)slider.Value / 100f;
            }

            HSlider GrowthSlider(string title, string tooltip, float minValue, float maxValue, float initialValue) =>
                Percentage(section, title, "", tooltip, maximum: Mathf.RoundToInt(maxValue * 100f),
                    initial: Mathf.RoundToInt(initialValue * 100f), minimum: Mathf.RoundToInt(minValue * 100f));
        }).ToArray();
        var vegetation = AddScatterControls("Ground vegetation", DecorativeLayer.GroundVegetation);
        var shrubs = AddScatterControls("Shrubs", DecorativeLayer.Shrubs);
        var stones = AddScatterControls("Small stones", DecorativeLayer.SmallStones);
        var fallenWood = AddScatterControls("Fallen wood", DecorativeLayer.FallenWood);
        var scatterControls = new[] { vegetation, shrubs, stones, fallenWood };
        (HSlider Coverage, HSlider Clustering, OptionButton Asset, DecorativeLayer Layer, string Name)
            AddScatterControls(string name, DecorativeLayer layer)
        {
            var fields = Section(sceneryForm, name, expanded: true);
            var coverage = Percentage(fields, "Amount", "",
                "Controls prop density for this layer. Low values are sparse, and zero turns the layer off. See Map Intelligence for prop counts.");
            var clustering = Percentage(fields, "Clustering", "", "Higher values group props into patches.", initial: 55);
            var asset = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            Field(fields, "Asset").AddChild(asset);
            return (coverage, clustering, asset, layer, name);
        }

        string AssetId(OptionButton asset) => asset.Selected > 0 ? asset.GetItemMetadata(asset.Selected).AsString() : null;
        void PopulatePlants()
        {
            foreach (var layer in scatterControls)
            {
                var asset = layer.Asset;
                string previous = AssetId(asset);
                asset.Clear();
                asset.AddItem("Automatic");
                int selection = 0;
                foreach (var item in ClimateCatalog.Eligible(SelectedClimate(), SceneryCatalog.CategoryFor(layer.Layer)))
                {
                    asset.AddItem(item.Name);
                    int index = asset.ItemCount - 1;
                    asset.SetItemMetadata(index, item.Id);
                    if (item.Id == previous) selection = index;
                }
                asset.Select(selection);
            }
            foreach (var field in fieldControls)
            {
                bool enabled = ClimateCatalog.Supports(SelectedClimate(), field.Asset) && SceneryLodSettings.Current.FieldBudget > 0;
                foreach (var slider in field.Sliders) slider.Editable = enabled;
                field.Availability.Visible = !enabled;
                field.Availability.Text = "Unavailable for this climate or disabled";
            }
        }
        var riverOptions = new VBoxContainer();
        liquidForm.AddChild(riverOptions);
        var riverFields = Section(riverOptions, "River settings", expanded: true);
        var riverWidth = CompactNumber(riverFields, "River width", 16, 8, 40, 4);
        var meander = CompactNumber(riverFields, "Meander (%)", 45, 0, 75, 5);
        var riverFrequency = Percentage(riverFields, "Meander frequency", "",
            "Higher values add more bends along the river. All three new river sliders at zero restore the original stepped shape.", initial: 30);
        var riverVariation = Percentage(riverFields, "Width variation", "",
            "Adds wide pools and narrow sections around the selected river width.", initial: 40);
        var riverRoughness = Percentage(riverFields, "Bank irregularity", "",
            "Adds smaller independent variations along each bank, within the water obstacle budget.", initial: 20);

        var cliffOptions = new VBoxContainer();
        form.AddChild(cliffOptions);
        var cliffFields = Section(cliffOptions, "Cliff settings", expanded: true);
        var cliffRow = Field(cliffFields, "Cliff density");
        var cliffDensity = new HSlider { MinValue = 0, MaxValue = TerrainCliff.MaxCliffs, Step = 1, Value = 6,
            Scrollable = false, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        cliffRow.AddChild(cliffDensity);
        SciFiUI.StyleSlider(cliffDensity, config: cosmetics);
        var cliffLabel = Heading(cliffRow, "6", 13);
        cliffLabel.CustomMinimumSize = new Vector2(44, 0);
        cliffLabel.HorizontalAlignment = HorizontalAlignment.Center;
        cliffOptions.Hide();

        var previewPanel = ProceduralPanel(body, new Color("081725"), ProceduralAccent.Darkened(.30f), 8, 10);
        var previewFrame = previewPanel.GetParent<Control>();
        previewFrame.CustomMinimumSize = new Vector2(Mathf.Min(210, dialogWidth * .27f), 0);
        previewFrame.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        previewFrame.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        previewFrame.SizeFlagsStretchRatio = wide ? 1.25f : 1f;
        var previewTitle = Heading(previewPanel, "TACTICAL MAP  /  PREVIEW", 15);
        previewTitle.AddThemeColorOverride("font_color", ProceduralAccent);
        var habitatView = new OptionButton { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Diagnostic view only. Changing the view does not change placement. Select Preview to refresh." };
        const int TraversabilityViewId = 100;
        habitatView.AddItem("Normal map", (int)HabitatPreview.None);
        habitatView.AddItem("Habitat overview", (int)HabitatPreview.Overview);
        habitatView.AddItem("Terrain slope", (int)HabitatPreview.Slope);
        habitatView.AddItem("Terrain elevation", (int)HabitatPreview.Elevation);
        habitatView.AddItem("Natural cliffs / traversability", TraversabilityViewId);
        habitatView.AddSeparator("Individual habitats");
        habitatView.AddItem("Woodland interior", (int)HabitatPreview.WoodlandInterior);
        habitatView.AddItem("Woodland edge", (int)HabitatPreview.WoodlandEdge);
        habitatView.AddItem("Water edge", (int)HabitatPreview.WaterEdge);
        habitatView.AddItem("Rocky surroundings", (int)HabitatPreview.RockyGround);
        habitatView.AddItem("Open ground", (int)HabitatPreview.OpenGround);
        habitatView.AddItem("Marshland", (int)HabitatPreview.Marshland);
        habitatView.Select(0);
        previewPanel.AddChild(habitatView);
        SciFiUI.StyleButton(habitatView, SciFiButtonStyle.Compact, config: cosmetics);
        var zoomBar = new HBoxContainer();
        previewPanel.AddChild(zoomBar);
        var zoomHint = Heading(zoomBar, "Wheel: zoom · drag: pan", 12);
        zoomHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var zoomLabel = Heading(zoomBar, "100%", 12);
        var zoomOut = new Button { Text = "−", TooltipText = "Zoom out" };
        var zoomIn = new Button { Text = "+", TooltipText = "Zoom in" };
        var fit = new Button { Text = "FIT", TooltipText = "Fit the entire map in the preview" };
        foreach (var control in new[] { zoomOut, zoomIn, fit })
        {
            zoomBar.AddChild(control);
            SciFiUI.StyleButton(control, SciFiButtonStyle.Compact, config: cosmetics);
        }

        bool sideIntel = dialogWidth >= 1450;
        BoxContainer previewBody = sideIntel ? new HBoxContainer() : new VBoxContainer();
        previewBody.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        previewBody.AddThemeConstantOverride("separation", 8);
        previewPanel.AddChild(previewBody);
        var mapFrame = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        previewBody.AddChild(mapFrame);
        StyleProceduralPanel(mapFrame, new Color("050f19"), ProceduralAccent.Darkened(.40f), 8, 6, SciFiFrameStyle.Preview);
        // A clipped, event-driven canvas owns the map transform; the texture never
        // contributes a minimum size or forces the surrounding dialog to grow.
        var mapCanvas = new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Stop,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        mapFrame.AddChild(mapCanvas);
        var image = new TextureRect
        {
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        mapCanvas.AddChild(image);
        float mapZoom = 1f;
        Vector2 mapOffset = Vector2.Zero;
        bool draggingMap = false;
        float FitSide() => Mathf.Min(mapCanvas.Size.X, mapCanvas.Size.Y);
        void UpdateMapTransform()
        {
            float side = FitSide() * mapZoom;
            if (side <= 0f) return;
            var extent = new Vector2(Mathf.Max(0f, (side - mapCanvas.Size.X) * .5f),
                Mathf.Max(0f, (side - mapCanvas.Size.Y) * .5f));
            mapOffset = new Vector2(Mathf.Clamp(mapOffset.X, -extent.X, extent.X),
                Mathf.Clamp(mapOffset.Y, -extent.Y, extent.Y));
            image.Size = Vector2.One * side;
            image.Position = (mapCanvas.Size - image.Size) * .5f + mapOffset;
            zoomLabel.Text = $"{mapZoom * 100f:0}%";
        }
        void ZoomMap(float factor, Vector2 anchor)
        {
            float next = Mathf.Clamp(mapZoom * factor, 1f, 8f);
            Vector2 relative = anchor - mapCanvas.Size * .5f;
            mapOffset = relative - (relative - mapOffset) * (next / mapZoom);
            mapZoom = next;
            UpdateMapTransform();
        }
        mapCanvas.Resized += UpdateMapTransform;
        zoomOut.Pressed += () => ZoomMap(1f / 1.25f, mapCanvas.Size * .5f);
        zoomIn.Pressed += () => ZoomMap(1.25f, mapCanvas.Size * .5f);
        fit.Pressed += () =>
        {
            mapZoom = 1f;
            mapOffset = Vector2.Zero;
            UpdateMapTransform();
        };
        mapCanvas.GuiInput += input =>
        {
            if (input is InputEventMouseButton mouse)
            {
                if (mouse.Pressed && (mouse.ButtonIndex == MouseButton.WheelUp || mouse.ButtonIndex == MouseButton.WheelDown))
                {
                    ZoomMap(mouse.ButtonIndex == MouseButton.WheelUp ? 1.25f : 1f / 1.25f, mouse.Position);
                    mapCanvas.AcceptEvent();
                }
                else if (mouse.ButtonIndex == MouseButton.Left || mouse.ButtonIndex == MouseButton.Middle)
                {
                    draggingMap = mouse.Pressed;
                    mapCanvas.AcceptEvent();
                }
            }
            else if (input is InputEventMouseMotion motion && draggingMap)
            {
                draggingMap = (motion.ButtonMask & (MouseButtonMask.Left | MouseButtonMask.Middle)) != 0;
                if (draggingMap)
                {
                    mapOffset += motion.Relative;
                    UpdateMapTransform();
                    mapCanvas.AcceptEvent();
                }
            }
        };
        var intel = new VBoxContainer { SizeFlagsVertical = sideIntel ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
            CustomMinimumSize = new Vector2(sideIntel ? 245 : 0, 0) };
        previewBody.AddChild(intel);
        var infoTitle = Heading(intel, "MAP INTELLIGENCE", 13);
        infoTitle.AddThemeColorOverride("font_color", ProceduralAccent);
        var statistics = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, sideIntel ? 0 : Mathf.Clamp(dialogHeight * .12f, 65f, 110f)),
            SizeFlagsVertical = sideIntel ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        intel.AddChild(statistics);
        var previewStats = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        statistics.AddChild(previewStats);
        var message = Heading(previewStats, "", 13);
        message.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var woodlandLegend = new VBoxContainer();
        previewStats.AddChild(woodlandLegend);

        void RefreshWoodlandLegend(WoodlandRegions.SpeciesCount[] counts)
        {
            foreach (Node child in woodlandLegend.GetChildren())
            {
                woodlandLegend.RemoveChild(child);
                child.QueueFree();
            }
            foreach (var entry in counts)
            {
                var row = new HBoxContainer();
                woodlandLegend.AddChild(row);
                row.AddChild(new ColorRect { Color = entry.Color, CustomMinimumSize = new Vector2(12, 12),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
                Heading(row, $"{entry.Name} · {entry.Cells:N0} forest cells", 12);
            }
        }

        var habitatLegend = new VBoxContainer();
        previewStats.AddChild(habitatLegend);
        void RefreshHabitatLegend(HabitatPreview mode, bool traversability = false, bool analyzed = false)
        {
            foreach (Node child in habitatLegend.GetChildren())
            {
                habitatLegend.RemoveChild(child);
                child.QueueFree();
            }
            if (traversability)
            {
                if (analyzed)
                {
                    AddLegend("Gentle natural terrain", ProceduralBattlefield.GentlePreviewColor);
                    AddLegend("Steep but within limit", ProceduralBattlefield.SteepPreviewColor);
                    AddLegend("Proposed slope restriction", ProceduralBattlefield.ProposedCliffColor);
                }
                else AddLegend("Natural cliff analysis disabled", ProceduralBattlefield.SlopeUnavailableColor);
                AddLegend("Water", ProceduralBattlefield.WaterPreviewColor);
                AddLegend("Rock", ProceduralBattlefield.RockPreviewColor);
                AddLegend("Authored cliff", ProceduralBattlefield.AuthoredCliffPreviewColor);
                var note = Heading(habitatLegend,
                    "Preview samples pixel centres. Colours show slope potential only. Movement, reachability and unit clearance are outside this preview.", 12);
                note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                return;
            }
            foreach (var entry in HabitatMap.Legend(mode))
                AddLegend(entry.Name, entry.Color);

            void AddLegend(string name, Color color)
            {
                var row = new HBoxContainer();
                habitatLegend.AddChild(row);
                row.AddChild(new ColorRect { Color = color, CustomMinimumSize = new Vector2(12, 12),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
                Heading(row, name, 12);
            }
            if (mode != HabitatPreview.None)
            {
                var note = Heading(habitatLegend, "Diagnostic view. Habitats overlap; water, cliffs, rocks and protected areas keep map colours.", 12);
                note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
        }

        ProceduralBattlefield.Candidate candidate = null;
        bool showingTraversability = false;
        var footer = ProceduralPanel(content, new Color("10283b"), ProceduralAccent.Darkened(.42f), 6, 8, SciFiFrameStyle.Header);
        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 8);
        footer.AddChild(buttons);
        var footerHint = Heading(buttons, "TERRAIN AUTHORING  /  SEED-BASED", 12);
        footerHint.AddThemeColorOverride("font_color", UIMasterConfig.Current.MutedText);
        footerHint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        footerHint.Visible = wide;
        Button generateButton = null;
        var previewButton = Button(buttons, "PREVIEW", RefreshPreview);
        generateButton = Button(buttons, "GENERATE", Generate);
        var cancelButton = Button(buttons, "CANCEL", dialog.QueueFree);
        foreach (var button in new[] { previewButton, generateButton, cancelButton })
        {
            UIButtonFactory.Apply(button, button == generateButton ? UIButtonStyle.Primary : UIButtonStyle.Secondary);
            // Use shared button semantics, with briefing-style local colors.
            var accent = button == generateButton ? ProceduralAccent : ProceduralAccent.Darkened(.28f);
            var fill = button == generateButton ? new Color("13546e") : new Color("102b40");
            button.AddThemeFontSizeOverride("font_size", 15);
            button.AddThemeStyleboxOverride("normal", ProceduralBox(fill, accent, 6, 8));
            button.AddThemeStyleboxOverride("hover", ProceduralBox(fill.Lightened(.12f), accent.Lightened(.15f), 6, 8));
            button.AddThemeStyleboxOverride("pressed", ProceduralBox(fill.Darkened(.15f), accent, 6, 8));
            button.AddThemeStyleboxOverride("disabled", ProceduralBox(new Color("142331"), accent.Darkened(.65f), 6, 8));
        }
        // Apply shared state glow after the original factory and local styles.
        SciFiUI.StyleButton(previewButton, SciFiButtonStyle.Secondary, config: cosmetics);
        SciFiUI.StyleButton(generateButton, SciFiButtonStyle.Primary, config: cosmetics);
        SciFiUI.StyleButton(cancelButton, SciFiButtonStyle.Secondary, accent: ProceduralAccent.Darkened(.28f), config: cosmetics);
        foreach (var dropdown in new[] { climate, baseTerrain, preset, trees, species, distribution, coreDistribution, bankStyle }.Concat(scatterControls.Select(layer => layer.Asset)).Concat(compositionControls.Select(layer => layer.Asset)))
            SciFiUI.StyleButton(dropdown, SciFiButtonStyle.Compact, config: cosmetics);

        // Footer is a sibling of the body, never part of either scroll area.
        foreach (var button in new[] { previewButton, generateButton, cancelButton })
        {
            button.SizeFlagsHorizontal = wide ? Control.SizeFlags.ShrinkEnd : Control.SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(wide ? 128 : 0, 36);
            // Moving focus from a SpinBox commits typed values before Preview/Generate.
            button.FocusMode = Control.FocusModeEnum.All;
        }

        riverOptions.Hide();
        preset.ItemSelected += _ =>
        {
            int layout = preset.GetSelectedId();
            riverOptions.Visible = layout == (int)ProceduralBattlefield.Layout.RiverDivide;
            cliffOptions.Visible = layout == (int)ProceduralBattlefield.Layout.Cliffs;
            Invalidate();
        };
        cliffDensity.ValueChanged += value =>
        {
            cliffLabel.Text = $"{(int)value}";
            Invalidate();
        };
        climate.ItemSelected += _ =>
        {
            PopulateTerrain((CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId());
            PopulateSpecies();
            PopulateSpeciesPool();
            PopulatePlants();
            PopulateRockTypes();
            RefreshAppearanceControls();
            Invalidate();
        };
        distribution.ItemSelected += _ => { RefreshAppearanceControls(); Invalidate(); };
        species.ItemSelected += _ =>
        {
            RefreshAppearanceControls();
            Invalidate();
        };
        deadTrees.ValueChanged += _ => RefreshAppearanceControls();
        foreach (var layer in scatterControls)
        {
            layer.Asset.ItemSelected += _ => Invalidate();
            layer.Coverage.ValueChanged += _ => Invalidate();
            layer.Clustering.ValueChanged += _ => Invalidate();
        }
        foreach (var field in fieldControls)
            foreach (var slider in field.Sliders)
                slider.ValueChanged += _ => Invalidate();
        habitatEnabled.Toggled += enabled =>
        {
            habitatInfluence.Editable = enabled;
            Invalidate();
        };
        habitatInfluence.ValueChanged += _ => Invalidate();
        foreach (var slider in new[] { woodlandWidth, waterWidth, rockWidth })
            slider.ValueChanged += _ => Invalidate();
        resetHabitatWidths.Pressed += () =>
        {
            woodlandWidth.Value = habitatDefaults.WoodlandEdgeWidth;
            waterWidth.Value = habitatDefaults.WaterEdgeWidth;
            rockWidth.Value = habitatDefaults.RockProximity;
        };
        habitatView.ItemSelected += _ => Invalidate();
        worldScaleTerrain.Toggled += _ => Invalidate();
        heightShape.ItemSelected += _ =>
        {
            ruggedness.Editable = heightShape.GetSelectedId() == (int)ProceduralBattlefield.ElevationShape.HillsAndRidges;
            Invalidate();
        };
        baseTerrain.ItemSelected += _ => { PopulateLayers(); Invalidate(); };
        foreach (var layer in compositionControls)
        {
            layer.Asset.ItemSelected += _ => { RefreshLayerControls(layer); Invalidate(); };
            foreach (var slider in new[] { layer.Coverage, layer.Size, layer.Blend, layer.Opacity, layer.Variation })
                slider.ValueChanged += _ => Invalidate();
        }
        trees.ItemSelected += _ => Invalidate();
        rockPattern.ItemSelected += _ => Invalidate();
        rockType.ItemSelected += _ => Invalidate();
        coreDistribution.ItemSelected += _ => Invalidate();
        bankStyle.ItemSelected += _ => { RefreshShoreControls(); Invalidate(); };
        naturalCliffs.Toggled += enabled =>
        {
            slopeProfile.Disabled = !enabled;
            maximumSlope.Editable = enabled && slopeProfile.Selected == 0;
            Invalidate();
        };
        slopeProfile.ItemSelected += index =>
        {
            maximumSlope.Editable = index == 0 && naturalCliffs.ButtonPressed;
            slopeValue.Text = $"{PreviewSlope():0.#}°";
            Invalidate();
        };
        maximumSlope.ValueChanged += _ => Invalidate();

        float PreviewSlope()
        {
            if (slopeProfile.Selected <= 0) return (float)maximumSlope.Value;
            float angle = slopeUnits[slopeProfile.Selected - 1].MaximumSlopeDegrees;
            return float.IsFinite(angle) ? Mathf.Clamp(angle, 0f, 90f) : 90f;
        }
        foreach (var field in new[] { seed, size, relief, riverWidth, meander })
            field.ValueChanged += _ => Invalidate();
        scatterDependency.ItemSelected += _ => { RefreshScatterControls(); Invalidate(); };
        scatterSpecies.ItemSelected += _ => Invalidate();
        // Wire preview invalidation only after its captured controls are initialized.
        foreach (var slider in new[] { snow, flatCoverage, ruggedness, elevatedPlateaus, elevationSpread, terrainSmoothness, liquidCoverage, liquidSize, liquidShape, lakeIrregularity, lakeBranching, riverFrequency, riverVariation, riverRoughness, shoreWidth, shoreBlend, forest, scatteredTrees, scatterClusters, clearingFrequency, clearingSize, clearingIrregularity, denseForest, coreShape, coreIrregularity, deadTrees, snowTrees, autumnCoverage, autumnProgression, autumnVariation, rock, rockNoise, rockFringe, rockSize, rockVariation, rockSeparation, rockRidge, rockIrregularity, fringeSpread, diversity, regionSize, blending, rockSnow })
            slider.ValueChanged += _ => Invalidate();
        // Roll all generation sliders, including currently hidden climate/preset
        // controls, once per click. Leave choices and map size under author control.
        trueRandom.Pressed += () =>
        {
            var random = Random.Shared;
            randomizing = true;
            try
            {
                seed.Value = random.Next();
                foreach (Godot.Range control in new Godot.Range[] { relief, flatCoverage, snow, liquidCoverage, liquidSize,
                    liquidShape, lakeIrregularity, lakeBranching, riverFrequency, riverVariation, riverRoughness, shoreWidth, shoreBlend, forest, scatteredTrees, scatterClusters, clearingFrequency, clearingSize, clearingIrregularity, denseForest, coreShape, coreIrregularity, deadTrees, snowTrees,
                    autumnCoverage, autumnProgression, autumnVariation, rock, rockNoise, rockFringe, rockSize, rockVariation, rockSeparation, rockRidge, rockIrregularity, fringeSpread, diversity,
                    regionSize, blending, habitatInfluence, woodlandWidth, waterWidth, rockWidth, riverWidth,
                    meander, cliffDensity })
                    Roll(control);
                foreach (var layer in scatterControls)
                {
                    Roll(layer.Coverage);
                    Roll(layer.Clustering);
                }
                foreach (var field in fieldControls)
                {
                    Roll(field.Amount);
                    Roll(field.Size);
                    Roll(field.Edge);
                }
                foreach (var layer in compositionControls)
                    foreach (var slider in new[] { layer.Coverage, layer.Size, layer.Blend, layer.Opacity, layer.Variation })
                        Roll(slider);
                habitatEnabled.ButtonPressed = random.Next(2) == 1;
                Roll(ruggedness);
                Roll(elevatedPlateaus);
                Roll(elevationSpread);
                Roll(terrainSmoothness);
                Roll(maximumSlope); // Keep the natural-cliff enable choice under author control.
                if (Regional() && SelectedPool().Length == 0)
                {
                    excludedSpecies.Clear();
                    PopulateSpeciesPool();
                }
                foreach (var field in fieldControls)
                    foreach (var slider in field.AppearanceSliders) Roll(slider);
                Roll(rockSnow);
                RefreshCoreControls();
                RefreshAppearanceControls();
                void Roll(Godot.Range control)
                {
                    int steps = (int)Math.Floor((control.MaxValue - control.MinValue) / control.Step + 0.000001);
                    control.Value = control.MinValue + random.Next(steps + 1) * control.Step;
                }
            }
            finally { randomizing = false; }
            RefreshPreview();
        };
        PopulateSpecies();
        PopulateSpeciesPool();
        PopulatePlants();
        RefreshAppearanceControls();
        RefreshPreview();
        dialog.PopupCentered(new Vector2I(dialogWidth, dialogHeight));

        void Invalidate()
        {
            if (randomizing) return;
            if (showingTraversability) image.Texture = null;
            showingTraversability = false;
            candidate = null;
            generateButton.Disabled = true;
            RefreshHabitatLegend(HabitatPreview.None);
            RefreshWoodlandLegend(Array.Empty<WoodlandRegions.SpeciesCount>());
            message.Text = forest.Value > 0 && Regional() && SelectedPool().Length == 0
                ? "Select at least one eligible species for Regional woodlands."
                : "Settings changed. Select Preview to update the map.";
        }

        void RefreshPreview()
        {
            candidate = null;
            try
            {
                var foliage = Foliage();
                var regions = forest.Value > 0 && Regional() ? new WoodlandRegions.Settings((float)diversity.Value / 100f,
                    (float)regionSize.Value / 100f, (float)blending.Value / 100f,
                    SelectedPool().Select(tree => tree.Id).ToArray()) : null;
                DecorativeScatter.Settings ScatterSettings(HSlider coverage, HSlider clustering, OptionButton asset) =>
                    coverage.Value > 0 ? new((float)coverage.Value / 100f, (float)clustering.Value / 100f, AssetId(asset)) : null;
                string rockSelection = (string)rockType.GetItemMetadata(rockType.Selected);
                var settings = new ProceduralBattlefield.Settings((int)seed.Value, (int)size.Value,
                    (ProceduralBattlefield.Layout)preset.GetSelectedId(), (float)relief.Value, (float)forest.Value / 100f,
                    (ProceduralBattlefield.ForestPattern)trees.GetSelectedId(), (float)rock.Value / 100f, (int)riverWidth.Value,
                    (float)meander.Value / 100f, !adapter.IsAutoBattler, (int)cliffDensity.Value,
                    (float)denseForest.Value / 100f, (float)rockNoise.Value / 100f, (float)rockFringe.Value / 100f,
                    (float)liquidCoverage.Value / 100f, (float)liquidSize.Value / 100f, (float)liquidShape.Value / 100f,
                    (float)flatCoverage.Value / 100f, (CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId(), (float)snow.Value / 100f, (float)deadTrees.Value / 100f, (float)snowTrees.Value / 100f,
                    Regional() ? null : SelectedSpeciesId(), foliage.Coverage, foliage.Progression,
                    foliage.Variation, SelectedClimate().Id, regions,
                    ScatterSettings(vegetation.Coverage, vegetation.Clustering, vegetation.Asset),
                    ScatterSettings(shrubs.Coverage, shrubs.Clustering, shrubs.Asset),
                    ScatterSettings(stones.Coverage, stones.Clustering, stones.Asset),
                    habitatView.GetSelectedId() == TraversabilityViewId ? HabitatPreview.None : (HabitatPreview)habitatView.GetSelectedId(),
                    habitatEnabled.ButtonPressed ? (float)habitatInfluence.Value / 100f : 0f,
                    new HabitatAnalysisSettings((float)woodlandWidth.Value, (float)waterWidth.Value,
                        (float)rockWidth.Value),
                    ScatterSettings(fallenWood.Coverage, fallenWood.Clustering, fallenWood.Asset),
                    (float)coreShape.Value / 100f, (float)coreIrregularity.Value / 100f,
                    (ProceduralBattlefield.DenseCoreDistribution)coreDistribution.GetSelectedId(),
                    (WorldPaintData.WaterBankStyle)bankStyle.GetSelectedId(),
                    (float)shoreWidth.Value * .06f, (float)shoreBlend.Value / 100f,
                    (float)riverFrequency.Value / 100f, (float)riverVariation.Value / 100f, (float)riverRoughness.Value / 100f,
                    (float)lakeIrregularity.Value / 100f, (float)lakeBranching.Value / 100f,
                     new TerrainComposition((int)seed.Value, ReadLayer(firstLayer), ReadLayer(secondLayer)),
                    AnalyzeNaturalCliffs: naturalCliffs.ButtonPressed, MaximumSlopeDegrees: PreviewSlope(),
                    ScatteredTrees: (float)scatteredTrees.Value / 100f,
                    ScatterTrees: new ScatteredTreeDistribution.Options(scatterDependency.Selected == 0,
                        scatterSpecies.GetItemMetadata(scatterSpecies.Selected).AsString(), (float)scatterClusters.Value / 100f),
                    RockPockets: new RockPocketDistribution.Options((RockPocketDistribution.Pattern)rockPattern.GetSelectedId(),
                        (float)rockSize.Value / 100f, (float)rockVariation.Value / 100f, (float)rockSeparation.Value / 100f,
                        (float)rockRidge.Value / 100f, (float)rockIrregularity.Value / 100f, (float)fringeSpread.Value / 100f),
                    ClearingFrequency: (float)clearingFrequency.Value / 100f,
                    ClearingSize: (float)clearingSize.Value / 100f,
                    ClearingIrregularity: (float)clearingIrregularity.Value / 100f,
                    PreviewTraversability: habitatView.GetSelectedId() == TraversabilityViewId,
                    Ruggedness: (float)ruggedness.Value / 100f,
                    HeightShape: (ProceduralBattlefield.ElevationShape)heightShape.GetSelectedId(),
                    ElevatedPlateaus: (float)elevatedPlateaus.Value / 100f,
                    WorldScaleTerrain: worldScaleTerrain.ButtonPressed,
                    ElevationSpread: (float)elevationSpread.Value / 100f,
                    TerrainSmoothness: (float)terrainSmoothness.Value / 100f,
                     Fields: fieldControls.Where(field => field.Amount.Editable && field.Amount.Value > 0)
                         .Select(field => new SceneryFieldGenerator.Settings(field.Asset.Id,
                             (float)field.Amount.Value / 100f, (float)field.Size.Value / 100f, (float)field.Edge.Value / 100f,
                             field.ReadAppearance())).ToArray(),
                    RockType: rockSelection == "*" ? null : rockSelection, MixedRockTypes: rockSelection == "*",
                    RockSnowCoverage: (float)rockSnow.Value / 100f);
                float[] slopeAngles = Array.Empty<float>();
                if (settings.AnalyzeNaturalCliffs)
                {
                    var groundUnits = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres").Compile(1f);
                    slopeAngles = Enumerable.Range(0, groundUnits.Count).Select(i => groundUnits[i].MaximumSlopeDegrees)
                        .Where(angle => angle < 90f).Distinct().OrderBy(angle => angle).ToArray();
                }
                var result = ProceduralBattlefield.Generate(settings, slopeAngles);
                ValidateGeneratedPaint(result);
                image.Texture = ImageTexture.CreateFromImage(result.Preview);
                showingTraversability = settings.PreviewTraversability;
                UpdateMapTransform();
                candidate = result;
                RefreshWoodlandLegend(result.WoodlandSpecies);
                RefreshHabitatLegend(settings.HabitatView, settings.PreviewTraversability, result.NaturalSlopeMask != null);
                float cellsAcross = result.Size / WorldPaint.CellSize;
                float mapCells = cellsAcross * cellsAcross;
                int denseCount = result.Paint.DenseForestCells.Count;
                int forestCount = result.Paint.ForestCells.Count + denseCount;
                message.Text = $"{result.Size} × {result.Size} · Seed {settings.Seed}\n" +
                    $"Flat base terrain samples ~{result.FlatBaseShare:P0} (target {settings.FlatCoverage:P0})\n" +
                    BattlefieldMapPreview.Coverage(result.Size, result.Paint);
                int visualRegular = result.VisualTrees.Sum(species => species.Regular);
                int visualDense = result.VisualTrees.Sum(species => species.Dense);
                message.Text += $"\nVisual trees {visualRegular + visualDense:N0} · {visualRegular:N0} regular · {visualDense:N0} dense";
                if (settings.ClearingFrequency > 0f)
                    message.Text += $"\nWoodland clearings {result.WoodlandClearings} · {result.WoodlandClearedCells:N0} cells opened";
                if (settings.ScatteredTrees > 0f)
                    message.Text += $"\nScattered trees {result.Paint.ScatteredTreeCells.Count:N0} · decorative";
                foreach (var species in result.VisualTrees)
                    message.Text += $"\n{species.Name} woodland trees · {species.Regular:N0} regular · {species.Dense:N0} dense";
                if (settings.HabitatInfluence > 0f)
                    message.Text += $"\nHabitat influence {settings.HabitatInfluence:P0} · decorative layers";
                if (settings.HabitatInfluence > 0f || settings.HabitatView != HabitatPreview.None)
                    message.Text += $"\nHabitat distances (u): woodland {settings.HabitatAnalysis.WoodlandEdgeWidth:0} · " +
                        $"water {settings.HabitatAnalysis.WaterEdgeWidth:0} · rock {settings.HabitatAnalysis.RockProximity:0}";
                AppendScatter(vegetation.Name, settings.Decoration, result.GroundVegetation);
                AppendScatter(shrubs.Name, settings.Shrubs, result.Shrubs);
                AppendScatter(stones.Name, settings.SmallStones, result.SmallStones);
                AppendScatter(fallenWood.Name, settings.FallenWood, result.FallenWood);
                foreach (var field in result.FieldCounts)
                {
                    var counts = field.Counts;
                    string name = SceneryCatalog.FieldAsset(field.AssetId)?.Name ?? field.AssetId;
                    message.Text += $"\n{name} · {counts.PlacedFields}/{counts.RequestedFields} patches · " +
                        $"{counts.OccupiedCells:N0}/{counts.MaximumCells:N0} cells";
                    if (counts.Limits != SceneryFieldGenerator.Limit.None)
                        message.Text += $" · {counts.Limits}";
                }
                void AppendScatter(string name, DecorativeScatter.Settings options, DecorativeScatter.Counts counts)
                {
                    if (options == null) return;
                    message.Text += counts.Unavailable ? $"\n{name} · No eligible assets for this climate"
                        : $"\n{name} · {counts.Placed:N0}/{counts.Requested:N0} props ({counts.Eligible:N0} eligible cells)";
                }
                if (settings.PreviewTraversability && result.NaturalSlopeMask is { } slopeMask)
                    message.Text += $"\nAbove {result.MaximumSlopeDegrees:0}° · {slopeMask.Count:N0} native cells · " +
                        $"{result.ProposedSteepArea:N1} square units ({result.ProposedSteepArea / (result.Size * (double)result.Size):P2} of map)";
                message.Text += $"\nGenerated cells · rock {result.Paint.RockCells.Count:N0} · water {result.Paint.WaterCells.Count:N0} · dense forest {denseCount:N0}";
                int rockWaterLimit = WorldPaint.RockWaterCellLimit(Mathf.FloorToInt(result.Size / (2f * WorldPaint.CellSize)));
                message.Text += $"\nRock + water cell budget · {result.Paint.RockCells.Count + result.Paint.WaterCells.Count:N0} / {rockWaterLimit:N0}";
                message.Text += $"\nRock + water rectangles before bridges · {result.ExactTerrainRectangles:N0} / {result.ExactTerrainRectangleLimit:N0}";
                message.Text += $"\nDense forest rectangles · {(result.DenseForestRectangles is int forestRects ? forestRects.ToString("N0") : "over budget")} / {WorldPaint.MaxDenseForestRectangles:N0}";
                if (result.SlopeRectanglePreview.Length > 0)
                {
                    message.Text += "\nNatural slope rectangles (preview estimate)";
                    if (!globalSlopeMovement) message.Text += " · simulation disabled";
                    int knownTotal = 0;
                    bool complete = true;
                    foreach (var slope in result.SlopeRectanglePreview)
                    {
                        knownTotal += slope.Rectangles;
                        complete &= slope.Valid;
                        string count = slope.Valid ? slope.Rectangles.ToString("N0") :
                            slope.Rectangles > NaturalSlopeOccupancy.MaxRectangles ? $">{NaturalSlopeOccupancy.MaxRectangles:N0}" : "unavailable";
                        message.Text += $"\n{slope.Angle:0.#}° · {count} / {NaturalSlopeOccupancy.MaxRectangles:N0} rects · " +
                            $"{(slope.Cells > NaturalSlopeOccupancy.MaxCells ? ">" + NaturalSlopeOccupancy.MaxCells.ToString("N0") : slope.Cells.ToString("N0"))} / {NaturalSlopeOccupancy.MaxCells:N0} cells";
                        if (!slope.Valid) message.Text += " · LIMIT";
                    }
                    message.Text += $"\nCombined slope rectangles · {(complete ? "" : "at least ")}{knownTotal:N0} / {NaturalSlopeMovement.MaxSharedRectangles:N0}";
                    if (!complete || knownTotal > NaturalSlopeMovement.MaxSharedRectangles)
                        message.Text += "\nSlope budget warning: final review may reject this map.";
                    message.Text += "\nReview uses finalized geometry and crossing overrides.";
                }
                else if (!settings.AnalyzeNaturalCliffs)
                    message.Text += "\nNatural slope movement not requested.";
                var liquids = result.Liquids;
                message.Text += $"\nLiquid {result.Paint.WaterCells.Count / mapCells:P1} of map · {liquids.Bodies} additional bodies";
                if (liquids.TargetCells > 0)
                {
                    message.Text += $" ({liquids.Cells / mapCells:P1} / {liquids.TargetCells / mapCells:P1} requested extra)";
                    if (liquids.Cells < liquids.TargetCells)
                        AppendTerrainLimits("Liquid coverage", liquids.CellLimited, liquids.RectangleLimited);
                }
                var rockCounts = result.Rocks;
                message.Text += $"\nOutcrops {rockCounts.Cores}/{rockCounts.CoreTarget} · Isolated {rockCounts.Scatter}/{rockCounts.ScatterTarget} · Fringe {rockCounts.Fringe}/{rockCounts.FringeTarget}";
                if (rockCounts.Cores < rockCounts.CoreTarget || rockCounts.Scatter < rockCounts.ScatterTarget || rockCounts.Fringe < rockCounts.FringeTarget)
                    AppendTerrainLimits("Rock detail", rockCounts.CellLimited, rockCounts.RectangleLimited);

                void AppendTerrainLimits(string label, bool cells, bool rectangles)
                {
                    if (cells) message.Text += $"\n{label} reached the paint cell limit.";
                    if (rectangles) message.Text += $"\nSome {label.ToLowerInvariant()} exceeded its exact rectangle allocation.";
                    if (!cells && !rectangles) message.Text += $"\n{label} limited by shape and available land.";
                }
                if (settings.Preset == ProceduralBattlefield.Layout.Cliffs)
                    message.Text += $"\nCliffs {result.Cliffs.Count} / {settings.CliffDensity} requested";
                if (settings.Preset == ProceduralBattlefield.Layout.RiverDivide)
                {
                    if (result.RiverProfileLimit is string limit)
                        message.Text += $"\nRiver profile simplified to fit {limit}.";
                    message.Text += "\nUse Draw bridge in the Level Editor to add crossings.";
                }
                if (forestCount / mapCells + 0.0001f < settings.Forest)
                    message.Text += Mathf.RoundToInt(mapCells * settings.Forest) > ForestBatchSettings.ForestCellLimit
                        ? "\nForest request exceeds Maximum Forest Cells in ForestBatchSettings.tres."
                        : "\nForest coverage limited by available land.";
                if (denseCount < Mathf.RoundToInt(forestCount * settings.DenseForest))
                    message.Text += $"\nDense forest placed {denseCount:N0} / {Mathf.RoundToInt(forestCount * settings.DenseForest):N0} requested cells within the {WorldPaint.MaxDenseForestRectangles:N0}-rectangle budget.";
            }
            catch (Exception error)
            {
                image.Texture = null;
                RefreshHabitatLegend(HabitatPreview.None);
                RefreshWoodlandLegend(Array.Empty<WoodlandRegions.SpeciesCount>());
                message.Text = error.Message;
            }
            generateButton.Disabled = candidate == null;
        }

        void Generate()
        {
            if (candidate == null) return;
            var result = candidate;
            CommandSandbox review;
            try { review = adapter.Open(null, out _); }
            catch (Exception error) { message.Text = error.Message; return; }

            ConfigureGeneratedMap(review, review.LevelSettings, result);
            var terrain = review.GetNode<CommandTerrain>("Terrain");
            terrain.Elevation = result.Elevation;
            foreach (var cliff in CreateGeneratedCliffs(result))
                terrain.AddChild(cliff, true);
            var reviewPaint = new WorldPaint { Name = "WorldPaint", Data = result.Paint };
            review.AddChild(reviewPaint);

            dialog.Hide();
            levelPicker.Hide();
            var previousCameraMode = camera?.ProcessMode;
            if (camera != null) camera.ProcessMode = ProcessModeEnum.Disabled;
            AddChild(review);
            editorNight ??= BattlefieldLighting.LoadNightConfig();
            var reviewLighting = new BattlefieldLightSettings(editorView: true)
            {
                Darkness = Mathf.Clamp(review.LevelSettings.DarknessPercent / 100f, 0f, 1f)
            };
            var reviewSun = BattlefieldLighting.AddSun(review);
            void ApplyReviewLighting() => reviewLighting.Apply(reviewSun, editorNight);
            review.TreeExiting += BattlefieldLighting.Reset;
            ApplyReviewLighting();
            review.UpdateGroundBounds();
            review.ReadAuthoredWalls(updateVisuals: true);
            reviewPaint.Compile();
            string slopeError = null;
            if (review.LevelSettings.EnableNaturalSlopeMovement &&
                GD.Load<SimulationSettings>(SimulationSettings.DefaultPath) is { EnableNaturalSlopeMovement: true } simulation)
            {
                try
                {
                    var groundUnits = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres").Compile(1f);
                    NaturalSlopeMovement.ValidateAuthored(review, groundUnits, review.CompileSlopeField(reviewPaint, groundUnits, simulation));
                }
                catch (InvalidOperationException error) { slopeError = error.Message; }
            }

            var reviewCamera = new IsometricCamera
            {
                MapOverviewEnabled = true,
                ArrowsAlwaysPan = true,
                MaximumZoomSize = result.Size * 1.6f
            };
            review.AddChild(reviewCamera);
            reviewCamera.SetOpeningView(Vector3.Zero, result.Size * 0.95f, 45);
            reviewCamera.MakeCurrent();

            var weather = new BattlefieldWeather(reviewCamera, () => review.MapSize * .5f,
                (x, z) => terrain.Field?.At(x, z) ?? 0f);
            weather.SetWater(reviewPaint.MovementWater);
            reviewWeather = weather;

            // The review owns its UI and camera so removing it also removes the weather pass and controls.
            var reviewLayer = new CanvasLayer { Layer = 31 };
            review.AddChild(reviewLayer);
            var reviewUi = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
            reviewLayer.AddChild(reviewUi);
            reviewUi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            var bar = Panel(reviewUi, Control.LayoutPreset.TopWide, 12, 12, -12, 66);
            var actions = new HBoxContainer();
            bar.AddChild(actions);
            var title = Heading(actions, "Review generated map", 22);
            title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            actions.AddChild(UIButtonFactory.CreateSciFi("Back", Back, SciFiButtonStyle.Secondary));
            var finalize = UIButtonFactory.CreateSciFi("Finalize", Finalize, SciFiButtonStyle.Primary);
            finalize.Disabled = slopeError != null;
            actions.AddChild(finalize);
            if (slopeError != null)
            {
                title.Text = slopeError;
                title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
            actions.AddChild(new ViewportTelemetry(standalone: true));

            var cameraPanel = Panel(reviewUi, Control.LayoutPreset.TopLeft, 12, 76, 270, 180);
            var cameraColumn = new VBoxContainer();
            cameraPanel.AddChild(cameraColumn);
            _ = new BattlefieldCameraControls(cameraColumn, reviewCamera);
            cameraColumn.AddChild(TacticalHudStyle.Label("WASD / arrows to pan · wheel to zoom", 12, TacticalHudStyle.Silver));
            BattlefieldVisualDebug.AddTo(reviewUi, 76f, weather, reviewSun, reviewSun.Basis, reviewLighting,
                percent =>
                {
                    reviewLighting.Darkness = percent / 100f;
                    ApplyReviewLighting();
                }, ApplyReviewLighting, out _);

            void CloseReview(bool finalized = false)
            {
                reviewWeather = null;
                RemoveChild(review);
                review.QueueFree();
                if (finalized)
                {
                    PreviewEditorDarkness(metadata.DarknessPercent);
                    return;
                }
                if (camera != null && previousCameraMode.HasValue)
                {
                    camera.ProcessMode = previousCameraMode.Value;
                    camera.MakeCurrent();
                    PreviewEditorDarkness(metadata.DarknessPercent);
                }
                levelPicker.Show();
            }

            void Back()
            {
                CloseReview();
                dialog.PopupCentered(new Vector2I(dialogWidth, dialogHeight));
            }

            void Finalize()
            {
                if (dirty)
                    Confirm("Discard unsaved changes?", "Finalizing replaces the previous editing session.", OpenGenerated);
                else OpenGenerated();
            }

            void OpenGenerated()
            {
                string errorMessage;
                try
                {
                    if (OpenMap(adapter, null, result))
                    {
                        CloseReview(finalized: true);
                        dialog.QueueFree();
                        return;
                    }
                    errorMessage = startStatus.Text;
                }
                catch (Exception error)
                {
                    GD.PushError(error.ToString());
                    errorMessage = error.Message;
                }

                // Keep the reviewed map and Back available if the editor cannot open it.
                levelPicker.Hide();
                reviewCamera.MakeCurrent();
                ApplyReviewLighting();
                title.Text = $"Could not finalize. {errorMessage}";
                title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
        }
    }

    // =========================================================
    // Local navy/cyan treatment matching LevelBriefing. Do not change the global
    // theme or style boxes used by the rest of the editor.
    private static Color ProceduralAccent => SciFiUIConfig.Current.EnableSciFiEffects
        ? SciFiUIConfig.Current.BorderColor : new Color("35cde9");

    private static StyleBoxFlat ProceduralBox(Color fill, Color edge, int padding, int bevel)
    {
        var box = UIButtonFactory.Box(fill, edge, padding);
        box.SetCornerRadiusAll(2);
        box.CornerRadiusTopLeft = box.CornerRadiusBottomRight = bevel;
        box.CornerDetail = 1;
        return box;
    }

    private static VBoxContainer ProceduralPanel(Control parent, Color fill, Color edge, int padding, int bevel,
        SciFiFrameStyle preset = SciFiFrameStyle.Panel)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        parent.AddChild(panel);
        StyleProceduralPanel(panel, fill, edge, padding, bevel, preset);
        var stack = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        stack.AddThemeConstantOverride("separation", 5);
        panel.AddChild(stack);
        return stack;
    }

    // Leave the existing navy style intact when UI-FX1 is disabled. Otherwise
    // retain its layout margins but let the shared frame own the entire surface,
    // so an opaque rectangular StyleBox cannot hide the shader's chamfers.
    private static void StyleProceduralPanel(PanelContainer panel, Color fill, Color edge, int padding, int bevel, SciFiFrameStyle preset)
    {
        var cosmetics = SciFiUIConfig.Current;
        if (!cosmetics.EnableSciFiEffects)
        {
            panel.AddThemeStyleboxOverride("panel", ProceduralBox(fill, edge, padding, bevel));
            return;
        }
        var layout = new StyleBoxEmpty
        {
            ContentMarginLeft = padding, ContentMarginRight = padding,
            ContentMarginTop = padding, ContentMarginBottom = padding
        };
        panel.AddThemeStyleboxOverride("panel", layout);
        // The settings scroll clips outside its bounds by design. Keep section
        // glow inside the panel, while the prominent map can use its full halo.
        SciFiUI.AttachFrame(panel, preset, config: cosmetics, extendGlow: preset == SciFiFrameStyle.Preview);
    }

    private static Theme ProceduralTheme()
    {
        var theme = new Theme { DefaultFontSize = 13 };
        var config = UIMasterConfig.Current;
        Color ink = new("071521"), fill = new("10283a"), edge = ProceduralAccent.Darkened(.62f);
        theme.SetStylebox("panel", "AcceptDialog", ProceduralBox(ink, ProceduralAccent.Darkened(.15f), 10, 12));
        theme.SetColor("title_color", "Window", ProceduralAccent);
        theme.SetFontSize("title_font_size", "Window", 16);
        theme.SetColor("font_color", "Label", config.Text);
        foreach (string type in new[] { "Button", "OptionButton" })
        {
            theme.SetStylebox("normal", type, ProceduralBox(fill, edge, 4, 4));
            theme.SetStylebox("hover", type, ProceduralBox(fill.Lightened(.10f), ProceduralAccent, 4, 4));
            theme.SetStylebox("pressed", type, ProceduralBox(fill.Darkened(.12f), ProceduralAccent, 4, 4));
            theme.SetStylebox("disabled", type, ProceduralBox(ink, edge, 4, 4));
            var focus = ProceduralBox(Colors.Transparent, ProceduralAccent, 4, 4);
            focus.DrawCenter = false;
            theme.SetStylebox("focus", type, focus);
            foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
                theme.SetColor(state, type, config.Text);
            theme.SetColor("font_disabled_color", type, config.MutedText);
        }
        theme.SetStylebox("normal", "LineEdit", ProceduralBox(ink, edge, 4, 3));
        var lineFocus = ProceduralBox(Colors.Transparent, ProceduralAccent, 4, 3);
        lineFocus.DrawCenter = false;
        theme.SetStylebox("focus", "LineEdit", lineFocus);
        theme.SetColor("font_color", "LineEdit", config.Text);
        theme.SetColor("caret_color", "LineEdit", ProceduralAccent);
        theme.SetColor("selection_color", "LineEdit", new Color("245978"));
        theme.SetStylebox("panel", "PopupMenu", ProceduralBox(ink, edge, 4, 4));
        theme.SetStylebox("hover", "PopupMenu", ProceduralBox(fill.Lightened(.12f), edge, 3, 3));
        theme.SetColor("font_color", "PopupMenu", config.Text);
        theme.SetColor("font_hover_color", "PopupMenu", config.Text);
        theme.SetStylebox("slider", "HSlider", ProceduralBox(new Color("234659"), edge, 2, 2));
        theme.SetStylebox("grabber_area", "HSlider", ProceduralBox(new Color("219fca"), new Color("219fca"), 2, 2));
        theme.SetStylebox("grabber_area_highlight", "HSlider", ProceduralBox(ProceduralAccent, ProceduralAccent, 2, 2));
        theme.SetStylebox("scroll", "VScrollBar", ProceduralBox(ink, edge, 2, 2));
        theme.SetStylebox("grabber", "VScrollBar", ProceduralBox(new Color("265a70"), edge, 3, 3));
        theme.SetStylebox("grabber_highlight", "VScrollBar", ProceduralBox(new Color("367e97"), ProceduralAccent, 3, 3));
        theme.SetStylebox("grabber_pressed", "VScrollBar", ProceduralBox(new Color("367e97"), ProceduralAccent, 3, 3));
        return theme;
    }

    // =========================================================
    private static void ValidateGeneratedPaint(ProceduralBattlefield.Candidate candidate)
    {
        var root = new CommandSandbox { LevelSettings = new LevelDefinition { MapSize = candidate.Size } };
        try
        {
            var world = new WorldPaint { Data = candidate.Paint };
            root.AddChild(world);
            if (candidate.Paint.ForestCells.Count + candidate.Paint.DenseForestCells.Count > ForestBatchSettings.ForestCellCeiling ||
                !WorldPaint.ValidDenseForest(new HashSet<Vector2I>(candidate.Paint.DenseForestCells)))
                throw new InvalidOperationException("This forest exceeds the world-paint budget. Reduce forest coverage or density.");
            string error = world.TerrainValidationError(new(candidate.Paint.RockCells), new(candidate.Paint.WaterCells));
            if (error != null) throw new InvalidOperationException(error);
        }
        finally { root.Free(); }
    }

    private static void ConfigureGeneratedMap(CommandSandbox target, LevelDefinition settings,
        ProceduralBattlefield.Candidate candidate)
    {
        settings.MapSize = candidate.Size;
        settings.EnableNaturalSlopeMovement = candidate.EnableNaturalSlopeMovement;
        target.BaseTerrain = candidate.BaseTerrain;
        target.SnowCoverage = candidate.SnowCoverage;
        target.TerrainLayers = candidate.Composition.Active ? TerrainCompositionSettings.From(candidate.Composition) : null;
    }

    private static TerrainCliff[] CreateGeneratedCliffs(ProceduralBattlefield.Candidate candidate) =>
        candidate.Cliffs.Select(cliff => new TerrainCliff
        {
            Name = "Cliff",
            Points = cliff.Points,
            Rise = cliff.Rise
        }).ToArray();

    private void ApplyGeneratedTerrain(ProceduralBattlefield.Candidate candidate)
    {
        var terrain = map.GetNode<CommandTerrain>("Terrain");
        var before = (terrain.Elevation, paint.Data);
        var after = (candidate.Elevation, candidate.Paint);
        var cliffs = CreateGeneratedCliffs(candidate);
        detached.AddRange(cliffs);
        void Apply((Godot.Collections.Dictionary<Vector2I, float> Heights, WorldPaintData Paint) data, bool generated)
        {
            foreach (var cliff in cliffs)
            {
                if (generated)
                {
                    terrain.AddChild(cliff, true);
                    cliff.Owner = map;
                }
                else terrain.RemoveChild(cliff);
            }
            terrain.Elevation = data.Heights;
            paint.Data = data.Paint;
            RefreshMap(terrainChanged: true);
        }
        Apply(after, true);
        Remember(() => Apply(before, false), () => Apply(after, true));
    }
}
