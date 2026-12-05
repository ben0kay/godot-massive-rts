// Builds the saved-level picker and previews its authored data before opening the editor.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class LevelEditor
{
    private PanelContainer levelPicker;
    private BoxContainer levelPickerColumns;
    private TextureRect savedLevelImage;
    private Label savedLevelTitle, savedLevelIntelligence, savedArmyIntelligence;
    private VBoxContainer savedArmyPanel;
    private Button loadSelectedLevel;
    private LevelDefinition selectedLevel;
    private string selectedLevelOwner;

    // =========================================================
    private void BuildLevelPicker()
    {
        levelPicker = Panel(interfaceRoot, Control.LayoutPreset.FullRect, 0, 0, 0, 0);
        levelPicker.AnchorLeft = .045f;
        levelPicker.AnchorRight = .955f;
        levelPicker.AnchorTop = .10f;
        levelPicker.AnchorBottom = .90f;
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        levelPicker.AddChild(scroll);
        levelPickerColumns = new BoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        levelPickerColumns.AddThemeConstantOverride("separation", 20);
        scroll.AddChild(levelPickerColumns);
        void ResizePicker() => levelPickerColumns.Vertical = levelPicker.Size.X < 900f;
        levelPicker.Resized += ResizePicker;
        ResizePicker();
    }

    private void BuildLevelPickerPreview()
    {
        var preview = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        levelPickerColumns.AddChild(preview);
        savedLevelTitle = Heading(preview, "", 22);
        savedLevelTitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var backdrop = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        backdrop.AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("#101722"), new Color("#40586b"), 4));
        preview.AddChild(backdrop);
        savedLevelImage = new TextureRect
        {
            CustomMinimumSize = new Vector2(0, 210),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        backdrop.AddChild(savedLevelImage);
        var intelligence = new BoxContainer();
        intelligence.AddThemeConstantOverride("separation", 16);
        preview.AddChild(intelligence);
        savedLevelIntelligence = AddIntelligence("Map Intelligence", out _);
        savedArmyIntelligence = AddIntelligence("Army Intelligence", out savedArmyPanel);
        void ResizeIntelligence() => intelligence.Vertical = intelligence.Size.X < 480f;
        intelligence.Resized += ResizeIntelligence;
        ResizeIntelligence();

        Label AddIntelligence(string title, out VBoxContainer column)
        {
            column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            intelligence.AddChild(column);
            Heading(column, title, 18).AddThemeColorOverride("font_color", ProceduralAccent);
            var details = new ScrollContainer { CustomMinimumSize = new Vector2(0, 122),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            column.AddChild(details);
            var label = Heading(details, "", 15);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return label;
        }

        loadSelectedLevel = UIButtonFactory.Create("Load", () =>
        {
            if (selectedLevel != null) Open(selectedLevel, selectedLevelOwner);
        }, UIButtonStyle.Primary);
        preview.AddChild(loadSelectedLevel);
        ResetLevelPickerPreview();
    }

    private void ResetLevelPickerPreview()
    {
        selectedLevel = null;
        selectedLevelOwner = null;
        savedLevelImage.Texture = null;
        savedLevelTitle.Text = "Map Preview";
        savedLevelIntelligence.Text = "Select a saved level to preview it.";
        savedArmyIntelligence.Text = "";
        savedArmyPanel.Hide();
        loadSelectedLevel.Disabled = true;
    }

    // =========================================================
    private void PreviewSavedLevel(LevelDefinition level, string owner)
    {
        ResetLevelPickerPreview();
        startStatus.Text = "";
        savedLevelTitle.Text = level.MenuName;
        CommandSandbox saved = null;
        try
        {
            var adapter = LevelEditorMode.Supported.Single(entry => entry.CampaignId == owner);
            saved = adapter.Open(level, out var settings);
            var paint = saved.GetNodeOrNull<WorldPaint>("WorldPaint")?.Data ?? new WorldPaintData();
            var terrain = saved.GetNodeOrNull<CommandTerrain>("Terrain");
            var definition = TerrainCatalog.ForStyle(saved.BaseTerrain);
            var composition = (saved.TerrainLayers?.Snapshot() ?? default).Resolve(definition, definition.Climates);
            var layers = composition.Active ? new TerrainLayerMask(composition) : null;
            var autumn = new SeasonalFoliage(definition.Snowy ? 0f : paint.OakAutumnCoverage,
                paint.OakAutumnProgression, paint.OakColourVariation);
            var cliffs = new List<(Vector2[] Outline, Rect2 Bounds)>();
            var hills = new List<(Vector2 Center, float Radius, float Rise)>();
            if (terrain != null)
                foreach (Node child in terrain.GetChildren())
                {
                    if (child is TerrainHill hill && hill.Radius > 0f && hill.Rise > 0f)
                        hills.Add((ObstacleField.Xz(terrain.Transform * hill.Position), hill.Radius, hill.Rise));
                    if (child is not TerrainCliff cliff ||
                        !cliff.TryCompile(settings.MapSize * .5f, out var outline, out _)) continue;
                    var bounds = new Rect2(outline[0], Vector2.Zero);
                    foreach (var point in outline) bounds = bounds.Expand(point);
                    cliffs.Add((outline, bounds));
                }

            bool OnCliff(Vector2 point)
            {
                foreach (var cliff in cliffs)
                    if (cliff.Bounds.HasPoint(point) && Geometry2D.IsPointInPolygon(point, cliff.Outline)) return true;
                return false;
            }

            float Sample(float x, float z)
            {
                var point = new Vector2(x, z);
                var cell = (Vector2I)(point / TerrainHeightField.Spacing).Round();
                float height = terrain != null && terrain.Elevation.TryGetValue(cell, out float elevation) ? elevation : 0f;
                float hillHeight = 0f;
                foreach (var hill in hills)
                {
                    float weight = 1f - hill.Center.DistanceTo(point) / hill.Radius;
                    if (weight > 0f) hillHeight = Mathf.Max(hillHeight, hill.Rise * weight * weight * (3f - 2f * weight));
                }
                return height + hillHeight;
            }

            using var image = BattlefieldMapPreview.Render(settings.MapSize, 320, saved.BaseTerrain, paint, Sample,
                autumn, Mathf.Clamp(saved.SnowCoverage, 0f, 1f), layers, definition.Snowy, onCliff: cliffs.Count == 0 ? null : OnCliff);
            savedLevelImage.Texture = ImageTexture.CreateFromImage(image);

            ShowSavedArmy(saved);
            savedLevelIntelligence.Text = $"{settings.MapSize:0} × {settings.MapSize:0} · {definition.Name}\n" +
                BattlefieldMapPreview.Coverage(settings.MapSize, paint) +
                $"\nPainted cells · rock {paint.RockCells.Count:N0} · water {paint.WaterCells.Count:N0} · dense forest {paint.DenseForestCells.Count:N0}" +
                $"\nRoad cells {paint.RoadCells.Count:N0} · marsh cells {paint.MarshCells.Count:N0} · bridges {paint.Bridges.Count:N0}";
            selectedLevel = level;
            selectedLevelOwner = owner;
            loadSelectedLevel.Disabled = false;
        }
        catch (Exception error)
        {
            savedLevelIntelligence.Text = $"Could not preview this level. {error.Message}";
            // The editor's normal load path remains available if only preview rendering fails.
            selectedLevel = level;
            selectedLevelOwner = owner;
            loadSelectedLevel.Disabled = false;
        }
        finally { saved?.Free(); }
    }

    // =========================================================
    private void ShowSavedArmy(CommandSandbox saved)
    {
        var formations = saved.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren()
            .OfType<CommandUnitPlacement>().Where(group => group.Unit != null)
            .Select(group => (group.Faction, group.Unit.Id, Name: group.Unit.DisplayName, Count: group.SoldierCount))
            ?? Enumerable.Empty<(CommandUnitPlacement.Team Faction, string Id, string Name, int Count)>();
        if (saved.AutoBattlerRules is { } rules)
        {
            var flights = new[] { Factions.Red, Factions.Blue }.SelectMany(faction => aircraft.Select(unit =>
            {
                int painted = rules.ReadAircraftStarts(faction, unit.Id).Length;
                int count = painted > 0 ? painted : rules.ReadLegacyFlightCount(faction, unit.Id);
                return (Faction: (CommandUnitPlacement.Team)faction, unit.Id, Name: unit.DisplayName, Count: count);
            })).Where(flight => flight.Count > 0);
            formations = formations.Concat(flights);
        }

        var factions = formations.GroupBy(group => group.Faction)
            .OrderBy(faction => faction.Key == CommandUnitPlacement.Team.Red ? -1 : (int)faction.Key);
        var sections = new List<string>();
        foreach (var faction in factions)
        {
            string heading = $"{faction.Key} · {faction.Sum(group => group.Count):N0} units";
            var rows = faction.GroupBy(group => group.Id)
                .Select(type => (Name: type.First().Name, Count: type.Sum(group => group.Count)))
                .OrderByDescending(type => type.Count).ThenBy(type => type.Name)
                .Select(type => $"{type.Count:N0} × {type.Name}");
            sections.Add(heading + "\n" + string.Join("\n", rows));
        }
        savedArmyIntelligence.Text = string.Join("\n\n", sections);
        savedArmyPanel.Visible = sections.Count > 0;
    }

}
