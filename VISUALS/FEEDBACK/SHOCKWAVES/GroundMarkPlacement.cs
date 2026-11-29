// Aligns cosmetic ground marks to the local heightfield without changing the terrain.
using Godot;

namespace MassiveRts;

internal static class GroundMarkPlacement
{
    internal static Transform3D Pose(Vector3 point, float radius, TerrainHeightField terrain, float seed, float lift)
    {
        float slopeX = 0f, slopeZ = 0f;
        if (terrain != null)
        {
            float probe = Mathf.Min(0.65f, radius);
            slopeX = (terrain.At(point.X + probe, point.Z) - terrain.At(point.X - probe, point.Z)) / (2f * probe);
            slopeZ = (terrain.At(point.X, point.Z + probe) - terrain.At(point.X, point.Z - probe)) / (2f * probe);
            point.Y = terrain.At(point.X, point.Z);
            radius /= Mathf.Max(1f, Mathf.Sqrt(slopeX * slopeX + slopeZ * slopeZ) * 2f);
        }
        var normal = new Vector3(-slopeX, 1f, -slopeZ).Normalized();
        var basis = Basis.LookingAt(new Vector3(0f, -slopeZ, -1f), normal)
            * new Basis(Vector3.Up, seed * Mathf.Tau)
            * Basis.FromScale(new Vector3(radius, 1f, radius * Mathf.Lerp(0.76f, 1f, seed)));
        return new Transform3D(basis, point + Vector3.Up * lift);
    }
}
