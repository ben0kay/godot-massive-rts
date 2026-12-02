// Configures spatial forest rendering and the session's debug override.
using Godot;

namespace MassiveRts;

internal enum ForestBatchStrategy { Automatic, MapWide, Chunk128, Chunk64, Chunk32 }

public partial class ForestBatchSettings : Resource
{
    [Export] public bool EnableAdaptiveForestBatching { get; set; } = true;
    [Export(PropertyHint.Range, "0,1000000,1")] public int MapWideTreeLimit { get; set; } = 1000;
    [Export(PropertyHint.Range, "0,1000000,1")] public int LargeChunkTreeLimit { get; set; } = 5000;
    [Export(PropertyHint.Range, "0,1000000,1")] public int MediumChunkTreeLimit { get; set; } = 15000;

    [Export(PropertyHint.Range, "0,3,0.1")] public float MaxTreeLeanDegrees { get; set; } = 3f;

    internal const int ForestCellCeiling = 262144;
    private const int ScatteredTreeCeiling = 4096;

    [Export(PropertyHint.Range, "0,262144,1")] public int MaximumForestCells { get; set; } = ForestCellCeiling;

    [Export] public bool EnableProceduralTreeDistribution { get; set; } = true;
    [Export] public bool EnableScatteredTrees { get; set; } = true;
    [Export(PropertyHint.Range, "0,4096,1")] public int MaximumScatteredTrees { get; set; } = ScatteredTreeCeiling;

    private static ForestBatchSettings settings;
    private static ForestBatchSettings Config =>
        settings ??= GD.Load<ForestBatchSettings>("res://WORLD/WORLD_PAINT/ForestBatchSettings.tres") ?? new();
    internal static bool ProceduralTreeDistributionEnabled => Config.EnableProceduralTreeDistribution;
    internal static int ForestCellLimit => Mathf.Clamp(Config.MaximumForestCells, 0, ForestCellCeiling);
    internal static int ScatteredTreeLimit => Config.EnableScatteredTrees
        ? Mathf.Clamp(Config.MaximumScatteredTrees, 0, ScatteredTreeCeiling) : 0;
    internal static float TreeLeanDegrees => Mathf.Clamp(Config.MaxTreeLeanDegrees, 0f, 3f);
    internal static ForestBatchStrategy Current { get; set; }

    internal static string Label(ForestBatchStrategy strategy) => strategy switch
    {
        ForestBatchStrategy.MapWide => "Single map-wide batch",
        ForestBatchStrategy.Chunk128 => "128×128 chunks",
        ForestBatchStrategy.Chunk64 => "64×64 chunks",
        ForestBatchStrategy.Chunk32 => "32×32 chunks",
        _ => "Automatic"
    };

    // =========================================================
    // Automatic thresholds are inclusive. A debug override explicitly selects the comparison mode.
    internal static int ChunkSize(ForestBatchStrategy strategy, int count)
    {
        if (count == 0) return 0;
        if (strategy != ForestBatchStrategy.Automatic)
            return strategy switch
            {
                ForestBatchStrategy.Chunk128 => 128,
                ForestBatchStrategy.Chunk64 => 64,
                ForestBatchStrategy.Chunk32 => 32,
                _ => 0
            };

        var settings = Config;
        int mapWide = System.Math.Max(0, settings.MapWideTreeLimit);
        int large = System.Math.Max(mapWide, settings.LargeChunkTreeLimit);
        int medium = System.Math.Max(large, settings.MediumChunkTreeLimit);
        if (!settings.EnableAdaptiveForestBatching || count <= mapWide) return 0;
        if (count <= large) return 128;
        return count <= medium ? 64 : 32;
    }
}
