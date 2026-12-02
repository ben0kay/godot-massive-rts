// Builds an indexed water surface with either industrial trim or a natural sand band.
using System.Collections.Generic;
using Godot;

namespace MassiveRts;

internal static class PaintedWaterMesh
{
    internal const float SurfaceOffset = 0.09f;
    private const string RimShaderPath = "res://WORLD/OBSTACLES/IndustrialWall.gdshader";
    private const float DepthFadeDistance = 3.5f;
    private const float Step = WorldPaintMeshBuilder.Step;
    private const string ShaderPath = "res://WORLD/WORLD_PAINT/PaintedWater.gdshader";

    public static Mesh Build(HashSet<Vector2I> cells, TerrainHeightField terrain, WorldPaintData data,
        HashSet<Vector2I> fullWater, System.Func<Vector2I, bool> shoreLand, IReadOnlyDictionary<Vector2I, float> basinLevels = null)
    {
        if (cells.Count == 0) return null;

        bool natural = data.BankStyle == WorldPaintData.WaterBankStyle.NaturalSandy;
        // Use a narrow bank for the opt-in lake mode, including channel fallback.
        float bankWidth = data.UsesNaturalLakeBasins ? Mathf.Min(data.NaturalShoreWidth, 1f) : data.NaturalShoreWidth;
        var shoreline = SampleShoreline(natural ? fullWater : cells,
            natural ? Mathf.Max(DepthFadeDistance, bankWidth + Step) : DepthFadeDistance);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        material.SetShaderParameter("water_color", data.WaterColor);
        material.SetShaderParameter("deep_water_color", data.DeepWaterColor);
        material.SetShaderParameter("shoreline_color", data.ShorelineColor);
        material.SetShaderParameter("shoreline_width", data.ShorelineWidth);
        material.SetShaderParameter("depth_fade_distance", DepthFadeDistance);
        material.SetShaderParameter("ripple_strength", data.RippleStrength);
        material.SetShaderParameter("ripple_speed", data.RippleSpeed);
        material.SetShaderParameter("natural_bank", natural);

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        var vertices = new Dictionary<(Vector2I Point, float? LakeLevel), int>();
        foreach (var cell in cells)
        {
            float? level = basinLevels != null && basinLevels.TryGetValue(cell, out float lakeLevel) ? lakeLevel : null;
            Vector2I corner = cell * 2;
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 2; col++)
            {
                var a = corner + new Vector2I(col, row);
                var b = a + Vector2I.Right;
                var c = a + Vector2I.Down;
                var d = c + Vector2I.Right;
                int ai = Vertex(a, level), bi = Vertex(b, level), ci = Vertex(c, level), di = Vertex(d, level);
                // Use the inward diagonal on convex corners to keep shore-distance shading continuous.
                if (Distance(a) + Distance(d) > Distance(b) + Distance(c))
                {
                    Triangle(ai, bi, di);
                    Triangle(ai, di, ci);
                }
                else
                {
                    Triangle(ai, bi, ci);
                    Triangle(bi, di, ci);
                }
            }
        }
        var mesh = surface.Commit();
        if (natural)
        {
            if (bankWidth > 0f)
                AddNaturalBank(mesh, shoreline, terrain, data, fullWater, shoreLand, bankWidth);
            return mesh;
        }
        surface.Clear();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var rimMaterial = new ShaderMaterial { Shader = GD.Load<Shader>(RimShaderPath) };
        rimMaterial.SetShaderParameter("basin_trim", true);
        surface.SetMaterial(rimMaterial);
        foreach (var cell in cells)
        {
            Vector2 corner = (Vector2)cell * WorldPaint.CellSize;
            float size = WorldPaint.CellSize;
            if (!cells.Contains(cell + Vector2I.Up))
                Rim(cell, corner, Vector2.Right, Vector2.Down);
            if (!cells.Contains(cell + Vector2I.Right))
                Rim(cell, corner + Vector2.Right * size, Vector2.Down, Vector2.Left);
            if (!cells.Contains(cell + Vector2I.Down))
                Rim(cell, corner + Vector2.One * size, Vector2.Left, Vector2.Up);
            if (!cells.Contains(cell + Vector2I.Left))
                Rim(cell, corner + Vector2.Down * size, Vector2.Up, Vector2.Right);
        }
        return surface.Commit(mesh);

