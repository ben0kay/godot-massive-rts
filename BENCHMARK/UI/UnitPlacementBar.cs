// Displays shared placement cards for the Benchmark and AutoBattler Level Editor.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

// Presentation only: never use a palette group as a movement/combat permission.
internal sealed class UnitPaletteFilter
{
    private enum Category { All, Infantry, Cavalry, Vehicles, Tanks, Siege, Aircraft, Support, Other }
    private static readonly (Category Key, string Label, string Tint)[] Categories =
    {
        (Category.All, "All", "#a6b3c9"), (Category.Infantry, "Infantry", "#75bf96"),
        (Category.Cavalry, "Cavalry", "#dfaf73"), (Category.Vehicles, "Vehicles", "#74bbcd"),
        (Category.Tanks, "Tanks", "#88a4e1"), (Category.Siege, "Siege / Artillery", "#e09885"),
        (Category.Aircraft, "Aircraft", "#b9a0e6"), (Category.Support, "Support", "#d1be76"),
        (Category.Other, "Other", "#b1a6ab")
    };
    private static readonly Dictionary<string, Category> Roles = new(StringComparer.Ordinal)
    {
        [RuntimeUnitCatalog.CircleId] = Category.Infantry,
        [RuntimeUnitCatalog.SquareId] = Category.Infantry,
        [RuntimeUnitCatalog.AntiTankInfantryId] = Category.Infantry,
        [RuntimeUnitCatalog.TriangleId] = Category.Infantry,
        [RuntimeUnitCatalog.PentagonId] = Category.Infantry,
        [RuntimeUnitCatalog.LongTriangleId] = Category.Infantry,
        [RuntimeUnitCatalog.PikemanId] = Category.Infantry,
        [RuntimeUnitCatalog.ObliteratorId] = Category.Infantry,
        [RuntimeUnitCatalog.InterceptorId] = Category.Infantry,
        [RuntimeUnitCatalog.DiamondId] = Category.Cavalry,
        [RuntimeUnitCatalog.TankId] = Category.Tanks,
        [RuntimeUnitCatalog.LightTankId] = Category.Tanks,
        [RuntimeUnitCatalog.JackalId] = Category.Vehicles,
        [RuntimeUnitCatalog.StriderId] = Category.Vehicles,
        [RuntimeUnitCatalog.MonolithId] = Category.Vehicles,
        [RuntimeUnitCatalog.TankDestroyerId] = Category.Tanks,
        [RuntimeUnitCatalog.DreadnaughtId] = Category.Tanks,
        [RuntimeUnitCatalog.HexagonId] = Category.Siege,
        [RuntimeUnitCatalog.BreacherId] = Category.Siege,
        [RuntimeUnitCatalog.ChevronId] = Category.Siege,
        [RuntimeUnitCatalog.SiegeRamId] = Category.Siege,
        [RuntimeUnitCatalog.TwinRocketLauncherId] = Category.Siege,
        [RuntimeUnitCatalog.PrismLanceId] = Category.Vehicles,
        [RuntimeUnitCatalog.WorkerId] = Category.Support,
        [RuntimeUnitCatalog.RallyCommanderId] = Category.Support,
        [RuntimeUnitCatalog.MobileGeneratorId] = Category.Support
    };

    private static Category GroupFor(AuthoredUnit unit)
    {
        if (unit.Domain == UnitDomain.Air) return Category.Aircraft;
        if (Roles.TryGetValue(unit.Id, out var role)) return role;
        UnitTags tags = unit.Definition.Tags;
        if ((tags & UnitTags.Tank) != 0) return Category.Tanks;
        if ((tags & UnitTags.Support) != 0) return Category.Support;
        if ((tags & UnitTags.Vehicle) != 0) return Category.Vehicles;
        if ((tags & UnitTags.Infantry) != 0) return Category.Infantry;
        return Category.Other;
    }

    private readonly List<(AuthoredUnit Unit, Category Group, Button Card)> cards = new();
    private readonly Dictionary<Category, Button> filters = new();
    private readonly Action<int> layout;
    private Category current = Category.All;
    private Func<AuthoredUnit, bool> eligible = _ => true;

    private static Texture2D tagMask;

