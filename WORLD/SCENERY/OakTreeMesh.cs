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

    internal static Mesh Build(int lod)
    {
        using var foliage = new SurfaceTool();
        foliage.Begin(Mesh.PrimitiveType.Triangles);
        foliage.SetMaterial(ForestCover.TreeMaterial(Colors.White, foliage: true, oak: true));
        var cluster = new SphereMesh { RadialSegments = lod == 0 ? 8 : 6, Rings = lod == 0 ? 3 : 2, Height = 2f, Radius = 1f };
        if (lod == 0)
            foreach (var (position, scale) in Clusters) AddCluster(position, scale);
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
            var end = Clusters[i].Position;
            var direction = end - start;
            var basis = new Basis(new Quaternion(Vector3.Up, direction.Normalized())) *
                Basis.FromScale(new Vector3(1, direction.Length(), 1));
            wood.AppendFrom(branch, 0, new Transform3D(basis, (start + end) * .5f));
        }
        return wood.Commit(mesh);

        void AddCluster(Vector3 position, Vector3 scale) =>
            foliage.AppendFrom(cluster, 0, new Transform3D(Basis.FromScale(scale), position));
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
