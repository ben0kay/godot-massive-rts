// Edits draft unit resources, previews their geometry, and runs isolated benchmark tests.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Godot;

namespace MassiveRts;

public partial class RuntimeEntityEditor : Control
{
    private sealed record Draft(UnitDefinition Unit, string Path, byte[] Baseline, bool Aircraft)
    {
        public readonly Dictionary<PropertyInfo, object> Saved = new();
        public string[] SavedMounts { get; set; } = MountSnapshot(Unit);
        public bool Changed => Saved.Any(field => !Equals(field.Value, field.Key.GetValue(Unit))) ||
            !SavedMounts.SequenceEqual(MountSnapshot(Unit));
    }

    private static readonly PropertyInfo[] EditableFields = typeof(UnitDefinition).GetProperties()
        .Where(field => field.GetCustomAttribute<ExportAttribute>() != null && field.Name != nameof(UnitDefinition.Id)
            && field.Name != nameof(UnitDefinition.ArmourClass) && field.Name != nameof(UnitDefinition.Armour)
            && field.Name != nameof(UnitDefinition.RocketMounts)
            && !field.Name.StartsWith("TurretRocket", StringComparison.Ordinal)
            && field.Name != nameof(UnitDefinition.Projectile)).ToArray();

    private static bool IsWreckField(PropertyInfo field) =>
        field.Name is nameof(UnitDefinition.LeavesVisualWreck) or nameof(UnitDefinition.VisualWreckLifetime)
            or nameof(UnitDefinition.LeavesNavigationWreck) or nameof(UnitDefinition.BurningWreckEnabled) ||
        field.Name.StartsWith("Wreck", StringComparison.Ordinal);

    private static readonly PropertyInfo[] MountFields = typeof(RocketMount).GetProperties()
        .Where(field => field.GetCustomAttribute<ExportAttribute>() != null).ToArray();

    private static string[] MountSnapshot(UnitDefinition unit) =>
        (unit.RocketMounts ?? new()).Select(mount => mount == null ? "" : string.Join("|",
            MountFields.Select(field => field.GetValue(mount) is Resource resource
                ? resource.ResourcePath : field.GetValue(mount)?.ToString()))).ToArray();

    private readonly List<Draft> drafts = new();
    private readonly List<Button> unitOptions = new();
    private Button unitChoice;
    private PopupPanel unitPopup;
    private VBoxContainer unitList;
    private Mesh selectedMesh;
    private VBoxContainer editScreen, fields, unitPreviewDetails;
    private HBoxContainer entityPickerRow, unitTabs;
    private ScrollContainer inspectorScroll;
    private Label unitQuickStats, unitLodStatus;
    private string selectedUnitLodStatus;
    private OptionButton unitFactionChoice, unitLodChoice;
    private readonly List<Button> unitTabButtons = new();
    private enum UnitInspectorTab { General, Combat, Visuals, Advanced }
    private UnitInspectorTab unitTab;
    private byte previewUnitFaction = Factions.Blue;
    private UnitLodTier previewUnitQuality = UnitLodTier.Full;
    private SubViewportContainer testScreen;
    private SubViewport testViewport;
    private BenchmarkArena arena;
    private MeshInstance3D model, detectionRing, attackRing;
    private Node3D unitScaleTree;
    private Aabb unitScaleTreeBounds;
    private bool showUnitScaleTree = true;
    private Label detectionLabel;
    private HFlowContainer previewTags;
    private bool showDetection;
    private float detectionRadius, attackRadius;
    private Camera3D previewCamera;
    private Label status;
    private Draft current;
    private Button saveButton;
    private float yaw = 0.6f, pitch = -0.45f, zoom = 1f;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        if (!LevelEditorSave.CanWrite)
        {
            MenuLayout.Create(this, "Entity Editor", "Open GameEditor.tscn and press F6 in the Godot editor.");
            return;
        }