        void Rim(Vector2I cell, Vector2 start, Vector2 run, Vector2 inward)
        {
            float width = Mathf.Clamp(data.ShorelineWidth * 0.26f, 0.14f, 0.36f);
            float height = 0.52f + data.BankHeight;
            int startMiter = Miter((Vector2I)(-run));
            int endMiter = Miter((Vector2I)run);
            for (int i = 0; i < 2; i++)
            {
                Vector2 a = start + run * (i * Step), b = a + run * Step;
                var outerA = Point(a, height - 0.075f);
                var outerB = Point(b, height - 0.075f);
                Vector2 insetA = inward + (i == 0 ? run * startMiter : Vector2.Zero);
                Vector2 insetB = inward - (i == 1 ? run * endMiter : Vector2.Zero);
                var capA = Point(a + insetA * 0.075f, height);
                var capB = Point(b + insetB * 0.075f, height);
                var innerA = Point(a + insetA * width, height);
                var innerB = Point(b + insetB * width, height);
                var footA = Point(a + insetA * width, SurfaceOffset - 0.02f);
                var footB = Point(b + insetB * width, SurfaceOffset - 0.02f);
                Vector3 normal = new(inward.X, 0f, inward.Y);
                Quad(Point(a, 0f), Point(b, 0f), outerA, outerB, -normal);
                Quad(outerA, outerB, capA, capB, (Vector3.Up - normal).Normalized());
                Quad(capA, capB, innerA, innerB, Vector3.Up);
                Quad(innerA, innerB, footA, footB, normal, light: true);
            }

            // Adjacent bands meet on a diagonal at convex and concave corners.
            int Miter(Vector2I along)
            {
                if (!cells.Contains(cell + along)) return 1;
                return cells.Contains(cell + along - (Vector2I)inward) ? -1 : 0;
            }
        }

