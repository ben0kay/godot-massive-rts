// Bakes a small terrain-following target reticle and actual +X flyover route per support call.
using Godot;

namespace MassiveRts;

internal static class SupportTargetMesh
{
    internal static Mesh Build(Vector3 target, float boundary, float radius, TerrainHeightField terrain, bool strike)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        Color tint = strike ? new Color(1f, .61f, .27f) : Colors.White.Lerp(Factions.Color(Factions.Blue), .55f);
        Vector3 Ground(Vector2 p) => new(p.X, (terrain?.At(p.X, p.Y) ?? target.Y) + .14f, p.Y);
        Vector2 center = new(target.X, target.Z);
        void Vertex(Vector2 p, Vector2 uv, float alpha)
        {
            surface.SetUV(uv);
            surface.SetColor(new Color(tint, alpha));
            surface.AddVertex(Ground(p));
        }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, float alpha)
        {
            Vertex(a, ua, alpha); Vertex(b, ub, alpha); Vertex(c, uc, alpha);
            Vertex(a, ua, alpha); Vertex(c, uc, alpha); Vertex(d, ud, alpha);
        }
        void Stroke(Vector2 from, Vector2 to, float width, float alpha)
        {
            Vector2 side = (to - from).Orthogonal().Normalized() * (width * .5f);
            Vector2 tag = new(-1f, .5f);
            Quad(from - side, to - side, to + side, from + side, tag, tag, tag, tag, alpha);
        }
        Vector2 Radial(float angle, float r) => center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        const int segments = 96;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.Tau / segments, b = (i + 1) * Mathf.Tau / segments;
            Stroke(Radial(a, radius), Radial(b, radius), .30f, .78f);
            if (i % 8 < 5) Stroke(Radial(a, radius * .83f), Radial(b, radius * .83f), .17f, .46f);
            if (i % 12 == 0) Stroke(Radial(a, radius * .91f), Radial(a, radius * 1.07f), .26f, .75f);
            if (i % 24 < 5) Stroke(Radial(a, radius * .27f), Radial(b, radius * .27f), .22f, .68f);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Stroke(center + Vector2.Right * (side * radius * .09f), center + Vector2.Right * (side * radius * .22f), .24f, .85f);
            Stroke(center + Vector2.Down * (side * radius * .09f), center + Vector2.Down * (side * radius * .22f), .24f, .85f);
        }
        // Route is the real straight west-to-east flight. Bounded segments
        // sample terrain once on confirmation, rather than every battle tick.
        float start = -boundary, end = boundary;
        int pieces = Mathf.Clamp(Mathf.CeilToInt((end - start) / 3f), 1, 512);
        for (int i = 0; i < pieces; i++)
        {
            float x0 = Mathf.Lerp(start, end, i / (float)pieces);
            float x1 = Mathf.Lerp(start, end, (i + 1f) / pieces);
            float u0 = x0 - start, u1 = x1 - start;
            const float half = 1.05f;
            Quad(new(x0, target.Z - half), new(x1, target.Z - half),
                new(x1, target.Z + half), new(x0, target.Z + half),
                new(u0, 0f), new(u1, 0f), new(u1, 1f), new(u0, 1f), .52f);
        }
        return surface.Commit();
    }
}
