// Builds ground-seated faceted boulder clusters and their contact shadows from painted cells.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class WorldPaintMeshBuilder
{
    internal const float Step = WorldPaint.CellSize * 0.5f;
    internal const float MaxRockHeightScale = 1.2f;

    // =========================================================
    internal sealed class RockLayout
    {
        private readonly HashSet<Vector2I> cells, broadAnchors, covered;
        private readonly TerrainHeightField terrain;
        private readonly float height, snowCoverage;
        private readonly Color tint;
        private readonly RockAppearance defaultAppearance;
        private readonly Dictionary<Vector2I, RockAppearance> appearances;
        private readonly ShaderMaterial rock;
        private readonly Material shadow;

        internal RockLayout(HashSet<Vector2I> cells, TerrainHeightField terrain, float height, Color tint,
            RockAppearance defaultAppearance, Dictionary<Vector2I, RockAppearance> appearances = null, float snowCoverage = 0f)
        {
            this.cells = cells;
            this.terrain = terrain;
            this.height = height;
            this.tint = tint;
            this.defaultAppearance = defaultAppearance;
            this.appearances = appearances;
            this.snowCoverage = Mathf.Clamp(snowCoverage, 0f, 1f);
            rock = new ShaderMaterial { Shader = GD.Load<Shader>("res://WORLD/WORLD_PAINT/RockSurface.gdshader") };
            SurfaceFinishBinding.ApplyNaturalSurface(rock, SurfaceFinish.NaturalStone);
            shadow = GroundShadowMeshes.SilhouetteMaterial(0.30f);
            broadAnchors = SelectBroadBoulders(cells, appearances == null ? null : AppearanceAt, out var occupied);
            covered = occupied;
        }

        private RockAppearance AppearanceAt(Vector2I cell) =>
            appearances != null && appearances.TryGetValue(cell, out var appearance) ? appearance : defaultAppearance;

        // Neighbour and broad-rock decisions always see the whole map.
        internal Mesh Build(List<Vector2I> group, SceneryTier tier)
        {
            using var surface = new SurfaceTool();
            surface.Begin(Mesh.PrimitiveType.Triangles);
            surface.SetMaterial(rock);
            using var shadows = new SurfaceTool();
            shadows.Begin(Mesh.PrimitiveType.Triangles);
            shadows.SetMaterial(shadow);
            foreach (var cell in group)
            {
                int neighbours = 0;
                if (cells.Contains(cell + Vector2I.Up)) neighbours++;
                if (cells.Contains(cell + Vector2I.Down)) neighbours++;
                if (cells.Contains(cell + Vector2I.Left)) neighbours++;
                if (cells.Contains(cell + Vector2I.Right)) neighbours++;
                uint seed = CellSeed(cell) ^ 0xD2511F53u;
                float scale = covered.Contains(cell) ? Mathf.Lerp(0.22f, 0.48f, Next(ref seed)) :
                    Mathf.Lerp(0.68f, 1f, Next(ref seed));
                var appearance = AppearanceAt(cell);
                var stamp = new RockStamp(cell, terrain, height * scale * appearance.HeightScale,
                    (appearance.Tint ?? tint).Lerp(new Color("#384256"), .65f), neighbours, false, tier, appearance, appearance.Snow != null ? snowCoverage : 0f);
                appearance.Build(surface, shadows, stamp);
                if (broadAnchors.Contains(cell))
                    appearance.Build(surface, shadows, stamp with { Broad = true, Height = height * appearance.HeightScale });
                if (appearance.LooseStones && tier == SceneryTier.Full) AddLooseStones(surface, stamp);
            }
            var mesh = surface.Commit();
            if (tier == SceneryTier.Full) shadows.Commit(mesh);
            return mesh;
        }
    }

    // =========================================================
    // Select non-overlapping 2×2 boulder footprints in seeded order, not on an even lattice.
    // Every painted cell still receives its smaller rock; no collision or terrain data changes.
    private static HashSet<Vector2I> SelectBroadBoulders(HashSet<Vector2I> cells, System.Func<Vector2I, RockAppearance> appearanceAt, out HashSet<Vector2I> covered)
    {
        var candidates = new List<(Vector2I Cell, uint Priority)>();
        foreach (var cell in cells)
        {
            if (!cells.Contains(cell + Vector2I.Right) || !cells.Contains(cell + Vector2I.Down) ||
                !cells.Contains(cell + Vector2I.One)) continue;
            if (appearanceAt != null)
            {
                var appearance = appearanceAt(cell);
                if (appearanceAt(cell + Vector2I.Right) != appearance || appearanceAt(cell + Vector2I.Down) != appearance ||
                    appearanceAt(cell + Vector2I.One) != appearance) continue;
            }
            uint priority = CellSeed(cell) ^ 0x85A308D3u;
            if (Next(ref priority) < 0.30f) continue;
            Next(ref priority);
            candidates.Add((cell, priority));
        }
        candidates.Sort((a, b) =>
        {
            int priority = a.Priority.CompareTo(b.Priority);
            if (priority != 0) return priority;
            int row = a.Cell.Y.CompareTo(b.Cell.Y);
            return row != 0 ? row : a.Cell.X.CompareTo(b.Cell.X);
        });
        var anchors = new HashSet<Vector2I>();
        covered = new HashSet<Vector2I>();
        foreach (var candidate in candidates)
        {
            var a = candidate.Cell;
            var b = a + Vector2I.Right;
            var c = a + Vector2I.Down;
            var d = a + Vector2I.One;
            if (covered.Contains(a) || covered.Contains(b) || covered.Contains(c) || covered.Contains(d)) continue;
            anchors.Add(a);
            covered.Add(a); covered.Add(b); covered.Add(c); covered.Add(d);
        }
        return anchors;
    }

    // =========================================================
    // Build rotated, uneven polygon rings with offset peaks and asymmetrical slopes.
    internal static void BuildOutcrop(SurfaceTool surface, SurfaceTool shadows, RockStamp stamp) =>
        AddBoulder(surface, shadows, stamp, layered: false);

    internal static void BuildLayeredOutcrop(SurfaceTool surface, SurfaceTool shadows, RockStamp stamp) =>
        AddBoulder(surface, shadows, stamp, layered: true);

    private static void AddBoulder(SurfaceTool surface, SurfaceTool shadows, RockStamp stamp, bool layered)
    {
        var (cell, terrain, height, tint, neighbours, broad, tier, appearance, _) = stamp;
        uint seed = CellSeed(cell) ^ (broad ? 0xC2B2AE35u : 0x27D4EB2Fu);
        // Separate colour stream: never advance the geometry RNG for snow.
        uint snowSeed = seed ^ 0x71BAF32Du;
        float snowVariation = stamp.SnowCoverage > 0f ? Next(ref snowSeed) : .5f;
        float size = WorldPaint.CellSize;
        float span = broad ? 2f : 1f;
        float offsetX = broad ? Mathf.Lerp(0.66f, 1.34f, Next(ref seed)) : Mathf.Lerp(0.23f, 0.77f, Next(ref seed));
        float offsetZ = broad ? Mathf.Lerp(0.66f, 1.34f, Next(ref seed)) : Mathf.Lerp(0.23f, 0.77f, Next(ref seed));
        float x = (cell.X + offsetX) * size, z = (cell.Y + offsetZ) * size;
        float baseY = Ground(terrain, x, z);
        float heightScale = Mathf.Lerp(0.25f, 1.12f, Next(ref seed)) + neighbours * 0.02f;
        float columnHeight = height * (appearance.HeightVariation == 1f ? heightScale : Mathf.Lerp(.72f, heightScale, appearance.HeightVariation));
        float radius = size * (broad ? Mathf.Lerp(0.65f, 0.96f, Next(ref seed)) : Mathf.Lerp(0.24f, 0.49f, Next(ref seed)));
        radius *= appearance.WidthScale;
        float stretch = Mathf.Lerp(0.46f, 1f, Next(ref seed));
        float inset = Mathf.Lerp(0.18f, 0.76f, Next(ref seed));
        float turn = Next(ref seed) * Mathf.Tau;
        int sides = 5 + Mathf.FloorToInt(3 * Next(ref seed));
        Color stone = tint.Lerp(tint.Lightened(0.22f), Next(ref seed)).Darkened(0.04f);
        // Fit the rotated footprint inside its painted square, without clipping individual faces.
        float fitX = Mathf.Min(1f, Mathf.Min(offsetX, span - offsetX) * size / (radius * 1.08f));
        float fitZ = Mathf.Min(1f, Mathf.Min(offsetZ, span - offsetZ) * size / (radius * 1.08f));
        var lean = new Vector2(radius * Mathf.Lerp(-0.36f, 0.36f, Next(ref seed)) * fitX,
            radius * Mathf.Lerp(-0.36f, 0.36f, Next(ref seed)) * fitZ);
        if (layered) lean *= .38f;
        var crown = new Vector3(x + lean.X, baseY + columnHeight, z + lean.Y);
        System.Span<Vector3> foot = stackalloc Vector3[7];
        System.Span<Vector3> shoulder = stackalloc Vector3[7];
        System.Span<Vector3> cap = stackalloc Vector3[7];
        for (int i = 0; i < sides; i++)
        {
            float angle = (i + Mathf.Lerp(-0.22f, 0.22f, Next(ref seed))) * Mathf.Tau / sides;
            float reach = radius * Mathf.Lerp(0.68f, 1.08f, Next(ref seed));
            var rim = new Vector2(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach * stretch).Rotated(turn);
            rim = new Vector2(rim.X * fitX, rim.Y * fitZ);
            float fx = x + rim.X, fz = z + rim.Y;
            foot[i] = new Vector3(fx, Ground(terrain, fx, fz) - 0.025f, fz);
            float topY = crown.Y - columnHeight * Mathf.Lerp(0.02f, 0.20f, Next(ref seed));
            var shoulderOffset = rim.Lerp(lean, Mathf.Lerp(0.04f, 0.25f, Next(ref seed)));
            var capOffset = lean.Lerp(rim, Mathf.Clamp(inset * Mathf.Lerp(0.78f, 1.14f, Next(ref seed)), 0.12f, 0.87f));
            if (layered)
            {
                topY = crown.Y - columnHeight * (.10f + .035f * Mathf.Cos(angle));
                shoulderOffset = rim.Lerp(lean, .09f);
                capOffset = rim.Lerp(lean, .26f);
            }
            shoulder[i] = new Vector3(x + shoulderOffset.X, topY - columnHeight * (layered ? .32f : Mathf.Lerp(0.32f, 0.52f, Next(ref seed))), z + shoulderOffset.Y);
            cap[i] = new Vector3(x + capOffset.X, topY, z + capOffset.Y);
        }

        if (tier != SceneryTier.Full)
        {
            // Reuse the original seeded footprint and peak. Flat faces follow the terrain.
            var peak = tier == SceneryTier.Flat
                ? new Vector3(x, baseY + 0.055f, z) : crown;
            // Coarse tiers represent the snow cap in their existing four faces.
            Color coarse = stamp.SnowCoverage > 0f && appearance.Snow != null
                ? appearance.Snow.Apply(stone, stamp.SnowCoverage * .8f, 1f, snowVariation) : stone;
            for (int edge = 0; edge < 4; edge++)
            {
                var a = foot[edge * sides / 4];
                var b = foot[((edge + 1) * sides / 4) % sides];
                if (tier == SceneryTier.Flat)
                {
                    a.Y += 0.07f;
                    b.Y += 0.07f;
                }
                Triangle(surface, peak, a, b, coarse);
            }
            return;
        }

        var projected = new Vector2[sides * 3 + 1];
        for (int i = 0; i < sides; i++)
        {
            projected[i] = Project(foot[i]);
            projected[sides + i] = Project(shoulder[i]);
            projected[sides * 2 + i] = Project(cap[i]);
        }
        projected[^1] = Project(crown);
        Vector2[] outline = Geometry2D.ConvexHull(projected);
        if (outline.Length > 1 && outline[0] == outline[^1])
            System.Array.Resize(ref outline, outline.Length - 1);
        if (outline.Length >= 3)
        {
            var center = Vector2.Zero;
            foreach (var point in outline) center += point;
            GroundShadowMeshes.AppendSilhouette(shadows, outline, center / outline.Length, terrain, groundOffset: 0.035f);
        }

        Vector2 Project(Vector3 vertex) => new Vector2(vertex.X, vertex.Z) +
            GroundShadowMeshes.SceneryOffset(Mathf.Max(0f, vertex.Y - baseY));

        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Color wall = stone.Darkened(0.10f);
            Color bevel = stone.Darkened(0.04f);
            if (layered)
            {
                var lowerA = foot[i].Lerp(shoulder[i], .64f);
                var lowerB = foot[j].Lerp(shoulder[j], .64f);
                Triangle(surface, lowerA, foot[i], lowerB, wall);
                Triangle(surface, lowerB, foot[i], foot[j], wall);
                wall = stone.Lightened(.13f);
                Triangle(surface, shoulder[i], lowerA, shoulder[j], wall);
                Triangle(surface, shoulder[j], lowerA, lowerB, wall);
            }
            else
            {
                Triangle(surface, shoulder[i], foot[i], shoulder[j], wall);
                Triangle(surface, shoulder[j], foot[i], foot[j], wall);
            }
            SnowFace(surface, cap[i], shoulder[i], cap[j], bevel, stamp, snowVariation);
            SnowFace(surface, cap[j], shoulder[i], shoulder[j], bevel, stamp, snowVariation);
            SnowFace(surface, crown, cap[i], cap[j], stone.Lightened(Next(ref seed) * 0.10f), stamp, snowVariation);
        }
    }

    private static void AddLooseStones(SurfaceTool surface, RockStamp stamp)
    {
        var cell = stamp.Cell;
        var terrain = stamp.Terrain;
        var tint = stamp.Tint;
        uint snowSeed = CellSeed(cell) ^ 0x3A0CBE17u;
        uint seed = CellSeed(cell) ^ 0xA23B917Du;
        if (Next(ref seed) > 0.30f) return;
        float size = WorldPaint.CellSize;
        Vector2 center = ((Vector2)cell + Vector2.One * 0.5f) * size;
        float start = Next(ref seed) * Mathf.Tau;
        int count = 2 + Mathf.FloorToInt(Next(ref seed) * 4f);
        System.Span<Vector3> rim = stackalloc Vector3[5];
        for (int chip = 0; chip < count; chip++)
        {
            float angle = start + chip * 1.26f + Mathf.Lerp(-0.45f, 0.45f, Next(ref seed));
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size * Mathf.Lerp(0.16f, 0.47f, Next(ref seed));
            float radius = size * Mathf.Lerp(0.025f, 0.092f, Next(ref seed));
            float limit = size * 0.5f - radius * 1.1f;
            Vector2 point = center + new Vector2(Mathf.Clamp(offset.X, -limit, limit), Mathf.Clamp(offset.Y, -limit, limit));
            float ground = Ground(terrain, point.X, point.Y);
            var peak = new Vector3(point.X + radius * 0.15f, ground + radius * 0.85f, point.Y);
            Color stone = tint.Lightened(Next(ref seed) * 0.22f);
            for (int side = 0; side < rim.Length; side++)
            {
                float bearing = angle + side * Mathf.Tau / rim.Length;
                float reach = radius * Mathf.Lerp(0.71f, 1.1f, Next(ref seed));
                float x = point.X + Mathf.Cos(bearing) * reach, z = point.Y + Mathf.Sin(bearing) * reach;
                rim[side] = new Vector3(x, Ground(terrain, x, z) - 0.008f, z);
            }
            float snowVariation = stamp.SnowCoverage > 0f ? Next(ref snowSeed) : .5f;
            for (int side = 0; side < rim.Length; side++)
                SnowFace(surface, peak, rim[side], rim[(side + 1) % rim.Length], stone, stamp, snowVariation);
        }
    }

    private static float Ground(TerrainHeightField terrain, float x, float z) => terrain?.At(x, z) ?? 0f;

    private static uint CellSeed(Vector2I cell)
    {
        // Avalanche adjacent coordinates so neighbouring cells do not share visible patterns.
        uint seed = unchecked((uint)cell.X * 0x9e3779b1u ^ (uint)cell.Y * 0x85ebca77u);
        seed ^= seed >> 16;
        seed = unchecked(seed * 0x7feb352du);
        seed ^= seed >> 15;
        seed = unchecked(seed * 0x846ca68bu);
        return (seed ^ (seed >> 16)) | 1u;
    }

    private static float Next(ref uint seed)
    {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return (seed >> 8) * (1f / 16777216f);
    }

    // Providers call this for exposed crown/bevel faces only; side walls keep stone pigment.
    internal static void SnowFace(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Color stone,
        RockStamp stamp, float variation)
    {
        if (stamp.SnowCoverage > 0f && stamp.Appearance.Snow is { } snow)
        {
            // Use the magnitude of the vertical normal component for the existing winding convention.
            float upward = Mathf.Abs((c - a).Cross(b - a).Normalized().Y);
            stone = snow.Apply(stone, stamp.SnowCoverage, upward, variation);
        }
        Triangle(surface, a, b, c, stone);
    }

    private static void Triangle(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        surface.SetNormal((c - a).Cross(b - a).Normalized());
        surface.SetColor(color);
        surface.AddVertex(a);
        surface.AddVertex(b);
        surface.AddVertex(c);
    }
}
