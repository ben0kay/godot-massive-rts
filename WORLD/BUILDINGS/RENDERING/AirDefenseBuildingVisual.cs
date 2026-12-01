// Supplies production geometry and attachment data for the building catalog.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class AirDefenseBuildingVisual : BuildingVisualProvider
{
    [Export] public bool SocketMagazine { get; set; }
    private int Layout => SocketMagazine ? 1 : 2;
    internal override bool GroundedBase => true;
    internal override bool MagazineVisual => SocketMagazine;
    internal override int AirSocketCount => AntiAirTowerMeshes.SocketCount(Layout);
    internal override float AirSmokeScale => SocketMagazine ? .55f : 1.60f;
    internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full) =>
        part == BuildingVisualPart.Base ? AntiAirTowerMeshes.CreateLod(Layout, tier) : null;
    protected override Mesh CreateBase() => AntiAirTowerMeshes.Create(Layout);
    internal override Vector3 AirMuzzle(Vector3 pivot, ObstacleRectangle area, float height, int socket) =>
        AntiAirTowerMeshes.Muzzle(pivot, area, height, Layout, socket);
}
