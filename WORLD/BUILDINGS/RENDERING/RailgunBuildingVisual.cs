// Supplies production geometry and attachment data for the building catalog.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class RailgunBuildingVisual : BuildingVisualProvider
{
    internal const float Length = 3.8f;
    internal override bool ChargeVisual => true;
    internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full) =>
        part == BuildingVisualPart.Weapon ? RailgunTowerMeshes.CreateLodBarrel(Length, tier) : BuildingLodMeshes.CreateArtillery(full, part, tier, true);
    protected override Mesh CreateBase() => RailgunTowerMeshes.CreateBase();
    protected override Mesh CreateHead() => RailgunTowerMeshes.CreateHead();
    protected override Mesh CreateWeapon() => RailgunTowerMeshes.CreateBarrel(Length);
    internal override Vector3 Muzzle(int index) => Vector3.Forward * (Length * .5f);
    internal override Transform3D WeaponPose(Vector3 pivot, Basis yaw, float slope, int barrel, float recoil)
    {
        Basis basis = WeaponBasis(yaw, slope);
        return new Transform3D(basis, pivot + basis * new Vector3(0, 0, recoil - Length * .5f));
    }
}
