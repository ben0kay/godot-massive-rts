// Owns procedural climate presets and their scenery and terrain eligibility.
using System.Collections.Generic;
using System.Linq;
using Terrain = MassiveRts.CommandSandbox.BaseTerrainStyle;

namespace MassiveRts;

internal sealed record ClimateDefinition(string Id, string Name, string Description, ClimateTags Tags,
    string DefaultForestId, Terrain DefaultTerrain, bool Snow, bool Seasonal)
{
    // Preserve each climate's default-first order and derive membership from
    // the shared catalogue. No duplicate terrain names or compatibility lists.
    internal IEnumerable<TerrainDefinition> TerrainStyles => TerrainCatalog.Eligible(Tags)
        .OrderBy(item => item.LegacyStyle == DefaultTerrain ? 0 : 1);
    internal bool SupportsTerrain(Terrain style) => TerrainStyles.Any(option => option.LegacyStyle == style);
}

internal static class ClimateCatalog
{
    internal static IReadOnlyList<ClimateDefinition> All { get; } = new ClimateDefinition[]
    {
        new("temperate-coniferous", "Temperate / Coniferous", "Temperate woodland with pine as its default.",
            ClimateTags.Temperate, SceneryCatalog.Pine, Terrain.NaturalEarth, Snow: false, Seasonal: false),
        new("snowy-arctic", "Snowy / Arctic", "Snow-covered terrain with winter pine woodland.",
            ClimateTags.Snowy | ClimateTags.Arctic, SceneryCatalog.Pine, Terrain.RockySnow,
            Snow: true, Seasonal: false),
        new("temperate-deciduous", "Temperate / Deciduous", "Temperate woodland with seasonal oak as its default.",
            ClimateTags.Temperate, SceneryCatalog.Oak, Terrain.NaturalEarth, Snow: false, Seasonal: true)
    };

    // A missing or unknown ID falls back to the legacy terrain and species selection.
    internal static ClimateDefinition Resolve(string id, Terrain terrain, string forestId = null)
    {
        if (!string.IsNullOrEmpty(id))
        {
            var explicitClimate = All.FirstOrDefault(climate => climate.Id == id);
            if (explicitClimate != null) return explicitClimate;
        }

        // Legacy snowy generation always used pine. The two temperate presets
        // share terrain choices, so the old oak family disambiguates them.
        if (!CommandSandbox.IsSnowy(terrain))
        {
            var matchingForest = All.FirstOrDefault(climate => climate.SupportsTerrain(terrain) &&
                climate.DefaultForestId == forestId);
            if (matchingForest != null) return matchingForest;
        }
        return All.FirstOrDefault(climate => climate.SupportsTerrain(terrain)) ?? All[0];
    }

    internal static bool Supports(ClimateDefinition climate, SceneryDefinition asset) =>
        asset.Climates == ClimateTags.Unrestricted || (climate != null && (asset.Climates & climate.Tags) != 0);

    internal static IEnumerable<SceneryDefinition> Eligible(ClimateDefinition climate, SceneryCategory category) =>
        SceneryCatalog.All.Where(item => item.Category == category &&
            Supports(climate, item) &&
            (category switch
            {
                SceneryCategory.Trees => item.Placement == SceneryPlacement.ForestCell && item.Role == TreeRole.Living &&
                    (item.LegacyTreeVariant >= 0 || item.MeshProvider != null),
                SceneryCategory.Rocks => item.Placement == SceneryPlacement.RockCell && item.MeshProvider != null,
                SceneryCategory.Undergrowth => item.Placement == SceneryPlacement.UndergrowthCell && item.UndergrowthPreset >= 0,
                SceneryCategory.GroundVegetation or SceneryCategory.Shrubs or SceneryCategory.SmallStones or SceneryCategory.FallenWood =>
                    SceneryCatalog.DecorativeProp(item.Id) != null,
                SceneryCategory.Fields => SceneryCatalog.FieldAsset(item.Id) != null,
                _ => false
            }));

    internal static SceneryDefinition DefaultForest(ClimateDefinition climate) => ResolveForest(climate, null);

    internal static SceneryDefinition ResolveForest(ClimateDefinition climate, string requestedId)
    {
        SceneryDefinition first = null, preferred = null;
        foreach (var item in Eligible(climate, SceneryCategory.Trees))
        {
            if (item.Id == requestedId) return item;
            if (item.Id == climate.DefaultForestId) preferred = item;
            first ??= item;
        }
        // A content registration error must still leave the editor with a usable default.
        return preferred ?? first ?? SceneryCatalog.Tree(SceneryCatalog.Variant(SceneryCatalog.Pine));
    }

    internal static bool ShowsSeasonalFoliage(ClimateDefinition climate, SceneryDefinition forest) =>
        climate.Seasonal && forest.SeasonalFoliage;

    internal static bool SupportsSnowyTrees(SceneryDefinition forest) => forest.Tree?.SnowVariant != null;
}
