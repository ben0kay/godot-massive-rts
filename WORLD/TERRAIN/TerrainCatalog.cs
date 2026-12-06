// Registers shared terrain identities, compatibility and existing material profiles.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrain = MassiveRts.CommandSandbox.BaseTerrainStyle;

namespace MassiveRts;

[Flags]
internal enum TerrainLayerSlots { Base = 1, Layer1 = 2, Layer2 = 4 }
internal enum TerrainSurfaceFamily { Slate, NaturalEarth, Sand }

// Natural pigments share the original noise, detail and lighting shader.
internal sealed record NaturalTerrainPalette(Color Earth, Color Shale, Color Gravel, float GravelAmount, Color Preview, float GrassGrain = 0f);

internal interface ITerrainCatalogEntry
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
}

internal enum FunctionalTerrainCategory { PaintedSurface, DerivedOverlay, Liquid }
internal enum TerrainMechanicsIdentity { Marsh, Road, None, Water }

internal sealed record FunctionalTerrainDefinition(string Id, string Name, string Description,
    FunctionalTerrainCategory Category, Type VisualProvider, TerrainMechanicsIdentity Mechanics,
    string MaterialPath = null, IReadOnlyList<WorldPaintData.WaterBankStyle> WaterBanks = null,
    TerrainOverlayAppearance OverlayAppearance = null) : ITerrainCatalogEntry;

internal sealed record TerrainDefinition(string Id, string Name, string Description,
    Terrain LegacyStyle, ClimateTags Climates, TerrainSurfaceFamily Family,
    TerrainLayerSlots SupportedSlots = TerrainLayerSlots.Base,
    bool Snowy = false, bool SoftSnow = false, bool IndustrialPanels = false, NaturalTerrainPalette Palette = null, SandSurfaceProfile Sand = null) : ITerrainCatalogEntry
{
    internal bool Supports(TerrainLayerSlots slot) => (SupportedSlots & slot) == slot;
    internal bool SupportsClimate(ClimateTags tags) =>
        Climates == ClimateTags.Unrestricted || (Climates & tags) != 0;

    internal bool SupportsComposition => !Snowy && Supports(TerrainLayerSlots.Layer1 | TerrainLayerSlots.Layer2);

    internal bool CanBlend(TerrainDefinition layer, TerrainLayerSlots slot, ClimateTags tags) =>
        SupportsComposition && layer != null && !layer.Snowy && layer.Family == Family &&
        layer.Supports(slot) && layer.SupportsClimate(tags);

    private string SurfaceResource => Family switch
    {
        TerrainSurfaceFamily.NaturalEarth => "res://WORLD/TERRAIN/RENDERING/NaturalEarth",
        TerrainSurfaceFamily.Sand => "res://WORLD/TERRAIN/RENDERING/SandSurface",
        _ => "res://WORLD/TERRAIN/RENDERING/SteelSlate"
    };

    internal string ShaderPath => SurfaceResource + ".gdshader";
    internal string MaterialPath => SurfaceResource + ".tres";

    // Same scene-local material parameters as the legacy ground setup.
    // Base palette override is optional; legacy materials retain their authored parameters.
    internal void ApplySurface(ShaderMaterial material, float snowCoverage)
    {
        if (Family == TerrainSurfaceFamily.NaturalEarth)
        {
            material.SetShaderParameter("snowy", Snowy);
            material.SetShaderParameter("snow_coverage", Mathf.Clamp(snowCoverage, 0f, 1f));
            material.SetShaderParameter("soft_snow", SoftSnow);
            material.SetShaderParameter("profile_override", Palette != null);
            if (Palette != null) ApplyPalette(material, "profile", Palette);
        }
        else if (Family == TerrainSurfaceFamily.Sand)
        {
            Sand.Apply(material, "profile");
        }
        else
        {
            material.SetShaderParameter("slate_color", IndustrialPanels ? new Color("#3f4a60") : new Color(0.31f, 0.34f, 0.39f));
            material.SetShaderParameter("panel_size", IndustrialPanels ? new Vector2(9f, 7f) : new Vector2(3.8f, 2.9f));
            material.SetShaderParameter("industrial_panels", IndustrialPanels);
        }
    }

    internal static void ApplyPalette(ShaderMaterial material, string prefix, NaturalTerrainPalette palette)
    {
        material.SetShaderParameter(prefix + "_earth", palette.Earth);
        material.SetShaderParameter(prefix + "_shale", palette.Shale);
        material.SetShaderParameter(prefix + "_gravel", palette.Gravel);
        material.SetShaderParameter(prefix + "_gravel_amount", palette.GravelAmount);
        material.SetShaderParameter(prefix + "_grass_grain", palette.GrassGrain);
    }
}

