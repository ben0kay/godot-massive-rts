// Edits the decorative cell layer using the shared world-paint stroke history.
using System.Linq;
using Godot;
using PaintCells = Godot.Collections.Dictionary<Godot.Vector2I, int>;

namespace MassiveRts;

public partial class LevelEditor
{
    private PaintCells undergrowth;
    private SceneryDefinition groundPropAsset;

    private void GroundPropControls()
    {
        var choices = SceneryCatalog.All.Where(item => SceneryCatalog.DecorativeProp(item.Id) != null).ToArray();
        groundPropAsset ??= choices[0];
        if (mode.IsAutoBattler) Heading(context, groundPropAsset.Name, 15);
        else
        {
            var picker = new OptionButton();
            context.AddChild(picker);
            foreach (var item in choices) picker.AddItem(item.Name);
            picker.Select(System.Array.IndexOf(choices, groundPropAsset));
            picker.ItemSelected += index => groundPropAsset = choices[(int)index];
            SciFiUI.StyleButton(picker, SciFiButtonStyle.Compact);
        }
        Heading(context, "Click a cell to place one prop. Right-click to remove it from this layer.", 13);
    }

    private void EditGroundProp(Vector2I cell, bool erase)
    {
        EndPaint();
        if (!paint.Contains(cell)) return;
        var layer = groundPropAsset.Decoration.Layer;
        var before = paint.Data.DecorativeCells(layer);
        if (erase && !before.ContainsKey(cell)) return;
        if (!erase)
        {
            if (before.TryGetValue(cell, out string assetId) && assetId == groundPropAsset.Id) return;
            if (!before.ContainsKey(cell) && before.Count >= SceneryLodSettings.Current.DecorationBudget(layer))
            {
                SetStatus("This decorative layer has reached its map limit.");
                return;
            }
            if (!paint.CanPlaceGroundProp(cell, groundPropAsset.Decoration))
            {
                SetStatus("Choose clear ground away from cliffs, water and solid scenery.");
                return;
            }
        }

        var after = new Godot.Collections.Dictionary<Vector2I, string>(before);
        if (erase) after.Remove(cell);
        else after[cell] = groundPropAsset.Id;
        void Apply(Godot.Collections.Dictionary<Vector2I, string> cells)
        {
            paint.Data.SetDecorativeCells(layer, cells);
            paint.RebuildUndergrowth();
        }
        Apply(after);
        Remember(() => Apply(before), () => Apply(after));
    }
    private int undergrowthPreset, undergrowthDensity = 50, undergrowthScale = 100;
    private bool undergrowthRectangle;

    private void UndergrowthControls()
    {
        var presets = new OptionButton();
        foreach (var item in SceneryCatalog.All)
            if (item.UndergrowthPreset >= 0) presets.AddItem(item.Name, item.UndergrowthPreset);
        presets.Select(presets.GetItemIndex(undergrowthPreset));
        presets.ItemSelected += index => { EndPaint(); undergrowthPreset = presets.GetItemId((int)index); };
        SciFiUI.StyleButton(presets, SciFiButtonStyle.Compact);
        context.AddChild(presets);
        Number(context, "Density (%)", undergrowthDensity, 0, 100).ValueChanged += value =>
            { EndPaint(); undergrowthDensity = (int)value; };
        Number(context, "Scale (%)", undergrowthScale, 35, 160).ValueChanged += value =>
            { EndPaint(); undergrowthScale = (int)value; };
        var rectangle = new CheckBox { Text = "Rectangle fill", ButtonPressed = undergrowthRectangle };
        rectangle.Toggled += value => { EndPaint(); undergrowthRectangle = value; };
        context.AddChild(rectangle);
    }

    private bool PaintUndergrowth(Vector2I cell, bool erase)
    {
        if (erase) return undergrowth.Remove(cell);
        if (undergrowthDensity == 0) return false;
        int stamp = undergrowthPreset | (undergrowthDensity << 8) | (undergrowthScale << 16);
        if (undergrowth.TryGetValue(cell, out int previous) && stamp == previous) return false;
        undergrowth[cell] = stamp;
        return true;
    }
}
