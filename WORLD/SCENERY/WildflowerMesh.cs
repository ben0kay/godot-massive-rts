// Builds cached, ground-pivoted wildflower clusters for the shared scenery field batches.
using System;
using Godot;

namespace MassiveRts;

internal static class WildflowerMesh
{
    internal const int VariantCount = 24;
    internal const int DensityTierCount = 5;
    private const int DefaultTier = 2, SimplifiedBloomLimit = 4;
    private static readonly Mesh[,] Cache = new Mesh[2, VariantCount + (DensityTierCount - 1) * 4];
    private static ShaderMaterial material;
    private static readonly Color[] Petals =
    {
        new("#d4d3c5"), new("#c8b66c"), new("#afa1c4"),
        new("#c6a0a5"), new("#9daec6"), new("#c5a28b")
    };
    private static readonly Color Stem = new("#426439"), Leaf = new("#567842"), Centre = new("#ae9450");

    // =========================================================
    internal static Mesh Get(int lod, int variant) => Get(lod, variant, DefaultTier);

    internal static Mesh Get(int lod, int variant, int tier)
    {
        lod = Math.Clamp(lod, 0, 1);
        tier = Math.Clamp(tier, 0, DensityTierCount - 1);
        variant = Math.Clamp(variant, 0, tier == DefaultTier ? VariantCount - 1 : 3);
        int key = tier == DefaultTier ? variant :
            VariantCount + (tier < DefaultTier ? tier : tier - 1) * 4 + variant;
        return Cache[lod, key] ??= Build(lod, variant, tier);
    }

    // =========================================================
    // One opaque matte surface: petal pigments vary without tinting the green stems.
    private static Mesh Build(int lod, int variant, int tier)
    {
        material ??= BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.MatteFoliage);
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetMaterial(material);
        bool full = lod == 0;
        int dominant = variant < 6 ? variant : variant < 8 ? 0 : variant % Petals.Length;
        int secondary = (dominant + 1 + variant / 6) % Petals.Length;
        var random = new Random(unchecked(0x56A2B1D3 + variant * 7919));
        // Preserve the original tier's seeded positions; each larger tier extends the same prefix.
        int defaultCount = 10 + variant % 3;
        int count = tier switch
        {
            0 => 2 + variant % 2,
            1 => 6 + variant % 2,
            2 => defaultCount,
            3 => 14 + variant % 2,
            _ => 18 + variant % 3
        };
        var positions = new Vector2[count];
        var heights = new float[count];
        var yaws = new float[count];
        // Independent seeded candidate positions fill a square, not a repeated
        // centred spiral. Bias some variants toward two loose groups or a side.
        const float extent = .65f;
        var groupA = new Vector2(Range(-.40f, .40f), Range(-.40f, .40f));
        var groupB = -groupA;
        int pattern = variant % 3;
        for (int i = 0; i < count; i++)
        {
            float bestDistance = -1f;
            Vector2 best = Vector2.Zero;
            bool extra = i >= defaultCount;
            int attempts = extra ? 16 : 8;
            float spacing = extra ? .23f : .17f;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                var candidate = new Vector2(Range(-extent, extent), Range(-extent, extent));
                if (pattern == 1 && attempt < 5)
                    candidate = candidate * .58f + (i % 2 == 0 ? groupA : groupB);
                else if (pattern == 2 && attempt < 5)
                    candidate = candidate * .77f + groupA * .35f;
                candidate = new Vector2(Mathf.Clamp(candidate.X, -extent, extent),
                    Mathf.Clamp(candidate.Y, -extent, extent));
                float nearest = float.PositiveInfinity;
                for (int j = 0; j < i; j++)
                    nearest = Mathf.Min(nearest, candidate.DistanceSquaredTo(positions[j]));
                if (nearest > bestDistance) { bestDistance = nearest; best = candidate; }
                // Reject almost coincident stems, but do not evenly space all blooms.
                if (nearest >= spacing * spacing) break;
            }
            positions[i] = best;
            heights[i] = Range(.33f, .47f);
            yaws[i] = Range(0f, Mathf.Tau);
        }

        // Preserve the same layout across LODs. Choose up to four widely separated
        // existing blooms instead of inventing a new field pattern at distance.
        var selected = new bool[count];
        if (!full)
        {
            selected[0] = true;
            for (int n = 1; n < Math.Min(count, SimplifiedBloomLimit); n++)
            {
                int best = -1;
                float distance = -1f;
                for (int i = 0; i < count; i++)
                {
                    if (selected[i]) continue;
                    float nearest = float.PositiveInfinity;
                    for (int j = 0; j < count; j++)
                        if (selected[j]) nearest = Mathf.Min(nearest, positions[i].DistanceSquaredTo(positions[j]));
                    if (nearest > distance) { distance = nearest; best = i; }
                }
                if (best >= 0) selected[best] = true;
            }
        }
        for (int i = 0; i < count; i++)
            if (full || selected[i])
                Flower(positions[i].X, positions[i].Y, heights[i], yaws[i], i % 5 == 4 ? secondary : dominant);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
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

            if (!full)
            {
                // Four triangles for one slightly enlarged hexagonal bloom.
                // Preserve the three-sided stem; omit leaves and separate centre.
                const float headRadius = .16f;
                Vector3 Rim(int index)
                {
                    float angle = yaw + index * Mathf.Tau / 6f;
                    return head + (across * Mathf.Cos(angle) + side * Mathf.Sin(angle)) * headRadius;
                }
                var first = Rim(0);
                for (int i = 1; i < 5; i++)
                    Triangle(first, Rim(i), Rim(i + 1), Petals[palette], axis);
                return;
            }

            // Folded leaves remain connected to the stem.
            AddLeaf(.32f, yaw + 1.0f);
            AddLeaf(.55f, yaw + 3.8f);

            // The flower head follows the stem's slight lean; folded petal faces catch the key light.
            const int petals = 6;
            float radius = .125f + .014f * Mathf.Sin(yaw * 2f);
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
                var ridge = head + radial * (radius * .62f) + axis * .012f;
                Triangle(inner, left, ridge, pigment.Darkened(.07f), axis);
                Triangle(left, tip, ridge, pigment, axis);
                Triangle(inner, ridge, right, pigment.Darkened(.04f), axis);
                Triangle(ridge, tip, right, pigment, axis);
            }
            // Raised, faceted golden disc. No emissive component.
            const int discSides = 6;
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
                var ridge = middle + Vector3.Up * .014f;
                Triangle(leafRoot, left, ridge, Leaf.Darkened(.10f), Vector3.Up);
                Triangle(left, tip, ridge, Leaf, Vector3.Up);
                Triangle(leafRoot, ridge, right, Leaf.Darkened(.04f), Vector3.Up);
                Triangle(ridge, tip, right, Leaf, Vector3.Up);
            }
        }
    }
}