internal static class TerrainCatalog
{
    private const ClimateTags Winter = ClimateTags.Snowy | ClimateTags.Arctic;
    internal const string Industrial = "industrial", SteelSlate = "steel-slate",
        NaturalEarth = "natural-earth", RockySnow = "rocky-snow", Snowfield = "snowfield",
        Grass = "grass", DryGrass = "dry-grass", RichGrass = "rich-grass",
        GoldenSand = "golden-sand", PaleSand = "pale-sand", RedSand = "red-sand",
        RockySand = "rocky-sand", WhiteSand = "white-sand";
    private const TerrainLayerSlots CompositionSlots = TerrainLayerSlots.Base | TerrainLayerSlots.Layer1 | TerrainLayerSlots.Layer2;

    // Overlay Natural Earth uses the original default resource values; its base
    // slot retains the material's authored uniforms for backwards compatibility.
    internal static NaturalTerrainPalette LegacyEarthPalette { get; } = new(
        new Color(.37f, .35f, .33f), new Color(.30f, .32f, .34f), new Color(.48f, .49f, .48f), .32f, new Color("#65635c"));

    // Order matches the existing unfiltered editor selectors, not persisted identity.
    internal static IReadOnlyList<TerrainDefinition> All { get; } = Array.AsReadOnly(new TerrainDefinition[]
    {
        new(Industrial, "Industrial", "Large industrial steel panels.", Terrain.Industrial,
            ClimateTags.Temperate, TerrainSurfaceFamily.Slate, IndustrialPanels: true),
        new(SteelSlate, "Steel Slate", "Small cool-toned steel slate panels.", Terrain.SteelSlate,
            ClimateTags.Temperate, TerrainSurfaceFamily.Slate),
        new(NaturalEarth, "Natural Earth", "Matte soil with shale and fine gravel variation.", Terrain.NaturalEarth,
            ClimateTags.Temperate, TerrainSurfaceFamily.NaturalEarth,
            TerrainLayerSlots.Base | TerrainLayerSlots.Layer1 | TerrainLayerSlots.Layer2),
        new(RockySnow, "Rocky Snow", "Snow mask over exposed rocky earth.", Terrain.RockySnow,
            Winter, TerrainSurfaceFamily.NaturalEarth, Snowy: true),
        new(Snowfield, "Snowfield", "Softer snow-covered natural ground.", Terrain.Snowfield,
            Winter, TerrainSurfaceFamily.NaturalEarth, Snowy: true, SoftSnow: true),
        new(Grass, "Grass Terrain", "Muted green grassy ground with fine soil detail.", Terrain.Grass,
            ClimateTags.Temperate, TerrainSurfaceFamily.NaturalEarth, CompositionSlots, Palette: new(
                new Color("#677b4b"), new Color("#566641"), new Color("#85866c"), .12f, new Color("#64764a"), GrassGrain: .12f)),
        new(DryGrass, "Dry Grass", "Pale, dry ochre grass and exposed soil.", Terrain.DryGrass,
            ClimateTags.Temperate, TerrainSurfaceFamily.NaturalEarth, CompositionSlots, Palette: new(
                new Color("#a1925f"), new Color("#80744b"), new Color("#aaa084"), .19f, new Color("#94865b"), GrassGrain: .13f)),
        new(RichGrass, "Rich Grass", "Darker lush green grass on fertile soil.", Terrain.RichGrass,
            ClimateTags.Temperate, TerrainSurfaceFamily.NaturalEarth, CompositionSlots, Palette: new(
                new Color("#486a3c"), new Color("#365633"), new Color("#708367"), .07f, new Color("#41623a"), GrassGrain: .10f)),
        new(GoldenSand, "Golden Sand", "Warm golden-beige sand with soft wind ripples.", Terrain.GoldenSand,
            ClimateTags.Temperate, TerrainSurfaceFamily.Sand, CompositionSlots, Sand: new(
                new("#c7a36c"), new("#a98250"), new("#bd9863"), .42f, .20f, .20f, .086f, .20f, .13f, .80f)),
        new(PaleSand, "Pale Sand", "Dusty beige sand with a smooth, fine-grained surface.", Terrain.PaleSand,
            ClimateTags.Temperate, TerrainSurfaceFamily.Sand, CompositionSlots, Sand: new(
                new("#d3ba91"), new("#b7a180"), new("#c9b18a"), .48f, .13f, .09f, .072f, .13f, .06f, .65f)),
        new(RedSand, "Red Sand", "Deep ochre sand with muted rusty-orange wind ripples.", Terrain.RedSand,
            ClimateTags.Temperate, TerrainSurfaceFamily.Sand, CompositionSlots, Sand: new(
                new("#bc7951"), new("#935a3e"), new("#af6e4a"), .40f, .24f, .17f, .094f, .26f, .12f, .82f)),
        new(RockySand, "Rocky Sand", "Compacted sand with small embedded pebbles.", Terrain.RockySand,
            ClimateTags.Temperate, TerrainSurfaceFamily.Sand, CompositionSlots, Sand: new(
                new("#ac9475"), new("#887156"), new("#9e8568"), .35f, .25f, .06f, .075f, .24f, .19f, .76f, .74f)),
        new(WhiteSand, "White Sand", "Soft ivory sand with restrained ripples and fine grain.", Terrain.WhiteSand,
            ClimateTags.Temperate, TerrainSurfaceFamily.Sand, CompositionSlots, Sand: new(
                new("#ddd0b3"), new("#bfb396"), new("#d1c3a6"), .53f, .16f, .08f, .080f, .12f, .075f, .68f))
    });

