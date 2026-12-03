// Indexes living unit centres in a reusable deterministic uniform grid.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabSpatialIndex(int capacity, float extent, float width)
{
    public readonly float Width = width;
    public readonly float Extent = extent;
    public readonly int Side = Mathf.CeilToInt(2 * extent / width) + 1;
    private readonly Dictionary<int, int> heads = new(capacity);
    public readonly int[] Next = new int[capacity];
    public readonly int[] Cells = new int[capacity];

    public int Coordinate(float value) => Mathf.Clamp(Mathf.FloorToInt((value + Extent) / Width), 0, Side - 1);
    public int Head(int x, int y) => (uint)x < (uint)Side && (uint)y < (uint)Side ? (heads.TryGetValue(y * Side + x, out int id) ? id : -1) : -1;

    public void Rebuild(ReadOnlySpan<LabUnit> units)
    {
        heads.Clear();
        for (int i = units.Length - 1; i >= 0; i--)
        {
            if (units[i].Health <= 0) continue;
            var p = units[i].Position;
            int cell = Coordinate(p.Y) * Side + Coordinate(p.X);
            Cells[i] = cell;
            Next[i] = heads.TryGetValue(cell, out int first) ? first : -1;
            heads[cell] = i;
        }
    }

    public int Nearest(ReadOnlySpan<LabUnit> units, in LabUnit source, float radius, int budget)
    {
        var p = source.Position;
        int cx = Coordinate(p.X), cy = Coordinate(p.Y);
        int rings = Mathf.CeilToInt(radius / Width);
        int best = -1;
        float bestDistance = radius * radius;
        // Visit near cells first. Both the ring count and candidate count are bounded.
        for (int ring = 0; ring <= rings && budget > 0; ring++)
            for (int y = cy - ring; y <= cy + ring && budget > 0; y++)
                for (int x = cx - ring; x <= cx + ring && budget > 0; x++)
                {
                    if (Math.Max(Math.Abs(x - cx), Math.Abs(y - cy)) != ring) continue;
                    for (int id = Head(x, y); id >= 0 && budget > 0; id = Next[id])
                    {
                        budget--;
                        if (units[id].Faction == source.Faction) continue;
                        float distance = p.DistanceSquaredTo(units[id].Position);
                        if (distance >= bestDistance) continue;
                        bestDistance = distance;
                        best = id;
                    }
                }
        return best;
    }
}
