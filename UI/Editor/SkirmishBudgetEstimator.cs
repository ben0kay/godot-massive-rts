// Recommends credits from Red's equivalent purchase cost; Blue strength estimates are advisory only.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed class SkirmishBudgetEstimator
{
    private const int LargeBudgetThreshold = 5000, SmallStep = 50, LargeStep = 100;
    private enum Role { Melee, Ranged, Siege, Support, Other }

    internal readonly SkirmishForceEstimate Red;
    internal readonly long EquivalentCredits;
    internal readonly string[] PricingNotes;
    internal readonly bool Complete;
    private readonly SkirmishArmyBudget.Offer[] eligible;
    private readonly SkirmishArmyBudget.Offer[] sample;
    private readonly int limit;
    private readonly long strengthCeiling;
    private readonly long cheapestUnit;

    internal SkirmishBudgetEstimator(CommandSandbox map, int blueLimit, string[] allowed)
    {
        var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
        Red = new SkirmishForceEstimate(map, catalog);
        var budget = new SkirmishArmyBudget(map, SkirmishArmyBudget.DefaultArenaCapacity, blueLimit, allowed);
        limit = budget.UnitLimit;
        eligible = budget.Offers.Where(offer => offer.Unavailable == null && SkirmishForceEstimate.Rating(offer.Unit) > 0).ToArray();
        cheapestUnit = eligible.Select(offer => offer.Cost(1)).DefaultIfEmpty().Min();
        strengthCeiling = (long)limit * eligible.Select(offer => SkirmishForceEstimate.Rating(offer.Unit)).DefaultIfEmpty().Max();
        sample = eligible.GroupBy(offer => Classify(offer.Unit)).OrderBy(group => group.Key)
            .Select(group =>
            {
                var sorted = group.OrderBy(offer => SkirmishForceEstimate.Rating(offer.Unit) * (double)offer.Recipe.X / offer.Recipe.Y)
                    .ThenBy(offer => offer.Unit.Id, StringComparer.Ordinal).ToArray();
                return sorted[(sorted.Length - 1) / 2];
            }).ToArray();

        var recipes = ProductionRecipes.LoadDefault();
        var pricedGround = catalog.Definitions.Where(unit => unit != null && SkirmishForceEstimate.Rating(unit) > 0 &&
            recipes.TryGetBatch(unit.Id, out var recipe) && recipe.Y > 0).ToArray();
        var notes = new List<string>();
        bool complete = true;
        long equivalent = 0;
        foreach (var entry in Red.Entries)
        {
            if (entry.Unit != null && recipes.TryGetBatch(entry.Id, out var recipe) && recipe.Y > 0)
            {
                equivalent = checked(equivalent + SkirmishArmyBudget.BatchCost(entry.Count, recipe));
                continue;
            }

            UnitDefinition comparison = null;
            if (entry.Unit != null && !entry.Aircraft && SkirmishForceEstimate.Rating(entry.Unit) > 0 &&
                Classify(entry.Unit) != Role.Other)
                comparison = pricedGround.Where(unit => Classify(unit) == Classify(entry.Unit))
                    .OrderBy(unit => Math.Abs(unit.SizeTier - entry.Unit.SizeTier))
                    .ThenBy(unit => Math.Abs(SkirmishForceEstimate.Rating(unit) - SkirmishForceEstimate.Rating(entry.Unit)))
                    .ThenBy(unit => unit.Id, StringComparer.Ordinal).FirstOrDefault();
            string name = entry.Unit?.DisplayName ?? entry.Id;
            if (comparison == null)
            {
                complete = false;
                notes.Add($"{name} ×{entry.Count:N0} has no comparable Fabricator price.");
                continue;
            }
            recipes.TryGetBatch(comparison.Id, out var quote);
            long estimate = (long)Math.Ceiling((decimal)entry.Count * SkirmishForceEstimate.Rating(entry.Unit) *
                quote.Y / ((decimal)SkirmishForceEstimate.Rating(comparison) * quote.X));
            equivalent = checked(equivalent + estimate);
            notes.Add($"{name} ×{entry.Count:N0} ≈ {estimate:N0} CR using {comparison.DisplayName} CR per rating.");
        }

        Complete = complete;
        PricingNotes = notes.ToArray();
        EquivalentCredits = equivalent;
    }

    internal int Suggested(double difficulty, double adjustment)
    {
        if (!Complete || EquivalentCredits <= 0 || limit <= 0 || eligible.Length == 0) return 0;
        // A sample mix must never inflate the unrestricted player budget.
        double amount = EquivalentCredits * difficulty * adjustment / 10000;
        int step = amount < LargeBudgetThreshold ? SmallStep : LargeStep;
        return amount > int.MaxValue - step ? 0 : (int)(Math.Ceiling(amount / step) * step);
    }

    internal long SampleStrength(long credits)
    {
        if (sample.Length == 0) return 0;
        long strength = 0;
        for (int i = 0; i < sample.Length; i++)
        {
            var offer = sample[i];
            long share = credits / sample.Length + (i < credits % sample.Length ? 1 : 0);
            int slots = limit / sample.Length + (i < limit % sample.Length ? 1 : 0);
            long count = Math.Min(slots, share * offer.Recipe.X / offer.Recipe.Y);
            strength += count * SkirmishForceEstimate.Rating(offer.Unit);
        }
        return strength;
    }

    internal string Warning(int suggested)
    {
        if (limit == 0 || sample.Length == 0) return "The whitelist or ground capacity leaves no purchasable Blue combat roster.";
        if (suggested > 0 && suggested < cheapestUnit) return $"The allowance cannot buy an eligible unit. At least {cheapestUnit:N0} CR is needed.";
        if (strengthCeiling < Red.Strength) return $"Blue’s {limit:N0}-unit limit makes parity impossible with the eligible roster.";
        if (suggested <= 0 || Red.Strength <= 0) return "";
        var warnings = new List<string>();
        if (SampleStrength(suggested) < Red.Strength)
            warnings.Add("The illustrative Blue mix falls short of Red’s rating. This does not increase the suggested budget.");
        // Flag an affordable single-type army, not an upper bound for mixed armies.
        long strongest = 0, strongestCount = 0;
        string strongestName = "";
        foreach (var offer in eligible)
        {
            long count = Math.Min(limit, (long)suggested * offer.Recipe.X / offer.Recipe.Y);
            long strength = count * SkirmishForceEstimate.Rating(offer.Unit);
            if (strength <= strongest) continue;
            strongest = strength;
            strongestCount = count;
            strongestName = offer.Unit.DisplayName;
        }
        if (strongest > Red.Strength * 1.25)
            warnings.Add($"Concentrated purchase: {strongestCount:N0} × {strongestName} has {strongest:N0} rating ({(double)strongest / Red.Strength:P0} of Red). Review prices or allowed units if needed.");
        return string.Join("\n", warnings);
    }

    private static Role Classify(UnitDefinition unit)
    {
        if (unit.ShieldEmitterEnabled || unit.Id == RuntimeUnitCatalog.RallyCommanderId) return Role.Support;
        if ((unit.AllowedTargets & TargetCategory.Structures) != 0 &&
            ((unit.AllowedTargets & TargetCategory.Units) == 0 || unit.PreferredTarget == TargetPreference.Structures)) return Role.Siege;
        if ((unit.AllowedTargets & TargetCategory.Units) == 0) return Role.Other;
        return unit.Style == AttackStyle.Ranged ? Role.Ranged : Role.Melee;
    }
}
