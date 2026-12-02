// Cached asymmetric geyser rock formations and small terrain-following mineral deposits.
using Godot;

namespace MassiveRts;

internal static class GeothermalFormationMesh
{
    private static readonly Mesh[,] Meshes = new Mesh[3, 3];
    private static ShaderMaterial stoneMaterial, stainMaterial;

    internal static Mesh Get(int variant, SceneryTier tier)
    {
        int v = Mathf.Clamp(variant, 0, 2), t = Mathf.Clamp((int)tier, 0, 2);
        return Meshes[v, t] ??= Build(v, t);
    }

    // =========================================================
    // Use the same seeded major silhouettes at each tier; remove small detail first.
    private static Mesh Build(int variant, int tier)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        stoneMaterial ??= BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.NaturalStone);
        surface.SetMaterial(stoneMaterial);
        var rng = new System.Random(4193 + variant * 7879);
        float Next() => (float)rng.NextDouble();
        float turn = Next() * Mathf.Tau;
        Color dark = new("#48433e"), pale = new("#80766a"), mineral = new("#9d8051");
        for (int i = 0; i < 15; i++)
        {
            bool major = i < 7;
            float angle = turn + i * 2.399963f + (Next() - .5f) * .52f;
            float reach = major ? Mathf.Lerp(.72f, 1.16f, Next()) : Mathf.Lerp(1.15f, 1.85f, Next());
            float width = major ? Mathf.Lerp(.36f, .67f, Next()) : Mathf.Lerp(.10f, .24f, Next());
            float depth = width * Mathf.Lerp(.48f, .82f, Next());
            // One broken tall flank, descending shoulders and an open, low mouth on the opposite side.
            float crest = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle - turn)), 2f);
            float height = major ? Mathf.Lerp(.20f, .58f, Next()) + crest * 1.22f : Mathf.Lerp(.09f, .23f, Next());
            float lean = Mathf.Lerp(.10f, .38f, Next());
            Color color = dark.Lerp(pale, Next() * .88f);
            var center = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
            float yaw = angle + .55f + Next() * .7f;
            if ((!major && tier != 0) || (tier == 2 && i >= 4)) continue;
            int sides = tier == 0 ? 6 : tier == 1 ? 5 : 4;
            float h = tier == 2 ? height * .48f : height;
            Slab(center, width, depth, h, lean, yaw, sides, color);
        }
        return surface.Commit();

        void Slab(Vector2 center, float width, float depth, float height, float lean,
            float yaw, int sides, Color color)
        {
            var foot = new Vector3[sides];
            var shoulder = new Vector3[sides];
            var cap = new Vector3[sides];
            var shift = center.Normalized() * (width * lean);
            for (int k = 0; k < sides; k++)
            {
                float a = (k + .13f * Mathf.Sin(k * 4.7f + yaw)) * Mathf.Tau / sides;
                float irregular = .87f + .13f * Mathf.Cos(k * 3.2f + yaw);
                var rim = new Vector2(Mathf.Cos(a) * width, Mathf.Sin(a) * depth).Rotated(yaw) * irregular;
                var low = center + rim;
                var middle = center + rim * .86f + shift * .45f;
                var top = center + rim * (.38f + .13f * Mathf.Sin(k * 2.1f)) + shift;
                foot[k] = new Vector3(low.X, -.13f, low.Y);
                shoulder[k] = new Vector3(middle.X, height * (.40f + .12f * Mathf.Cos(k * 2.3f)), middle.Y);
                cap[k] = new Vector3(top.X, height * (.82f + .13f * Mathf.Sin(k * 2.8f + yaw)), top.Y);
            }
            var peak = new Vector3(center.X + shift.X, height, center.Y + shift.Y);
            for (int k = 0; k < sides; k++)
            {
                int j = (k + 1) % sides;
                Color wall = color.Darkened(.12f + (k % 3) * .055f);
                Color shoulderColor = k % 3 == 0 ? color.Lerp(mineral, .45f) : color;
                if (tier == 0)
                {
                    Triangle(surface, shoulder[k], foot[k], shoulder[j], wall);
                    Triangle(surface, shoulder[j], foot[k], foot[j], wall);
                    Triangle(surface, cap[k], shoulder[k], cap[j], shoulderColor);
                    Triangle(surface, cap[j], shoulder[k], shoulder[j], shoulderColor);
                }
                else
                {
                    Triangle(surface, cap[k], foot[k], cap[j], wall);
                    Triangle(surface, cap[j], foot[k], foot[j], wall);
                }
                Triangle(surface, peak, cap[k], cap[j], color.Lightened(.08f));
            }
        }
    }

    // =========================================================
    // The stain is cosmetic only. Sample the live terrain at the bounded radial mesh
    // vertices; rebuild only on placement, radius/variant edits or terrain revision.
    internal static Mesh BuildStain(GeothermalVent vent, TerrainHeightField terrain, int variant)
    {
        const int sides = 32, rings = 7;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        stainMaterial ??= new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://WORLD/TERRAIN/RENDERING/GeothermalMineralStain.gdshader"),
            RenderPriority = -10
        };
        surface.SetMaterial(stainMaterial);
        float radius = Mathf.Min(vent.EffectiveRadius * .88f, 3.1f * vent.VisualScale);
        var points = new Vector3[rings + 1, sides];
        var colors = new Color[rings + 1, sides];
        Color mouth = new("#292724"), inner = new("#70543e"), ochre = new("#a68b50"), chalk = new("#a49b7d");
        for (int ring = 0; ring <= rings; ring++)
        for (int k = 0; k < sides; k++)
        {
            float t = ring / (float)rings, a = k * Mathf.Tau / sides;
            float shape = 1f + .11f * Mathf.Sin(a * 3f + variant * 1.9f) + .065f * Mathf.Cos(a * 5f - variant);
            float reach = t * radius * shape;
            var world = vent.ToGlobal(new Vector3(Mathf.Cos(a) * reach, 0f, Mathf.Sin(a) * reach));
            world.Y = (terrain?.At(world.X, world.Z) ?? vent.GlobalPosition.Y) + .045f;
            points[ring, k] = vent.ToLocal(world);
            Color pigment = t < .24f ? mouth.Lerp(inner, t / .24f)
                : inner.Lerp(ochre.Lerp(chalk, .5f + .5f * Mathf.Sin(a * 4f + ring * 1.7f + variant)),
                    Mathf.Clamp((t - .24f) * 2f, 0f, 1f));
            pigment.A = 1f - Mathf.SmoothStep(.56f, 1f, t);
            colors[ring, k] = pigment;
        }
        for (int ring = 0; ring < rings; ring++)
        for (int k = 0; k < sides; k++)
        {
            int j = (k + 1) % sides;
            if (ring > 0) Face(ring, k, ring + 1, k, ring, j);
            Face(ring, j, ring + 1, k, ring + 1, j);
        }
        return surface.Commit();

        void Face(int r0, int k0, int r1, int k1, int r2, int k2)
        {
            surface.SetColor(colors[r0, k0]); surface.AddVertex(points[r0, k0]);
            surface.SetColor(colors[r1, k1]); surface.AddVertex(points[r1, k1]);
            surface.SetColor(colors[r2, k2]); surface.AddVertex(points[r2, k2]);
        }
    }

    private static void Triangle(SurfaceTool surface, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        surface.SetNormal((c - a).Cross(b - a).Normalized());
        surface.SetColor(color);
        surface.AddVertex(a); surface.AddVertex(b); surface.AddVertex(c);
    }
}
