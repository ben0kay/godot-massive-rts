// Owns Conquest-only prices, territorial production and conserved troop transfers.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed record ConquestSite(bool Fabricator, ConquestOrder Order, Dictionary<string, int> Garrison);
internal sealed record ConquestOrder(string UnitId);
internal sealed record ConquestRecipe(string UnitId, int Count)
{
    public int? Credits
    {
        get
        {
            var catalog = GD.Load<UnitCatalog>("res://GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres");
            var roster = catalog?.ReadRoster();
            if (roster == null || !roster.TryGetUnit(UnitId, out var source) || source.Domain != UnitDomain.Ground)
                return null;
            var unit = ResourceLoader.Load<UnitDefinition>(source.Definition.ResourcePath,
                cacheMode: ResourceLoader.CacheMode.Ignore);
            return unit != null && EntityCreditPricing.IsConfigured(unit.CreditPrice)
                ? checked((int)EntityCreditPricing.Cost(Count, unit.CreditPrice)) : null;
        }
    }
}

internal sealed partial record ConquestCampaign
{
    public const int StartingCredits = 2000;
    public const int TerritoryIncome = 100;
    public const int CapitalIncome = 200;
    public const int FabricatorCost = 750;
    public const int CommanderCost = 500;
    private const int MaxUnitsPerType = 100_000;
    private const int MaxCredits = 1_000_000_000;

    public static IReadOnlyList<ConquestRecipe> Recipes { get; } = Array.AsReadOnly(new ConquestRecipe[]
    {
        new(RuntimeUnitCatalog.CircleId, 25), new(RuntimeUnitCatalog.TriangleId, 20),
        new(RuntimeUnitCatalog.SquareId, 10), new(RuntimeUnitCatalog.TankId, 1)
    });

    public Dictionary<string, ConquestSite> Sites { get; init; }
    public int BlueCredits { get; init; }
    public int RedCredits { get; init; }

    public int Credits(ConquestFaction faction) => faction == ConquestFaction.Blue ? BlueCredits : RedCredits;
    public static bool IsCapital(string id) => id is "haven" or "iron";
    public static int IncomeAt(string id) => IsCapital(id) ? CapitalIncome : TerritoryIncome;
    public int Income(ConquestFaction faction) => Owners.Sum(entry => entry.Value == faction ? IncomeAt(entry.Key) : 0);
    public ConquestSite SiteAt(string id) => Sites.GetValueOrDefault(id);
    public ConquestArmy ArmyAt(string id) => Armies.Values.FirstOrDefault(army => army.TerritoryId == id);

    public string ManagementBlocked(string id)
    {
        if (Pending != null) return "Resolve the pending encounter first.";
        if (Victor != ConquestFaction.Neutral) return "The campaign has ended.";
        return Owners[id] == ActiveFaction ? null : "Select a territory owned by the active faction.";
    }

    public string OrderBlocked(string id, ConquestRecipe recipe) =>
        OrderBlocked(id, recipe, recipe == null ? FabricatorCost : recipe.Credits);

    private string OrderBlocked(string id, ConquestRecipe recipe, int? cost)
    {
        string blocked = ManagementBlocked(id);
        if (blocked != null) return blocked;
        var site = SiteAt(id);
        if (site?.Order != null) return "This territory already has a queued order.";
        if (recipe == null && site?.Fabricator == true) return "This territory already has a Fabricator.";
        if (recipe != null && site?.Fabricator != true) return "Build a Fabricator first.";
        if (recipe != null && site.Garrison.GetValueOrDefault(recipe.UnitId) + recipe.Count > MaxUnitsPerType)
            return "The garrison is at capacity for that unit.";
        if (!cost.HasValue) return "Credit price unconfigured.";
        return Credits(ActiveFaction) < cost.Value ? "Insufficient Credits." : null;
    }

    // =========================================================
    // A null unit ID is a Fabricator build. Other orders are paid batches.
    public ConquestCampaign QueueOrder(string id, ConquestRecipe recipe)
    {
        if (recipe != null && !Recipes.Contains(recipe)) throw new InvalidOperationException("Unknown production recipe.");
        int? cost = recipe == null ? FabricatorCost : recipe.Credits;
        Require(OrderBlocked(id, recipe, cost));
        var site = SiteAt(id) ?? new ConquestSite(false, null, new());
        return Spend(cost.Value) with
        {
            Sites = new(Sites) { [id] = site with { Order = new(recipe?.UnitId) } }
        };
    }

