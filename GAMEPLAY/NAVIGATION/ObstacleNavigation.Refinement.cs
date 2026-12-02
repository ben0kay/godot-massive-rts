// Resumes one exact-checked local grid search in the shared navigation queue.
using System;
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

public sealed partial class ObstacleNavigation
{
    internal static bool InsideBoundary(ObstacleField field, Vector2 point, float radius)
    {
        float edge = field.Boundary - radius;
        return Mathf.Abs(point.X) <= edge && Mathf.Abs(point.Y) <= edge;
    }

    private static bool Fits(ObstacleField field, Vector2 point, float radius) =>
        InsideBoundary(field, point, radius) && !field.IntersectsCircle(point, radius);

    private sealed class RouteRefinement
    {
        internal const int PopsPerUpdate = 512;
        private const int MaxPops = 4096;
        private const int SmoothingLookahead = 8;
        private readonly record struct Visit(float Cost, Vector2 Previous);
        private readonly ObstacleField field;
        private readonly Request request;
        private readonly Graph graph;
        private readonly float pitch;
        private readonly Dictionary<Vector2, Visit> visits = new();
        private readonly PriorityQueue<(Vector2 Point, float Cost), (float Score, int Order)> open = new();
        private int sequence, popped;
        internal int Popped => popped;

        internal RouteRefinement(ObstacleField field, Request request, Graph graph)
        {
            this.field = field;
            this.request = request;
            this.graph = graph;
            pitch = request.FineGrid ? .5f : 1f;
            if (!Fits(field, request.Start, graph.Radius)) return;
            visits.Add(request.Start, new Visit(0f, request.Start));
            open.Enqueue((request.Start, 0f), (Estimate(request.Start), sequence++));
        }

        // True means the search finished. A missing path is an inconclusive result.
        internal bool Step(int popAllowance, out Vector2[] path)
        {
            path = null;
            int limit = Math.Min(popped + popAllowance, MaxPops);
            while (popped < limit && open.TryDequeue(out var node, out _))
            {
                popped++;
                Vector2 current = node.Point;
                if (node.Cost != visits[current].Cost) continue;
                if (current != request.Start && CanApproach(field, current, request.Goal, graph.Radius, request.Stop, checkBoundary: true))
                {
                    path = BuildPath(current);
                    return true;
                }

                Vector2 scaled = (current - request.Start) / pitch;
                Vector2 center = new(Mathf.Round(scaled.X), Mathf.Round(scaled.Y));
                for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                    AddLink(current, request.Start + (center + new Vector2(x, z)) * pitch, node.Cost);

                foreach (var bridge in graph.Bridges)
                {
                    TryPortal(current, bridge.Start, bridge.End, node.Cost);
                    TryPortal(current, bridge.End, bridge.Start, node.Cost);
                }
            }
            return popped >= MaxPops || open.Count == 0;
        }

        // Prefer forward progress within the pop budget. The first exact route is sufficient.
        private float Estimate(Vector2 point) => 1.25f * Mathf.Max(0f, point.DistanceTo(request.Goal) - request.Stop);

        private void TryPortal(Vector2 from, Vector2 entry, Vector2 exit, float cost)
        {
            if (from == entry) AddLink(from, exit, cost);
            else if (from.DistanceSquaredTo(entry) <= 4f) AddLink(from, entry, cost);
        }

        private void AddLink(Vector2 from, Vector2 to, float previousCost)
        {
            if (from == to) return;
            float cost = previousCost + from.DistanceTo(to);
            if ((visits.TryGetValue(to, out var existing) && cost >= existing.Cost) ||
                !Fits(field, to, graph.Radius) || field.BlocksCorridor(from, to, graph.Radius)) return;
            visits[to] = new Visit(cost, from);
            open.Enqueue((to, cost), (cost + Estimate(to), sequence++));
        }

        private Vector2[] BuildPath(Vector2 end)
        {
            var reversed = new List<Vector2>();
            for (Vector2 point = end; point != request.Start; point = visits[point].Previous)
                reversed.Add(point);
            var path = new List<Vector2>();
            Vector2 from = request.Start;
            for (int i = reversed.Count - 1; i >= 0;)
            {
                int next = Math.Max(0, i - SmoothingLookahead);
                while (next < i && field.BlocksCorridor(from, reversed[next], graph.Radius)) next++;
                from = reversed[next];
                path.Add(from);
                i = next - 1;
            }
            return path.ToArray();
        }
    }
}
