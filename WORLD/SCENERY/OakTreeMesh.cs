// Builds the shared oak crown and supporting wood for each forest LOD.
using Godot;

namespace MassiveRts;

internal static class OakTreeMesh
{
    private static readonly (Vector3 Position, Vector3 Scale)[] Clusters =
    {
        (new(-.38f, .12f, -.10f), new(.70f, .62f, .66f)),
        (new(.35f, .18f, .13f), new(.69f, .66f, .67f)),
        (new(.04f, .42f, -.14f), new(.75f, .66f, .66f)),
        (new(-.12f, .09f, .39f), new(.63f, .54f, .61f)),
        (new(.20f, .07f, -.42f), new(.62f, .55f, .60f)),
        (new(-.30f, .39f, .13f), new(.54f, .56f, .54f))
    };

    // LOD0 uses a broad, asymmetric crown with deliberately separated foliage lobes.
    // Keep the existing simplified branch anchors and lower-tier meshes unchanged.
    private static readonly (Vector3 Position, Vector3 Scale)[] FullClusters =
    {
        (new(-.46f, .09f, -.13f), new(.59f, .48f, .54f)),
        (new(.44f, .13f, .15f), new(.61f, .51f, .54f)),
        (new(.03f, .49f, -.12f), new(.65f, .55f, .61f)),
        (new(-.14f, .02f, .46f), new(.57f, .43f, .55f)),
        (new(.22f, .16f, -.43f), new(.56f, .48f, .57f)),
        (new(-.37f, .37f, .18f), new(.50f, .46f, .46f))
    };

    // =========================================================
    internal static Mesh Build(int lod)
    {
        using var foliage = new SurfaceTool();
        foliage.Begin(Mesh.PrimitiveType.Triangles);
        foliage.SetMaterial(ForestCover.TreeMaterial(Colors.White, foliage: true, oak: true));
        var cluster = new SphereMesh { RadialSegments = 6, Rings = 2, Height = 2f, Radius = 1f };
        if (lod == 0)
        {
            for (int i = 0; i < FullClusters.Length; i++)
                AddFacetedCluster(foliage, FullClusters[i].Position, FullClusters[i].Scale, i);
        }
        else if (lod == 1)
        {
            AddCluster(new(-.34f, .15f, -.13f), new(.76f, .66f, .83f));
            AddCluster(new(.35f, .18f, .12f), new(.76f, .64f, .83f));
            AddCluster(new(.03f, .43f, -.05f), new(.77f, .65f, .73f));
        }
        else AddCluster(new(.02f, .22f, -.03f), new(1.02f, lod == 3 ? .12f : .71f, .96f));

        var mesh = foliage.Commit();
        if (lod > 1) return mesh;
        using var wood = new SurfaceTool();
        wood.Begin(Mesh.PrimitiveType.Triangles);
        wood.SetMaterial(ForestCover.TreeMaterial(new Color("#68503b"), oak: true, wood: true));
        var branch = new CylinderMesh { TopRadius = .035f, BottomRadius = .081f, Height = 1f, RadialSegments = 5, Rings = 0 };
        int branches = lod == 0 ? 4 : 2;
        for (int i = 0; i < branches; i++)
        {
            var start = new Vector3(0, -.69f, 0);
            var end = (lod == 0 ? FullClusters[i] : Clusters[i]).Position;
            var direction = end - start;
            var basis = new Basis(new Quaternion(Vector3.Up, direction.Normalized())) *
                Basis.FromScale(new Vector3(1, direction.Length(), 1));
            wood.AppendFrom(branch, 0, new Transform3D(basis, (start + end) * .5f));
        }
        return wood.Commit(mesh);

        void AddCluster(Vector3 position, Vector3 scale) =>
            foliage.AppendFrom(cluster, 0, new Transform3D(Basis.FromScale(scale), position));
    }

