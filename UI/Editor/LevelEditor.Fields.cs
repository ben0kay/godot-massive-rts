// Paints scenery field stamps independently of ordinary vegetation and gameplay terrain.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using FieldAppearance = Godot.Collections.Dictionary<Godot.Vector2I, Godot.Vector4>;
using FieldStamps = Godot.Collections.Dictionary<Godot.Vector2I, string>;

namespace MassiveRts;

public partial class LevelEditor
{
    private SceneryDefinition fieldBrushAsset;
    private int fieldBrushRadius = 2;
    private readonly Dictionary<string, Vector4> fieldBrushGrowth = new(StringComparer.Ordinal);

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

        SciFiUI.StyleButton(picker, SciFiButtonStyle.Compact);
        Number(context, "Brush radius (cells)", fieldBrushRadius, 1, 12).ValueChanged += value =>
            fieldBrushRadius = (int)value;
        var appearance = new VBoxContainer();
        context.AddChild(appearance);
        picker.ItemSelected += index =>
        {
            fieldBrushAsset = choices[(int)index];
            AddGrowthControls();
        };
        AddGrowthControls();
        var instruction = Heading(context, "Left-click to paint or update the selected field type. Right-click to erase.", 13);
        instruction.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        void AddGrowthControls()
        {
            foreach (var child in appearance.GetChildren())
            {
                appearance.RemoveChild(child);
                child.QueueFree();
            }
            var asset = fieldBrushAsset;
            var growth = asset.Field.Visual.Growth;
            if (growth == null) return;
            var selected = BrushGrowth(asset);
            if (growth.SupportsDensity)
                Number(appearance, "Plant density (%)", selected.X * 100, growth.MinimumDensity * 100, growth.MaximumDensity * 100)
                    .ValueChanged += value =>
                    {
                        selected.X = (float)value / 100f;
                        fieldBrushGrowth[asset.Id] = selected;
                    };
            if (growth.SupportsHeight)
                Number(appearance, "Plant height (%)", selected.Y * 100, growth.MinimumHeight * 100, growth.MaximumHeight * 100)
                    .ValueChanged += value =>
                    {
                        selected.Y = (float)value / 100f;
                        fieldBrushGrowth[asset.Id] = selected;
                    };
        }
    }

    private Vector4 BrushGrowth(SceneryDefinition asset) =>
        fieldBrushGrowth.TryGetValue(asset.Id, out var selected) ? selected : asset.Field.Visual.Growth.Defaults;

    // =========================================================
    private void EditFieldBrush(Vector2I center, bool erase)
    {
        EndPaint();
        var before = paint.Data.SceneryFieldCells;
        var after = new FieldStamps(before);
        var beforeAppearance = paint.Data.SceneryFieldAppearance;
        var afterAppearance = new FieldAppearance(beforeAppearance);
        var cells = new List<Vector2I>();
        int radius = fieldBrushRadius - 1;
        for (int z = -radius; z <= radius; z++)
        for (int x = -radius; x <= radius; x++)
        {
            var cell = center + new Vector2I(x, z);
            if (paint.Contains(cell)) cells.Add(cell);
        }
        bool changed = false, occupancyChanged = false;
        if (erase)
        {
            foreach (var cell in cells)
            {
                occupancyChanged |= after.Remove(cell);
                changed |= afterAppearance.Remove(cell);
            }
        }
        else
        {
            var visual = fieldBrushAsset?.Field.Visual;
            if (visual?.ClusterProvider == null) return;
            int cap = SceneryLodSettings.Current.FieldBudget;
            if (cap <= 0) { SetStatus("Scenery fields are disabled in scenery settings."); return; }
            var growth = visual.Growth;
            if (growth != null)
                foreach (var cell in cells)
                    if (after.TryGetValue(cell, out var id) && id == fieldBrushAsset.Id)
                        changed |= ApplyGrowth(cell, preserveDistribution: true);
            cells.RemoveAll(after.ContainsKey);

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
                if (used + clusters > cap || own + clusters > visual.InstanceBudget) break;
                after[cell] = fieldBrushAsset.Id;
                if (growth != null) ApplyGrowth(cell, preserveDistribution: false);
                else afterAppearance.Remove(cell);
                used += clusters;
                own += clusters;
                occupancyChanged = true;
            }

            bool ApplyGrowth(Vector2I cell, bool preserveDistribution)
            {
                var value = BrushGrowth(fieldBrushAsset);
                if (preserveDistribution && afterAppearance.TryGetValue(cell, out var previous))
                {
                    value.Z = previous.Z;
                    value.W = previous.W;
                }
                value = growth.Normalize(value);
                if (value == growth.Defaults) return afterAppearance.Remove(cell);
                if (afterAppearance.TryGetValue(cell, out var current) && current == value) return false;
                afterAppearance[cell] = value;
                return true;
            }
        }
        if (!changed && !occupancyChanged)
        {
            SetStatus(erase ? "No field cells to erase." : "No available field cells: check terrain clearance or field limits.");
            return;
        }
        void Apply(FieldStamps stamps, FieldAppearance appearance)
        {
            paint.Data.SetSceneryFields(stamps, appearance);
            paint.RebuildUndergrowth();
        }
        var next = occupancyChanged ? after : before;
        Apply(next, afterAppearance);
        Remember(() => Apply(before, beforeAppearance), () => Apply(next, afterAppearance));
    }
}
