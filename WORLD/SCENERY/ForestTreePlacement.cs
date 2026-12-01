// Shares legacy seed and trunk placement between generation and the forest renderer.
using Godot;

namespace MassiveRts;

internal static class ForestTreePlacement
{
    internal static int LegacyCount(bool dense) => dense ? 4 : 1;

    internal static uint LegacySeed(Vector2I cell, int index) =>
        unchecked(ForestCover.CellSeed(cell) + (uint)index * 0xA511E9B3u);

    internal static Vector2 LegacyCenter(Vector2I cell, bool dense, int index, uint seed)
    {
        uint jitter = TreeAppearance.JitterSeed(seed);
        Vector2 offset = new((jitter & 0xFFFFu) / 65535f * 2f - 1f,
            (jitter >> 16) / 65535f * 2f - 1f);
        Vector2 corner = new((index & 1) == 0 ? -.23f : .23f, (index & 2) == 0 ? -.23f : .23f);
        return (Vector2)cell * WorldPaint.CellSize + Vector2.One * (WorldPaint.CellSize * .5f)
            + (dense ? corner + offset * .025f : offset * .15f) * WorldPaint.CellSize;
    }
}
