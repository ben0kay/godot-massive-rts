// Shared explicit calculate/apply controls for the two unit-authoring interfaces.
using System;
using Godot;

namespace MassiveRts;

internal static class BattleRatingControls
{
    internal static void Add(Container parent, UnitDefinition unit, SpinBox rating, bool sciFi = false)
    {
        // MenuLayout labels wrap by default. A compact field caption must keep
        // its natural width instead of collapsing to a single character column.
        var controls = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        controls.AddThemeConstantOverride("separation", 8);
        parent.AddChild(controls);
        var caption = MenuLayout.Label("Recommendation ×");
        caption.AutowrapMode = TextServer.AutowrapMode.Off;
        caption.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        controls.AddChild(caption);
        var multiplier = new SpinBox
        {
            MinValue = .1, MaxValue = 5, Step = .05, Value = 1,
            CustomMinimumSize = new Vector2(120, 0),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        controls.AddChild(multiplier);
        var estimate = MenuLayout.Label("Calculate from current draft stats.", muted: true);
        estimate.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(estimate);

        void Calculate(bool apply)
        {
            try
            {
                var recommendation = BattleRatingCalculator.Calculate(unit, multiplier.Value);
                estimate.Text = recommendation.Summary;
                if (apply) rating.Value = recommendation.Recommended;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                estimate.Text = error.Message;
            }
        }

        if (sciFi)
        {
            var actions = new HBoxContainer();
            actions.AddThemeConstantOverride("separation", 6);
            parent.AddChild(actions);
            var calculate = UIButtonFactory.CreateSciFi("Calculate", () => Calculate(false), SciFiButtonStyle.Compact);
            var apply = UIButtonFactory.CreateSciFi("Apply recommendation", () => Calculate(true), SciFiButtonStyle.Primary);
            foreach (var button in new[] { calculate, apply })
            {
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                button.CustomMinimumSize = new Vector2(0, 28);
                actions.AddChild(button);
            }
        }
        else
        {
            parent.AddChild(UIButtonFactory.Create("Calculate Recommended Rating", () => Calculate(false), UIButtonStyle.Compact));
            parent.AddChild(UIButtonFactory.Create("Apply Recommended Rating", () => Calculate(true), UIButtonStyle.Compact));
        }
    }
}
