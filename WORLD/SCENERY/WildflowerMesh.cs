// Builds cached, ground-pivoted wildflower clusters for the shared scenery field batches.
using System;
using Godot;

namespace MassiveRts;

internal static class WildflowerMesh
{
    internal const int VariantCount = 8;
    private static readonly Mesh[,] Cache = new Mesh[2, VariantCount];
    private static ShaderMaterial material;
    private static readonly Color[] Petals =
    {
        new("#d4d3c5"), new("#c8b66c"), new("#afa1c4"),
        new("#c6a0a5"), new("#9daec6"), new("#c5a28b")
    };
    private static readonly Color Stem = new("#426439"), Leaf = new("#567842"), Centre = new("#ae9450");

    // =========================================================
    internal static Mesh Get(int lod, int variant)
    {
        lod = Math.Clamp(lod, 0, 1);
        variant = Math.Clamp(variant, 0, VariantCount - 1);
        return Cache[lod, variant] ??= Build(lod, variant);
    }

    // =========================================================
    // One opaque matte surface: petal pigments vary without tinting the green stems.
    private static Mesh Build(int lod, int variant)
    {
        material ??= BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.MatteFoliage);
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        bool full = lod == 0;
        int arrangement = variant % 4;
        int dominant = variant < 6 ? variant : 0;
        int secondary = variant switch { 0 => 1, 1 => 0, 2 => 0, 3 => 5, 4 => 2, 5 => 1, 6 => 2, _ => 3 };

        switch (arrangement)
        {
            case 0:
                Flower(-.24f, -.10f, .34f, .5f, dominant);
                Flower(.25f, .17f, .42f, 3.5f, secondary);
                break;
            case 1:
                Flower(-.28f, .15f, .38f, 1.5f, dominant);
                Flower(.27f, .12f, .30f, 4.0f, dominant);
                Flower(.01f, -.28f, .44f, 2.8f, secondary);
                break;
            case 2:
                Flower(-.28f, -.19f, .28f, 3.4f, dominant);
                Flower(.14f, .26f, .43f, 1.0f, dominant);
                Flower(.29f, -.16f, .35f, 5.8f, secondary);
                break;
            default:
                Flower(-.29f, .07f, .31f, 3.0f, dominant);
                Flower(.28f, -.08f, .40f, .1f, secondary);
                break;
        }
        return surface.Commit();

        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color pigment, Vector3 outward)
        {
            var normal = (c - a).Cross(b - a);
            if (normal.LengthSquared() < 1e-10f) return;
            normal = normal.Normalized();
            if (normal.Dot(outward) < 0f)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            Vertex(a); Vertex(b); Vertex(c);

            void Vertex(Vector3 point)
            {
                surface.SetNormal(normal);
                surface.SetColor(pigment);
                surface.AddVertex(point);
            }
        }

        void Flower(float x, float z, float height, float yaw, int palette)
        {
            var root = new Vector3(x, 0f, z);
            var forward = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var head = root + Vector3.Up * height + forward * .045f;
            var axis = (head - root).Normalized();
            var side = axis.Cross(forward).Normalized();
            var across = side.Cross(axis).Normalized();
            int sides = full ? 4 : 3;
            // Tapered, genuinely three-dimensional stem, with clockwise outward faces.
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.Tau / sides, b = (i + 1) * Mathf.Tau / sides;
                var d0 = side * Mathf.Cos(a) + across * Mathf.Sin(a);
                var d1 = side * Mathf.Cos(b) + across * Mathf.Sin(b);
                var low0 = root + d0 * .014f; var low1 = root + d1 * .014f;
                var high0 = head + d0 * .008f; var high1 = head + d1 * .008f;
                Triangle(low0, low1, high0, Stem, d0 + d1);
                Triangle(low1, high1, high0, Stem, d0 + d1);
            }

            // Folded leaves remain connected to the stem.
            AddLeaf(.32f, yaw + 1.0f);
            if (full) AddLeaf(.55f, yaw + 3.8f);

            // The flower head follows the stem's slight lean; folded petal faces catch the key light.
            int petals = full ? 6 : 5;
            float radius = .094f + .012f * Mathf.Sin(yaw * 2f);
            var pigment = Petals[palette];
            for (int i = 0; i < petals; i++)
            {
                float angle = yaw + i * Mathf.Tau / petals;
                var radial = across * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                var tangent = -across * Mathf.Sin(angle) + side * Mathf.Cos(angle);
                var inner = head + radial * .025f;
                var left = head + radial * (radius * .66f) - tangent * (radius * .27f);
                var right = head + radial * (radius * .66f) + tangent * (radius * .27f);
                var tip = head + radial * radius + axis * .012f;
                if (full)
                {
                    var ridge = head + radial * (radius * .62f) + axis * .012f;
                    Triangle(inner, left, ridge, pigment.Darkened(.07f), axis);
                    Triangle(left, tip, ridge, pigment, axis);
                    Triangle(inner, ridge, right, pigment.Darkened(.04f), axis);
                    Triangle(ridge, tip, right, pigment, axis);
                }
                else
                {
                    Triangle(inner, left, tip, pigment.Darkened(.04f), axis);
                    Triangle(inner, tip, right, pigment, axis);
                }
            }
            // Raised, faceted golden disc. No emissive component.
            int discSides = full ? 6 : 5;
            for (int i = 0; i < discSides; i++)
            {
                float a = i * Mathf.Tau / discSides, b = (i + 1) * Mathf.Tau / discSides;
                var p = head + (across * Mathf.Cos(a) + side * Mathf.Sin(a)) * .032f;
                var q = head + (across * Mathf.Cos(b) + side * Mathf.Sin(b)) * .032f;
                Triangle(p, q, head + axis * .018f, Centre, axis);
            }

            void AddLeaf(float t, float angle)
            {
                var leafRoot = root.Lerp(head, t);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var lateral = new Vector3(-direction.Z, 0f, direction.X);
                var tip = leafRoot + direction * .095f + Vector3.Up * .056f;
                var middle = leafRoot.Lerp(tip, .52f);
                var left = middle - lateral * .027f;
                var right = middle + lateral * .027f;
                if (full)
                {
                    var ridge = middle + Vector3.Up * .014f;
                    Triangle(leafRoot, left, ridge, Leaf.Darkened(.10f), Vector3.Up);
                    Triangle(left, tip, ridge, Leaf, Vector3.Up);
                    Triangle(leafRoot, ridge, right, Leaf.Darkened(.04f), Vector3.Up);
                    Triangle(ridge, tip, right, Leaf, Vector3.Up);
                }
                else
                {
                    Triangle(leafRoot, left, tip, Leaf.Darkened(.08f), Vector3.Up);
                    Triangle(leafRoot, tip, right, Leaf, Vector3.Up);
                }
            }
        }
    }
}
