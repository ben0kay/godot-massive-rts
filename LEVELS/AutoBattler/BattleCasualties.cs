// Counts authoritative casualty positions without keeping per-death events.
using System;
using Godot;

namespace MassiveRts;

internal sealed class BattleCasualties
{
    internal const int Resolution = 96;
    private const int Cells = Resolution * Resolution;
    private readonly Rect2 bounds;
    private readonly int[] totals = new int[Factions.Count];
    private readonly int[] counts = new int[Cells * Factions.Count];

    internal BattleCasualties(Rect2 bounds) => this.bounds = bounds;

    internal void Record(byte faction, Vector3 position)
    {
        var uv = (new Vector2(position.X, position.Z) - bounds.Position) / bounds.Size;
        int x = Mathf.Clamp((int)(uv.X * Resolution), 0, Resolution - 1);
        int y = Mathf.Clamp((int)(uv.Y * Resolution), 0, Resolution - 1);
        counts[faction * Cells + y * Resolution + x]++;
        totals[faction]++;
    }

    internal Report Capture(double seconds, Texture2D terrain) => new(bounds, (int[])counts.Clone(), (int[])totals.Clone(), seconds, terrain);

    internal sealed class Report
    {
        private readonly int[] counts, totals;
        internal Rect2 Bounds { get; }
        internal double Seconds { get; }
        internal Texture2D Terrain { get; }
        internal int Total { get; }

        internal Report(Rect2 bounds, int[] counts, int[] totals, double seconds, Texture2D terrain)
        {
            Bounds = bounds;
            Seconds = seconds;
            Terrain = terrain;
            this.counts = counts;
            this.totals = totals;
            foreach (int count in totals) Total += count;
        }

        internal int TotalFor(int faction) => totals[faction];
        internal ReadOnlySpan<int> CellsFor(int faction) => counts.AsSpan(faction * Cells, Cells);
    }
}
