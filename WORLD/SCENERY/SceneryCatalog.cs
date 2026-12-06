// Registers stable scenery IDs and connects compatible assets to shared placement and mesh providers.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

internal enum SceneryCategory { Trees, Rocks, Undergrowth, GroundVegetation, Shrubs, SmallStones, FallenWood, RuinsAndRubble, Other, Fields }
internal enum SceneryPlacement { ForestCell, RockCell, UndergrowthCell, DecorativeCell, FieldCell }

[Flags]
internal enum ClimateTags { Unrestricted = 0, Temperate = 1, Boreal = 2, Snowy = 4, Arctic = 8, Tropical = 16, Arid = 32, Exotic = 64 }
internal enum TreeRole { Living, Dead, SnowAppearance }
internal enum SceneryGameplay { Decorative, AffectsBattlefield }
internal enum DecorativeLayer { GroundVegetation, Shrubs, SmallStones, FallenWood }
internal sealed record DecorativeAppearance(DecorativeLayer Layer, float Radius, Color Tint,
    float MinScale = .85f, float MaxScale = 1.15f, HabitatPreferences Habitat = null, float HalfLength = 0f);

internal sealed record SceneryDefinition(string Id, string Name, SceneryCategory Category,
    SceneryPlacement Placement, string Description, string Brush = null, int LegacyTreeVariant = -1,
    Func<int, Mesh> MeshProvider = null, TreeAppearance Tree = null, int UndergrowthPreset = -1,
    ClimateTags Climates = ClimateTags.Unrestricted, TreeRole Role = TreeRole.Living,
    string UnsnowedId = null, Color? PreviewColor = null, DecorativeAppearance Decoration = null,
    SceneryFieldDefinition Field = null, RockAppearance Rock = null)
{
    internal SceneryGameplay Gameplay => Placement is SceneryPlacement.UndergrowthCell or SceneryPlacement.DecorativeCell or SceneryPlacement.FieldCell
        ? SceneryGameplay.Decorative : SceneryGameplay.AffectsBattlefield;
    internal int LodCount => Placement switch
    {
        SceneryPlacement.FieldCell => Math.Clamp(Field?.Visual?.LodCount ?? 1, 1, 2),
        SceneryPlacement.ForestCell => 4,
        SceneryPlacement.RockCell => 3,
        SceneryPlacement.DecorativeCell when Decoration?.Layer is DecorativeLayer.Shrubs or DecorativeLayer.FallenWood => 2,
        _ => 1
    };
    internal bool Snow => Role == TreeRole.SnowAppearance;
    internal FoliagePalette Palette => Tree?.Palette ?? FoliagePalette.LegacyCrown;
    internal bool SeasonalFoliage => Palette.Season is { Length: > 0 };
}

internal static class SceneryCatalog
{
    internal const string Pine = "pine", Oak = "oak", Birch = "birch", Dead = "dead-tree";
    internal const string RockOutcrop = "rock-outcrop";
    internal const int LegacyTreeCount = 7;

    private static readonly RockAppearance Outcrop = new(WorldPaintMeshBuilder.BuildOutcrop, LooseStones: true, Snow: RockSnowProfile.Natural);
    private static readonly RockAppearance LayeredOutcrop = new(WorldPaintMeshBuilder.BuildLayeredOutcrop,
        new Color("#807668"), HeightScale: .82f, WidthScale: 1.16f, HeightVariation: .58f, Snow: RockSnowProfile.Natural);

