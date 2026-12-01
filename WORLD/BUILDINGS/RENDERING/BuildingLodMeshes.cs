// Builds low-poly masked silhouettes from the dimensions of each production component.
using Godot;
using static MassiveRts.TowerArmorGeometry;

namespace MassiveRts;

internal enum BuildingVisualPart { Base, Head, Weapon }

internal static class BuildingLodMeshes
{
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
