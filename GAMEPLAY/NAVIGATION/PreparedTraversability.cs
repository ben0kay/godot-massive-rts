// Battle-local, map-aligned evidence. Unknown never implies blocked or disconnected.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace MassiveRts;

internal sealed class PreparedTraversability
{
    internal const int Pitch = 1;
    private const int TileSize = 32;
    private const int TileNodes = TileSize * TileSize;
    private const int TileBytes = TileNodes * (sizeof(byte) + sizeof(ushort));
    internal enum State : byte { Unknown, Clear, Blocked }

    // Effective field identity includes the immutable obstacle geometry and bounds.
    // Grid coordinates use the same world origin and pitch for every profile.
    internal readonly record struct Key(float Tier, float Slope, float Radius, ObstacleField Field);
    private sealed class Tile
    {
        internal readonly byte[] Nodes = new byte[TileNodes];
        internal readonly ushort[] Edges = new ushort[TileNodes];
    }

    internal sealed class Layer
    {
        private readonly Key key;
        private readonly int extent, width;
        private readonly Dictionary<Vector2I, Tile> tiles = new();
        private int tileIndex, cellIndex, uniformClearTiles;
        private bool tileAllClear = true;
        private long clearNodes, blockedNodes, clearEdges, blockedEdges, queries;
        internal bool Rejected { get; private set; }
        internal int Tiles => tiles.Count;
        internal int CompletedTiles => tileIndex;
        internal bool Complete => tileIndex == TileCount;
        internal int TileCount { get; }
        private static readonly Vector2I[] Directions =
        {
            new(-1, -1), new(0, -1), new(1, -1), new(-1, 0),
            new(1, 0), new(-1, 1), new(0, 1), new(1, 1)
        };

        internal Layer(Key key, int tileCount)
        {
            this.key = key;
            TileCount = tileCount;
            extent = (int)MathF.Floor(key.Field.Boundary);
            width = 2 * extent + 1;
        }

        private bool Index(Vector2 point, out Vector2I index)
        {
            index = default;
            if (!(MathF.Abs(point.X) <= extent && MathF.Abs(point.Y) <= extent)) return false;
            int x = (int)point.X, z = (int)point.Y;
            if (x != point.X || z != point.Y) return false;
            index = new Vector2I(x + extent, z + extent);
            return true;
        }

        private bool Lookup(Vector2 point, out Tile tile, out Vector2I index, out int offset)
        {
            tile = null;
            offset = 0;
            if (!Index(point, out index) || Rejected ||
                !tiles.TryGetValue(new Vector2I(index.X / TileSize, index.Y / TileSize), out tile)) return false;
            offset = index.Y % TileSize * TileSize + index.X % TileSize;
            return true;
        }

        internal State Node(Vector2 point) =>
            Lookup(point, out var tile, out _, out int offset) ? (State)tile.Nodes[offset] : State.Unknown;

        internal State Edge(Vector2 from, Vector2 to)
        {
            if (!Lookup(from, out var tile, out var first, out int offset) || !Index(to, out var second))
                return State.Unknown;
            var delta = second - first;
            if (Math.Abs(delta.X) > 1 || Math.Abs(delta.Y) > 1 || delta == Vector2I.Zero) return State.Unknown;
            int direction = (delta.Y + 1) * 3 + delta.X + 1;
            if (direction > 4) direction--;
            return (State)((tile.Edges[offset] >> (direction * 2)) & 3);
        }

        internal void Reject() => Rejected = true;

        internal bool BuildNode(Vector2I[] order, ref int payload, int maxPayload)
        {
            var coord = order[tileIndex];
            if (!tiles.TryGetValue(coord, out var tile))
            {
                if (payload > maxPayload - TileBytes) return false;
                tile = new Tile();
                tiles.Add(coord, tile);
                payload += TileBytes;
            }

            int tileX = coord.X * TileSize, tileZ = coord.Y * TileSize;
            int columns = Math.Min(TileSize, width - tileX), rows = Math.Min(TileSize, width - tileZ);
            int x = cellIndex % columns, z = cellIndex / columns;
            int offset = z * TileSize + x;
            var from = new Vector2(tileX + x - extent, tileZ + z - extent);
            bool inside = ObstacleNavigation.InsideBoundary(key.Field, from, key.Radius);
            bool fits = false;
            if (inside)
            {
                queries++;
                fits = !key.Field.IntersectsCircle(from, key.Radius);
            }
            tile.Nodes[offset] = (byte)(fits ? State.Clear : State.Blocked);
            tileAllClear &= fits;
            if (fits) clearNodes++;
            else blockedNodes++;

            // Store directed corridor results independently of node occupancy.
            // Interior escape can be directional. A route must also check its nodes.
            ushort edges = 0;
            for (int direction = 0; direction < Directions.Length; direction++)
            {
                var to = from + (Vector2)Directions[direction];
                if (!Index(to, out _)) continue;
                bool clear = false;
                if (inside && ObstacleNavigation.InsideBoundary(key.Field, to, key.Radius))
                {
                    queries++;
                    clear = !key.Field.BlocksCorridor(from, to, key.Radius);
                }
                tileAllClear &= clear;
                if (clear) clearEdges++;
                else blockedEdges++;
                edges |= (ushort)((int)(clear ? State.Clear : State.Blocked) << (direction * 2));
            }
            tile.Edges[offset] = edges;

            if (++cellIndex == columns * rows)
            {
                if (tileAllClear && columns == TileSize && rows == TileSize) uniformClearTiles++;
                tileAllClear = true;
                cellIndex = 0;
                tileIndex++;
            }
            return true;
        }

