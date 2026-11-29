// Displays the current selection and renders one cached unit portrait on demand.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class TacticalSelectionDock : VBoxContainer
{
    private readonly Dictionary<byte, Mesh> portraits = new();
    private Label title, stats, combinedKills;
    private VBoxContainer groupDetail;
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

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var panel = TacticalHudStyle.Panel(this, TacticalHudStyle.Silver);
        panel.CustomMinimumSize = new Vector2(136, 0);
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
        groupDetail = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        groupDetail.AddThemeConstantOverride("separation", 4);
        panel.AddChild(groupDetail);
        combinedKills = TacticalHudStyle.Label("", 13, TacticalHudStyle.Text);
        groupDetail.AddChild(combinedKills);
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

    internal void Refresh(UnitState units, HashSet<int> selected)
    {
        if (selected.Count == 0) { Hide(); return; }
        Show();
        if (selected.Count > 1)
        {
            picture.Hide();
            stats.Hide();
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
        if (portraitType == type) return;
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
    private void RefreshGroup(UnitState units, HashSet<int> selected)
    {
        if (previousSelectionCount != selected.Count)
        {
            previousSelectionCount = selected.Count;
            TacticalHudStyle.Set(title, $"{selected.Count:N0} units selected");
        }
        Array.Clear(typeCounts);
        long kills = 0;
        foreach (int id in selected)
        {
            typeCounts[units.Type[id]]++;
            kills += units.KillCount(id);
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
                var icon = new UnitPlacementBar.UnitSilhouette { MouseFilter = MouseFilterEnum.Ignore };
                icon.SetAircraft(units.Catalog.Definition(type));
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
            typeRows[type].TooltipText = $"{units.Catalog[type].Name} ×{count:N0}";
            typeRows[type].Show();
        }
    }

}