    internal UnitPaletteFilter(VBoxContainer parent, Action<int> layout, bool useTags = false)
    {
        this.layout = layout;
        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, useTags ? 22 : 36),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false
        };
        parent.AddChild(scroll);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        scroll.AddChild(row);
        var group = new ButtonGroup();
        foreach (var (key, label, tint) in Categories)
        {
            var category = key;
            var button = UIButtonFactory.Create(label, () =>
            {
                current = category;
                Refresh();
            }, UIButtonStyle.Compact);
            UIButtonFactory.ApplyDeploymentCompact(button);
            button.CustomMinimumSize = new Vector2(0, 24);
            button.AddThemeFontSizeOverride("font_size", 12);
            if (useTags) StyleTag(button, new Color(tint));
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.SetPressedNoSignal(category == Category.All);
            button.TooltipText = $"Browse {label} units (does not change active brush)";
            row.AddChild(button);
            filters.Add(category, button);
        }
    }

    // =========================================================
    // Stretch the middle only so the punched end stays the same width for every label.
    private static void StyleTag(Button button, Color tint)
    {
        if (tagMask == null)
        {
            const int size = 22;
            using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float fromMiddle = Mathf.Abs(y + .5f - size * .5f);
                float pointedEdge = Mathf.Max(0f, fromMiddle - 3f);
                float outline = Mathf.Clamp(x + 1f - pointedEdge, 0f, 1f);
                float hole = Mathf.Clamp(new Vector2(x + .5f - 11f, fromMiddle).Length() - 1.7f, 0f, 1f);
                image.SetPixel(x, y, new Color(1f, 1f, 1f, outline * hole));
            }
            tagMask = ImageTexture.CreateFromImage(image);
        }

        StyleBoxTexture Face(Color fill)
        {
            var box = new StyleBoxTexture
            {
                Texture = tagMask, ModulateColor = fill,
                ContentMarginLeft = 17, ContentMarginRight = 6,
                ContentMarginTop = 2, ContentMarginBottom = 2
            };
            box.SetTextureMargin(Side.Left, 15);
            box.SetTextureMargin(Side.Right, 2);
            box.SetTextureMargin(Side.Top, 10);
            box.SetTextureMargin(Side.Bottom, 10);
            return box;
        }

        button.CustomMinimumSize = new Vector2(0, 22);
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        button.AddThemeFontSizeOverride("font_size", 11);
        var navy = new Color("#172231");
        button.AddThemeStyleboxOverride("normal", Face(navy.Lerp(tint, .22f)));
        button.AddThemeStyleboxOverride("hover", Face(navy.Lerp(tint, .34f)));
        button.AddThemeStyleboxOverride("pressed", Face(navy.Lerp(tint, .53f)));
        button.AddThemeStyleboxOverride("hover_pressed", Face(navy.Lerp(tint, .58f)));
        button.AddThemeStyleboxOverride("disabled", Face(navy.Lerp(tint, .10f)));
        button.AddThemeColorOverride("font_color", tint.Lightened(.25f));
        button.AddThemeColorOverride("font_pressed_color", Colors.White);
    }

    internal void Add(AuthoredUnit unit, Button card) => cards.Add((unit, GroupFor(unit), card));

    // Apply existing mode eligibility first, then the visual category.
    // No selection callbacks, re-created cards, or changes to ButtonGroup.
    internal void Refresh(Func<AuthoredUnit, bool> allowed = null)
    {
        if (allowed != null) eligible = allowed;
        var counts = new Dictionary<Category, int>();
        int total = 0;
        foreach (var item in cards)
        {
            if (!eligible(item.Unit)) continue;
            total++;
            counts[item.Group] = counts.GetValueOrDefault(item.Group) + 1;
        }
        if (current != Category.All && !counts.ContainsKey(current)) current = Category.All;
        foreach (var (key, button) in filters)
        {
            int count = key == Category.All ? total : counts.GetValueOrDefault(key);
            button.Visible = key == Category.All || count > 0;
            button.SetPressedNoSignal(key == current);
            button.TooltipText = $"{count} eligible unit types · filter only; active brush unchanged";
        }
        int visible = 0;
        foreach (var item in cards)
        {
            bool show = eligible(item.Unit) && (current == Category.All || item.Group == current);
            item.Card.Visible = show;
            if (show) visible++;
        }
        layout(visible);
    }
}

