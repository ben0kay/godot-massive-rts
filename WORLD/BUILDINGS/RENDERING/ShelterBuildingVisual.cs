// Supplies production geometry and attachment data for the building catalog.
using Godot;

namespace MassiveRts;

[Tool]
[GlobalClass]
public partial class ShelterBuildingVisual : BuildingVisualProvider
{
    private readonly Mesh[] variants = new Mesh[PrefabShelterMeshes.VariantCount];
    internal override bool GroundedBase => true;
    internal override int BaseVariantCount => variants.Length;
    internal override int BaseVariant(ObstacleRectangle area) => PrefabShelterMeshes.Variant(area);
    internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full) =>
        part == BuildingVisualPart.Base ? PrefabShelterMeshes.CreateLod(variant, tier) : null;
    protected override Mesh CreateBase() => BaseMeshFor(0);
    internal override Mesh BaseMeshFor(int variant) => variants[variant] ??= PrefabShelterMeshes.Create(variant);
}
