// Selects painted scenery detail from the active orthographic camera's scale.
using Godot;

namespace MassiveRts;

internal enum SceneryTier { Full, Simplified, Flat }
internal enum SceneryLodOverride { Automatic, ForceFull, ForceSimplified, ForceFlat }

public partial class SceneryLodSettings : Resource
{
    [Export] public bool EnableAdaptiveSceneryLod { get; set; } = true;
    [Export] public bool EnableRockSnow { get; set; } = true;
    [Export] public bool EnableGeothermalEffects { get; set; } = true;
    [Export] public bool EnableGroundVegetation { get; set; } = true;
    [Export(PropertyHint.Range, "0,32768,1")] public int GroundVegetationInstanceLimit { get; set; } = 32768;
    [Export] public float GroundVegetationReferenceSize { get; set; } = .7f;

    [Export] public bool EnableShrubs { get; set; } = true;
    [Export] public bool EnableSmallStones { get; set; } = true;
    [Export(PropertyHint.Range, "0,16384,1")] public int ShrubInstanceLimit { get; set; } = 16384;
    [Export(PropertyHint.Range, "0,16384,1")] public int SmallStoneInstanceLimit { get; set; } = 16384;

    [Export] public bool EnableFallenWood { get; set; } = true;
    [Export(PropertyHint.Range, "0,4096,1")] public int FallenWoodInstanceLimit { get; set; } = 4096;

    [Export] public bool EnableSceneryFields { get; set; } = true;
    [Export(PropertyHint.Range, "0,16384,1")] public int SceneryFieldInstanceLimit { get; set; } = 8192;
    // Fields retain their simplified silhouette longer than small ground clutter.
    [Export] public float FieldFlatEnterPixels { get; set; } = 2.25f;
    [Export] public float FieldFlatExitPixels { get; set; } = 2.8f;
    internal int FieldBudget => EnableSceneryFields ? Mathf.Clamp(SceneryFieldInstanceLimit, 0, 16384) : 0;

    internal bool DecorationEnabled(DecorativeLayer layer) => layer switch
    {
        DecorativeLayer.Shrubs => EnableShrubs,
        DecorativeLayer.SmallStones => EnableSmallStones,
        DecorativeLayer.FallenWood => EnableFallenWood,
        _ => EnableGroundVegetation
    };

    internal int DecorationBudget(DecorativeLayer layer) => layer switch
    {
        DecorativeLayer.Shrubs => Mathf.Clamp(ShrubInstanceLimit, 0, 16384),
        DecorativeLayer.SmallStones => Mathf.Clamp(SmallStoneInstanceLimit, 0, 16384),
        DecorativeLayer.FallenWood => Mathf.Clamp(FallenWoodInstanceLimit, 0, 4096),
        _ => Mathf.Clamp(GroundVegetationInstanceLimit, 0, 32768)
    };

    [Export] public float TreeReferenceSize { get; set; } = 2f;
    [Export] public float RockReferenceSize { get; set; } = 1.6f;
    [Export] public float FullExitPixels { get; set; } = 16f;
    [Export] public float FullEnterPixels { get; set; } = 19f;
    [Export] public float FlatEnterPixels { get; set; } = 6f;
    [Export] public float FlatExitPixels { get; set; } = 7.5f;

    private static SceneryLodSettings settings;
    internal static SceneryLodSettings Current =>
        settings ??= GD.Load<SceneryLodSettings>("res://WORLD/WORLD_PAINT/SceneryLodSettings.tres") ?? new();
    internal static SceneryLodOverride Trees { get; set; }
    internal static SceneryLodOverride Rocks { get; set; }

    internal SceneryTier Select(SceneryLodOverride mode, SceneryTier current, float pixels, bool topDownTree,
        float? flatEnterOverride = null, float? flatExitOverride = null)
    {
        if (mode != SceneryLodOverride.Automatic)
        {
            var forced = (SceneryTier)((int)mode - 1);
            return topDownTree && forced == SceneryTier.Flat ? SceneryTier.Simplified : forced;
        }
        if (!EnableAdaptiveSceneryLod || !float.IsFinite(pixels)) return SceneryTier.Full;
        float flatEnter = Mathf.Max(0f, flatEnterOverride ?? FlatEnterPixels);
        float flatExit = Mathf.Max(flatEnter, flatExitOverride ?? FlatExitPixels);
        float fullExit = Mathf.Max(flatExit, FullExitPixels);
        float fullEnter = Mathf.Max(fullExit, FullEnterPixels);
        if (pixels >= (current == SceneryTier.Full ? fullExit : fullEnter)) return SceneryTier.Full;
        if (!topDownTree && pixels < (current == SceneryTier.Flat ? flatExit : flatEnter)) return SceneryTier.Flat;
        return SceneryTier.Simplified;
    }
}
