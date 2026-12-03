// Resolves persisted field cells into bounded clusters in the shared undergrowth chunks.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class WorldPaint
{
    private readonly record struct FieldCell(Vector2I Cell, SceneryDefinition Asset, int ClusterCount, int DensityTier, float Height);

    private readonly Dictionary<Vector2I, (int Tier, float Height)> resolvedFieldAppearance = new();
    private Godot.Collections.Dictionary<Vector2I, string> resolvedFieldCells;
    private Godot.Collections.Dictionary<Vector2I, Vector4> resolvedFieldOverrides;
    private int resolvedFieldGridEdge = -1;

    private bool HasFieldPaint => data?.SceneryFieldCells.Count > 0 && SceneryLodSettings.Current.FieldBudget > 0;

    // =========================================================
    // Manual field painting uses one blocker collection for the whole brush,
    // and the same conservative visual clearance as generated fields.
    internal IEnumerable<Vector2I> EligibleFieldBrush(IEnumerable<Vector2I> cells, FieldVisualProfile visual)
    {
        var (blocked, solids) = PlantBlockers();
        blocked.UnionWith(data.ForestCells);
        blocked.UnionWith(data.DenseForestCells);
        blocked.UnionWith(data.ScatteredTreeCells.Keys);
        float radius = SceneryFieldGenerator.FieldClearance(visual);
        var surface = Surface;
        foreach (var cell in cells)
        {
            if (!Contains(cell) || blocked.Contains(cell)) continue;
            var center = GroundVegetation.Center(cell);
            if (IntersectsSolid(center, solids, radius) ||
                !GroundVegetation.FitsSurface(surface, center, radius, out _)) continue;
            yield return cell;
        }
    }

    // =========================================================
    private void CollectFieldCells(HashSet<Vector2I> blocked, int budget, Action<Vector2I, FieldCell> add)
    {
        RefreshFieldAppearance();
        var usedByType = new Dictionary<SceneryDefinition, int>();
        foreach (var stamp in data.SceneryFieldCells.OrderBy(item => item.Key.Y).ThenBy(item => item.Key.X))
        {
            if (budget <= 0) break;
            if (!Contains(stamp.Key) || blocked.Contains(stamp.Key)) continue;
            var asset = SceneryCatalog.FieldAsset(stamp.Value);
            var visual = asset?.Field.Visual;
            if (visual?.ClusterProvider == null) continue;
            usedByType.TryGetValue(asset, out int used);
            int count = Math.Min(Math.Min(budget, Mathf.Clamp(visual.ClustersPerCell, 1, 4)),
                Math.Max(0, visual.InstanceBudget) - used);
            if (count == 0) continue;
            usedByType[asset] = used + count;
            budget -= count;
            if (!resolvedFieldAppearance.TryGetValue(stamp.Key, out var appearance))
                appearance = (visual.Growth?.DefaultTier ?? 0, visual.Growth?.Defaults.Y ?? 1f);
            var (densityTier, height) = appearance;
            add(stamp.Key, new FieldCell(stamp.Key, asset, count, densityTier, height));
        }
    }

    // =========================================================
    // Refresh once per paint snapshot or map resize. Runtime blocker changes
    // reuse these results, including cells that were blocked when first built.
    private void RefreshFieldAppearance()
    {
        var cells = data.SceneryFieldCells;
        var overrides = data.SceneryFieldAppearance;
        int edge = GridEdge;
        if (ReferenceEquals(cells, resolvedFieldCells) && ReferenceEquals(overrides, resolvedFieldOverrides) &&
            edge == resolvedFieldGridEdge) return;

        resolvedFieldCells = cells;
        resolvedFieldOverrides = overrides;
        resolvedFieldGridEdge = edge;
        resolvedFieldAppearance.Clear();
        foreach (var entry in overrides)
        {
            if (!Contains(entry.Key) || !cells.TryGetValue(entry.Key, out var id)) continue;
            var growth = SceneryCatalog.FieldAsset(id)?.Field.Visual?.Growth;
            if (growth == null) continue;
            resolvedFieldAppearance.Add(entry.Key, ResolveFieldAppearance(entry.Key, id, growth, growth.Normalize(entry.Value)));
        }
    }

    // =========================================================
    private (int Tier, float Height) ResolveFieldAppearance(Vector2I cell, string id, FieldGrowthProfile growth, Vector4 appearance)
    {
        float density = appearance.X;
        float edgeScale = 1f;
        if (appearance.Z > 0f)
        {
            int interior = FieldEdgeDistance(cell, id);
            edgeScale -= appearance.Z * (1f - interior * .5f);
            density = Mathf.Lerp(growth.MinimumDensity, density, edgeScale);
        }
        if (appearance.W > 0f)
        {
            float variation = FieldDensityVariation(cell, SceneryFieldDefinition.IdSeed(id));
            density += variation * .35f * (growth.MaximumDensity - growth.MinimumDensity) * appearance.W * edgeScale;
        }
        return (growth.Tier(density), appearance.Y);
    }

    private int FieldEdgeDistance(Vector2I cell, string id)
    {
        bool SameField(Vector2I offset) => Contains(cell + offset) &&
            data.SceneryFieldCells.TryGetValue(cell + offset, out var neighbor) && neighbor == id;

        if (!SameField(Vector2I.Left) || !SameField(Vector2I.Right) ||
            !SameField(Vector2I.Up) || !SameField(Vector2I.Down)) return 0;
        for (int z = -2; z <= 2; z++)
        {
            int x = 2 - Math.Abs(z);
            if (!SameField(new Vector2I(x, z)) || (x != 0 && !SameField(new Vector2I(-x, z))))
                return 1;
        }
        return 2;
    }

    // =========================================================
    // Smooth a separate deterministic noise lattice over four-cell intervals.
    private static float FieldDensityVariation(Vector2I cell, uint seed)
    {
        const float spacing = 4f;
        float x = cell.X / spacing, z = cell.Y / spacing;
        var origin = new Vector2I(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
        float tx = Mathf.SmoothStep(0f, 1f, x - origin.X);
        float tz = Mathf.SmoothStep(0f, 1f, z - origin.Y);
        float Corner(Vector2I offset) => Random(seed ^ ForestCover.CellSeed(origin + offset), 0x62A013BEu);
        return 2f * Mathf.Lerp(Mathf.Lerp(Corner(Vector2I.Zero), Corner(Vector2I.Right), tx),
            Mathf.Lerp(Corner(Vector2I.Down), Corner(Vector2I.One), tx), tz) - 1f;
    }

    // =========================================================
    private void BuildFieldBatches(Node3D root, List<FieldCell> cells, List<Rect2> blockers,
        TerrainHeightField surface, List<PropBatch> output)
    {
        if (cells == null) return;
        var batches = new Dictionary<(SceneryDefinition Asset, int Variant, int DensityTier), List<(Transform3D Pose, Color Tint)>>();
        foreach (var (cell, asset, count, densityTier, plantHeight) in cells)
        {
            var visual = asset.Field.Visual;
            uint seed = ForestCover.CellSeed(cell) ^ SceneryFieldDefinition.IdSeed(asset.Id);
            float radius = Mathf.Clamp(visual.ClearanceRadius, .05f, .95f);
            float jitter = Mathf.Clamp(visual.PositionJitter, 0f, CellSize * .5f - radius);
            for (int i = 0; i < count; i++)
            {
                uint channel = (uint)i * 6;
                var offset = new Vector2(Random(seed, channel), Random(seed, channel + 1)) * 2f - Vector2.One;
                var point = GroundVegetation.Center(cell) + offset * jitter;
                if (IntersectsSolid(point, blockers, radius) ||
                    !GroundVegetation.FitsSurface(surface, point, radius, out float height)) continue;

                float width = Mathf.Lerp(visual.MinScale, visual.MaxScale, Random(seed, channel + 2));
                float vertical = width * Mathf.Lerp(visual.MinHeightScale, visual.MaxHeightScale, Random(seed, channel + 3)) * plantHeight;
                float turn = Random(seed, channel + 4);
                // Square-filling layouts stay within the authored cell clearance
                // when rotated in quarter turns; other field types keep free yaw.
                float yaw = visual.QuarterTurnRotation ? (int)(turn * 4f) * Mathf.Pi * .5f : turn * Mathf.Tau;
                var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(width, vertical, width));
                int variant = (int)(Random(seed, channel + 5) * visual.BatchVariantCount(densityTier));
                var key = (asset, variant, densityTier);
                if (!batches.TryGetValue(key, out var entries)) batches.Add(key, entries = new());
                // Palette variants bake selective pigments into vertex colours. White leaves those colours intact.
                entries.Add((new Transform3D(basis, new Vector3(point.X, height, point.Y)), Colors.White));
            }
        }
        foreach (var batch in batches)
        {
            var (asset, variant, densityTier) = batch.Key;
            var visual = asset.Field.Visual;
            var mesh = visual.Cluster(0, variant, densityTier);
            if (mesh == null) continue;
            var simplified = asset.LodCount > 1 ? visual.Cluster(1, variant, densityTier) : null;
            var prop = new PropBatch(asset, AddPlantBatch(root, mesh, batch.Value), mesh, simplified ?? mesh);
            ApplyPropTier(prop);
            output.Add(prop);
        }
    }
}