    public string RecruitBlocked(string id)
    {
        string blocked = ManagementBlocked(id);
        if (blocked != null) return blocked;
        var site = SiteAt(id);
        if (site?.Fabricator != true) return "Recruit at a completed Fabricator.";
        if (ArmyAt(id) != null) return "A commander is already stationed here.";
        if (site.Garrison.Count == 0) return "Produce troops for the garrison first.";
        return Credits(ActiveFaction) < CommanderCost ? "Insufficient Credits." : null;
    }

    public ConquestCampaign Recruit(string id)
    {
        Require(RecruitBlocked(id));
        var site = Sites[id];
        string armyId = Guid.NewGuid().ToString("N");
        var army = new ConquestArmy(armyId, ConquestWorld.Territories[id].Name + " Command", ActiveFaction,
            id, 0, site.Garrison);
        return Spend(CommanderCost) with
        {
            Armies = new(Armies) { [armyId] = army },
            Sites = new(Sites) { [id] = site with { Garrison = new() } }
        };
    }

    public string TransferBlocked(string id, string unitId, int count, bool toArmy)
    {
        string blocked = ManagementBlocked(id);
        if (blocked != null) return blocked;
        var army = ArmyAt(id);
        if (army == null) return "Station a commander here to transfer troops.";
        if (string.IsNullOrWhiteSpace(unitId)) return "Select a unit type.";
        var site = SiteAt(id);
        int garrisonCount = site?.Garrison.GetValueOrDefault(unitId) ?? 0;
        int armyCount = army.Roster.GetValueOrDefault(unitId);
        if (count <= 0 || count > (toArmy ? garrisonCount : armyCount)) return "Insufficient units to transfer.";
        if (!toArmy && army.Roster.Count == 1 && armyCount == count) return "Keep at least one unit in the army.";
        int reserved = site?.Order?.UnitId == unitId ? Recipes.First(r => r.UnitId == unitId).Count : 0;
        if (count + (toArmy ? armyCount : garrisonCount + reserved) > MaxUnitsPerType)
            return "The destination is at capacity for that unit.";
        return null;
    }

    public ConquestCampaign Transfer(string id, string unitId, int count, bool toArmy)
    {
        Require(TransferBlocked(id, unitId, count, toArmy));
        var army = ArmyAt(id);
        var site = SiteAt(id) ?? new ConquestSite(false, null, new());
        return this with
        {
            Armies = new(Armies) { [army.Id] = army with { Roster = Adjust(army.Roster, unitId, toArmy ? count : -count) } },
            Sites = new(Sites) { [id] = site with { Garrison = Adjust(site.Garrison, unitId, toArmy ? -count : count) } }
        };
    }

    private static Dictionary<string, int> Adjust(Dictionary<string, int> roster, string id, int delta)
    {
        var next = new Dictionary<string, int>(roster);
        int count = next.GetValueOrDefault(id) + delta;
        if (count == 0) next.Remove(id);
        else next[id] = count;
        return next;
    }

    private ConquestCampaign Spend(int cost) => ActiveFaction == ConquestFaction.Blue
        ? this with { BlueCredits = BlueCredits - cost }
        : this with { RedCredits = RedCredits - cost };

    // =========================================================
    // Pay income and finish orders in the same state transition that advances the round.
    private ConquestCampaign NextRound()
    {
        var sites = new Dictionary<string, ConquestSite>(Sites);
        foreach (var (id, site) in Sites)
        {
            if (site.Order == null) continue;
            if (site.Order.UnitId == null) sites[id] = site with { Fabricator = true, Order = null };
            else
            {
                var recipe = Recipes.First(item => item.UnitId == site.Order.UnitId);
                sites[id] = site with { Order = null, Garrison = Adjust(site.Garrison, recipe.UnitId, recipe.Count) };
            }
        }
        return this with
        {
            Turn = Turn + 1, ActiveFaction = ConquestFaction.Blue, Sites = sites,
            BlueCredits = Math.Min(MaxCredits, BlueCredits + Income(ConquestFaction.Blue)),
            RedCredits = Math.Min(MaxCredits, RedCredits + Income(ConquestFaction.Red)),
            Armies = Armies.ToDictionary(entry => entry.Key, entry => entry.Value with { MovesLeft = MovementAllowance })
        };
    }
}
