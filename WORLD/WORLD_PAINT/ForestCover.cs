// Compiles passable forest cells into batched trees and an organic forest floor.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal sealed class ForestCover
{
    private const float CrownRadius = 0.56f;
    private WorldPaintData appearance;
    private float deadFraction, snowFraction;
    private OakFoliage oakFoliage;
    private bool winter;
    private const float PineWidthScale = 1.11f, PineHeightScale = 1.5f;
    // Maximum canopy spill beyond a painted cell with the current width and jitter bounds.
    private const float PineCanopyEdgeMargin = 0.20f;
    private float canopyEdgeMargin;
    private readonly record struct Tree(int Index, Vector2 Center, float RadiusSquared, Color CrownTint, float Ground, Vector2I Cell, int Variant);
    private const int TreesPerDenseCell = 4;
    private readonly Dictionary<Vector2I, (int Start, int Count)> trees = new();
    private readonly List<Tree> treeInstances = new();
    private HashSet<Vector2I> dense = new();
    private readonly Dictionary<Vector2I, Vector2I> exits = new();
    private static readonly Vector2I[] Neighbors = { Vector2I.Up, Vector2I.Left, Vector2I.Right, Vector2I.Down };
    private HashSet<Vector2I> activeCells;
    private HashSet<Vector2I> exitBlockers;
    private TerrainHeightField forestSurface;
    private int forestGridEdge;
    private const int FloorChunkSize = 16;
    private Dictionary<Vector2I, (HashSet<Vector2I> Cells, MeshInstance3D View)> floorChunks;
    private HashSet<Vector2I> dirtyFloorChunks;
    internal bool HasRegular => trees.Count > dense.Count;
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
    private static readonly Mesh[,] VariantMeshes = new Mesh[SceneryCatalog.TreeVariantCount, 4];
    private static readonly ShaderMaterial[] VariantMaterials = new ShaderMaterial[SceneryCatalog.LegacyTreeCount];
    private bool overhead;
    internal SceneryTier Tier { get; private set; }
    internal int ActiveTreeBatches => batches.Count * (Tier == SceneryTier.Full ? 3 : 1);

    // =========================================================
    // Share the existing instance buffers, animation state and winter material at all tiers.
    internal void SetTier(SceneryTier tier, bool strategic = false)
    {
        if (Tier == tier && overhead == strategic) return;
        overhead = strategic;
        Tier = tier;
        foreach (var batch in batches.Values) ApplyTier(batch);
    }

    private void ApplyTier(TreeBatch batch)
    {
        bool full = Tier == SceneryTier.Full;
        batch.Trunks.Visible = batch.Shadows.Visible = full;
        int lod = full ? 0 : Tier == SceneryTier.Simplified ? 1 : overhead ? 3 : 2;
        batch.Crowns.Multimesh.Mesh = VariantMesh(batch.Variant, lod);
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
        $"{trees.Count - dense.Count:N0} regular cells · {dense.Count:N0} dense cells · {rebuildMilliseconds:F2} ms rebuild\n";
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

    internal static ShaderMaterial TreeMaterial(Color tint, bool foliage = false, bool oak = false, bool wood = false)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://WORLD/WORLD_PAINT/ForestTree.gdshader") };
        material.SetShaderParameter("tree_color", tint);
        material.SetShaderParameter("foliage", foliage);
        material.SetShaderParameter("oak", oak);
        material.SetShaderParameter("wood", wood);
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
        oakFoliage = new(data?.OakAutumnCoverage ?? .5f, data?.OakAutumnProgression ?? .5f, data?.OakColourVariation ?? .65f);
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
        exitBlockers = blocked;
        forestSurface = surface;
        forestGridEdge = gridEdge;
        dense = denseCells;
        BuildExits(gridEdge, blocked);
        trees.Clear();
        treeInstances.Clear();
        faded.Clear();
        nearby.Clear();
        timeUntilRefresh = 0f;
        int treeCount = cells.Count + dense.Count * (TreesPerDenseCell - 1);
        liveTrees = treeCount;
        strategy = ForestBatchSettings.Current;
        chunkSize = ForestBatchSettings.ChunkSize(strategy, treeCount);
        CountBatches(cells);
        canopyEdgeMargin = PineCanopyEdgeMargin;
        foreach (var key in batches.Keys)
        {
            if (key.Z < SceneryCatalog.LegacyTreeCount) continue;
            const float maxWidth = 1.23f * PineWidthScale;
            float cellHalf = WorldPaint.CellSize * .5f;
            float spill = SceneryCatalog.CustomTree(key.Z).CrownRadius * maxWidth - cellHalf + WorldPaint.CellSize * .15f;
            canopyEdgeMargin = Mathf.Clamp(Mathf.Max(canopyEdgeMargin, spill), PineCanopyEdgeMargin, cellHalf);
        }
        CreateBatches();
        if (ForestBatchSettings.ChunkSize(ForestBatchStrategy.Automatic, treeCount) > 0)
            PrepareCrushableFloor();
        else
            groundCover.Mesh = ForestFloor.Build(cells, surface);
        if (treeCount == 0)
        {
            visibilityBounds = default;
            FinishRebuild(start);
            return;
        }
        float cellSize = WorldPaint.CellSize;
        float Ground(Vector2 point) => surface?.At(point.X, point.Y) ?? 0f;
        Vector3 OnGround(Vector2 point) => new(point.X, Ground(point) + 0.06f, point.Y);
        Vector2I min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
        int index = 0;
        foreach (var cell in cells)
        {
            min = new Vector2I(System.Math.Min(min.X, cell.X), System.Math.Min(min.Y, cell.Y));
            max = new Vector2I(System.Math.Max(max.X, cell.X), System.Math.Max(max.Y, cell.Y));
            uint seed = CellSeed(cell);
            bool clustered = dense.Contains(cell);
            int count = clustered ? TreesPerDenseCell : 1;
            trees.Add(cell, (index, count));
            for (int i = 0; i < count; i++)
            {
                Vector2 corner = new((i & 1) == 0 ? -.23f : .23f, (i & 2) == 0 ? -.23f : .23f);
                treeInstances.Add(AddTree(cell, unchecked(seed + (uint)i * 0xA511E9B3u), clustered, corner));
            }
        }
        visibilityBounds = new Rect2I(min - Vector2I.One, max - min + Vector2I.One * 3);
        FinishRebuild(start);

        Tree AddTree(Vector2I cell, uint seed, bool clustered, Vector2 corner)
        {
            // Shorten each pine consistently across trunk, crown and shadow.
            float baseHeight = 0.96f + (seed & 255) / 255f * 0.48f;
            float heightScale = PineHeightScale * Mathf.Lerp(0.9f, 0.8f, (seed & 255u) / 255f);
            float height = baseHeight * heightScale;
            float width = (0.72f + ((seed >> 8) & 255) / 255f * 0.51f) * PineWidthScale;
            if (clustered) width *= .88f;
            Vector2 low = (Vector2)cell * cellSize;
            // Jitter only the tree visuals, not the forest cell or its gameplay effects.
            // Stable per-cell hashing keeps trees in the same place after save/reload.
            uint jitter = unchecked(seed * 0x7FEB352Du + 0xA511E9B3u);
            jitter ^= jitter >> 16;
            jitter = unchecked(jitter * 0x846CA68Bu);
            jitter ^= jitter >> 15;
            Vector2 offset = new((jitter & 0xFFFFu) / 65535f * 2f - 1f,
                (jitter >> 16) / 65535f * 2f - 1f);
            Vector2 center = low + Vector2.One * (cellSize * 0.5f) + (clustered ? corner + offset * .025f : offset * .15f) * cellSize;
            // Vary the silhouette independently of the position hash; the larger visual
            // crown radius never changes the authoritative painted forest footprint.
            uint shape = unchecked(jitter * 0x9E3779B9u + 0x85EBCA6Bu);
            shape ^= shape >> 16;
            float yaw = (shape & 255u) / 255f * Mathf.Tau;
            float narrow = 0.84f + ((shape >> 8) & 255u) / 255f * 0.16f;
            float crownHeight = (0.6f + baseHeight * 0.65f) * heightScale *
                (0.94f + ((shape >> 16) & 255u) / 255f * 0.12f);
            // Small cool/warm shifts on the shared pine material, stable per tree.
            Color crownTint = new Color(0.87f, 0.97f, 1f).Lerp(new Color(1f, 0.96f, 0.84f),
                (shape >> 24) / 255f);
            var crownBasis = new Basis(Vector3.Up, yaw) *
                Basis.Identity.Scaled(new Vector3(width, crownHeight, width * narrow));
            float radius = CrownRadius * width;
            float ground = Ground(center);
            int variant = Variant(cell, seed);
            if (variant == 0)
            {
                // A very small independent brightness shift for living, non-snowy pines.
                uint colourSeed = unchecked(shape * 0x27D4EB2Du + 0x165667B1u);
                colourSeed ^= colourSeed >> 15;
                float brightness = Mathf.Lerp(.96f, 1.04f, (colourSeed & 0xffffu) / 65535f);
                crownTint = new Color(crownTint.R * brightness, crownTint.G * brightness, crownTint.B * brightness, 1f);
            }
            if (variant >= SceneryCatalog.LegacyTreeCount)
            {
                var definition = SceneryCatalog.CustomTree(variant);
                radius = definition.CrownRadius * width;
                if (definition.SeasonalFoliage) crownTint = oakFoliage.Sample(seed);
            }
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
            trunks.SetInstanceTransform(local, Rotate(new Transform3D(Basis.Identity.Scaled(new Vector3(width, height, width)),
                pivot + Vector3.Up * (height * 0.5f)), pivot, lean));
            crowns.SetInstanceTransform(local, Rotate(new Transform3D(crownBasis,
                pivot + Vector3.Up * (height + 0.25f * heightScale)), pivot, lean));
            Vector2 cast = GroundShadowMeshes.SceneryOffset(height + 0.35f * heightScale);
            Vector2 along = cast.Normalized();
            var shadowBasis = new Basis(new Vector3(along.X, 0f, along.Y) * (cast.Length() + radius * 0.55f),
                Vector3.Up, new Vector3(-along.Y, 0f, along.X) * radius);
            shadows.SetInstanceTransform(local, new Transform3D(shadowBasis,
                OnGround(center) - Vector3.Up * 0.025f));
            shadows.SetInstanceColor(local, Colors.White);
            trunks.SetInstanceColor(local, Colors.White);
            crowns.SetInstanceColor(local, crownTint);
            crowns.SetInstanceCustomData(local, new Color(0, 0, 0, 0));
            return new Tree(index++, center, radius * radius, crownTint, ground, cell, variant);
        }
    }

    private static Vector2I FloorChunk(Vector2I cell) => new(
        Mathf.FloorToInt((float)cell.X / FloorChunkSize), Mathf.FloorToInt((float)cell.Y / FloorChunkSize));

    internal void PrepareCrushableFloor()
    {
        if (floorChunks != null) return;
        floorChunks = new();
        dirtyFloorChunks = new();
        foreach (var cell in activeCells)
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
            chunk.View.Mesh = ForestFloor.Build(activeCells, forestSurface, region: chunk.Cells);
        groundCover.Mesh = null;
    }

    internal bool IntersectsTreeBounds(Vector2I min, Vector2I max) =>
        min.X < visibilityBounds.End.X && max.X >= visibilityBounds.Position.X &&
        min.Y < visibilityBounds.End.Y && max.Y >= visibilityBounds.Position.Y;

    internal bool TryCrushableCell(Vector2I cell, bool regularEligible, bool denseEligible) =>
        trees.TryGetValue(cell, out var cluster) && (cluster.Count == 1 ? regularEligible : denseEligible);

    internal ObstacleRectangle[] CompileDenseMovement(float crushTier)
    {
        var areas = ObstacleCellCompiler.Merge(dense, WorldPaint.CellSize, dense.Count);
        for (int i = 0; i < areas.Length; i++)
            areas[i] = areas[i] with
            {
                MinimumBlockingTier = 2f, MaximumBlockingTierExclusive = crushTier, AllowInteriorEscape = true
            };
        return areas;
    }

    internal readonly record struct FallingTree(int Index, Transform3D Trunk, Transform3D Crown,
        Vector3 Base, Vector3 Axis, float Duration, float Started);

    internal bool ClearCell(Vector2I cell, Vector3 axis, float duration, float now, int limit,
        List<FallingTree> falling)
    {
        if (!trees.Remove(cell, out var cluster)) return false;
        activeCells.Remove(cell);
        liveTrees -= cluster.Count;
        var key = FloorChunk(cell);
        floorChunks[key].Cells.Remove(cell);
        dirtyFloorChunks.Add(key);
        foreach (var neighbor in Neighbors)
        {
            var adjacent = FloorChunk(cell + neighbor);
            if (floorChunks.ContainsKey(adjacent)) dirtyFloorChunks.Add(adjacent);
        }
        bool wasDense = cluster.Count > 1;
        if (wasDense) dense.Remove(cell);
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
        return wasDense;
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
            chunk.View.Mesh = ForestFloor.Build(activeCells, forestSurface, region: chunk.Cells);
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

    private int Variant(Vector2I cell, uint seed)
    {
        string family = null;
        bool painted = appearance != null && appearance.ForestFamilies.TryGetValue(cell, out family);
        return ResolveVariant(family ?? appearance?.DefaultForestFamily, painted, seed, deadFraction, snowFraction);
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
        int custom = SceneryCatalog.CustomVariant(family);
        return custom >= 0 ? custom : snow ? 3 + style : 0;
    }

    internal static Mesh VariantMesh(int variant, int lod)
    {
        if (VariantMeshes[variant, lod] != null) return VariantMeshes[variant, lod];
        if (variant >= SceneryCatalog.LegacyTreeCount)
            return VariantMeshes[variant, lod] = SceneryCatalog.CustomTree(variant).MeshProvider(lod);
        var material = VariantMaterials[variant];
        if (material == null)
        {
            bool dead = IsDead(variant);
            material = VariantMaterials[variant] = TreeMaterial(new Color(dead ? "#654b39" : "#3b683d"), foliage: !dead);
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

    private void CountBatches(HashSet<Vector2I> cells)
    {
        foreach (var cell in cells)
        {
            uint seed = CellSeed(cell);
            int count = dense.Contains(cell) ? TreesPerDenseCell : 1;
            for (int i = 0; i < count; i++)
                CountBatch(Key(cell, Variant(cell, unchecked(seed + (uint)i * 0xA511E9B3u))), 1);
        }
        CollapseSingleBatch();
    }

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
        foreach (var batch in batches.Values)
        {
            batch.Trunks = CreateBatch(parent, TrunkMesh);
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
        var bounds = new Aabb(new Vector3(center.X - 4f, ground - 4f, center.Y - 4f), Vector3.One * 8f);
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

    internal bool Contains(Vector3 position) => trees.ContainsKey(Cell(position));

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
            int dx = local.X < canopyEdgeMargin ? -1 : local.X > WorldPaint.CellSize - canopyEdgeMargin ? 1 : 0;
            int dz = local.Y < canopyEdgeMargin ? -1 : local.Y > WorldPaint.CellSize - canopyEdgeMargin ? 1 : 0;
            if (dx != 0) SampleCell(cell + new Vector2I(dx, 0), Vector2.Zero, point);
            if (dz != 0) SampleCell(cell + new Vector2I(0, dz), Vector2.Zero, point);
            if (dx != 0 && dz != 0) SampleCell(cell + new Vector2I(dx, dz), Vector2.Zero, point);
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
