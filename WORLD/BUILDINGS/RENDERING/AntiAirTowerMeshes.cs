// Static vertical-launch air-defense silhouettes with shared baked faction armor.
using Godot;
using static MassiveRts.TowerArmorGeometry;

namespace MassiveRts;

internal static class AntiAirTowerMeshes
{
    internal static int SocketCount(int variant) => variant == 1 ? 12 : 1;
    private static Vector2 Socket(int variant, int index) => variant == 1
        ? new Vector2((index % 4 - 1.5f) * 0.19f, (index / 4 - 1f) * 0.22f) : Vector2.Zero;
    private static float Top(int variant) => variant == 1 ? 1.34f : 1.85f;

    internal static Vector3 Muzzle(Vector3 pivot, ObstacleRectangle area, float height, int variant, int index)
    {
        Vector2 size = area.Max - area.Min, socket = Socket(variant, index);
        return pivot + new Vector3(socket.X * size.X, (Top(variant) - 1f) * height - 0.25f, socket.Y * size.Y);
    }

    // Keep the grounded footprint and canonical launch heights at both distant tiers.
    internal static Mesh CreateLod(int variant, UnitLodTier tier)
    {
        bool reduced = tier == UnitLodTier.Reduced;
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        s.SetUV(Vector2.Zero);

        Shape(new Vector3(0, .13f, 0), new Vector3(1f, .26f, 1f), Steel(.60f), .14f);
        Shape(new Vector3(0, .51f, 0), new Vector3(.92f, .50f, .92f),
            Steel(.88f) + Paint(.18f), .26f);
        Shape(new Vector3(0, .77f, 0), new Vector3(.78f, .18f, .78f), Paint(), .24f);

        float top = Top(variant);
        if (variant == 1)
        {
            // One common magazine housing, with twelve dark launch faces at the
            // real socket centers in Reduced; three broad rows in Minimal.
            Shape(new Vector3(0, (top + .85f) * .5f - .02f, 0),
                new Vector3(.76f, top - .85f - .04f, .68f), Steel(.75f), .12f);
            if (reduced)
            {
                for (int i = 0; i < SocketCount(variant); i++)
                {
                    Vector2 p = Socket(variant, i);
                    SimpleBox(s, new Vector3(p.X, top - .025f, p.Y),
                        new Vector3(.155f, .03f, .155f), Paint(.62f));
                    SimpleBox(s, new Vector3(p.X, top - .007f, p.Y),
                        new Vector3(.105f, .014f, .105f), Steel(.14f));
                }
            }
            else
            {
                for (int row = -1; row <= 1; row++)
                    SimpleBox(s, new Vector3(0, top - .02f, row * .22f),
                        new Vector3(.72f, .04f, .15f), Steel(.24f) + Paint(.35f));
            }
        }
        else
        {
            // Tall single silo remains distinct from the low barrage magazine.
            Shape(new Vector3(0, 1.12f, 0), new Vector3(.66f, .58f, .66f),
                Steel(.78f), .36f);
            // Keep the distinctive tapered faction collar even in Minimal.
            Plate(s, new Vector3(0, 1.44f, 0), new Vector3(.53f, .22f, .53f), .35f, .92f, Paint());
            Shape(new Vector3(0, (top + 1.55f) * .5f - .02f, 0),
                new Vector3(.40f, top - 1.55f - .04f, .40f), Steel(.75f), .12f);
            SimpleBox(s, new Vector3(0, top - .025f, 0), new Vector3(.40f, .03f, .40f), Paint(.70f));
            // Slightly raised dark face avoids coplanar overlap with the rim.
            SimpleBox(s, new Vector3(0, top - .005f, 0), new Vector3(.27f, .01f, .27f), Steel(.14f));
        }
        return s.Commit();

        void Shape(Vector3 center, Vector3 size, Color mask, float corners)
        {
            if (reduced) Plate(s, center, size, corners, .94f, mask);
            else SimpleBox(s, center, size, mask);
        }
    }

    // =========================================================
    // Barrage has twelve square launch mouths; heavy has one raised armored silo.
    internal static Mesh Create(int variant)
    {
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        Plate(s, new Vector3(0, 0.13f, 0), new Vector3(1f, 0.26f, 1f), 0.14f, 0.94f, Steel(0.60f));
        Plate(s, new Vector3(0, 0.46f, 0), new Vector3(0.92f, 0.40f, 0.92f), 0.32f, 0.86f, Steel(0.88f));
        Plate(s, new Vector3(0, 0.72f, 0), new Vector3(0.78f, 0.22f, 0.78f), 0.24f, 0.94f, Paint());
        for (int side = -1; side <= 1; side += 2)
        {
            Plate(s, new Vector3(side * 0.43f, 0.42f, 0), new Vector3(0.10f, 0.40f, 0.52f), 0.25f, 0.80f, Paint());
            Block(s, new Vector3(side * 0.43f, 0.65f, 0), new Vector3(0.06f, 0.045f, 0.34f), Trim());
        }
        float top = Top(variant), w = variant == 1 ? 0.155f : 0.40f;
        if (variant == 2)
        {
            Plate(s, new Vector3(0, 1.05f, 0), new Vector3(0.66f, 0.55f, 0.66f), 0.40f, 0.77f, Steel(0.72f));
            Plate(s, new Vector3(0, 1.37f, 0), new Vector3(0.53f, 0.22f, 0.53f), 0.40f, 0.92f, Paint());
        }
        for (int i = 0; i < SocketCount(variant); i++)
        {
            Vector2 p = Socket(variant, i);
            float tubeHeight = variant == 1 ? 0.49f : 0.38f;
            Block(s, new Vector3(p.X, top - tubeHeight * 0.5f, p.Y), new Vector3(w, tubeHeight, w), Steel(0.75f));
            float rim = w * 0.16f, inner = w - 2f * rim;
            Block(s, new Vector3(p.X, top - 0.035f, p.Y), new Vector3(inner, 0.035f, inner), Steel(0.14f));
            for (int side = -1; side <= 1; side += 2)
            {
                Block(s, new Vector3(p.X + side * (w-rim)*0.5f, top - 0.025f, p.Y), new Vector3(rim, 0.05f, w), Paint());
                Block(s, new Vector3(p.X, top - 0.025f, p.Y + side * (w-rim)*0.5f), new Vector3(inner, 0.05f, rim), Paint());
            }
        }
        return s.Commit();
    }
}
