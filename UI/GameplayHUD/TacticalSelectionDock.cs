// Displays the current selection and renders one cached unit portrait on demand.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class TacticalSelectionDock : VBoxContainer
{
    private readonly Dictionary<byte, Mesh> portraits = new();
    private Label title, stats;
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
            TacticalHudStyle.Set(title, $"{selected.Count:N0} units selected");
            picture.Hide();
            stats.Hide();
            return;
        }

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
}