        Vector3 Point(Vector2 point, float height) =>
            new(point.X, (terrain?.At(point.X, point.Y) ?? 0f) + height, point.Y);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, bool light = false)
        {
            RimVertex(a, new Vector2(0f, 1f));
            RimVertex(b, new Vector2(0f, 1f));
            RimVertex(c, Vector2.Zero);
            RimVertex(b, new Vector2(0f, 1f));
            RimVertex(d, Vector2.Zero);
            RimVertex(c, Vector2.Zero);

            void RimVertex(Vector3 point, Vector2 uv)
            {
                surface.SetNormal(normal);
                surface.SetUV(new Vector2(light ? 1f : 0f, uv.Y));
                surface.AddVertex(point);
            }
        }

        float Distance(Vector2I point) => shoreline.TryGetValue(point, out float squared)
            ? Mathf.Sqrt(squared) * Step : DepthFadeDistance;

        int Vertex(Vector2I point, float? lakeLevel)
        {
            var key = (point, lakeLevel);
            if (vertices.TryGetValue(key, out int index)) return index;
            float distance = Distance(point);
            float x = point.X * Step, z = point.Y * Step;
            float bed = terrain?.At(x, z) ?? 0f;
            float y = lakeLevel ?? (bed + SurfaceOffset);
            surface.SetUV(new Vector2(distance, lakeLevel.HasValue ? y - bed : 0f));
            surface.SetUV2(new Vector2(lakeLevel.HasValue ? 1f : 0f, 0f));
            surface.AddVertex(new Vector3(x, y, z));
            index = vertices.Count;
            vertices.Add(key, index);
            return index;
        }

        void Triangle(int a, int b, int c)
        {
            surface.AddIndex(a);
            surface.AddIndex(b);
            surface.AddIndex(c);
        }
    }

    // One bounded terrain-following surface, outside the actual water mask.
    // The original footprint (before bridge openings) prevents false sand bars.
    private static void AddNaturalBank(ArrayMesh mesh, Dictionary<Vector2I, float> distances,
        TerrainHeightField terrain, WorldPaintData data, HashSet<Vector2I> water,
        System.Func<Vector2I, bool> shoreLand, float width)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/WORLD_PAINT/NaturalShore.gdshader"),
            RenderPriority = -12
        };
        var floor = GD.Load<ShaderMaterial>("res://WORLD/WORLD_PAINT/ForestFloor.tres");
        material.SetShaderParameter("ground_detail", floor.GetShaderParameter("ground_detail"));
        material.SetShaderParameter("shore_width", width);
        material.SetShaderParameter("shore_blend", data.NaturalShoreBlend);
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        var squares = new HashSet<Vector2I>();
        float radiusSquared = width * width / (Step * Step);
        foreach (var entry in distances)
        {
            if (entry.Value >= radiusSquared) continue;
            var point = entry.Key;
            squares.Add(point);
            squares.Add(point + Vector2I.Left);
            squares.Add(point + Vector2I.Up);
            squares.Add(point - Vector2I.One);
        }
        var indices = new Dictionary<Vector2I, int>();
        bool any = false;
        foreach (var corner in squares)
        {
            var cell = new Vector2I(Mathf.FloorToInt((corner.X + .5f) * Step / WorldPaint.CellSize),
                Mathf.FloorToInt((corner.Y + .5f) * Step / WorldPaint.CellSize));
            if (water.Contains(cell) || !shoreLand(cell)) continue;
            var b = corner + Vector2I.Right;
            var c = corner + Vector2I.Down;
            var d = corner + Vector2I.One;
            var sa = Sample(corner);
            var sb = Sample(b);
            var sc = Sample(c);
            var sd = Sample(d);
            // Do not stretch a sand overlay between a cliff top and its base.
            if (sa.Plateau == sb.Plateau && sa.Plateau == sc.Plateau)
                Face(corner, b, c, sa.Height, sb.Height, sc.Height);
            if (sb.Plateau == sd.Plateau && sb.Plateau == sc.Plateau)
                Face(b, d, c, sb.Height, sd.Height, sc.Height);
        }
        if (any) surface.Commit(mesh);

        (float Height, int Plateau) Sample(Vector2I point) =>
            terrain?.SampleGroundCover((Vector2)point * Step) ?? (0f, -1);

        void Face(Vector2I a, Vector2I b, Vector2I c, float ha, float hb, float hc)
        {
            surface.AddIndex(Vertex(a, ha));
            surface.AddIndex(Vertex(b, hb));
            surface.AddIndex(Vertex(c, hc));
            any = true;
        }

        int Vertex(Vector2I point, float height)
        {
            if (indices.TryGetValue(point, out int index)) return index;
            surface.SetUV(new Vector2(ShoreDistance(distances, point, width + Step), 0f));
            surface.AddVertex(new Vector3(point.X * Step, height + .035f, point.Y * Step));
            index = indices.Count;
            indices.Add(point, index);
            return index;
        }
    }

    internal static float ShoreDistance(Dictionary<Vector2I, float> distances, Vector2I point, float fallback) =>
        distances.TryGetValue(point, out float squared) ? Mathf.Sqrt(squared) * Step : fallback;

    internal static Dictionary<Vector2I, float> SampleShoreline(HashSet<Vector2I> cells, float distance)
    {
        var distances = new Dictionary<Vector2I, float>();
        float fade = distance / Step;
        int reach = Mathf.CeilToInt(fade);
        foreach (var cell in cells)
        {
            Vector2I corner = cell * 2;
            Vector2I east = corner + Vector2I.Right * 2, south = corner + Vector2I.Down * 2;
            Vector2I opposite = east + Vector2I.Down * 2;
            if (!cells.Contains(cell + Vector2I.Up)) SampleEdge(corner, east);
            if (!cells.Contains(cell + Vector2I.Right)) SampleEdge(east, opposite);
            if (!cells.Contains(cell + Vector2I.Down)) SampleEdge(south, opposite);
            if (!cells.Contains(cell + Vector2I.Left)) SampleEdge(corner, south);
        }
        return distances;

        void SampleEdge(Vector2I start, Vector2I end)
        {
            for (int z = start.Y - reach; z <= end.Y + reach; z++)
            for (int x = start.X - reach; x <= end.X + reach; x++)
            {
                int dx = x - Mathf.Clamp(x, start.X, end.X);
                int dz = z - Mathf.Clamp(z, start.Y, end.Y);
                float squared = dx * dx + dz * dz;
                if (squared >= fade * fade) continue;
                var point = new Vector2I(x, z);
                if (!distances.TryGetValue(point, out float previous) || squared < previous)
                    distances[point] = squared;
            }
        }
    }
}
