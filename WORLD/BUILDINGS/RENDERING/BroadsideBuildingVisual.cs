// Supplies production geometry and attachment data for the building catalog.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class BroadsideBuildingVisual : BuildingVisualProvider
{
    private static readonly Basis RaisedBarrel = new(Vector3.Right, Mathf.DegToRad(15f));
    internal override bool AimElevation => false;
    internal override bool IndependentBarrels => true;
    internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full) =>
        BuildingLodMeshes.CreateArtillery(full, part, tier, false);
    protected override Mesh CreateBase() => BroadsideTowerMeshes.CreateBase();
    protected override Mesh CreateHead() => BroadsideTowerMeshes.CreateHead();
    protected override Mesh CreateWeapon() => BroadsideTowerMeshes.CreateBarrel();
    internal override Vector3 Muzzle(int index) => Vector3.Forward * 4.7f;
    internal override Vector3 CasingPort(int index) => new(index == 0 ? -1.96f : 1.96f, .75f, .62f);
    internal override Vector3 CasingDirection(int index) => new(index == 0 ? -1f : 1f, 0f, .30f);
    internal override Transform3D WeaponPose(Vector3 pivot, Basis yaw, float slope, int barrel, float recoil)
    {
        Basis basis = yaw * RaisedBarrel;
        Vector3 mount = new(barrel == 0 ? -.7f : .7f, .9f, 0f);
        return new Transform3D(basis, pivot + yaw * mount + basis * (Vector3.Back * recoil));
    }
}
