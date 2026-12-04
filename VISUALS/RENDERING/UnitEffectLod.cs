// Caches opt-in cosmetic effect rules per compiled type.
using System.Collections.Generic;

namespace MassiveRts;

internal enum UnitCosmeticEffect { ShellCasing, SustainedBeamImpact }

internal sealed class UnitEffectLod
{
    private readonly record struct Rule(string UnitId, UnitCosmeticEffect Effect, UnitLodTier FirstSuppressedTier);
    private static readonly Rule[] Registered =
    {
        new(RuntimeUnitCatalog.TankId, UnitCosmeticEffect.ShellCasing, UnitLodTier.Reduced),
        new(RuntimeUnitCatalog.JackalId, UnitCosmeticEffect.ShellCasing, UnitLodTier.Reduced)
    };

    internal static UnitLodOverride Override { get; set; }

    private sealed class TypeRules
    {
        internal int Type;
        internal string Id;
        internal float ReferenceSize;
        internal ulong Reduced, Minimal;
        internal UnitLodTier Quality;
    }

    private readonly List<TypeRules> types = new();
    private readonly ulong[] suppressed;
    private readonly UnitVisualConfig config;
    private readonly UnitLodThresholds thresholds;
    private int ruleCount;
    private long suppressedEmissions;

    internal bool HasRules => types.Count != 0;

    internal UnitEffectLod(RuntimeUnitCatalog catalog, UnitVisualConfig config)
    {
        this.config = config;
        thresholds = UnitLodThresholds.Ordered(config.EffectsFullExitPixels, config.EffectsFullEnterPixels,
            config.EffectsMinimalEnterPixels, config.EffectsMinimalExitPixels);
        suppressed = new ulong[catalog.Count];
        for (int type = 0; type < catalog.Count; type++)
        {
            ref readonly var stats = ref catalog[type];
            TypeRules entry = null;
            foreach (var rule in Registered)
            {
                if (rule.UnitId != stats.Id) continue;
                entry ??= new TypeRules { Type = type, Id = stats.Id, ReferenceSize = UnitLodPolicy.ReferenceSize(stats) };
                ulong bit = 1UL << (int)rule.Effect;
                if (rule.FirstSuppressedTier == UnitLodTier.Reduced) entry.Reduced |= bit;
                entry.Minimal |= bit;
                ruleCount++;
            }
            // Every authored sustained beam uses the same optional impact LOD.
            // Retain the main beam at all distances for combat readability.
            if (stats.SustainedBeam.Enabled)
            {
                entry ??= new TypeRules { Type = type, Id = stats.Id, ReferenceSize = UnitLodPolicy.ReferenceSize(stats) };
                entry.Minimal |= 1UL << (int)UnitCosmeticEffect.SustainedBeamImpact;
                ruleCount++;
            }
            if (entry != null) types.Add(entry);
        }
    }

    internal void Update(float pixelsPerUnit)
    {
        foreach (var entry in types)
        {
            var quality = thresholds.Select(entry.Quality, Override, config.EnableAdaptiveUnitEffects,
                pixelsPerUnit * entry.ReferenceSize);
            if (quality == entry.Quality) continue;
            entry.Quality = quality;
            suppressed[entry.Type] = quality switch
            {
                UnitLodTier.Reduced => entry.Reduced,
                UnitLodTier.Minimal => entry.Minimal,
                _ => 0UL
            };
        }
    }

    // Call after validating the cosmetic emission and before allocating or randomizing it.
    internal bool AllowsEmission(int type, UnitCosmeticEffect effect)
    {
        if ((suppressed[type] & (1UL << (int)effect)) == 0) return true;
        suppressedEmissions++;
        return false;
    }

    internal string Stats()
    {
        var result = new System.Text.StringBuilder();
        result.Append($"Unit effects LOD · {Override} · {ruleCount} opted-in rules · {suppressedEmissions:N0} suppressed emissions\n");
        foreach (var entry in types) result.Append($"{entry.Id} effects · {entry.Quality}\n");
        return result.ToString();
    }
}
