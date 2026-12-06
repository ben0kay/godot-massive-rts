// Shared angular plant, stone and branch geometry for decorative paint batches.
using Godot;

namespace MassiveRts;

internal static class UndergrowthMeshes
{
    internal static readonly string[] Presets = { "Grassland", "Rocky", "Marsh" };
    internal enum Shape { Grass, Fern, Scrub, Stone, Twig, Reeds, Cattail, WoodlandFern, LowShrub, LowShrubSimplified, Saguaro, SaguaroSimplified }
    internal const int ShapeCount = 12;
    private static Mesh[] meshes;
    private static readonly ShaderMaterial[] Materials = new ShaderMaterial[(int)SurfaceFinish.NaturalStone + 1];

    internal static Mesh Get(Shape shape)
    {
        meshes ??= new Mesh[ShapeCount];
        return meshes[(int)shape] ??= Build(shape);
    }

    private static Mesh Build(Shape shape)
    {
        var finish = shape switch
        {
            Shape.Stone => SurfaceFinish.NaturalStone,
            Shape.Twig => SurfaceFinish.WoodBark,
            _ => SurfaceFinish.MatteFoliage
        };
        var material = Materials[(int)finish] ??= BattlefieldLighting.CreateDecorativeSurface(finish);
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);

        // Godot front faces are clockwise. Closed hulls supply an outward direction;
        // thin leaves remain double-sided and keep their authored fold normals.
        void Triangle(Vector3 a, Vector3 b, Vector3 c, float shade, Vector3? outward = null)
        {
            var normal = (c - a).Cross(b - a);
            if (normal.LengthSquared() < .0000000001f) return;
            normal = normal.Normalized();
            if (outward.HasValue && normal.Dot(outward.Value) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            var color = new Color(shade, shade, shade, 1f);
            Vertex(a); Vertex(b); Vertex(c);

            void Vertex(Vector3 point)
            {
                surface.SetNormal(normal);
                surface.SetColor(color);
                surface.AddVertex(point);
            }
        }

        void Blade(float x, float z, float yaw, float width, float height, float lean, float shade)
        {
            var root = new Vector3(x, 0f, z);
            var forward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side = new Vector3(-forward.Z, 0f, forward.X);
            var middle = root + Vector3.Up * (height * .47f) + forward * (lean * .35f);
            var tip = root + Vector3.Up * height + forward * lean;
            var left = middle - side * width * .48f;
            var right = middle + side * width * .48f;
            var ridge = middle + forward * (width * .23f);
            var a = root - side * width * .26f;
            var b = root + side * width * .26f;
            Triangle(a, ridge, root, shade * .74f);
            Triangle(a, left, ridge, shade * .83f);
            Triangle(root, ridge, b, shade * .63f);
            Triangle(b, ridge, right, shade * .72f);
            Triangle(left, tip, ridge, shade);
            Triangle(ridge, tip, right, shade * .84f);
        }

        void Facet(Vector3 center, float width, float depth, float height)
        {
            Vector3 a = center + new Vector3(-width, 0f, -depth * .5f);
            Vector3 b = center + new Vector3(width * .78f, 0f, -depth);
            Vector3 c = center + new Vector3(width, 0f, depth * .5f);
            Vector3 d = center + new Vector3(-width * .65f, 0f, depth);
            Vector3 peak = center + new Vector3(width * .18f, height, -depth * .12f);
            Triangle(a, b, peak, .83f, new Vector3(0f, 1f, -1f));
            Triangle(b, c, peak, .71f, new Vector3(1f, 1f, 0f));
            Triangle(c, d, peak, .97f, new Vector3(0f, 1f, 1f));
            Triangle(d, a, peak, .88f, new Vector3(-1f, 1f, 0f));
        }

        // Irregular truncated hull, with broad side facets and a chipped, flatter top.
        // All geometry is baked into the existing cached single surface.
        void Hull(Vector3 center, float width, float depth, float height, int sides, float phase, bool stone = false)
        {
            var low = new Vector3[sides];
            var high = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = Mathf.Tau * i / sides + phase;
                float radius = .91f + .09f * Mathf.Sin(i * 2.37f + phase);
                low[i] = center + new Vector3(Mathf.Cos(angle) * width * radius,
                    height * (stone ? .05f : .10f), Mathf.Sin(angle) * depth * radius);
                float shoulder = (stone ? .66f : .78f) + .09f * Mathf.Cos(i * 1.81f + phase);
                float topAngle = angle + (stone ? .12f : .19f);
                high[i] = center + new Vector3(Mathf.Cos(topAngle) * width * shoulder + width * .07f,
                    height * (.63f + .10f * Mathf.Sin(i * 2.12f + phase)),
                    Mathf.Sin(topAngle) * depth * shoulder);
            }
            var middle = center + Vector3.Up * (height * .42f);
            var top = center + new Vector3(width * .13f, height, -depth * .09f);
            float tone = .94f + .055f * Mathf.Sin(phase);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                float shade = tone * (.76f + .09f * Mathf.Sin(i * 2.4f + phase));
                Face(low[i], high[i], low[next], shade);
                Face(low[next], high[i], high[next], shade * 1.08f);
                Face(high[i], top, high[next], tone * (.97f + .035f * Mathf.Cos(i + phase)));
                // Close the underside so raised shrub lobes have no open holes.
                Face(low[i], low[next], center, tone * .66f);
            }

