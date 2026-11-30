// Renders the attempt's universal medal slots above the battle metrics.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed partial class BattleMedalsView : VBoxContainer
{
    private readonly Label heading = TacticalHudStyle.Label("", 14, TacticalHudStyle.Silver);
    private readonly HFlowContainer slots = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };

    internal BattleMedalsView()
    {
        AddThemeConstantOverride("separation", 8);
        AddChild(heading);
        slots.AddThemeConstantOverride("h_separation", 12);
        slots.AddThemeConstantOverride("v_separation", 8);
        AddChild(slots);
    }

    internal void ShowResults(IReadOnlyList<MedalResult> results, bool test)
    {
        foreach (Node child in slots.GetChildren())
        {
            slots.RemoveChild(child);
            child.QueueFree();
        }

        int earnedCount = 0;
        foreach (var (medal, earned) in results)
        {
            if (earned) earnedCount++;
            var icon = new TextureRect
            {
                Texture = medal.Icon, CustomMinimumSize = new Vector2(72, 72),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Stop,
                Modulate = earned ? Colors.White : new Color("626b78"),
                TooltipText = $"{medal.DisplayName} · {(earned ? "Earned" : "Unearned")}\n{medal.Description}"
            };
            slots.AddChild(icon);
        }

        heading.Text = $"MEDALS EARNED · {earnedCount}/{results.Count} · {(test ? "TEST ATTEMPT" : "THIS ATTEMPT")}";
        Visible = results.Count > 0;
    }
}
