// Builds conservative clearance lower bounds for complete effective obstacle snapshots.
using System;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed class CorridorClearanceField(int size, ushort[] lower)
{
    private const int Scale = 16;
    // Short, bounded sweeps with extra room for float slab/corner arithmetic.
    internal const double Tolerance = .375;
    private const int MaxSteps = 24;
    private const double MaxLength = 96;

    internal enum Failure { None, Unsupported, NearGeometry, StepLimit }

    internal Failure Trace(Vector2 from, Vector2 to, float radius, out float margin, out int steps)
    {
        margin = 0;
        steps = 0;
        if (!Supported(from, to, radius) || !Inside(from) || !Inside(to)) return Failure.Unsupported;
        double dx = (double)to.X - from.X, dz = (double)to.Y - from.Y;
        double length = Math.Sqrt(dx * dx + dz * dz);

        double progress = 0, residual = double.PositiveInfinity;
        for (; steps < MaxSteps;)
        {
            steps++;
            double t = length == 0 ? 0 : progress / length;
            int x = (int)Math.Floor(from.X + dx * t + size / 2d);
            int z = (int)Math.Floor(from.Y + dz * t + size / 2d);
            if ((uint)x >= (uint)size || (uint)z >= (uint)size) return Failure.Unsupported;
            double slack = lower[z * size + x] / (double)Scale - radius - Tolerance;
            if (slack <= .01) return Failure.NearGeometry;

            // A distance lower bound L at the sample guarantees L-h over
            // the entire next h units. Keep a residual for endpoint reuse.
            double remaining = length - progress;
            double advance = Math.Min(remaining, slack * .75);
            residual = Math.Min(residual, slack - advance);
            if (advance >= remaining)
            {
                margin = MathF.BitDecrement((float)residual);
                return Failure.None;
            }
            progress += advance;
        }
        return Failure.StepLimit;
    }

    internal static bool Supported(Vector2 from, Vector2 to, float radius) =>
        (radius >= 0 && radius <= 16) && from.IsFinite() && to.IsFinite() &&
        WithinMargin(from, to, MaxLength);

    private bool Inside(Vector2 point)
    {
        double half = size / 2d;
        return point.X >= -half && point.X < half && point.Y >= -half && point.Y < half;
    }

    internal static bool WithinMargin(Vector2 original, Vector2 current, double margin)
    {
        double x = (double)original.X - current.X, z = (double)original.Y - current.Y;
        return x * x + z * z < margin * margin;
    }

    internal sealed class Builder
    {
        private const int Far = 1 << 28;
        private readonly ObstacleField field;
        private readonly int size, half, stride;
        private readonly int[] raster;
        private readonly ushort[] lower;
        private readonly int[] sites;
        private readonly double[] intersections;
        private int rectangle, row, prefix, column, first, last, lastRow;
        private bool activeRectangle;
        internal CorridorClearanceField Completed { get; private set; }
        internal int Payload => lower.Length * sizeof(ushort);

        internal static int Size(ObstacleField field) =>
            field.Boundary > 0 && field.Boundary <= 512 && field.Boundary == MathF.Floor(field.Boundary)
                ? (int)field.Boundary * 2 : 0;

        internal static int PeakBytes(int size) =>
            size * (size + 1) * sizeof(int) + size * size * sizeof(ushort) +
            size * sizeof(int) + (size + 1) * sizeof(double);

        internal Builder(ObstacleField field, int size)
        {
            this.field = field;
            this.size = size;
            half = size / 2;
            stride = size + 1;
            raster = new int[size * stride];
            lower = new ushort[size * size];
            sites = new int[size];
            intersections = new double[size + 1];
        }

        internal bool Advance(long deadline)
        {
            while (Stopwatch.GetTimestamp() < deadline)
            {
                if (rectangle < field.RectangleCount) RasterRow();
                else if (prefix < size) Horizontal(prefix++);
                else if (column < size) Vertical(column++);
                else
                {
                    Completed = new CorridorClearanceField(size, lower);
                    return true;
                }
            }
            return false;
        }

        private void RasterRow()
        {
            if (!activeRectangle)
            {
                var area = field.Rectangles[rectangle];
                Vector2 min = area.Min, max = area.Max;
                // Malformed geometry cannot produce a positive certificate.
                // Cover the whole domain on any uncertain rectangle.
                if (!min.IsFinite() || !max.IsFinite() || min.X > max.X || min.Y > max.Y)
                {
                    min = new Vector2(-half, -half);
                    max = new Vector2(half, half);
                }
                const double rasterMargin = .002;
                first = (int)Math.Clamp(Math.Ceiling((double)min.X + half - 1 - rasterMargin), 0d, size);
                last = (int)Math.Clamp(Math.Floor((double)max.X + half + rasterMargin), -1d, size - 1d);
                row = (int)Math.Clamp(Math.Ceiling((double)min.Y + half - 1 - rasterMargin), 0d, size);
                lastRow = (int)Math.Clamp(Math.Floor((double)max.Y + half + rasterMargin), -1d, size - 1d);
                activeRectangle = true;
            }

            if (first <= last && row <= lastRow)
            {
                raster[row * stride + first]++;
                raster[row * stride + last + 1]--;
                row++;
                return;
            }
            rectangle++;
            activeRectangle = false;
        }

        private void Horizontal(int z)
        {
            int offset = z * stride, cover = 0, nearest = -size;
            for (int x = 0; x < size; x++)
            {
                cover += raster[offset + x];
                if (cover > 0) nearest = x;
                int delta = x - nearest;
                raster[offset + x] = nearest < 0 ? Far : delta * delta;
            }
            nearest = size;
            for (int x = size - 1; x >= 0; x--)
            {
                if (raster[offset + x] == 0) nearest = x;
                int delta = nearest - x;
                if (nearest < size) raster[offset + x] = Math.Min(raster[offset + x], delta * delta);
            }
        }

        private void Vertical(int x)
        {
            // Lower envelope of the vertical parabolas with horizontal
            // squared distance as intercept. Each site is pushed/popped once.
            int lastSite = -1;
            for (int z = 0; z < size; z++)
            {
                int cost = raster[z * stride + x];
                if (cost == Far) continue;
                double cut = double.NegativeInfinity;
                while (lastSite >= 0)
                {
                    int prior = sites[lastSite];
                    cut = (cost + z * z - raster[prior * stride + x] - prior * prior) / (2d * (z - prior));
                    if (cut > intersections[lastSite]) break;
                    lastSite--;
                }
                sites[++lastSite] = z;
                intersections[lastSite] = lastSite == 0 ? double.NegativeInfinity : cut;
            }

            int site = 0;
            for (int z = 0; z < size; z++)
            {
                // Outside the raster is pessimistically solid. This bounds
                // both map-edge clearance and any out-of-domain obstacle.
                double clearance = Math.Min(Math.Min(x, size - x - 1), Math.Min(z, size - z - 1));
                if (lastSite >= 0)
                {
                    while (site < lastSite && intersections[site + 1] < z) site++;
                    int nearest = sites[site], dz = z - nearest;
                    // Subtract both half diagonals: obstacle cell extent and
                    // query offset from its own cell center. Quantize down.
                    clearance = Math.Min(clearance, Math.Sqrt(raster[nearest * stride + x] + dz * dz) -
                        1.4142135623730952 - .01);
                }
                lower[z * size + x] = (ushort)Math.Max(0d, Math.Floor(clearance * Scale));
            }
        }
    }
}
