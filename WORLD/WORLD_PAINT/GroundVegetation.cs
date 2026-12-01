// Resolves saved decorative ground props into deterministic poses for shared scenery batches.
using Godot;

namespace MassiveRts;

internal static class GroundVegetation
{
    internal const float MaxFootprint = 1.7f;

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

    private static uint PoseSeed(Vector2I cell, DecorativeAppearance asset) =>
        ForestCover.CellSeed(cell) ^ 0xCB56964Bu ^ unchecked((uint)asset.Layer * 0xB71D138Bu);

    internal static Rect2 Footprint(Vector2I cell, DecorativeAppearance asset)
    {
        uint seed = PoseSeed(cell, asset);
        float yaw = Sample(seed, 1) * Mathf.Tau;
        float scale = Mathf.Lerp(asset.MinScale, asset.MaxScale, Sample(seed, 0));
        float x = Mathf.Abs(Mathf.Cos(yaw)), z = Mathf.Abs(Mathf.Sin(yaw));
        var half = new Vector2(asset.HalfLength * x + asset.Radius * z,
            asset.HalfLength * z + asset.Radius * x) * scale;
        return new Rect2(Center(cell) - half, half * 2f);
    }

    internal static Vector2I FootprintCell(Vector2 point) =>
        new(Mathf.FloorToInt(point.X / WorldPaint.CellSize), Mathf.FloorToInt(point.Y / WorldPaint.CellSize));

    internal static bool FitsLongSurface(TerrainHeightField field, Vector2 center, Rect2 bounds, out float height)
    {
        height = field?.SampleGroundCover(center).Height ?? 0f;
        if (field == null) return true;
        if (field.IntersectsPlateau(bounds)) return false;
        int stepsX = Mathf.CeilToInt(bounds.Size.X / .24f);
        int stepsZ = Mathf.CeilToInt(bounds.Size.Y / .24f);
        for (int z = 0; z <= stepsZ; z++)
        for (int x = 0; x <= stepsX; x++)
        {
            var point = bounds.Position + bounds.Size * new Vector2(x / (float)stepsX, z / (float)stepsZ);
            if (Mathf.Abs(field.At(point.X, point.Y) - height) > .18f) return false;
        }
        return true;
    }

    internal static bool IntersectsOutline(Rect2 bounds, Vector2[] outline)
    {
        if (Geometry2D.IsPointInPolygon(bounds.GetCenter(), outline)) return true;
        Vector2 a = outline[^1];
        foreach (var b in outline)
        {
            if (bounds.HasPoint(b)) return true;
            Vector2 topRight = new(bounds.End.X, bounds.Position.Y);
            Vector2 bottomLeft = new(bounds.Position.X, bounds.End.Y);
            if (Geometry2D.SegmentIntersectsSegment(a, b, bounds.Position, topRight).VariantType != Variant.Type.Nil ||
                Geometry2D.SegmentIntersectsSegment(a, b, topRight, bounds.End).VariantType != Variant.Type.Nil ||
                Geometry2D.SegmentIntersectsSegment(a, b, bounds.End, bottomLeft).VariantType != Variant.Type.Nil ||
                Geometry2D.SegmentIntersectsSegment(a, b, bottomLeft, bounds.Position).VariantType != Variant.Type.Nil)
                return true;
            a = b;
        }
        return false;
    }

    internal static bool OverlapsLongProp(Vector2I cell, Rect2 bounds, Godot.Collections.Dictionary<Vector2I, string> stamps)
    {
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
        {
            var neighbor = cell + new Vector2I(x, z);
            if (neighbor == cell || !stamps.TryGetValue(neighbor, out var id)) continue;
            var asset = SceneryCatalog.DecorativeProp(id);
            if (asset != null && bounds.Intersects(Footprint(neighbor, asset.Decoration))) return true;
        }
        return false;
    }

    internal static (Transform3D Pose, Color Tint) Appearance(Vector2I cell, float height, DecorativeAppearance asset)
    {
        uint seed = PoseSeed(cell, asset);
        var point = Center(cell);
        float scale = Mathf.Lerp(asset.MinScale, asset.MaxScale, Sample(seed, 0));
        var basis = new Basis(Vector3.Up, Sample(seed, 1) * Mathf.Tau).Scaled(Vector3.One * scale);
        float tint = Sample(seed, 2);
        return (new Transform3D(basis, new Vector3(point.X, height, point.Y)),
            tint < .5f ? asset.Tint.Darkened(.16f * (.5f - tint)) : asset.Tint.Lightened(.16f * (tint - .5f)));
    }
}
