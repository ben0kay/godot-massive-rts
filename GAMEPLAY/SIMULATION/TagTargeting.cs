// Shared automatic targeting rules for ground and anti-air acquisition.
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
