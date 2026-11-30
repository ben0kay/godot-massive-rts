// Provides the new-level choice and previews procedural terrain before opening the map.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class LevelEditor
{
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
        // Leave room for embedded-window chrome. The popup size is a target,
        // not a minimum for its scrollable contents.
        int dialogWidth = Mathf.Max(1, Mathf.Min(1240, (int)viewport.X - 64));
        int dialogHeight = Mathf.Max(1, Mathf.Min(860, (int)viewport.Y - 100));
        content.AddThemeConstantOverride("separation", 8);
        var body = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 14);
        content.AddChild(body);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowAlways,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.95f,
            FollowFocus = true
        };
        body.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);

        VBoxContainer Section(VBoxContainer parent, string title, bool expanded = false)
        {
            var fields = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Visible = expanded };
            var header = new Button { Text = (expanded ? "▾ " : "▸ ") + title, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None };
            header.AddThemeFontSizeOverride("font_size", 16);
            parent.AddChild(header);
            parent.AddChild(fields);
            header.Pressed += () =>
            {
                fields.Visible = !fields.Visible;
                header.Text = (fields.Visible ? "▾ " : "▸ ") + title;
            };
            return fields;
        }

        var climateFields = Section(form, "Climate & environment", expanded: true);
        Heading(climateFields, "Climate", 15);
        var climate = new OptionButton();
        climate.AddItem("Temperate", 0);
        climate.AddItem("Snowy / Arctic", 1);
        climateFields.AddChild(climate);
        Heading(climateFields, "Base terrain", 15);
        var baseTerrain = new OptionButton();
        climateFields.AddChild(baseTerrain);
        var snowFields = new VBoxContainer();
        climateFields.AddChild(snowFields);
        var snow = Percentage(snowFields, "Ground snow coverage", "", "Approximate snow mask strength; tree snow is selected by climate.", initial: 85);
        void PopulateClimate(bool winter, CommandSandbox.BaseTerrainStyle preferred)
        {
            baseTerrain.Clear();
            void AddStyle(string name, CommandSandbox.BaseTerrainStyle style) => baseTerrain.AddItem(name, (int)style);
            if (winter)
            {
                AddStyle("Rocky Snow", CommandSandbox.BaseTerrainStyle.RockySnow);
                AddStyle("Snowfield", CommandSandbox.BaseTerrainStyle.Snowfield);
            }
            else
            {
                AddStyle("Natural Earth", CommandSandbox.BaseTerrainStyle.NaturalEarth);
                AddStyle("Industrial", CommandSandbox.BaseTerrainStyle.Industrial);
                AddStyle("Steel Slate", CommandSandbox.BaseTerrainStyle.SteelSlate);
            }
            int index = baseTerrain.GetItemIndex((int)preferred);
            baseTerrain.Select(index < 0 ? 0 : index);
            snowFields.Visible = winter;
        }
        var initialStyle = (CommandSandbox.BaseTerrainStyle)newLevelTerrain.GetSelectedId();
        bool initialWinter = CommandSandbox.IsSnowy(initialStyle);
        climate.Select(initialWinter ? 1 : 0);
        PopulateClimate(initialWinter, initialStyle);
        var general = Section(form, "Map & terrain", expanded: true);
        Heading(general, "Layout", 15);
        var preset = new OptionButton();
        preset.AddItem("Open Plains", (int)ProceduralBattlefield.Layout.OpenPlains);
        preset.AddItem("River Divide", (int)ProceduralBattlefield.Layout.RiverDivide);
        preset.AddItem("Mountain Pass", (int)ProceduralBattlefield.Layout.MountainPass);
        preset.AddItem("Cliffs", (int)ProceduralBattlefield.Layout.Cliffs);
        general.AddChild(preset);
        var seedRow = new HBoxContainer();
        general.AddChild(seedRow);
        var seed = Number(seedRow, "Seed", 1, int.MinValue, int.MaxValue);
        seed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Button(seedRow, "Randomize", () => seed.Value = Random.Shared.Next());
        var size = Number(general, "Map width and depth", 256, ProceduralBattlefield.MinSize, ProceduralBattlefield.MaxSize, 4);
        var relief = Number(general, "Elevation (0 flat · 1 very gentle)", 0, 0, 24);
        relief.TooltipText = "Vertical strength of the hills and valleys on non-flat ground.";
        var flatCoverage = Percentage(general, "Flatness coverage", " of map",
            "Reserves broad flat areas before generating hills. Includes mandatory flat deployment ends, fortress and river landings. 100% flattens the base terrain, not separate cliffs.", initial: 65);
        var flat = Number(general, "Flat deployment ends (%) per side", 20, 12, 26);
        var liquidOptions = Section(form, "Liquid settings");
        var liquidCoverage = Percentage(liquidOptions, "Liquid coverage", " of map",
            "Target additional liquid area, independent of the River Divide preset. Zero disables additional bodies.", maximum: 25);
        var liquidSize = Percentage(liquidOptions, "Liquid body size", "",
            "Low values create smaller pools; high values create larger bodies at the same coverage target.", initial: 40);
        var liquidShape = Percentage(liquidOptions, "Liquid elongation", "",
            "0% rounded ponds; 50% elongated pools; 100% long, narrow river-like bodies.");
        Heading(liquidOptions, "Rounded ponds ← shape → narrow rivers", 13);
        var forestOptions = Section(form, "Forest settings");
        Heading(forestOptions, "Forest pattern", 15);
        var trees = new OptionButton();
        trees.AddItem("Scattered Groves", (int)ProceduralBattlefield.ForestPattern.Groves);
        trees.AddItem("Large Forest", (int)ProceduralBattlefield.ForestPattern.LargeForest);
        forestOptions.AddChild(trees);
        HSlider Percentage(VBoxContainer parent, string title, string suffix, string tooltip, int maximum = 100, int initial = 0)
        {
            var label = Heading(parent, $"{title} · {initial}%{suffix}", 15);
            var slider = new HSlider { MinValue = 0, MaxValue = maximum, Step = 1, Value = initial,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Scrollable = false, TooltipText = tooltip };
            parent.AddChild(slider);
            slider.ValueChanged += value => label.Text = $"{title} · {(int)value}%{suffix}";
            return slider;
        }
        var forest = Percentage(forestOptions, "Forest coverage", " of map",
            "Target total woodland coverage, including any dense forest.");
        var denseForest = Percentage(forestOptions, "Dense forest", " of forest",
            "Convert existing woodland into solid connected dense pockets, starting with the largest forest.");
        var rockOptions = Section(form, "Rock settings");
        var rock = Percentage(rockOptions, "Rock outcrop density", "",
            "Controls the frequency of the original large and medium outcrops, not exact map coverage.");
        var rockNoise = Percentage(rockOptions, "Small rock noise", "",
            "Adds independent scattered single rocks and small compact bundles across eligible land.");
        var rockFringe = Percentage(rockOptions, "Outcrop fringe", "",
            "Adds separate small bundles near large outcrops and single rocks further out, leaving gaps.");
        var riverOptions = new VBoxContainer();
        form.AddChild(riverOptions);
        var riverFields = Section(riverOptions, "River settings");
        var riverWidth = Number(riverFields, "River width", 16, 8, 40, 4);
        var meander = Number(riverFields, "River meander (%)", 45, 0, 75, 5);

        var cliffOptions = new VBoxContainer();
        form.AddChild(cliffOptions);
        var cliffFields = Section(cliffOptions, "Cliff settings");
        var cliffLabel = Heading(cliffFields, "Cliff density · 6", 15);
        var cliffDensity = new HSlider { MinValue = 0, MaxValue = TerrainCliff.MaxCliffs, Step = 1, Value = 6, Scrollable = false };
        cliffFields.AddChild(cliffDensity);
        cliffOptions.Hide();

        var previewPanel = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(Mathf.Min(220, dialogWidth * .30f), 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.05f
        };
        body.AddChild(previewPanel);
        // Ignore the texture's intrinsic size: fit a square preview into the
        // remaining space instead of pushing the footer below the viewport.
        var image = new TextureRect
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        previewPanel.AddChild(image);
        var statistics = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, Mathf.Clamp(dialogHeight * .23f, 75f, 190f)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        previewPanel.AddChild(statistics);
        var message = Heading(statistics, "", 15);
        message.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        message.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        ProceduralBattlefield.Candidate candidate = null;
        var buttons = new HBoxContainer();
        content.AddChild(buttons);
        Button generateButton = null;
        var previewButton = Button(buttons, "Preview", RefreshPreview);
        generateButton = Button(buttons, "Generate", Generate);
        var cancelButton = Button(buttons, "Cancel", dialog.QueueFree);
        // Footer is a sibling of the body, never part of either scroll area.
        foreach (var button in new[] { previewButton, generateButton, cancelButton })
        {
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            button.CustomMinimumSize = new Vector2(0, 36);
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
            cliffLabel.Text = $"Cliff density · {(int)value}";
            Invalidate();
        };
        climate.ItemSelected += _ =>
        {
            PopulateClimate(climate.GetSelectedId() == 1, (CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId());
            Invalidate();
        };
        baseTerrain.ItemSelected += _ => Invalidate();
        trees.ItemSelected += _ => Invalidate();
        foreach (var field in new[] { seed, size, relief, flat, riverWidth, meander })
            field.ValueChanged += _ => Invalidate();
        // Wire preview invalidation only after its captured controls are initialized.
        foreach (var slider in new[] { snow, flatCoverage, liquidCoverage, liquidSize, liquidShape, forest, denseForest, rock, rockNoise, rockFringe })
            slider.ValueChanged += _ => Invalidate();
        RefreshPreview();
        dialog.PopupCentered(new Vector2I(dialogWidth, dialogHeight));

        void Invalidate()
        {
            candidate = null;
            generateButton.Disabled = true;
            message.Text = "Settings changed. Select Preview to update the map.";
        }

        void RefreshPreview()
        {
            candidate = null;
            try
            {
                var settings = new ProceduralBattlefield.Settings((int)seed.Value, (int)size.Value,
                    (ProceduralBattlefield.Layout)preset.GetSelectedId(), (float)relief.Value, (float)forest.Value / 100f,
                    (ProceduralBattlefield.ForestPattern)trees.GetSelectedId(), (float)rock.Value / 100f, (int)riverWidth.Value,
                    (float)meander.Value / 100f, (float)flat.Value / 100f, !adapter.IsAutoBattler, (int)cliffDensity.Value,
                    (float)denseForest.Value / 100f, (float)rockNoise.Value / 100f, (float)rockFringe.Value / 100f,
                    (float)liquidCoverage.Value / 100f, (float)liquidSize.Value / 100f, (float)liquidShape.Value / 100f,
                    (float)flatCoverage.Value / 100f, (CommandSandbox.BaseTerrainStyle)baseTerrain.GetSelectedId(), (float)snow.Value / 100f);
                var result = ProceduralBattlefield.Generate(settings);
                ValidateGeneratedPaint(result);
                image.Texture = ImageTexture.CreateFromImage(result.Preview);
                candidate = result;
                float cellsAcross = result.Size / WorldPaint.CellSize;
                float mapCells = cellsAcross * cellsAcross;
                int regularCount = result.Paint.ForestCells.Count, denseCount = result.Paint.DenseForestCells.Count;
                int forestCount = regularCount + denseCount;
                float forestCoverage = forestCount / mapCells;
                float denseShare = forestCount == 0 ? 0f : denseCount / (float)forestCount;
                float rockCoverage = result.Paint.RockCells.Count / mapCells;
                message.Text = $"{result.Size} × {result.Size} · Seed {settings.Seed}\n" +
                    $"Flat base terrain samples ~{result.FlatBaseShare:P0} (target {settings.FlatCoverage:P0})\n" +
                    $"Forest {forestCoverage:P1} of map · Rock {rockCoverage:P1}\n" +
                    $"Dense {denseShare:P1} of forest ({denseCount / mapCells:P1} of map)\n" +
                    $"Regular {regularCount / mapCells:P1} of map";
                var liquids = result.Liquids;
                message.Text += $"\nLiquid {result.Paint.WaterCells.Count / mapCells:P1} of map · {liquids.Bodies} additional bodies";
                if (liquids.TargetCells > 0)
                {
                    message.Text += $" ({liquids.Cells / mapCells:P1} / {liquids.TargetCells / mapCells:P1} requested extra)";
                    if (liquids.Cells < liquids.TargetCells)
                        message.Text += "\nLiquid coverage limited by shape, available land or obstacle budget.";
                }
                var rockCounts = result.Rocks;
                message.Text += $"\nOutcrops {rockCounts.Cores}/{rockCounts.CoreTarget} · Small {rockCounts.Scatter}/{rockCounts.ScatterTarget} · Fringe {rockCounts.Fringe}/{rockCounts.FringeTarget}";
                if (rockCounts.Cores < rockCounts.CoreTarget || rockCounts.Scatter < rockCounts.ScatterTarget || rockCounts.Fringe < rockCounts.FringeTarget)
                    message.Text += "\nRock detail limited by available land or obstacle budget.";
                if (settings.Preset == ProceduralBattlefield.Layout.Cliffs)
                    message.Text += $"\nCliffs {result.Cliffs.Count} / {settings.CliffDensity} requested";
                if (settings.Preset == ProceduralBattlefield.Layout.RiverDivide)
                    message.Text += "\nUse Draw bridge in the Level Editor to add crossings.";
                if (forestCoverage + 0.0001f < settings.Forest)
                    message.Text += forestCount == WorldPaint.MaxPaintedCells
                        ? "\nForest coverage limited by the paint cell budget."
                        : "\nForest coverage limited by available land.";
                if (denseCount < Mathf.RoundToInt(forestCount * settings.DenseForest))
                    message.Text += "\nDense forest share limited by its obstacle budget.";
            }
            catch (Exception error)
            {
                image.Texture = null;
                message.Text = error.Message;
            }
            generateButton.Disabled = candidate == null;
        }

        void Generate()
        {
            if (candidate == null) return;
            var result = candidate;
            dialog.Hide();
            dialog.QueueFree();
            void OpenGenerated() => OpenMap(adapter, null, result);
            if (dirty) Confirm("Discard unsaved changes?", "Opening the generated map replaces this editing session.", OpenGenerated);
            else OpenGenerated();
        }
    }

    // =========================================================
    private static void ValidateGeneratedPaint(ProceduralBattlefield.Candidate candidate)
    {
        var root = new CommandSandbox { LevelSettings = new LevelDefinition { MapSize = candidate.Size } };
        try
        {
            var world = new WorldPaint { Data = candidate.Paint };
            root.AddChild(world);
            if (candidate.Paint.ForestCells.Count + candidate.Paint.DenseForestCells.Count > WorldPaint.MaxPaintedCells ||
                !WorldPaint.ValidDenseForest(new HashSet<Vector2I>(candidate.Paint.DenseForestCells)) ||
                !world.TryMerge(new HashSet<Vector2I>(candidate.Paint.RockCells),
                    new HashSet<Vector2I>(candidate.Paint.WaterCells), out _, out _))
                throw new InvalidOperationException("This terrain exceeds the world-paint budget. Reduce the river, forest or rock settings.");
        }
        finally { root.Free(); }
    }

    private void ApplyGeneratedTerrain(ProceduralBattlefield.Candidate candidate)
    {
        var terrain = map.GetNode<CommandTerrain>("Terrain");
        var before = (terrain.Elevation, paint.Data);
        var after = (candidate.Elevation, candidate.Paint);
        var cliffs = candidate.Cliffs.Select(cliff => new TerrainCliff
        {
            Name = "Cliff",
            Points = cliff.Points,
            Rise = cliff.Rise
        }).ToArray();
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
