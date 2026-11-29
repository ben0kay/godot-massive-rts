// Runs a small deterministic Red turn through the same orders used by Blue.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MassiveRts;

internal sealed partial record ConquestCampaign
{
    public ConquestCampaign EndTurn(IReadOnlyDictionary<string, int> ratings)
    {
        Require(Pending == null ? null : "Resolve the pending encounter before ending the turn.");
        Require(ActiveFaction == ConquestFaction.Blue && Victor == ConquestFaction.Neutral ? null : "The turn cannot end now.");
        Require(Turn < int.MaxValue ? null : "The campaign turn limit has been reached.");

        var redTurn = this with { ActiveFaction = ConquestFaction.Red };
        var red = redTurn.RedLogistics();
        var order = red.RedMove(ratings);
        if (order.ArmyId != null) red = red.Move(order.ArmyId, order.Destination);
        else if (ReferenceEquals(red, redTurn))
        {
            // A stalled army can establish local production instead of waiting indefinitely.
            var site = red.Armies.Values.Where(army => army.Faction == ConquestFaction.Red)
                .Select(army => army.TerritoryId).OrderBy(id => id, StringComparer.Ordinal)
                .FirstOrDefault(id => red.OrderBlocked(id, null) == null);
            if (site != null) red = red.QueueOrder(site, null);
        }
        if (red.Pending != null) return red;
        return red.Victor == ConquestFaction.Neutral ? red.NextRound() : red with { ActiveFaction = ConquestFaction.Blue };
    }

    // =========================================================
    // Spend or transfer once, favoring recovery when Red has lost its field army.
    private ConquestCampaign RedLogistics()
    {
        var holdings = Owners.Where(entry => entry.Value == ConquestFaction.Red)
            .Select(entry => entry.Key).OrderByDescending(IsCapital).ThenBy(id => id, StringComparer.Ordinal).ToArray();
        bool hasArmy = Armies.Values.Any(army => army.Faction == ConquestFaction.Red);
        if (!hasArmy)
            foreach (string id in holdings)
                if (RecruitBlocked(id) == null) return Recruit(id);

        foreach (string id in holdings)
        {
            var site = SiteAt(id);
            if (site?.Fabricator != true || ArmyAt(id) == null) continue;
            foreach (var entry in site.Garrison.OrderBy(item => item.Key, StringComparer.Ordinal))
                if (TransferBlocked(id, entry.Key, entry.Value, toArmy: true) == null)
                    return Transfer(id, entry.Key, entry.Value, toArmy: true);
        }

        var recipe = Recipes[0];
        foreach (string id in holdings.OrderByDescending(id => ArmyAt(id) != null))
            if ((ArmyAt(id) != null || !hasArmy) && OrderBlocked(id, recipe) == null)
                return QueueOrder(id, recipe);
        if (!holdings.Any(id => SiteAt(id)?.Fabricator == true || SiteAt(id)?.Order != null))
            foreach (string id in holdings)
                if (OrderBlocked(id, null) == null) return QueueOrder(id, null);
        return this;
    }

    // =========================================================
    // Pick one legal move, favoring neutral land and undefended Blue holdings.
    private (string ArmyId, string Destination) RedMove(IReadOnlyDictionary<string, int> ratings)
    {
        var distance = DistanceFromFrontier();
        (string ArmyId, string Destination) best = default;
        int bestScore = int.MinValue;
        foreach (var army in Armies.Values.Where(army => army.Faction == ConquestFaction.Red)
                     .OrderBy(army => army.TerritoryId, StringComparer.Ordinal))
        {
            foreach (string id in ConquestWorld.Territories[army.TerritoryId].Neighbors)
            {
                if (MoveBlocked(army.Id, id) != null) continue;
                var owner = Owners[id];
                int score;
                if (owner == ConquestFaction.Neutral) score = 300;
                else if (owner == ConquestFaction.Blue)
                {
                    bool defended = IsDefended(id, army.Faction);
                    if (defended && Strength(army.Roster, ratings) <= 1.15 * DefenseAt(id, ratings)) continue;
                    score = defended ? 200 : 400;
                }
                else
                {
                    if (!distance.TryGetValue(id, out int steps) ||
                        steps >= distance.GetValueOrDefault(army.TerritoryId, int.MaxValue)) continue;
                    score = 100 - steps;
                }
                if (score <= bestScore) continue;
                bestScore = score;
                best = (army.Id, id);
            }
        }
        return best;
    }

    private Dictionary<string, int> DistanceFromFrontier()
    {
        var distance = new Dictionary<string, int>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (var (id, owner) in Owners)
        {
            if (owner == ConquestFaction.Red) continue;
            distance.Add(id, 0);
            queue.Enqueue(id);
        }
        while (queue.TryDequeue(out string id))
            foreach (string neighbor in ConquestWorld.Territories[id].Neighbors)
                if (distance.TryAdd(neighbor, distance[id] + 1)) queue.Enqueue(neighbor);
        return distance;
    }
}
