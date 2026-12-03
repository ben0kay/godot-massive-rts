// Builds deterministic undergrowth chunks and masks incompatible ground occupancy.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shape = MassiveRts.UndergrowthMeshes.Shape;

namespace MassiveRts;

public partial class WorldPaint
{
    private const int UndergrowthChunkCells = 16;
    private const float PlantClearance = .45f;
    private sealed record PropBatch(SceneryDefinition Asset, MultiMeshInstance3D View, Mesh FullFieldMesh = null, Mesh SimplifiedFieldMesh = null);
    private sealed record PlantChunk(Node3D Root, List<PropBatch> Props, List<(Vector2I Cell, int Stamp)> Cells,
        List<(Vector2I Cell, SceneryDefinition Asset)> PropCells, List<FieldCell> FieldCells,
        List<Rect2> Blockers, TerrainHeightField Surface);
    private sealed class PlantCells
    {
        internal readonly List<(Vector2I Cell, int Stamp)> Legacy = new();
        internal readonly List<(Vector2I Cell, SceneryDefinition Asset)> Props = new();
        internal List<FieldCell> Fields;
    }
    private static readonly DecorativeLayer[] PropLayers = Enum.GetValues<DecorativeLayer>();
    private SceneryTier groundVegetationTier, shrubTier, fieldTier;
    private bool strategicProps;

    internal int DecorativeBatches => plantChunks.Values.Sum(chunk => chunk.Props.Count);

    private void UpdateGroundVegetationLod(SceneryLodSettings settings, bool strategic)
    {
        if (plantChunks.Count == 0 || (data?.DecorativeCount is not > 0 && !HasFieldPaint)) return;
        var vegetation = settings.Select(SceneryLodSettings.Rocks, groundVegetationTier,
            pixelsPerUnit * settings.GroundVegetationReferenceSize, false);
        var shrubs = settings.Select(SceneryLodSettings.Rocks, shrubTier, pixelsPerUnit * 1.25f, false);
        var fields = HasFieldPaint ? settings.Select(SceneryLodSettings.Rocks, fieldTier,
            pixelsPerUnit * settings.GroundVegetationReferenceSize, false,
            settings.FieldFlatEnterPixels, settings.FieldFlatExitPixels) : fieldTier;
        if (vegetation == groundVegetationTier && shrubs == shrubTier && fields == fieldTier && strategic == strategicProps) return;
        groundVegetationTier = vegetation;
        shrubTier = shrubs;
        fieldTier = fields;
        strategicProps = strategic;
        foreach (var chunk in plantChunks.Values)
            foreach (var batch in chunk.Props) ApplyPropTier(batch);
    }

    private void ApplyPropTier(PropBatch batch)
    {
        bool large = batch.Asset.LodCount > 1;
        var tier = batch.Asset.Field != null ? fieldTier : large ? shrubTier : groundVegetationTier;
        batch.View.Visible = !strategicProps && tier != SceneryTier.Flat;
        if (large && batch.View.Visible)
        {
            int lod = tier == SceneryTier.Full ? 0 : 1;
            var mesh = batch.Asset.Field == null ? batch.Asset.MeshProvider(lod) :
                lod == 0 ? batch.FullFieldMesh : batch.SimplifiedFieldMesh;
            if (mesh != null) batch.View.Multimesh.Mesh = mesh;
        }
    }
    private readonly Dictionary<Vector2I, PlantChunk> plantChunks = new();
    private Rect2[] runtimePlantBlockers = Array.Empty<Rect2>();

    private static readonly Shape[][] PlantMix =
    {
        new[] { Shape.Grass, Shape.Grass, Shape.Fern, Shape.Scrub, Shape.Stone, Shape.Twig },
        new[] { Shape.Stone, Shape.Stone, Shape.Grass, Shape.Scrub, Shape.Twig },
        new[] { Shape.Reeds, Shape.Cattail, Shape.Reeds, Shape.Grass, Shape.Fern, Shape.Scrub }
    };