    internal static IReadOnlyList<SceneryDefinition> All { get; } = new SceneryDefinition[]
    {
        new(Pine, "Pine", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Tiered evergreen canopy.", "Pine Forest", 0, Tree: new(Palette: FoliagePalette.Pine, SnowVariant: "snowy-pine"), Climates: ClimateTags.Temperate | ClimateTags.Boreal | ClimateTags.Snowy),
        new(Dead, "Dead Tree", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Bare woodland silhouette.", "Dead Forest", 1, Tree: new(SnowVariant: "snowy-dead-tree", ShadowShape: TreeShadowShape.BareBranches), Role: TreeRole.Dead, PreviewColor: new Color("#705541")),
        new("dead-tree-alt", "Dead Tree II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate bare branches.", LegacyTreeVariant: 2, Tree: new(SnowVariant: "snowy-dead-tree-alt", ShadowShape: TreeShadowShape.BareBranches), Role: TreeRole.Dead, PreviewColor: new Color("#705541")),
        new("snowy-pine", "Snowy Pine", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Snow-capped evergreen.", LegacyTreeVariant: 3, Role: TreeRole.SnowAppearance, UnsnowedId: Pine, Climates: ClimateTags.Snowy | ClimateTags.Arctic),
        new("snowy-pine-alt", "Snowy Pine II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate snowy canopy.", LegacyTreeVariant: 4, Role: TreeRole.SnowAppearance, UnsnowedId: Pine, Climates: ClimateTags.Snowy | ClimateTags.Arctic),
        new("snowy-dead-tree", "Snowy Dead Tree", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Bare branches with snow.", LegacyTreeVariant: 5, Tree: new(ShadowShape: TreeShadowShape.BareBranches), Role: TreeRole.SnowAppearance, UnsnowedId: Dead, Climates: ClimateTags.Snowy | ClimateTags.Arctic, PreviewColor: new Color("#a5a69c")),
        new("snowy-dead-tree-alt", "Snowy Dead Tree II", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Alternate bare branches with snow.", LegacyTreeVariant: 6, Tree: new(ShadowShape: TreeShadowShape.BareBranches), Role: TreeRole.SnowAppearance, UnsnowedId: "dead-tree-alt", Climates: ClimateTags.Snowy | ClimateTags.Arctic, PreviewColor: new Color("#a5a69c")),
        new(Oak, "Oak", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Rounded deciduous canopy with seeded autumn foliage.",
            "Oak Forest", MeshProvider: OakTreeMesh.Build, Tree: new(CrownRadius: 1.09f, Palette: FoliagePalette.Oak,
                Distribution: new(RegularDensity: .5f, DenseDensity: .4f, RegularMinimumSpacing: 2.55f,
                    DenseMinimumSpacing: 1.45f), ShadowShape: TreeShadowShape.Oak), Climates: ClimateTags.Temperate),
        new(Birch, "Birch", SceneryCategory.Trees, SceneryPlacement.ForestCell, "Slender silver bark and airy, golden-season foliage.",
            "Birch Forest", MeshProvider: BirchTreeMesh.Build, Tree: new(WidthScale: 1.02f, HeightScale: 1.63f,
                BaseHeight: 1.15f, HeightVariation: .52f, CrownRadius: .78f, CrownOffset: .23f,
                CrownHeightScale: .79f, TrunkWidthScale: .74f, TrunkProvider: BirchTreeMesh.BuildTrunk,
                BoundsRadius: 5.5f, Palette: BirchTreeMesh.Palette, ShadowShape: TreeShadowShape.Birch), Climates: ClimateTags.Temperate | ClimateTags.Boreal),
        new("desert-acacia", "Acacia", SceneryCategory.Trees, SceneryPlacement.ForestCell,
            "A broad, flat umbrella canopy over a branching slender trunk; leaves the underlying terrain visible.",
            "Acacia", MeshProvider: AcaciaTreeMesh.Build,
            Tree: new(WidthScale: 1.22f, HeightScale: 1.35f, BaseHeight: 1.10f, HeightVariation: .38f,
                CrownRadius: 1.15f, CrownOffset: .08f, CrownHeightScale: .78f,
                TrunkWidthScale: .82f, TrunkProvider: AcaciaTreeMesh.BuildTrunk, BoundsRadius: 4.5f,
                Palette: AcaciaTreeMesh.Palette, Distribution: new(RegularDensity: .38f, DenseDensity: .42f,
                    RegularMinimumSpacing: 2.8f, DenseMinimumSpacing: 1.6f), PaintForestFloor: false, ShadowShape: TreeShadowShape.Acacia),
            Climates: ClimateTags.Arid, PreviewColor: new Color("#647044")),
        new(RockOutcrop, "Rock Outcrop", SceneryCategory.Rocks, SceneryPlacement.RockCell,
            "Faceted boulders and smaller stones.", "Rocks", MeshProvider: lod => RockPreview(Outcrop, lod), Rock: Outcrop),
        new("layered-rock-outcrop", "Layered Rock Outcrop", SceneryCategory.Rocks, SceneryPlacement.RockCell,
            "Angular sedimentary formations with muted stone bands.", "Layered Rock Outcrop",
            MeshProvider: lod => RockPreview(LayeredOutcrop, lod), Rock: LayeredOutcrop,
            Climates: ClimateTags.Temperate | ClimateTags.Boreal | ClimateTags.Arid | ClimateTags.Snowy | ClimateTags.Arctic, PreviewColor: new Color("#81766c")),
        new("ground-grass-tuft", "Grass Tuft", SceneryCategory.GroundVegetation, SceneryPlacement.DecorativeCell,
            "Short olive grass with an open silhouette.", "Grass Tuft", MeshProvider: _ => UndergrowthMeshes.Get(UndergrowthMeshes.Shape.Grass),
            Climates: ClimateTags.Temperate | ClimateTags.Boreal, PreviewColor: new Color("#788348"),
            Decoration: new(DecorativeLayer.GroundVegetation, .42f, new Color("#788348"),
                Habitat: new(OpenGround: 1f, WoodlandEdge: .8f, WoodlandInterior: .25f, WaterEdge: .4f, RockyGround: .3f))),
        new("ground-woodland-fern", "Woodland Fern", SceneryCategory.GroundVegetation, SceneryPlacement.DecorativeCell,
            "An open rosette of broad, faceted fronds.", "Woodland Fern", MeshProvider: _ => UndergrowthMeshes.Get(UndergrowthMeshes.Shape.WoodlandFern),
            Climates: ClimateTags.Temperate | ClimateTags.Boreal, PreviewColor: new Color("#7d9c56"),
            Decoration: new(DecorativeLayer.GroundVegetation, .58f, new Color("#7d9c56"),
                Habitat: new(OpenGround: .15f, WoodlandEdge: .8f, WoodlandInterior: 1f, WaterEdge: .65f, RockyGround: .1f))),
        new("decorative-scrub", "Low Scrub Bush", SceneryCategory.Shrubs, SceneryPlacement.DecorativeCell,
            "A low, irregular cluster of faceted foliage.", "Low Scrub Bush",
            MeshProvider: lod => UndergrowthMeshes.Get(lod == 0 ? UndergrowthMeshes.Shape.LowShrub : UndergrowthMeshes.Shape.LowShrubSimplified),
            Climates: ClimateTags.Temperate | ClimateTags.Boreal, PreviewColor: new Color("#71804f"),
            Decoration: new(DecorativeLayer.Shrubs, .88f, new Color("#71804f"),
                Habitat: new(OpenGround: .4f, WoodlandEdge: 1f, WoodlandInterior: .5f, WaterEdge: .35f, RockyGround: .45f))),
        new("desert-saguaro", "Saguaro Cactus", SceneryCategory.Shrubs, SceneryPlacement.DecorativeCell,
            "A medium-height ribbed cactus with two uneven upward-curving arms.", "Saguaro Cactus",
            MeshProvider: lod => UndergrowthMeshes.Get(lod == 0 ? UndergrowthMeshes.Shape.Saguaro : UndergrowthMeshes.Shape.SaguaroSimplified),
            Climates: ClimateTags.Arid, PreviewColor: new Color("#60784b"),
            Decoration: new(DecorativeLayer.Shrubs, .62f, new Color("#60784b"),
                MinScale: .90f, MaxScale: 1.10f,
                Habitat: new(OpenGround: 1f, WoodlandEdge: .10f, WoodlandInterior: 0f, WaterEdge: .10f, RockyGround: .85f))),
        new("decorative-stones", "Small Stone Cluster", SceneryCategory.SmallStones, SceneryPlacement.DecorativeCell,
            "A few loose, faceted stones.", "Small Stone Cluster",
            MeshProvider: _ => UndergrowthMeshes.Get(UndergrowthMeshes.Shape.Stone),
            PreviewColor: new Color("#858077"),
            Decoration: new(DecorativeLayer.SmallStones, .40f, new Color("#858077"),
                Habitat: new(OpenGround: .4f, WoodlandEdge: .3f, WoodlandInterior: .2f, WaterEdge: .55f, RockyGround: 1f))),
        new("field-wildflowers", "Wildflower Bed", SceneryCategory.Fields, SceneryPlacement.FieldCell,
            "Low wildflowers with green stems, faceted leaves and muted petals.", "Wildflower Bed",
            Climates: ClimateTags.Temperate | ClimateTags.Boreal, PreviewColor: new Color("#d4d3c5"),
            Field: new(
                new(MaximumCoverage: .025f, PatchCount: 2, MinimumDimension: 8, MaximumDimension: 20,
                    ShapeWeights: new Vector4(0f, 0f, 1f, 0f), EdgeIrregularity: .65f,
                    MinimumGap: 6, AttemptBudget: 128, Scaling: FieldMapScaling.ByMapWidth, PatchLimit: 12,
                    OrganicPatches: true),
                new(WildflowerMesh.Get, Variants: WildflowerMesh.VariantCount, LodCount: 2,
                    PositionJitter: .09f, MinScale: .94f, MaxScale: 1.04f,
                    MinHeightScale: .95f, MaxHeightScale: 1.08f, InstanceBudget: 2048, ClearanceRadius: .90f,
                    QuarterTurnRotation: true,
                    Growth: new(WildflowerMesh.Get, DensityTiers: WildflowerMesh.DensityTierCount,
                        SupportsHeight: true, SupportsEdgeFalloff: true, SupportsVariation: true)),
                Habitat: new(OpenGround: 1f, WoodlandEdge: .8f, WoodlandInterior: .05f,
                    WaterEdge: .55f, RockyGround: .10f), Gameplay: FieldGameplay.Decorative)),
        new("decorative-fallen-log", "Fallen Log", SceneryCategory.FallenWood, SceneryPlacement.DecorativeCell,
            "A weathered trunk with broken branch stubs.", "Fallen Log",
            MeshProvider: FallenLogMesh.Get, Climates: ClimateTags.Temperate | ClimateTags.Boreal,
            PreviewColor: new Color("#817258"),
            Decoration: new(DecorativeLayer.FallenWood, .51f, new Color("#a38b67"), Habitat: new(OpenGround: .25f, WoodlandEdge: .85f, WoodlandInterior: 1f), HalfLength: 1.34f)),
    }.Concat(UndergrowthMeshes.Presets.Select((name, index) => new SceneryDefinition(
        "undergrowth-" + name.ToLowerInvariant(), name, SceneryCategory.Undergrowth,
        SceneryPlacement.UndergrowthCell, "Decorative undergrowth preset.", MeshProvider: _ => UndergrowthMeshes.Get(index == 1 ? UndergrowthMeshes.Shape.Stone : index == 2 ? UndergrowthMeshes.Shape.Reeds : UndergrowthMeshes.Shape.Grass),
        UndergrowthPreset: index))).ToArray();

    private static readonly Dictionary<string, SceneryDefinition> Decorations = All.Where(item =>
        item.Placement == SceneryPlacement.DecorativeCell && item.Decoration != null && item.MeshProvider != null)
        .ToDictionary(item => item.Id, StringComparer.Ordinal);

    internal static SceneryDefinition DecorativeProp(string id) =>
        id != null && Decorations.TryGetValue(id, out var asset) ? asset : null;

    private static readonly Dictionary<string, SceneryDefinition> Fields = All.Where(item =>
        item.Placement == SceneryPlacement.FieldCell && item.Field != null)
        .ToDictionary(item => item.Id, StringComparer.Ordinal);

    internal static SceneryDefinition FieldAsset(string id) =>
        id != null && Fields.TryGetValue(id, out var asset) ? asset : null;

    internal static SceneryCategory CategoryFor(DecorativeLayer layer) => layer switch
    {
        DecorativeLayer.Shrubs => SceneryCategory.Shrubs,
        DecorativeLayer.SmallStones => SceneryCategory.SmallStones,
        DecorativeLayer.FallenWood => SceneryCategory.FallenWood,
        _ => SceneryCategory.GroundVegetation
    };

    internal static readonly SceneryDefinition[] ForestBrushes = All.Where(item =>
        item.Placement == SceneryPlacement.ForestCell && item.Brush != null).ToArray();

    private static readonly SceneryDefinition[] TreeVariants = All.Where(item => item.Placement == SceneryPlacement.ForestCell)
        .OrderBy(item => item.LegacyTreeVariant < 0 ? int.MaxValue : item.LegacyTreeVariant).ToArray();
    private static readonly Dictionary<string, int> VariantIds = TreeVariants.Select((item, index) => (item.Id, index))
        .ToDictionary(item => item.Id, item => item.index);

    internal static int Variant(string id) => id != null && VariantIds.TryGetValue(id, out int variant) ? variant : -1;
    internal static SceneryDefinition Tree(int variant) => TreeVariants[variant];
    internal static TreeAppearance Appearance(int variant) => Tree(variant).Tree ?? TreeAppearance.Woodland;
    internal static int TreeVariantCount => TreeVariants.Length;

    internal static readonly SceneryDefinition[] RockBrushes = All.Where(item =>
        item.Placement == SceneryPlacement.RockCell && item.Rock != null && item.Brush != null).ToArray();
    private static readonly Dictionary<string, SceneryDefinition> Rocks = All.Where(item => item.Rock != null)
        .ToDictionary(item => item.Id, StringComparer.Ordinal);
    internal static SceneryDefinition ResolveRock(string id) =>
        id != null && Rocks.TryGetValue(id, out var item) ? item : Rocks[RockOutcrop];

    internal static Mesh RockPreview(RockAppearance appearance, int lod, float snowCoverage = 0f)
    {
        var cells = new HashSet<Vector2I> { Vector2I.Zero, Vector2I.Right, Vector2I.Down, Vector2I.One };
        return new WorldPaintMeshBuilder.RockLayout(cells, null, 3f, new Color("#535861"), appearance,
                snowCoverage: RockSnowProfile.ResolveCoverage(snowCoverage, true))
            .Build(cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).ToList(), (SceneryTier)Mathf.Clamp(lod, 0, 2));
    }
}
