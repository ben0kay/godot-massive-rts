// Displays the current selection and renders one cached unit portrait on demand.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class TacticalSelectionDock : VBoxContainer
{
    private readonly Dictionary<byte, Mesh> portraits = new();
    private Label title, stats, combinedKills, strength, groupHealth, veterans;
    private ProgressBar healthBar;
    internal event Action<byte> FilterRequested;
    private long previousStrength = -1;
    private int previousHealth = -1, previousVeterans = -1;
    private VBoxContainer groupDetail, weaponDetail;
    private OptionButton targetPriority, preferredTag;
    private MenuButton excludedTags;
    private const int MixedTag = int.MaxValue;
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
        title = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        panel.AddChild(title);
        var detail = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        panel.AddChild(detail);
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
            CustomMinimumSize = new Vector2(58, 58), MouseFilter = MouseFilterEnum.Ignore
        };
        detail.AddChild(picture);
        stats = TacticalHudStyle.Label("", 12, TacticalHudStyle.Silver);
        detail.AddChild(stats);
        weaponDetail = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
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
        Action<UnitTags> prefer, Action<UnitTags, bool> exclude)
    {
        var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        priorityParent.AddChild(row);
        row.AddChild(TacticalHudStyle.Label("TARGET PRIORITY", 11, TacticalHudStyle.Silver));
        targetPriority = TargetPriorityPicker.Create(catalog);
        row.AddChild(targetPriority);
        targetPriority.ItemSelected += index =>
        {
            int choice = targetPriority.GetItemId((int)index);
            if (choice != TargetPriorityPicker.Mixed) apply((byte)choice);
        };

        row.AddChild(TacticalHudStyle.Label("Prioritize Tag", 11, TacticalHudStyle.Silver));
        preferredTag = new OptionButton { FocusMode = FocusModeEnum.None };
        preferredTag.AddItem("Any", 0);
        preferredTag.AddItem("Mixed", MixedTag);
        preferredTag.SetItemDisabled(preferredTag.GetItemIndex(MixedTag), true);
        row.AddChild(preferredTag);
        preferredTag.ItemSelected += index =>
        {
            int choice = preferredTag.GetItemId((int)index);
            if (choice != MixedTag) prefer((UnitTags)choice);
        };

        excludedTags = new MenuButton { Text = "Exclude Tags", FocusMode = FocusModeEnum.None };
        row.AddChild(excludedTags);
        var menu = excludedTags.GetPopup();
        menu.HideOnCheckableItemSelection = false;
        foreach (var group in UnitTagPresentation.Groups)
        foreach (var tag in group.Tags)
        {
            preferredTag.AddItem(tag.ToString(), (int)tag);
            menu.AddCheckItem(tag.ToString(), (int)tag);
        }
        menu.AddSeparator(id: int.MaxValue);
        menu.AddItem("Clear all", 0);
        menu.IdPressed += id => exclude((UnitTags)id, id != 0 && !menu.IsItemChecked(menu.GetItemIndex((int)id)));
    }

    private void RefreshTagTargeting(UnitState units, HashSet<int> selected)
    {
        int preference = -1;
        UnitTags all = (UnitTags)ushort.MaxValue, any = UnitTags.None;
        foreach (int id in selected)
        {
            int current = (int)units.PreferredTag(id);
            preference = preference < 0 || preference == current ? current : MixedTag;
            UnitTags mask = units.ExcludedTags(id);
            all &= mask;
            any |= mask;
        }
        int selectedIndex = preferredTag.GetItemIndex(preference);
        if (preferredTag.Selected != selectedIndex) preferredTag.Select(selectedIndex);
        excludedTags.Text = any == UnitTags.None ? "Exclude Tags" : all != any ? "Exclude Tags · Mixed" : "Exclude Tags · Active";
        var menu = excludedTags.GetPopup();
        foreach (var group in UnitTagPresentation.Groups)
        foreach (var tag in group.Tags)
        {
            int item = menu.GetItemIndex((int)tag);
            menu.SetItemChecked(item, (all & tag) != 0);
            menu.SetItemText(item, (any & tag) != 0 && (all & tag) == 0 ? $"{tag} (Mixed)" : tag.ToString());
        }
    }

    internal void Refresh(UnitState units, HashSet<int> selected)
    {
        if (selected.Count == 0) { Hide(); return; }
        Show();
        if (targetPriority != null)
        {
            int value = -1;
            foreach (int selectedId in selected)
            {
                int current = units.TargetPriority(selectedId);
                if (value >= 0 && value != current) { value = TargetPriorityPicker.Mixed; break; }
                value = current;
            }
            TargetPriorityPicker.ShowValue(targetPriority, value);
            RefreshTagTargeting(units, selected);
        }
        if (selected.Count > 1)
        {
            picture.Hide();
            stats.Hide();
            weaponDetail.Hide();
            groupDetail.Show();
            RefreshGroup(units, selected);
            return;
        }

        groupDetail.Hide();
        previousSelectionCount = -1;
        var iterator = selected.GetEnumerator();
        iterator.MoveNext();
        int id = iterator.Current;
        byte type = units.Type[id];
        ref readonly var unit = ref units.Catalog[type];
        TacticalHudStyle.Set(title, unit.Name);
        TacticalHudStyle.Set(stats, $"HP {Mathf.CeilToInt(units.Health[id]):N0} / {Mathf.CeilToInt(unit.Health):N0}\nKills {units.KillCount(id):N0}");
        picture.Show();
        stats.Show();
        weaponDetail.Show();
        if (portraitType == type && detailClassificationEnabled == DamageRules.DamageClassificationEnabled) return;
        detailClassificationEnabled = DamageRules.DamageClassificationEnabled;
        foreach (Node child in weaponDetail.GetChildren())
        {
            weaponDetail.RemoveChild(child);
            child.QueueFree();
        }
        if (units.Catalog.IndependentPrimary(type) is { } primary)
            AddWeapon(primary.Weapon.Damage, primary.Weapon.DamageType, "Cannon", primary.Weapon.Extras);
        else
        {
            var mounts = units.Catalog.PrimaryRockets(type);
            if (mounts.Length == 0) AddWeapon(unit.Damage, unit.DamageType, "", units.Catalog.WeaponExtras(type));
            else
                for (int i = 0; i < mounts.Length; i++)
                    AddWeapon(mounts[i].Damage, mounts[i].DamageType, $"Mount {i + 1}", mounts[i].Extras);
        }
        if (units.Catalog.RoofWeaponFor(type) is { } roof)
            AddWeapon(roof.Weapon.Damage, roof.Weapon.DamageType, "Roof minigun", roof.Weapon.Extras);
        if (unit.ProjectileType >= 0 && units.Catalog.Projectiles.Flight(unit.ProjectileType).ExplosionRadius > 0f)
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
            mesh = FacetedSoldierMeshes.CreatePlacementPreview(units.Catalog.Definition(type),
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

    private void RefreshGroup(UnitState units, HashSet<int> selected)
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
        foreach (int id in selected)
        {
            byte type = units.Type[id];
            typeCounts[type]++;
            kills += units.KillCount(id);
            rating += units.Catalog.BattleRating(type);
            float maxHealth = units.Catalog[type].Health;
            maximum += maxHealth;
            hp += Math.Clamp(units.Health[id] / units.AttackMultiplier(id), 0f, maxHealth);
            if (units.VeteranRank(id) > 0) veteranCount++;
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
        for (int type = 0; type < units.Catalog.Count; type++)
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
                    TooltipText = units.Catalog[type].Name,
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
                icon.SetUnit(units.Catalog.Definition(type));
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
            typeRows[type].TooltipText = $"{units.Catalog[type].Name} ×{count:N0} · Click to select only this type";
            typeRows[type].Show();
        }
    }

}