    internal static FunctionalTerrainDefinition Marsh { get; } = new("marsh", "Marsh",
        "Paint passable wet ground that slows ground units by tier.",
        FunctionalTerrainCategory.PaintedSurface, typeof(ForestFloor), TerrainMechanicsIdentity.Marsh,
        PaintedTerrainProfiles.MarshMaterial, OverlayAppearance: PaintedTerrainProfiles.MarshAppearance);
    internal static FunctionalTerrainDefinition Road { get; } = new("road", "Road",
        "Paint a road that boosts ground unit speed.",
        FunctionalTerrainCategory.PaintedSurface, typeof(ForestFloor), TerrainMechanicsIdentity.Road,
        PaintedTerrainProfiles.FloorMaterial, OverlayAppearance: PaintedTerrainProfiles.RoadAppearance);
    internal static FunctionalTerrainDefinition ForestFloorSurface { get; } = new("forest-floor", "Forest Floor",
        "Ground cover derived from existing woodland paint.",
        FunctionalTerrainCategory.DerivedOverlay, typeof(ForestFloor), TerrainMechanicsIdentity.None,
        PaintedTerrainProfiles.FloorMaterial);
    internal static FunctionalTerrainDefinition Water { get; } = new("water", "Water",
        "Paint water with an industrial rim or natural sandy bank.",
        FunctionalTerrainCategory.Liquid, typeof(PaintedWaterMesh), TerrainMechanicsIdentity.Water,
        WaterBanks: Array.AsReadOnly(new[] { WorldPaintData.WaterBankStyle.Industrial, WorldPaintData.WaterBankStyle.NaturalSandy }));

    internal static IReadOnlyList<FunctionalTerrainDefinition> Functional { get; } =
        Array.AsReadOnly(new[] { Marsh, Road, ForestFloorSurface, Water });

    internal static IReadOnlyList<ITerrainCatalogEntry> Entries { get; } =
        Array.AsReadOnly(All.Cast<ITerrainCatalogEntry>().Concat(Functional).ToArray());

    private static readonly Dictionary<string, FunctionalTerrainDefinition> FunctionalById =
        Functional.ToDictionary(item => item.Id, StringComparer.Ordinal);

    internal static FunctionalTerrainDefinition FindFunctional(string id) =>
        id != null && FunctionalById.TryGetValue(id, out var definition) ? definition : null;

    private static readonly Dictionary<Terrain, TerrainDefinition> ByStyle = All.ToDictionary(item => item.LegacyStyle);
    private static readonly Dictionary<string, TerrainDefinition> ById = All.ToDictionary(item => item.Id, StringComparer.Ordinal);

    // Unknown enum values historically rendered the non-industrial slate profile.
    // Keep that runtime fallback without rewriting the serialized property.
    internal static TerrainDefinition ForStyle(Terrain style) =>
        ByStyle.TryGetValue(style, out var definition) ? definition : ByStyle[Terrain.SteelSlate];

    internal static NaturalTerrainPalette BlendPalette(TerrainDefinition definition) =>
        definition?.Palette ?? LegacyEarthPalette;

    internal static Color BlendPreview(TerrainDefinition definition) =>
        definition.Sand?.Preview ?? BlendPalette(definition).Preview;

    internal static TerrainDefinition Find(string id) =>
        id != null && ById.TryGetValue(id, out var definition) ? definition : null;

    internal static IEnumerable<TerrainDefinition> Eligible(ClimateTags tags, TerrainLayerSlots slot = TerrainLayerSlots.Base) =>
        All.Where(item => item.Supports(slot) && item.SupportsClimate(tags));

    // Base selectors retain their numeric item IDs for the legacy save adapter.
    // Descriptions are supplied by the catalogue, not copied into individual screens.
    internal static void PopulateBaseOptions(OptionButton picker, IEnumerable<TerrainDefinition> definitions,
        Terrain preferred, bool snowySuffix = false)
    {
        picker.Clear();
        foreach (var item in definitions)
        {
            if (!item.Supports(TerrainLayerSlots.Base)) continue;
            string name = snowySuffix && item.Snowy ? item.Name + " (Snowy)" : item.Name;
            picker.AddItem(name, (int)item.LegacyStyle);
            picker.GetPopup().SetItemTooltip(picker.ItemCount - 1, item.Description);
        }
        int selected = picker.GetItemIndex((int)preferred);
        if (selected < 0) selected = picker.GetItemIndex((int)ForStyle(preferred).LegacyStyle);
        if (selected < 0 && picker.ItemCount > 0) selected = 0;
        picker.Select(selected);
    }
}
