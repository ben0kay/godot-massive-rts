// Stores every living centre for bounded swept-footprint queries and in-tick reservations.
using System.Collections.Generic;
using Godot;

namespace MassiveRts.MovementLab;

internal sealed class LabOccupancy(int capacity, float width)
{
    private readonly Dictionary<Vector2I, int> heads = new(capacity);
    private readonly Vector2I[] cells = new Vector2I[capacity];
    private readonly int[] previous = new int[capacity];
    public readonly int[] Next = new int[capacity];

    private Vector2I Cell(Vector2 p) => new(Mathf.FloorToInt(p.X / width), Mathf.FloorToInt(p.Y / width));
    public int Head(int x, int y) => heads.TryGetValue(new Vector2I(x, y), out int id) ? id : -1;

    public (Vector2I Min, Vector2I Max) Bounds(Vector2 origin, Vector2 end, float reach)
    {
        var padding = Vector2.One * reach;
        return (Cell(new Vector2(Mathf.Min(origin.X, end.X), Mathf.Min(origin.Y, end.Y)) - padding),
            Cell(new Vector2(Mathf.Max(origin.X, end.X), Mathf.Max(origin.Y, end.Y)) + padding));
    }

    public void Rebuild(LabUnit[] units)
    {
        heads.Clear();
        for (int id = units.Length - 1; id >= 0; id--)
            if (units[id].Health > 0) Insert(id, Cell(units[id].Position));
    }

    public void Move(int id, Vector2 destination)
    {
        var nextCell = Cell(destination);
        var oldCell = cells[id];
        if (nextCell == oldCell) return;
        int before = previous[id], after = Next[id];
        if (before >= 0) Next[before] = after;
        else if (after >= 0) heads[oldCell] = after;
        else heads.Remove(oldCell);
        if (after >= 0) previous[after] = before;
        Insert(id, nextCell);
    }

    private void Insert(int id, Vector2I cell)
    {
        int first = Head(cell.X, cell.Y);
        cells[id] = cell;
        previous[id] = -1;
        Next[id] = first;
        if (first >= 0) previous[first] = id;
        heads[cell] = id;
    }
}
