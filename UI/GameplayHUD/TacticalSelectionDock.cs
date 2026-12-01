// Displays the current selection and renders one cached unit portrait on demand.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class TacticalSelectionDock : VBoxContainer
{
    private readonly Dictionary<byte, Mesh> portraits = new();
    private Label title, singleName, hpLabel, killsLabel, combinedKills, strength, groupHealth, veterans;
    private HBoxContainer singleHeader;
    private ProgressBar healthBar;
    internal event Action<byte> FilterRequested;
    private long previousStrength = -1;
    private int previousHealth = -1, previousVeterans = -1;
    private VBoxContainer groupDetail, weaponDetail;
    private OptionButton targetPriority;
    private Button prioritizeMode, onlyTargetMode;
    private Label tagSummary;
    private readonly List<(Button Button, UnitTags Tag, Color Colour, bool Exclusion)> tagButtons = new();
    private (int Modes, UnitTags SelectedAll, UnitTags SelectedAny, UnitTags ExcludedAll, UnitTags ExcludedAny)? shownTags;
    private VBoxContainer priorityParent;
    private GridContainer composition;
    private readonly int[] typeCounts = new int[256], previousCounts = new int[256];
    private readonly Control[] typeRows = new Control[256];
    private readonly Label[] typeLabels = new Label[256];
    private long previousKills = -1;
    private int previousSelectionCount = -1;
    private TextureRect picture;
    private SubViewport viewport;
    private MeshInstance3D model;
    private Camera3D portraitCamera;
    private int portraitType = -1;
    private bool detailClassificationEnabled;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = TacticalHudStyle.Panel(this, TacticalHudStyle.Silver);
        panel.CustomMinimumSize = new Vector2(136, 0);
        priorityParent = panel;
        if (panel.GetParent<PanelContainer>().GetThemeStylebox("panel") is StyleBoxFlat originalFrame)
        {
            var frame = (StyleBoxFlat)originalFrame.Duplicate();
            frame.ContentMarginLeft = frame.ContentMarginRight = 6;
            frame.ContentMarginTop = frame.ContentMarginBottom = 4;
            panel.GetParent<PanelContainer>().AddThemeStyleboxOverride("panel", frame);
        }
        title = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        panel.AddChild(title);
        singleHeader = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        singleHeader.AddThemeConstantOverride("separation", 4);
        panel.AddChild(singleHeader);
        viewport = new SubViewport
        {
            Size = new Vector2I(144, 144), OwnWorld3D = true, TransparentBg = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        AddChild(viewport);
        picture = new TextureRect
        {
            Texture = viewport.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(30, 30), MouseFilter = MouseFilterEnum.Ignore
        };
        singleHeader.AddChild(picture);
        singleName = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text);
        singleName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        singleName.ClipText = true;
        singleName.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        singleName.MouseFilter = MouseFilterEnum.Pass;
        singleHeader.AddChild(singleName);
        singleHeader.AddChild(HeaderDivider());
        hpLabel = TacticalHudStyle.Label("", 11, TacticalHudStyle.Silver);
        singleHeader.AddChild(hpLabel);
        singleHeader.AddChild(HeaderDivider());
        killsLabel = TacticalHudStyle.Label("", 11, TacticalHudStyle.Silver);
        singleHeader.AddChild(killsLabel);
        weaponDetail = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        weaponDetail.AddThemeConstantOverride("separation", 0);
        panel.AddChild(weaponDetail);
        groupDetail = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        groupDetail.AddThemeConstantOverride("separation", 4);
        panel.AddChild(groupDetail);
        combinedKills = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        groupDetail.AddChild(combinedKills);
        strength = TacticalHudStyle.Label("", 12, Factions.Color(Factions.Blue).Lightened(.3f));
        groupDetail.AddChild(strength);
        groupHealth = TacticalHudStyle.Label("", 12, TacticalHudStyle.Silver);
        groupDetail.AddChild(groupHealth);
        healthBar = new ProgressBar { MaxValue = 100, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 5), MouseFilter = MouseFilterEnum.Ignore };
        healthBar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color("6eb69a") });
        groupDetail.AddChild(healthBar);
        veterans = TacticalHudStyle.Label("", 12, new Color("dfc17c"));
        groupDetail.AddChild(veterans);
        composition = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
        composition.AddThemeConstantOverride("h_separation", 8);
        composition.AddThemeConstantOverride("v_separation", 3);
        groupDetail.AddChild(composition);
        groupDetail.Hide();
        model = new MeshInstance3D();
        viewport.AddChild(model);
        portraitCamera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Current = true };
        viewport.AddChild(portraitCamera);
        Hide();
    }

    internal void AddTargetPriority(RuntimeUnitCatalog catalog, Action<byte> apply,
        Action<TagTargetingMode> changeMode, Action<UnitTags, bool, bool> changeTag)
    {
        var settings = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0), MouseFilter = MouseFilterEnum.Ignore };
        settings.AddThemeConstantOverride("separation", 1);
        priorityParent.AddChild(settings);
        var priorityRow = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        priorityRow.AddThemeConstantOverride("separation", 4);
        settings.AddChild(priorityRow);
        priorityRow.AddChild(TacticalHudStyle.Label("PRIORITY", 10, TacticalHudStyle.Silver));
        targetPriority = TargetPriorityPicker.Create(catalog);
        CompactButton(targetPriority);
        priorityRow.AddChild(targetPriority);
        targetPriority.ItemSelected += index =>
        {
            int choice = targetPriority.GetItemId((int)index);
            if (choice != TargetPriorityPicker.Mixed) apply((byte)choice);
        };

        var modes = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        modes.AddThemeConstantOverride("separation", 3);
        settings.AddChild(modes);
        modes.AddChild(TacticalHudStyle.Label("TAGS", 10, TacticalHudStyle.Silver));
        prioritizeMode = TacticalHudStyle.Button("Prioritize",
            "Prefer matching units, but attack other eligible enemies if necessary.",
            () => changeMode(TagTargetingMode.Prioritize));
        onlyTargetMode = TacticalHudStyle.Button("Only Target",
            "Automatically acquire matching unit tags only. Multiple selected tags use OR matching. Structure targeting follows its existing rules.",
            () => changeMode(TagTargetingMode.OnlyTarget));
        foreach (var button in new[] { prioritizeMode, onlyTargetMode })
        {
            CompactButton(button);
            modes.AddChild(button);
        }
        var clear = TacticalHudStyle.Button("Clear", "Clear selected target tags. Exclusions stay active.",
            () => changeTag(UnitTags.None, false, false));
        CompactButton(clear);
        modes.AddChild(clear);

        AddTagButtons(settings, false, changeTag);
        tagSummary = TacticalHudStyle.Label("", 11, TacticalHudStyle.Silver);
        tagSummary.ClipText = true;
        tagSummary.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var footer = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        footer.AddThemeConstantOverride("separation", 3);
        tagSummary.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footer.AddChild(tagSummary);
        settings.AddChild(footer);

        var exclusions = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 86), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            Visible = false
        };
        var expand = TacticalHudStyle.Button("▸ Exclude Tags",
            "Automatically skip units with any excluded tag. Exclusions take precedence over selected target tags.",
            () => exclusions.Visible = !exclusions.Visible);
        CompactButton(expand);
        exclusions.VisibilityChanged += () => expand.Text = exclusions.Visible ? "▾ Exclude Tags" : "▸ Exclude Tags";
        footer.AddChild(expand);
        settings.AddChild(exclusions);
        var exclusionSettings = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        exclusionSettings.AddThemeConstantOverride("separation", 2);
        exclusions.AddChild(exclusionSettings);
        AddTagButtons(exclusionSettings, true, changeTag);
        var clearExcluded = TacticalHudStyle.Button("Clear exclusions", "Clear all excluded tags.",
            () => changeTag(UnitTags.None, true, false));
        CompactButton(clearExcluded);
        exclusionSettings.AddChild(clearExcluded);
    }

    private void AddTagButtons(VBoxContainer parent, bool exclusion, Action<UnitTags, bool, bool> apply)
    {
        foreach (var group in UnitTagPresentation.Groups)
        {
            // One horizontal line per category; preserve the category colour and full tag names.
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 3);
            parent.AddChild(row);
            string shortName = group.Name switch { "Unit Class" => "CLASS", "Combat Style" => "STYLE", _ => group.Name.ToUpperInvariant() };
            var heading = TacticalHudStyle.Label(shortName, 10, group.Colour);
            heading.TooltipText = group.Name;
            heading.MouseFilter = MouseFilterEnum.Pass;
            heading.CustomMinimumSize = new Vector2(43, 0);
            heading.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(heading);
            foreach (var tag in group.Tags)
            {
                var button = TacticalHudStyle.Button(UnitTagPresentation.Label(tag), "", () =>
                {
                    var all = exclusion ? shownTags?.ExcludedAll : shownTags?.SelectedAll;
                    apply(tag, exclusion, ((all ?? UnitTags.None) & tag) == 0);
                });
                CompactButton(button);
                row.AddChild(button);
                tagButtons.Add((button, tag, group.Colour, exclusion));
            }
        }
    }

    private static Control HeaderDivider() => new ColorRect
    {
        Color = new Color(TacticalHudStyle.Silver, .55f),
        CustomMinimumSize = new Vector2(1, 13),
        SizeFlagsVertical = SizeFlags.ShrinkCenter,
        MouseFilter = MouseFilterEnum.Ignore
    };

    // Local compact styling; do not alter the shared HUD button factory.
    private static void CompactButton(Button button)
    {
        button.CustomMinimumSize = new Vector2(0, 19);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.AddThemeFontSizeOverride("font_size", 10);
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
        {
            if (button.GetThemeStylebox(state) is not StyleBoxFlat original) continue;
            var box = (StyleBoxFlat)original.Duplicate();
            box.ContentMarginLeft = box.ContentMarginRight = 2;
            box.ContentMarginTop = box.ContentMarginBottom = 1;
            button.AddThemeStyleboxOverride(state, box);
        }
    }

    private static void PaintTagButton(Button button, string label, Color colour, bool active, bool mixed, string marker)
    {
        Color tint = active ? colour : mixed ? colour.Darkened(.25f) : TacticalHudStyle.Silver;
        Color background = active ? colour.Darkened(.76f) : mixed ? colour.Darkened(.87f) : new Color("101b26");
        button.AddThemeColorOverride("font_color", tint);
        button.AddThemeColorOverride("font_hover_color", colour.Lightened(.2f));
        // Reserve a marker even when inactive, keeping row widths stable when toggled.
        button.Text = active ? $"{marker} {label}" : mixed ? $"◐ {label}" : $"  {label}";
        button.AddThemeStyleboxOverride("normal", UIButtonFactory.Box(background, tint.Darkened(active ? .10f : .45f), 1));
        button.AddThemeStyleboxOverride("hover", UIButtonFactory.Box(background.Lightened(.12f), colour, 1));
        button.AddThemeStyleboxOverride("pressed", UIButtonFactory.Box(background.Lightened(.22f), colour, 1));
    }

    private void RefreshTargeting<T>(IEnumerable<T> selected, Func<T, byte> priorityFor, Func<T, TagTargeting> tagsFor)
    {
        int priority = -1;
        UnitTags selectedAll = (UnitTags)ushort.MaxValue, excludedAll = selectedAll;
        UnitTags selectedAny = UnitTags.None, excludedAny = UnitTags.None;
        int modes = 0;
        foreach (T id in selected)
        {
            int current = priorityFor(id);
            if (priority < 0) priority = current;
            else if (priority != current) priority = TargetPriorityPicker.Mixed;
            TagTargeting settings = tagsFor(id);
            modes |= 1 << (int)settings.Mode;
            selectedAll &= settings.Selected;
            selectedAny |= settings.Selected;
            excludedAll &= settings.Excluded;
            excludedAny |= settings.Excluded;
        }
        TargetPriorityPicker.ShowValue(targetPriority, priority);
        var snapshot = (modes, selectedAll, selectedAny, excludedAll, excludedAny);
        if (shownTags == snapshot) return;
        shownTags = snapshot;
        var accent = new Color("8bc7f5");
        PaintTagButton(prioritizeMode, "Prioritize", accent, modes == 1, modes == 3, "✓");
        PaintTagButton(onlyTargetMode, "Only Target", accent, modes == 2, modes == 3, "✓");
        foreach (var (button, tag, colour, exclusion) in tagButtons)
        {
            UnitTags all = exclusion ? excludedAll : selectedAll;
            UnitTags any = exclusion ? excludedAny : selectedAny;
            bool active = (all & tag) != 0, mixed = !active && (any & tag) != 0;
            Color tint = exclusion ? colour.Lerp(new Color("ff8a83"), .7f) : colour;
            PaintTagButton(button, UnitTagPresentation.Label(tag), tint, active, mixed, exclusion ? "×" : "✓");
            button.TooltipText = mixed ? $"Apply {tag} to all selected units." :
                exclusion ? $"Toggle automatic exclusion of {tag}." : $"Toggle {tag} as a target tag.";
        }
        string tags = selectedAny == UnitTags.None ? "None" : UnitTagPresentation.Label(selectedAny);
        string mixedSummary = selectedAny != selectedAll ? " (mixed)" : "";
        string modeSummary = modes == 3 ? " · Mixed modes" : "";
        string summary = $"Selected: {tags}{mixedSummary}{modeSummary}";
        TacticalHudStyle.Set(tagSummary, summary);
        tagSummary.TooltipText = summary;
        tagSummary.MouseFilter = MouseFilterEnum.Pass;
    }

    internal void Refresh(UnitState units, HashSet<int> selected)
    {
        if (selected.Count == 0) { Hide(); return; }
        Show();
        if (targetPriority != null) RefreshTargeting(selected, units.TargetPriority, units.TagTargetingFor);
        if (selected.Count > 1)
        {
            singleHeader.Hide();
            title.Show();
            weaponDetail.Hide();
            groupDetail.Show();
            RefreshGroup(units.Catalog, selected, id => units.Type[id], id => units.KillCount(id),
                id => units.Health[id] / units.AttackMultiplier(id), id => units.VeteranRank(id) > 0);
            return;
        }

        groupDetail.Hide();
        previousSelectionCount = -1;
        var iterator = selected.GetEnumerator();
        iterator.MoveNext();
        int id = iterator.Current;
        byte type = units.Type[id];
        RefreshSingle(units.Catalog, type, units.Health[id], units.KillCount(id));
    }

    internal void RefreshDeployment(RuntimeUnitCatalog catalog, DeploymentLayout layout, HashSet<SoldierPlacement> selected)
    {
        if (selected.Count == 0) { Hide(); return; }
        Show();
        if (targetPriority != null) RefreshTargeting(selected, layout.TargetPriority, layout.TagTargetingFor);
        if (selected.Count > 1)
        {
            singleHeader.Hide();
            title.Show();
            weaponDetail.Hide();
            groupDetail.Show();
            RefreshGroup(catalog, selected, soldier => soldier.Type, _ => 0,
                soldier => catalog[soldier.Type].Health, _ => false);
            return;
        }
        groupDetail.Hide();
        previousSelectionCount = -1;
        var iterator = selected.GetEnumerator();
        iterator.MoveNext();
        byte type = iterator.Current.Type;
        RefreshSingle(catalog, type, catalog[type].Health, 0);
    }

    private void RefreshSingle(RuntimeUnitCatalog catalog, byte type, float health, long kills)
    {
        ref readonly var unit = ref catalog[type];
        title.Hide();
        TacticalHudStyle.Set(singleName, unit.Name);
        singleName.TooltipText = unit.Name;
        TacticalHudStyle.Set(hpLabel, $"HP {Mathf.CeilToInt(health):N0}/{Mathf.CeilToInt(unit.Health):N0}");
        TacticalHudStyle.Set(killsLabel, $"Kills {kills:N0}");
        singleHeader.Show();
        weaponDetail.Show();
        if (portraitType == type && detailClassificationEnabled == DamageRules.DamageClassificationEnabled) return;
        detailClassificationEnabled = DamageRules.DamageClassificationEnabled;
        foreach (Node child in weaponDetail.GetChildren())
        {
            weaponDetail.RemoveChild(child);
            child.QueueFree();
        }
        if (catalog.IndependentPrimary(type) is { } primary)
            AddWeapon(primary.Weapon.Damage, primary.Weapon.DamageType, "Cannon", primary.Weapon.Extras);
        else
        {
            var mounts = catalog.PrimaryRockets(type);
            if (mounts.Length == 0) AddWeapon(unit.Damage, unit.DamageType, "", catalog.WeaponExtras(type));
            else
                for (int i = 0; i < mounts.Length; i++)
                    AddWeapon(mounts[i].Damage, mounts[i].DamageType, $"Mount {i + 1}", mounts[i].Extras);
        }
        if (catalog.RoofWeaponFor(type) is { } roof)
            AddWeapon(roof.Weapon.Damage, roof.Weapon.DamageType, "Roof minigun", roof.Weapon.Extras);
        if (unit.ProjectileType >= 0 && catalog.Projectiles.Flight(unit.ProjectileType).ExplosionRadius > 0f)
            weaponDetail.AddChild(TacticalHudStyle.Label("Radial area delivery", 12, DamageTypePresentation.AreaDeliveryColour));
        if (!detailClassificationEnabled)
            weaponDetail.AddChild(TacticalHudStyle.Label("Damage classification disabled", 12, TacticalHudStyle.Silver));
        foreach (var damageType in Enum.GetValues<WeaponDamageType>())
        {
            float modifier = unit.Resistances.Modifier((int)damageType);
            if (!detailClassificationEnabled || modifier == 0f) continue;
            weaponDetail.AddChild(TacticalHudStyle.Label($"{damageType} {modifier:+0.#;-0.#}%", 12,
                DamageTypePresentation.Colour(damageType)));
        }
        if (!portraits.TryGetValue(type, out var mesh))
        {
            mesh = FacetedSoldierMeshes.CreatePlacementPreview(catalog.Definition(type),
                ArmyRenderer.FactionColor(Factions.Blue));
            portraits.Add(type, mesh);
        }
        model.Mesh = mesh;
        var bounds = mesh.GetAabb();
        Vector3 center = bounds.Position + bounds.Size * .5f;
        float extent = Mathf.Max(.2f, bounds.Size.Length());
        portraitCamera.Size = extent * 1.08f;
        portraitCamera.Position = center + new Vector3(1, .82f, 1.25f) * extent;
        portraitCamera.LookAt(center);
        viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        portraitType = type;
    }

    // =========================================================
    // Reuse type tiles and counters. Called on selection changes or the existing
    // throttled live-command refresh, never once per soldier per frame.
    private void AddWeapon(float amount, int type, string weapon, WeaponHitExtras extras = default)
    {
        var damageType = (WeaponDamageType)type;
        if (damageType == WeaponDamageType.None && !extras.Enabled) return;
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        weaponDetail.AddChild(row);
        var icon = DamageTypePresentation.Icon(damageType);
        if (icon != null) row.AddChild(new TextureRect { Texture = icon, MouseFilter = MouseFilterEnum.Ignore });
        string prefix = weapon.Length > 0 ? $"{weapon} · " : "";
        row.AddChild(TacticalHudStyle.Label($"{prefix}{amount:0.##} {damageType}", 12,
            DamageTypePresentation.Colour(damageType)));
        if (extras.Secondary > 0f) AddWeapon(extras.Secondary, extras.SecondaryType, "Secondary");
        if (extras.Effects == null) return;
        foreach (var effect in extras.Effects)
            weaponDetail.AddChild(TacticalHudStyle.Label($"{effect.Kind} · {effect.Chance:P0}", 12, TacticalHudStyle.Silver));
    }

    private void RefreshGroup<T>(RuntimeUnitCatalog catalog, IReadOnlyCollection<T> selected,
        Func<T, byte> typeFor, Func<T, long> killsFor, Func<T, float> healthFor, Func<T, bool> veteranFor)
    {
        if (previousSelectionCount != selected.Count)
        {
            previousSelectionCount = selected.Count;
            TacticalHudStyle.Set(title, $"{selected.Count:N0} units selected");
        }
        Array.Clear(typeCounts);
        long kills = 0, rating = 0;
        double hp = 0, maximum = 0;
        int veteranCount = 0;
        foreach (T id in selected)
        {
            byte type = typeFor(id);
            typeCounts[type]++;
            kills += killsFor(id);
            rating += catalog.BattleRating(type);
            float maxHealth = catalog[type].Health;
            maximum += maxHealth;
            hp += Math.Clamp(healthFor(id), 0f, maxHealth);
            if (veteranFor(id)) veteranCount++;
        }
        int health = maximum > 0 ? Mathf.RoundToInt((float)(hp * 100 / maximum)) : 0;
        if (rating != previousStrength)
        {
            previousStrength = rating;
            TacticalHudStyle.Set(strength, $"Strength  {rating:N0}");
        }
        if (health != previousHealth)
        {
            previousHealth = health;
            TacticalHudStyle.Set(groupHealth, $"Army health  {health}%");
            healthBar.Value = health;
        }
        if (veteranCount != previousVeterans)
        {
            previousVeterans = veteranCount;
            TacticalHudStyle.Set(veterans, $"Veterans  {veteranCount:N0}");
        }
        if (kills != previousKills)
        {
            previousKills = kills;
            TacticalHudStyle.Set(combinedKills, $"Combined kills  {kills:N0}");
        }
        for (int type = 0; type < catalog.Count; type++)
        {
            int count = typeCounts[type];
            if (count == previousCounts[type]) continue;
            previousCounts[type] = count;
            if (count == 0)
            {
                typeRows[type]?.Hide();
                continue;
            }
            if (typeRows[type] == null)
            {
                var row = new HBoxContainer
                {
                    MouseFilter = MouseFilterEnum.Pass,
                    TooltipText = catalog[type].Name,
                    CustomMinimumSize = new Vector2(80, 24)
                };
                row.AddThemeConstantOverride("separation", 4);
                byte filterType = (byte)type;
                row.MouseFilter = MouseFilterEnum.Stop;
                row.MouseDefaultCursorShape = CursorShape.PointingHand;
                row.GuiInput += input =>
                {
                    if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
                    {
                        row.AcceptEvent();
                        FilterRequested?.Invoke(filterType);
                    }
                };
                var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
                icon.SetCatalogueUnit(catalog.Ground[type].Identity);
                icon.SetColor(Factions.Color(Factions.Blue));
                icon.CustomMinimumSize = new Vector2(28, 24);
                row.AddChild(icon);
                var quantity = TacticalHudStyle.Label("", 12, TacticalHudStyle.Text, HorizontalAlignment.Right);
                quantity.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(quantity);
                composition.AddChild(row);
                // Keep the catalogue order stable as different types are selected.
                int index = 0;
                for (int before = 0; before < type; before++)
                    if (typeRows[before] != null) index++;
                composition.MoveChild(row, index);
                typeRows[type] = row;
                typeLabels[type] = quantity;
            }
            TacticalHudStyle.Set(typeLabels[type], $"×{count:N0}");
            typeRows[type].TooltipText = $"{catalog[type].Name} ×{count:N0} · Click to select only this type";
            typeRows[type].Show();
        }
    }

}
