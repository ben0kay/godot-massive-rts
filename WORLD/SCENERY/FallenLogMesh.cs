// Builds the shared faceted log and its simplified mid-distance silhouette.
using Godot;

namespace MassiveRts;

internal static class FallenLogMesh
{
    private static readonly Mesh[] Meshes = new Mesh[2];
    private static ShaderMaterial material;

    internal static Mesh Get(int lod)
    {
        int tier = Mathf.Clamp(lod, 0, 1);
        return Meshes[tier] ??= Build(tier);
    }

    private static Mesh Build(int tier)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        material ??= BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.WoodBark);
        surface.SetMaterial(material);
        Tube(new(-1.13f, .25f, -.03f), new(1.16f, .21f, .05f), .25f, .17f, tier == 0 ? 8 : 5);
        Tube(new(-.35f, .32f, .07f), new(.11f, .49f, .42f), .10f, .042f, 5);
        if (tier == 0) Tube(new(.47f, .29f, -.03f), new(.74f, .48f, -.32f), .084f, .032f, 5);
        return surface.Commit();

        void Tube(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides)
        {
            var axis = (to - from).Normalized();
            var up = Vector3.Up.Slide(axis).Normalized();
            var side = axis.Cross(up);
            for (int i = 0; i < sides; i++)
            {
                var first = Ring(i);
                var next = Ring(i + 1);
                var a = from + first * fromRadius;
                var b = from + next * fromRadius;
                var c = to + first * toRadius;
                var d = to + next * toRadius;
                var bark = (first.Y + next.Y) * .5f > .45f
                    ? new Color(.55f, .61f, .36f) : new Color(.57f + i % 3 * .055f, .47f, .38f);
                Triangle(a, b, c, bark);
                Triangle(b, d, c, bark);
                Triangle(from, b, a, new Color(.88f, .76f, .57f));
                Triangle(to, c, d, new Color(.77f, .66f, .49f));
            }

            Vector3 Ring(int i)
            {
                float angle = i * Mathf.Tau / sides;
                return up * Mathf.Cos(angle) + side * Mathf.Sin(angle);
            }
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            surface.SetColor(color);
            surface.SetNormal((b - a).Cross(c - a).Normalized());
            surface.AddVertex(a);
            surface.AddVertex(b);
            surface.AddVertex(c);
        }
    }
}