    internal static bool ValidUndergrowth(Godot.Collections.Dictionary<Vector2I, int> cells)
    {
        if (cells.Count > MaxPaintedCells) return false;
        foreach (int stamp in cells.Values)
            if ((stamp & 255) >= PlantMix.Length || ((stamp >> 8) & 255) is < 1 or > 100 ||
                (stamp >> 16) is < 35 or > 160) return false;
        return true;
    }

    internal void SetUndergrowthBlockers(ObstacleField field)
    {
        if (data == null || (data.UndergrowthCells.Count == 0 && !HasFieldPaint &&
            !PropLayers.Any(layer => data.DecorativeCells(layer).Count > 0 && SceneryLodSettings.Current.DecorationEnabled(layer)))) return;
        runtimePlantBlockers = new Rect2[field?.RectangleCount ?? 0];
        for (int i = 0; i < runtimePlantBlockers.Length; i++)
        {
            var obstacle = field.Rectangles[i];
            runtimePlantBlockers[i] = new Rect2(obstacle.Min, obstacle.Max - obstacle.Min);
        }
        RebuildUndergrowth();
    }

    internal void RebuildUndergrowth()
    {
        if (!IsInsideTree()) return;
        var coverage = data?.UndergrowthCells;
        var settings = SceneryLodSettings.Current;
        bool legacy = coverage?.Count > 0 && ValidUndergrowth(coverage);
        bool hasProps = data != null && PropLayers.Any(layer => data.DecorativeCells(layer).Count > 0 && settings.DecorationEnabled(layer));
        if (!legacy && !hasProps && !HasFieldPaint)
        {
            foreach (var chunk in plantChunks.Values) Discard(chunk);
            plantChunks.Clear();
            return;
        }

        var (blocked, solids) = PlantBlockers();
        var groups = new Dictionary<Vector2I, PlantCells>();

        PlantCells Group(Vector2I cell)
        {
            Vector2I key = new(Mathf.FloorToInt(cell.X / (float)UndergrowthChunkCells),
                Mathf.FloorToInt(cell.Y / (float)UndergrowthChunkCells));
            if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new PlantCells());
            return group;
        }

        if (legacy)
            foreach (var item in coverage)
                if (Contains(item.Key) && !blocked.Contains(item.Key)) Group(item.Key).Legacy.Add((item.Key, item.Value));
        var field = Surface;
        if (hasProps)
            foreach (var layer in PropLayers)
            {
                if (!settings.DecorationEnabled(layer)) continue;
                int accepted = 0;
                int cap = settings.DecorationBudget(layer);
                foreach (var item in data.DecorativeCells(layer).OrderBy(item => item.Key.Y).ThenBy(item => item.Key.X))
                {
                    if (accepted >= cap) break;
                    if (!Contains(item.Key) || blocked.Contains(item.Key)) continue;
                    var asset = SceneryCatalog.DecorativeProp(item.Value);
                    if (asset?.Decoration.Layer != layer) continue;
                    Group(item.Key).Props.Add((item.Key, asset));
                    accepted++;
                }
            }

        if (HasFieldPaint)
            CollectFieldCells(blocked, settings.FieldBudget, (cell, item) =>
                (Group(cell).Fields ??= new()).Add(item));

        var obsolete = new List<Vector2I>();
        foreach (var item in plantChunks)
            if (!groups.ContainsKey(item.Key)) obsolete.Add(item.Key);
        foreach (var key in obsolete) { Discard(plantChunks[key]); plantChunks.Remove(key); }