        SciFiUI.ApplyTheme(this);
        var background = new ColorRect
        {
            Color = SciFiUIConfig.Current.EnableSciFiEffects ? new Color("050e18") : UIMasterConfig.Current.Background,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(background);
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var margin = new MarginContainer();
        AddChild(margin);
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride("margin_" + edge, 12);
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", 5);
        margin.AddChild(body);
        var toolbar = new HBoxContainer();
        body.AddChild(toolbar);
        toolbar.AddThemeConstantOverride("separation", 8);
        toolbar.AddChild(UIButtonFactory.CreateSciFi("Game Editor", ReturnToHub, SciFiButtonStyle.Compact));
        toolbar.AddChild(UIButtonFactory.CreateSciFi("Inspect Entities", ShowEditor, SciFiButtonStyle.Compact));
        toolbar.AddChild(UIButtonFactory.CreateSciFi("Test Battlefield", OpenTest, SciFiButtonStyle.Primary));
        saveButton = UIButtonFactory.CreateSciFi("Save to Project", SaveCurrent, SciFiButtonStyle.Secondary);
        saveButton.Disabled = true;
        toolbar.AddChild(saveButton);
        foreach (var child in toolbar.GetChildren())
            if (child is Button button) button.CustomMinimumSize = new Vector2(0, 30);
        status = MenuLayout.Label("", muted: true);
        body.AddChild(status);

        editScreen = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(editScreen);
        var heading = MenuLayout.Label("Entity Editor");
        heading.AutowrapMode = TextServer.AutowrapMode.Off;
        heading.AddThemeFontSizeOverride("font_size", UIMasterConfig.Current.HeadingSize);
        if (SciFiUIConfig.Current.EnableSciFiEffects)
            heading.AddThemeColorOverride("font_color", SciFiUIConfig.Current.BorderColor);
        entityPickerRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        entityPickerRow.AddThemeConstantOverride("separation", 8);
        editScreen.AddChild(entityPickerRow);
        entityPickerRow.AddChild(heading);
        BuildUnitPicker();
        BuildSceneryPicker();
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 16);
        editScreen.AddChild(columns);
        var previewPanel = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = .8f };
        columns.AddChild(previewPanel);
        var (preview, world) = CreateViewport();
        previewPanel.AddChild(preview);
        SciFiUI.AttachFrame(preview, SciFiFrameStyle.Preview, showFill: false, extendGlow: false);
        SetupSceneryViewport(world);
        previewTags = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        previewPanel.AddChild(previewTags);
        foreach (var group in UnitTagPresentation.Groups)
        foreach (var tag in group.Tags)
            previewTags.AddChild(TacticalHudStyle.Label(UnitTagPresentation.Label(tag), 13, group.Colour));
        previewPanel.AddChild(MenuLayout.Label("Drag to rotate · Scroll to zoom", muted: true));
        var detection = detectionToggle = new CheckButton { Text = "Radii" };
        previewPanel.AddChild(detection);
        detectionLabel = MenuLayout.Label("", muted: true);
        previewPanel.AddChild(detectionLabel);
        BuildUnitPreviewDetails(previewPanel);
        detection.Toggled += enabled => { showDetection = enabled; RefreshDetection(); };
        preview.GuiInput += OrbitPreview;
        previewCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal };
        world.AddChild(previewCamera);
        previewCamera.MakeCurrent();
        model = new MeshInstance3D();
        world.AddChild(model);
        BuildUnitScaleTree(world);
        detectionRing = new MeshInstance3D { Visible = false, Position = Vector3.Up * 0.025f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        world.AddChild(detectionRing);
        attackRing = new MeshInstance3D { Visible = false, Position = Vector3.Up * 0.035f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        world.AddChild(attackRing);
        // Keep the shared inspector frame outside the scroll content so clearing
        // fields never deletes the decoration. Scroll horizontally only as a narrow-window fallback.
        var inspector = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.2f };
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            inspector.AddThemeConstantOverride("margin_" + edge, 10);
        columns.AddChild(inspector);
        SciFiUI.AttachFrame(inspector, SciFiFrameStyle.Panel, extendGlow: false);
        var inspectorBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        inspectorBody.AddThemeConstantOverride("separation", 6);
        inspector.AddChild(inspectorBody);
        BuildUnitTabs(inspectorBody);
        inspectorScroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto };
        inspectorBody.AddChild(inspectorScroll);
        fields = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(310, 0) };
        fields.AddThemeConstantOverride("separation", 4);
        inspectorScroll.AddChild(fields);

        (testScreen, testViewport) = CreateViewport();
        body.AddChild(testScreen);
        testScreen.Hide();
        try
        {
            var catalog = ResourceLoader.Load<UnitCatalog>(BenchmarkArena.UnitCatalogPath, cacheMode: ResourceLoader.CacheMode.IgnoreDeep);
            foreach (var entry in catalog.ReadRoster().All)
            {
                var source = entry.Definition;
                var copy = (UnitDefinition)source.Duplicate();
                copy.Domain = entry.Domain;
                var draft = new Draft(copy, source.ResourcePath,
                    File.ReadAllBytes(ProjectSettings.GlobalizePath(source.ResourcePath)), entry.Domain == UnitDomain.Air);
                draft.Unit.RocketMounts = new Godot.Collections.Array<RocketMount>(
                    source.RocketMounts.Select(mount => mount == null ? null : (RocketMount)mount.Duplicate()));
                foreach (var field in EditableFields) draft.Saved.Add(field, field.GetValue(draft.Unit));
                AddUnitOption(draft);
                drafts.Add(draft);
            }
            if (drafts.Count > 0) SelectUnit(0);
            else status.Text = "The unit catalogue is empty.";
        }
        catch (Exception error)
        {
            drafts.Clear();
            unitChoice.Disabled = true;
            status.Text = error.Message;
        }
    }

    private void BuildUnitPicker()
    {
        unitChoice = new Button
        {
            Text = "Choose unit ▾", Alignment = HorizontalAlignment.Left, ClipText = true,
            CustomMinimumSize = new Vector2(200f, 28f), SizeFlagsHorizontal = SizeFlags.ShrinkBegin, Disabled = true
        };
        entityPickerRow.AddChild(unitChoice);
        SciFiUI.StyleButton(unitChoice, SciFiButtonStyle.Compact);
        unitPopup = new PopupPanel();
        unitChoice.AddChild(unitPopup);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        unitPopup.AddChild(scroll);
        unitList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        scroll.AddChild(unitList);
        unitChoice.Pressed += () =>
        {
            var position = (Vector2I)(unitChoice.GetScreenPosition() + new Vector2(0f, unitChoice.Size.Y));
            int height = Math.Min(400, Mathf.CeilToInt(unitList.GetCombinedMinimumSize().Y) + 12);
            unitPopup.Popup(new Rect2I(position, new Vector2I((int)unitChoice.Size.X, height)));
            unitOptions[drafts.IndexOf(current)].GrabFocus();
        };
        unitPopup.MouseExited += RestoreSelectedMesh;
        unitPopup.PopupHide += RestoreSelectedMesh;
    }

    private void AddUnitOption(Draft draft)
    {
        int index = drafts.Count;
        var option = new Button { Text = draft.Unit.DisplayName, Alignment = HorizontalAlignment.Left, ClipText = true };
        unitList.AddChild(option);
        SciFiUI.StyleButton(option, SciFiButtonStyle.Compact);
        unitOptions.Add(option);
        option.MouseEntered += () => PreviewUnit(index);
        option.FocusEntered += () => PreviewUnit(index);
        option.Pressed += () =>
        {
            unitPopup.Hide();
            SelectUnit(index);
        };
    }

    private void PreviewUnit(int index)
    {
        var draft = drafts[index];
        if (draft == current)
        {
            RestoreSelectedMesh();
            return;
        }

        model.Mesh = PreviewMesh(draft);
        model.MaterialOverride = PreviewUnitMaterial(draft);
        ShowPreviewTags(draft.Unit.Tags);
        unitLodStatus.Text = "Hover preview · canonical mesh";
        UpdateUnitQuickStats(draft);
        detectionRing.Hide();
        attackRing.Hide();
        detectionLabel.Hide();
        FramePreview();
    }

    private void RestoreSelectedMesh()
    {
        if (selectedMesh == null || model.Mesh == selectedMesh) return;
        model.Mesh = selectedMesh;
        model.MaterialOverride = PreviewUnitMaterial(current);
        ShowPreviewTags(current.Unit.Tags);
        unitLodStatus.Text = selectedUnitLodStatus;
        UpdateUnitQuickStats(current);
        detectionRing.Visible = detectionRadius > 0f;
        attackRing.Visible = attackRadius > 0f;
        detectionLabel.Show();
        FramePreview();
    }

    private static (SubViewportContainer Container, SubViewport World) CreateViewport()
    {
        var container = new SubViewportContainer { Stretch = true, SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var world = new SubViewport { OwnWorld3D = true, Size = new Vector2I(960, 640),
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenVisible };
        container.AddChild(world);
        return (container, world);
    }

    private void BuildUnitTabs(VBoxContainer parent)
    {
        unitTabs = new HBoxContainer();
        unitTabs.AddThemeConstantOverride("separation", 6);
        parent.AddChild(unitTabs);
        foreach (var tab in Enum.GetValues<UnitInspectorTab>())
        {
            var button = UIButtonFactory.CreateSciFi(tab.ToString(), () =>
            {
                if (current == null || unitTab == tab) return;
                unitTab = tab;
                BuildUnitFields();
                inspectorScroll.ScrollVertical = 0;
                inspectorScroll.ScrollHorizontal = 0;
            }, SciFiButtonStyle.Compact);
            button.CustomMinimumSize = new Vector2(0, 28);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            unitTabs.AddChild(button);
            unitTabButtons.Add(button);
        }
        UpdateUnitTabs();
    }

    private void UpdateUnitTabs()
    {
        for (int i = 0; i < unitTabButtons.Count; i++)
            SciFiUI.StyleButton(unitTabButtons[i], i == (int)unitTab ? SciFiButtonStyle.Selected : SciFiButtonStyle.Compact);
    }

    private void BuildUnitPreviewDetails(VBoxContainer parent)
    {
        unitPreviewDetails = new VBoxContainer();
        unitPreviewDetails.AddThemeConstantOverride("separation", 4);
        parent.AddChild(unitPreviewDetails);
        var choices = new HBoxContainer();
        unitPreviewDetails.AddChild(choices);
        var factionCaption = MenuLayout.Label("Faction");
        factionCaption.AutowrapMode = TextServer.AutowrapMode.Off;
        choices.AddChild(factionCaption);
        unitFactionChoice = new OptionButton();
        unitFactionChoice.AddItem("Blue", Factions.Blue);
        unitFactionChoice.AddItem("Red", Factions.Red);
        unitFactionChoice.AddItem("Green", Factions.Green);
        choices.AddChild(unitFactionChoice);
        SciFiUI.StyleButton(unitFactionChoice, SciFiButtonStyle.Compact);
        var lodCaption = MenuLayout.Label("Mesh LOD");
        lodCaption.AutowrapMode = TextServer.AutowrapMode.Off;
        choices.AddChild(lodCaption);
        unitLodChoice = new OptionButton();
        unitLodChoice.AddItem("Full", (int)UnitLodTier.Full);
        unitLodChoice.AddItem("Reduced", (int)UnitLodTier.Reduced);
        unitLodChoice.AddItem("Minimal", (int)UnitLodTier.Minimal);
        choices.AddChild(unitLodChoice);
        SciFiUI.StyleButton(unitLodChoice, SciFiButtonStyle.Compact);
        var scaleTreeToggle = new CheckButton { Text = "Scale tree", ButtonPressed = showUnitScaleTree,
            TooltipText = "Show a fixed-size, full-detail battlefield pine beside the unit." };
        choices.AddChild(scaleTreeToggle);
        scaleTreeToggle.Toggled += enabled =>
        {
            showUnitScaleTree = enabled;
            FramePreview();
        };
        unitFactionChoice.ItemSelected += _ =>
        {
            previewUnitFaction = (byte)unitFactionChoice.GetSelectedId();
            if (current != null) RefreshPreview();
        };
        unitLodChoice.ItemSelected += _ =>
        {
            previewUnitQuality = (UnitLodTier)unitLodChoice.GetSelectedId();
            if (current != null) RefreshPreview();
        };
        unitLodStatus = MenuLayout.Label("", muted: true);
        unitPreviewDetails.AddChild(unitLodStatus);
        var statsPanel = new MarginContainer();
        foreach (string edge in new[] { "left", "right", "top", "bottom" })
            statsPanel.AddThemeConstantOverride("margin_" + edge, 6);
        unitPreviewDetails.AddChild(statsPanel);
        SciFiUI.AttachFrame(statsPanel, SciFiFrameStyle.Card, extendGlow: false);
        var stats = new VBoxContainer();
        statsPanel.AddChild(stats);
        stats.AddChild(MenuLayout.Label("Quick statistics"));
        unitQuickStats = MenuLayout.Label("", muted: true);
        stats.AddChild(unitQuickStats);
    }

    private void UpdateUnitQuickStats(Draft draft)
    {
        if (unitQuickStats == null || draft == null) return;
        var unit = draft.Unit;
        unitQuickStats.Text = $"HP {unit.Health:0.##}    ·    Damage {unit.Damage:0.##}    ·    Speed {unit.Speed:0.##} u/s\n"
            + $"Range {unit.Reach:0.##} u    ·    Battle Rating {unit.BattleRating:N0}    ·    Credits {unit.CreditPrice:N0}";
    }

    private void SelectUnit(int index)
    {
        if (index < 0 || index >= drafts.Count) return;
        bool changed = current != drafts[index];
        current = drafts[index];
        unitChoice.Text = current.Unit.DisplayName + " ▾";
        unitChoice.Disabled = false;
        if (changed)
        {
            previewUnitQuality = UnitLodTier.Full;
            unitLodChoice.Select(0);
        }
        unitFactionChoice.Disabled = current.Aircraft;
        unitLodChoice.Disabled = false;
        BuildUnitFields();
        if (changed)
        {
            inspectorScroll.ScrollVertical = 0;
            inspectorScroll.ScrollHorizontal = 0;
        }
        RefreshPreview();
        UpdateStatus();
    }

    private void BuildUnitFields()
    {
        if (current == null) return;
        ClearSceneryFields();
        UpdateUnitTabs();
        var draft = current;
        fields.AddChild(MenuLayout.Label(draft.Unit.Id, muted: true));

        if (unitTab == UnitInspectorTab.General)
        {
            AddUnitSection("Identity & classification");
            AddNamedFields(nameof(UnitDefinition.DisplayName), nameof(UnitDefinition.Role));
            foreach (var group in UnitTagPresentation.Groups)
            {
                var tagRow = UnitFieldRow();
                fields.AddChild(tagRow);
                var title = UnitFieldLabel(group.Name, 74);
                title.SizeFlagsHorizontal = SizeFlags.Fill;
                title.AddThemeColorOverride("font_color", group.Colour);
                tagRow.AddChild(title);
                var choices = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                tagRow.AddChild(choices);
                foreach (var tag in group.Tags)
                {
                    var check = new CheckBox { Text = UnitTagPresentation.Label(tag),
                        ButtonPressed = (draft.Unit.Tags & tag) != 0 };
                    choices.AddChild(check);
                    check.Toggled += enabled =>
                    {
                        draft.Unit.Tags = enabled ? draft.Unit.Tags | tag : draft.Unit.Tags & ~tag;
                        ShowPreviewTags(draft.Unit.Tags);
                        UpdateStatus();
                    };
                }
            }
            AddUnitSection("Economy");
            var ratingRow = UnitFieldRow();
            fields.AddChild(ratingRow);
            ratingRow.AddChild(UnitFieldLabel("Battle Rating"));
            var rating = Number(ratingRow, draft.Unit.BattleRating, 0, UnitDefinition.MaxBattleRating, 1);
            rating.ValueChanged += value => { draft.Unit.BattleRating = (int)value; UpdateStatus(); };
            BattleRatingControls.Add(fields, draft.Unit, rating, sciFi: true);
            var priceRow = UnitFieldRow();
            fields.AddChild(priceRow);
            priceRow.AddChild(UnitFieldLabel("Credit Price (per unit)"));
            var price = Number(priceRow, draft.Unit.CreditPrice, 0, EntityCreditPricing.Maximum, 1);
            price.ValueChanged += value => { draft.Unit.CreditPrice = (int)value; UpdateStatus(); };
            AddUnitSection("Physical dimensions");
            AddNamedFields(nameof(UnitDefinition.Shape), nameof(UnitDefinition.SizeTier), nameof(UnitDefinition.Width),
                nameof(UnitDefinition.Height), nameof(UnitDefinition.SizeMultiplier), nameof(UnitDefinition.FootprintRadius));
            AddUnitSection("Movement");
            AddNamedFields(nameof(UnitDefinition.Speed), nameof(UnitDefinition.UphillPenaltyPercent), nameof(UnitDefinition.TerrainTiltPercent), nameof(UnitDefinition.AccelerationSecondsOverride),
                nameof(UnitDefinition.TurnDegreesPerSecond));
        }
        else if (unitTab == UnitInspectorTab.Combat)
        {
            AddUnitSection("Health & defenses");
            AddNamedFields(nameof(UnitDefinition.Health), nameof(UnitDefinition.ChargeResistance), nameof(UnitDefinition.DamageResistancePercent));
            AddUnitSection("Primary attack & targeting");
            AddNamedFields(nameof(UnitDefinition.Style), nameof(UnitDefinition.DamageType), nameof(UnitDefinition.Damage),
                nameof(UnitDefinition.Interval), nameof(UnitDefinition.MagazineSize), nameof(UnitDefinition.MagazineReloadSeconds),
                nameof(UnitDefinition.Reach), nameof(UnitDefinition.AllowedTargets),
                nameof(UnitDefinition.PreferredTarget), nameof(UnitDefinition.StructureDetectionRange), nameof(UnitDefinition.MinimumFireRange),
                nameof(UnitDefinition.UnitDamagePercent), nameof(UnitDefinition.StructureDamagePercent), nameof(UnitDefinition.MeleeLungeDistance),
                nameof(UnitDefinition.MeleeFacingAngleDegrees), nameof(UnitDefinition.AimSpreadDegrees), nameof(UnitDefinition.ImpactDispersionRadius),
                nameof(UnitDefinition.ForestDeflectionChance), nameof(UnitDefinition.MeleeBonusTargetId), nameof(UnitDefinition.MeleeBonusMultiplier),
                nameof(UnitDefinition.DamageBonusTargetTag), nameof(UnitDefinition.DamageBonusTargetMultiplier), nameof(UnitDefinition.FirstHitMultiplier),
                nameof(UnitDefinition.CanTargetAircraft));
            AddUnitSection("Special abilities");
            if (!draft.Aircraft) fields.AddChild(MenuLayout.Label("Sustained beam: Damage is DPS; Interval is recharge after discharge. Beam visual style is a resource.", muted: true));
            foreach (var field in EditableFields)
                if (UnitFieldGroup(field.Name) == UnitInspectorTab.Combat && IsAbilityField(field.Name) && IsUnitFieldAvailable(draft, field))
                    AddField(draft, field);
            if (draft.Aircraft)
            {
                AddUnitSection("Aircraft combat");
                AddNamedFields(nameof(UnitDefinition.CanBombGround), nameof(UnitDefinition.BombProjectile));
            }
            AddMountFields(draft);
        }
        else if (unitTab == UnitInspectorTab.Visuals)
        {
            AddUnitSection("Appearance & feedback");
            foreach (var field in EditableFields)
                if (UnitFieldGroup(field.Name) == UnitInspectorTab.Visuals && !IsWreckField(field) && IsUnitFieldAvailable(draft, field))
                    AddField(draft, field);
            if (!draft.Aircraft)
            {
                AddUnitSection("Death & wreckage");
                foreach (var field in EditableFields)
                    if (IsWreckField(field) && IsUnitFieldAvailable(draft, field)) AddField(draft, field);
            }
            AddUnitSection("Shared effects");
            fields.AddChild(MenuLayout.Label("Effect style resources are authored in their owning definitions. Use Effects to preview the shared providers.", muted: true));
        }
        else
        {
            AddUnitSection("Specialized properties");
            foreach (var field in EditableFields)
                if (UnitFieldGroup(field.Name) == UnitInspectorTab.Advanced && IsUnitFieldAvailable(draft, field))
                    AddField(draft, field);
            fields.AddChild(MenuLayout.Label("Unsupported resource editors are omitted; their existing values are preserved.", muted: true));
        }

        void AddNamedFields(params string[] names)
        {
            foreach (string name in names)
            {
                var field = EditableFields.FirstOrDefault(item => item.Name == name);
                if (field != null && IsUnitFieldAvailable(draft, field)) AddField(draft, field);
            }
        }
    }

    private static bool IsAbilityField(string name) =>
        name.StartsWith("Cleave", StringComparison.Ordinal) || name.StartsWith("Shockwave", StringComparison.Ordinal)
        || name.StartsWith("Trample", StringComparison.Ordinal) || name.StartsWith("Shield", StringComparison.Ordinal)
        || name.StartsWith("Prism", StringComparison.Ordinal) && name != nameof(UnitDefinition.PrismFlashSeconds)
        || name.StartsWith("SustainedBeam", StringComparison.Ordinal) || name.StartsWith("BeamImpactSplash", StringComparison.Ordinal);

    // Explicit known groups plus an Advanced fallback retain future supported fields.
    private static UnitInspectorTab UnitFieldGroup(string name)
    {
        if (name is nameof(UnitDefinition.Id) or nameof(UnitDefinition.DisplayName) or nameof(UnitDefinition.Role)
            or nameof(UnitDefinition.Tags) or nameof(UnitDefinition.BattleRating) or nameof(UnitDefinition.CreditPrice)
            or nameof(UnitDefinition.Shape) or nameof(UnitDefinition.SizeTier) or nameof(UnitDefinition.Width)
            or nameof(UnitDefinition.Height) or nameof(UnitDefinition.SizeMultiplier) or nameof(UnitDefinition.FootprintRadius)
            or nameof(UnitDefinition.Speed) or nameof(UnitDefinition.UphillPenaltyPercent) or nameof(UnitDefinition.TerrainTiltPercent) or nameof(UnitDefinition.AccelerationSecondsOverride) or nameof(UnitDefinition.TurnDegreesPerSecond))
            return UnitInspectorTab.General;
        if (name is nameof(UnitDefinition.PulseOnAttack) or nameof(UnitDefinition.LeavesTreadMarks) or nameof(UnitDefinition.UseGroundAura)
            or nameof(UnitDefinition.EjectShellCasings) or nameof(UnitDefinition.ShellCasingScale)
            or nameof(UnitDefinition.PrismFlashSeconds) or nameof(UnitDefinition.LeavesVisualWreck)
            or nameof(UnitDefinition.VisualWreckLifetime) or nameof(UnitDefinition.LeavesNavigationWreck) or nameof(UnitDefinition.BurningWreckEnabled)
            || name.StartsWith("Wreck", StringComparison.Ordinal) || name.StartsWith("GroundAura", StringComparison.Ordinal)
            || name.StartsWith("RangedRecoil", StringComparison.Ordinal))
            return UnitInspectorTab.Visuals;
        if (IsAbilityField(name) || name is nameof(UnitDefinition.Health) or nameof(UnitDefinition.ChargeResistance)
            or nameof(UnitDefinition.DamageResistancePercent) or nameof(UnitDefinition.Style) or nameof(UnitDefinition.DamageType)
            or nameof(UnitDefinition.Damage) or nameof(UnitDefinition.Interval) or nameof(UnitDefinition.MagazineSize)
            or nameof(UnitDefinition.MagazineReloadSeconds) or nameof(UnitDefinition.Reach)
            or nameof(UnitDefinition.AllowedTargets) or nameof(UnitDefinition.PreferredTarget) or nameof(UnitDefinition.StructureDetectionRange)
            or nameof(UnitDefinition.MinimumFireRange) or nameof(UnitDefinition.UnitDamagePercent) or nameof(UnitDefinition.StructureDamagePercent)
            or nameof(UnitDefinition.MeleeLungeDistance) or nameof(UnitDefinition.MeleeFacingAngleDegrees) or nameof(UnitDefinition.AimSpreadDegrees)
            or nameof(UnitDefinition.ImpactDispersionRadius) or nameof(UnitDefinition.ForestDeflectionChance) or nameof(UnitDefinition.MeleeBonusTargetId)
            or nameof(UnitDefinition.MeleeBonusMultiplier) or nameof(UnitDefinition.DamageBonusTargetTag)
            or nameof(UnitDefinition.DamageBonusTargetMultiplier) or nameof(UnitDefinition.FirstHitMultiplier)
            or nameof(UnitDefinition.CanTargetAircraft) or nameof(UnitDefinition.CanBombGround) or nameof(UnitDefinition.BombProjectile))
            return UnitInspectorTab.Combat;
        return UnitInspectorTab.Advanced;
    }

    private static bool IsEditableUnitField(PropertyInfo field)
    {
        var type = field.PropertyType;
        return type == typeof(bool) || type == typeof(string) || type.IsEnum || type == typeof(int) || type == typeof(float)
            || type == typeof(Vector3) || type == typeof(Vector4) || type == typeof(ProjectileDefinition)
            || type == typeof(SustainedBeamStyle)
            || field.Name == nameof(UnitDefinition.DamageResistancePercent);
    }

    private static bool IsUnitFieldAvailable(Draft draft, PropertyInfo field)
    {
        if (!IsEditableUnitField(field) || field.Name == nameof(UnitDefinition.Domain)) return false;
        string name = field.Name;
        if (draft.Aircraft && (name.StartsWith("SustainedBeam", StringComparison.Ordinal) || name.StartsWith("BeamImpactSplash", StringComparison.Ordinal) ||
            name == nameof(UnitDefinition.TerrainTiltPercent))) return false;
        if (!draft.Aircraft && (name.StartsWith("Aircraft", StringComparison.Ordinal)
            || name is nameof(UnitDefinition.CanTargetAircraft) or nameof(UnitDefinition.CanBombGround) or nameof(UnitDefinition.BombProjectile))
            && name != nameof(UnitDefinition.CanTargetAircraft)) return false;
        bool dreadOnly = name.StartsWith("Turret", StringComparison.Ordinal) || name == nameof(UnitDefinition.HullLength)
            || name == nameof(UnitDefinition.UseLegacyMiniguns);
        if (dreadOnly && draft.Unit.Id != RuntimeUnitCatalog.DreadnaughtId) return false;
        if (name == nameof(UnitDefinition.Shape) && draft.Unit.Id == RuntimeUnitCatalog.DreadnaughtId) return false;
        // Do not hide currently authored non-default specialized properties solely
        // because their capability is disabled: owners may be preparing a new design.
        return true;
    }

    private void AddMountFields(Draft draft)
    {
        AddUnitSection("Weapon mounts");
        fields.AddChild(UIButtonFactory.CreateSciFi("Add independent mount", () =>
        {
            draft.Unit.RocketMounts.Add(new RocketMount { IndependentAim = true, ReplacePrimaryWeapon = true, Model = TurretModel.CompactCannon, Position = Vector3.Up * draft.Unit.Height * .5f });
            SelectUnit(drafts.IndexOf(draft));
        }, SciFiButtonStyle.Compact));
        for (int i = 0; i < draft.Unit.RocketMounts.Count; i++)
        {
            int index = i;
            RocketMount mount = draft.Unit.RocketMounts[i];
            if (mount == null) continue;
            fields.AddChild(UIButtonFactory.CreateSciFi($"Remove mount {i + 1}", () =>
            {
                draft.Unit.RocketMounts.RemoveAt(index);
                SelectUnit(drafts.IndexOf(draft));
            }, SciFiButtonStyle.Danger));
            foreach (var field in MountFields)
                AddField(draft, field, mount);
        }
    }

    private void AddField(Draft draft, PropertyInfo field, RocketMount mount = null)
    {
        if (!IsEditableUnitField(field)) return;
        object owner = (object)mount ?? draft.Unit;
        var label = Regex.Replace(field.Name, "(?<!^)([A-Z])", " $1");
        var row = UnitFieldRow();
        fields.AddChild(row);
        var title = UnitFieldLabel(label);
        row.AddChild(title);
        void Apply(object value)
        {
            field.SetValue(owner, value);
            if (mount != null || field.Name is nameof(UnitDefinition.Width) or nameof(UnitDefinition.Height) or nameof(UnitDefinition.Shape) or
                nameof(UnitDefinition.SizeMultiplier) or nameof(UnitDefinition.HullLength) or nameof(UnitDefinition.FootprintRadius))
                RefreshPreview();
            else if (showDetection) RefreshDetection();
            UpdateStatus();
        }
        object currentValue = field.GetValue(owner);
        if (currentValue is bool flag)
        {
            var check = new CheckBox { ButtonPressed = flag, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(check);
            check.Toggled += value => Apply(value);
        }
        else if (field.Name == nameof(UnitDefinition.DamageType))
        {
            var picker = new OptionButton { CustomMinimumSize = new Vector2(160, 0), ClipText = true,
                FitToLongestItem = false, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            bool unarmed = mount == null && draft.Unit.AllowedTargets == TargetCategory.None;
            picker.AddItem("None", 0);
            if (mount != null) picker.AddItem("Inherit", 8);
            foreach (var type in Enum.GetValues<WeaponDamageType>())
            {
                if (type == WeaponDamageType.None) continue;
                var icon = DamageTypePresentation.Icon(type);
                if (icon == null) picker.AddItem(type.ToString(), (int)type);
                else picker.AddIconItem(icon, type.ToString(), (int)type);
            }
            var projectile = mount?.Projectile ?? draft.Unit.Projectile;
            var fallback = mount != null || unarmed ? WeaponDamageType.None :
                draft.Unit.Style == AttackStyle.Melee ? WeaponDamageType.Melee :
                projectile?.ExplodesOnImpact == true ? WeaponDamageType.Kinetic : WeaponDamageType.Energy;
            int selected = mount != null && string.IsNullOrWhiteSpace(currentValue as string)
                ? 8 : new DamageRules().DamageType(currentValue as string, fallback);
            picker.Select(picker.GetItemIndex(selected));
            row.AddChild(picker);
            SciFiUI.StyleButton(picker, SciFiButtonStyle.Compact);
            picker.ItemSelected += index =>
            {
                int id = picker.GetItemId((int)index);
                Apply(id == 8 && mount != null ? "" : ((WeaponDamageType)id).ToString());
            };
        }
        else if (currentValue is string text)
        {
            var input = new LineEdit { Text = text, CustomMinimumSize = new Vector2(160, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(input);
            input.TextChanged += value => Apply(value);
        }
        else if (field.PropertyType.IsEnum)
        {
            var picker = new OptionButton { CustomMinimumSize = new Vector2(160, 0), ClipText = true,
                FitToLongestItem = false, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            foreach (var value in Enum.GetValues(field.PropertyType))
            {
                if (value is UnitShape.Dreadnaught) continue;
                int id = Convert.ToInt32(value);
                picker.AddItem(value.ToString(), id);
            }
            picker.Select(picker.GetItemIndex(Convert.ToInt32(currentValue)));
            row.AddChild(picker);
            SciFiUI.StyleButton(picker, SciFiButtonStyle.Compact);
            picker.ItemSelected += index => Apply(Enum.ToObject(field.PropertyType, picker.GetItemId((int)index)));
        }
        else if (field.PropertyType == typeof(SustainedBeamStyle))
        {
            var path = new LineEdit { Text = (currentValue as Resource)?.ResourcePath ?? "",
                PlaceholderText = "Default beam appearance", CustomMinimumSize = new Vector2(160, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(path);
            path.TextSubmitted += value =>
            {
                SustainedBeamStyle style = string.IsNullOrWhiteSpace(value) ? null :
                    ResourceLoader.Load<SustainedBeamStyle>(value.Trim());
                if (style == null && !string.IsNullOrWhiteSpace(value)) status.Text = "Enter a valid beam style resource path.";
                else Apply(style);
            };
        }
        else if (field.PropertyType == typeof(ProjectileDefinition))
        {
            var path = new LineEdit { Text = (currentValue as Resource)?.ResourcePath ?? "",
                PlaceholderText = "Inherit unit projectile", CustomMinimumSize = new Vector2(160, 0),
                SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            row.AddChild(path);
            path.TextSubmitted += value =>
            {
                ProjectileDefinition projectile = string.IsNullOrWhiteSpace(value) ? null :
                    ResourceLoader.Load<ProjectileDefinition>(value.Trim());
                if (projectile == null && !string.IsNullOrWhiteSpace(value))
                    status.Text = "Enter a valid projectile resource path.";
                else Apply(projectile);
            };
        }
        else if (field.Name == nameof(UnitDefinition.DamageResistancePercent))
        {
            fields.RemoveChild(row);
            row.QueueFree();
            AddUnitSection("Damage resistances & vulnerabilities");
            fields.AddChild(UIButtonFactory.CreateSciFi("Reset all resistances", () =>
            {
                Apply(Array.Empty<float>());
                SelectUnit(drafts.IndexOf(draft));
            }, SciFiButtonStyle.Compact));
            foreach (var type in Enum.GetValues<WeaponDamageType>())
            {
                if (type == WeaponDamageType.None) continue;
                var resistanceRow = UnitFieldRow();
                fields.AddChild(resistanceRow);
                // Texture size must not dictate the row height or consume label space.
                var icon = DamageTypePresentation.Icon(type);
                resistanceRow.AddChild(new TextureRect
                {
                    Texture = icon, CustomMinimumSize = new Vector2(24, 24),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    SizeFlagsVertical = SizeFlags.ShrinkCenter
                });
                var typeLabel = UnitFieldLabel(type.ToString(), 84);
                typeLabel.AutowrapMode = TextServer.AutowrapMode.Off;
                typeLabel.AddThemeColorOverride("font_color", DamageTypePresentation.Colour(type));
                resistanceRow.AddChild(typeLabel);
                var input = Number(resistanceRow, new DamageResistances(draft.Unit.DamageResistancePercent).Modifier((int)type), -100, 200, .1);
                input.Suffix = "%";
                input.ValueChanged += value =>
                {
                    var updated = new float[7];
                    var old = draft.Unit.DamageResistancePercent;
                    if (old != null) Array.Copy(old, updated, Math.Min(old.Length, updated.Length));
                    updated[(int)type - 1] = (float)value;
                    Apply(updated);
                };
                var reset = UIButtonFactory.CreateSciFi("Reset", () => input.Value = 0, SciFiButtonStyle.Compact);
                reset.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                resistanceRow.AddChild(reset);
            }
        }
        else if (currentValue is Vector3 position)
        {
            // Give the axes their own compact rows instead of squeezing three
            // spin boxes and a long property caption into a single line.
            string[] axes = { "X", "Y", "Z" };
            for (int axis = 0; axis < 3; axis++)
            {
                int component = axis;
                var axisRow = UnitFieldRow();
                fields.AddChild(axisRow);
                axisRow.AddChild(UnitFieldLabel($"    {axes[axis]}"));
                var number = Number(axisRow, position[axis], -100, 100, .001);
                number.ValueChanged += value =>
                {
                    var updatedPosition = (Vector3)field.GetValue(owner);
                    updatedPosition[component] = (float)value;
                    Apply(updatedPosition);
                };
            }
        }
        else if (currentValue is Vector4 vector)
        {
            fields.RemoveChild(row);
            row.QueueFree();
            string[] mounts = { "Front left", "Front right", "Rear left", "Rear right" };
            for (int channel = 0; channel < 4; channel++)
            {
                int component = channel;
                var mountRow = UnitFieldRow();
                fields.AddChild(mountRow);
                var mountLabel = UnitFieldLabel($"{label} · {mounts[channel]}");
                mountRow.AddChild(mountLabel);
                var number = Number(mountRow, vector[channel], 0, 100, 0.1);
                number.ValueChanged += value =>
                {
                    var ranges = (Vector4)field.GetValue(draft.Unit);
                    ranges[component] = (float)value;
                    Apply(ranges);
                };
            }
        }
        else if (currentValue is int or float)
        {
            bool integer = currentValue is int;
            double value = Convert.ToDouble(currentValue);
            bool terrainTilt = mount == null && field.Name == nameof(UnitDefinition.TerrainTiltPercent);
            var number = terrainTilt
                ? Number(row, double.IsFinite(value) ? Math.Clamp(value, 0d, 100d) : 100d, 0, 100, 1)
                : Number(row, value, Math.Min(mount == null ? -1 : -360, value), Math.Max(1000000, value), integer ? 1 : 0.001);
            if (terrainTilt)
            {
                number.Suffix = "%";
                number.TooltipText = "Percentage of the usual visual terrain tilt. 100% is unchanged; 0% remains upright. Does not change movement or combat.";
            }
            number.ValueChanged += edited => Apply(integer ? (object)(int)edited : (float)edited);
        }
    }

    // =========================================================
    // Compact inspector rows use a real caption width and centered controls.
    // Long captions wrap at words, not individual characters.
    private static HBoxContainer UnitFieldRow()
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        return row;
    }

    private static Label UnitFieldLabel(string text, float minimumWidth = 130)
    {
        var label = MenuLayout.Label(text);
        label.AutowrapMode = TextServer.AutowrapMode.Word;
        label.CustomMinimumSize = new Vector2(minimumWidth, 0);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return label;
    }

    private void AddUnitSection(string text)
    {
        var section = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        section.AddThemeConstantOverride("margin_left", 8);
        section.AddThemeConstantOverride("margin_right", 8);
        section.AddThemeConstantOverride("margin_top", 3);
        section.AddThemeConstantOverride("margin_bottom", 3);
        fields.AddChild(section);
        SciFiUI.AttachFrame(section, SciFiFrameStyle.Header, extendGlow: false);
        var label = MenuLayout.Label(text);
        label.AddThemeFontSizeOverride("font_size", UIMasterConfig.Current.TextSize + 2);
        if (SciFiUIConfig.Current.EnableSciFiEffects)
            label.AddThemeColorOverride("font_color", SciFiUIConfig.Current.BorderColor);
        section.AddChild(label);
    }

    private static SpinBox Number(Control parent, double value, double min, double max, double step)
    {
        var number = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = value,
            CustomMinimumSize = new Vector2(120, 0),
            SizeFlagsVertical = SizeFlags.ShrinkCenter };
        parent.AddChild(number);
        return number;
    }

    private Mesh PreviewMesh(Draft draft) => draft.Aircraft
        ? AirSquadronVisuals.AircraftMesh(draft.Unit, UnitVisualConfig.Load())
        : FacetedSoldierMeshes.CreatePlacementPreview(draft.Unit, ArmyRenderer.FactionColor(previewUnitFaction));

    private static Material PreviewUnitMaterial(Draft draft) => draft.Aircraft
        ? AirSquadronVisuals.AircraftMaterial(draft.Unit, UnitVisualConfig.Load()) : null;

    private void ShowPreviewTags(UnitTags tags)
    {
        int index = 0;
        foreach (var group in UnitTagPresentation.Groups)
        foreach (var tag in group.Tags)
            previewTags.GetChild<Label>(index++).Visible = (tags & tag) != 0;
        previewTags.Visible = tags != UnitTags.None;
    }

    private void RefreshPreview()
    {
        selectedMesh = PreviewMesh(current);
        unitLodStatus.Text = "LOD0 · canonical preview";
        if (current.Aircraft && previewUnitQuality != UnitLodTier.Full)
        {
            var assets = AirSquadronVisuals.AircraftLodAssets(current.Unit, UnitVisualConfig.Load(), selectedMesh);
            var actual = assets?.Effective(previewUnitQuality) ?? UnitLodTier.Full;
            selectedMesh = assets?.Resolve(actual, selectedMesh) ?? selectedMesh;
            unitLodStatus.Text = actual == previewUnitQuality ? $"LOD{(int)actual} · authored aircraft mesh"
                : $"Requested LOD{(int)previewUnitQuality} unavailable · showing LOD{(int)actual}";
        }
        else if (!current.Aircraft && previewUnitQuality != UnitLodTier.Full)
        {
            try
            {
                var compiled = DraftCatalog().Compile(1f);
                if (compiled.TryResolve(current.Unit.Id, out byte id))
                {
                    var assets = UnitLodMeshes.For(compiled[id], compiled.Definition(id), selectedMesh, includeIndependent: true);
                    var actual = assets?.Effective(previewUnitQuality) ?? UnitLodTier.Full;
                    selectedMesh = assets?.Resolve(actual, selectedMesh) ?? selectedMesh;
                    unitLodStatus.Text = actual == previewUnitQuality ? $"LOD{(int)actual} · authored mesh"
                        : $"Requested LOD{(int)previewUnitQuality} unavailable · showing LOD{(int)actual}";
                }
            }
            catch (Exception)
            {
                unitLodStatus.Text = "LOD preview requires a valid draft · showing canonical mesh";
            }
        }
        selectedUnitLodStatus = unitLodStatus.Text;
        model.Mesh = selectedMesh;
        model.MaterialOverride = PreviewUnitMaterial(current);
        ShowPreviewTags(current.Unit.Tags);
        UpdateUnitQuickStats(current);
        RefreshDetection();
    }

    private void RefreshDetection()
    {
        detectionRadius = attackRadius = 0f;
        detectionRing.Visible = attackRing.Visible = false;
        detectionLabel.Text = "";
        if (showDetection && current != null)
        {
            try
            {
                var compiled = DraftCatalog().Compile(1f);
                if (compiled.TryResolve(current.Unit.Id, out byte id))
                {
                    ref readonly var stats = ref compiled[id];
                    float cellSize = new BenchmarkConfig().CellSize;
                    detectionRadius = !stats.TargetsUnits ? 0f : stats.Ranged ? stats.Reach :
                        Mathf.Max(cellSize * 2f, stats.MeleeDetectionReach + compiled.MaxFootprint);
                    attackRadius = stats.TargetsUnits && stats.Ranged ? stats.Reach : 0f;
                    detectionLabel.Text = attackRadius > 0f
                        ? $"Cyan: detection {detectionRadius:0.##} u · Amber dashes: attack {attackRadius:0.##} u"
                        : $"Cyan: local detection {detectionRadius:0.##} u";
                    DrawRadius(detectionRing, detectionRadius, new Color(0.34f, 0.82f, 1f), false);
                    DrawRadius(attackRing, attackRadius, new Color(1f, 0.67f, 0.24f), true);
                }
            }
            catch (Exception)
            {
                detectionLabel.Text = "Detection preview requires a valid unit draft.";
            }
        }
        FramePreview();
    }

    private static void DrawRadius(MeshInstance3D ring, float radius, Color color, bool dashed)
    {
        if (radius <= 0f) return;
        using var lines = new SurfaceTool();
        lines.Begin(Mesh.PrimitiveType.Lines);
        lines.SetMaterial(new StandardMaterial3D
        {
            AlbedoColor = color, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        });
        for (int i = 0; i < 64; i += dashed ? 2 : 1)
        {
            Point(i);
            Point(i + 1);
        }
        ring.Mesh = lines.Commit();
        ring.Visible = true;

        void Point(int i)
        {
            float angle = Mathf.Tau * i / 64f;
            lines.AddVertex(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
        }
    }

    private void OrbitPreview(InputEvent input)
    {
        if (input is InputEventMouseMotion motion && (motion.ButtonMask & MouseButtonMask.Left) != 0)
        {
            yaw -= motion.Relative.X * 0.012f;
            pitch = Mathf.Clamp(pitch - motion.Relative.Y * 0.012f, -1.45f, 1.45f);
        }
        else if ((showScenery || showDefenses || showEffects) && input is InputEventMouseMotion pan && (pan.ButtonMask & MouseButtonMask.Middle) != 0)
        {
            float scale = previewCamera.Size / Mathf.Max(1f, previewCamera.GetViewport().GetVisibleRect().Size.Y);
            sceneryPan += (-previewCamera.GlobalBasis.X * pan.Relative.X + previewCamera.GlobalBasis.Y * pan.Relative.Y) * scale;
        }
        else if (input is InputEventMouseButton { Pressed: true } scroll &&
            scroll.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            zoom = Mathf.Clamp(zoom * (scroll.ButtonIndex == MouseButton.WheelUp ? 0.9f : 1.1f), 0.3f, 4f);
        else return;
        FramePreview();
        ((SubViewportContainer)previewCamera.GetViewport().GetParent()).AcceptEvent();
    }

    // Editor-only reference: reuse the production pine crown/trunk meshes,
    // instance colors, and a fixed normal-woodland sample. Never scale it to the unit.
    private void BuildUnitScaleTree(SubViewport world)
    {
        int variant = SceneryCatalog.Variant(SceneryCatalog.Pine);
        if (variant < 0) return;
        var crown = ForestCover.VariantMesh(variant, 0);
        var trunk = ForestCover.VariantTrunk(variant, 0);
        if (crown == null || trunk == null) return;

        const uint seed = 0x8080u;
        uint shape = TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(seed));
        var dimensions = SceneryCatalog.Appearance(variant).Sample(seed, shape, false);
        unitScaleTree = new Node3D { Visible = false };
        world.AddChild(unitScaleTree);
        // Dedicated preview light and render layer keep the unit's existing lighting unchanged.
        const uint treeLayer = 1u << 1;
        unitScaleTree.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-55, -35, 0), LightEnergy = 2.1f,
            LightCullMask = treeLayer
        });
        var crownBounds = AddPart(crown, dimensions.CrownScale, dimensions.CrownY,
            SceneryCatalog.Tree(variant).Palette.Sample(seed, shape, default));
        var trunkBounds = AddPart(trunk, dimensions.TrunkScale, dimensions.TrunkY, Colors.White);
        unitScaleTreeBounds = crownBounds.Merge(trunkBounds);

        Aabb AddPart(Mesh mesh, Vector3 scale, float y, Color tint)
        {
            var instance = MakeInstance(mesh);
            var offset = Vector3.Up * y;
            instance.SetInstanceTransform(0, new Transform3D(Basis.FromScale(scale), offset));
            instance.SetInstanceColor(0, tint);
            unitScaleTree.AddChild(new MultiMeshInstance3D
            {
                Multimesh = instance, Layers = treeLayer,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            var bounds = mesh.GetAabb();
            return new Aabb(bounds.Position * scale + offset, bounds.Size * scale);
        }
    }

    private void FramePreview()
    {
        bool catalogPreview = showScenery || showDefenses || showEffects;
        bool treeVisible = !catalogPreview && showUnitScaleTree && model.Mesh != null && unitScaleTree != null;
        if (unitScaleTree != null) unitScaleTree.Visible = treeVisible;
        if (model.Mesh == null && !catalogPreview) return;
        float extent = catalogPreview ? sceneryExtent : Mathf.Max(.1f, model.Mesh.GetAabb().Size.Length());
        Vector3 target = catalogPreview ? sceneryTarget + sceneryPan : Vector3.Zero;
        if (treeVisible)
        {
            // Keep the reference on camera-right as the user orbits. Align
            // its foot with the displayed unit's base; keep its size fixed.
            var unitBounds = model.Mesh.GetAabb();
            var unitCenter = unitBounds.Position + unitBounds.Size * .5f;
            var treeCenter = unitScaleTreeBounds.Position + unitScaleTreeBounds.Size * .5f;
            var right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            float unitHalf = (Mathf.Abs(right.X) * unitBounds.Size.X + Mathf.Abs(right.Z) * unitBounds.Size.Z) * .5f;
            float treeHalf = (Mathf.Abs(right.X) * unitScaleTreeBounds.Size.X + Mathf.Abs(right.Z) * unitScaleTreeBounds.Size.Z) * .5f;
            var offset = new Vector3(unitCenter.X - treeCenter.X, unitBounds.Position.Y - unitScaleTreeBounds.Position.Y,
                unitCenter.Z - treeCenter.Z) + right * (unitHalf + treeHalf + .25f);
            unitScaleTree.Position = offset;
            var combined = unitBounds.Merge(new Aabb(unitScaleTreeBounds.Position + offset, unitScaleTreeBounds.Size));
            target = combined.Position + combined.Size * .5f;
            extent = Mathf.Max(extent, combined.Size.Length());
            var viewportSize = previewCamera.GetViewport().GetVisibleRect().Size;
            if (viewportSize.X > 0f && viewportSize.Y > viewportSize.X)
                extent *= viewportSize.Y / viewportSize.X;
        }
        if (!catalogPreview && model.Mesh == selectedMesh)
        {
            float radius = Mathf.Max(detectionRadius, attackRadius);
            if (radius > 0f)
                extent = Mathf.Max(extent, radius * 1.6f + target.Length() * 2f);
        }
        previewCamera.Size = extent * 1.4f * zoom;
        previewCamera.Position = target + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), -Mathf.Sin(pitch),
            Mathf.Cos(yaw) * Mathf.Cos(pitch)) * (extent * 3f);
        previewCamera.LookAt(target);
        previewCamera.Far = Mathf.Max(100f, extent * 6f);
    }

    private UnitCatalog DraftCatalog()
    {
        var source = GD.Load<UnitCatalog>(BenchmarkArena.UnitCatalogPath);
        var result = new UnitCatalog { WeaponMagazinesEnabled = source.WeaponMagazinesEnabled,
            SustainedBeamsEnabled = source.SustainedBeamsEnabled, SustainedBeamSecondEmittersEnabled = source.SustainedBeamSecondEmittersEnabled,
            BeamImpactSplashEnabled = source.BeamImpactSplashEnabled };
        foreach (var draft in drafts)
            result.Definitions.Add((UnitDefinition)draft.Unit.Duplicate());
        return result;
    }

    private void OpenTest()
    {
        if (showScenery || showDefenses || showEffects || current == null) return;
        BenchmarkArena next = null;
        try
        {
            var setup = arena == null ? default : arena.CaptureTestSetup();
            next = MenuNavigation.LoadScene("res://BENCHMARK/BenchmarkArena.tscn").Instantiate<BenchmarkArena>();
            next.Config = (BenchmarkConfig)next.Config.Duplicate();
            next.ConfigureEditorTest(DraftCatalog(), setup.Layout, setup.Settings);
        }
        catch (Exception error)
        {
            next?.Free();
            // The previous battlefield stays available so a now-overlapping setup can be adjusted.
            if (arena != null) ShowTest();
            status.Text = error.Message;
            return;
        }
        if (arena != null)
        {
            testViewport.RemoveChild(arena);
            arena.QueueFree();
        }
        arena = next;
        testViewport.AddChild(arena);
        ShowTest();
        status.Text = "Paint both teams, then select Start painted battle. This test uses your draft stats.";
    }

    private void ShowTest()
    {
        editScreen.Hide();
        testScreen.Show();
        arena.ProcessMode = ProcessModeEnum.Inherit;
    }

    private void ShowEditor()
    {
        if (arena != null) arena.ProcessMode = ProcessModeEnum.Disabled;
        testScreen.Hide();
        editScreen.Show();
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        if (showScenery || showDefenses || showEffects || current == null) return;
        UpdateUnitQuickStats(current);
        saveButton.Disabled = !current.Changed;
        status.Text = current.Changed ? $"Unsaved changes · {current.Path}" : current.Path;
    }

    private void SaveCurrent()
    {
        if (showScenery || showDefenses || showEffects || current == null || !current.Changed) return;
        var draft = current;
        try
        {
            if (!LevelEditorSave.CanWrite) throw new InvalidOperationException("Project saving requires the Godot editor.");
            var changed = draft.Saved.Where(field => !Equals(field.Value, field.Key.GetValue(draft.Unit)))
                .Select(field => $"{field.Key.Name}: {field.Value} → {field.Key.GetValue(draft.Unit)}");
            string mounts = draft.SavedMounts.SequenceEqual(MountSnapshot(draft.Unit)) ? "" : "\nWeapon mounts updated.";
            Confirm("Save to Project", draft.Path + "\n\n" + string.Join("\n", changed) + mounts, () => Publish(draft));
        }
        catch (Exception error) { status.Text = error.Message; }
    }

    private void Publish(Draft draft)
    {
        string temporary = null;
        try
        {
            DraftCatalog().Compile(1f);
            if (!EntityCreditPricing.IsValid(draft.Unit.CreditPrice))
                throw new InvalidOperationException("Credit price must be between 0 and 1,000,000.");
            if (string.IsNullOrWhiteSpace(draft.Unit.DisplayName))
                throw new InvalidOperationException("Enter a display name before saving.");
            if (!draft.Path.StartsWith("res://", StringComparison.Ordinal) ||
                !draft.Path.EndsWith(".tres", StringComparison.OrdinalIgnoreCase) || draft.Path.Contains("::"))
                throw new InvalidOperationException("This unit is not backed by a standalone project .tres file.");

            string destination = ProjectSettings.GlobalizePath(draft.Path);
            if (!File.ReadAllBytes(destination).SequenceEqual(draft.Baseline))
                throw new IOException("The resource changed on disk. Reopen the Game Editor before saving it.");
            temporary = $"{draft.Path.GetBaseDir()}/.entity-edit-{Guid.NewGuid():N}.tres";
            Error result = ResourceSaver.Save(draft.Unit, temporary);
            if (result != Error.Ok) throw new IOException($"Could not stage the unit resource ({result}).");
            var staged = ResourceLoader.Load<UnitDefinition>(temporary, cacheMode: ResourceLoader.CacheMode.Ignore);
            if (staged == null || staged.Id != draft.Unit.Id ||
                EditableFields.Any(field => !Equals(field.GetValue(staged), field.GetValue(draft.Unit))) ||
                !MountSnapshot(staged).SequenceEqual(MountSnapshot(draft.Unit)))
                throw new IOException("The staged resource failed validation.");
            long uid = ResourceLoader.GetResourceUid(draft.Path);
            if (uid != -1 && ResourceSaver.SetUid(temporary, uid) != Error.Ok)
                throw new IOException("Could not preserve the resource UID.");
            if (!File.ReadAllBytes(destination).SequenceEqual(draft.Baseline))
                throw new IOException("The resource changed while saving. Your draft is still open.");
            string stagedPath = ProjectSettings.GlobalizePath(temporary);
            byte[] saved = File.ReadAllBytes(stagedPath);
            File.Move(stagedPath, destination, overwrite: true);
            var updated = draft with { Baseline = saved, SavedMounts = MountSnapshot(draft.Unit) };
            foreach (var field in EditableFields) updated.Saved[field] = field.GetValue(draft.Unit);
            int index = drafts.IndexOf(draft);
            drafts[index] = updated;
            unitOptions[index].Text = draft.Unit.DisplayName;
            if (current == draft)
            {
                current = updated;
                unitChoice.Text = draft.Unit.DisplayName + " ▾";
            }
            UpdateStatus();
            status.Text = $"Saved {draft.Path}";
        }
        catch (Exception error) { status.Text = error.Message; }
        finally
        {
            if (temporary != null && File.Exists(ProjectSettings.GlobalizePath(temporary)))
            {
                try { File.Delete(ProjectSettings.GlobalizePath(temporary)); }
                catch (IOException error) { GD.PushWarning(error.Message); }
                catch (UnauthorizedAccessException error) { GD.PushWarning(error.Message); }
            }
        }
    }

    private void ReturnToHub()
    {
        void Leave() => MenuNavigation.Open(this, GameEditor.ScenePath);
        if (drafts.Any(draft => draft.Changed))
            Confirm("Discard drafts?", "Unsaved unit changes will be lost.", Leave);
        else Leave();
    }

    private void Confirm(string title, string message, Action action)
    {
        var dialog = new ConfirmationDialog { Title = title, DialogText = message };
        AddChild(dialog);
        dialog.Confirmed += () => { dialog.QueueFree(); action(); };
        dialog.Canceled += dialog.QueueFree;
        dialog.PopupCentered();
    }
}
