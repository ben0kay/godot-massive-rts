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
        using var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        s.SetUV(Vector2.Zero);
        if (part == BuildingVisualPart.Base)
        {
            float bottom = bounds.Position.Y;
            // Preserve the low plinth, tapered middle and narrow upper collar.
            Shape(new Vector3(0, bottom + size.Y * .09f, 0),
                new Vector3(size.X, size.Y * .18f, size.Z), Steel(.52f), railgun ? .80f : .15f);
            Shape(new Vector3(0, bottom + size.Y * .40f, 0),
                new Vector3(size.X * (railgun ? .83f : .96f), size.Y * .48f, size.Z * (railgun ? .83f : .96f)),
                Steel(.90f), railgun ? .80f : .24f);
            Shape(new Vector3(0, bottom + size.Y * .81f, 0),
                new Vector3(size.X * (railgun ? .66f : .84f), size.Y * .38f, size.Z * (railgun ? .66f : .84f)),
                Steel(.76f) + Paint(.52f), railgun ? .80f : .24f);
        }
        else if (part == BuildingVisualPart.Head)
        {
            if (railgun)
            {
                Shape(new Vector3(0, -.24f, 0), new Vector3(1.95f, .22f, 1.95f), Steel(.65f), .80f);
                Shape(new Vector3(0, -.08f, .18f), new Vector3(1.55f, .20f, 1.73f), Steel(.92f), .72f);
                // Preserve the open pitching cradle and rear capacitor.
                for (int side = -1; side <= 1; side += 2)
                    Shape(new Vector3(side * .56f, .12f, .02f),
                        new Vector3(.30f, .68f, .68f), Steel(.85f) + Paint(.32f), .40f);
                Shape(new Vector3(0, .20f, .96f), new Vector3(.90f, .64f, .46f), Steel(.65f) + Paint(.55f), .34f);
            }
            else
            {
                // The two original collar layers overlap the turret body, rather than
                // leaving a gap. Retain the spine and raised twin yoke crowns.
                Shape(new Vector3(0, -.21f, .12f), new Vector3(3.65f, .24f, 3.45f), Steel(.52f), .46f);
                Shape(new Vector3(0, -.02f, .12f), new Vector3(3.40f, .24f, 3.15f), Steel(.92f), .46f);
                Shape(new Vector3(0, .32f, .25f), new Vector3(2.70f, .62f, 2.40f), Steel(.92f), .24f);
                Shape(new Vector3(0, .82f, .53f), new Vector3(1.20f, .68f, 1.87f), Steel(.92f) + Paint(.20f), .26f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Shape(new Vector3(side * 1.37f, .55f, .32f), new Vector3(1.02f, .85f, 2.45f),
                        Steel(.48f) + Paint(.72f), .26f);
                    Shape(new Vector3(side * .70f, .83f, -.83f), new Vector3(1.17f, 1.02f, 1.92f), Steel(.93f), .32f);
                    Shape(new Vector3(side * .70f, 1.41f, -.69f), new Vector3(.69f, .22f, .66f),
                        Steel(.82f) + Paint(.30f), .27f);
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
                float x = side * barrelOffset;
                // Wider receiver, slender rotary cluster and retaining collar.
                // The dark end cap reaches the existing local muzzle at -1.65.
                Shape(new Vector3(x, 0, -.28f), new Vector3(.64f, .57f, .56f),
                    Steel(.88f) + Paint(.20f), .35f);
                // Stop the solid cluster just behind the dark muzzle face to avoid coplanar faces.
                Shape(new Vector3(x, 0, -1.02f), new Vector3(.43f, .43f, 1.18f), Steel(.81f), .65f);
                Shape(new Vector3(x, 0, -1.43f), new Vector3(.48f, .48f, .22f), Steel(.68f), .50f);
                SimpleBox(surface, new Vector3(x, 0, -TwinMinigunTowerMeshes.BarrelLength + .025f), new Vector3(.20f, .20f, .05f), Steel(.20f));
                if (reduced)
                    SimpleBox(surface, new Vector3(x, .30f, -.28f), new Vector3(.43f, .06f, .40f), Paint());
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