        foreach (var item in groups)
        {
            const float span = CellSize * UndergrowthChunkCells;
            var region = new Rect2((Vector2)item.Key * span, Vector2.One * span).Grow(item.Value.Props.Count == 0 && item.Value.Fields == null ? PlantClearance : GroundVegetation.MaxFootprint);
            var local = solids.FindAll(solid => solid.Intersects(region));
            Vector2I first = item.Key * UndergrowthChunkCells - Vector2I.One;
            for (int z = first.Y; z < first.Y + UndergrowthChunkCells + 2; z++)
            for (int x = first.X; x < first.X + UndergrowthChunkCells + 2; x++)
                if (blocked.Contains(new Vector2I(x, z)))
                    local.Add(new Rect2(x * CellSize, z * CellSize, CellSize, CellSize));
            if (plantChunks.TryGetValue(item.Key, out var old))
            {
                if (old.Surface == field && Same(old.Cells, item.Value.Legacy) &&
                    Same(old.PropCells, item.Value.Props) && Same(old.FieldCells, item.Value.Fields) && Same(old.Blockers, local)) continue;
                Discard(old);
            }
            var root = BuildPlants(item.Value.Legacy, local, field);
            var propBatches = BuildGroundProps(root, item.Value.Props, local, field);
            BuildFieldBatches(root, item.Value.Fields, local, field, propBatches);
            AddChild(root, false, InternalMode.Back);
            root.GlobalTransform = Transform3D.Identity;
            plantChunks[item.Key] = new PlantChunk(root, propBatches, item.Value.Legacy, item.Value.Props, item.Value.Fields, local, field);
        }
    }

    private (HashSet<Vector2I> Blocked, List<Rect2> Solids) PlantBlockers()
    {
        var blocked = new HashSet<Vector2I>(data.RockCells);
        blocked.UnionWith(data.WaterCells);
        blocked.UnionWith(data.RoadCells);
        blocked.UnionWith(data.IndustrialWallCells);
        blocked.UnionWith(data.BlueWallCells);
        blocked.UnionWith(data.RedWallCells);
        blocked.UnionWith(data.BlueBarricadeCells);
        blocked.UnionWith(data.RedBarricadeCells);
        foreach (var item in data.RubbleCells)
            if (item.Value == (int)RubbleKind.Ruin) blocked.Add(item.Key);
        var solids = new List<Rect2>(runtimePlantBlockers);
        foreach (var bridge in FittingBridges())
            solids.Add(new Rect2((Vector2)bridge.Position * CellSize, (Vector2)bridge.Size * CellSize));
        CollectAuthoredPlantBlockers(solids);

        return (blocked, solids);
    }

    internal bool CanPlaceGroundProp(Vector2I cell, DecorativeAppearance asset)
    {
        if (!Contains(cell)) return false;
        var (blocked, solids) = PlantBlockers();
        if (blocked.Contains(cell)) return false;
        if (asset.HalfLength > 0f)
        {
            var bounds = GroundVegetation.Footprint(cell, asset);
            if (GroundVegetation.OverlapsLongProp(cell, bounds, data.DecorativeCells(asset.Layer))) return false;
            var first = GroundVegetation.FootprintCell(bounds.Position);
            var last = GroundVegetation.FootprintCell(bounds.End);
            for (int z = first.Y; z <= last.Y; z++)
            for (int x = first.X; x <= last.X; x++)
            {
                var covered = new Vector2I(x, z);
                if (!Contains(covered) || blocked.Contains(covered)) return false;
            }
        }
        return FitsGroundProp(cell, asset, solids, Surface, out _);
    }

    private bool FitsGroundProp(Vector2I cell, DecorativeAppearance asset, List<Rect2> blockers,
        TerrainHeightField field, out float height)
    {
        var center = GroundVegetation.Center(cell);
        height = 0f;
        if (asset.HalfLength > 0f)
        {
            var bounds = GroundVegetation.Footprint(cell, asset);
            if (!Contains(GroundVegetation.FootprintCell(bounds.Position)) ||
                !Contains(GroundVegetation.FootprintCell(bounds.End))) return false;
            foreach (var blocker in blockers)
                if (blocker.Intersects(bounds, includeBorders: true)) return false;
            return GroundVegetation.FitsLongSurface(field, center, bounds, out height);
        }
        foreach (var blocker in blockers)
            if (blocker.Grow(asset.Radius).HasPoint(center)) return false;
        return GroundVegetation.FitsSurface(field, center, asset.Radius, out height);
    }

    private List<PropBatch> BuildGroundProps(Node3D root, List<(Vector2I Cell, SceneryDefinition Asset)> cells,
        List<Rect2> blockers, TerrainHeightField field)
    {
        var output = new List<PropBatch>();
        if (cells.Count == 0) return output;
        var batches = new Dictionary<SceneryDefinition, List<(Transform3D Pose, Color Tint)>>();
        foreach (var (cell, asset) in cells)
        {
            if (!FitsGroundProp(cell, asset.Decoration, blockers, field, out float height)) continue;
            if (!batches.TryGetValue(asset, out var entries)) batches.Add(asset, entries = new());
            entries.Add(GroundVegetation.Appearance(cell, height, asset.Decoration));
        }
        foreach (var batch in batches)
        {
            var view = AddPlantBatch(root, batch.Key.MeshProvider(0), batch.Value);
            var prop = new PropBatch(batch.Key, view);
            ApplyPropTier(prop);
            output.Add(prop);
        }
        return output;
    }

    private static bool Same<T>(List<T> left, List<T> right)
    {
        if (left == right) return true;
        if (left == null || right == null || left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
            if (!EqualityComparer<T>.Default.Equals(left[i], right[i])) return false;
        return true;
    }

    private static void Discard(PlantChunk chunk)
    {
        chunk.Root.Hide();
        chunk.Root.QueueFree();
    }

    private void CollectAuthoredPlantBlockers(List<Rect2> solids)
    {
        if (GetParent() is not CommandSandbox map) return;
        void Add(ObstacleRectangle area) => solids.Add(new Rect2(area.Min, area.Max - area.Min));
        if (map.GetNodeOrNull<Node3D>("StartingDefenses") is Node3D defenses)
            foreach (Node node in defenses.GetChildren())
                if (node is CommandLaserPlacement tower && !tower.EffectiveDefinition.ProximityMine) Add(tower.Footprint(tower.GlobalPosition));
        foreach (var ruin in BuildingRuin.AuthoredOn(map)) solids.Add(ruin.BoundsAt(ruin.GlobalPosition));
        if (map.GetNodeOrNull<Node3D>("Citadel") is Node3D citadel && map.AutoBattlerRules == null)
            BlockMarker(citadel, 5f);
        if (map.GetNodeOrNull<Node3D>("HostileFabricator") is Node3D hostile) BlockMarker(hostile, 3f);
        if (map.GetNodeOrNull<Node3D>("StartingFabricators") is Node3D factories)
            foreach (Node node in factories.GetChildren())
                if (node is Node3D factory) BlockMarker(factory, 3f);
        if (map.GetNodeOrNull<Node3D>("Resources") is Node3D resources)
            foreach (Node node in resources.GetChildren())
                if (node is CarbonDeposit deposit) Add(deposit.Area);
        if (map.GetNodeOrNull<Node3D>("Obstacles") is Node3D obstacles)
            foreach (Node node in obstacles.GetChildren())
                if (node is MeshInstance3D mesh && mesh.Mesh != null)
                {
                    var bounds = mesh.GlobalTransform * mesh.GetAabb();
                    solids.Add(new Rect2(ObstacleField.Xz(bounds.Position), ObstacleField.Xz(bounds.Size)));
                }

        void BlockMarker(Node3D marker, float half) => solids.Add(new Rect2(
            ObstacleField.Xz(marker.GlobalPosition) - Vector2.One * half, Vector2.One * (2f * half)));
    }

    private static Node3D BuildPlants(List<(Vector2I Cell, int Stamp)> cells, List<Rect2> blockers, TerrainHeightField terrain)
    {
        var root = new Node3D { Name = "UndergrowthChunk", TopLevel = true };
        var batches = new List<(Transform3D Pose, Color Tint)>[UndergrowthMeshes.ShapeCount];
        foreach (var (cell, stamp) in cells)
        {
            int preset = stamp & 255;
            float density = ((stamp >> 8) & 255) * .01f;
            float scale = (stamp >> 16) * .01f;
            uint seed = unchecked((uint)cell.X * 2654435761u ^ (uint)cell.Y * 2246822519u);
            var mix = PlantMix[preset];
            int count = 1 + (int)(Random(seed, 0) * 4f);
            Vector2 cluster = new(Random(seed, 1), Random(seed, 2));
            for (int i = 0; i < count; i++)
            {
                uint index = (uint)i * 8 + 3;
                if (Random(seed, index) >= density) continue;
                var jitter = new Vector2(Random(seed, index + 1), Random(seed, index + 2)) - Vector2.One * .5f;
                Vector2 point = ((Vector2)cell + (cluster + jitter * .62f).Clamp(Vector2.One * .09f, Vector2.One * .91f)) * CellSize;
                if (IntersectsSolid(point, blockers)) continue;
                float width = scale * (.72f + Random(seed, index + 4) * .53f);
                float height = scale * (.75f + Random(seed, index + 5) * .46f);
                var ground = terrain?.SampleGroundCover(point) ?? (0f, -1);
                if (terrain != null && !OnSameSurface(terrain, point, ground, width * .43f)) continue;
                var basis = new Basis(Vector3.Up, Random(seed, index + 6) * Mathf.Tau)
                    .Scaled(new Vector3(width, height, width));
                Shape shape = mix[(int)(Random(seed, index + 3) * mix.Length)];
                var pose = new Transform3D(basis, new Vector3(point.X, ground.Item1 - .009f, point.Y));
                Color tint = Tint(preset, shape).Lightened(Random(seed, index + 7) * .13f - .05f);
                (batches[(int)shape] ??= new()).Add((pose, tint));
            }
        }
        for (int i = 0; i < batches.Length; i++)
        {
            var entries = batches[i];
            if (entries == null) continue;
            AddPlantBatch(root, UndergrowthMeshes.Get((Shape)i), entries);
        }
        return root;
    }

    private static MultiMeshInstance3D AddPlantBatch(Node3D root, Mesh mesh, List<(Transform3D Pose, Color Tint)> entries)
    {
        var multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, Mesh = mesh, InstanceCount = entries.Count };
        for (int slot = 0; slot < entries.Count; slot++)
        {
            multimesh.SetInstanceTransform(slot, entries[slot].Pose);
            multimesh.SetInstanceColor(slot, entries[slot].Tint);
        }
        var view = new MultiMeshInstance3D { Multimesh = multimesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(view);
        return view;
    }

    private static bool IntersectsSolid(Vector2 point, List<Rect2> blockers, float clearance = PlantClearance)
    {
        foreach (var area in blockers)
            if (area.Grow(clearance).HasPoint(point)) return true;
        return false;
    }

    private static bool OnSameSurface(TerrainHeightField field, Vector2 point, (float Height, int Plateau) ground, float radius)
    {
        for (int z = -1; z <= 1; z += 2)
        for (int x = -1; x <= 1; x += 2)
        {
            var sample = field.SampleGroundCover(point + new Vector2(x, z) * radius);
            if (sample.Plateau != ground.Plateau || Mathf.Abs(sample.Height - ground.Height) > .22f) return false;
        }
        return true;
    }

    private static Color Tint(int preset, Shape shape) => shape switch
    {
        Shape.Stone => preset == 0 ? new("#636a54") : new("#77736a"),
        Shape.Twig => new("#645145"),
        Shape.Cattail => new("#656044"),
        _ => preset == 1 ? new("#81744c") : preset == 2 ? new("#4b6248") : new("#536444")
    };

    private static float Random(uint seed, uint channel) => GroundVegetation.Sample(seed, channel);
}
