// Authors the slender silver-birch crown, marked white bark and four shared mesh tiers.
using Godot;

namespace MassiveRts;

internal static class BirchTreeMesh
{
    // Deep, earthy seasonal pigments; neutral crown material controls overall brightness.
    internal static readonly FoliagePalette Palette = new(new("#668a32"), new("#819b3d"), .94f, 1.02f,
        new FoliageStop[]
        {
            new(0f, "Lime yellow", new("#a2b141")),
            new(.36f, "Golden yellow", new("#ba932b")),
            new(.72f, "Honey gold", new("#b88c28")),
            new(1f, "Ochre", new("#a37a27"))
        });

    private static readonly (Vector3 Center, Vector3 Size)[] Full =
    {
        (new(-.28f, .03f, -.10f), new(.43f, .30f, .38f)),
        (new(.29f, .10f, .11f), new(.39f, .32f, .36f)),
        (new(.04f, .32f, -.23f), new(.40f, .34f, .37f)),
        (new(-.18f, .46f, .14f), new(.34f, .31f, .32f)),
        (new(.20f, .57f, .12f), new(.31f, .29f, .29f)),
        (new(-.04f, .78f, -.03f), new(.26f, .29f, .25f)),
        (new(.02f, -.12f, .28f), new(.36f, .26f, .35f))
    };

    // =========================================================
    internal static Mesh Build(int lod)
    {
        using var leaves = new SurfaceTool();
        leaves.Begin(Mesh.PrimitiveType.Triangles);
        // Birch's lighter seasonal palette needs a slightly deeper neutral crown pigment.
        leaves.SetMaterial(ForestCover.TreeMaterial(new Color("#a8a8a8"), foliage: true, oak: true, finish: SurfaceFinish.MatteFoliage));
        if (lod == 0)
        {
            for (int i = 0; i < Full.Length; i++)
                Lobe(leaves, Full[i].Center, Full[i].Size, 6, i * 1.37f);
        }
        else if (lod == 1)
        {
            Lobe(leaves, new(-.18f, .10f, .04f), new(.53f, .42f, .46f), 5, .5f);
            Lobe(leaves, new(.20f, .35f, -.04f), new(.45f, .43f, .43f), 5, 2f);
            Lobe(leaves, new(-.04f, .69f, .04f), new(.33f, .38f, .34f), 5, 3.7f);
        }
        else if (lod == 2)
            Lobe(leaves, new(0f, .38f, 0f), new(.69f, .70f, .58f), 5, .8f);
        else
            Lobe(leaves, new(0f, .38f, 0f), new(.69f, .055f, .58f), 6, .8f);

        var mesh = leaves.Commit();
        if (lod > 1) return mesh;

        // Branches share one wood surface and remain neutral when autumn tint changes.
        using var wood = new SurfaceTool();
        wood.Begin(Mesh.PrimitiveType.Triangles);
        wood.SetMaterial(ForestCover.TreeMaterial(new Color("#aaa597"), wood: true, finish: SurfaceFinish.WoodBark));
        var branch = new CylinderMesh { TopRadius = .012f, BottomRadius = .042f,
            Height = 1f, RadialSegments = lod == 0 ? 5 : 4, Rings = 0 };
        AddBranch(new(0f, -.22f, 0f), new(-.04f, .79f, -.03f));
        int count = lod == 0 ? Full.Length : 3;
        for (int i = 0; i < count; i++)
        {
            var target = Full[lod == 0 ? i : i * 2].Center;
            AddBranch(new(0f, Mathf.Max(-.22f, target.Y - .35f), 0f), target);
        }
        return wood.Commit(mesh);

        void AddBranch(Vector3 start, Vector3 end)
        {
            var delta = end - start;
            var basis = new Basis(new Quaternion(Vector3.Up, delta.Normalized())) *
                Basis.FromScale(new Vector3(1f, delta.Length(), 1f));
            wood.AppendFrom(branch, 0, new Transform3D(basis, (start + end) * .5f));
        }
    }

