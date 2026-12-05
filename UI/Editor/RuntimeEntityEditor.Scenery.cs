// Inspects catalog scenery in the existing Entity Editor viewport using the production meshes.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class RuntimeEntityEditor
{
    private bool showScenery;
    private OptionButton sceneryCategory, sceneryChoice;
    private CheckButton detectionToggle;
    private SceneryDefinition[] sceneryItems;
    private MultiMeshInstance3D sceneryMesh, sceneryTrunk;
    private DirectionalLight3D sceneryLight;
    private float sceneryExtent = 4f;
    private Vector3 sceneryTarget, sceneryPan;

    private void BuildSceneryPicker()
    {
        var selector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        selector.AddItem("Units");
        selector.AddItem("Scenery");
        selector.AddItem("Defenses");
        selector.AddItem("Effects");
        SciFiUI.StyleButton(selector, SciFiButtonStyle.Compact);
        entityPickerRow.AddChild(selector);
        entityPickerRow.MoveChild(selector, unitChoice.GetIndex());
        var pickers = new HBoxContainer { Visible = false };
        defenseChoice = new OptionButton { Visible = false };
        entityPickerRow.AddChild(defenseChoice);
        SciFiUI.StyleButton(defenseChoice, SciFiButtonStyle.Compact);
        defenseChoice.ItemSelected += _ => SelectDefense();
        entityPickerRow.AddChild(pickers);
        sceneryCategory = new OptionButton();
        sceneryChoice = new OptionButton();
        foreach (var category in Enum.GetValues<SceneryCategory>())
            sceneryCategory.AddItem(category switch
            {
                SceneryCategory.RuinsAndRubble => "Ruins & Rubble",
                SceneryCategory.GroundVegetation => "Ground vegetation",
                SceneryCategory.SmallStones => "Small stones",
                SceneryCategory.FallenWood => "Fallen wood",
                _ => category.ToString()
            }, (int)category);
        sceneryCategory.Select(0);
        pickers.AddChild(sceneryCategory);
        pickers.AddChild(sceneryChoice);
        SciFiUI.StyleButton(sceneryCategory, SciFiButtonStyle.Compact);
        SciFiUI.StyleButton(sceneryChoice, SciFiButtonStyle.Compact);
        sceneryCategory.ItemSelected += _ => PopulateScenery();
        sceneryChoice.ItemSelected += _ => SelectScenery();
        selector.ItemSelected += index =>
        {
            showScenery = index == 1;
            showDefenses = index == 2;
            showEffects = index == 3;
            if (!showEffects) StopEffectPreview();
            unitChoice.Visible = model.Visible = detectionToggle.Visible = detectionLabel.Visible = index == 0;
            unitTabs.Visible = unitPreviewDetails.Visible = index == 0;
            if (unitScaleTree != null) unitScaleTree.Visible = false;
            inspectorScroll.ScrollVertical = 0;
            inspectorScroll.ScrollHorizontal = 0;
            pickers.Visible = showScenery;
            sceneryLight.Visible = index != 0;
            defenseChoice.Visible = showDefenses;
            defenseRenderer.Visible = showDefenses;
            sceneryMesh.Visible = sceneryTrunk.Visible = false;
            if (showScenery || showDefenses || showEffects)
            {
                saveButton.Disabled = true;
                status.Text = showEffects ? "Effect preview" : showScenery ? "Scenery preview" : "Defense preview";
                detectionRing.Hide();
                attackRing.Hide();
                previewTags.Hide();
                if (showScenery) PopulateScenery();
                else if (showDefenses) PopulateDefenses();
                else BuildEffectPreview();
            }
            else
            {
                sceneryMesh.Multimesh = sceneryTrunk.Multimesh = null;
                int indexOfUnit = drafts.IndexOf(current);
                if (indexOfUnit >= 0) SelectUnit(indexOfUnit);
                else ClearSceneryFields();
            }
        };
    }

    private void SetupSceneryViewport(SubViewport world)
    {
        effectsWorld = world;
        sceneryMesh = new MultiMeshInstance3D();
        sceneryTrunk = new MultiMeshInstance3D();
        sceneryLight = new DirectionalLight3D { RotationDegrees = new Vector3(-55, -35, 0),
            LightEnergy = 2.1f, Visible = false };
        world.AddChild(sceneryMesh);
        world.AddChild(sceneryTrunk);
        world.AddChild(sceneryLight);
        defenseRenderer = new DefenseRenderer { Visible = false, ProcessMode = ProcessModeEnum.Disabled };
        world.AddChild(defenseRenderer);
    }

    private void PopulateScenery()
    {
        var category = (SceneryCategory)sceneryCategory.GetSelectedId();
        sceneryItems = SceneryCatalog.All.Where(item => item.Category == category &&
            (item.MeshProvider != null || item.LegacyTreeVariant >= 0 || item.Field?.Visual?.ClusterProvider != null)).ToArray();
        sceneryChoice.Clear();
        foreach (var item in sceneryItems) sceneryChoice.AddItem(item.Name);
        sceneryChoice.Disabled = sceneryItems.Length == 0;
        if (sceneryItems.Length != 0) sceneryChoice.Select(0);
        SelectScenery();
    }

    private void ClearSceneryFields()
    {
        foreach (var child in fields.GetChildren())
        {
            fields.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void SelectScenery()
    {
        ClearSceneryFields();
        sceneryMesh.Multimesh = sceneryTrunk.Multimesh = null;
        sceneryMesh.Hide();
        sceneryTrunk.Hide();
        if (sceneryChoice.Selected < 0)
        {
            fields.AddChild(MenuLayout.Label("No previewable assets in this category.", muted: true));
            return;
        }

        var item = sceneryItems[sceneryChoice.Selected];
        int previewVariant = -1;
        bool tree = item.Placement == SceneryPlacement.ForestCell;
        bool hasLod = item.LodCount > 1;
        fields.AddChild(MenuLayout.Label(item.Description, muted: true));
        var info = MenuLayout.Label("", muted: true);
        fields.AddChild(info);
        var lod = new OptionButton { Visible = hasLod };
        foreach (string label in new[] { "Full detail", "Simplified", "Distant", "Overhead" }.Take(item.LodCount)) lod.AddItem(label);
        lod.Select(0);
        fields.AddChild(lod);
        SciFiUI.StyleButton(lod, SciFiButtonStyle.Compact);

        var fieldVisual = item.Field?.Visual;
        var growth = fieldVisual?.Growth;
        OptionButton fieldVariant = null, fieldDensity = null;
        SpinBox fieldHeight = null;
        if (fieldVisual?.ClusterProvider != null)
        {
            fields.AddChild(MenuLayout.Label("Cluster variant"));
            fieldVariant = new OptionButton();
            fields.AddChild(fieldVariant);
            SciFiUI.StyleButton(fieldVariant, SciFiButtonStyle.Compact);
            if (growth?.SupportsDensity == true)
            {
                fields.AddChild(MenuLayout.Label("Plant density tier"));
                fieldDensity = new OptionButton();
                for (int tier = 0; tier < growth.TierCount; tier++)
                {
                    float fraction = tier / (float)(growth.TierCount - 1);
                    float density = Mathf.Lerp(growth.MinimumDensity, growth.MaximumDensity, fraction);
                    fieldDensity.AddItem($"{density:P0}" + (tier == growth.DefaultTier ? " (default)" : ""));
                }
                fieldDensity.Select(growth.DefaultTier);
                fields.AddChild(fieldDensity);
                SciFiUI.StyleButton(fieldDensity, SciFiButtonStyle.Compact);
            }
            RefreshFieldVariants();
            if (growth?.SupportsHeight == true)
            {
                fields.AddChild(MenuLayout.Label("Plant height (%)"));
                fieldHeight = Number(fields, growth.Defaults.Y * 100, growth.MinimumHeight * 100, growth.MaximumHeight * 100, 1);
            }
        }

        CheckButton snow = null;
        if (item.Tree?.SnowVariant != null || item.UnsnowedId != null)
        {
            snow = new CheckButton { Text = "Snow cover", ButtonPressed = item.Snow };
            fields.AddChild(snow);
        }
        HSlider rockSnow = item.Rock?.Snow != null ? Slider("Rock snow coverage (%)", 0, 100, 0) : null;
        var rotation = Slider("Rotation", 0, 360, 0);
        var scale = Slider("Scale", .5, 2, 1, .05);
        HSlider lean = tree ? Slider("Tree lean", 0, ForestBatchSettings.TreeLeanDegrees, 0, .1) : null;
        SpinBox seed = null;
        OptionButton foliage = null;
        if (item.SeasonalFoliage)
        {
            foliage = new OptionButton();
            foliage.AddItem("Base foliage");
            foreach (var stop in item.Palette.Season) foliage.AddItem(stop.Name);
            foliage.AddItem("Seasonal mixture");
            foliage.Select(0);
            fields.AddChild(foliage);
            SciFiUI.StyleButton(foliage, SciFiButtonStyle.Compact);
            fields.AddChild(MenuLayout.Label("Foliage seed"));
            seed = Number(fields, 0, 0, 99999, 1);
            foliage.ItemSelected += _ => ApplyPose();
            seed.ValueChanged += _ => ApplyPose();
        }

        fields.AddChild(UIButtonFactory.CreateSciFi("Reset preview", () =>
        {
            yaw = .6f; pitch = -.45f; zoom = 1f; sceneryPan = Vector3.Zero;
            lod.Select(0);
            snow?.SetPressedNoSignal(item.Snow);
            rockSnow?.SetValueNoSignal(0);
            rotation.SetValueNoSignal(0);
            scale.SetValueNoSignal(1);
            lean?.SetValueNoSignal(0);
            seed?.SetValueNoSignal(0);
            foliage?.Select(0);
            fieldDensity?.Select(growth.DefaultTier);
            fieldHeight?.SetValueNoSignal(growth.Defaults.Y * 100);
            RefreshFieldVariants(reset: true);
            RefreshGeometry();
        }, SciFiButtonStyle.Compact));
        if (item.Decoration != null) AddHabitatDetails(item.Decoration.Habitat);
        else if (item.Field != null) AddHabitatDetails(item.Field.Habitat);
        lod.ItemSelected += _ => RefreshGeometry();
        if (fieldVariant != null) fieldVariant.ItemSelected += _ => RefreshGeometry();
        if (fieldDensity != null)
            fieldDensity.ItemSelected += _ =>
            {
                RefreshFieldVariants();
                RefreshGeometry();
            };
        if (fieldHeight != null) fieldHeight.ValueChanged += _ => ApplyPose();
        if (snow != null) snow.Toggled += _ => RefreshGeometry();
        if (rockSnow != null) rockSnow.ValueChanged += _ => RefreshGeometry();
        rotation.ValueChanged += _ => ApplyPose();
        scale.ValueChanged += _ => ApplyPose();
        if (lean != null) lean.ValueChanged += _ => ApplyPose();
        sceneryPan = Vector3.Zero;
        zoom = 1f;
        RefreshGeometry();

        HSlider Slider(string label, double min, double max, double initial, double step = 1)
        {
            fields.AddChild(MenuLayout.Label(label));
            var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = initial };
            fields.AddChild(slider);
            SciFiUI.StyleSlider(slider);
            return slider;
        }

        int DensityTier() => fieldDensity?.Selected ?? 0;

        void RefreshFieldVariants(bool reset = false)
        {
            if (fieldVariant == null) return;
            int selected = reset ? 0 : Math.Max(0, fieldVariant.Selected);
            fieldVariant.Clear();
            for (int i = 0; i < fieldVisual.PreviewVariantCount(DensityTier()); i++)
                fieldVariant.AddItem($"Variant {i + 1}");
            fieldVariant.Select(Math.Min(selected, fieldVariant.ItemCount - 1));
        }

        void RefreshGeometry()
        {
            string previewId = item.Id;
            if (snow != null && snow.ButtonPressed != item.Snow)
                previewId = snow.ButtonPressed ? item.Tree.SnowVariant : item.UnsnowedId;
            previewVariant = SceneryCatalog.Variant(previewId);
            Mesh mesh = tree ? ForestCover.VariantMesh(previewVariant, lod.Selected)
                : fieldVisual?.ClusterProvider != null ? fieldVisual.Cluster(lod.Selected, fieldVariant?.Selected ?? 0, DensityTier())
                : rockSnow != null ? SceneryCatalog.RockPreview(item.Rock, lod.Selected, (float)rockSnow.Value / 100f)
                : item.MeshProvider(lod.Selected);
            sceneryMesh.Multimesh = MakeInstance(mesh);
            var trunk = tree ? ForestCover.VariantTrunk(previewVariant, lod.Selected) : null;
            sceneryTrunk.Multimesh = trunk != null ? MakeInstance(trunk) : null;
            sceneryMesh.Show();
            sceneryTrunk.Visible = sceneryTrunk.Multimesh != null;
            int triangles = 0, surfaces = 0;
            var materials = new System.Collections.Generic.HashSet<Material>();
            foreach (var part in new[] { mesh, sceneryTrunk.Multimesh?.Mesh })
            {
                if (part == null) continue;
                surfaces += part.GetSurfaceCount();
                for (int i = 0; i < part.GetSurfaceCount(); i++)
                {
                    if (part.SurfaceGetMaterial(i) is { } material) materials.Add(material);
                    var arrays = part.SurfaceGetArrays(i);
                    var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    triangles += (indices.Length != 0 ? indices.Length :
                        arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length) / 3;
                }
            }
            string placement = item.Placement switch
            {
                SceneryPlacement.ForestCell => "Forest cell",
                SceneryPlacement.RockCell => "Rock cell",
                SceneryPlacement.DecorativeCell => "Single decorative prop",
                SceneryPlacement.FieldCell => "Decorative field cluster",
                _ => "Undergrowth cell"
            };
            info.Text = $"{item.Id} · {item.Category}\n{placement} · {(tree ? "Full / simplified / distant / overhead" : hasLod ? item.LodCount == 2 ? "Full / simplified" : "Full / simplified / distant" : "Full")}\n" +
                $"{surfaces} surfaces · {materials.Count} materials · {triangles:N0} triangles\nBatched in battle";
            if (item.Rock is { } rock)
                info.Text += $"\nHeight ×{rock.HeightScale:0.##} · Width ×{rock.WidthScale:0.##} · Height variation {rock.HeightVariation:P0}";
            ApplyPose();
        }

        void ApplyPose()
        {
            uint treeSeed = (uint)(seed?.Value ?? 0);
            uint shape = TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(treeSeed));
            float size = (float)scale.Value;
            var tilt = new Basis(Vector3.Back, Mathf.DegToRad((float)(lean?.Value ?? 0)));
            float vertical = size * (float)((fieldHeight?.Value ?? 100) / 100);
            var basis = tilt * new Basis(Vector3.Up, Mathf.DegToRad((float)rotation.Value)) *
                Basis.FromScale(new Vector3(size, vertical, size));
            var crown = new Transform3D(basis, Vector3.Zero);
            Color tint = item.Decoration?.Tint ?? Colors.White;
            if (tree)
            {
                var dimensions = SceneryCatalog.Appearance(previewVariant).Sample(treeSeed, shape, false);
                var palette = SceneryCatalog.Tree(previewVariant).Palette;
                int selected = foliage?.Selected ?? 0;
                bool mixture = selected > 0 && selected == item.Palette.Season.Length + 1;
                tint = selected > 0 && !mixture ? item.Palette.Season[selected - 1].Color
                    : palette.Sample(treeSeed, shape, mixture ? new SeasonalFoliage(1f, .5f, .65f) : default);
                crown = new Transform3D(basis * Basis.FromScale(dimensions.CrownScale), basis * Vector3.Up * dimensions.CrownY);
                sceneryTrunk.Multimesh?.SetInstanceTransform(0,
                    new Transform3D(basis * Basis.FromScale(dimensions.TrunkScale), basis * Vector3.Up * dimensions.TrunkY));
            }
            sceneryMesh.Multimesh.SetInstanceTransform(0, crown);
            sceneryMesh.Multimesh.SetInstanceColor(0, tint);
            var bounds = sceneryMesh.Multimesh.Mesh.GetAabb();
            sceneryTarget = crown * (bounds.Position + bounds.Size * .5f);
            if (tree) sceneryTarget.Y *= .65f;
            sceneryExtent = Mathf.Max(1f, bounds.Size.Length() * Mathf.Max(size, vertical)) + (tree ? size : 0f);
            FramePreview();
        }
    }

    // =========================================================
    // Inspect registered authoring preferences without creating editable/saveable state.
    private void AddHabitatDetails(HabitatPreferences preferences)
    {
        fields.AddChild(MenuLayout.Label("HABITAT SUITABILITY"));
        fields.AddChild(MenuLayout.Label("Read-only · procedural placement when enabled", muted: true));
        if (preferences == null)
        {
            fields.AddChild(MenuLayout.Label("Neutral — no habitat preferences or restrictions.", muted: true));
            return;
        }
        foreach (var entry in preferences.DisplayWeights())
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 6);
            fields.AddChild(row);
            var name = MenuLayout.Label(entry.Name);
            name.CustomMinimumSize = new Vector2(112, 0);
            row.AddChild(name);
            var bar = new ProgressBar { MinValue = 0, MaxValue = 1, Step = .01,
                Value = Mathf.Clamp(entry.Weight, 0f, 1f), ShowPercentage = false,
                CustomMinimumSize = new Vector2(24, 10), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
            row.AddChild(bar);
            var value = MenuLayout.Label($"{bar.Value:P0}", muted: true);
            value.CustomMinimumSize = new Vector2(38, 0);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            row.AddChild(value);
        }
        fields.AddChild(MenuLayout.Label($"Requires any: {(preferences.RequiredAny == HabitatTags.None ? "None" : preferences.RequiredAny.ToString())}", muted: true));
        fields.AddChild(MenuLayout.Label($"Excludes: {(preferences.Excluded == HabitatTags.None ? "None" : preferences.Excluded.ToString())}", muted: true));
        fields.AddChild(MenuLayout.Label("Relative weights, not spawn probabilities.", muted: true));
    }

    // Match the runtime forest batch's initial opaque tint and inactive sway.
    private static MultiMesh MakeInstance(Mesh mesh)
    {
        var instance = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = 1
        };
        instance.SetInstanceColor(0, Colors.White);
        instance.SetInstanceCustomData(0, new Color(0, 0, 0, 0));
        return instance;
    }
}