        internal string Describe()
        {
            long totalNodes = (long)width * width;
            long totalEdges = 4L * width * (width - 1) + 4L * (width - 1) * (width - 1);
            return $"tiles {CompletedTiles:N0} complete/{Tiles:N0} allocated/{TileCount:N0} possible · " +
                $"nodes clear/blocked/unknown {clearNodes:N0}/{blockedNodes:N0}/{totalNodes - clearNodes - blockedNodes:N0} · " +
                $"directed edges clear/blocked/unknown {clearEdges:N0}/{blockedEdges:N0}/{totalEdges - clearEdges - blockedEdges:N0} · " +
                $"exact queries {queries:N0} · uniformly clear full tiles {uniformClearTiles:N0} · payload {Tiles * TileBytes:N0} B";
        }
    }

    private readonly Dictionary<Key, Layer> layers = new();
    private readonly Layer[] ordered;
    private readonly Vector2I[] tiles;
    private readonly long started = Stopwatch.GetTimestamp();
    private readonly double sliceMs, wallMs;
    private readonly int maxPayload;
    private double work, largest, elapsed;
    private int payload, profile;
    private bool firstSlice = true;
    internal string Outcome { get; private set; }
    internal bool HasData => payload > 0;
    internal int AllocatedTiles => ordered.Sum(layer => layer.Tiles);
    internal int ReadyProfiles => ordered.Count(layer => layer.Tiles > 0 && !layer.Rejected);

    internal PreparedTraversability(ObstacleField root, IEnumerable<Key> profiles, double sliceMs, double wallMs, int maxPayload)
    {
        this.sliceMs = sliceMs;
        this.wallMs = wallMs;
        this.maxPayload = maxPayload;
        int extent = root is { Boundary: > 0f and <= 1024f } ? (int)MathF.Floor(root.Boundary) : -1;
        var keys = profiles.Where(key => key.Field != null && key.Field.Boundary == root?.Boundary &&
            float.IsFinite(key.Radius) && key.Radius > 0f).ToArray();
        if (extent < 0 || keys.Length == 0)
        {
            tiles = Array.Empty<Vector2I>();
            ordered = Array.Empty<Layer>();
            Finish(extent < 0 ? "Unsupported battlefield bounds or missing field" : "No selected supported profiles");
            return;
        }
        int side = (2 * extent + TileSize) / TileSize;
        // Begin near map center and spread outward using the same ordering for every profile.
        tiles = Enumerable.Range(0, side * side).Select(index => new Vector2I(index % side, index / side))
            .OrderBy(tile => (tile * TileSize + new Vector2I(TileSize / 2, TileSize / 2) -
                new Vector2I(extent, extent)).LengthSquared()).ToArray();
        foreach (var key in keys) layers.Add(key, new Layer(key, tiles.Length));
        ordered = layers.Values.ToArray();
    }

    internal Layer Find(Key key) => Outcome != null ? layers.GetValueOrDefault(key) : null;

    internal bool Advance()
    {
        if (Outcome != null) return true;
        long slice = firstSlice ? started : Stopwatch.GetTimestamp();
        firstSlice = false;
        string stop = null;
        while (Stopwatch.GetElapsedTime(slice).TotalMilliseconds < sliceMs)
        {
            if (Stopwatch.GetElapsedTime(started).TotalMilliseconds >= wallMs)
            {
                stop = "Elapsed budget exhausted";
                break;
            }
            var layer = ordered[profile];
            int completed = layer.CompletedTiles;
            if (!layer.BuildNode(tiles, ref payload, maxPayload))
            {
                stop = "Payload budget exhausted";
                break;
            }
            if (layer.CompletedTiles == completed) continue;
            if (ordered.All(candidate => candidate.Complete))
            {
                stop = "Complete";
                break;
            }
            do { profile = (profile + 1) % ordered.Length; } while (ordered[profile].Complete);
        }
        double duration = Stopwatch.GetElapsedTime(slice).TotalMilliseconds;
        work += duration;
        largest = Math.Max(largest, duration);
        return stop != null && Finish(stop);
    }

    private bool Finish(string outcome)
    {
        Outcome = outcome;
        elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        return true;
    }

    internal string Describe() =>
        $"Shared traversability · {Outcome ?? "incomplete"} · pitch {Pitch} · ready profiles {ReadyProfiles}/{ordered.Length} · payload {payload:N0}/{maxPayload:N0} B · " +
        $"wall {elapsed:F3} ms (overrun {Math.Max(0, elapsed - wallMs):F3}) · build work {work:F3} ms · " +
        $"largest build slice {largest:F3} ms (overrun {Math.Max(0, largest - sliceMs):F3}) · same-attempt only, no retry reuse";
}
