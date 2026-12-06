// Compiles passable forest cells into batched trees and an organic forest floor.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class ForestCover
{
    private const float CrownRadius = 0.56f;
    private WorldPaintData appearance;
    private float deadFraction, snowFraction;
    private SeasonalFoliage seasonalFoliage;
    private bool winter;
    // Maximum canopy spill beyond a painted cell with the current width and jitter bounds.
    private const float PineCanopyEdgeMargin = 0.20f;
    private float canopyEdgeMargin;
    private readonly record struct Tree(int Index, Vector2 Center, float RadiusSquared, Color CrownTint, float Ground, Vector2I Cell, int Variant);
    private readonly Dictionary<Vector2I, (int Start, int Count)> trees = new();
    // Separate lookup: never participates in forest membership or canopy fading/sway.
    private readonly Dictionary<Vector2I, (int Start, int Count)> scattered = new();
    private Rect2I scatteredBounds;
    internal const float ScatteredTrunkRadius = .25f;
    internal bool HasScattered => scattered.Count != 0;
    private readonly List<Tree> treeInstances = new();
    private HashSet<Vector2I> dense = new();
    private readonly Dictionary<Vector2I, Vector2I> exits = new();
    private static readonly Vector2I[] Neighbors = { Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down };
    private HashSet<Vector2I> activeCells;
    // Visual ground cover only; ordinary maps share activeCells.
    private HashSet<Vector2I> floorCells;
    private HashSet<Vector2I> exitBlockers;
    private TerrainHeightField forestSurface;
    private int forestGridEdge;
    private const int FloorChunkSize = 16;
    private Dictionary<Vector2I, (HashSet<Vector2I> Cells, MeshInstance3D View)> floorChunks;
    private HashSet<Vector2I> dirtyFloorChunks;
    internal bool HasRegular => (activeCells?.Count ?? 0) > dense.Count;
    internal bool HasDense => dense.Count != 0;

    internal bool IsDense(Vector3 point) => HasDense && dense.Contains(Cell(point));
    internal bool TryDenseExit(Vector3 point, out Vector3 destination)
    {
        destination = default;
        if (!HasDense || !exits.TryGetValue(Cell(point), out var exit)) return false;
        Vector2 center = ((Vector2)exit + Vector2.One * .5f) * WorldPaint.CellSize;
        destination = new Vector3(center.X, point.Y, center.Y);
        return true;
    }

    private void BuildExits(int gridEdge, HashSet<Vector2I> blocked)
    {
        exits.Clear();
        if (!HasDense) return;
        var queue = new Queue<Vector2I>();
        foreach (var cell in dense)
        foreach (var direction in Neighbors)
        {
            Vector2I neighbor = cell + direction;
            if (neighbor.X < -gridEdge || neighbor.X >= gridEdge || neighbor.Y < -gridEdge || neighbor.Y >= gridEdge ||
                blocked.Contains(neighbor) || dense.Contains(neighbor) || !exits.TryAdd(cell, neighbor)) continue;
            queue.Enqueue(cell);
            break;
        }
        while (queue.TryDequeue(out var cell))
        foreach (var direction in Neighbors)
        {
            Vector2I neighbor = cell + direction;
            if (dense.Contains(neighbor) && exits.TryAdd(neighbor, exits[cell])) queue.Enqueue(neighbor);
        }
    }
    private Rect2I visibilityBounds;
    private HashSet<int> faded = new(), nearby = new();
    private sealed class TreeBatch
    {
        internal MultiMeshInstance3D Trunks, Crowns, Shadows;
        internal int Variant;
        internal int Count;
        internal int NextSlot;
        internal Aabb Bounds;
    }

    private readonly record struct TreeSlot(TreeBatch Batch, int Index);
    private readonly Mesh shadowMesh;
    private static Mesh trunkMesh;
    private static readonly bool[,] TrunkResolved = new bool[SceneryCatalog.TreeVariantCount, 4];
    private static readonly Mesh[,] TrunkMeshes = new Mesh[SceneryCatalog.TreeVariantCount, 4];
    private static readonly Mesh[,] VariantMeshes = new Mesh[SceneryCatalog.TreeVariantCount, 4];
    private static readonly ShaderMaterial[] VariantMaterials = new ShaderMaterial[SceneryCatalog.LegacyTreeCount];
    private bool overhead;
    internal SceneryTier Tier { get; private set; }
    internal int ActiveTreeBatches => Tier == SceneryTier.Full ? batches.Count * 3
        : batches.Count + lowerTierTrunkBatches;
    private int lowerTierTrunkBatches;

    // =========================================================
    // Share the existing instance buffers, animation state and winter material at all tiers.
    internal void SetTier(SceneryTier tier, bool strategic = false)
    {
        if (Tier == tier && overhead == strategic) return;
        overhead = strategic;
        Tier = tier;
        lowerTierTrunkBatches = 0;
        foreach (var batch in batches.Values) ApplyTier(batch);
    }

    private void ApplyTier(TreeBatch batch)
    {
        bool full = Tier == SceneryTier.Full;
        batch.Shadows.Visible = full;
        int lod = full ? 0 : Tier == SceneryTier.Simplified ? 1 : overhead ? 3 : 2;
        batch.Crowns.Multimesh.Mesh = VariantMesh(batch.Variant, lod);
        var trunk = VariantTrunk(batch.Variant, lod);
        batch.Trunks.Multimesh.Mesh = trunk ?? VariantTrunk(batch.Variant, 0);
        batch.Trunks.Visible = trunk != null;
        if (!full && trunk != null) lowerTierTrunkBatches++;
    }

    private static Mesh OverheadPine(Material material)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        for (int edge = 0; edge < 6; edge++)
        {
            surface.SetNormal(Vector3.Up);
            surface.SetColor(Colors.White);
            surface.SetUV(new Vector2(1f, .5f));
            surface.AddVertex(Vector3.Up * .1f);
            Rim(edge);
            Rim(edge + 1);
        }
        return surface.Commit();

        void Rim(int edge)
        {
            float angle = edge * Mathf.Tau / 6f;
            surface.SetUV(new Vector2(0f, edge / 6f));
            surface.AddVertex(new Vector3(Mathf.Cos(angle), .1f, Mathf.Sin(angle)) * CrownRadius);
        }
    }

    private static Mesh FlatPine(Material material)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        // Crossed pine silhouettes retain their ground-relative pose during orbit and tree falls.
        foreach (var axis in new[] { Vector3.Right, Vector3.Back })
        {
            var a = -axis * CrownRadius - Vector3.Up * 0.48f;
            var b = axis * CrownRadius - Vector3.Up * 0.48f;
            var tip = Vector3.Up * 0.81f;
            Face(a, b);
            Face(b, a);
            void Face(Vector3 left, Vector3 right)
            {
                surface.SetNormal(Vector3.Up);
                surface.SetColor(Colors.White);
                surface.SetUV(new Vector2(0f, 0f)); surface.AddVertex(left);
                surface.SetUV(new Vector2(0f, 1f)); surface.AddVertex(right);
                surface.SetUV(new Vector2(1f, 0.5f)); surface.AddVertex(tip);
            }
        }
        return surface.Commit();
    }
    private readonly ShaderMaterial floorMaterial;
    private Dictionary<Vector3I, TreeBatch> batches = new();
    private readonly List<TreeSlot> slots = new();
    private ForestBatchStrategy strategy;
    private int chunkSize, liveTrees;
    private double rebuildMilliseconds;

    internal string RenderStats =>
        $"Forest rendering · {ForestBatchSettings.Label(strategy)} · " +
        (chunkSize == 0 ? "map-wide" : $"{chunkSize}×{chunkSize}") +
        $" · {batches.Count:N0} groups · {batches.Count * 3:N0} allocated tree batches\n" +
        $"Trees · {treeInstances.Count:N0} generated · {liveTrees:N0} live · " +
        $"{(activeCells?.Count ?? 0) - dense.Count:N0} regular cells · {dense.Count:N0} dense cells · {rebuildMilliseconds:F2} ms rebuild\n";
    private readonly MeshInstance3D groundCover;
    private float timeUntilRefresh;
    private static readonly Color LeafGreen = new("#9cb85e"), LeafGold = new("#d2bd69");
    private const int LeafCapacity = 96, SwayCapacity = 64;
    private readonly Node3D parent;
    private MultiMesh leaves;
    private uint leafSeed;
    private readonly List<(Vector3 Start, Vector3 Drift, float Age)> fallingLeaves = new(LeafCapacity);
    private readonly List<(int Tree, Vector2 Direction, float Strength)> swaying = new(SwayCapacity);
    private readonly HashSet<int> movingTrees = new();
    private Vector3[] previousHeavyPositions;
    private UnitState sampledUnits;
    private static Color Tint(float opacity) => new(1f, 1f, 1f, opacity);

    internal ForestCover(Node3D parent)
    {
        this.parent = parent;
        floorMaterial = (ShaderMaterial)GD.Load<ShaderMaterial>("res://WORLD/WORLD_PAINT/ForestFloor.tres").Duplicate();
        shadowMesh = GroundShadowMeshes.Pine();

        groundCover = new MeshInstance3D
        {
            Name = "ForestFloor",
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = floorMaterial
        };
        parent.AddChild(groundCover);
    }

    internal static ShaderMaterial TreeMaterial(Color tint, bool foliage = false, bool oak = false, bool wood = false,
        SurfaceFinish finish = SurfaceFinish.Legacy)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://WORLD/WORLD_PAINT/ForestTree.gdshader") };
        material.SetShaderParameter("tree_color", tint);
        material.SetShaderParameter("foliage", foliage);
        material.SetShaderParameter("oak", oak);
        material.SetShaderParameter("wood", wood);
        SurfaceFinishBinding.ApplyNaturalSurface(material, finish);
        return material;
    }

    internal static Mesh TrunkMesh => trunkMesh ??= new CylinderMesh
    {
        TopRadius = .12f, BottomRadius = .18f, Height = 1f, RadialSegments = 6, Rings = 0,
        Material = TreeMaterial(new Color("#523322"))
    };

    // One material per forest; also updates chunked floors through their shared reference.
    internal void SetClimate(bool snowy, float snowCoverage)
    {
        winter = snowy;
        floorMaterial.SetShaderParameter("snowy", snowy);
        floorMaterial.SetShaderParameter("snow_coverage", Mathf.Clamp(snowCoverage, 0f, 1f));
    }

    // Rebuild only when authored forest data changes or a fresh battlefield loads.
    internal void Rebuild(HashSet<Vector2I> cells, HashSet<Vector2I> denseCells, TerrainHeightField surface, int gridEdge, HashSet<Vector2I> blocked, WorldPaintData data)
    {
        appearance = data;
        deadFraction = Mathf.Clamp(data?.DeadTreeFraction ?? 0f, 0f, 1f);
        float snowTrees = data?.SnowTreeFraction ?? -1f;
        snowFraction = snowTrees < 0f ? (winter ? 1f : 0f) : Mathf.Clamp(snowTrees, 0f, 1f);
        seasonalFoliage = new(data?.OakAutumnCoverage ?? .5f, data?.OakAutumnProgression ?? .5f, data?.OakColourVariation ?? .65f);
        float maxLean = ForestBatchSettings.TreeLeanDegrees;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        ResetMotion();
        ReleaseBatches(batches);
        slots.Clear();
        if (floorChunks != null)
        {
            foreach (var chunk in floorChunks.Values)
            {
                parent.RemoveChild(chunk.View);
                chunk.View.QueueFree();
            }
            floorChunks = null;
            dirtyFloorChunks = null;
        }
        activeCells = cells;
        floorCells = cells;
        // Resolve authored family rather than seeded dead/snow appearance.
        foreach (var cell in cells)
        {
            var (family, _) = data?.ForestFamilyAt(cell) ?? (null, false);
            int variant = SceneryCatalog.Variant(family);
            if (variant < 0 || SceneryCatalog.Appearance(variant).PaintForestFloor) continue;
            if (object.ReferenceEquals(floorCells, cells)) floorCells = new HashSet<Vector2I>(cells);
            floorCells.Remove(cell);
        }
        exitBlockers = blocked;
        forestSurface = surface;
        forestGridEdge = gridEdge;
        dense = denseCells;
        BuildExits(gridEdge, blocked);
        trees.Clear();
        scattered.Clear();
        scatteredBounds = default;
        treeInstances.Clear();
        faded.Clear();
        nearby.Clear();
        timeUntilRefresh = 0f;
        var placements = new List<(Vector2I Cell, Vector2 Center, uint Seed, int Variant)>();
        Vector2I min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
        float customSpill = 0f;
        foreach (var cell in cells)
        {
            min = new Vector2I(System.Math.Min(min.X, cell.X), System.Math.Min(min.Y, cell.Y));
            max = new Vector2I(System.Math.Max(max.X, cell.X), System.Math.Max(max.Y, cell.Y));
            bool clustered = dense.Contains(cell);
            int startIndex = placements.Count;
            int limit = ForestTreePlacement.LegacyCount(clustered);
            if (data != null && data.TryGeneratedTrees(cell, out var generated))
            {
                for (int i = 0; i < generated.Length && i < limit; i++)
                {
                    var pose = generated[i];
                    Vector2 local = new(pose.X, pose.Y);
                    if (!local.IsFinite() || local.X < 0f || local.Y < 0f ||
                        local.X >= WorldPaint.CellSize || local.Y >= WorldPaint.CellSize ||
                        !float.IsFinite(pose.Z) || pose.Z < 0f || pose.Z > 0xffffff) continue;
                    uint seed = (uint)pose.Z;
                    int variant = Variant(cell, seed);
                    placements.Add((cell, (Vector2)cell * WorldPaint.CellSize + local, seed, variant));
                    float half = WorldPaint.CellSize * .5f;
                    float edge = half - Mathf.Max(Mathf.Abs(local.X - half), Mathf.Abs(local.Y - half));
                    var visual = SceneryCatalog.Appearance(variant);
                    customSpill = Mathf.Max(customSpill, visual.CrownRadius * visual.MaximumWidth - edge);
                }
            }
            else
            {
                for (int i = 0; i < limit; i++)
                {
                    uint seed = ForestTreePlacement.LegacySeed(cell, i);
                    placements.Add((cell, ForestTreePlacement.LegacyCenter(cell, clustered, i, seed), seed, Variant(cell, seed)));
                }
            }
            int count = placements.Count - startIndex;
            if (count > 0) trees.Add(cell, (startIndex, count));
        }

        visibilityBounds = cells.Count == 0 ? default : new Rect2I(min - Vector2I.One, max - min + Vector2I.One * 3);
        int scatterLimit = ForestBatchSettings.ScatteredTreeLimit;
        if (scatterLimit > 0 && data != null && data.ScatteredTreeCells.Count != 0)
        {
            var solids = new HashSet<Vector2I>(data.RockCells);
            solids.UnionWith(data.WaterCells);
            solids.UnionWith(data.IndustrialWallCells);
            solids.UnionWith(data.BlueWallCells);
            solids.UnionWith(data.RedWallCells);
            solids.UnionWith(data.RoadCells);
            Vector2I scatterMin = new(int.MaxValue, int.MaxValue), scatterMax = new(int.MinValue, int.MinValue);
            foreach (var stamp in data.ScatteredTreeCells)
            {
                if (scattered.Count >= scatterLimit) break;
                var cell = stamp.Key;
                if (cell.X < -gridEdge || cell.X >= gridEdge || cell.Y < -gridEdge || cell.Y >= gridEdge ||
                    cells.Contains(cell) || solids.Contains(cell) || SceneryCatalog.Variant(stamp.Value) < 0) continue;
                var center = GroundVegetation.Center(cell);
                if (!GroundVegetation.FitsSurface(surface, center, .30f, out _)) continue;
                uint seed = CellSeed(cell) ^ 0x639da57bu;
                int variant = ResolveVariant(stamp.Value, false, seed, deadFraction, snowFraction);
                scattered.Add(cell, (placements.Count, 1));
                placements.Add((cell, center, seed, variant));
                scatterMin = new Vector2I(System.Math.Min(scatterMin.X, cell.X), System.Math.Min(scatterMin.Y, cell.Y));
                scatterMax = new Vector2I(System.Math.Max(scatterMax.X, cell.X), System.Math.Max(scatterMax.Y, cell.Y));
            }
            if (HasScattered) scatteredBounds = new Rect2I(scatterMin, scatterMax - scatterMin + Vector2I.One);
        }
        liveTrees = placements.Count;
        strategy = ForestBatchSettings.Current;
        chunkSize = ForestBatchSettings.ChunkSize(strategy, liveTrees);
        foreach (var tree in placements) CountBatch(Key(tree.Cell, tree.Variant), 1);
        CollapseSingleBatch();
        canopyEdgeMargin = PineCanopyEdgeMargin;
        foreach (var key in batches.Keys)
        {
            var visual = SceneryCatalog.Appearance(key.Z);
            float cellHalf = WorldPaint.CellSize * .5f;
            float spill = visual.CrownRadius * visual.MaximumWidth - cellHalf + WorldPaint.CellSize * .15f;
            canopyEdgeMargin = Mathf.Clamp(Mathf.Max(canopyEdgeMargin, spill), PineCanopyEdgeMargin, cellHalf);
        }
        canopyEdgeMargin = Mathf.Clamp(Mathf.Max(canopyEdgeMargin, customSpill), 0f, WorldPaint.CellSize);
        CreateBatches();
        // Floor chunking stays tied to coverage, including visually empty forest cells.
        int legacyPopulation = cells.Count + dense.Count * (ForestTreePlacement.LegacyCount(true) - 1);
        if (ForestBatchSettings.ChunkSize(ForestBatchStrategy.Automatic, legacyPopulation) > 0)
            PrepareCrushableFloor();
        else
            groundCover.Mesh = ForestFloor.Build(floorCells, surface, organicForest: true);

        float Ground(Vector2 point) => surface?.At(point.X, point.Y) ?? 0f;
        Vector3 OnGround(Vector2 point) => new(point.X, Ground(point) + 0.06f, point.Y);
        foreach (var tree in placements)
            treeInstances.Add(AddTree(tree.Cell, tree.Center, tree.Seed, tree.Variant));
        FinishRebuild(start);

        Tree AddTree(Vector2I cell, Vector2 center, uint seed, int variant)
        {
            uint shape = TreeAppearance.ShapeSeed(TreeAppearance.JitterSeed(seed));
            float yaw = (shape & 255u) / 255f * Mathf.Tau;
            var definition = SceneryCatalog.Tree(variant);
            var dimensions = SceneryCatalog.Appearance(variant).Sample(seed, shape, dense.Contains(cell));
            var crownBasis = new Basis(Vector3.Up, yaw) * Basis.Identity.Scaled(dimensions.CrownScale);
            Color crownTint = definition.Palette.Sample(seed, shape, seasonalFoliage);
            float radius = dimensions.Radius;
            float ground = Ground(center);
            var slot = AllocateSlot(Key(cell, variant), center, ground);
            slots.Add(slot);
            int local = slot.Index;
            var trunks = slot.Batch.Trunks.Multimesh;
            var crowns = slot.Batch.Crowns.Multimesh;
            var shadows = slot.Batch.Shadows.Multimesh;
            // Seeded cosmetic lean around the shared ground pivot, never the navigation footprint.
            uint leanSeed = unchecked(shape * 0x7FEB352Du + 0x846CA68Bu);
            leanSeed ^= leanSeed >> 16;
            float leanHeading = (leanSeed & 0xffffu) / 65535f * Mathf.Tau;
            float leanAngle = Mathf.DegToRad(maxLean * (leanSeed >> 16) / 65535f);
            var lean = new Basis(new Vector3(Mathf.Cos(leanHeading), 0f, Mathf.Sin(leanHeading)), leanAngle);
            var pivot = new Vector3(center.X, ground, center.Y);
            trunks.SetInstanceTransform(local, Rotate(new Transform3D(Basis.Identity.Scaled(dimensions.TrunkScale),
                pivot + Vector3.Up * dimensions.TrunkY), pivot, lean));
            crowns.SetInstanceTransform(local, Rotate(new Transform3D(crownBasis,
                pivot + Vector3.Up * dimensions.CrownY), pivot, lean));
            Vector2 cast = GroundShadowMeshes.SceneryOffset(dimensions.ShadowHeight);
            Vector2 along = cast.Normalized();
            var shadowBasis = new Basis(new Vector3(along.X, 0f, along.Y) * (cast.Length() + radius * 0.55f),
                Vector3.Up, new Vector3(-along.Y, 0f, along.X) * radius);
            shadows.SetInstanceTransform(local, new Transform3D(shadowBasis,
                OnGround(center) - Vector3.Up * 0.025f));
            shadows.SetInstanceColor(local, Colors.White);
            trunks.SetInstanceColor(local, Colors.White);
            crowns.SetInstanceColor(local, crownTint);
            crowns.SetInstanceCustomData(local, new Color(0, 0, 0, 0));
            return new Tree(treeInstances.Count, center, radius * radius, crownTint, ground, cell, variant);
        }
    }

    private static Vector2I FloorChunk(Vector2I cell) => new(
        Mathf.FloorToInt((float)cell.X / FloorChunkSize), Mathf.FloorToInt((float)cell.Y / FloorChunkSize));

    internal void PrepareCrushableFloor()
    {
        if (floorChunks != null) return;
        floorChunks = new();
        dirtyFloorChunks = new();
        foreach (var cell in floorCells)
        {
            var key = FloorChunk(cell);
            if (!floorChunks.TryGetValue(key, out var chunk))
            {
                var view = new MeshInstance3D
                {
                    Name = "ForestFloorChunk",
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    MaterialOverride = groundCover.MaterialOverride
                };
                parent.AddChild(view);
                chunk = (new HashSet<Vector2I>(), view);
                floorChunks.Add(key, chunk);
            }
            chunk.Cells.Add(cell);
        }
        foreach (var chunk in floorChunks.Values)
            chunk.View.Mesh = ForestFloor.Build(floorCells, forestSurface, region: chunk.Cells, organicForest: true);
        groundCover.Mesh = null;
    }

    internal bool IntersectsForestBounds(Vector2I min, Vector2I max) =>
        OverlapsBounds(visibilityBounds, min, max) || (HasScattered && OverlapsBounds(scatteredBounds, min, max));

    private static bool OverlapsBounds(Rect2I bounds, Vector2I min, Vector2I max) =>
        bounds.Size.X > 0 && min.X < bounds.End.X && max.X >= bounds.Position.X &&
        min.Y < bounds.End.Y && max.Y >= bounds.Position.Y;

    internal bool TryCrushableCell(Vector2I cell, bool regularEligible, bool denseEligible) =>
        activeCells.Contains(cell) && (dense.Contains(cell) ? denseEligible : regularEligible);

    internal bool TouchesScatteredTree(Vector2I cell, Vector2 from, Vector2 to, float radius)
    {
        if (!scattered.TryGetValue(cell, out var cluster)) return false;
        var point = treeInstances[cluster.Start].Center;
        var travel = to - from;
        float along = Mathf.Clamp((point - from).Dot(travel) / travel.LengthSquared(), 0f, 1f);
        float reach = radius + ScatteredTrunkRadius;
        return point.DistanceSquaredTo(from + travel * along) <= reach * reach;
    }

    internal bool ClearScatteredTree(Vector2I cell, Vector3 axis, float duration, float now, int limit,
        List<FallingTree> falling)
    {
        if (!scattered.Remove(cell, out var cluster)) return false;
        FallCluster(cell, cluster, axis, duration, now, limit, falling);
        return true;
    }

    internal ObstacleRectangle[] CompileDenseMovement(float crushTier)
    {
        var areas = ObstacleCellCompiler.Merge(dense, WorldPaint.CellSize, dense.Count);
        for (int i = 0; i < areas.Length; i++)
            areas[i] = areas[i] with
            {
                Source = ObstacleSource.DenseForest, MinimumBlockingTier = 2f, MaximumBlockingTierExclusive = crushTier, AllowInteriorEscape = true
            };
        return areas;
    }

    internal readonly record struct FallingTree(int Index, Transform3D Trunk, Transform3D Crown,
        Vector3 Base, Vector3 Axis, float Duration, float Started);

    internal bool ClearCell(Vector2I cell, Vector3 axis, float duration, float now, int limit,
        List<FallingTree> falling)
    {
        bool hadFloor = floorCells.Contains(cell);
        if (!activeCells.Remove(cell)) return false;
        bool wasDense = dense.Remove(cell);
        trees.Remove(cell, out var cluster);
        if (hadFloor)
        {
            floorCells.Remove(cell);
            var key = FloorChunk(cell);
            floorChunks[key].Cells.Remove(cell);
            dirtyFloorChunks.Add(key);
            // Diagonal neighbors can acquire a concave floor boundary too.
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var adjacent = FloorChunk(cell + new Vector2I(dx, dz));
                if (floorChunks.ContainsKey(adjacent)) dirtyFloorChunks.Add(adjacent);
            }
        }
        FallCluster(cell, cluster, axis, duration, now, limit, falling);
        return wasDense;
    }

    private void FallCluster(Vector2I cell, (int Start, int Count) cluster, Vector3 axis,
        float duration, float now, int limit, List<FallingTree> falling)
    {
        liveTrees -= cluster.Count;
        for (int i = 0; i < cluster.Count; i++)
        {
            int index = cluster.Start + i;
            for (int slot = swaying.Count - 1; slot >= 0; slot--)
                if (swaying[slot].Tree == index) swaying.RemoveAt(slot);
            faded.Remove(index);
            Crowns(index).SetInstanceCustomData(slots[index].Index, new Color(0, 0, 0, 0));
            HideTree(Shadows(index), slots[index].Index);
            if (falling.Count >= limit)
            {
                HideTree(Trunks(index), slots[index].Index);
                HideTree(Crowns(index), slots[index].Index);
                continue;
            }
            var trunk = Trunks(index).GetInstanceTransform(slots[index].Index);
            var crown = Crowns(index).GetInstanceTransform(slots[index].Index);
            var foot = trunk.Origin - trunk.Basis.Y * .5f;
            Trunks(index).SetInstanceColor(slots[index].Index, Colors.White);
            Crowns(index).SetInstanceColor(slots[index].Index, treeInstances[index].CrownTint);
            // Give each tree a stable visual-only heading offset, without consuming simulation RNG.
            uint variation = unchecked((uint)cell.X * 73856093u ^ (uint)cell.Y * 19349663u ^ (uint)(i + 1) * 83492791u);
            variation = unchecked((variation ^ (variation >> 16)) * 0x7feb352du);
            float offset = Mathf.DegToRad((variation & 0xffffu) / 65535f * 10f - 5f);
            var fallAxis = axis.Rotated(Vector3.Up, offset);
            falling.Add(new FallingTree(index, trunk, crown, foot, fallAxis, duration, now + i * .055f));
            if (i == 0 && Tier == SceneryTier.Full && !IsDead(treeInstances[index].Variant)) DropLeaves(crown.Origin);
        }
    }

    internal void DrawFall(in FallingTree tree, float progress)
    {
        var rotation = new Basis(tree.Axis, progress * progress * Mathf.Pi * .46f);
        Trunks(tree.Index).SetInstanceTransform(slots[tree.Index].Index, Rotate(tree.Trunk, tree.Base, rotation));
        Crowns(tree.Index).SetInstanceTransform(slots[tree.Index].Index, Rotate(tree.Crown, tree.Base, rotation));
    }

    private static Transform3D Rotate(Transform3D original, Vector3 pivot, Basis rotation) =>
        new(rotation * original.Basis, pivot + rotation * (original.Origin - pivot));

    internal void HideFallen(int index)
    {
        HideTree(Trunks(index), slots[index].Index);
        HideTree(Crowns(index), slots[index].Index);
    }

    private static void HideTree(MultiMesh batch, int index) =>
        batch.SetInstanceTransform(index, new Transform3D(Basis.Identity.Scaled(Vector3.Zero), Vector3.Zero));

    internal void RefreshCrushedForest(bool denseChanged)
    {
        foreach (var key in dirtyFloorChunks)
        {
            var chunk = floorChunks[key];
            chunk.View.Mesh = ForestFloor.Build(floorCells, forestSurface, region: chunk.Cells, organicForest: true);
        }
        dirtyFloorChunks.Clear();
        if (denseChanged) BuildExits(forestGridEdge, exitBlockers);
    }

    private static Mesh PineCrown(Material material, bool simplified = false, bool alternate = false)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        int sides = simplified ? 5 : 7;
        for (int tier = 0; tier < (simplified ? 1 : 3); tier++)
        {
            float radius = CrownRadius * (1f - (alternate ? 0.31f : 0.23f) * tier) * (alternate ? .85f : 1f);
            float bottom = -0.4f + 0.29f * tier;
            // Stagger branch whorls and vary the rim instead of using three perfect cones.
            float rotation = tier * 0.41f;
            float lean = 0.035f + 0.012f * tier;
            var tip = new Vector3(Mathf.Sin(rotation + 0.7f) * lean,
                (simplified ? 0.81f : bottom + 0.63f + (tier == 1 ? 0.045f : 0f)), Mathf.Cos(rotation + 0.7f) * lean);
            Vector3 Rim(int side)
            {
                side %= sides;
                float angle = Mathf.Tau * side / sides + rotation;
                float irregular = 0.92f + 0.08f * Mathf.Sin(side * 2.39f + tier * 1.83f);
                float y = bottom + 0.036f * Mathf.Sin(side * 1.97f + tier * 2.1f);
                return new Vector3(Mathf.Cos(angle) * radius * irregular, y, Mathf.Sin(angle) * radius * irregular);
            }
            for (int side = 0; side < sides; side++)
            {
                var a = Rim(side);
                var b = Rim(side + 1);
                surface.SetNormal((tip - a).Cross(b - a).Normalized());
                surface.SetColor(Colors.White.Darkened(0.14f - 0.05f * tier));
                // UV.x tracks each individual branch tier from rim to tip.
                surface.SetUV(new Vector2(0f, side / (float)sides));
                surface.AddVertex(a);
                surface.SetUV(new Vector2(0f, (side + 1f) / sides));
                surface.AddVertex(b);
                surface.SetUV(new Vector2(1f, (side + .5f) / sides));
                surface.AddVertex(tip);
            }
        }
        return surface.Commit();
    }

    // =========================================================
    // The same stable tree index resolves to the correct batch before and after a debug switch.
    private MultiMesh Trunks(int index) => slots[index].Batch.Trunks.Multimesh;
    private MultiMesh Crowns(int index) => slots[index].Batch.Crowns.Multimesh;
    private MultiMesh Shadows(int index) => slots[index].Batch.Shadows.Multimesh;

    internal static uint CellSeed(Vector2I cell)
    {
        uint seed = unchecked(((uint)cell.X * 0x9E3779B9u) ^ ((uint)cell.Y * 0x85EBCA6Bu));
        return seed ^ (seed >> 16);
    }

    private static bool IsDead(int variant) => variant is 1 or 2 or 5 or 6;

    private int Variant(Vector2I cell, uint seed) =>
        ResolveVariant(appearance, cell, seed, deadFraction, snowFraction);

    internal static int ResolveVariant(WorldPaintData data, Vector2I cell, uint seed, float deadFraction, float snowFraction)
    {
        var (family, painted) = data?.ForestFamilyAt(cell) ?? (null, false);
        return ResolveVariant(family, painted, seed, deadFraction, snowFraction);
    }

    internal static int ResolveVariant(string family, bool painted, uint seed, float deadFraction, float snowFraction)
    {
        uint h = unchecked((seed ^ 0xA53C91E7u) * 0x7FEB352Du);
        h = unchecked((h ^ (h >> 16)) * 0x846CA68Bu);
        h ^= h >> 16;
        bool dead = family == SceneryCatalog.Dead || (!painted && (h & 0x7fffu) / 32768f < deadFraction);
        bool snow = ((h >> 15) & 0x7fffu) / 32768f < snowFraction;
        int style = (int)(h >> 31);
        if (dead) return (snow ? 5 : 1) + style;
        int variant = SceneryCatalog.Variant(family);
        if (variant < SceneryCatalog.LegacyTreeCount) return snow ? 3 + style : 0;
        int snowyVariant = snow ? SceneryCatalog.Variant(SceneryCatalog.Appearance(variant).SnowVariant) : -1;
        return snowyVariant >= 0 ? snowyVariant : variant;
    }

    internal static Mesh VariantTrunk(int variant, int lod)
    {
        var provider = SceneryCatalog.Appearance(variant).TrunkProvider;
        if (provider == null) return lod == 0 ? TrunkMesh : null;
        if (!TrunkResolved[variant, lod])
        {
            TrunkMeshes[variant, lod] = provider(lod) ?? (lod == 0 ? TrunkMesh : null);
            TrunkResolved[variant, lod] = true;
        }
        return TrunkMeshes[variant, lod];
    }

    internal static Mesh VariantMesh(int variant, int lod)
    {
        if (VariantMeshes[variant, lod] != null) return VariantMeshes[variant, lod];
        if (variant >= SceneryCatalog.LegacyTreeCount)
            return VariantMeshes[variant, lod] = SceneryCatalog.Tree(variant).MeshProvider(lod);
        var material = VariantMaterials[variant];
        if (material == null)
        {
            bool dead = IsDead(variant);
            material = VariantMaterials[variant] = TreeMaterial(new Color(dead ? "#654b39" : "#3b683d"), foliage: !dead,
                finish: dead && variant < 3 ? SurfaceFinish.WoodBark : SurfaceFinish.Legacy);
            material.SetShaderParameter("snowy", variant >= 3);
            material.SetShaderParameter("bare_snow", dead && variant >= 3);
        }
        return VariantMeshes[variant, lod] = IsDead(variant)
            ? DeadTreeCrown.Build(material, variant is 2 or 6, lod)
            : lod switch
            {
                1 => PineCrown(material, simplified: true, alternate: variant == 4),
                2 => FlatPine(material),
                3 => OverheadPine(material),
                _ => PineCrown(material, alternate: variant == 4)
            };
    }

    private Vector3I Key(Vector2I cell, int variant) => chunkSize == 0 ? new Vector3I(0, 0, variant) : new(
        Mathf.FloorToInt(cell.X * WorldPaint.CellSize / chunkSize),
        Mathf.FloorToInt(cell.Y * WorldPaint.CellSize / chunkSize), variant);

    private void CollapseSingleBatch()
    {
        if (batches.Count == 0 || chunkSize == 0) return;
        var first = System.Linq.Enumerable.First(batches.Keys);
        foreach (var key in batches.Keys)
            if (key.X != first.X || key.Y != first.Y) return;
        var collapsed = new Dictionary<Vector3I, TreeBatch>();
        foreach (var entry in batches)
            collapsed.Add(new Vector3I(0, 0, entry.Key.Z), entry.Value);
        batches = collapsed;
        chunkSize = 0;
    }

    private void CountBatch(Vector3I key, int count)
    {
        if (!batches.TryGetValue(key, out var batch))
        {
            batch = new TreeBatch { Variant = key.Z };
            batches.Add(key, batch);
        }
        batch.Count += count;
    }

    private void CreateBatches()
    {
        lowerTierTrunkBatches = 0;
        foreach (var batch in batches.Values)
        {
            batch.Trunks = CreateBatch(parent, VariantTrunk(batch.Variant, 0));
            batch.Crowns = CreateBatch(parent, VariantMesh(batch.Variant, 0), customData: true);
            batch.Shadows = CreateBatch(parent, shadowMesh);
            batch.Trunks.Multimesh.InstanceCount = batch.Crowns.Multimesh.InstanceCount =
                batch.Shadows.Multimesh.InstanceCount = batch.Count;
            ApplyTier(batch);
        }
    }

    private TreeSlot AllocateSlot(Vector3I key, Vector2 center, float ground)
    {
        var batch = batches[key];
        // A four-unit envelope covers the tallest pine rotating around its foot,
        // shader sway, and the full ground-shadow silhouette.
        float radius = SceneryCatalog.Appearance(batch.Variant).BoundsRadius;
        var bounds = new Aabb(new Vector3(center.X - radius, ground - radius, center.Y - radius), Vector3.One * (2f * radius));
        int index = batch.NextSlot++;
        batch.Bounds = index == 0 ? bounds : batch.Bounds.Merge(bounds);
        return new TreeSlot(batch, index);
    }

    private void FinishRebuild(long start)
    {
        foreach (var batch in batches.Values)
            batch.Trunks.Multimesh.CustomAabb = batch.Crowns.Multimesh.CustomAabb =
                batch.Shadows.Multimesh.CustomAabb = batch.Bounds;
        rebuildMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void ReleaseBatches(Dictionary<Vector3I, TreeBatch> oldBatches)
    {
        foreach (var batch in oldBatches.Values)
        {
            Release(batch.Trunks);
            Release(batch.Crowns);
            Release(batch.Shadows);
        }
        oldBatches.Clear();

        void Release(MultiMeshInstance3D view)
        {
            parent.RemoveChild(view);
            view.QueueFree();
        }
    }

    // =========================================================
    // Debug changes move render slots only. Falling trees and faded canopies keep their current state.
    internal void SetBatchStrategy(ForestBatchStrategy requested)
    {
        if (strategy == requested) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        strategy = requested;
        int requestedChunkSize = ForestBatchSettings.ChunkSize(strategy, treeInstances.Count);
        int previousChunkSize = chunkSize;
        if (previousChunkSize == requestedChunkSize) return;
        chunkSize = requestedChunkSize;
        var previous = batches;
        batches = new();
        foreach (var tree in treeInstances)
            CountBatch(Key(tree.Cell, tree.Variant), 1);
        CollapseSingleBatch();
        if (chunkSize == previousChunkSize)
        {
            batches = previous;
            return;
        }
        CreateBatches();
        foreach (var tree in treeInstances)
        {
            var old = slots[tree.Index];
            var slot = AllocateSlot(Key(tree.Cell, tree.Variant), tree.Center, tree.Ground);
            Copy(old.Batch.Trunks, slot.Batch.Trunks, old.Index, slot.Index);
            Copy(old.Batch.Crowns, slot.Batch.Crowns, old.Index, slot.Index);
            Copy(old.Batch.Shadows, slot.Batch.Shadows, old.Index, slot.Index);
            slots[tree.Index] = slot;
        }
        FinishRebuild(start);
        ReleaseBatches(previous);

        static void Copy(MultiMeshInstance3D source, MultiMeshInstance3D destination, int oldIndex, int newIndex)
        {
            var from = source.Multimesh;
            var to = destination.Multimesh;
            to.SetInstanceTransform(newIndex, from.GetInstanceTransform(oldIndex));
            to.SetInstanceColor(newIndex, from.GetInstanceColor(oldIndex));
            if (to.UseCustomData) to.SetInstanceCustomData(newIndex, from.GetInstanceCustomData(oldIndex));
        }
    }

    private static MultiMeshInstance3D CreateBatch(Node3D parent, Mesh mesh, bool customData = false)
    {
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true, UseCustomData = customData, Mesh = mesh };
        var view = new MultiMeshInstance3D { Multimesh = batch,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(view);
        return view;
    }

    internal bool Contains(Vector3 position) => activeCells?.Contains(Cell(position)) == true;

    private static Vector2I Cell(Vector3 position) => new(Mathf.FloorToInt(position.X / WorldPaint.CellSize),
        Mathf.FloorToInt(position.Z / WorldPaint.CellSize));

    internal void DropLeaves(Vector3 point)
    {
        if (fallingLeaves.Count > LeafCapacity - 4) return;
        if (leaves == null)
        {
            var material = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled
            };
            leaves = CreateBatch(parent, new QuadMesh { Size = new Vector2(0.13f, 0.07f), Material = material }).Multimesh;
            leaves.InstanceCount = LeafCapacity;
            leaves.VisibleInstanceCount = 0;
        }
        for (int i = 0; i < 4; i++)
        {
            uint seed = unchecked(++leafSeed * 2654435761u);
            float angle = (seed >> 16) * (Mathf.Tau / 65536f);
            float speed = 0.35f + (seed & 255) / 510f;
            fallingLeaves.Add((point, new Vector3(Mathf.Cos(angle) * speed, 0.65f, Mathf.Sin(angle) * speed), 0f));
        }
    }

    private void AdvanceLeaves(float delta)
    {
        if (fallingLeaves.Count == 0) return;
        for (int i = fallingLeaves.Count - 1; i >= 0; i--)
        {
            var leaf = fallingLeaves[i];
            leaf.Age += delta;
            if (leaf.Age >= 0.65f)
            {
                fallingLeaves.RemoveAt(i);
                continue;
            }
            fallingLeaves[i] = leaf;
        }
        for (int i = 0; i < fallingLeaves.Count; i++)
        {
            var leaf = fallingLeaves[i];
            float t = leaf.Age;
            Vector3 position = leaf.Start + leaf.Drift * t - Vector3.Up * (1.65f * t * t);
            float scale = Mathf.Min(1f, (0.65f - t) * 10f);
            var basis = Basis.FromEuler(new Vector3(t * 7f, leaf.Drift.X * 6f, t * 5f)).Scaled(Vector3.One * scale);
            leaves.SetInstanceTransform(i, new Transform3D(basis, position));
            leaves.SetInstanceColor(i, LeafGreen.Lerp(LeafGold, i % 3 * 0.35f));
        }
        leaves.VisibleInstanceCount = fallingLeaves.Count;
    }

    private void ResetMotion()
    {
        foreach (var entry in swaying) Crowns(entry.Tree).SetInstanceCustomData(slots[entry.Tree].Index, new Color(0, 0, 0, 0));
        swaying.Clear();
        movingTrees.Clear();
        fallingLeaves.Clear();
        if (leaves != null) leaves.VisibleInstanceCount = 0;
        sampledUnits = null;
    }

    internal void ResetVisibility()
    {
        ResetMotion();
        foreach (int index in faded)
        {
            Trunks(index).SetInstanceColor(slots[index].Index, Colors.White);
            Crowns(index).SetInstanceColor(slots[index].Index, treeInstances[index].CrownTint);
        }
        faded.Clear();
        timeUntilRefresh = 0f;
    }

    // =========================================================
    // Sample occupancy only at display cadence and upload changed tree colors.
    internal void UpdateVisibility(UnitState units, float delta)
    {
        AdvanceLeaves(delta);
        if (trees.Count == 0) return;
        timeUntilRefresh -= delta;
        if (timeUntilRefresh > 0f) return;
        timeUntilRefresh = 0.1f;
        nearby.Clear();
        movingTrees.Clear();
        for (int i = swaying.Count - 1; i >= 0; i--)
        {
            var entry = swaying[i];
            entry.Strength = Mathf.Max(0f, entry.Strength - 0.16f);
            Crowns(entry.Tree).SetInstanceCustomData(slots[entry.Tree].Index, new Color(entry.Direction.X * 0.5f + 0.5f,
                entry.Direction.Y * 0.5f + 0.5f, entry.Strength, 0));
            if (entry.Strength == 0f) swaying.RemoveAt(i);
            else swaying[i] = entry;
        }
        bool trackMovement = ReferenceEquals(sampledUnits, units);
        if (!trackMovement)
        {
            sampledUnits = units;
            if (previousHeavyPositions?.Length != units.Position.Length) previousHeavyPositions = new Vector3[units.Position.Length];
            System.Array.Copy(units.Position, previousHeavyPositions, units.Count);
        }
        for (int id = 0; id < units.Count; id++)
        {
            if (units.Health[id] <= 0f) continue;
            Vector3 position = units.Position[id];
            Vector3 travel = Vector3.Zero;
            if (units.Catalog[units.Type[id]].SizeTier >= 3f)
            {
                if (trackMovement) travel = position - previousHeavyPositions[id];
                previousHeavyPositions[id] = position;
            }
            Vector2I cell = Cell(position);
            if (!visibilityBounds.HasPoint(cell)) continue;
            var direction = new Vector2(travel.X, travel.Z);
            var point = new Vector2(position.X, position.Z);
            SampleCell(cell, direction, point);
            // Fade larger crowns that overhang adjacent paint cells, without changing
            // gameplay membership or triggering heavy-unit sway outside the current cell.
            Vector2 local = point - (Vector2)cell * WorldPaint.CellSize;
            int left = local.X < canopyEdgeMargin ? -1 : 0;
            int right = local.X > WorldPaint.CellSize - canopyEdgeMargin ? 1 : 0;
            int top = local.Y < canopyEdgeMargin ? -1 : 0;
            int bottom = local.Y > WorldPaint.CellSize - canopyEdgeMargin ? 1 : 0;
            if (left == 0 && right == 0 && top == 0 && bottom == 0) continue;
            for (int z = top; z <= bottom; z++)
            for (int x = left; x <= right; x++)
                if (x != 0 || z != 0) SampleCell(cell + new Vector2I(x, z), Vector2.Zero, point);
        }
        void SampleCell(Vector2I cell, Vector2 direction, Vector2 point)
        {
            if (!trees.TryGetValue(cell, out var cluster)) return;
            for (int i = 0; i < cluster.Count; i++)
                SampleTree(treeInstances[cluster.Start + i], direction, point);
        }
        void SampleTree(Tree tree, Vector2 direction, Vector2 point)
        {
            if (!IsDead(tree.Variant) && direction.LengthSquared() > 0.0025f && movingTrees.Add(tree.Index))
            {
                int slot = 0;
                while (slot < swaying.Count && swaying[slot].Tree != tree.Index) slot++;
                bool existing = slot < swaying.Count;
                if (existing || swaying.Count < SwayCapacity)
                {
                    var normal = direction.Normalized();
                    var entry = (tree.Index, normal, 1f);
                    if (!existing) swaying.Add(entry);
                    else swaying[slot] = entry;
                    Crowns(tree.Index).SetInstanceCustomData(slots[tree.Index].Index, new Color(normal.X * 0.5f + 0.5f, normal.Y * 0.5f + 0.5f, 1f, 0));
                }
            }
            if (nearby.Contains(tree.Index)) return;
            if (tree.Center.DistanceSquaredTo(point) <= tree.RadiusSquared)
                nearby.Add(tree.Index);
        }
        foreach (int index in faded)
            if (!nearby.Contains(index))
            {
                Trunks(index).SetInstanceColor(slots[index].Index, Colors.White);
                Crowns(index).SetInstanceColor(slots[index].Index, treeInstances[index].CrownTint);
            }
        foreach (int index in nearby)
            if (!faded.Contains(index))
            {
                Trunks(index).SetInstanceColor(slots[index].Index, Tint(0.48f));
                var tint = treeInstances[index].CrownTint;
                Crowns(index).SetInstanceColor(slots[index].Index, new Color(tint.R, tint.G, tint.B, 0.35f));
            }
        (faded, nearby) = (nearby, faded);
    }
}
