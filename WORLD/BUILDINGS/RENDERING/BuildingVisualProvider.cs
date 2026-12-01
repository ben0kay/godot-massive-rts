// Supplies shared production meshes and local attachment points for a catalog building.
using Godot;
using System.Collections.Generic;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class BuildingVisualProvider : Resource
{
    // Older callers can supply a definition without a visual resource.
    private static BuildingVisualProvider defaultBeam, defaultArtillery, defaultShield, defaultAir;

    internal static BuildingVisualProvider Fallback(bool projectile, bool shield, bool air)
    {
        if (air) return defaultAir ??= new AirDefenseBuildingVisual();
        if (shield) return defaultShield ??= new ShieldBuildingVisual();
        if (projectile) return defaultArtillery ??= new BroadsideBuildingVisual();
        return defaultBeam ??= new RailgunBuildingVisual();
    }

    private Mesh baseMesh, headMesh, weaponMesh;
    internal Mesh BaseMesh => baseMesh ??= CreateBase();
    internal Mesh HeadMesh => headMesh ??= CreateHead();
    internal Mesh WeaponMesh => weaponMesh ??= CreateWeapon();

    private readonly Dictionary<(BuildingVisualPart Part, int Variant, UnitLodTier Tier), Mesh> lodMeshes = new();

    internal Mesh MeshFor(BuildingVisualPart part, int variant, UnitLodTier tier)
    {
        if (part != BuildingVisualPart.Base) variant = 0;
        var full = part switch
        {
            BuildingVisualPart.Base => BaseMeshFor(variant),
            BuildingVisualPart.Head => HeadMesh,
            _ => WeaponMesh
        };
        if (tier == UnitLodTier.Full || full == null) return full;
        var key = (part, variant, tier);
        if (!lodMeshes.TryGetValue(key, out var mesh))
        {
            mesh = CreateLod(part, variant, tier, full);
            lodMeshes.Add(key, mesh);
        }
        return mesh ?? (tier == UnitLodTier.Minimal ? MeshFor(part, variant, UnitLodTier.Reduced) : full);
    }

    internal virtual Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full) =>
        null;

    internal virtual bool GroundedBase => false;
    internal virtual bool ShieldTint => false;
    internal virtual bool ChargeVisual => false;
    internal virtual bool MagazineVisual => false;
    internal virtual bool IndependentBarrels => false;
    internal virtual bool AimElevation => WeaponMesh != null;
    internal virtual int BaseVariantCount => 1;
    internal virtual int BaseVariant(ObstacleRectangle area) => 0;
    internal virtual Mesh BaseMeshFor(int variant) => BaseMesh;
    internal virtual int AirSocketCount => 1;
    internal virtual float AirSmokeScale => 0.55f;
    internal virtual Vector3 AirMuzzle(Vector3 pivot, ObstacleRectangle area, float height, int socket) => pivot;
    internal virtual Transform3D WeaponPose(Vector3 pivot, Basis yaw, float slope, int barrel, float recoil) =>
        new(WeaponBasis(yaw, slope), pivot);

    internal Vector3 WeaponMuzzle(Vector3 pivot, float yaw, float slope, int barrel, float recoil) =>
        WeaponPose(pivot, new Basis(Vector3.Up, yaw), slope, barrel, recoil) * Muzzle(barrel);

    protected virtual Mesh CreateBase() => null;
    protected virtual Mesh CreateHead() => null;
    protected virtual Mesh CreateWeapon() => null;
    internal virtual int MuzzleCount => 0;
    internal virtual Vector3 Muzzle(int index) => Vector3.Zero;
    internal virtual Vector3 CasingPort(int index) => Vector3.Zero;
    internal virtual Vector3 CasingDirection(int index) => Vector3.Zero;

    internal static Basis WeaponBasis(Basis yaw, float slope) =>
        yaw * new Basis(Vector3.Right, Mathf.Atan(slope));
}
