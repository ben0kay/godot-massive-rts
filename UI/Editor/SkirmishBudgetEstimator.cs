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
    internal readonly long GroundCredits, AircraftCredits, ReserveCredits, DefenseCredits;
    internal long EquivalentCredits => checked(GroundCredits + AircraftCredits + ReserveCredits + DefenseCredits);
    internal readonly string[] PricingNotes;
    internal readonly bool Complete;
    private readonly SkirmishArmyBudget.Offer[] eligible;
    private readonly SkirmishArmyBudget.Offer[] sample;
    private readonly int limit;
    private readonly long strengthCeiling;
    private readonly long cheapestUnit;

    internal SkirmishBudgetEstimator(CommandSandbox map, int blueLimit, string[] allowed)
    {
        var catalog = EntityCreditPricing.LoadUnits();
        Red = new SkirmishForceEstimate(map, catalog);
        var budget = new SkirmishArmyBudget(map, SkirmishArmyBudget.DefaultArenaCapacity, blueLimit, allowed);
        limit = budget.UnitLimit;
        eligible = budget.Offers.Where(offer => offer.Unavailable == null && SkirmishForceEstimate.Rating(offer.Unit) > 0).ToArray();
        cheapestUnit = eligible.Select(offer => offer.Cost(1)).DefaultIfEmpty().Min();
        strengthCeiling = (long)limit * eligible.Select(offer => SkirmishForceEstimate.Rating(offer.Unit)).DefaultIfEmpty().Max();
        sample = eligible.GroupBy(offer => Classify(offer.Unit)).OrderBy(group => group.Key)
            .Select(group =>
            {
                var sorted = group.OrderBy(offer => SkirmishForceEstimate.Rating(offer.Unit) / (double)offer.Price)
                    .ThenBy(offer => offer.Unit.Id, StringComparer.Ordinal).ToArray();
                return sorted[(sorted.Length - 1) / 2];
            }).ToArray();

        var priced = catalog.ReadRoster().All
            .Where(entry => EntityCreditPricing.IsConfigured(entry.Definition.CreditPrice) &&
                SkirmishForceEstimate.Rating(entry.Definition) > 0).ToArray();
        var notes = new List<string>();
        bool complete = true;
        foreach (var entry in Red.Entries)
        {
            int price = entry.Unit?.CreditPrice ?? 0;
            if (!EntityCreditPricing.IsConfigured(price))
            {
                string name = entry.Unit?.DisplayName ?? entry.Id;
                int rating = SkirmishForceEstimate.Rating(entry.Unit);
                var comparison = rating == 0 ? null : priced.Where(candidate => (candidate.Domain == UnitDomain.Air) == entry.Aircraft)
                    .Select(candidate => candidate.Definition)
                    .Where(unit => entry.Aircraft || Classify(unit) == Classify(entry.Unit))
                    .OrderBy(unit => Math.Abs(SkirmishForceEstimate.Rating(unit) - rating))
                    .ThenBy(unit => unit.Id, StringComparer.Ordinal).FirstOrDefault();
                if (comparison == null)
                {
                    complete = false;
                    notes.Add($"{name} ×{entry.Count:N0} has no configured price or comparable rating and is excluded.");
                    continue;
                }
                price = (int)Math.Clamp(Math.Ceiling((decimal)rating * comparison.CreditPrice /
                    SkirmishForceEstimate.Rating(comparison)), 1, EntityCreditPricing.Maximum);
                notes.Add($"{name} ×{entry.Count:N0} estimated at {price:N0} CR/unit using {comparison.DisplayName}.");
            }
            long starting = EntityCreditPricing.Cost(entry.Starting, price);
            if (entry.Aircraft) AircraftCredits = checked(AircraftCredits + starting);
            else GroundCredits = checked(GroundCredits + starting);
            ReserveCredits = checked(ReserveCredits + EntityCreditPricing.Cost(entry.Reserve, price));
        }

        foreach (var placed in Red.DefenseDefinitions
            .GroupBy(defense => defense?.Id ?? "", StringComparer.Ordinal))
        {
            var authored = placed.First();
            var defense = authored == null || string.IsNullOrEmpty(authored.ResourcePath) ? authored :
                ResourceLoader.Load<BuildingDefinition>(authored.ResourcePath, cacheMode: ResourceLoader.CacheMode.IgnoreDeep) ?? authored;
            if (defense != null && (defense.Id == "citadel" ||
                !(defense.AttacksSoldiers || defense.AirMissileMagazine > 0 || defense.ShieldEmitterEnabled))) continue;
            if (defense == null || !EntityCreditPricing.IsConfigured(defense.CreditValue))
            {
                complete = false;
                notes.Add($"{defense?.DisplayName ?? "Unknown defense"} ×{placed.Count():N0} has no Credit valuation and is excluded.");
                continue;
            }
            DefenseCredits = checked(DefenseCredits + EntityCreditPricing.Cost(placed.Count(), defense.CreditValue));
        }

        Complete = complete;
        PricingNotes = notes.ToArray();
    }

    internal int Suggested(double difficulty, double adjustment)
    {
        if (EquivalentCredits <= 0 || limit <= 0 || eligible.Length == 0) return 0;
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
            long count = Math.Min(slots, share / offer.Price);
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
            long count = Math.Min(limit, (long)suggested / offer.Price);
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
