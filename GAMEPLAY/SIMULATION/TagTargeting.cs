// Shared automatic targeting rules for ground and anti-air acquisition.
using System.Collections.Generic;

namespace MassiveRts;

public enum TagTargetingMode : byte
{
    Prioritize,
    OnlyTarget
}

internal readonly record struct TagTargeting(UnitTags Selected, UnitTags Excluded, TagTargetingMode Mode)
{
    internal bool Active => (Selected | Excluded) != UnitTags.None;
    internal int MaximumRank(byte tier) => (Selected != UnitTags.None ? 2 : 0) + (tier != 0 ? 1 : 0);

    internal bool Rejects(UnitTags tags) => (tags & Excluded) != 0 ||
        (Mode == TagTargetingMode.OnlyTarget && Selected != UnitTags.None && (tags & Selected) == 0);

    internal int Rank(UnitTags tags, float sizeTier, byte tier)
    {
        if (Rejects(tags)) return -1;
        return ((tags & Selected) != 0 ? 2 : 0) + (tier != 0 && UnitState.TierPriority(sizeTier) == tier ? 1 : 0);
    }
}


// Counts whole tag masks so an excluded tag can disqualify a matching unit.
internal sealed class LivingTargetTags
{
    private const int CachedFilters = 256;
    private readonly Dictionary<(byte Faction, UnitTags Tags), int> counts = new();
    private readonly Dictionary<(byte Faction, TagTargeting Filter), bool> matches = new();

    internal void Add(byte faction, UnitTags tags)
    {
        var key = (faction, tags);
        counts.TryGetValue(key, out int count);
        counts[key] = count + 1;
        if (count == 0) matches.Clear();
    }

    internal void Remove(byte faction, UnitTags tags)
    {
        var key = (faction, tags);
        if (!counts.TryGetValue(key, out int count)) return;
        if (count > 1)
        {
            counts[key] = count - 1;
            return;
        }
        counts.Remove(key);
        matches.Clear();
    }

    internal bool HasEnemy(byte faction, TagTargeting filter)
    {
        var key = (faction, filter);
        if (matches.TryGetValue(key, out bool found)) return found;
        foreach (var (enemyFaction, tags) in counts.Keys)
        {
            if (enemyFaction == faction || filter.Rejects(tags)) continue;
            found = true;
            break;
        }
        if (matches.Count < CachedFilters) matches.Add(key, found);
        return found;
    }
}
