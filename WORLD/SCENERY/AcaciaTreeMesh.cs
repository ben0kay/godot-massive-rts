// Builds the acacia's flattened umbrella crown and branching wood for shared forest LODs.
using Godot;

namespace MassiveRts;

internal static class AcaciaTreeMesh
{
    internal static readonly FoliagePalette Palette = new(new("#4d6032"), new("#70794a"), .90f, 1.04f);
    private static readonly (Vector3 Center, Vector3 Size)[] Clusters =
    {
        (new(-.52f, .17f, -.07f), new(.60f, .22f, .48f)),
        (new(.47f, .20f, .13f), new(.65f, .23f, .48f)),
        (new(.04f, .30f, -.21f), new(.63f, .24f, .52f)),
        (new(-.16f, .12f, .46f), new(.56f, .19f, .43f)),
        (new(.32f, .16f, -.47f), new(.52f, .20f, .40f)),
        (new(-.45f, .30f, -.34f), new(.42f, .19f, .37f))
    };

    // =========================================================
    internal static Mesh Build(int lod)
    {
        using var leaves = new SurfaceTool();
        leaves.Begin(Mesh.PrimitiveType.Triangles);
        leaves.SetMaterial(ForestCover.TreeMaterial(new Color("#b0b0b0"),
            foliage: true, oak: true, finish: SurfaceFinish.MatteFoliage));
        if (lod == 0)
        {
            for (int i = 0; i < Clusters.Length; i++)
                Lobe(leaves, Clusters[i].Center, Clusters[i].Size, 7, i * 1.37f);
        }
        else if (lod == 1)
        {
            Lobe(leaves, new(-.40f, .18f, .10f), new(.71f, .25f, .66f), 6, .3f);
            Lobe(leaves, new(.42f, .20f, .02f), new(.72f, .25f, .66f), 6, 1.9f);
            Lobe(leaves, new(-.04f, .29f, -.36f), new(.70f, .24f, .49f), 6, 3.5f);
        }
        else
            Lobe(leaves, new(.01f, .21f, -.02f), new(1.13f, lod == 3 ? .055f : .27f, .91f), 6, .5f);
        var mesh = leaves.Commit();
        if (lod > 1) return mesh;

        using var wood = new SurfaceTool();
        wood.Begin(Mesh.PrimitiveType.Triangles);
        wood.SetMaterial(ForestCover.TreeMaterial(new Color("#79604a"), wood: true, finish: SurfaceFinish.WoodBark));
        var branch = new CylinderMesh { TopRadius = .022f, BottomRadius = .071f,
            Height = 1f, RadialSegments = lod == 0 ? 5 : 4, Rings = 0 };
        var root = new Vector3(0f, -.32f, 0f);
        var left = new Vector3(-.30f, -.12f, -.04f);
        var right = new Vector3(.29f, -.10f, .04f);
        AddBranch(root, left);
        AddBranch(root, right);
        AddBranch(left, Clusters[0].Center);
        AddBranch(right, Clusters[1].Center);
        AddBranch(root, Clusters[2].Center);
        if (lod == 0)
        {
            AddBranch(left, Clusters[3].Center);
            AddBranch(right, Clusters[4].Center);
            AddBranch(left, Clusters[5].Center);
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
    // Closed shallow irregular foliage hull, with flat normals and baked tones.
    private static void Lobe(SurfaceTool surface, Vector3 center, Vector3 size, int sides, float phase)
    {
        var low = new Vector3[sides];
        var high = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float angle = Mathf.Tau * i / sides + phase;
            float radius = 1f + .07f * Mathf.Sin(i * 2.37f + phase);
            low[i] = center + new Vector3(Mathf.Cos(angle) * radius, -.32f + .07f * Mathf.Sin(i + phase),
                Mathf.Sin(angle) * radius) * size;
            high[i] = center + new Vector3(Mathf.Cos(angle + .13f) * .83f / radius,
                .49f + .07f * Mathf.Cos(i * 1.8f + phase), Mathf.Sin(angle + .13f) * .83f / radius) * size;
        }
        var bottom = center + new Vector3(-.06f, -.85f, .03f) * size;
        var top = center + new Vector3(.10f, .82f, -.08f) * size;
        int faceIndex = 0;
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Face(bottom, low[i], low[next]);
            Face(low[i], high[i], low[next]);
            Face(low[next], high[i], high[next]);
            Face(top, high[next], high[i]);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var middle = (a + b + c) / 3f;
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(middle - center) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            float shade = Mathf.Clamp(.88f + .07f * normal.Y +
                .035f * Mathf.Sin(faceIndex++ * 2.39f + phase), .76f, 1f);
            var color = new Color(shade, shade, shade, 1f);
            Vertex(a); Vertex(b); Vertex(c);

            void Vertex(Vector3 point)
            {
                surface.SetNormal(normal);
                surface.SetColor(color);
                surface.SetUV(Vector2.Zero);
                surface.AddVertex(point);
            }
        }
    }

    // =========================================================
    internal static Mesh BuildTrunk(int lod)
    {
        if (lod == 3) return null;
        return new CylinderMesh
        {
            TopRadius = .084f, BottomRadius = .145f, Height = 1f,
            RadialSegments = lod == 0 ? 6 : lod == 1 ? 5 : 4, Rings = 0,
            Material = ForestCover.TreeMaterial(new Color("#79604a"), finish: SurfaceFinish.WoodBark)
        };
    }
}
