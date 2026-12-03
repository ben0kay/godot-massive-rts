// Paints scenery field stamps independently of ordinary vegetation and gameplay terrain.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using FieldStamps = Godot.Collections.Dictionary<Godot.Vector2I, string>;

namespace MassiveRts;

public partial class LevelEditor
{
    private SceneryDefinition fieldBrushAsset;
    private int fieldBrushRadius = 2;

    // =========================================================
    private void FieldBrushControls()
    {
        var choices = SceneryCatalog.All.Where(item => item.Field?.Visual?.ClusterProvider != null).ToArray();
        if (choices.Length == 0)
        {
            Heading(context, "No field assets are registered.", 13);
            return;
        }
        if (!choices.Contains(fieldBrushAsset)) fieldBrushAsset = choices[0];
        var picker = new OptionButton();
        context.AddChild(picker);
        foreach (var asset in choices) picker.AddItem(asset.Name);
        picker.Select(Array.IndexOf(choices, fieldBrushAsset));
        picker.ItemSelected += index => fieldBrushAsset = choices[(int)index];
        SciFiUI.StyleButton(picker, SciFiButtonStyle.Compact);
        Number(context, "Brush radius (cells)", fieldBrushRadius, 1, 12).ValueChanged += value =>
            fieldBrushRadius = (int)value;
        Heading(context, "Left-click to stamp a square patch. Right-click to erase field cells only. Undo/redo supported.", 13);
    }

    // =========================================================
    private void EditFieldBrush(Vector2I center, bool erase)
    {
        EndPaint();
        var before = paint.Data.SceneryFieldCells;
        var after = new FieldStamps(before);
        var cells = new List<Vector2I>();
        int radius = fieldBrushRadius - 1;
        for (int z = -radius; z <= radius; z++)
        for (int x = -radius; x <= radius; x++)
        {
            var cell = center + new Vector2I(x, z);
            if (paint.Contains(cell)) cells.Add(cell);
        }
        bool changed = false;
        if (erase)
        {
            foreach (var cell in cells) changed |= after.Remove(cell);
        }
        else
        {
            var visual = fieldBrushAsset?.Field.Visual;
            if (visual?.ClusterProvider == null) return;
            int cap = SceneryLodSettings.Current.FieldBudget;
            if (cap <= 0) { SetStatus("Scenery fields are disabled in scenery settings."); return; }
            int clusters = Math.Clamp(visual.ClustersPerCell, 1, 4);
            int used = 0, own = 0;
            foreach (var entry in after)
            {
                var existing = SceneryCatalog.FieldAsset(entry.Value)?.Field.Visual;
                if (existing == null) continue;
                used += Math.Clamp(existing.ClustersPerCell, 1, 4);
                if (entry.Value == fieldBrushAsset.Id) own += clusters;
            }
            foreach (var cell in paint.EligibleFieldBrush(cells, visual))
            {
                if (after.ContainsKey(cell)) continue; // Erase first to replace another field type.
                if (used + clusters > cap || own + clusters > visual.InstanceBudget) break;
                after[cell] = fieldBrushAsset.Id;
                used += clusters;
                own += clusters;
                changed = true;
            }
        }
        if (!changed)
        {
            SetStatus(erase ? "No field cells to erase." : "No available field cells: check terrain clearance or field limits.");
            return;
        }
        void Apply(FieldStamps stamps)
        {
            paint.Data.SceneryFieldCells = stamps;
            paint.RebuildUndergrowth();
        }
        Apply(after);
        Remember(() => Apply(before), () => Apply(after));
    }
}
