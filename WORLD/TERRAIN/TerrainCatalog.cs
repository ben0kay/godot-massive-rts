// Registers shared terrain identities, compatibility and existing material profiles.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terrain = MassiveRts.CommandSandbox.BaseTerrainStyle;

namespace MassiveRts;

[Flags]
internal enum TerrainLayerSlots { Base = 1, Layer1 = 2, Layer2 = 4 }
internal enum TerrainSurfaceFamily { Slate, NaturalEarth }

internal sealed record TerrainDefinition(string Id, string Name, string Description,
    Terrain LegacyStyle, ClimateTags Climates, TerrainSurfaceFamily Family,
    TerrainLayerSlots SupportedSlots = TerrainLayerSlots.Base,
    bool Snowy = false, bool SoftSnow = false, bool IndustrialPanels = false)
{
    internal bool Supports(TerrainLayerSlots slot) => (SupportedSlots & slot) == slot;
    internal bool SupportsClimate(ClimateTags tags) =>
        Climates == ClimateTags.Unrestricted || (Climates & tags) != 0;

    internal string ShaderPath => Family == TerrainSurfaceFamily.NaturalEarth
        ? "res://WORLD/TERRAIN/RENDERING/NaturalEarth.gdshader"
        : "res://WORLD/TERRAIN/RENDERING/SteelSlate.gdshader";
    internal string MaterialPath => Family == TerrainSurfaceFamily.NaturalEarth
        ? "res://WORLD/TERRAIN/RENDERING/NaturalEarth.tres"
        : "res://WORLD/TERRAIN/RENDERING/SteelSlate.tres";

    // Same scene-local material parameters as the legacy ground setup.
    // Composition is not implemented yet; SupportedSlots describes authoring compatibility.
    internal void ApplySurface(ShaderMaterial material, float snowCoverage)
    {
        if (Family == TerrainSurfaceFamily.NaturalEarth)
        {
            material.SetShaderParameter("snowy", Snowy);
            material.SetShaderParameter("snow_coverage", Mathf.Clamp(snowCoverage, 0f, 1f));
            material.SetShaderParameter("soft_snow", SoftSnow);
        }
        else
        {
            material.SetShaderParameter("slate_color", IndustrialPanels ? new Color("#3f4a60") : new Color(0.31f, 0.34f, 0.39f));
            material.SetShaderParameter("panel_size", IndustrialPanels ? new Vector2(9f, 7f) : new Vector2(3.8f, 2.9f));
            material.SetShaderParameter("industrial_panels", IndustrialPanels);
        }
    }
}

internal static class TerrainCatalog
{
    private const ClimateTags Winter = ClimateTags.Snowy | ClimateTags.Arctic;
    internal const string Industrial = "industrial", SteelSlate = "steel-slate",
        NaturalEarth = "natural-earth", RockySnow = "rocky-snow", Snowfield = "snowfield";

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
            Winter, TerrainSurfaceFamily.NaturalEarth, Snowy: true, SoftSnow: true)
    });

    private static readonly Dictionary<Terrain, TerrainDefinition> ByStyle = All.ToDictionary(item => item.LegacyStyle);
    private static readonly Dictionary<string, TerrainDefinition> ById = All.ToDictionary(item => item.Id, StringComparer.Ordinal);

    // Unknown enum values historically rendered the non-industrial slate profile.
    // Keep that runtime fallback without rewriting the serialized property.
    internal static TerrainDefinition ForStyle(Terrain style) =>
        ByStyle.TryGetValue(style, out var definition) ? definition : ByStyle[Terrain.SteelSlate];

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
