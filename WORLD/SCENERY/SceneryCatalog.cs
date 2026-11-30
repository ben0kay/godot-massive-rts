// Registers stable scenery IDs and connects compatible assets to shared placement and mesh providers.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal enum SceneryCategory { Trees, Rocks, Undergrowth, RuinsAndRubble, Other }
internal enum SceneryPlacement { ForestCell, RockCell, UndergrowthCell }

internal sealed record SceneryDefinition(string Id, string Name, SceneryCategory Category,
    SceneryPlacement Placement, string Description, string Brush = null, int LegacyTreeVariant = -1,
    Func<int, Mesh> MeshProvider = null, bool SeasonalFoliage = false, bool Snow = false, float CrownRadius = .56f, int UndergrowthPreset = -1);

internal static class SceneryCatalog
{
    internal const string Pine = "pine", Oak = "oak", Dead = "dead-tree";
    internal const int LegacyTreeCount = 7;

    internal static IReadOnlyList<SceneryDefinition> All { get; } = new SceneryDefinition[]
    {
        new(Pine, "Pine", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Tiered evergreen canopy.", "Pine Forest", 0),
        new(Dead, "Dead Tree", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Bare woodland silhouette.", "Dead Forest", 1),
        new("dead-tree-alt", "Dead Tree II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate bare branches.", LegacyTreeVariant: 2),
        new("snowy-pine", "Snowy Pine", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Snow-capped evergreen.", LegacyTreeVariant: 3, Snow: true),
        new("snowy-pine-alt", "Snowy Pine II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate snowy canopy.", LegacyTreeVariant: 4, Snow: true),
        new("snowy-dead-tree", "Snowy Dead Tree", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Bare branches with snow.", LegacyTreeVariant: 5, Snow: true),
        new("snowy-dead-tree-alt", "Snowy Dead Tree II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate bare branches with snow.", LegacyTreeVariant: 6, Snow: true),
        new(Oak, "Oak", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Rounded deciduous canopy with seeded autumn foliage.",
            "Oak Forest", MeshProvider: OakTreeMesh.Build, SeasonalFoliage: true, CrownRadius: 1.09f),
        new("rock-outcrop", "Rock Outcrop", SceneryCategory.Rocks, SceneryPlacement.RockCell, "Faceted boulders and smaller stones.", "Rocks", MeshProvider: RockPreview),
    }.Concat(UndergrowthMeshes.Presets.Select((name, index) => new SceneryDefinition(
        "undergrowth-" + name.ToLowerInvariant(), name, SceneryCategory.Undergrowth,
        SceneryPlacement.UndergrowthCell, "Decorative undergrowth preset.", MeshProvider: _ => UndergrowthMeshes.Get(index == 1 ? UndergrowthMeshes.Shape.Stone : index == 2 ? UndergrowthMeshes.Shape.Reeds : UndergrowthMeshes.Shape.Grass),
        UndergrowthPreset: index))).ToArray();

    internal static readonly SceneryDefinition[] ForestBrushes = All.Where(item =>
        item.Placement == SceneryPlacement.ForestCell && item.Brush != null).ToArray();

    private static readonly SceneryDefinition[] CustomTrees = All.Where(item =>
        item.Placement == SceneryPlacement.ForestCell && item.MeshProvider != null).ToArray();
    private static readonly Dictionary<string, int> CustomVariants = CustomTrees
        .Select((item, index) => (item.Id, Variant: index + LegacyTreeCount)).ToDictionary(item => item.Id, item => item.Variant);

    internal static int CustomVariant(string id) => id != null && CustomVariants.TryGetValue(id, out int variant) ? variant : -1;
    internal static SceneryDefinition CustomTree(int variant) => CustomTrees[variant - LegacyTreeCount];
    internal static int TreeVariantCount => LegacyTreeCount + CustomTrees.Length;

    private static Mesh RockPreview(int lod)
    {
        var cells = new HashSet<Vector2I> { Vector2I.Zero, Vector2I.Right, Vector2I.Down, Vector2I.One };
        return new WorldPaintMeshBuilder.RockLayout(cells, null, 3f, new Color("#535861"))
            .Build(cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToList(), (SceneryTier)Mathf.Clamp(lod, 0, 2));
    }
}
