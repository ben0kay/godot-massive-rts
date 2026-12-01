// Processes voluntary heavy-unit contacts and bounded battle-local forest clearing.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class ForestCrushing
{
    private readonly record struct ContactEvent(Vector2I Cell, Vector3 Axis, float Duration, bool Scattered);
    private readonly ForestCover forest;
    private readonly float boundary, regularTier, denseTier, refreshInterval, minFall, maxFall, speedMultiplier, lifetime;
    private readonly int clearBudget, visualLimit;
    private readonly bool denseEnabled;
    private readonly Queue<ContactEvent> queue = new();
    private readonly HashSet<Vector2I> pending = new();
    private readonly List<ForestCover.FallingTree> falling = new();
    private float age, refreshIn;
    private bool floorDirty, denseDirty;

    internal System.Action<Vector2I> CellCleared { get; set; }
    internal System.Action FlushTerrainDisplay { get; set; }
    internal int Pending => queue.Count;
    internal int Cleared { get; private set; }
    internal int Refreshes { get; private set; }
    internal int Falling { get; private set; }
    internal int Fallen => falling.Count - Falling;
    internal bool DenseEnabled => denseEnabled;
    internal ObstacleRectangle[] DenseMovement { get; private set; }
    internal ObstacleField DenseSight { get; private set; }

    internal static ForestCrushing Create(ForestCover forest, SimulationSettings settings, float boundary)
    {
        if (!settings.EnableForestCrushing || forest == null) return null;
        bool dense = settings.EnableDenseForestCrushing && forest.HasDense;
        return dense || forest.HasRegular || forest.HasScattered ? new ForestCrushing(forest, settings, boundary, dense) : null;
    }

    private ForestCrushing(ForestCover forest, SimulationSettings settings, float boundary, bool dense)
    {
        this.forest = forest;
        this.boundary = boundary;
        regularTier = Bounded(settings.MinimumForestCrushTier, 4f, 1f);
        denseTier = Bounded(settings.MinimumDenseForestCrushTier, 7f, 2f);
        denseEnabled = dense;
        clearBudget = Mathf.Clamp(settings.ForestCellsClearedPerTick, 1, 32);
        visualLimit = Mathf.Clamp(settings.MaximumFallingTrees, 0, 512);
        minFall = Bounded(settings.MinimumTreeFallSeconds, .35f, .05f, 5f);
        maxFall = Bounded(settings.MaximumTreeFallSeconds, 2f, minFall, 10f);
        speedMultiplier = Bounded(settings.TreeFallSpeedMultiplier, 1f, .1f, 5f);
        lifetime = Bounded(settings.FallenTreeLifetime, 15f, 0f, 60f);
        refreshInterval = Bounded(settings.ForestRefreshInterval, .25f, .05f, 2f);
        if (forest.HasRegular || denseEnabled) forest.PrepareCrushableFloor();
        if (denseEnabled) RebuildDense();
    }

    private static float Bounded(float value, float fallback, float min, float max = float.MaxValue) =>
        Mathf.Clamp(float.IsFinite(value) ? value : fallback, min, max);

    internal void Contact(Vector2 from, Vector2 to, in UnitStats unit, float delta)
    {
        bool regular = unit.SizeTier >= regularTier && forest.HasRegular;
        bool dense = denseEnabled && unit.SizeTier >= denseTier && forest.HasDense;
        bool scattered = unit.SizeTier >= regularTier && forest.HasScattered;
        if ((!regular && !dense && !scattered) || from.DistanceSquaredTo(to) <= .00000001f) return;
        float radius = unit.Footprint;
        var padding = Vector2.One * (radius + (scattered ? ForestCover.ScatteredTrunkRadius : 0f));
        Vector2 low = (from.Min(to) - padding) / WorldPaint.CellSize;
        Vector2 high = (from.Max(to) + padding) / WorldPaint.CellSize;
        var min = new Vector2I(Mathf.FloorToInt(low.X), Mathf.FloorToInt(low.Y));
        var max = new Vector2I(Mathf.FloorToInt(high.X), Mathf.FloorToInt(high.Y));
        if (!forest.IntersectsForestBounds(min, max)) return;
        Vector3 axis = default;
        float duration = 0f;
        for (int z = min.Y; z <= max.Y; z++)
        for (int x = min.X; x <= max.X; x++)
        {
            var cell = new Vector2I(x, z);
            if (pending.Contains(cell)) continue;
            bool woodland = forest.TryCrushableCell(cell, regular, dense);
            if (woodland)
            {
                var area = new ObstacleRectangle(x, z, 1, 1) { GridSize = WorldPaint.CellSize };
                if (!ObstacleField.TouchesSweep(area, from, to, radius)) continue;
            }
            else if (!scattered || !forest.TouchesScatteredTree(cell, from, to, radius)) continue;
            if (duration == 0f)
            {
                Vector2 travel = to - from;
                float distance = travel.Length();
                axis = new Vector3(travel.Y / distance, 0f, -travel.X / distance);
                duration = Mathf.Clamp(2.5f / Mathf.Max(distance / delta, .1f) / speedMultiplier, minFall, maxFall);
            }
            pending.Add(cell);
            queue.Enqueue(new ContactEvent(cell, axis, duration, !woodland));
        }
    }

    // A true result asks the battle to refresh its shared sight and movement fields.
    internal bool Step(float delta)
    {
        if (queue.Count == 0 && falling.Count == 0 && !floorDirty) return false;
        age += delta;
        Falling = 0;
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var tree = falling[i];
            float elapsed = age - tree.Started;
            if (elapsed < tree.Duration)
            {
                forest.DrawFall(tree, Mathf.Max(0f, elapsed / tree.Duration));
                Falling++;
            }
            else if (elapsed >= tree.Duration + lifetime)
            {
                forest.HideFallen(tree.Index);
                falling[i] = falling[^1];
                falling.RemoveAt(falling.Count - 1);
            }
            else if (elapsed - delta < tree.Duration) forest.DrawFall(tree, 1f);
        }
        for (int i = 0; i < clearBudget && queue.TryDequeue(out var contact); i++)
        {
            pending.Remove(contact.Cell);
            int before = falling.Count;
            // Decorative trees share the falling budget, but never trigger
            // forest floor, minimap, movement or line-of-sight refreshes.
            if (contact.Scattered)
            {
                forest.ClearScatteredTree(contact.Cell, contact.Axis, contact.Duration, age, visualLimit, falling);
                Falling += falling.Count - before;
                continue;
            }
            if (!floorDirty) refreshIn = refreshInterval;
            floorDirty = true;
            denseDirty |= forest.ClearCell(contact.Cell, contact.Axis, contact.Duration, age, visualLimit, falling);
            Falling += falling.Count - before;
            Cleared++;
            CellCleared?.Invoke(contact.Cell);
        }
        if (!floorDirty || (refreshIn -= delta) > 0f) return false;
        forest.RefreshCrushedForest(denseDirty);
        floorDirty = false;
        FlushTerrainDisplay?.Invoke();
        Refreshes++;
        if (!denseDirty) return false;
        denseDirty = false;
        RebuildDense();
        return true;
    }

    private void RebuildDense()
    {
        DenseMovement = forest.CompileDenseMovement(denseTier);
        DenseSight = ObstacleField.CreateDenseForestSight(DenseMovement, boundary);
    }
}
