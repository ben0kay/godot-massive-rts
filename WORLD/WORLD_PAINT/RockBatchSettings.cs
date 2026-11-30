// Configures spatial batching for painted rocks independently of the forest.
using Godot;

namespace MassiveRts;

public partial class RockBatchSettings : Resource
{
    [Export] public bool EnableAdaptiveRockBatching { get; set; } = true;
    [Export] public int MapWideCellLimit { get; set; } = 500;
    [Export] public int LargeChunkCellLimit { get; set; } = 2000;
    [Export] public int MediumChunkCellLimit { get; set; } = 6000;

    private static RockBatchSettings settings;
    internal static ForestBatchStrategy Strategy { get; set; }

    internal static int ChunkSize(int count)
    {
        if (Strategy != ForestBatchStrategy.Automatic) return ForestBatchSettings.ChunkSize(Strategy, count);
        settings ??= GD.Load<RockBatchSettings>("res://WORLD/WORLD_PAINT/RockBatchSettings.tres") ?? new();
        int mapWide = Mathf.Max(0, settings.MapWideCellLimit);
        int large = Mathf.Max(mapWide, settings.LargeChunkCellLimit);
        int medium = Mathf.Max(large, settings.MediumChunkCellLimit);
        if (!settings.EnableAdaptiveRockBatching || count <= mapWide) return 0;
        if (count <= large) return 128;
        return count <= medium ? 64 : 32;
    }
}
