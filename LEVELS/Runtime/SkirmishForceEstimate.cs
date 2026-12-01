// Summarizes authored Red forces using the same starting and reserve sources as the battle.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed class SkirmishForceEstimate
{
    internal readonly record struct Entry(string Id, UnitDefinition Unit, long Starting, long Reserve, bool Aircraft)
    {
        internal long Count => Starting + Reserve;
    }

    internal readonly Entry[] Entries;
    internal readonly BuildingDefinition[] DefenseDefinitions;
    internal int Defenses => DefenseDefinitions.Length;
    internal long TotalCount => Entries.Sum(entry => entry.Count);
    internal long StartingStrength => Entries.Sum(entry => entry.Starting * Rating(entry.Unit));
    internal long ReserveStrength => Entries.Sum(entry => entry.Reserve * Rating(entry.Unit));
    internal long Strength => StartingStrength + ReserveStrength;

    internal static int Rating(UnitDefinition unit) => Math.Clamp(unit?.BattleRating ?? 0, 0, UnitDefinition.MaxBattleRating);

    internal SkirmishForceEstimate(CommandSandbox map, UnitCatalog catalog)
    {
        var roster = catalog.ReadRoster();
        var starts = new Dictionary<string, long>();
        var reserves = new Dictionary<string, long>();
        var starting = map.GetNodeOrNull<Node3D>("StartingUnits");
        if (starting != null)
            foreach (var group in starting.GetChildren().OfType<CommandUnitPlacement>())
                if (group.Faction == CommandUnitPlacement.Team.Red) Add(starts, group.Unit?.Id, group.SoldierCount);
        foreach (var group in RedReserveFormation.Groups(map)) Add(reserves, group.Unit?.Id, group.SoldierCount);
        var rules = map.AutoBattlerRules;
        if (reserves.Count == 0 && rules.RedReserveCount > 0)
            Add(reserves, rules.RedReserveUnitId, rules.RedReserveCount);

        var entries = starts.Keys.Union(reserves.Keys).Select(id =>
        {
            var definition = roster.TryGetUnit(id, out var unit) && unit.Domain == UnitDomain.Ground
                ? unit.Definition : null;
            return new Entry(id, definition, starts.GetValueOrDefault(id), reserves.GetValueOrDefault(id), false);
        }).ToList();
        int remaining = AirSquadron.MaxPerFaction;
        foreach (var unit in roster.Air)
        {
            int startsCount = rules.ReadAircraftStarts(Factions.Red, unit.Id)?.Length ?? 0;
            int count = Math.Clamp(startsCount > 0 ? startsCount : rules.ReadLegacyFlightCount(Factions.Red, unit.Id), 0, remaining);
            if (count > 0) entries.Add(new Entry(unit.Id, unit, count, 0, true));
            remaining -= count;
        }
        Entries = entries.ToArray();
        DefenseDefinitions = map.GetNodeOrNull<Node3D>("StartingDefenses")?.GetChildren().OfType<CommandLaserPlacement>()
            .Where(defense => defense.Red && !defense.EffectiveDefinition.ProximityMine).Select(defense => defense.EffectiveDefinition).ToArray()
            ?? Array.Empty<BuildingDefinition>();
    }

    private static void Add(Dictionary<string, long> counts, string id, int count)
    {
        id = string.IsNullOrWhiteSpace(id) ? "(unknown unit)" : id;
        counts[id] = counts.GetValueOrDefault(id) + count;
    }
}
