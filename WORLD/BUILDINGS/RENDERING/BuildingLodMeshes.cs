// Builds low-poly masked silhouettes from the dimensions of each production component.
using Godot;
using static MassiveRts.TowerArmorGeometry;

namespace MassiveRts;

internal enum BuildingVisualPart { Base, Head, Weapon }

internal static class BuildingLodMeshes
{
    internal static Mesh CreateArtillery(Mesh full, BuildingVisualPart part, UnitLodTier tier, bool railgun)
    {
        bool reduced = tier == UnitLodTier.Reduced;
        var bounds = full.GetAabb();
        var size = bounds.Size;
        var center = bounds.Position + size * .5f;
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        s.SetUV(Vector2.Zero);
        if (part == BuildingVisualPart.Base)
        {
            float bottom = bounds.Position.Y;
            Shape(new Vector3(0, bottom + size.Y * .18f, 0),
                new Vector3(size.X, size.Y * .36f, size.Z), Steel(.62f), railgun ? .80f : .15f);
            Shape(new Vector3(0, bottom + size.Y * .68f, 0),
                new Vector3(size.X * (railgun ? .64f : .86f), size.Y * .64f, size.Z * (railgun ? .64f : .86f)),
                Steel(.90f) + Paint(.30f), railgun ? .80f : .24f);
        }
        else if (part == BuildingVisualPart.Head)
        {
            Shape(new Vector3(center.X, bounds.Position.Y + .12f, center.Z),
                new Vector3(size.X, .24f, size.Z), Steel(.65f), .50f);
            if (railgun)
            {
                // Preserve the open pitching cradle and rear capacitor.
                for (int side = -1; side <= 1; side += 2)
                    Shape(new Vector3(side * .56f, .12f, .02f),
                        new Vector3(.30f, .68f, .68f), Steel(.85f) + Paint(.32f), .40f);
                Shape(new Vector3(0, .20f, .96f), new Vector3(.90f, .64f, .46f), Paint() + Steel(.25f), .34f);
            }
            else
            {
                Shape(new Vector3(0, .40f, .25f), new Vector3(2.70f, .80f, 2.40f), Steel(.92f), .24f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Shape(new Vector3(side * 1.37f, .55f, .32f), new Vector3(1.02f, .85f, 2.45f), Paint(), .26f);
                    Shape(new Vector3(side * .70f, .83f, -.83f), new Vector3(1.17f, 1.02f, 1.92f), Steel(.93f), .32f);
                }
            }
        }
        else
        {
            // One mesh per independently recoiling Broadside barrel.
            Shape(new Vector3(0, 0, -3.10f), new Vector3(.53f, .48f, 3.12f), Steel(.92f), .24f);
            Shape(new Vector3(0, 0, -1.88f), new Vector3(.94f, .83f, .94f), Steel(.86f), .28f);
            Shape(new Vector3(0, 0, -4.37f), new Vector3(.84f, .75f, .61f), Paint(), .24f);
            SimpleBox(s, new Vector3(0, 0, -4.687f), new Vector3(.43f, .36f, .026f), Steel(.18f));
        }
        return s.Commit();

        void Shape(Vector3 position, Vector3 dimensions, Color mask, float corners)
        {
            if (reduced) Plate(s, position, dimensions, corners, .90f, mask);
            else SimpleBox(s, position, dimensions, mask);
        }
    }

    internal static Mesh CreateTwinMinigun(Mesh full, BuildingVisualPart part, UnitLodTier tier, float barrelOffset)
    {
        var bounds = full.GetAabb();
        Vector3 size = bounds.Size;
        Vector3 center = bounds.Position + size * .5f;
        bool reduced = tier == UnitLodTier.Reduced;
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetUV(Vector2.Zero);

        if (part == BuildingVisualPart.Weapon)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 barrelSize = new(size.X * .39f, size.Y, size.Z);
                Vector3 barrelCenter = new(side * barrelOffset, center.Y, center.Z);
                Shape(barrelCenter, barrelSize, Steel(.88f), .55f);
                if (reduced)
                    Shape(barrelCenter + new Vector3(0, barrelSize.Y * .51f, barrelSize.Z * .28f),
                        barrelSize * new Vector3(.66f, .10f, .32f), Paint() + Trim(.24f), .35f);
            }
        }
        else if (part == BuildingVisualPart.Head)
        {
            Shape(center, size, Steel(.92f) + Paint(.22f), .50f);
            if (reduced)
                Shape(center + Vector3.Up * size.Y * .38f, size * new Vector3(.56f, .24f, .62f), Paint(), .38f);
        }
        else
        {
            const float body = .67f;
            Shape(center + Vector3.Down * size.Y * (1f - body) * .5f,
                size * new Vector3(1f, body, 1f), Steel(.86f) + Paint(.16f), .28f);
            Shape(center + Vector3.Up * size.Y * body * .5f,
                size * new Vector3(.74f, 1f - body, .74f), Paint(.77f) + Steel(.24f), .45f);
        }
        return surface.Commit();

        void Shape(Vector3 position, Vector3 dimensions, Color mask, float corners)
        {
            if (reduced) Plate(surface, position, dimensions, corners, .86f, mask);
            else SimpleBox(surface, position, dimensions, mask);
        }
    }
}
