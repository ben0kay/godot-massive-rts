// Registers optional per-unit live meshes without changing the canonical render assets.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace MassiveRts;

internal static class UnitLodMeshes
{
    private sealed record Registration(Func<UnitStats, Material, bool, Mesh> Build, float ReferenceSize = 0f);
    private static readonly Dictionary<string, Registration> Registered = new(StringComparer.Ordinal)
    {
        [RuntimeUnitCatalog.TankId] = new(FacetedSoldierMeshes.CreateTankLod),
        [RuntimeUnitCatalog.CircleId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.SquareId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.TriangleId] = new(FacetedSoldierMeshes.CreateInfantryLod)
    };

    internal sealed record Assets(Mesh Reduced, Mesh Minimal, float ReferenceSize)
    {
        internal UnitLodTier Effective(UnitLodTier requested)
        {
            if (requested == UnitLodTier.Minimal && Minimal != null) return UnitLodTier.Minimal;
            return requested != UnitLodTier.Full && Reduced != null ? UnitLodTier.Reduced : UnitLodTier.Full;
        }

        internal Mesh Resolve(UnitLodTier tier, Mesh full) => tier switch
        {
            UnitLodTier.Minimal => Minimal,
            UnitLodTier.Reduced => Reduced,
            _ => full
        };
    }

    private static readonly ConditionalWeakTable<Mesh, Assets> Cache = new();

    internal static Assets For(in UnitStats stats, Mesh canonical)
    {
        if (canonical == null || canonical.GetSurfaceCount() != 1 || !Registered.TryGetValue(stats.Id, out var registration))
            return null;
        UnitStats type = stats;
        return Cache.GetValue(canonical, full =>
        {
            Material material = full.SurfaceGetMaterial(0);
            Mesh reduced = registration.Build(type, material, false);
            Mesh minimal = registration.Build(type, material, true);
            return new Assets(Valid(reduced), Valid(minimal),
                registration.ReferenceSize > 0f ? registration.ReferenceSize : UnitLodPolicy.ReferenceSize(type));
        });

        static Mesh Valid(Mesh mesh) => mesh?.GetSurfaceCount() == 1 && mesh.GetAabb().Size.LengthSquared() > 0f ? mesh : null;
    }
}