    // =========================================================
    // A compact closed irregular hull: three staggered rings and two caps.
    // Each triangle gets a flat outward normal and a muted, opaque vertex tint.
    // Instance RGB still carries the seasonal palette; instance alpha is reserved for fading.
    private static void AddFacetedCluster(SurfaceTool surface, Vector3 center, Vector3 scale, int clusterIndex)
    {
        const int sides = 7;
        var rings = new Vector3[3, sides];
        float phase = clusterIndex * 1.19f;
        float[] heights = { -.60f, .04f, .53f };
        float[] radii = { .70f, .96f, .73f };
        for (int ring = 0; ring < 3; ring++)
        {
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.Tau / sides + phase + ring * .24f;
                float irregular = 1f + .07f * Mathf.Sin(side * 2.31f + ring * 1.73f + phase);
                float radius = radii[ring] * irregular;
                float y = heights[ring] + .075f * Mathf.Sin(side * 1.91f + phase + ring);
                var p = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                rings[ring, side] = center + p * scale;
            }
        }

        var bottom = center + new Vector3(-.08f, -.91f, .09f) * scale;
        var top = center + new Vector3(.12f * Mathf.Sin(phase), .94f, .10f * Mathf.Cos(phase)) * scale;
        int faceIndex = 0;
        for (int side = 0; side < sides; side++)
        {
            int next = (side + 1) % sides;
            Face(bottom, rings[0, side], rings[0, next]);
            for (int ring = 0; ring < 2; ring++)
            {
                Face(rings[ring, side], rings[ring + 1, side], rings[ring, next]);
                Face(rings[ring, next], rings[ring + 1, side], rings[ring + 1, next]);
            }
            Face(top, rings[2, next], rings[2, side]);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var midpoint = (a + b + c) / 3f;
            // Godot uses clockwise front faces.
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(midpoint - center) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            float height = Mathf.Clamp((midpoint.Y + .55f) / 1.60f, 0f, 1f);
            float clusterShade = .035f * Mathf.Sin(phase + 1.1f);
            float faceShade = .045f * Mathf.Sin(faceIndex++ * 2.39f + phase);
            float shade = Mathf.Clamp(.80f + height * .19f + clusterShade + faceShade, .73f, 1f);
            var tint = new Color(shade, shade, shade, 1f);
            Vertex(a);
            Vertex(b);
            Vertex(c);

            void Vertex(Vector3 p)
            {
                surface.SetNormal(normal);
                surface.SetColor(tint);
                surface.SetUV(Vector2.Zero);
                surface.AddVertex(p);
            }
        }
    }
}

internal readonly record struct OakFoliage(float Coverage, float Progression, float Variation)
{
    internal static readonly Color Green = new("#54743c"), Yellow = new("#c6a447"),
        Amber = new("#bd7638"), Orange = new("#ae5430"), Red = new("#8d3730");

    private static readonly Color WarmGreen = new("#6f8240");

    internal Color Sample(uint seed)
    {
        float brightness = Mathf.Lerp(.89f, 1.12f, Sample01(seed ^ 0xE32A1B67u));
        var color = Green.Lerp(WarmGreen, Sample01(seed ^ 0x94D049BBu));
        if (Sample01(seed ^ 0xAC5A29D7u) < Mathf.Clamp(Coverage, 0f, 1f))
        {
            float spread = Mathf.Clamp(Variation, 0f, 1f);
            float phase = Mathf.Clamp(Progression + (Sample01(seed ^ 0xD1B54A35u) * 2f - 1f) * spread, 0f, 1f);
            color = phase < .33f ? Yellow.Lerp(Amber, phase / .33f) :
                phase < .67f ? Amber.Lerp(Orange, (phase - .33f) / .34f) : Orange.Lerp(Red, (phase - .67f) / .33f);
        }
        return new Color(color.R * brightness, color.G * brightness, color.B * brightness);
    }

    private static float Sample01(uint seed)
    {
        seed = unchecked((seed ^ (seed >> 16)) * 0x7FEB352Du);
        seed = unchecked((seed ^ (seed >> 15)) * 0x846CA68Bu);
        return ((seed ^ (seed >> 16)) >> 8) / 16777216f;
    }
}
