// Compiles finalized steep terrain triangles into bounded movement-only rectangles.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal static class NaturalSlopeOccupancy
{
    internal const float CellSize = 1f;
    internal const int MaxCells = 65_536;
    internal const int MaxRectangles = 4096;

    // Overflow reports the first count known to exceed the limit and returns no field.
    internal sealed record Result(ObstacleRectangle[] Rectangles, int NativeCells, int NativeTriangles,
        int OccupiedCells, int RectangleCount, string Error, double CompileMilliseconds)
    {
        internal bool IsValid => Error == null;
    }

    // =========================================================
    // Crossing areas are explicit authoring overrides, e.g. legal deck or ramp footprints.
    // They remove natural slope samples only. Existing water, rim and trench fields stay separate.
    internal static Result Compile(TerrainHeightField surface, Rect2 bounds, float maximumSlopeDegrees,
        ReadOnlySpan<Rect2> authoredCrossings = default)
    {
        long started = Stopwatch.GetTimestamp();
        if (surface == null)
            return new Result(Array.Empty<ObstacleRectangle>(), 0, 0, 0, 0, null, 0);

        var native = surface.BuildNaturalSlopeMask(bounds, maximumSlopeDegrees);
        int triangleCount = 0;
        foreach (var triangles in native.Values)
            triangleCount += triangles == (TerrainHeightField.SteepTriangles.Near |
                TerrainHeightField.SteepTriangles.Far) ? 2 : 1;

        var cells = new HashSet<Vector2I>();
        const float spacing = TerrainHeightField.Spacing;
        foreach (var (nativeCell, triangles) in native)
        {
            var nativeBounds = new Rect2((Vector2)nativeCell * spacing, Vector2.One * spacing).Intersection(bounds);
            Vector2I first = (Vector2I)(nativeBounds.Position / CellSize).Floor();
            Vector2I end = (Vector2I)(nativeBounds.End / CellSize).Ceil();
            for (int z = first.Y; z < end.Y; z++)
            for (int x = first.X; x < end.X; x++)
            {
                var cell = new Vector2I(x, z);
                if (cells.Contains(cell)) continue;
                var tile = new Rect2((Vector2)cell * CellSize, Vector2.One * CellSize).Intersection(bounds);
                if (TerrainHeightField.SteepAreaInCell(nativeCell, triangles, tile) <= 0 ||
                    IsOverridden(tile, surface.Plateaus, authoredCrossings)) continue;
                cells.Add(cell);
                if (cells.Count > MaxCells)
                    return Finish(null, 0, $"Natural slopes exceed the {MaxCells:N0}-cell safety limit. Raise the maximum slope angle or reduce steep terrain.");
            }
        }

        var rectangles = ObstacleCellCompiler.Merge(cells, CellSize, MaxRectangles);
        if (rectangles == null)
            return Finish(null, MaxRectangles + 1,
                $"Natural slopes exceed the {MaxRectangles:N0}-rectangle safety limit. Raise the maximum slope angle or simplify fragmented elevation.");

        for (int i = 0; i < rectangles.Length; i++)
        {
            var area = rectangles[i];
            rectangles[i] = area with
            {
                Source = ObstacleSource.NaturalSlope,
                WorldBounds = new Rect2(area.Min, area.Max - area.Min).Intersection(bounds)
            };
        }
        return Finish(rectangles, rectangles.Length, null);

        Result Finish(ObstacleRectangle[] exact, int count, string error) =>
            new(exact, native.Count, triangleCount, cells.Count, count, error,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }

    // =========================================================
    // Exempt a tile only when fully inside an override. Partial tiles stay conservative.
    private static bool IsOverridden(Rect2 tile, ReadOnlySpan<TerrainHeightField.Plateau> plateaus,
        ReadOnlySpan<Rect2> crossings)
    {
        foreach (var crossing in crossings)
            if (crossing.Encloses(tile)) return true;

        foreach (var plateau in plateaus)
            if (plateau.Bounds.Encloses(tile) && InsidePlateau(tile, plateau.Outline)) return true;
        return false;
    }

    private static bool InsidePlateau(Rect2 tile, Vector2[] outline)
    {
        Span<Vector2> corners = stackalloc Vector2[4]
        {
            tile.Position, new Vector2(tile.End.X, tile.Position.Y),
            tile.End, new Vector2(tile.Position.X, tile.End.Y)
        };
        foreach (var corner in corners)
            if (!Geometry2D.IsPointInPolygon(corner, outline)) return false;

        // Four inside corners alone can still straddle an inward notch.
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
            if (tile.HasPoint(a)) return false;
            for (int edge = 0; edge < corners.Length; edge++)
                if (Geometry2D.SegmentIntersectsSegment(a, b, corners[edge], corners[(edge + 1) % 4]).VariantType
                    != Variant.Type.Nil) return false;
        }
        return true;
    }
}
