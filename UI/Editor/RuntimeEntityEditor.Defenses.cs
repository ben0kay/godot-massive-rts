// Inspects registered defense geometry in the Entity Editor's shared 3D viewport.
using System;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class RuntimeEntityEditor
{
    private bool showDefenses;
    private OptionButton defenseChoice;
    private DefenseRenderer defenseRenderer;
    private BuildingDefinition[] defenseItems;

    private void PopulateDefenses()
    {
        var catalog = GD.Load<BuildingCatalog>("res://WORLD/BUILDINGS/CATALOG/DefaultBuildingCatalog.tres");
        defenseItems = catalog?.Definitions.Where(item => item?.VisualProvider != null).ToArray()
            ?? Array.Empty<BuildingDefinition>();
        defenseChoice.Clear();
        foreach (var item in defenseItems) defenseChoice.AddItem(item.DisplayName);
        defenseChoice.Disabled = defenseItems.Length == 0;
        if (defenseItems.Length > 0) defenseChoice.Select(0);
        SelectDefense();
    }

    private void SelectDefense()
    {
        ClearSceneryFields();
        defenseRenderer.ShowPreviewMarker(false, Vector3.Zero, Factions.Blue);
        defenseRenderer.HideRegisteredVisual(0);
        if (defenseChoice.Selected < 0) return;
        var definition = defenseItems[defenseChoice.Selected];
        var provider = definition.VisualProvider;
        int width = Mathf.Clamp(definition.Width, 1, 16);
        int depth = Mathf.Clamp(definition.Depth, 1, 16);
        var area = new ObstacleRectangle(0, 0, width, depth);
        float height = CommandLaserPlacement.BaseHeight;
        Vector3 pivot = DefenseRenderer.Pivot(area, height);
        sceneryTarget = pivot - Vector3.Up * .4f;
        sceneryExtent = Mathf.Max(width, depth) * DeploymentLayout.CellSize * 1.25f;
        sceneryPan = Vector3.Zero;
        zoom = 1f;
        fields.AddChild(MenuLayout.Label($"{width} × {depth} cells · {definition.Health:0} HP", muted: true));
        if (definition.AttacksSoldiers)
        {
            fields.AddChild(MenuLayout.Label(
                $"{definition.MinimumRange:0.#}–{definition.MaximumRange:0.#} range · {definition.Damage:0.#} damage · {definition.ShotsPerSecond:0.##} shots/s",
                muted: true));
        }
        if (definition.AirMissileMagazine > 0)
            fields.AddChild(MenuLayout.Label($"{definition.MaximumRange:0.#} air range · {definition.AirMissileMagazine} missiles per magazine", muted: true));
        var faction = new OptionButton();
        faction.AddItem("Blue", Factions.Blue);
        faction.AddItem("Red", Factions.Red);
        faction.AddItem("Green", Factions.Green);
        faction.Select(0);
        SciFiUI.StyleButton(faction, SciFiButtonStyle.Compact);
        fields.AddChild(faction);

        HSlider turret = provider.HeadMesh != null ? PoseSlider("Turret rotation", -180, 180) : null;
        HSlider weapon = provider.AimElevation ? PoseSlider("Weapon elevation", -45, 45) : null;
        OptionButton variant = null;
        if (provider.BaseVariantCount > 1)
        {
            variant = new OptionButton();
            for (int i = 0; i < provider.BaseVariantCount; i++) variant.AddItem($"Variant {i + 1}");
            variant.Select(provider.BaseVariant(area));
            SciFiUI.StyleButton(variant, SciFiButtonStyle.Compact);
            fields.AddChild(variant);
        }
        var quality = new OptionButton();
        foreach (string tier in new[] { "Full detail", "Reduced detail", "Minimal detail", "Strategic symbol" })
            quality.AddItem(tier);
        quality.Select(0);
        SciFiUI.StyleButton(quality, SciFiButtonStyle.Compact);
        fields.AddChild(quality);
        var meshStats = MenuLayout.Label("", muted: true);
        fields.AddChild(meshStats);
        if (variant != null) variant.ItemSelected += _ => ShowPose();
        quality.ItemSelected += _ => ShowPose();
        faction.ItemSelected += _ => ShowPose();
        if (turret != null) turret.ValueChanged += _ => Aim();
        if (weapon != null) weapon.ValueChanged += _ => Aim();
        ShowPose();
        FramePreview();

        HSlider PoseSlider(string label, int min, int max)
        {
            fields.AddChild(MenuLayout.Label(label));
            var slider = new HSlider { MinValue = min, MaxValue = max, Step = 1, Value = 0 };
            SciFiUI.StyleSlider(slider);
            fields.AddChild(slider);
            return slider;
        }

        void ShowPose()
        {
            byte team = (byte)faction.GetSelectedId();
            defenseRenderer.SetPreviewQuality((UnitLodTier)Math.Min(quality.Selected, 2));
            defenseRenderer.ShowRegisteredVisual(0, area, team, height, 0f, provider, variant?.Selected);
            defenseRenderer.SetAirAmmo(0, definition.AirMissileMagazine, 0);
            defenseRenderer.ShowPreviewMarker(quality.Selected == 3, pivot, team);
            meshStats.Text = defenseRenderer.PreviewStats(0);
            Aim();
        }

        void Aim() => defenseRenderer.Aim(0, pivot, Mathf.DegToRad((float)(turret?.Value ?? 0)),
            beamSlope: Mathf.Tan(Mathf.DegToRad((float)(weapon?.Value ?? 0))));
    }
}
