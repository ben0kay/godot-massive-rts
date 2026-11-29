// Owns strategic state and turn rules independently of map UI and tactical sessions.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MassiveRts;

internal sealed record ConquestArmy(string Id, string Name, ConquestFaction Faction, string TerritoryId,
    int MovesLeft, Dictionary<string, int> Roster);

internal sealed record ConquestEncounter(string Id, int Turn, string AttackerId, string DefenderId,
    string OriginId, string TerritoryId);

internal sealed record ConquestCampaign(int Version, string WorldId, int WorldRevision, string ProfileId,
    int Turn, ConquestFaction ActiveFaction, Dictionary<string, ConquestFaction> Owners,
    Dictionary<string, ConquestArmy> Armies, ConquestEncounter Pending)
{
    public const int MovementAllowance = 1;
    private const int SaveVersion = 1;

    // =========================================================
    // Only authored starting ownership and roster counts enter a new campaign.
    public static ConquestCampaign Create(string profileId)
    {
        var blue = new ConquestArmy("vanguard", "Vanguard Command", ConquestFaction.Blue, "haven", MovementAllowance,
            new() { [UnitCatalog.CircleId] = 320, [UnitCatalog.TriangleId] = 120, [UnitCatalog.TankId] = 6 });
        var red = new ConquestArmy("iron-legion", "Iron Legion", ConquestFaction.Red, "iron", MovementAllowance,
            new() { [UnitCatalog.SquareId] = 260, [UnitCatalog.ChevronId] = 18, [UnitCatalog.TankId] = 8 });
        return new(SaveVersion, ConquestWorld.Id, ConquestWorld.Revision, profileId, 1, ConquestFaction.Blue,
            ConquestWorld.Territories.ToDictionary(item => item.Key, item => item.Value.InitialOwner),
            new() { [blue.Id] = blue, [red.Id] = red }, null);
    }

    public ConquestArmy HostileAt(string territoryId, ConquestFaction faction) =>
        Armies.Values.FirstOrDefault(army => army.TerritoryId == territoryId && army.Faction != faction);

    public string MoveBlocked(string armyId, string destination)
    {
        if (Pending != null) return "Cancel the pending encounter before issuing another order.";
        if (armyId == null || !Armies.TryGetValue(armyId, out var army) || army.Faction != ActiveFaction)
            return "Select a Blue commander to issue orders.";
        if (army.MovesLeft == 0) return "This commander has moved. End the turn to restore movement.";
        if (destination == army.TerritoryId) return "Select a neighboring territory.";
        if (!ConquestWorld.Territories[army.TerritoryId].Neighbors.Contains(destination))
            return "Commanders can only move to an adjacent territory.";
        return null;
    }

    // =========================================================
    // Return a new state so a failed disk write leaves the previous map and turn intact.
    public ConquestCampaign Move(string armyId, string destination)
    {
        string blocked = MoveBlocked(armyId, destination);
        if (blocked != null) throw new InvalidOperationException(blocked);
        var army = Armies[armyId];
        var defender = HostileAt(destination, army.Faction);
        if (defender != null)
            return this with { Pending = new(Guid.NewGuid().ToString("N"), Turn, armyId, defender.Id,
                army.TerritoryId, destination) };

        return this with
        {
            Armies = new(Armies) { [armyId] = army with { TerritoryId = destination, MovesLeft = army.MovesLeft - 1 } },
            Owners = new(Owners) { [destination] = army.Faction }
        };
    }

    public ConquestCampaign CancelEncounter() => this with { Pending = null };

    public ConquestCampaign EndTurn()
    {
        if (Pending != null) throw new InvalidOperationException("Cancel the pending encounter before ending the turn.");
        if (Turn == int.MaxValue) throw new InvalidOperationException("The campaign turn limit has been reached.");
        return this with
        {
            Turn = Turn + 1,
            Armies = Armies.ToDictionary(item => item.Key, item => item.Value with { MovesLeft = MovementAllowance })
        };
    }

    // =========================================================
    // Check references and invariants before accepting a primary save or backup.
    public bool IsValid(string profileId, IReadOnlyDictionary<string, string> units)
    {
        var world = ConquestWorld.Territories;
        if (Version != SaveVersion || WorldId != ConquestWorld.Id || WorldRevision != ConquestWorld.Revision ||
            ProfileId != profileId || ActiveFaction != ConquestFaction.Blue || Turn < 1 ||
            Owners == null || Owners.Count != world.Count || Armies == null || Armies.Count == 0)
            return false;
        foreach (var entry in Owners)
            if (!world.ContainsKey(entry.Key) || !Enum.IsDefined(entry.Value)) return false;
        foreach (var entry in Armies)
        {
            var army = entry.Value;
            if (army == null || army.Id != entry.Key || string.IsNullOrWhiteSpace(army.Id) ||
                string.IsNullOrWhiteSpace(army.Name) || army.Faction is not (ConquestFaction.Blue or ConquestFaction.Red) ||
                army.TerritoryId == null || !Owners.TryGetValue(army.TerritoryId, out var owner) || owner != army.Faction ||
                army.MovesLeft is < 0 or > MovementAllowance || army.Roster == null || army.Roster.Count == 0 ||
                army.Roster.Any(item => !units.ContainsKey(item.Key) || item.Value <= 0))
                return false;
        }

        if (Pending == null) return true;
        return Guid.TryParseExact(Pending.Id, "N", out var id) && id != Guid.Empty && Pending.Turn == Turn &&
            Pending.AttackerId != null && Armies.TryGetValue(Pending.AttackerId, out var attacker) &&
            attacker.Faction == ActiveFaction && attacker.MovesLeft > 0 && attacker.TerritoryId == Pending.OriginId &&
            world[attacker.TerritoryId].Neighbors.Contains(Pending.TerritoryId) &&
            Pending.DefenderId != null && Armies.TryGetValue(Pending.DefenderId, out var defender) &&
            defender.Faction != attacker.Faction && defender.TerritoryId == Pending.TerritoryId;
    }
}
