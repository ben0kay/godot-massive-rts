# Building authoring

The catalog-driven path supports static structures, direct and arcing projectiles, beams, vertical-launch AA and shield emitters. The Proximity Mine and command structures use their existing paths. See the [Tower Implementation Standard](TOWER_IMPLEMENTATION_STANDARD.md) and [faction visual guide](../../VISUALS/authoring.md).

## Add a compatible building

1. In `RENDERING/`, create a C# `BuildingVisualProvider` resource script. Follow `TwinMinigunTowerMeshes.cs` for the `[Tool]`, `[GlobalClass]` and `partial` conventions. Return the actual meshes from `CreateBase`, `CreateHead` and `CreateWeapon`. The provider caches the meshes. Use `TowerArmorGeometry` and its steel, paint and trim masks so the shared armor material can tint each faction.
2. In `DEFINITIONS/`, create a `BuildingDefinition` resource with a unique stable textual ID. Reference the provider as a scripted subresource using the pattern in `TwinMinigunTower.tres`. Author footprint in cells and range in world units. Set `CreditValue` for Skirmish valuation and `BuildCost` separately for Fortress Defense. Set `FortressBuildOrder` to a nonnegative order to expose a purchase in the catalog section of the Fortress build menu. Leave it at its default of −1 for a placement-only structure.
3. Add that definition to `CATALOG/DefaultBuildingCatalog.tres` once. The runtime catalog resolves it by stable ID and compiles its muzzle attachments. Compatible entries are picked up by the Level Editor, Benchmark, deployment preview and the Entity Editor's Defenses section.

For a static structure, provide the base mesh, set `AttacksSoldiers = false` and omit the head, weapon and projectile. For a direct cannon, set `DirectProjectile = true`, supply an existing direct projectile, and provide a head, weapon and at least one muzzle. A single muzzle repeats every shot. Two to eight muzzles cycle in declared order after successful launches, using one shared cooldown. If the projectile pool refuses a launch, the muzzle and cooldown remain ready for retry.

## Existing references

| Building | Provider technique | Definition settings |
| --- | --- | --- |
| Prefab Shelter | Grounded foundation and stable placement-selected variants | Static and placement-only |
| Twin Minigun | Shared pitched barrel assembly with two direct-fire mounts | `DirectProjectile` and pooled projectile |
| Broadside Artillery | Fixed raised barrel poses and two independently recoiling barrels | Arcing projectile with dispersion and optional ejection |
| Railgun | Pitched recoil pose and charge indicator | Ground attack with no projectile uses the beam path |
| Shield Generator | Grounded reactor mesh with shield faction tint | `ShieldEmitterEnabled` and shield field settings |
| Missile Barrage and Long-Range AA | Grounded provider positions the launch sockets and supplies smoke scale | `AirMissileMagazine`, reload interval and visual scale. Barrage enables `SocketMagazine` on the provider. |

For raised or recoiling weapons, override `WeaponPose` and provide the muzzle in the returned weapon mesh's local coordinates. The battle renderer and launch calculations share that pose. For vertical launchers, use `AirMuzzle` and `AirSocketCount`; the magazine runtime advances the socket only after a successful shot. The optional `MagazineVisual` uses the existing 12-cell ammo shader. Shield field gameplay and its dome take their settings from the emitter independently of the base mesh.

## Geometry and attachments

Use Godot Y-up and local −Z forward. The base is centered vertically by default. Set `GroundedBase` for meshes authored with ground at local Y = 0. The base scales by footprint width, base height and footprint depth. The rotating head is placed at the footprint center, a base height plus 0.25 world units above the ground. Head, weapon and attachments use world-sized local coordinates at that pivot. Muzzles follow yaw and pitch through the same transform used by the weapon mesh. Optional casing ports and directions follow the yaw-only receiver, as on Twin Minigun. Author those points in receiver coordinates and enable `EjectShellCasings` only for buildings that define an ejection port.

Twin Minigun places its muzzles at X ±0.48, Y 0, Z −1.65. It uses the existing MinigunRound and fires 12 rounds/sec total, alternating sides. Its ID, resource path, 2 × 2 footprint, 650 Carbon price and 650 Credit valuation remain stable.

