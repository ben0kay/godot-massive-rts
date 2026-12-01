# Building Creation Standard (STRUCTURE-STD1)

For any new or materially changed battlefield material, follow the [Lighting and Material Authoring Standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md). Reuse its existing finish, shared math and provider/cache path; preserve colour/data lanes, emission and LOD behavior. Do not introduce asset-specific nighttime brightness compensation.

> **Scope:** catalog-compatible buildings, defense towers and static shelters. Walls, mines, Citadels, Fabricators and Extractors have existing specialized paths; inspect their own owners instead of assuming all capabilities apply. This is a creation contract, not authorization to migrate the roster or implement planned mechanics.

Before editing, read [AGENTS.md](../../AGENTS.md), [root README](../../README.md), [CodePreferences](../../CodePreferences.md), [endgoal](../../endgoal.md), this standard, the [tower technical standard](TOWER_IMPLEMENTATION_STANDARD.md), [building guide](README.md) [faction visual guide](../../VISUALS/authoring.md) and [VFX Authoring](../../VISUALS/VFX_AUTHORING.md). Inspect the nearest live definition, provider and current runtime. Follow the current catalog workflow over historical hardcoded examples.

## Quick reference — what a complete building requires

Review every item for new buildings, and affected items for material changes. Required means implement or deliberately reuse; required decision/assessment means explicitly choose and report; where applicable/authorized does not grant permission for new mechanics. Unsupported infrastructure must be disclosed, not silently skipped. The indexed requirements link to detail; the technical reference below preserves the live provider contracts.

