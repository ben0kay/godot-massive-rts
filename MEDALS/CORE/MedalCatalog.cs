// Loads and validates the shared medal definitions once per process.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

[GlobalClass]
public sealed partial class MedalCatalog : Resource
{
    [Export] public Godot.Collections.Array<MedalDefinition> Definitions { get; set; } = new();

    private static MedalDefinition[] enabled;
    internal static IReadOnlyList<MedalDefinition> EnabledDefinitions => enabled ??= LoadEnabled();

    private static MedalDefinition[] LoadEnabled()
    {
        var catalog = ResourceLoader.Load<MedalCatalog>("res://MEDALS/DefaultMedalCatalog.tres");
        if (catalog?.Definitions == null)
        {
            GD.PushError("Battle medal catalog could not be loaded.");
            return Array.Empty<MedalDefinition>();
        }

        var idCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var medal in catalog.Definitions)
            if (!string.IsNullOrWhiteSpace(medal?.Id))
                idCounts[medal.Id] = idCounts.GetValueOrDefault(medal.Id) + 1;

        var valid = new List<MedalDefinition>();
        foreach (var medal in catalog.Definitions)
        {
            if (medal == null || !CampaignCatalog.ValidId(medal.Id) || idCounts[medal.Id] != 1 ||
                string.IsNullOrWhiteSpace(medal.DisplayName) || string.IsNullOrWhiteSpace(medal.Description) ||
                medal.Icon == null || medal.DisplayOrder < 0 || medal.Rule?.IsValid != true)
            {
                GD.PushWarning($"Skipping invalid or duplicate battle medal '{medal?.Id}'.");
                continue;
            }
            if (medal.Enabled) valid.Add(medal);
        }

        valid.Sort((a, b) =>
        {
            int order = a.DisplayOrder.CompareTo(b.DisplayOrder);
            return order != 0 ? order : StringComparer.Ordinal.Compare(a.Id, b.Id);
        });
        return valid.ToArray();
    }
}
