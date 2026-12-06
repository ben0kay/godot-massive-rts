// Battle-local CRUISE2 movement inputs built from the existing terrain and unit state.
using System.Collections.Generic;
using System.Diagnostics;
using Godot;

namespace MassiveRts;

internal sealed partial class MovementExperiments
{
    private const int MaxSurfaceEntries = 256 * 1024;

    private struct TargetFacts
    {
        internal int Stamp;
        internal Vector3 Position;
        internal bool DenseForest;
        internal TerrainTrench Trench;
    }

    private TargetFacts[] targetFacts;
    private Dictionary<Vector2I, MovementSurface> surfaceFlags;
    private HashSet<Vector2I> roads, marsh, rubble;
    private int roadCount, marshCount, rubbleCount;
    private long inputsTicks;
    private TerrainHeightField gradientSource;
    private Dictionary<Vector2I, Vector2[]> gradients;
    private int gradientBytes;

    internal void PrepareMovementInputs(UnitState units)
    {
        if (Requested.Backend is not (MovementBackend.Cruise2 or MovementBackend.Horizon1)) return;
        long started = Stopwatch.GetTimestamp();
        roads = units.RoadCells;
        marsh = units.MarshCells;
        rubble = units.HeavyRubbleCells;
        roadCount = roads?.Count ?? 0;
        marshCount = marsh?.Count ?? 0;
        rubbleCount = rubble?.Count ?? 0;
        int count = roadCount + marshCount + rubbleCount;
        if (count > 0 && count <= MaxSurfaceEntries)
        {
            surfaceFlags = new(count);
            Add(roads, MovementSurface.Road);
            Add(marsh, MovementSurface.Marsh);
            Add(rubble, MovementSurface.Rubble);
        }
        gradientSource = units.Grounding?.Field;
        gradients = gradientSource?.PrepareMovementGradients(out gradientBytes);
        inputsTicks = Stopwatch.GetTimestamp() - started;

        void Add(HashSet<Vector2I> cells, MovementSurface flag)
        {
            if (cells == null) return;
            foreach (var cell in cells)
            {
                surfaceFlags.TryGetValue(cell, out var flags);
                surfaceFlags[cell] = flags | flag;
            }
        }
    }

    internal Dictionary<Vector2I, MovementSurface> PreparedSurfaces(UnitState units) =>
        surfaceFlags != null && roads == units.RoadCells && roadCount == (roads?.Count ?? 0) &&
        marsh == units.MarshCells && marshCount == (marsh?.Count ?? 0) &&
        rubble == units.HeavyRubbleCells && rubbleCount == (rubble?.Count ?? 0) ? surfaceFlags : null;

    internal Dictionary<Vector2I, Vector2[]> PreparedGradients(TerrainHeightField field) =>
        gradientSource == field ? gradients : null;

    internal bool CanDetectGroundTarget(UnitState units, Vector3 observer, int target)
    {
        // Positions can change within the serial movement pass. Cache only the
        // target-side predicates, while its position and the fixed tick match.
        if (units.Forest == null && units.Trenches == null) return true;
        targetFacts ??= new TargetFacts[units.Position.Length];
        ref var facts = ref targetFacts[target];
        Vector3 position = units.Position[target];
        int stamp = CruiseTick + 1;
        if (facts.Stamp != stamp || facts.Position != position)
        {
            facts.Stamp = stamp;
            facts.Position = position;
            facts.DenseForest = units.InDenseForest(position);
            facts.Trench = units.TargetTrench(target);
        }
        return (!facts.DenseForest || units.InDenseForest(observer)) &&
            (facts.Trench == null || units.Trenches.Occupied(observer, includeRamps: true) == facts.Trench);
    }

    private void ClearPreparedInputs()
    {
        targetFacts = null;
        surfaceFlags = null;
        roads = marsh = rubble = null;
        gradientSource = null;
        gradients = null;
        gradientBytes = 0;
        inputsTicks = 0;
    }
}
