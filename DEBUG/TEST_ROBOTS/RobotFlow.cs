// Owns the robot-only static grid and incremental multi-source faction fields.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed class RobotFlow
{
    private const int MaxCells = 1_048_576, SliceCells = 16_384, SeedSlice = 512, RefreshTicks = 30;
    private const byte West = 1, East = 2, North = 4, South = 8;

    private sealed class FactionField(int count)
    {
        internal int[] Next = new int[count], WorkNext = new int[count];
        internal int[] Root = new int[count], WorkRoot = new int[count];
        internal readonly int[] Queue = new int[count];
        internal Dictionary<int, int> Owners = new(), WorkOwners = new();
        internal readonly Dictionary<int, (int Id, Vector2 Position)> Occupied = new();
        internal Dictionary<int, (int Id, Vector2 Position)>.Enumerator Sources;
        internal int Head, Tail, Version;
        internal long RefreshTime;
        internal bool Seeding, Building, KnownSeeds;
    }

    private readonly ObstacleField obstacles;
    private readonly byte[] links;
    private readonly bool[] walkable;
    private readonly FactionField[] fields;
    private readonly Vector2 origin;
    internal readonly float Pitch;
    internal readonly int Width, Height, WalkableCells;
    internal readonly long BuildTime;
    internal int CellCount => walkable.Length;

    internal RobotFlow(float pitch, float edge, ObstacleField obstacles)
    {
        long started = Stopwatch.GetTimestamp();
        Pitch = pitch;
        this.obstacles = obstacles;
        origin = new Vector2(-edge, -edge);
        Width = Height = Mathf.FloorToInt(2f * edge / pitch) + 1;
        if (Width <= 0 || (long)Width * Height > MaxCells)
            throw new InvalidOperationException($"Robot navigation exceeds {MaxCells:N0} cells. Select a coarser resolution.");

        walkable = new bool[Width * Height];
        links = new byte[walkable.Length];
        for (int i = 0; i < walkable.Length; i++)
        {
            if (obstacles?.IntersectsCircleUnprofiled(Center(i), RobotBattle.Radius) == true) continue;
            walkable[i] = true;
            WalkableCells++;
        }
        for (int i = 0; i < walkable.Length; i++)
        {
            if (!walkable[i]) continue;
            if (i % Width + 1 < Width) Connect(i, i + 1, East, West);
            if (i + Width < CellCount) Connect(i, i + Width, South, North);
        }
        fields = new[] { new FactionField(CellCount), new FactionField(CellCount) };
        BuildTime = Stopwatch.GetTimestamp() - started;
    }

    internal Vector2 Center(int cell) => origin + new Vector2(cell % Width, cell / Width) * Pitch;

    private void Connect(int a, int b, byte forward, byte reverse)
    {
        if (!walkable[b] || !Clear(Center(a), Center(b))) return;
        links[a] |= forward;
        links[b] |= reverse;
    }

    private bool Clear(Vector2 from, Vector2 to) =>
        from == to || obstacles?.FirstHit(from, to, RobotBattle.Radius, out _) != true;

    private int Cell(Vector2 position)
    {
        Vector2 relative = (position - origin) / Pitch;
        int x = Mathf.Clamp(Mathf.RoundToInt(relative.X), 0, Width - 1);
        int z = Mathf.Clamp(Mathf.RoundToInt(relative.Y), 0, Height - 1);
        return z * Width + x;
    }

    internal int Version(int team) => fields[team].Version;
    internal bool IsWalkable(int cell) => walkable[cell];
    internal int Next(int team, int cell) => fields[team].Version != 0 ? fields[team].Next[cell] : -1;

    internal bool TryStart(int team, int tick)
    {
        var field = fields[team];
        if (field.Seeding || field.Building || tick % RefreshTicks != team * (RefreshTicks / 2)) return false;
        field.WorkOwners.Clear();
        field.Occupied.Clear();
        field.RefreshTime = 0;
        field.KnownSeeds = true;
        return true;
    }

    internal void AddSource(int team, int id, Vector2 position) => fields[team].Occupied.TryAdd(Cell(position), (id, position));

    internal void SetSources(int team)
    {
        var field = fields[team];
        field.Sources = field.Occupied.GetEnumerator();
        field.Seeding = true;
    }

    private void AdvanceSources(FactionField field)
    {
        int budget = SeedSlice;
        while (budget-- > 0)
        {
            if (!field.Sources.MoveNext())
            {
                FinishSources(field);
                return;
            }
            var (cell, source) = field.Sources.Current;
            var (id, position) = source;
            int x = cell % Width, z = cell / Width;
            for (int row = Math.Max(0, z - 1); row <= Math.Min(Height - 1, z + 1); row++)
            for (int col = Math.Max(0, x - 1); col <= Math.Min(Width - 1, x + 1); col++)
            {
                int seed = row * Width + col;
                if (!walkable[seed] || field.WorkOwners.ContainsKey(seed) || !Clear(Center(seed), position)) continue;
                field.WorkOwners.Add(seed, id);
                field.KnownSeeds &= field.Owners.ContainsKey(seed);
            }
        }
    }

    private static void FinishSources(FactionField field)
    {
        field.Seeding = false;
        if (field.Version != 0 && field.KnownSeeds && field.WorkOwners.Count == field.Owners.Count)
        {
            // Replace dead or moved representatives without rebuilding identical destinations.
            (field.Owners, field.WorkOwners) = (field.WorkOwners, field.Owners);
            return;
        }

        Array.Fill(field.WorkNext, -1);
        field.Head = field.Tail = 0;
        foreach (int seed in field.WorkOwners.Keys)
        {
            field.WorkNext[seed] = field.WorkRoot[seed] = seed;
            field.Queue[field.Tail++] = seed;
        }
        field.Building = true;
    }

    internal bool IsBuilding(int team) => fields[team].Building || fields[team].Seeding;

    internal void Advance(int team, long started, ref RobotBattle.Counts metrics)
    {
        var field = fields[team];
        if (field.Seeding) AdvanceSources(field);
        if (field.Building)
        {
            int budget = SliceCells;
            while (budget-- > 0 && field.Head < field.Tail)
            {
                int cell = field.Queue[field.Head++];
                byte mask = links[cell];
                if ((mask & West) != 0) Visit(field, cell - 1, cell);
                if ((mask & East) != 0) Visit(field, cell + 1, cell);
                if ((mask & North) != 0) Visit(field, cell - Width, cell);
                if ((mask & South) != 0) Visit(field, cell + Width, cell);
            }
            field.RefreshTime += Stopwatch.GetTimestamp() - started;
            if (field.Head == field.Tail)
            {
                (field.Next, field.WorkNext) = (field.WorkNext, field.Next);
                (field.Root, field.WorkRoot) = (field.WorkRoot, field.Root);
                (field.Owners, field.WorkOwners) = (field.WorkOwners, field.Owners);
                field.Version++;
                field.Building = false;
                metrics.FlowRefreshes++;
                metrics.FlowMaxRefresh = Math.Max(metrics.FlowMaxRefresh, field.RefreshTime);
            }
        }
        else if (field.Seeding) field.RefreshTime += Stopwatch.GetTimestamp() - started;
        metrics.FlowTime += Stopwatch.GetTimestamp() - started;
    }

    private static void Visit(FactionField field, int adjacent, int parent)
    {
        if (field.WorkNext[adjacent] >= 0) return;
        field.WorkNext[adjacent] = parent;
        field.WorkRoot[adjacent] = field.WorkRoot[parent];
        field.Queue[field.Tail++] = adjacent;
    }

    internal int Attach(int team, Vector2 position)
    {
        int cell = Cell(position);
        if (Next(team, cell) >= 0 && Clear(position, Center(cell))) return cell;
        int x = cell % Width, z = cell / Width;
        int best = -1;
        float distance = float.PositiveInfinity;
        for (int row = Math.Max(0, z - 1); row <= Math.Min(Height - 1, z + 1); row++)
        for (int col = Math.Max(0, x - 1); col <= Math.Min(Width - 1, x + 1); col++)
        {
            int candidate = row * Width + col;
            if (candidate == cell || Next(team, candidate) < 0) continue;
            Vector2 center = Center(candidate);
            float squared = position.DistanceSquaredTo(center);
            if (squared >= distance || !Clear(position, center)) continue;
            best = candidate;
            distance = squared;
        }
        return best;
    }

    internal int Destination(int team, int cell)
    {
        if (cell < 0 || Next(team, cell) < 0) return -1;
        var field = fields[team];
        return field.Owners[field.Root[cell]];
    }
}
