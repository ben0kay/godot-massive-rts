// Supplies shared production meshes and local attachment points for a catalog building.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class BuildingVisualProvider : Resource
{
    private Mesh baseMesh, headMesh, weaponMesh;
    internal Mesh BaseMesh => baseMesh ??= CreateBase();
    internal Mesh HeadMesh => headMesh ??= CreateHead();
    internal Mesh WeaponMesh => weaponMesh ??= CreateWeapon();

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
