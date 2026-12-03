// Resolves persisted field cells into bounded clusters in the shared undergrowth chunks.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace MassiveRts;

public partial class WorldPaint
{
    private readonly record struct FieldCell(Vector2I Cell, SceneryDefinition Asset, int ClusterCount);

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
            add(stamp.Key, new FieldCell(stamp.Key, asset, count));
        }
    }

    // =========================================================
    private void BuildFieldBatches(Node3D root, List<FieldCell> cells, List<Rect2> blockers,
        TerrainHeightField surface, List<PropBatch> output)
    {
        if (cells == null) return;
        var batches = new Dictionary<(SceneryDefinition Asset, int Variant), List<(Transform3D Pose, Color Tint)>>();
        foreach (var (cell, asset, count) in cells)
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
                float vertical = width * Mathf.Lerp(visual.MinHeightScale, visual.MaxHeightScale, Random(seed, channel + 3));
                float turn = Random(seed, channel + 4);
                // Square-filling layouts stay within the authored cell clearance
                // when rotated in quarter turns; other field types keep free yaw.
                float yaw = visual.QuarterTurnRotation ? (int)(turn * 4f) * Mathf.Pi * .5f : turn * Mathf.Tau;
                var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(width, vertical, width));
                int variant = (int)(Random(seed, channel + 5) * visual.VariantCount);
                var key = (asset, variant);
                if (!batches.TryGetValue(key, out var entries)) batches.Add(key, entries = new());
                // Palette variants bake selective pigments into vertex colours. White leaves those colours intact.
                entries.Add((new Transform3D(basis, new Vector3(point.X, height, point.Y)), Colors.White));
            }
        }
        foreach (var batch in batches)
        {
            var (asset, variant) = batch.Key;
            var mesh = asset.Field.Visual.ClusterProvider(0, variant);
            if (mesh == null) continue;
            var prop = new PropBatch(asset, AddPlantBatch(root, mesh, batch.Value), variant);
            ApplyPropTier(prop);
            output.Add(prop);
        }
    }
}