    // =========================================================
    // Two irregular rings and two tips give each foliage clump a faceted, airy silhouette.
    private static void Lobe(SurfaceTool surface, Vector3 center, Vector3 size, int sides, float phase)
    {
        var low = new Vector3[sides];
        var high = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = Mathf.Tau * i / sides + phase;
            float r = 1f + .08f * Mathf.Sin(i * 2.7f + phase);
            low[i] = center + new Vector3(Mathf.Cos(a) * .89f * r, -.33f + .08f * Mathf.Sin(i + phase),
                Mathf.Sin(a) * .89f * r) * size;
            a += .24f;
            high[i] = center + new Vector3(Mathf.Cos(a) * .84f / r, .40f + .07f * Mathf.Cos(i * 2f + phase),
                Mathf.Sin(a) * .84f / r) * size;
        }
        var bottom = center + new Vector3(-.11f, -.92f, .08f) * size;
        var top = center + new Vector3(.13f, 1f, -.09f) * size;
        int face = 0;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Add(bottom, low[i], low[next]);
            Add(low[i], high[i], low[next]);
            Add(low[next], high[i], high[next]);
            Add(top, high[next], high[i]);
        }

        void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            var middle = (a + b + c) / 3f;
            float height = Mathf.Clamp((middle.Y + .4f) / 1.5f, 0f, 1f);
            float shade = Mathf.Clamp(.83f + .14f * height + .045f * Mathf.Sin(phase + face++ * 2.39f), .76f, 1f);
            Triangle(surface, a, b, c, middle - center, new Color(shade, shade, shade, 1f));
        }
    }

    // =========================================================
    // Bark marks are baked into the same opaque-colour surface, without textures or extra batches.
    // The trunk stays centered on Y=0 with its foot at -0.5 for the shared fall pivot.
    internal static Mesh BuildTrunk(int lod)
    {
        if (lod == 3) return null;
        using var bark = new SurfaceTool();
        bark.Begin(Mesh.PrimitiveType.Triangles);
        bark.SetMaterial(ForestCover.TreeMaterial(Colors.White, finish: SurfaceFinish.WoodBark));
        int sides = lod == 0 ? 6 : lod == 1 ? 5 : 4;
        float[] levels = lod == 0
            ? new[] { -.5f, -.40f, -.35f, -.23f, -.18f, -.02f, .025f, .19f, .235f, .38f, .42f, .5f }
            : lod == 1 ? new[] { -.5f, -.24f, -.17f, .16f, .23f, .5f }
            : new[] { -.5f, .5f };
        var white = new Color("#b5b1a4");
        var dark = new Color("#49433d");
        for (int level = 0; level < levels.Length - 1; level++)
        {
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                var a = Rim(levels[level], i);
                var b = Rim(levels[level], next);
                var c = Rim(levels[level + 1], i);
                var d = Rim(levels[level + 1], next);
                float angle = Mathf.Tau * (i + .5f) / sides;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bool thinBand = levels[level + 1] - levels[level] < .085f;
                bool mark = thinBand && (i + level * 2) % sides < (lod == 0 ? 3 : 2);
                var tint = mark ? dark : white.Lerp(new Color("#a49f91"), .08f * (i % 3));
                Triangle(bark, a, b, c, outward, tint);
                Triangle(bark, b, d, c, outward, tint);
            }
        }
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Triangle(bark, new(0f, -.5f, 0f), Rim(-.5f, i), Rim(-.5f, next), Vector3.Down, dark);
            Triangle(bark, new(0f, .5f, 0f), Rim(.5f, i), Rim(.5f, next), Vector3.Up, white);
        }
        return bark.Commit();

        Vector3 Rim(float y, int side)
        {
            float angle = Mathf.Tau * side / sides;
            float r = Mathf.Lerp(.18f, .095f, y + .5f);
            return new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
        }
    }

    // =========================================================
    private static void Triangle(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color tint)
    {
        var normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0f)
        {
            (b, c) = (c, b);
            normal = -normal;
        }
        Vertex(a); Vertex(b); Vertex(c);

        void Vertex(Vector3 point)
        {
            surface.SetNormal(normal);
            surface.SetColor(tint);
            surface.SetUV(Vector2.Zero);
            surface.AddVertex(point);
        }
    }
}