Keep triangle counts low and reuse cached meshes and shared materials. The renderer allocates MultiMesh batches on first use and reuses them for all instances of the provider. Avoid per-structure process nodes and per-shot allocation. The Entity Editor uses the production mesh with applicable faction, yaw, elevation and variant controls. The registered path uses the existing strategic structure marker. Barrel-cluster spin and a Gatling demonstration are follow-on work. A future rotating cluster can use a separate cosmetic mesh and a stable weapon attachment so visibility and spin never change the firing schedule.

## Review checklist

A compatible building should need only its mesh provider, its definition, and its catalog entry. `DefenseRenderer`, `DefenseSystem`, `ProjectileSystem`, the editor palettes, and the Fortress menu should require no edits. Extend shared capabilities first if a design needs a weapon behavior outside the supported set.

For a compatibility smoke check, reopen `LEVELS/Skirmishes/Clash/Level003/Level003.tscn`, which references the original Twin Minigun resource. In Benchmark, save and reload a deployment containing a Twin Minigun, checking that the stable building ID resolves to the same footprint and faction. Inspect the left/right firing origins and wreck in battle, check the Entity Editor pose controls, and verify the Fortress build button and charge.

## Structure mesh LOD

Twin Minigun Tower is the reference. Its provider in `RENDERING/TwinMinigunTowerMeshes.cs` overrides `CreateLod` and passes the canonical component to `BuildingLodMeshes.CreateTwinMinigun`. The builder uses the production bounds, keeps two barrels at the existing lateral offsets and builds the foundation, rotating head and pitched barrel cluster as separate meshes.

To add geometry LODs for another building:

1. Open that building's existing provider and implement `internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full)`. Return a mesh only for combinations you author. the signature is used for Reduced and Minimal only.
2. Handle Base, Head and Weapon where present. Base receives the existing placement variant. The renderer reuses Weapon for both independent barrels. Keep each mesh in its original component coordinate system with matching dimensions, ground contact, pose origin, and visible muzzle end. Preserve the baked RGB steel, faction paint and trim masks. Use `TowerArmorGeometry.Plate` for a few faceted shapes and `SimpleBox` for cheap silhouette geometry.
3. Return `null` for unhandled combinations. Minimal falls back to Reduced, then Full, per part and variant. The provider caches all results. Leave the definition, gameplay attachments, renderer and registration alone. Future custom decorative pieces can be baked into the matching component and omitted from its distant mesh.
4. Open Entity Editor → Defenses, pick the tower and compare Full, Reduced, Minimal and Strategic. Check faction tint, the stats below the quality control, applicable turret and pitch controls, and all authored variants. Compare muzzle alignment and silhouettes at battle zoom and on leaving strategic view.

The shared full armor is used at Full. Reduced retains simple faction shading, satin and any baked emissive trim. Minimal drops satin, emissive trim, cracks, reactor animation and other status-light shader work. Strategic uses the existing structure symbol. Cosmetic poses upload at up to 60/30/10 Hz in the three visible tiers and are refreshed immediately when leaving strategic view. Authoritative aim, muzzle transforms, firing and shield state continue on their existing schedules. Full shader-driven animation stays time-driven. The normal building wreck uses the canonical meshes and current pose.

Use `VISUALS/RENDERING/StructureLodSettings.tres` to tune projected pixels or opt out of adaptive quality. The building reference is the longest footprint dimension, shared conservatively within each provider/variant batch. The four threshold entries are full exit, full re-entry, minimal entry and minimal exit. Benchmark and Fortress Defense expose session-only forced tiers and diagnostics. Strategic icons take precedence over those overrides. Preview choices are local to the Entity Editor.

The Missile Barrage and Long-Range AA towers share `AirDefenseBuildingVisual.CreateLod`, which delegates to `AntiAirTowerMeshes.CreateLod`. Reduced keeps the twelve barrage socket faces or the single tall silo; Minimal groups the barrage sockets into three rows and uses simple boxes. Both preserve grounded bounds and canonical launch heights. Full geometry and magazine indicators remain canonical.

Broadside and Railgun provide Reduced and Minimal base, head and weapon meshes through `BuildingLodMeshes.CreateArtillery`; Railgun uses a simplified axial accelerator profile with eight or four sides. Existing weapon poses and muzzle attachments are unchanged.

Shield Generator and all three Prefab Shelter variants now author Reduced and Minimal meshes through their existing providers. Reduced retains the shield reactor geometry; Minimal uses a static faction-masked core. Shelter LODs retain each variant's roof layout, grounding and stable placement-based variant selection.
