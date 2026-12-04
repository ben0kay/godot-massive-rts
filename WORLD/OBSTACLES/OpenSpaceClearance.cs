// Builds a bounded occupancy certificate for one immutable effective obstacle field.
using System;
using Godot;

namespace MassiveRts;

internal sealed class OpenSpaceClearance
{
    private const int Cells = 128;
    private const int Stride = Cells + 1;
    private const int MaxRectangles = 16_384;
    private const float MaxCoordinate = 4096f;
    private const float MaxRadius = 32f;
    private const float MaxAxisStep = 8f;
    // At supported coordinate magnitudes this exceeds the roundoff in the float
    // swept bounds and slab arithmetic by more than an order of magnitude.
    private const float RoundingMargin = 0.0625f;
    internal const int PayloadBytes = Stride * Stride * sizeof(int);

    internal enum Result { Clear, Occupied, Limits, Boundary }

    private readonly int[] occupiedPrefix;
    private readonly float inverseCell;
    private readonly float boundary;

    private OpenSpaceClearance(int[] occupiedPrefix, float inverseCell, float boundary)
    {
        this.occupiedPrefix = occupiedPrefix;
        this.inverseCell = inverseCell;
        this.boundary = boundary;
    }

    private static int Cell(float coordinate, float inverse) => (int)MathF.Floor(coordinate * inverse) + Cells / 2;

    // =========================================================
    // Range-add each rectangle to a difference grid, then turn it into a summed
    // area table of occupied cells. Out-of-grid rectangles conservatively mark
    // the nearest edge cell. Each tile includes every rectangle touching it.
    internal static OpenSpaceClearance Build(ObstacleField field)
    {
        if (field.RectangleCount is 0 or > MaxRectangles || !(field.Boundary > 0f && field.Boundary <= MaxCoordinate))
            return null;
        int cell = 4;
        while (cell * (Cells / 2) < field.Boundary) cell *= 2;
        float inverse = 1f / cell;
        var grid = new int[Stride * Stride];
        foreach (var rectangle in field.Rectangles)
        {
            Vector2 min = rectangle.Min, max = rectangle.Max;
            if (!Supported(min) || !Supported(max) || min.X > max.X || min.Y > max.Y) return null;
            int left = Math.Clamp(Cell(min.X, inverse), 0, Cells - 1);
            int right = Math.Clamp(Cell(max.X, inverse), 0, Cells - 1) + 1;
            int top = Math.Clamp(Cell(min.Y, inverse), 0, Cells - 1);
            int bottom = Math.Clamp(Cell(max.Y, inverse), 0, Cells - 1) + 1;
            grid[top * Stride + left]++;
            grid[top * Stride + right]--;
            grid[bottom * Stride + left]--;
            grid[bottom * Stride + right]++;
        }

        Span<int> columnCoverage = stackalloc int[Cells];
        columnCoverage.Clear();
        for (int y = 0; y < Cells; y++)
        {
            int coverage = 0, occupied = 0;
            int row = y * Stride;
            for (int x = 0; x < Cells; x++)
            {
                columnCoverage[x] += grid[row + x];
                coverage += columnCoverage[x];
                if (coverage > 0) occupied++;
                grid[row + x] = occupied;
            }
        }

        // Move the grid one column and row right/down so every lookup can read
        // a sentinel border. Traverse backwards to preserve unread row totals.
        for (int y = Cells - 1; y >= 0; y--)
        for (int x = Cells - 1; x >= 0; x--)
            grid[(y + 1) * Stride + x + 1] = grid[y * Stride + x];
        Array.Clear(grid, 0, Stride);
        for (int y = 1; y <= Cells; y++)
        {
            grid[y * Stride] = 0;
            for (int x = 1; x <= Cells; x++)
                grid[y * Stride + x] += grid[(y - 1) * Stride + x];
        }
        return new OpenSpaceClearance(grid, inverse, field.Boundary);
    }

    // =========================================================
    // Cover the whole swept disc with an expanded bounding box. A single
    // occupied tile anywhere in the box delegates to exact clipping.
    internal Result Check(Vector2 from, Vector2 to, float radius)
    {
        if (!(radius >= 0f && radius <= MaxRadius) || !Supported(from) || !Supported(to) ||
            MathF.Abs(to.X - from.X) > MaxAxisStep || MathF.Abs(to.Y - from.Y) > MaxAxisStep)
            return Result.Limits;

        float edge = boundary - radius;
        if (MathF.Abs(from.X) > edge || MathF.Abs(from.Y) > edge ||
            MathF.Abs(to.X) > edge || MathF.Abs(to.Y) > edge)
            return Result.Boundary;

        float expansion = radius + RoundingMargin;
        int left = Cell(MathF.Min(from.X, to.X) - expansion, inverseCell);
        int right = Cell(MathF.Max(from.X, to.X) + expansion, inverseCell) + 1;
        int top = Cell(MathF.Min(from.Y, to.Y) - expansion, inverseCell) * Stride;
        int bottom = (Cell(MathF.Max(from.Y, to.Y) + expansion, inverseCell) + 1) * Stride;
        if (left < 0 || right > Cells || top < 0 || bottom > Cells * Stride) return Result.Limits;
        int occupied = occupiedPrefix[bottom + right] - occupiedPrefix[bottom + left] -
            occupiedPrefix[top + right] + occupiedPrefix[top + left];
        return occupied == 0 ? Result.Clear : Result.Occupied;
    }

    private static bool Supported(Vector2 point) =>
        MathF.Abs(point.X) <= MaxCoordinate && MathF.Abs(point.Y) <= MaxCoordinate;
}