internal partial class UnitPlacementBar : PanelContainer
{
    internal int BarHeight { get; private set; }
    internal event Action<byte> FactionSelected;
    private readonly List<UnitSilhouette> silhouettes = new();
    internal event Action<int> DefenseSelected;
    internal event Action<AuthoredUnit> UnitSelected;
    private Label heading;
    private Control unitCards, defenseCards;

    internal void ShowDefenses(bool enabled)
    {
        heading.Text = enabled ? "DEFENSE PLACEMENT" : "UNIT PLACEMENT";
        unitCards.Visible = !enabled;
        defenseCards.Visible = enabled;
    }

    internal void Build(RuntimeUnitCatalog catalog, RuntimeBuildingCatalog buildings, bool compact, Control brushControls, bool includeAircraft = false)
    {
        var shell = BuildShell(compact ? 188 : 194, compact);
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 12);
        shell.AddChild(columns);
        columns.AddChild(brushControls);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(body);
        heading = new Label { Text = "UNIT PLACEMENT" };
        heading.AddThemeFontSizeOverride("font_size", 14);
        heading.AddThemeColorOverride("font_color", new Color("#bde9ff"));
        var header = new HBoxContainer();
        header.AddChild(heading);
        if (!compact)
        {
            var group = new ButtonGroup();
            foreach (byte faction in Factions.DisplayOrder)
            {
                byte selectedFaction = faction;
                Color color = Factions.Color(faction);
                string name = Factions.Name(faction);
                var swatch = new Button { ToggleMode = true, ButtonGroup = group,
                    ButtonPressed = faction == Factions.Blue, CustomMinimumSize = new Vector2(27, 22),
                    TooltipText = name, AccessibilityName = $"Paint {name}" };
                var selected = UIButtonFactory.Box(color, Colors.White, 1);
                selected.SetBorderWidthAll(2);
                var focus = UIButtonFactory.Box(Colors.Transparent, Colors.White, 1);
                focus.DrawCenter = false;
                swatch.AddThemeStyleboxOverride("normal", UIButtonFactory.Box(color.Darkened(0.3f), color, 1));
                swatch.AddThemeStyleboxOverride("hover", UIButtonFactory.Box(color.Lightened(0.18f), Colors.White, 1));
                swatch.AddThemeStyleboxOverride("pressed", selected);
                swatch.AddThemeStyleboxOverride("hover_pressed", selected);
                swatch.AddThemeStyleboxOverride("focus", focus);
                swatch.Pressed += () =>
                {
                    foreach (var icon in silhouettes) icon.SetColor(color);
                    FactionSelected?.Invoke(selectedFaction);
                };
                header.AddChild(swatch);
            }
        }
        body.AddChild(header);
        var choices = catalog.Ground.Concat(includeAircraft ? catalog.Air : Array.Empty<RuntimeUnitEntry>()).ToArray();
        var unitPage = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(unitPage);
        GridContainer unitGrid = null;
        var filter = new UnitPaletteFilter(unitPage, count =>
            unitGrid.Columns = Math.Max(1, (count + 1) / 2));
        unitCards = unitPage;
        BuildCards(unitPage, choices.Length, (choices.Length + 1) / 2,
            i => choices[i].Name,
            i => choices[i].Domain == UnitDomain.Ground ? Stats(choices[i].Health, choices[i].Damage)
                : Stats(choices[i].Definition.Health, choices[i].Definition.Damage),
            (icon, i) => icon.SetCatalogueUnit(choices[i].Identity),
            i => UnitSelected?.Invoke(choices[i].Identity),
            configureCard: (card, i) => filter.Add(choices[i].Identity, card),
            tierFor: i => choices[i].Domain == UnitDomain.Ground ? choices[i].SizeTier : choices[i].Definition.SizeTier,
            configureGrid: grid => unitGrid = grid);
        filter.Refresh();
        int defenseCount = buildings?.Count ?? 0;
        defenseCards = BuildCards(body, defenseCount, defenseCount, i => buildings[i].Name,
            i => Stats(buildings[i].Health, (buildings[i].AttacksSoldiers || buildings[i].AirDefense.Enabled) ? buildings[i].Damage : 0f),
            (icon, i) => icon.SetDefense(buildings[i]), i => DefenseSelected?.Invoke(i));
        ShowDefenses(false);
    }

    internal VBoxContainer BuildShell(int height, bool compact = false)
    {
        BarHeight = height;
        AnchorTop = AnchorBottom = AnchorRight = 1;
        OffsetLeft = 12;
        OffsetRight = -12;
        OffsetTop = -BarHeight - 12;
        OffsetBottom = -12;
        AddThemeStyleboxOverride("panel", UIButtonFactory.Box(new Color("#091a2d"), new Color("#327fa3"), compact ? 6 : 10));
        var body = new VBoxContainer();
        AddChild(body);
        return body;
    }

    internal static HBoxContainer AddBrushSettings(VBoxContainer brushControls, Action<int> brush,
        Action<float> densityChanged, float density = 1f, bool inline = false)
    {
        var brushRow = new HBoxContainer();
        if (inline) brushRow.AddThemeConstantOverride("separation", 4);
        brushControls.AddChild(brushRow);
        if (!inline) brushRow.AddChild(new Label { Text = "Brush" });
        var brushes = new ButtonGroup();
        foreach (int size in new[] { 1, 3, 6, 10 })
        {
            var button = UIButtonFactory.Create($"{size}×{size}", () => brush(size), UIButtonStyle.Compact);
            if (inline) UIButtonFactory.ApplyDeploymentCompact(button, 38);
            button.ToggleMode = true;
            button.ButtonGroup = brushes;
            if (size == 1) button.SetPressedNoSignal(true);
            brushRow.AddChild(button);
        }
        var densityRow = new HBoxContainer();
        if (inline) brushRow.AddChild(densityRow);
        else brushControls.AddChild(densityRow);
        densityRow.AddThemeConstantOverride("separation", inline ? 5 : 8);
        var densityLabel = new Label { Text = "Density", VerticalAlignment = VerticalAlignment.Center };
        if (inline) densityLabel.AddThemeFontSizeOverride("font_size", 13);
        densityRow.AddChild(densityLabel);
        var spread = new HSlider { MinValue = 0, MaxValue = 3, Step = 0.1, Value = density,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(inline ? 64 : 0, 0) };
        densityRow.AddChild(spread);
        var valueLabel = new Label
        {
            Text = density == 0 ? "Touching" : $"{density:F1}×",
            CustomMinimumSize = new Vector2(inline ? 52 : 68, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (inline) valueLabel.AddThemeFontSizeOverride("font_size", 13);
        densityRow.AddChild(valueLabel);
        spread.ValueChanged += value =>
        {
            valueLabel.Text = value == 0 ? "Touching" : $"{value:F1}×";
            densityChanged((float)value);
        };
        return brushRow;
    }

    internal static string Stats(float hp, float damage) => $"HP {hp:0.#}   DMG {damage:0.#}";

    internal static Label AddTierNumber(Button card, float tier)
    {
        var tierNumber = new Label
        {
            Text = $"{tier:0.#}", TooltipText = $"Size tier {tier:0.#}", MouseFilter = MouseFilterEnum.Ignore
        };
        tierNumber.AddThemeFontSizeOverride("font_size", 10);
        tierNumber.AddThemeColorOverride("font_color", new Color("#b3cde0"));
        card.AddChild(tierNumber);
        tierNumber.SetAnchorsAndOffsetsPreset(LayoutPreset.TopRight, LayoutPresetMode.KeepSize, 4);
        return tierNumber;
    }

    internal Control BuildCards(VBoxContainer body, int count, int columns, Func<int, string> nameFor,
        Func<int, string> statsFor, Action<UnitSilhouette, int> setIcon, Action<int> select,
        ButtonGroup group = null, bool selectFirst = true, Action<Button, int> configureCard = null,
        Func<int, float> tierFor = null, Action<GridContainer> configureGrid = null)
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true,
            MouseForcePassScrollEvents = false };
        body.AddChild(scroll);
        var cards = new GridContainer { Columns = Math.Max(1, columns), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cards.AddThemeConstantOverride("h_separation", 5);
        cards.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(cards);
        configureGrid?.Invoke(cards);

        group ??= new ButtonGroup();
        var normal = UIButtonFactory.Box(new Color("#122d4a"), new Color("#326582"), 3);
        var hover = UIButtonFactory.Box(new Color("#174161"), new Color("#75cbe9"), 3);
        var pressed = UIButtonFactory.Box(new Color("#14506a"), new Color("#56e5ff"), 3);
        var focus = UIButtonFactory.Box(Colors.Transparent, new Color("#c4f3ff"), 3);
        focus.DrawCenter = false;
        for (int i = 0; i < count; i++)
        {
            int type = i;
            string title = nameFor(type);
            string stats = statsFor(type);
            var card = new Button { ToggleMode = true, ButtonGroup = group, ButtonPressed = selectFirst && i == 0,
                CustomMinimumSize = new Vector2(144, 46), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = stats == null ? title : $"{title}\n{stats} (base stats)",
                AccessibilityName = title };
            card.AddThemeStyleboxOverride("normal", normal);
            card.AddThemeStyleboxOverride("hover", hover);
            card.AddThemeStyleboxOverride("pressed", pressed);
            card.AddThemeStyleboxOverride("hover_pressed", pressed);
            card.AddThemeStyleboxOverride("focus", focus);
            cards.AddChild(card);
            var face = new HBoxContainer();
            face.MouseFilter = MouseFilterEnum.Ignore;
            face.AddThemeConstantOverride("separation", 5);
            card.AddChild(face);
            face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            face.OffsetTop = 2;
            face.OffsetLeft = 5;
            face.OffsetRight = -5;
            face.OffsetBottom = -2;
            if (setIcon != null)
            {
                var icon = new UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
                setIcon(icon, type);
                if (icon.CustomMinimumSize.X > 0)
                {
                    silhouettes.Add(icon);
                    face.AddChild(icon);
                }
                else icon.Free();
            }
            var details = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = BoxContainer.AlignmentMode.Center };
            details.AddThemeConstantOverride("separation", 0);
            face.AddChild(details);
            var name = new Label { Text = title,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart, MaxLinesVisible = 2,
                MouseFilter = MouseFilterEnum.Ignore };
            name.AddThemeFontSizeOverride("font_size", 12);
            name.AddThemeColorOverride("font_color", new Color("#d5efff"));
            if (tierFor == null) details.AddChild(name);
            else
            {
                var tierNumber = AddTierNumber(card, tierFor(type));
                var titleSpace = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
                titleSpace.AddThemeConstantOverride("margin_right", Mathf.CeilToInt(tierNumber.GetCombinedMinimumSize().X) + 3);
                details.AddChild(titleSpace);
                titleSpace.AddChild(name);
            }
            if (stats != null)
            {
                var values = new Label { Text = stats, MouseFilter = MouseFilterEnum.Ignore };
                values.AddThemeFontSizeOverride("font_size", 10);
                values.AddThemeColorOverride("font_color", new Color("#b3cde0"));
                details.AddChild(values);
            }
            configureCard?.Invoke(card, type);
            card.Pressed += () => select(type);
        }
        return scroll;
    }

    internal partial class UnitSilhouette : Control
    {
        private Vector2[] points = Array.Empty<Vector2>();

        private (bool Projectile, bool Shield, bool Minigun, int AntiAir)? defense;
        private Texture2D texture;
        private bool textureUsesFactionColor;
        private bool wall;
        private UnitDefinition previewUnit;
        private bool previewAircraft;
        private SubViewport previewViewport;
        private Func<Node3D, Aabb> buildPreview;
        private UnitDefinition renderedUnit;
        private bool renderedAircraft;
        private Node3D previewModel;
        private Color renderedTint;

        internal void SetCatalogueUnit(AuthoredUnit unit)
        {
            if (unit.Domain == UnitDomain.Air) SetAircraft(unit.Definition);
            else SetUnit(unit.Definition);
        }

        internal void SetUnit(UnitDefinition unit)
        {
            SetOutline(UnitOutline.FromDefinition(unit, UnitOutline.EffectiveSize(unit)));
            previewUnit = unit;
            previewAircraft = false;
            CustomMinimumSize = new Vector2(44, 0);
            if (IsInsideTree()) RefreshMeshThumbnail();
        }

        public override void _Ready()
        {
            VisibilityChanged += RequestVisibleFrame;
            RequestVisibleFrame();
        }

        internal void SetMeshPreview(Func<Node3D, Aabb> build)
        {
            buildPreview = build;
            CustomMinimumSize = new Vector2(44, 0);
        }

        private void RequestVisibleFrame()
        {
            if (!IsVisibleInTree()) return;
            if (previewViewport == null && buildPreview != null)
            {
                CreatePreviewModel();
                FramePreview(buildPreview(previewModel), -1f);
            }
            else if (previewViewport == null) RefreshMeshThumbnail();
            else previewViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }

        // Isolated, single-frame render. The viewport texture retains its last frame;
        // no continuous rendering or battlefield camera/light dependencies.
        private void RefreshMeshThumbnail()
        {
            if (previewUnit == null || !IsInsideTree()) return;
            if (previewViewport != null && renderedUnit == previewUnit && renderedAircraft == previewAircraft && renderedTint == tint) return;
            var visuals = UnitVisualConfig.Load();
            Mesh mesh = previewAircraft ? AirSquadronVisuals.AircraftMesh(previewUnit, visuals)
                : FacetedSoldierMeshes.CreatePlacementPreview(previewUnit, tint);
            if (mesh == null) return;
            CreatePreviewModel();
            if (previewAircraft)
            {
                var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseColors = true, Mesh = mesh, InstanceCount = 1 };
                batch.SetInstanceTransform(0, Transform3D.Identity);
                batch.SetInstanceColor(0, tint);
                previewModel.AddChild(new MultiMeshInstance3D { Multimesh = batch,
                    MaterialOverride = AirSquadronVisuals.AircraftMaterial(previewUnit, visuals) });
            }
            else previewModel.AddChild(new MeshInstance3D { Mesh = mesh });
            FramePreview(mesh.GetAabb(), previewAircraft ? 1f : -1f);
            renderedTint = tint;
            renderedUnit = previewUnit;
            renderedAircraft = previewAircraft;
        }

        private void CreatePreviewModel()
        {
            if (previewViewport == null)
            {
                previewViewport = new SubViewport
                {
                    Size = new Vector2I(96, 96), OwnWorld3D = true, TransparentBg = true,
                    RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
                    GuiDisableInput = true
                };
                AddChild(previewViewport);
                var frame = new TextureRect
                {
                    Texture = previewViewport.GetTexture(),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                AddChild(frame);
                frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            }
            if (previewModel != null)
            {
                previewViewport.RemoveChild(previewModel);
                previewModel.QueueFree();
            }
            previewModel = new Node3D();
            previewViewport.AddChild(previewModel);
        }

        private void FramePreview(Aabb bounds, float viewZ)
        {
            Vector3 center = bounds.Position + bounds.Size * 0.5f;
            float extent = Mathf.Max(0.1f, bounds.Size.Length());
            var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal,
                Size = extent * 1.12f, Near = 0.01f, Far = extent * 8f + 10f };
            previewModel.AddChild(camera);
            camera.Position = center + new Vector3(1f, 0.85f, viewZ).Normalized() * (extent * 2f + 1f);
            camera.LookAt(center, Vector3.Up);
            camera.MakeCurrent();
            var light = new DirectionalLight3D { RotationDegrees = new Vector3(-55f, -35f, 0f), LightEnergy = 1.2f };
            previewModel.AddChild(light);
            previewViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            QueueRedraw();
        }

        internal void SetTexture(Texture2D value, bool useFactionColor = false)
        {
            texture = value;
            textureUsesFactionColor = useFactionColor;
            CustomMinimumSize = new Vector2(28, 0);
            QueueRedraw();
        }

        internal void SetAircraft(UnitDefinition unit)
        {
            if (unit.AircraftIcon != null) SetTexture(unit.AircraftIcon, useFactionColor: true);
            else SetOutline(UnitOutline.FromDefinition(unit, UnitOutline.EffectiveSize(unit)));
            previewUnit = unit;
            previewAircraft = true;
            CustomMinimumSize = new Vector2(44, 0);
            if (IsInsideTree()) RefreshMeshThumbnail();
        }

        internal void SetWall()
        {
            wall = true;
            CustomMinimumSize = new Vector2(28, 0);
            QueueRedraw();
        }
        private Color tint = Factions.Color(Factions.Blue);

        internal void SetColor(Color color)
        {
            tint = color;
            if (IsInsideTree()) RefreshMeshThumbnail();
            QueueRedraw();
        }

        internal void SetDefense(BuildingStats stats)
        {
            if (stats.Weapon == TowerWeapon.None && !stats.ShieldEmitter.Enabled) SetWall();
            else SetDefense(stats.Weapon == TowerWeapon.Projectile, stats.ShieldEmitter.Enabled, stats.DirectProjectile, stats.AirDefense.Enabled ? stats.Model.AirSocketCount : 0);
        }

        internal void SetDefense(bool projectile, bool shield, bool minigun = false, int antiAir = 0)
        {
            defense = (projectile, shield, minigun, antiAir);
            CustomMinimumSize = new Vector2(28, 0);
        }

        internal void SetOutline(UnitOutline outline)
        {
            CustomMinimumSize = new Vector2(28, 0);
            points = new Vector2[outline.Sides];
            float extent = 0.001f;
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = outline.Vertex(i);
                extent = Mathf.Max(extent, Mathf.Max(Mathf.Abs(points[i].X), Mathf.Abs(points[i].Y)));
            }
            for (int i = 0; i < points.Length; i++) points[i] *= 11f / extent;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (previewViewport != null) return;
            Color edge = tint.Lerp(Colors.White, 0.58f);
            if (texture != null)
            {
                DrawTextureRect(texture, new Rect2(Size * 0.5f - Vector2.One * 11f, Vector2.One * 22f), false, textureUsesFactionColor ? tint : Colors.White);
                return;
            }
            if (wall)
            {
                Vector2 center = Size * 0.5f;
                var block = new Rect2(center - new Vector2(11, 7), new Vector2(22, 14));
                DrawRect(block, tint);
                DrawRect(block, edge, false, 1.2f);
                DrawLine(center - new Vector2(11, 2), center + new Vector2(11, -2), edge, 1.2f);
                return;
            }
            if (defense is { } stats)
            {
                Vector2 center = Size * 0.5f;
                var baseRect = new Rect2(center - new Vector2(12, 5), new Vector2(24, 17));
                DrawRect(baseRect, tint);
                DrawRect(baseRect, edge, false, 1.6f);
                if (stats.AntiAir > 0)
                {
                    int count = stats.AntiAir;
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 cell = count == 12 ? new Vector2((i % 4 - 1.5f) * 5f, (i / 4 - 1f) * 4f + 3f) : new Vector2(0, 3);
                        float w = count == 12 ? 3f : 12f;
                        DrawRect(new Rect2(center + cell - Vector2.One * w * 0.5f, Vector2.One * w), edge);
                    }
                }
                else if (stats.Shield)
                    DrawArc(center, 12, Mathf.Pi, Mathf.Tau, 16, edge, 2f, true);
                else if (stats.Minigun)
                {
                    DrawLine(center + new Vector2(-5, 3), center + new Vector2(-5, -8), edge, 4);
                    DrawLine(center + new Vector2(5, 3), center + new Vector2(5, -8), edge, 4);
                }
                else if (stats.Projectile)
                {
                    DrawLine(center + new Vector2(-4, 3), center + new Vector2(-4, -17), edge, 4);
                    DrawLine(center + new Vector2(4, 3), center + new Vector2(4, -17), edge, 4);
                }
                else DrawLine(center, center + new Vector2(0, -17), edge, 5);
                return;
            }
            if (points.Length < 3) return;
            var vertices = new Vector2[points.Length];
            for (int i = 0; i < vertices.Length; i++) vertices[i] = points[i] + Size * 0.5f;
            DrawColoredPolygon(vertices, tint);
            for (int i = 0; i < vertices.Length; i++)
                DrawLine(vertices[i], vertices[(i + 1) % vertices.Length], edge, 1.6f, true);
        }
    }
}
