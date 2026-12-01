// Resolves saved decorative ground props into deterministic poses for shared scenery batches.
using Godot;

namespace MassiveRts;

internal static class GroundVegetation
{
    internal const float MaxFootprint = .95f;

    internal static Vector2 Center(Vector2I cell) => ((Vector2)cell + Vector2.One * .5f) * WorldPaint.CellSize;

    internal static float Sample(uint seed, uint channel)
    {
        uint hash = unchecked(seed + channel * 0x9E3779B9u);
        hash = unchecked((hash ^ (hash >> 16)) * 0x7FEB352Du);
        hash = unchecked((hash ^ (hash >> 15)) * 0x846CA68Bu);
        return ((hash ^ (hash >> 16)) & 0xFFFFFFu) / 16777216f;
    }

    internal static bool FitsSurface(TerrainHeightField field, Vector2 center, float radius, out float height)
    {
        var ground = field?.SampleGroundCover(center) ?? (0f, -1);
        height = ground.Item1;
        if (field == null) return true;
        if (ground.Item2 >= 0) return false;
        for (int z = -1; z <= 1; z += 2)
        for (int x = -1; x <= 1; x += 2)
        {
            var sample = field.SampleGroundCover(center + new Vector2(x, z) * radius);
            if (sample.Plateau != ground.Item2 || Mathf.Abs(sample.Height - height) > .22f) return false;
        }
        return true;
    }

    internal static (Transform3D Pose, Color Tint) Appearance(Vector2I cell, float height, DecorativeAppearance asset)
    {
        uint seed = ForestCover.CellSeed(cell) ^ 0xCB56964Bu ^ unchecked((uint)asset.Layer * 0xB71D138Bu);
        var point = Center(cell);
        float scale = Mathf.Lerp(asset.MinScale, asset.MaxScale, Sample(seed, 0));
        var basis = new Basis(Vector3.Up, Sample(seed, 1) * Mathf.Tau).Scaled(Vector3.One * scale);
        float tint = Sample(seed, 2);
        return (new Transform3D(basis, new Vector3(point.X, height, point.Y)),
            tint < .5f ? asset.Tint.Darkened(.16f * (.5f - tint)) : asset.Tint.Lightened(.16f * (tint - .5f)));
    }
}
