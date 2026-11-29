// Owns strategic state and turn rules independently of map UI and tactical sessions.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MassiveRts;

internal sealed record ConquestArmy(string Id, string Name, ConquestFaction Faction, string TerritoryId,
    int MovesLeft, Dictionary<string, int> Roster);

internal sealed record ConquestEncounter(string Id, int Turn, string AttackerId, string DefenderId,
    string OriginId, string TerritoryId);

internal sealed partial record ConquestCampaign(int Version, string WorldId, int WorldRevision, string ProfileId,
    int Turn, ConquestFaction ActiveFaction, Dictionary<string, ConquestFaction> Owners,
    Dictionary<string, ConquestArmy> Armies, ConquestEncounter Pending)
{
    public const int MovementAllowance = 1;
    private const int SaveVersion = 2;

    public ConquestBattleResult LastBattle { get; init; }
    public ConquestFaction Victor => !Owners.ContainsValue(ConquestFaction.Red) ? ConquestFaction.Blue :
        !Owners.ContainsValue(ConquestFaction.Blue) ? ConquestFaction.Red : ConquestFaction.Neutral;

    internal ConquestCampaign Upgrade() => Version == 1 ? this with
    {
        Version = SaveVersion, BlueCredits = StartingCredits, RedCredits = StartingCredits,
        Sites = Owners.Where(entry => IsCapital(entry.Key) &&
            entry.Value == ConquestWorld.Territories[entry.Key].InitialOwner)
            .ToDictionary(entry => entry.Key, _ => new ConquestSite(true, null, new())),
        LastBattle = null
    } : this;

    private static void Require(string blocked)
    {
        if (blocked != null) throw new InvalidOperationException(blocked);
    }

    // =========================================================
    // Only authored starting ownership and roster counts enter a new campaign.
    public static ConquestCampaign Create(string profileId)
    {
        var blue = new ConquestArmy("vanguard", "Vanguard Command", ConquestFaction.Blue, "haven", MovementAllowance,
            new() { [RuntimeUnitCatalog.CircleId] = 320, [RuntimeUnitCatalog.TriangleId] = 120, [RuntimeUnitCatalog.TankId] = 6 });
        var red = new ConquestArmy("iron-legion", "Iron Legion", ConquestFaction.Red, "iron", MovementAllowance,
            new() { [RuntimeUnitCatalog.SquareId] = 260, [RuntimeUnitCatalog.ChevronId] = 18, [RuntimeUnitCatalog.TankId] = 8 });
        return new ConquestCampaign(1, ConquestWorld.Id, ConquestWorld.Revision, profileId, 1, ConquestFaction.Blue,
            ConquestWorld.Territories.ToDictionary(item => item.Key, item => item.Value.InitialOwner),
            new() { [blue.Id] = blue, [red.Id] = red }, null).Upgrade();
    }

    public bool IsDefended(string id, ConquestFaction attacker) =>
        Owners[id] != attacker && (ArmyAt(id) != null || SiteAt(id) is { Fabricator: true } ||
            SiteAt(id)?.Garrison.Count > 0);

    public string MoveBlocked(string armyId, string destination)
    {
        if (Pending != null) return "Resolve the pending encounter before issuing another order.";
        if (Victor != ConquestFaction.Neutral) return "The campaign has ended.";
        if (armyId == null || !Armies.TryGetValue(armyId, out var army) || army.Faction != ActiveFaction)
            return "Select a commander of the active faction to issue orders.";
        if (army.MovesLeft == 0) return "This commander has moved. End the turn to restore movement.";
        if (destination == army.TerritoryId) return "Select a neighboring territory.";
        if (!ConquestWorld.Territories[army.TerritoryId].Neighbors.Contains(destination))
            return "Commanders can only move to an adjacent territory.";
        if (ArmyAt(destination)?.Faction == army.Faction) return "A friendly commander already occupies that territory.";
        return null;
    }

    // =========================================================
    // Return a new state so a failed disk write leaves the previous map and turn intact.
    public ConquestCampaign Move(string armyId, string destination)
    {
        Require(MoveBlocked(armyId, destination));
        var army = Armies[armyId];
        if (IsDefended(destination, army.Faction))
            return this with { Pending = new(Guid.NewGuid().ToString("N"), Turn, armyId, ArmyAt(destination)?.Id,
                army.TerritoryId, destination) };

        var sites = new Dictionary<string, ConquestSite>(Sites);
        if (Owners[destination] != army.Faction) sites.Remove(destination);
        return this with
        {
            Sites = sites,
            Armies = new(Armies) { [armyId] = army with { TerritoryId = destination, MovesLeft = army.MovesLeft - 1 } },
            Owners = new(Owners) { [destination] = army.Faction }
        };
    }

    public ConquestCampaign CancelEncounter()
    {
        Require(Pending != null && ActiveFaction == ConquestFaction.Blue ? null : "Only Blue attack orders can be canceled.");
        return this with { Pending = null };
    }

    // =========================================================
    // Validate saved references and invariants before accepting a primary or backup.
    public bool IsValid(string profileId, IReadOnlyDictionary<string, int> units)
    {
        var world = ConquestWorld.Territories;
        if (Version is not (1 or SaveVersion) || WorldId != ConquestWorld.Id || WorldRevision != ConquestWorld.Revision ||
            ProfileId != profileId || ActiveFaction is not (ConquestFaction.Blue or ConquestFaction.Red) ||
            (Version == 1 && ActiveFaction != ConquestFaction.Blue) || Turn < 1 ||
            Owners == null || Owners.Count != world.Count || Armies == null)
            return false;
        foreach (var entry in Owners)
            if (!world.ContainsKey(entry.Key) || !Enum.IsDefined(entry.Value)) return false;
        var occupied = new HashSet<string>();
        bool ValidRoster(Dictionary<string, int> roster) => roster != null &&
            roster.All(item => units.ContainsKey(item.Key) && item.Value is > 0 and <= MaxUnitsPerType);
        foreach (var (id, army) in Armies)
        {
            if (army == null || army.Id != id || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(army.Name) ||
                army.Faction is not (ConquestFaction.Blue or ConquestFaction.Red) ||
                army.TerritoryId == null || !Owners.TryGetValue(army.TerritoryId, out var owner) || owner != army.Faction ||
                !occupied.Add(army.TerritoryId) || army.MovesLeft is < 0 or > MovementAllowance ||
                !ValidRoster(army.Roster) || army.Roster.Count == 0)
                return false;
        }
        if (Version == 1) return Upgrade().IsValid(profileId, units);
        if (Sites == null || BlueCredits is < 0 or > MaxCredits || RedCredits is < 0 or > MaxCredits) return false;
        foreach (var (id, site) in Sites)
        {
            if (!Owners.TryGetValue(id, out var owner) || owner == ConquestFaction.Neutral ||
                site == null || !ValidRoster(site.Garrison)) return false;
            if (site.Order == null) continue;
            if (site.Order.UnitId == null)
            {
                if (site.Fabricator) return false;
            }
            else
            {
                var recipe = Recipes.FirstOrDefault(item => item.UnitId == site.Order.UnitId);
                if (!site.Fabricator || recipe == null || !units.ContainsKey(recipe.UnitId) ||
                    site.Garrison.GetValueOrDefault(recipe.UnitId) + recipe.Count > MaxUnitsPerType) return false;
            }
        }
        if (LastBattle is { } last && (!ValidEncounterId(last.Id) || last.TerritoryId == null ||
            !world.ContainsKey(last.TerritoryId) || last.Winner is not (ConquestFaction.Blue or ConquestFaction.Red) ||
            last.AttackerLosses < 0 || last.DefenderLosses < 0)) return false;
        if (Pending == null) return ActiveFaction == ConquestFaction.Blue;
        if (ActiveFaction == ConquestFaction.Red && Turn == int.MaxValue) return false;
        return Victor == ConquestFaction.Neutral && ValidEncounterId(Pending.Id) && Pending.Id != LastBattle?.Id &&
            Pending.Turn == Turn && Pending.AttackerId != null && Armies.TryGetValue(Pending.AttackerId, out var attacker) &&
            attacker.Faction == ActiveFaction && attacker.MovesLeft > 0 && attacker.TerritoryId == Pending.OriginId &&
            world[attacker.TerritoryId].Neighbors.Contains(Pending.TerritoryId) &&
            IsDefended(Pending.TerritoryId, attacker.Faction) && ArmyAt(Pending.TerritoryId)?.Id == Pending.DefenderId;
    }

    private static bool ValidEncounterId(string id) => Guid.TryParseExact(id, "N", out var guid) && guid != Guid.Empty;
}
