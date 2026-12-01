// Registers optional per-unit live meshes without changing the canonical render assets.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace MassiveRts;

internal static class UnitLodMeshes
{
    private sealed record Registration(Func<UnitStats, UnitDefinition, Material, bool, bool, Mesh> Build, float ReferenceSize = 0f)
    {
        // Existing builders need only compiled geometry; definition-aware
        // vehicle builders also receive the original authored weapon mounts.
        internal Registration(Func<UnitStats, Material, bool, Mesh> build)
            : this((stats, _, material, minimal, _) => build(stats, material, minimal)) { }
        internal Registration(Func<UnitStats, UnitDefinition, Material, bool, Mesh> build)
            : this((stats, definition, material, minimal, _) => build(stats, definition, material, minimal)) { }
    }
    private static readonly Dictionary<string, Registration> Registered = new(StringComparer.Ordinal)
    {
        [RuntimeUnitCatalog.TankId] = new(FacetedSoldierMeshes.CreateTankLod),
        [RuntimeUnitCatalog.CircleId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.SquareId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.TriangleId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.PentagonId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.HexagonId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.LongTriangleId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.PikemanId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.BreacherId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.DiamondId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.RallyCommanderId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.InterceptorId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.LightTankId] = new(FacetedSoldierMeshes.CreateArmoredVehicleLod),
        [RuntimeUnitCatalog.TankDestroyerId] = new(FacetedSoldierMeshes.CreateArmoredVehicleLod),
        [RuntimeUnitCatalog.ChevronId] = new(FacetedSoldierMeshes.CreateArmoredVehicleLod),
        [RuntimeUnitCatalog.DreadnaughtId] = new(FacetedSoldierMeshes.CreateHeavyVehicleLod),
        [RuntimeUnitCatalog.SiegeRamId] = new(FacetedSoldierMeshes.CreateHeavyVehicleLod),
        [RuntimeUnitCatalog.TwinRocketLauncherId] = new(FacetedSoldierMeshes.CreateHeavyVehicleLod),
        [RuntimeUnitCatalog.PrismLanceId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.ObliteratorId] = new(FacetedSoldierMeshes.CreateInfantryLod),
        [RuntimeUnitCatalog.MobileGeneratorId] = new(FacetedSoldierMeshes.CreateInfantryLod)
    };

    // Aircraft use canonical airframe dimensions and a material override,
    // not a compiled ground outline or a ground mesh surface material.
    // AIR-LOD2 will register production builders here; no placeholder tiers.
    private static readonly Dictionary<string, Func<UnitDefinition, Material, bool, Mesh>> AircraftRegistered =
        new(StringComparer.Ordinal);
    private static readonly ConditionalWeakTable<Mesh, Dictionary<string, Assets>> AircraftCache = new();

    internal static Assets ForAircraft(UnitDefinition definition, Mesh canonical, Material material, bool enhanced)
    {
        if (canonical == null) return null;
        Vector3 size = canonical.GetAabb().Size;
        float reference = Mathf.Max(size.X, size.Z);
        if (!enhanced || definition == null || definition.AircraftMesh != null ||
            canonical.GetSurfaceCount() != 1 || !AircraftRegistered.TryGetValue(definition.Id, out var build))
            return new Assets(null, null, reference);

        // Canonical enhanced airframes are cached and can be shared by ID.
        // Separate entries prevent cross-ID reuse if a draft shares a model.
        var entries = AircraftCache.GetValue(canonical, _ => new Dictionary<string, Assets>(StringComparer.Ordinal));
        if (!entries.TryGetValue(definition.Id, out var assets))
        {
            assets = new Assets(Valid(build(definition, material, false)),
                Valid(build(definition, material, true)), reference);
            entries.Add(definition.Id, assets);
        }
        return assets;
    }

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

    // A wreck has its own canonical static material, not the living shader
    // instance. Reuse the same authored geometry and threshold policy.
    internal sealed class WreckBatch
    {
        private readonly Mesh full;
        private readonly Assets assets;
        private UnitLodTier requested, effective;

        internal WreckBatch(in UnitStats stats, UnitDefinition definition, Mesh canonical)
        {
            full = canonical;
            assets = For(stats, definition, canonical, includeIndependent: true);
        }

        internal void Update(MultiMesh batch, UnitLodThresholds thresholds, bool enabled, float pixelsPerUnit)
        {
            if (assets == null || batch.VisibleInstanceCount <= 0) return;
            requested = thresholds.Select(requested, UnitLodPolicy.MeshOverride, enabled,
                pixelsPerUnit * assets.ReferenceSize);
            var next = assets.Effective(requested);
            if (next == effective) return;
            effective = next;
            batch.Mesh = assets.Resolve(effective, full);
        }
    }

    private static readonly ConditionalWeakTable<Mesh, Assets> Cache = new();

    internal static Assets For(in UnitStats stats, UnitDefinition definition, Mesh canonical, bool includeIndependent = false)
    {
        if (canonical == null || canonical.GetSurfaceCount() != 1 || !Registered.TryGetValue(stats.Id, out var registration))
            return null;
        UnitStats type = stats;
        return Cache.GetValue(canonical, full =>
        {
            Material material = full.SurfaceGetMaterial(0);
            Mesh reduced = registration.Build(type, definition, material, false, includeIndependent);
            Mesh minimal = registration.Build(type, definition, material, true, includeIndependent);
            return new Assets(Valid(reduced), Valid(minimal),
                registration.ReferenceSize > 0f ? registration.ReferenceSize : UnitLodPolicy.ReferenceSize(type));
        });

    }

    private static Mesh Valid(Mesh mesh) => mesh?.GetSurfaceCount() == 1 && mesh.GetAabb().Size.LengthSquared() > 0f ? mesh : null;
}