| # | Creation requirement | Obligation |
| --- | --- | --- |
| 01 | [Identity and battlefield role](#01-identity-and-battlefield-role) | Required |
| 02 | [Definition and shared capabilities](#02-definition-and-shared-capabilities) | Required |
| 03 | [Footprint dimensions and grounding](#03-footprint-dimensions-and-grounding) | Required |
| 04 | [Health armour and damage resistance](#04-health-armour-and-damage-resistance) | Required |
| 05 | [Costs valuation and availability](#05-costs-valuation-and-availability) | Required decision |
| 06 | [Targeting range and line of sight](#06-targeting-range-and-line-of-sight) | Required decision |
| 07 | [Damage cadence and weapon behavior](#07-damage-cadence-and-weapon-behavior) | Where applicable |
| 08 | [Support abilities and special mechanics](#08-support-abilities-and-special-mechanics) | Where applicable |
| 09 | [Canonical full detail mesh LOD0](#09-canonical-full-detail-mesh-lod0) | Required |
| 10 | [Material palette and faction identity](#10-material-palette-and-faction-identity) | Required |
| 11 | [Reduced and minimal mesh LOD](#11-reduced-and-minimal-mesh-lod) | Required for compatible providers |
| 12 | [Material and animation LOD](#12-material-and-animation-lod) | Required assessment |
| 13 | [Strategic representation](#13-strategic-representation) | Required decision |
| 14 | [Weapon geometry and attachments](#14-weapon-geometry-and-attachments) | Where applicable |
| 15 | [Shared visual effects](#15-shared-visual-effects) | Required assessment |
| 16 | [Damage destruction and wrecks](#16-damage-destruction-and-wrecks) | Required assessment |
| 17 | [Catalog registration and stable saves](#17-catalog-registration-and-stable-saves) | Required |
| 18 | [Editors previews and mode integration](#18-editors-previews-and-mode-integration) | Required for supported workflows |
| 19 | [Performance and lifecycle](#19-performance-and-lifecycle) | Required |
| 20 | [Validation and completion report](#20-validation-and-completion-report) | Required |

## Choose a reference before designing

Twin Minigun is the reference for provider-based visual creation and shared structure LOD. Compare the closest gameplay archetype and its actual mesh before copying stats or proportions.

| Design | Reference |
| --- | --- |
| Direct rapid-fire tower | Twin Minigun |
| Heavy indirect artillery | Broadside |
| Beam / pitched energy weapon | Railgun |
| Vertical multi-launch or single silo AA | Missile Barrage / Long-Range AA |
| Shield support | Shield Generator |
| Passive static variants | Prefab Shelter |
| Defensive wall | Existing faction wall LOD path under `WORLD/OBSTACLES/` (not a generic tower) |
| Concealed trap / command or economic structure | Existing specialized feature owner; do not assume provider support |

## Detailed creation requirements

### 01. Identity and battlefield role

**Requirement:** Required.

Choose a unique stable snake_case ID, PascalCase definition file and clear DisplayName. Describe its intended role, strengths, weakness and nearest live building in the handoff; do not invent unsupported role/tag exports. Reuse one definition for all factions.

**Implementation references:** `DEFINITIONS/BuildingDefinition.cs`, [existing references](#existing-references).

### 02. Definition and shared capabilities

**Requirement:** Required.

Use a typed BuildingDefinition and definition-owned BuildingVisualProvider for compatible static, projectile, beam, AA and shield designs. Do not make a custom scene/script per tower or infer that unrelated command structures, walls or concealed mines already use the provider. For an unsupported capability report the gap before extending shared infrastructure.

**Implementation references:** [Add a compatible building](#add-a-compatible-building), `CATALOG/BuildingCatalog.cs`.

### 03. Footprint dimensions and grounding

**Requirement:** Required.

Specify Width and Depth in grid cells, check compiled world footprint, shared base-height scaling and placement clearance. Center the base over the footprint with grounded Y=0 or centered Y according to GroundedBase. Keep decorative overhangs deliberate and weapon reach independent of footprint. Inspect terrain sampling and physical obstruction; never alter collisions with visual quality.

**Implementation references:** [Geometry and attachments](#geometry-and-attachments), `DEFENSE/CommandLaserPlacement.cs`.

### 04. Health armour and damage resistance

**Requirement:** Required.

Choose Health and relevant DamageResistancePercent using the live shared StructureHealth/damage path; inspect current resistance representation and clamps. ArmourClass/Armour are retained legacy fields in BuildingDefinition; do not assume they drive modern damage resistance. Compare with nearby buildings. Do not silently grant immunity or new defenses.

**Implementation references:** `DEFINITIONS/BuildingDefinition.cs`, `StructureHealth.cs`, [tower technical standard](TOWER_IMPLEMENTATION_STANDARD.md).

### 05. Costs valuation and availability

**Requirement:** Required decision.

Choose CreditValue for authored Skirmish valuation and BuildCost for Fortress Carbon independently. Set FortressBuildOrder nonnegative only if authorized for the catalog build menu; otherwise retain -1 (placement-only/default mode-specific behavior). Do not change existing prices, budgets, unlocks or starting structures.

**Implementation references:** [Add a compatible building](#add-a-compatible-building), `FABRICATION/CommandBuildings.cs`.

### 06. Targeting range and line of sight

**Requirement:** Required decision.

For armed towers choose minimum/maximum range in world units, eligible ground or air targets, line-of-sight requirements and intended obstacle behavior. Ground targeting is not AA: inspect AttacksSoldiers, projectile/beam path and the separate guided-air capability. Explicitly disable attacks for passive/static structures; shield support is not a fake zero-damage weapon.

**Implementation references:** `DEFENSE/DefenseSystem.cs`, `BuildingDefinition.cs`, [tower technical standard](TOWER_IMPLEMENTATION_STANDARD.md).

### 07. Damage cadence and weapon behavior

**Requirement:** Where applicable.

Author Damage, DamageType, ShotsPerSecond, TurretDegreesPerSecond and the correct projectile/beam/AA capability. Beam Damage is per second with BeamSeconds and recovery; ordinary projectiles use the accepted-shot cadence; AA magazine/reload have their own semantics. Reuse the existing damage and projectile paths; review splash, dispersion, arc, minimum range and resistance interactions. Never duplicate damage for VFX.

**Implementation references:** [Add a compatible building](#add-a-compatible-building), `DEFENSE/DefenseSystem.cs`, [projectile guide](../../GAMEPLAY/PROJECTILES/README.md).

### 08. Support abilities and special mechanics

**Requirement:** Where applicable.

Reuse the existing shield emitter radius, capacity, regeneration and decay fields, guided AA magazine, beam burning and other approved capabilities. Keep support effects independent of visual geometry and actual recipients. New substantial optional mechanics require explicit scope and the existing shared master-toggle conventions. Do not activate every optional feature.

**Implementation references:** `BuildingDefinition.cs`, [shield guide](../../GAMEPLAY/SHIELDS/README.md), [CodePreferences](../../CodePreferences.md).

### 09. Canonical full detail mesh LOD0

**Requirement:** Required.

Create a distinct low-poly hard-surface silhouette recognizable from isometric and overhead views. Build cached Base, Head and Weapon components where applicable; use existing providers and shared TowerArmorGeometry. Keep stationary and moving parts separate; use the canonical rest-pose geometry in previews and wrecks. Author every stable variant, not just the first.

**Implementation references:** [Geometry and attachments](#geometry-and-attachments), [faction visual guide](../../VISUALS/authoring.md).

### 10. Material palette and faction identity

**Requirement:** Required.

Use shared RGB material masks: steel R, faction paint G, emissive trim B, not literal red/blue colors or unit-armor UV material IDs. Favor neutral gunmetal and steel, distinct faction panels on top and sides, restrained light strips and shared lighting. Match the placement and relative coverage of major colored panels at each LOD; faction identity must remain visible without animated emissives. No per-building material duplication.

**Implementation references:** `RENDERING/TowerArmorGeometry.cs`, `BroadsideArmor.gdshader`, `StructureArmorLod.gdshader`, [visual guide](../../VISUALS/authoring.md).

### 11. Reduced and minimal mesh LOD

**Requirement:** Required for compatible providers.

Supply Reduced (LOD1) and Minimal (LOD2) for each non-null component and each stable base variant through CreateLod. Preserve grounded bounds, pivot, orientation, outer height, recognizable proportions and silhouette, continuous structural connections, actual visible muzzle/silo endpoint and distinct faction accents. Reduce triangles monotonically; remove small decoration before major volumes. Use canonical dimensions or shared constants; avoid large bounding-box substitutes for recognizable geometry. Static core instead of animated reactor at distant tiers. A null fallback is compatibility, not finished authoring; document unsupported/irreducible cases. Do not bulk-migrate other buildings or add a renderer for unsupported systems without approval.

**Implementation references:** [Structure mesh LOD](#structure-mesh-lod), `RENDERING/BuildingLodMeshes.cs`, `BuildingVisualProvider.cs`.

### 12. Material and animation LOD

**Requirement:** Required assessment.

Reuse StructureLodSettings, existing cached materials and pose sampling, not custom per-building LOD timers. LOD1 retains simplified faction shading and inexpensive relevant charge/ammo feedback where the shared material supports it. LOD2 retains static faction accents but drops animated trim, charge, magazine, cracks, reactor animation and satin. Keep actual aiming, reload, firing, shields and damage at normal gameplay cadence. Verify return to full detail and independent debug overrides.

**Implementation references:** [Structure mesh LOD](#structure-mesh-lod), `VISUALS/RENDERING/StructureLodSettings.tres`, `RENDERING/DefenseRenderer.cs`.

### 13. Strategic representation

**Requirement:** Required decision.

Verify the shared strategic structure symbol, faction tint, concealment where applicable and restoration of 3D LOD on zoom-in. Current catalog buildings use a shared generic structure symbol; building-specific symbols are a future shared capability, not a completed feature. Do not add parallel icons or reveal concealed mines. Report whether the generic marker is suitable; use a dedicated symbol only through a supported shared registration path when available.

**Implementation references:** `VISUALS/RENDERING/StrategicSymbols.cs`, `RENDERING/DefenseRenderer.cs`.

### 14. Weapon geometry and attachments

**Requirement:** Where applicable.

Preserve local -Z muzzle, yaw/pitch/recoil pivots, correct receiver/casing ports and any separate barrel or silo socket transforms. Author visible ends at canonical launch positions across all LODs, with correct barrel count and no gap at the mount. Check aim at rest and extreme pitch/recoil. The same provider supplies combat and visual poses; never move actual launch points for cosmetic convenience.

**Implementation references:** [Geometry and attachments](#geometry-and-attachments), `RENDERING/BuildingVisualProvider.cs`.

### 15. Shared visual effects

**Requirement:** Required assessment; author effects where applicable.

**Reuse-first contract (mandatory for any new or modified effect).** Read [VFX Authoring](../../VISUALS/VFX_AUTHORING.md) before designing effects. Inspect the existing typed resources, compiled style and actual emitter/event path. Select an existing preset or author a new style resource with different tint, faction blend, size, lifetime, intensity or other supported parameters. Do not duplicate a renderer, shader, pool, node or particle system merely for a different appearance. Use a shared `.tres` preset for intentional reuse across definitions, or an embedded subresource for a unique look. Never edit a shared preset/projectile in place if that unintentionally changes another unit or building. Unset optional resources preserve legacy appearance.

Visual scale, radius and duration are presentation only. Keep blast/damage radius, attack rate, targeting, shield coverage, collision, status duration and accepted-shot/hit events authoritative and unchanged unless explicitly requested. Compile style resources once at catalog initialization; reuse shared materials and bounded pools, respect master switches, existing admission limits and LOD rules, and avoid hot-loop resource loading or cosmetic RNG altering simulation. Preview through the production path in Entity Editor → Effects where supported; reload battle to apply compiled resource changes. Report style owner, assignment, parameter values, actual event and any unsupported preview/LOD paths. A style field is not proof of a new emitter.

| Effect | Existing authoring path |
| --- | --- |
| Projectile impact ring | Projectile `ImpactShockwave` → `ShockwaveStyle`: radius scales, tint, faction blend, opacity, duration |
| Projectile impact burst | Projectile `ImpactBurst` → `ExplosionBurstStyle`: scale, duration, intensity, optional tint |
| Projectile launch flash | Projectile `LaunchMuzzleFlash` → `MuzzleFlashStyle`; keep existing UseLaunchEffects |
| Directional tower muzzle flash | Building `WeaponMuzzleFlash` → same style type, separate existing weapon renderer |
| Launch ribbon / guided AA ribbon | Projectile `LaunchTrail` or building `InterceptorTrail` → `TrailStyle` |
| Launch and flight smoke | Projectile `LaunchSmokeStyle`, `FlightSmokeStyle` → `SmokeStyle` |
| Tower weapon smoke | Building `WeaponSmoke` → `SmokeStyle` (existing AA puff path) |
| Damaged structure smoke | Building `DamageSmoke` → `SmokeStyle` (existing structure-health feedback) |
| Sparks and ricochets | Projectile `ImpactSparks`, `ShieldRicochet` → `ContactEffectStyle`; retain existing eligibility |
| Other effects | Existing beams, shields, fire, scorch, craters, casings, wrecks and specialized providers; inspect live support |

**Example — a new blue-energy building:** For a projectile-fired tower, assign an existing or newly authored ShockwaveStyle to its projectile's ImpactShockwave: Tint blue, FactionBlend = 0, InitialRadiusScale = 0.08, FinalRadiusScale = 1.5, Opacity = 0.85, Duration = 0.65. With a 2.5-world-unit emitted reference radius the visible ring ends at 3.75 world units; its damage radius remains unchanged. BroadsideWarhead is a working authored example. If other weapons share the projectile, do not change their appearance unintentionally: use an independent projectile definition retaining the same gameplay values or an existing supported override.

For a shield, repair, activation or other non-projectile pulse, BuildingDefinition does not currently have a general ShockwaveStyle field. If the requested ability has an appropriate existing gameplay event, reuse its battle-local ShockwaveRenderer and compiled ShockwaveVisual (Neutral or BlueEnergy are existing code examples), passing the intended cosmetic radius. Add a small typed style field and compiled hookup to the owning capability only if required by the approved design; do not invent a second shockwave renderer, fake a projectile, alter shield radius or implement a new ability merely to display a ring. Preserve the shared 256-impact admission budget and quality policy.

**Implementation references:** [VFX Authoring](../../VISUALS/VFX_AUTHORING.md), `DEFINITIONS/BuildingDefinition.cs`, [projectiles](../../GAMEPLAY/PROJECTILES/README.md), [feedback](../../VISUALS/FEEDBACK/README.md).

### 16. Damage destruction and wrecks

**Requirement:** Required assessment.

Use shared structure health, damage cracks, smoke and destruction paths. Select appropriate optional feedback; keep authoritative HP and obstacle removal unaffected by visibility. Normal building wrecks use canonical geometry and the latest weapon pose; no LOD change to collision or wreck lifetime. Verify reset and reused slots.

**Implementation references:** `StructureHealth.cs`, `DEFENSE/DefenseSystem.cs`, `RENDERING/DefenseRenderer.cs`.

### 17. Catalog registration and stable saves

**Requirement:** Required.

Register the definition once in DefaultBuildingCatalog.tres and use stable textual IDs and existing placement marker/resource paths. Follow catalog-based provider lookup rather than adding hardcoded renderer/menu branches for supported capabilities. Preserve existing saved levels and faction-specific placement. Check old maps, runtime compile and deployment save/reload.

**Implementation references:** [Add a compatible building](#add-a-compatible-building), `CATALOG/DefaultBuildingCatalog.tres`.

### 18. Editors previews and mode integration

**Requirement:** Required for supported workflows.

Check Entity Editor Defenses (faction, variants, yaw, pitch and quality controls), Benchmark, Level Editor palette/placement and deployment preview. Ensure supported modes show the correct definition and visual. Only add Fortress construction/purchases or other gameplay availability if authorized. Do not promise unsupported command-structure editing.

**Implementation references:** [Review checklist](#review-checklist), `UI/Editor/RuntimeEntityEditor.Defenses.cs` (root-relative).

### 19. Performance and lifecycle

**Requirement:** Required.

Cache each provider/variant/tier and share MultiMesh batches and shaders. No per-placed-building processing nodes, lights, materials, unbounded particles or full unit scans. Reuse bounded spatial/target queries, effect pools and existing pose sampling. New major optional features need a documented master switch and dormant disabled state. Check placement, pause, destruction, reset, slot reuse and scene exit.

**Implementation references:** [CodePreferences](../../CodePreferences.md), [tower technical standard](TOWER_IMPLEMENTATION_STANDARD.md).

### 20. Validation and completion report

**Requirement:** Required.

Compare all variants and forced Full/Reduced/Minimal/Strategic in Entity Editor and battle: same camera, faction, yaw and pitch; check silhouette, bounds, triangle counts, palette, muzzle positions, useful indicators and zoom transitions. Inspect both factions, lighting and destruction. Source/diff review plus at most one practical C# build; owner performs visual/gameplay/FPS validation. Report each requirement as implemented/reused, not applicable with reason, or blocked/not verified with reason. Include effect style assignments, parameter choices, event paths, inherited defaults and preview/LOD limitations. Update relevant docs and one devlog entry for source work; commit and push as authorized.

**Implementation references:** [Review checklist](#review-checklist), [Structure mesh LOD](#structure-mesh-lod), [CodePreferences](../../CodePreferences.md).

## Technical implementation reference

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

1. Open that building's existing provider and implement `internal override Mesh CreateLod(BuildingVisualPart part, int variant, UnitLodTier tier, Mesh full)`. Return a mesh only for combinations you author. The signature is used for Reduced and Minimal only.
2. Handle Base, Head and Weapon where present. Base receives the existing placement variant. The renderer reuses Weapon for both independent barrels. Keep each mesh in its original component coordinate system with matching dimensions, ground contact, pose origin, and visible muzzle end. Preserve the baked RGB steel, faction paint and trim masks. Use `TowerArmorGeometry.Plate` for a few faceted shapes and `SimpleBox` for cheap silhouette geometry.
3. Return `null` for unhandled combinations. Minimal falls back to Reduced, then Full, per part and variant. The provider caches all results. Leave the definition, gameplay attachments, renderer and registration alone. Future custom decorative pieces can be baked into the matching component and omitted from its distant mesh.
4. Open Entity Editor → Defenses, pick the tower and compare Full, Reduced, Minimal and Strategic. Check faction tint, the stats below the quality control, applicable turret and pitch controls, and all authored variants. Compare muzzle alignment and silhouettes at battle zoom and on leaving strategic view.

The shared full armor is used at Full. Reduced retains simple faction shading, satin, static luminous trim and shared Railgun charge/Barrage ammo indicators. Minimal drops satin, animated/emissive trim, cracks, reactor animation and other status-light shader work, but retains static faction-painted accents. Strategic uses the existing structure symbol. Cosmetic poses upload at up to 60/30/10 Hz in the three visible tiers and are refreshed immediately when leaving strategic view. Authoritative aim, muzzle transforms, firing and shield state continue on their existing schedules. Full shader-driven animation stays time-driven. The normal building wreck uses the canonical meshes and current pose.

Use `VISUALS/RENDERING/StructureLodSettings.tres` to tune projected pixels or opt out of adaptive quality. The building reference is the longest footprint dimension, shared conservatively within each provider/variant batch. The four threshold entries are full exit, full re-entry, minimal entry and minimal exit. Benchmark and Fortress Defense expose session-only forced tiers and diagnostics. Strategic icons take precedence over those overrides. Preview choices are local to the Entity Editor.

The Missile Barrage and Long-Range AA towers share `AirDefenseBuildingVisual.CreateLod`, which delegates to `AntiAirTowerMeshes.CreateLod`. Reduced keeps the twelve barrage socket faces or the single tall silo; Minimal groups the barrage sockets into three rows and uses simple boxes. Both preserve grounded bounds and canonical launch heights. Full geometry and magazine indicators remain canonical.

Broadside and Railgun provide Reduced and Minimal base, head and weapon meshes through `BuildingLodMeshes.CreateArtillery`; Railgun uses a simplified axial accelerator profile with eight or four sides. Existing weapon poses and muzzle attachments are unchanged.

Shield Generator and all three Prefab Shelter variants now author Reduced and Minimal meshes through their existing providers. Reduced uses a cheap static faceted luminous reactor core; Minimal uses a static faction-painted core. Both retain the four corner faction plates. Shelter LODs retain each variant's roof layout, grounding and stable placement-based variant selection.

## LOD refinement acceptance

Compare component bounds and silhouettes at the same fixed camera before accepting a new mesh. Preserve collar connections, raised turret silhouette, barrel endpoints, distinct rail coils, AA socket count/height, shield pylons and each shelter roof variant. LOD0 remains canonical and is not modified just to match a distant tier. Use the Entity Editor triangle/surface/material diagnostics for each tier; a source estimate is not a measured FPS result. The simplified armor reuses the existing faction/status channels; only Reduced shows live charge and magazine feedback. No new structure-specific strategic artwork is supplied by this milestone.

## Structure lighting finish

Keep the shared providers and material LODs. Tower and faction wall armor use
the structure satin response via `TowerSatinHighlight.gdshaderinc`. Preserve
RGB material-mask lanes and the shader's separate status, lamp and reactor
emission. Minimal stays diffuse-only. Bridge rail glow and destroyed
structure materials retain their existing dedicated paths. See the
[rendering guide](../../VISUALS/RENDERING/README.md#structure-lighting).
