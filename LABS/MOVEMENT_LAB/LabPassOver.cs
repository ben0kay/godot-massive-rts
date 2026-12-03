// Compiles static ground-type pair exemptions for the deployed Movement Lab roster.
using System;

namespace MassiveRts.MovementLab;

internal static class LabPassOver
{
    internal static bool[] Compile(ReadOnlySpan<LabUnit> units, ReadOnlySpan<LabUnitDefinition> catalogue)
    {
        Span<bool> deployed = stackalloc bool[catalogue.Length];
        deployed.Clear();
        foreach (ref readonly var unit in units) deployed[unit.Type] = true;

        bool[] pairs = null;
        int count = catalogue.Length;
        for (int i = 0; i < count; i++)
        {
            var owner = catalogue[i];
            float cap = owner.PassOverMaximumTier;
            if (!deployed[i] || !float.IsFinite(cap) || cap <= 0f || cap >= owner.SizeTier) continue;
            for (int j = 0; j < count; j++)
            {
                var partner = catalogue[j];
                if (!deployed[j] || partner.PassOverMaximumTier != 0f || !(partner.SizeTier <= cap)) continue;
                pairs ??= new bool[count * count];
                pairs[i * count + j] = pairs[j * count + i] = true;
            }
        }
        return pairs;
    }
}
