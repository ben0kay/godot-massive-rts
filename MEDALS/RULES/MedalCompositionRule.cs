// Counts stable unit types with a meaningful share of the committed force.
using System;
using Godot;

namespace MassiveRts;

[GlobalClass]
public sealed partial class MedalCompositionRule : MedalRule
{
    [Export] public int MinimumDistinctUnitTypes { get; set; } = 5;
    [Export] public double MinimumUnitTypeFraction { get; set; } = .05;

    internal override bool IsValid => MinimumDistinctUnitTypes > 0
        && double.IsFinite(MinimumUnitTypeFraction) && MinimumUnitTypeFraction is > 0 and <= 1
        && MinimumDistinctUnitTypes * MinimumUnitTypeFraction <= 1;

    internal override bool IsMet(in BattleMedalStatistics stats)
    {
        if (stats.Committed <= 0 || stats.Composition == null) return false;
        long total = 0;
        int qualifying = 0;
        foreach (var (id, count) in stats.Composition)
        {
            if (string.IsNullOrWhiteSpace(id) || count <= 0) return false;
            total += count;
            if ((double)count / stats.Committed >= MinimumUnitTypeFraction) qualifying++;
        }
        return total == stats.Committed && qualifying >= MinimumDistinctUnitTypes;
    }
}
