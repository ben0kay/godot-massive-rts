// Contains the final battle facts used by universal medal rules.
using System.Collections.Generic;

namespace MassiveRts;

internal readonly record struct BattleMedalStatistics(
    bool Victory, double Seconds, int Committed, int Casualties, int Survivors,
    long BlueStartingRating, long EnemyStartingRating, IReadOnlyDictionary<string, int> Composition,
    int AcceptedLiveCommands)
{
    internal bool HasForceTotals => Committed > 0 && Casualties >= 0 && Survivors >= 0
        && (long)Casualties + Survivors == Committed;
}