            void Face(Vector3 a, Vector3 b, Vector3 c, float shade) =>
                Triangle(a, b, c, shade, (a + b + c) / 3f - middle);
        }

        // Swept, closed faceted tubes keep both cactus arms connected to the stem.
        // The paths lie in the XY plane; their cross sections follow the bend.
        void CactusTube(Vector3[] centers, float[] radii, int sides, bool ribbed)
        {
            var rings = new Vector3[centers.Length, sides];
            for (int ring = 0; ring < centers.Length; ring++)
            {
                var tangent = (centers[Mathf.Min(ring + 1, centers.Length - 1)] -
                    centers[Mathf.Max(ring - 1, 0)]).Normalized();
                var across = new Vector3(tangent.Y, -tangent.X, 0f).Normalized();
                for (int side = 0; side < sides; side++)
                {
                    float angle = Mathf.Tau * side / sides;
                    float radius = radii[ring] * (ribbed && (side & 1) != 0 ? .86f : 1f);
                    rings[ring, side] = centers[ring] +
                        (across * Mathf.Cos(angle) + new Vector3(0f, 0f, Mathf.Sin(angle))) * radius;
                }
            }

            for (int ring = 0; ring < centers.Length - 1; ring++)
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                var a = rings[ring, side];
                var b = rings[ring, next];
                var c = rings[ring + 1, side];
                var d = rings[ring + 1, next];
                var middle = (centers[ring] + centers[ring + 1]) * .5f;
                float shade = .91f + .06f * Mathf.Cos((side + .5f) * Mathf.Tau / sides);
                if (ribbed) shade *= (side & 1) == 0 ? 1f : .94f;
                Triangle(a, c, b, shade, (a + b + c) / 3f - middle);
                Triangle(b, c, d, shade, (b + c + d) / 3f - middle);
            }

            int last = centers.Length - 1;
            for (int side = 0; side < sides; side++)
            {
                int next = (side + 1) % sides;
                Triangle(centers[0], rings[0, side], rings[0, next], .76f, centers[0] - centers[1]);
                Triangle(centers[last], rings[last, side], rings[last, next], .98f, centers[last] - centers[last - 1]);
            }
        }

        switch (shape)
        {
            case Shape.Grass:
            case Shape.Reeds:
            case Shape.Cattail:
                int count = shape == Shape.Grass ? 6 : 4;
                for (int i = 0; i < count; i++)
                {
                    float yaw = i * 2.39996f;
                    float x = Mathf.Cos(yaw) * (.036f + .012f * i);
                    float z = Mathf.Sin(yaw) * (.036f + .012f * i);
                    float high = (shape == Shape.Grass ? .12f : .22f) + i * .039f;
                    float lean = shape == Shape.Cattail ? .018f : .052f;
                    Blade(x, z, yaw, shape == Shape.Grass ? .055f : .035f, high, lean, .8f + .035f * i);
                    if (shape == Shape.Cattail)
                        Facet(new Vector3(x + Mathf.Cos(yaw) * lean, high * .85f, z + Mathf.Sin(yaw) * lean),
                            .023f, .02f, .065f);
                }
                break;
            case Shape.Fern:
                for (int i = 0; i < 5; i++) Blade(0f, 0f, i * Mathf.Tau / 5f, .115f, .17f + i * .02f, .23f, .83f + i * .03f);
                break;
            case Shape.WoodlandFern:
                for (int i = 0; i < 6; i++)
                {
                    float yaw = i * 2.39996f;
                    var forward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                    var side = new Vector3(-forward.Z, 0f, forward.X);
                    float length = .34f + (i % 3) * .055f;
                    float lift = .48f + (i % 3) * .065f;
                    Vector3 Along(float t) => forward * (length * t) +
                        Vector3.Up * (lift * t - .30f * t * t);

                    // A narrow curved central rib connects all the individual leaflet pairs.
                    for (int segment = 0; segment < 5; segment++)
                    {
                        float t0 = segment / 5f, t1 = (segment + 1) / 5f;
                        float w0 = .012f * (1f - t0), w1 = .012f * (1f - t1);
                        var a = Along(t0); var b = Along(t1);
                        Triangle(a - side * w0, b - side * w1, a + side * w0, .69f + t0 * .17f, Vector3.Up);
                        if (segment < 4)
                            Triangle(a + side * w0, b - side * w1, b + side * w1, .75f + t0 * .17f, Vector3.Up);
                    }
                    for (int leaf = 1; leaf <= 4; leaf++)
                    {
                        float t = leaf * .17f;
                        float spread = .125f * (1f - t * .72f);
                        for (int direction = -1; direction <= 1; direction += 2)
                        {
                            var root = Along(t);
                            var tip = Along(t + .17f) + side * (direction * spread);
                            var ridge = root.Lerp(tip, .50f) + Vector3.Up * .028f;
                            var lower = root.Lerp(tip, .45f) - forward * .043f;
                            var upper = root.Lerp(tip, .48f) + forward * .047f;
                            float shade = .78f + t * .18f;
                            // Four connected triangles per leaf, rather than isolated shards.
                            Triangle(root, lower, ridge, shade * .79f, Vector3.Up);
                            Triangle(lower, tip, ridge, shade * .92f, Vector3.Up);
                            Triangle(root, ridge, upper, shade, Vector3.Up);
                            Triangle(ridge, tip, upper, shade * 1.06f, Vector3.Up);
                        }
                    }
                    var finalRoot = Along(.80f);
                    var finalTip = Along(1f);
                    var finalRidge = Along(.89f) + Vector3.Up * .024f;
                    Triangle(finalRoot, Along(.88f) - side * .031f, finalRidge, .86f, Vector3.Up);
                    Triangle(Along(.88f) - side * .031f, finalTip, finalRidge, .91f, Vector3.Up);
                    Triangle(finalRoot, finalRidge, Along(.88f) + side * .031f, .96f, Vector3.Up);
                    Triangle(finalRidge, finalTip, Along(.88f) + side * .031f, 1f, Vector3.Up);
                }
                break;
            case Shape.LowShrub:
                Hull(new Vector3(-.23f, 0f, .04f), .29f, .24f, .37f, 6, .2f);
                Hull(new Vector3(.16f, .025f, -.10f), .32f, .30f, .52f, 6, 1.7f);
                Hull(new Vector3(.20f, 0f, .22f), .22f, .20f, .31f, 5, 3.1f);
                Hull(new Vector3(-.08f, .06f, -.21f), .24f, .21f, .43f, 5, 4.4f);
                break;
            case Shape.LowShrubSimplified:
                Hull(new Vector3(-.21f, 0f, .04f), .31f, .31f, .39f, 4, .3f);
                Hull(new Vector3(.14f, .015f, .015f), .36f, .39f, .53f, 4, 2.1f);
                break;
            case Shape.Saguaro:
            case Shape.SaguaroSimplified:
            {
                bool full = shape == Shape.Saguaro;
                int sides = full ? 12 : 6;
                // About half the height of an ordinary pine. The smaller arm
                // begins higher, giving the plant a natural asymmetric silhouette.
                CactusTube(
                    new[] { Vector3.Zero, new Vector3(0f, .12f, 0f),
                        new Vector3(0f, 1.40f, 0f), new Vector3(0f, 1.50f, 0f),
                        new Vector3(0f, 1.55f, 0f) },
                    new[] { .105f, .145f, .14f, .105f, .035f }, sides, full);
                CactusTube(
                    new[] { new Vector3(.06f, .48f, 0f), new Vector3(.29f, .51f, 0f),
                        new Vector3(.42f, .68f, 0f), new Vector3(.44f, 1.04f, 0f),
                        new Vector3(.44f, 1.12f, 0f) },
                    new[] { .10f, .11f, .10f, .085f, .03f }, sides, full);
                CactusTube(
                    new[] { new Vector3(-.06f, .77f, 0f), new Vector3(-.26f, .80f, 0f),
                        new Vector3(-.36f, .94f, 0f), new Vector3(-.37f, 1.22f, 0f),
                        new Vector3(-.37f, 1.29f, 0f) },
                    new[] { .085f, .09f, .085f, .072f, .025f }, sides, full);
                break;
            }
            case Shape.Scrub:
                Facet(new Vector3(-.066f, 0f, .02f), .17f, .14f, .24f);
                Facet(new Vector3(.11f, .035f, -.07f), .14f, .14f, .21f);
                break;
            case Shape.Stone:
                Hull(Vector3.Zero, .17f, .135f, .15f, 5, .4f, stone: true);
                Hull(new Vector3(.23f, 0f, -.06f), .075f, .072f, .065f, 4, 2.3f, stone: true);
                break;
            case Shape.Twig:
                Facet(Vector3.Zero, .23f, .035f, .052f);
                Facet(new Vector3(.105f, 0f, .046f), .035f, .11f, .055f);
                break;
        }
        return surface.Commit();
    }
}
