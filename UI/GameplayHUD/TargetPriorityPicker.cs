// Builds a tier picker shared by deployment and live selection.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class TargetPriorityPicker
{
    internal const int Mixed = 256;
    internal static OptionButton Create(RuntimeUnitCatalog catalog)
    {
        var picker = new OptionButton { FocusMode = Control.FocusModeEnum.None, TooltipText = "Target priority · falls back to the nearest eligible enemy" };
        picker.AddItem("Nearest", 0);
        var tiers = new SortedSet<byte> { 2, 3, 4, 5, 6, 8, 10 };
        for (int i = 0; i < catalog.Count; i++)
            tiers.Add(UnitState.TierPriority(catalog[i].SizeTier));
        foreach (byte tier in tiers) picker.AddItem($"Tier {tier / 2f:0.#}", tier);
        picker.AddItem("Mixed", Mixed);
        picker.SetItemDisabled(picker.ItemCount - 1, true);
        return picker;
    }

    internal static void ShowValue(OptionButton picker, int value)
    {
        int index = picker.GetItemIndex(value);
        if (index < 0) index = 0;
        if (picker.Selected != index) picker.Select(index);
    }
}
