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
        var body = new HBoxContainer();
        content.AddChild(body);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(286, 468),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        body.AddChild(scroll);
        var form = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(form);

        Heading(form, "Layout · Temperate", 16);
        var preset = new OptionButton();
        preset.AddItem("Open Plains", (int)ProceduralBattlefield.Layout.OpenPlains);
        preset.AddItem("River Divide", (int)ProceduralBattlefield.Layout.RiverDivide);
        preset.AddItem("Mountain Pass", (int)ProceduralBattlefield.Layout.MountainPass);
        preset.AddItem("Cliffs", (int)ProceduralBattlefield.Layout.Cliffs);
        form.AddChild(preset);
        var seedRow = new HBoxContainer();
        form.AddChild(seedRow);
        var seed = Number(seedRow, "Seed", 1, int.MinValue, int.MaxValue);
        seed.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        Button(seedRow, "Randomize", () => seed.Value = Random.Shared.Next());
        var size = Number(form, "Map width and depth", 256, ProceduralBattlefield.MinSize, ProceduralBattlefield.MaxSize, 4);
        var relief = Number(form, "Elevation (0 flat · 1 very gentle)", 0, 0, 24);
        Heading(form, "Forest pattern", 15);
        var trees = new OptionButton();
        trees.AddItem("Scattered Groves", (int)ProceduralBattlefield.ForestPattern.Groves);
        trees.AddItem("Large Forest", (int)ProceduralBattlefield.ForestPattern.LargeForest);
        form.AddChild(trees);
        HSlider Percentage(string title, string suffix, string tooltip)
        {
            var label = Heading(form, $"{title} · 0%{suffix}", 15);
            var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 1, Value = 0,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Scrollable = false, TooltipText = tooltip };
            form.AddChild(slider);
            slider.ValueChanged += value => label.Text = $"{title} · {(int)value}%{suffix}";
            return slider;
        }
        var forest = Percentage("Forest coverage", " of map",
            "Target total woodland coverage, including any dense forest.");
        var denseForest = Percentage("Dense forest", " of forest",
            "Convert existing woodland into solid connected dense pockets, starting with the largest forest.");
        var rock = Percentage("Rock outcrop density", "",
            "Controls the frequency of generated rock outcrops, not an exact map coverage target.");
        var flat = Number(form, "Flat deployment ends (%) per side", 20, 12, 26);
        var riverOptions = new VBoxContainer();
        form.AddChild(riverOptions);
        var riverWidth = Number(riverOptions, "River width", 16, 8, 40, 4);
        var meander = Number(riverOptions, "River meander (%)", 45, 0, 75, 5);

        var cliffOptions = new VBoxContainer();
        form.AddChild(cliffOptions);
        var cliffLabel = Heading(cliffOptions, "Cliff density · 6", 15);
        var cliffDensity = new HSlider { MinValue = 0, MaxValue = TerrainCliff.MaxCliffs, Step = 1, Value = 6 };
        cliffOptions.AddChild(cliffDensity);
        cliffOptions.Hide();

        var previewPanel = new VBoxContainer { CustomMinimumSize = new Vector2(310, 0) };
        body.AddChild(previewPanel);
        var image = new TextureRect { CustomMinimumSize = new Vector2(306, 306),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        previewPanel.AddChild(image);
        var message = Heading(previewPanel, "", 15);
        message.CustomMinimumSize = new Vector2(300, 0);
        message.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        ProceduralBattlefield.Candidate candidate = null;
        var buttons = new HBoxContainer();
        content.AddChild(buttons);
        Button generateButton = null;
        var previewButton = Button(buttons, "Preview", RefreshPreview);
        generateButton = Button(buttons, "Generate", Generate);
        var cancelButton = Button(buttons, "Cancel", dialog.QueueFree);
        foreach (var button in new[] { previewButton, generateButton, cancelButton })
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;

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
        trees.ItemSelected += _ => Invalidate();
        foreach (var field in new[] { seed, size, relief, flat, riverWidth, meander })
            field.ValueChanged += _ => Invalidate();
        // Wire preview invalidation only after its captured controls are initialized.
        foreach (var slider in new[] { forest, denseForest, rock })
            slider.ValueChanged += _ => Invalidate();
        RefreshPreview();
        dialog.PopupCentered();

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
                    (float)denseForest.Value / 100f);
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
                    $"Forest {forestCoverage:P1} of map · Rock {rockCoverage:P1}\n" +
                    $"Dense {denseShare:P1} of forest ({denseCount / mapCells:P1} of map)\n" +
                    $"Regular {regularCount / mapCells:P1} of map";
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
