// Shared explicit calculate/apply controls for the two unit-authoring interfaces.
using System;
using Godot;

namespace MassiveRts;

internal static class BattleRatingControls
{
    internal static void Add(Container parent, UnitDefinition unit, SpinBox rating)
    {
        var controls = new HBoxContainer();
        parent.AddChild(controls);
        controls.AddChild(MenuLayout.Label("Recommendation ×"));
        var multiplier = new SpinBox { MinValue = .1, MaxValue = 5, Step = .05, Value = 1 };
        controls.AddChild(multiplier);
        var estimate = MenuLayout.Label("Calculate from current draft stats.", muted: true);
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

        parent.AddChild(UIButtonFactory.Create("Calculate Recommended Rating", () => Calculate(false), UIButtonStyle.Compact));
        parent.AddChild(UIButtonFactory.Create("Apply Recommended Rating", () => Calculate(true), UIButtonStyle.Compact));
    }
}
