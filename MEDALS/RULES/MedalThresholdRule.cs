// Evaluates a configurable inclusive threshold against a shared battle metric.
using System;
using Godot;

namespace MassiveRts;

[GlobalClass]
public sealed partial class MedalThresholdRule : MedalRule
{
    public enum BattleMetric { LiveCommands, Casualties, SurvivalFraction, EnemyStrengthRatio, BattleSeconds }
    public enum Comparison { AtMost, AtLeast }

    [Export] public BattleMetric Metric { get; set; }
    [Export] public Comparison Direction { get; set; }
    [Export] public double Threshold { get; set; }

    internal override bool IsValid => Enum.IsDefined(Metric) && Enum.IsDefined(Direction)
        && double.IsFinite(Threshold) && Threshold >= 0
        && (Metric != BattleMetric.SurvivalFraction || Threshold <= 1)
        && (Metric is not (BattleMetric.LiveCommands or BattleMetric.Casualties) || Threshold == Math.Truncate(Threshold));

    internal override bool IsMet(in BattleMedalStatistics stats)
    {
        double value = Metric switch
        {
            BattleMetric.LiveCommands when stats.AcceptedLiveCommands >= 0 => stats.AcceptedLiveCommands,
            BattleMetric.Casualties when stats.HasForceTotals => stats.Casualties,
            BattleMetric.SurvivalFraction when stats.HasForceTotals => (double)stats.Survivors / stats.Committed,
            BattleMetric.EnemyStrengthRatio when stats.BlueStartingRating > 0 && stats.EnemyStartingRating > 0 =>
                (double)stats.EnemyStartingRating / stats.BlueStartingRating,
            BattleMetric.BattleSeconds when stats.Seconds >= 0 => stats.Seconds,
            _ => double.NaN
        };
        return double.IsFinite(value) && (Direction == Comparison.AtMost ? value <= Threshold : value >= Threshold);
    }
}
