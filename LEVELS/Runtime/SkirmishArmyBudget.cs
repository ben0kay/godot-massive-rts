// Holds the transient Blue selection and validates it against authored level and Fabricator limits.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed class SkirmishArmyBudget
{
    internal readonly record struct Offer(UnitDefinition Unit, Vector3I Recipe, string Unavailable)
    {
        internal long Cost(int count) => BatchCost(count, Recipe);
    }

    internal static long BatchCost(long count, Vector3I recipe) =>
        checked((count * recipe.Y + recipe.X - 1) / recipe.X);

    private readonly Dictionary<string, Offer> offers;
    private readonly Dictionary<string, int> quantities = new();
    private readonly int unitLimit;
    internal static int DefaultArenaCapacity =>
        Math.Clamp(GD.Load<BenchmarkConfig>("res://BENCHMARK/CONFIG/DefaultBenchmark.tres").MaxSoldiers, 1000, 100000);

    internal int UnitLimit => unitLimit;
    internal readonly int Credits;
    internal long Strength { get; private set; }
    internal int Selected { get; private set; }
    internal long Spent { get; private set; }
    internal IEnumerable<Offer> Offers => offers.Values;

    internal SkirmishArmyBudget(CommandSandbox map, int arenaCapacity, int? blueLimit = null, string[] allowedOverride = null)
    {
        var rules = map.AutoBattlerRules;
        Credits = rules.SkirmishCredits;
        long red = map.GetNodeOrNull<Node3D>("StartingUnits")?.GetChildren().OfType<CommandUnitPlacement>()
            .Where(group => group.Faction == CommandUnitPlacement.Team.Red).Sum(group => (long)group.SoldierCount) ?? 0;
        long staged = RedReserveFormation.Groups(map).Sum(group => (long)group.SoldierCount);
        long reserves = staged > 0 ? staged : Math.Max(0, rules.RedReserveCount);
        unitLimit = (int)Math.Clamp(Math.Min((long)(blueLimit ?? rules.BlueUnitLimit), arenaCapacity - red - reserves), 0, arenaCapacity);
        var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
        var prices = ProductionRecipes.LoadDefault();
        var allowed = allowedOverride ?? rules.AllowedBlueUnitIds ?? Array.Empty<string>();
        offers = new();
        foreach (var unit in catalog.Definitions.Concat(catalog.Aircraft))
        {
            if (unit == null || (allowed.Length > 0 && !allowed.Contains(unit.Id))) continue;
            string unavailable = null;
            if (!prices.TryGetBatch(unit.Id, out var recipe) || recipe.Y <= 0)
                unavailable = "No Fabricator price";
            else if (catalog.Aircraft.Contains(unit))
                unavailable = "Aircraft deployment unavailable";
            offers.TryAdd(unit.Id, new Offer(unit, recipe, unavailable));
        }
    }

    internal int Quantity(string id) => quantities.GetValueOrDefault(id);

    internal int Maximum(Offer offer)
    {
        if (offer.Unavailable != null) return 0;
        int current = Quantity(offer.Unit.Id);
        long available = Credits - Spent + offer.Cost(current);
        long affordable = available <= 0 ? 0 : checked(available * offer.Recipe.X) / offer.Recipe.Y;
        return (int)Math.Min(affordable, unitLimit - Selected + current);
    }

    internal void SetQuantity(string id, int count)
    {
        if (!offers.TryGetValue(id, out var offer) || offer.Unavailable != null || count < 0 || count > Maximum(offer))
            throw new InvalidOperationException("The selected army exceeds its budget or contains unavailable units.");
        int previous = Quantity(id);
        Spent += offer.Cost(count) - offer.Cost(previous);
        Selected += count - previous;
        Strength += (long)(count - previous) * SkirmishForceEstimate.Rating(offer.Unit);
        if (count == 0) quantities.Remove(id);
        else quantities[id] = count;
    }

    internal void ValidateMap()
    {
        if (Credits <= 0 || !Offers.Any(offer => Maximum(offer) > 0))
            throw new InvalidOperationException("The Skirmish budget, allowed units and troop limits must allow at least one priced unit.");
    }

    internal Dictionary<string, int> CopySelection() => new(quantities);
}
