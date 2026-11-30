// Evaluates each enabled medal independently against a completed battle.
namespace MassiveRts;

internal readonly record struct MedalResult(MedalDefinition Definition, bool Earned);

internal static class MedalEvaluator
{
    internal static MedalResult[] Evaluate(in BattleMedalStatistics stats)
    {
        var definitions = MedalCatalog.EnabledDefinitions;
        var results = new MedalResult[definitions.Count];
        for (int i = 0; i < results.Length; i++)
        {
            var medal = definitions[i];
            results[i] = new MedalResult(medal, (!medal.RequiresVictory || stats.Victory) && medal.Rule.IsMet(stats));
        }
        return results;
    }
}
