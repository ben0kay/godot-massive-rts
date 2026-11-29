// Resolves a pending strategic battle and resumes the interrupted turn atomically.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MassiveRts;

internal sealed record ConquestBattleResult(string Id, string TerritoryId, ConquestFaction Winner,
    long AttackerLosses, long DefenderLosses);

internal sealed partial record ConquestCampaign
{
    private const int FabricatorDefense = 5000;

    public (long Attack, long Defense) BattleStrengths(ConquestEncounter encounter, IReadOnlyDictionary<string, int> ratings) =>
        (Strength(Armies[encounter.AttackerId].Roster, ratings), DefenseAt(encounter.TerritoryId, ratings));

    private long DefenseAt(string id, IReadOnlyDictionary<string, int> ratings)
    {
        var site = SiteAt(id);
        return Strength(ArmyAt(id)?.Roster, ratings) + Strength(site?.Garrison, ratings) +
            (site?.Fabricator == true ? FabricatorDefense : 0);
    }

    private static long Strength(Dictionary<string, int> roster, IReadOnlyDictionary<string, int> ratings) =>
        roster?.Sum(entry => (long)entry.Value * Math.Max(1, ratings[entry.Key])) ?? 0;

    // =========================================================
    // The receipt and all resulting state changes are published in a single save.
    public ConquestCampaign Resolve(string encounterId, IReadOnlyDictionary<string, int> ratings)
    {
        if (encounterId == null || encounterId == LastBattle?.Id || Pending?.Id != encounterId)
            throw new InvalidOperationException("This encounter is no longer pending.");

        var encounter = Pending;
        var attacker = Armies[encounter.AttackerId];
        string id = encounter.TerritoryId;
        var defender = ArmyAt(id);
        var site = SiteAt(id);
        var (attack, defense) = BattleStrengths(encounter, ratings);
        bool captured = attack > defense;
        double winnerLoss = .10 + .45 * (captured ? (double)defense / attack : (double)attack / defense);

        var attackers = Survivors(attacker.Roster, captured ? winnerLoss : 1);
        var defenders = Survivors(defender?.Roster, captured ? 1 : winnerLoss);
        var garrison = Survivors(site?.Garrison, captured ? 1 : winnerLoss);
        var nextArmies = new Dictionary<string, ConquestArmy>(Armies);
        var nextSites = new Dictionary<string, ConquestSite>(Sites);
        var nextOwners = new Dictionary<string, ConquestFaction>(Owners);

        if (captured)
        {
            nextArmies[attacker.Id] = attacker with { TerritoryId = id, MovesLeft = 0, Roster = attackers };
            if (defender != null) nextArmies.Remove(defender.Id);
            nextSites.Remove(id);
            nextOwners[id] = attacker.Faction;
        }
        else
        {
            nextArmies.Remove(attacker.Id);
            if (defender != null) nextArmies[defender.Id] = defender with { Roster = defenders };
            if (site != null) nextSites[id] = site with { Garrison = garrison };
        }

        var next = this with
        {
            Pending = null, Armies = nextArmies, Sites = nextSites, Owners = nextOwners,
            LastBattle = new(encounterId, id, captured ? attacker.Faction : Owners[id],
                Count(attacker.Roster) - Count(attackers),
                Count(defender?.Roster) + Count(site?.Garrison) - Count(defenders) - Count(garrison))
        };
        if (ActiveFaction != ConquestFaction.Red) return next;
        return next.Victor == ConquestFaction.Neutral ? next.NextRound() : next with { ActiveFaction = ConquestFaction.Blue };
    }

    private static long Count(Dictionary<string, int> roster) => roster?.Values.Sum(count => (long)count) ?? 0;

    private static Dictionary<string, int> Survivors(Dictionary<string, int> roster, double loss)
    {
        var survivors = new Dictionary<string, int>();
        if (roster == null) return survivors;
        foreach (var (id, count) in roster)
        {
            int remaining = count - (int)Math.Floor(count * loss);
            if (remaining > 0) survivors[id] = remaining;
        }
        return survivors;
    }
}
