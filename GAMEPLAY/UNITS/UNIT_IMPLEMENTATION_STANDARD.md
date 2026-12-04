# Unit Creation Standard (UNIT-STD1)

For any new or materially changed battlefield material, follow the [Lighting and Material Authoring Standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md). Reuse its existing finish, shared math and provider/cache path; preserve colour/data lanes, emission and LOD behavior. Do not introduce asset-specific nighttime brightness compensation.

> **Repository:** `ben0kay/godot-massive-rts` · **Branch:** `main` · **Reviewed:** 2026-11-30 (creation requirements, UNIT-LOD1/2, strategic icons and unit tags)
>
> **Status:** Authoring standard for future approved unit work. This is not authorization to add units, rebalance the roster, or refactor the catalogue. Live code and resources take precedence over historical plans and example values. Source implementation is not owner acceptance.

## Quick reference — what a complete unit requires

Use this document as the single entry point for creating a unit. Read the mandatory sources in section 0 before editing. For a new unit, review all 26 requirements in order; for a material change, review all affected requirements and preserve the others. The table links directly to the detailed requirement, which identifies the implementation owner and further technical instructions. The existing technical reference sections below remain authoritative for exact resource/runtime contracts.

**Required** means author, deliberately reuse or verify the item; **required decision/assessment** means make and report an explicit choice, even if a capability is not appropriate; **where applicable/authorized** does not grant permission to add unrelated systems or change availability. For incompatible existing renderers or missing shared capabilities, report the exception and reason; do not silently omit an item, fake support or implement an unapproved roadmap. Source implementation and owner acceptance remain separate.

| # | Creation requirement | Obligation |
| --- | --- | --- |
| 01 | [Identity and role](#01-identity-and-role) | Required |
| 02 | [Unit classification and tags](#02-unit-classification-and-tags) | Required |
| 03 | [Physical size and tier](#03-physical-size-and-tier) | Required |
| 04 | [Health armour and resistances](#04-health-armour-and-resistances) | Required |
| 05 | [Movement speed, turning and slope limit](#05-movement-speed-and-turning) | Required (explicit ground slope limit) |
| 06 | [Attack damage range and cadence](#06-attack-damage-range-and-cadence) | Required decision |
| 07 | [Target eligibility and priorities](#07-target-eligibility-and-priorities) | Required |
| 08 | [Battle Rating and Credit price](#08-battle-rating-and-credit-price) | Required |
| 09 | [Full detail mesh LOD0](#09-full-detail-mesh-lod0) | Required |
| 10 | [Color palette and faction identity](#10-color-palette-and-faction-identity) | Required |
| 11 | [Reduced and minimal mesh LOD](#11-reduced-and-minimal-mesh-lod) | Required for supported ground meshes |
| 12 | [Strategic battlefield icon](#12-strategic-battlefield-icon) | Required |
| 13 | [Menu thumbnails and previews](#13-menu-thumbnails-and-previews) | Required |
| 14 | [Collision footprint and vertical hitbox](#14-collision-footprint-and-vertical-hitbox) | Required |
| 15 | [Weapons and mounts](#15-weapons-and-mounts) | Where applicable |
| 16 | [Movement and attack animations](#16-movement-and-attack-animations) | Where applicable |
| 17 | [Projectiles and visual effects](#17-projectiles-and-visual-effects) | Required assessment |
| 18 | [Cosmetic effect LOD](#18-cosmetic-effect-lod) | Required assessment; register supported effects |
| 19 | [Death effects and wreckage](#19-death-effects-and-wreckage) | Where applicable |
| 20 | [Special abilities](#20-special-abilities) | Where applicable |
| 21 | [Catalogue registration](#21-catalogue-registration) | Required |
| 22 | [Editor and deployment integration](#22-editor-and-deployment-integration) | Required for supported workflows |
| 23 | [Recruitment and production](#23-recruitment-and-production) | Where authorized |
| 24 | [Performance and lifecycle](#24-performance-and-lifecycle) | Required |
| 25 | [Validation and completion criteria](#25-validation-and-completion-criteria) | Required |
| 26 | [Documentation and AI handoff](#26-documentation-and-ai-handoff) | Required |

## Choose a reference unit before designing

Use the nearest existing archetype for gameplay and the standard Tank for adaptive ground visual integration. Read its live definition, catalog registration and rendering paths before copying any values.

| New unit type | Starting reference |
| --- | --- |
| Basic / strong melee infantry | Circle / Square Infantry |
| Heavy melee infantry | Pentagon Elite / Hexagon Siege |
| Ranged infantry / precision | Triangle Archer / Long Triangle Marksman |
| Cavalry / charge | Diamond Cavalry |
| Standard / light armored unit | Tank / Light Tank |
| Anti-tank casemate | Tank Destroyer |
| Super-heavy / multi-weapon vehicle | Dreadnaught |
| Indirect artillery / rockets | Chevron Artillery / Twin Rocket Launcher |
| Shield / rally support | Mobile Generator / Rally Commander |
| Ground anti-air | Interceptor |
| Fighter / bomber | V-wing / Heavy Bomber |
| Noncombat utility | Worker |

**Standard Tank (`tank`) adaptive visual reference:** `DEFINITIONS/Tank.tres` is a Tier 4 ranged armored vehicle with stable tags, independent primary cannon, nested roof minigun, canonical mesh, registered LOD1/LOD2, custom strategic symbol and shell-casing suppression at reduced cosmetic quality. It is a reference for *integration*, not a mandate to copy stats, weapons, visual effects or recruitment eligibility. The shared mesh LOD registry also includes Circle Infantry, Square Infantry, Triangle Archer, Pentagon Elite, Hexagon Siege, Long Triangle Marksman, Pikeman, H Breacher, Diamond Cavalry, Rally Commander and Interceptor (enhanced visual variants), plus Light Tank, Tank Destroyer, Light Artillery, Dreadnaught, Siege Ram and Twin Rocket Launcher (compatible mount/visual variants), plus Prism Lance, Obliterator and Mobile Generator. Worker intentionally awaits redesign; cosmetic effect LOD currently registers Tank shell casings. Strategic artwork has other registered references and category fallbacks.

## Detailed creation requirements

### 01. Identity and role

**Requirement:** Required.

Author a unique stable snake_case `Id`, PascalCase resource filename, human-readable `DisplayName` and concise `Role`. Define its battlefield purpose, strengths, weaknesses and intended counters; compare against two or three existing units. Keep a single faction-neutral definition. Do not rename or recycle existing IDs. Use the typed resource and existing editor fields; do not invent an unsupported description property.

**Implementation references:** [Typed resources](#a-author-a-typed-resource), [roster references](#2-existing-roster-as-reference).

### 02. Unit classification and tags

**Requirement:** Required.

Explicitly set the existing UnitTags bitmask: class (Infantry, Vehicle, Tank, Aircraft, Walker), combat style (Melee, Ranged) and utility (Fighter, Support, Anti-Air), as applicable. Tanks must have Vehicle and Tank; noncombat units must not receive a combat-style tag merely for classification. Verify enum values in live code, Entity Editor display, tactical targeting and damage bonuses. Tags do not grant attack permissions. Tank's current `Tags = 102` represents Vehicle, Tank, Ranged, Fighter; use the actual enum, not a copied integer.

**Implementation references:** [Unit tags](#unit-tags), `UnitDefinition.cs`, `UI/GameplayHUD/UnitTagPresentation.cs`.

### 03. Physical size and tier

**Requirement:** Required.

Author Shape, Width, Height, SizeMultiplier and SizeTier deliberately. Tier is physical interaction/weight class, independent of price and BattleRating. Compare the compiled dimensions with nearby archetypes; reuse the outline unless new geometry requires an approved shape. Never apply the compiled scale twice.

**Implementation references:** [Physical size, movement and collision](#4-physical-size-movement-and-collision).

### 04. Health armour and resistances

**Requirement:** Required.

Choose Health, ArmourClass, Armour and relevant resistances (for example ChargeResistance) consistent with the role and nearby units. Use existing defaults where appropriate and state them; armor fraction is 0–1. Shield emitters or personal shields are optional gameplay capabilities, not automatic requirements. Preserve the shared damage and shield resolution paths.

**Implementation references:** [Combat and weapon selection](#5-combat-and-weapon-selection), `DamageMatrix`, `UnitDefinition.cs`.

### 05. Movement speed and turning

**Requirement:** Required.

Specify Speed, acceleration and turn rate (including inherited defaults), and review the compiled movement multiplier, terrain access and separation. For every new ground unit, explicitly author `MaximumSlopeDegrees` in its definition resource, compare its climbing ability with nearby units, and justify the selected angle. Do not accidentally inherit 90° (unrestricted natural slope movement). Prefer an existing slope profile unless a new one is justified. For aircraft inspect the separate flight/turn/altitude behavior instead of copying ground settings; natural slope occupancy does not apply to flight. Compare mobility against its class and price. No individual movement nodes, timers or path searches.

**Implementation references:** [Physical size, movement and collision](#4-physical-size-movement-and-collision), [Natural slope movement limits](#natural-slope-movement-limits), [navigation](../NAVIGATION/README.md).

### 06. Attack damage range and cadence

**Requirement:** Required decision.

For armed units author attack Style, Damage, DamageType, Interval in seconds, Reach, minimum range where applicable, facing/alignment and relevant accuracy or splash behavior. Report effective shots per second (1 / Interval for ordinary attacks), considering charge, recovery, alternate mounts and independent weapons. Use the appropriate projectile/beam/melee path. For noncombat units explicitly disable attack eligibility; do not fake zero damage if the runtime clamps it.

For a ranged primary weapon with an optional magazine, author `MagazineSize` and `MagazineReloadSeconds`. Use the effective authored primary interval, including any mount override, as the time between shots. See [Weapon magazines](README.md#weapon-magazines) for supported weapons and sustained cadence.

**Implementation references:** [Combat and weapon selection](#5-combat-and-weapon-selection), [weapon mounts](#weapon-mounts-fixed-primary-independent-secondary-nested).

### 07. Target eligibility and priorities

**Requirement:** Required.

Set ground unit/structure AllowedTargets, PreferredTarget and structure detection range deliberately; ground flags do not authorize attacking aircraft. Review air-target capability through the separate existing air/AA path and tag-based priority/bonus behavior. Test prohibited targets as well as intended targets. Do not give a unit extra targeting just because it carries a tag.

**Implementation references:** [Combat and weapon selection](#5-combat-and-weapon-selection), [unit tags](#unit-tags).

### 08. Battle Rating and Credit price

**Requirement:** Required.

Use the existing BattleRatingCalculator, evaluate effective damage and role-specific modifiers, round according to the existing standard, and save an explicit rating. Author a positive CreditPrice even for units that are not currently recruitable. Compare rating per Credit against two or three relevant units. Carbon recipes and mode eligibility are separate; never change existing prices or budgets without authorization.

**Implementation references:** [Rating and price workflow](#d-choose-an-appropriate-battle-rating-and-credit-cost-mandatory-for-new-units), [Battle Rating audit](BATTLE_RATING.md).

### 09. Full detail mesh LOD0

**Requirement:** Required.

Create or deliberately reuse a distinct, recognizable canonical low-poly 3D mesh. Use compiled dimensions and the correct local axes, origin and ground contact. Reuse cached mesh factories, shared material/UV conventions and MultiMesh batches. Preserve weapon pivots, muzzle points, animation tags, shader channels and all supported lighting/preview paths. A new unit should not simply be an indistinguishable scaled copy of another.

**Implementation references:** [Visual authoring](#6-visual-authoring-and-optional-feature-checklist), [Faction Visual Authoring](../../VISUALS/authoring.md), `VISUALS/RENDERING/FacetedSoldierMeshes.cs`.

### 10. Color palette and faction identity

**Requirement:** Required.

Use the shared faction palette; no hardcoded team colors or per-unit materials. Infantry should remain strongly faction-readable. Armored vehicles should favor neutral gunmetal/charcoal/steel, with meaningful primary faction panels and restrained secondary paint, not a fully team-colored hull. Preserve baked shading, armor UV masks and supported emissive/animation channels across meshes and previews. Do not assume the Tank Destroyer's experimental six-finish palette is universal.

**Implementation references:** [Unit Visual](UNIT_VISUAL.md), [Faction Visual Authoring](../../VISUALS/authoring.md#6-mobile-unit-visual-authoring).

### 11. Reduced and minimal mesh LOD

**Requirement:** Required for supported ground meshes.

Provide LOD1 (simplified geometry) and LOD2 (minimal recognizable geometry) for every newly created compatible ground unit and aircraft. Register its stable ID and builder in `UnitLodMeshes.cs`; do not rely on the fallback to LOD0. Return one nonempty triangle surface per tier with the canonical material, preserve silhouette/origin/faction masks and relevant motion tags, and verify triangle counts decrease from LOD0 to LOD1 to LOD2 (if a very simple mesh cannot be further reduced, document the justified exception). Keep the shared projected-size policy/hysteresis and existing type/faction buffers; no independent per-unit LOD checks. Canonical LOD0 remains the source for static previews, initial wreck geometry, shield fitting and combat mounts. Live retained wreck batches use registered lower tiers with the canonical static wreck material; shared crumble fragments have independent 8/6/4-triangle variants under the same mesh policy. Standard Tank is the original armored reference; Light Tank and Tank Destroyer also demonstrate definition-aware mounted-weapon LOD, and Light Artillery demonstrates a compiled elevated-barrel LOD; Dreadnaught demonstrates separate live weapon tiers and complete static preview/wreck tiers, Siege Ram preserves piston tags, and Twin Rocket Launcher retains authored fixed mount poses; Circle Infantry, Square Infantry, Triangle Archer, Pentagon Elite, Hexagon Siege, Long Triangle Marksman, Pikeman, H Breacher, Diamond Cavalry, Rally Commander, Interceptor, Prism Lance, Obliterator and Mobile Generator are the infantry/specialist references. The Mobile Generator preserves the shared animated reactor UV contract while reducing radial facets. AIR-LOD1/2 provide aircraft integration through UnitLodMeshes.ForAircraft and AirSquadronVisuals.AircraftLodAssets with the shared policy and XZ airframe size; V-wing and Heavy Bomber are production authored references using AirframeMeshes.CreateLod, shared aircraft material and strict cached bounds/triangle validation. Legacy/custom aircraft keep Full until compatible authored tiers exist; Worker remains intentionally deferred. For unsupported mesh architectures record the limitation and obtain approval before adding a new renderer; do not claim a fallback is a completed LOD.

**Implementation references:** [Live LOD authoring](../../VISUALS/authoring.md#adding-a-live-unit-lod-mesh), `VISUALS/RENDERING/UnitLodMeshes.cs`, `UnitLodPolicy.cs`, `FacetedSoldierMeshes.CreateTankLod`.

### 12. Strategic battlefield icon

**Requirement:** Required.

Author a dedicated or deliberately reused role-appropriate strategic symbol for every new ground unit and aircraft. Add the stable ID to `StrategicSymbols.Custom` unless an explicitly justified shared category symbol is suitable. Choose the appropriate size profile, simple centered normalized X/Z perimeter, correct winding and negative-Z nose; use minimal interior markings. Keep shared faction tint, outlines, concealment and icon batching; no individual sprite nodes. Verify strategic view hides the appropriate 3D representations and restores the active 3D LOD on zoom-in. Category fallback is supported by code but must not be silently treated as finished custom artwork.

**Implementation references:** [Strategic icon authoring](../../VISUALS/authoring.md#adding-a-strategic-unit-icon), `VISUALS/RENDERING/StrategicSymbols.cs`, `VISUALS/CAMERA/StrategicViewSettings.tres`.

### 13. Menu thumbnails and previews

**Requirement:** Required.

Check the canonical full-detail static/rest-pose mesh and faction tint in Entity Editor, level painting and deployment, Skirmish briefing, Campaign roster/recruitment, tactical selection and Benchmark selectors wherever the unit is available. Include applicable mounted geometry in static previews. Ground thumbnails use existing mesh/silhouette paths; aircraft have separate AircraftMesh/AircraftIcon options. Strategic symbols are not menu thumbnails; do not create redundant textures for ground units where the shared thumbnail renders the model.

**Implementation references:** [Editors and placement](#7-editors-placement-recruitment-and-production), `BENCHMARK/UI/UnitPlacementBar.cs`, `UI/Menus/LevelBriefing.cs`, unit editor preview.

### 14. Collision footprint and vertical hitbox

**Requirement:** Required.

Confirm the compiled outline/footprint, height and grounded body agree with the authored model. Review the shared height-aware projectile collision path for tall/short models, terrain and both direct/splash behavior as applicable. Decorative barrels and aerial antennas need not become hitboxes. Check clearance, bridge limits, movement/separation and muzzle alignment; do not change collision when switching LODs or tactical icons.

**Implementation references:** [Physical size, movement and collision](#4-physical-size-movement-and-collision), [projectiles](../PROJECTILES/README.md), `GAMEPLAY/PROJECTILES/Shared/ProjectileSystem.cs`, `GAMEPLAY/SIMULATION/SpatialGrid.cs`.

### 15. Weapons and mounts

**Requirement:** Where applicable.

Reuse existing typed mount resources and authored pivots, muzzle/casing port, facing, traverse, alignment, minimum/maximum range, cooldown, recoil and target masks. Distinguish replacement primary from independent secondary or alternating barrels; no duplicate shots. Check projectile origin against the actual barrel at rest and while aimed/recoiling, and preserve static preview completeness.

**Implementation references:** [Weapon mounts](#weapon-mounts-fixed-primary-independent-secondary-nested), `DEFINITIONS/RocketMount.cs`, `Tank.tres` (primary cannon and roof minigun).

### 16. Movement and attack animations

**Requirement:** Where applicable.

Select existing applicable walking/gait, melee attack, turret aim, barrel recoil, chassis motion and flight feedback. Assess terrain-aligned visual tilt using the shared renderer (see [Natural slope movement limits](#natural-slope-movement-limits)); visual tilt is not the permitted climbing angle. Preserve visual/simulation separation and use accepted attack events, shared shaders, cached meshes and instance data. Do not create per-unit animation nodes/timers. Reuse shared animation rate LOD once actually implemented; until then do not claim ANIMLOD1 support or introduce a separate scheduler. Assess hidden/strategic cosmetic work and report unsupported cases.

**Implementation references:** [Visual feature checklist](#6-visual-authoring-and-optional-feature-checklist), [feedback](../../VISUALS/FEEDBACK/README.md).

### 17. Projectiles and visual effects

**Requirement:** Required assessment; author effects where applicable.

**Reuse-first contract (mandatory for any new or modified effect).** Read [VFX Authoring](../../VISUALS/VFX_AUTHORING.md) before designing effects. Inspect the existing typed resources, compiled style and actual emitter/event path. Select an existing preset or author a new style resource with different tint, faction blend, size, lifetime, intensity or other supported parameters. Do not duplicate a renderer, shader, pool, node or particle system merely for a different appearance. Use a shared `.tres` preset for intentional reuse across definitions, or an embedded subresource for a unique look. Never edit a shared preset/projectile in place if that unintentionally changes another unit or building. Unset optional resources preserve legacy appearance.

Visual scale, radius and duration are presentation only. Keep blast/damage radius, attack rate, targeting, shield coverage, collision, status duration and accepted-shot/hit events authoritative and unchanged unless explicitly requested. Compile style resources once at catalog initialization; reuse shared materials and bounded pools, respect master switches, existing admission limits and LOD rules, and avoid hot-loop resource loading or cosmetic RNG altering simulation. Preview through the production path in Entity Editor → Effects where supported; reload battle to apply compiled resource changes. Report style owner, assignment, parameter values, actual event and any unsupported preview/LOD paths. A style field is not proof of a new emitter.

| Effect | Existing authoring path |
| --- | --- |
| Impact ring | Projectile `ImpactShockwave` → `ShockwaveStyle`: initial/final radius scale, tint, faction blend, opacity, duration |
| Impact flash/burst | Projectile `ImpactBurst` → `ExplosionBurstStyle`: scale, duration, intensity, OverrideTint/Tint |
| Launch flash | Projectile `LaunchMuzzleFlash` → `MuzzleFlashStyle`: scale, duration, intensity, tint; retain UseLaunchEffects |
| Projectile ribbon | Projectile `LaunchTrail` → `TrailStyle`: width, length, intensity, optional tint |
| Projectile smoke | Projectile `LaunchSmokeStyle`, `FlightSmokeStyle` → `SmokeStyle`; retain existing launch/wake enable flags |
| Unit firing smoke | Unit `WeaponSmoke` → `SmokeStyle` (existing tank/roof weapon emitters) |
| Aircraft effects | Unit `AircraftTrail`, `AircraftExhaustSmoke`, `AircraftCrashSmoke`; only supported existing aircraft emitters |
| Guided AA ribbon | Unit `InterceptorTrail` → `TrailStyle` on existing interceptor path |
| Contact feedback | Projectile `ImpactSparks`, `ShieldRicochet` → `ContactEffectStyle`: tint, opacity, scale, lifetime scale; existing hit/ricochet eligibility still applies |
| Other effects | Shared specialized casings, tracks, fire, wrecks, ground glow, beams, death fragments and melee feedback; inspect current owner rather than inventing style exports |

Reuse the closest projectile and its compiled visual styles where appropriate; if it needs a different look for only this unit, use an independently authored projectile resource with unchanged gameplay fields, or an existing supported override. BroadsideWarhead is a working projectile style example. The unit's damaging stomp and rally are distinct gameplay events; UnitDefinition does not currently expose a general ShockwaveStyle for them. If an approved unit ability needs a cosmetic pulse, call the existing battle-local ShockwaveRenderer with a compiled style at the existing event; add a typed resource/compile connection to that owner only when needed and authorized. Do not use ShockwaveBaseRadius or a damage setting simply to resize a cosmetic ring.

**Implementation references:** [VFX Authoring](../../VISUALS/VFX_AUTHORING.md), [Combat selection](#5-combat-and-weapon-selection), [projectiles](../PROJECTILES/README.md), [visual feature checklist](#6-visual-authoring-and-optional-feature-checklist).

### 18. Cosmetic effect LOD

**Requirement:** Required assessment; register supported effects.

Assess the cost and relevance of each enabled cosmetic effect at Full, Reduced, Minimal and strategic zoom. Reuse `UnitEffectLod.cs` for supported kinds. At this review ShellCasing is the only registered kind and standard Tank suppresses new casing emissions at Reduced and Minimal; compatible newly authored casing emitters should register the same or deliberately chosen threshold. Keep existing authored toggle and valid event checks, gate before allocation/randomization, let existing pooled effects finish normally, and never change gameplay, damage, targeting, simulation RNG or essential combat indicators. For unsupported kinds record the limitation and request a separately scoped shared integration rather than inventing an effect system.

**Implementation references:** [Effect LOD authoring](../../VISUALS/authoring.md#opting-a-cosmetic-effect-into-unit-lod), `VISUALS/RENDERING/UnitEffectLod.cs`, `UnitVisualConfig.tres`.

### 19. Death effects and wreckage

**Requirement:** Where applicable.

Use the shared death feedback path and select ordinary fragments, cosmetic wreck, navigation-blocking wreck, burning wreck or aircraft crash according to the role and current support. Review tier, footprint, burial/scale, clearance, crushing and cleanup. Verify retained unit wrecks reuse registered adaptive geometry without changing the charcoal finish or navigation footprint; unregistered types fall back to the canonical wreck. Shared crumble fragments already use camera-adaptive batch meshes. Tread marks and wreck fires are deliberate opt-ins, not required for infantry. Keep existing capped pools and distinguish visual wrecks from navigation collisions; no permanent unbounded clutter.

**Implementation references:** [Visual feature checklist](#6-visual-authoring-and-optional-feature-checklist), [feedback](../../VISUALS/FEEDBACK/README.md).

### 20. Special abilities

**Requirement:** Where applicable.

Reuse data-driven cleave, charge/trample, target-tag bonuses, shields, beams and other existing mechanics. Check actual feature registration for ID-specific support (rally, anti-air, some mounts). Do not enable all abilities by default or copy an incompatible scheduler. New substantial mechanics require separately authorized scope and an appropriate shared master toggle with dormant disabled behavior.

**Implementation references:** [Combat and weapon selection](#5-combat-and-weapon-selection), [CodePreferences](../../CodePreferences.md).

### 21. Catalogue registration

**Requirement:** Required.

Add the definition once to the default catalogue Definitions collection. Set Domain to Air for aircraft. Ground units append stable ID/index/OrderedIds without reordering existing values. Inspect compatibility fallback, compiled arrays and counts, any ID/shape-specific logic and reinforcement append path. Register meshes, icons and effect LOD separately; a `.tres` alone is not a complete unit.

**Implementation references:** [Ground registration](#b-register-ground-units-correctly), [aircraft registration](#c-aircraft-are-a-separate-registration-path).

### 22. Editor and deployment integration

**Requirement:** Required for supported workflows.

Confirm catalog-driven unit list, editable fields, mesh previews, tags, save/reload, placement clearance, faction painting, deployment, formation/opening orders, strength reporting and reinforcement lifecycle. Check Benchmark and Test Clash; inspect separate aircraft workflows. Preserve old levels and stable IDs; document unavailable paths rather than expanding scope automatically.

**Implementation references:** [Editors and placement](#7-editors-placement-recruitment-and-production).

### 23. Recruitment and production

**Requirement:** Where authorized.

Give the unit a valid individual Credit price regardless of eligibility; only add recruitment/unlocks, Conquest availability or Fortress Defense Carbon recipes when requested or explicitly part of the approved design. Do not silently add a unit to starting forces or alter existing level budgets. Check existing Skirmish eligibility and estimator behavior. State which modes can currently use or purchase it.

**Implementation references:** [Rating and price workflow](#d-choose-an-appropriate-battle-rating-and-credit-cost-mandatory-for-new-units), [mode integration](#7-editors-placement-recruitment-and-production).

### 24. Performance and lifecycle

**Requirement:** Required.

Use shared compact simulation arrays, cached meshes/materials, existing MultiMesh batches, spatial queries and bounded effect pools. No per-soldier nodes, lights, materials, timers, new unbounded scans or independent per-frame work. Ensure spawn, reinforcement, death, reset, pause and scene-exit behavior remain coherent. New substantial optional features use existing config/master-toggle conventions; disable collection and updates early when off. Report measured performance only when actually measured.

**Implementation references:** [Performance and validation](#8-performance-lifecycle-and-validation), [CodePreferences](../../CodePreferences.md).

### 25. Validation and completion criteria

**Requirement:** Required.

Source-check the definition, enum values, registration, tags, stats, mesh material and LOD assets, strategic symbol and effect rules. In owner-side Godot checks force LOD0/1/2 and effect Full/Reduced/Minimal, compare strategic icons vs 3D at the same zoom, verify faction colors, concealment, return to 3D, preview/weapon/footprint alignment and relevant combat. Use Shift+F4 for LOD/icon/effect diagnostics; compare only like-for-like workloads. AI performs focused review and at most one practical C# build per CodePreferences; owner visual/gameplay/FPS validation remains pending unless actually performed.

**Implementation references:** [Performance and validation](#8-performance-lifecycle-and-validation), [visual guide](../../VISUALS/authoring.md).

### 26. Documentation and AI handoff

**Requirement:** Required.

Update the unit README and affected feature notes; append one concise devlog entry for source implementation. Report stable ID, reference unit, key authored stats/tags, price and rating, all visual representations and registration, optional capabilities, availability by mode, validation performed and remaining checks. For every requirement mark Implemented/Existing reuse, Not applicable (reason), or Blocked/Not verified (reason). Do not silently skip required items; ask for scope approval before solving unsupported infrastructure. Commit/push as authorized and preserve unrelated work.

**Implementation references:** [AI delivery checklist](#9-ai-delivery-checklist), [CodePreferences](../../CodePreferences.md).

## Technical implementation reference

The following original technical sections retain the detailed resource fields, registration rules, calculator workflow, feature owners and integration constraints. Use them alongside the numbered requirements above.

## 0. Mandatory reading and scope

Before adding or materially changing a unit, read [root README](../../README.md), [CodePreferences](../../CodePreferences.md), [endgoal](../../endgoal.md), [unit catalogue guide](README.md), [visual authoring guide](../../VISUALS/authoring.md), [VFX Authoring](../../VISUALS/VFX_AUTHORING.md), and any applicable AGENTS.md. Read the relevant combat, projectile, navigation, shields, production and deployment guides linked below, then inspect the actual live source and nearest existing unit definition. For a tower use the separate [Tower Implementation Standard](../../WORLD/BUILDINGS/TOWER_IMPLEMENTATION_STANDARD.md).

Confirm the requested role, size tier, attack target categories, intended game modes, reusable abilities and optional visual features. Use the owner's requested numbers when given; otherwise choose and clearly report provisional defaults based on the closest existing units. Do not infer that a new unit should have every available effect or be available for purchase in every mode.

## 1. Source ownership and the shortest path to a new unit

| Responsibility | Current owner |
| --- | --- |
| Editable identity, stats, abilities | `DEFINITIONS/UnitDefinition.cs`, one `DEFINITIONS/<Name>.tres` per unit |
| Weapon mounts | `DEFINITIONS/RocketMount.cs` and typed subresources |
| Ground roster and compiled stats | `CATALOG/DefaultUnitCatalog.tres`, `CATALOG/UnitCatalog.cs` (UnitOutline, UnitStats, RuntimeUnitCatalog) |
| Ground simulation | `../SIMULATION/UnitState.cs`, MovementSystem, SpatialGrid, shared separation |
| Attacks | `../COMBAT/CombatSystem.cs`, StructureCombat, AreaDamage, DamageMatrix and existing feature owners |
| Projectile assets | `../PROJECTILES/Types/<Name>/<Name>.tres`; shared ProjectileDefinition, ProjectileCatalog, ProjectileSystem, ProjectileRenderer |
| Ground meshes | `../../VISUALS/RENDERING/FacetedSoldierMeshes.cs`, ArmyRenderer, shared armor/animation shaders |
| Visual configuration | `UnitVisualConfig.cs` and `UnitVisualConfig.tres` |
| Editor | `../../addons/unit_editor/UnitEditorPanel.cs`, UnitEditorPanel.Fields.cs, UnitEditorPreview.cs |
| Deployment | `../DEPLOYMENT/`, `../../UI/Editor/LevelEditor.Deployment.cs`, `../../BENCHMARK/` |
| Aircraft | Catalogue Definitions with Domain = Air; `../COMBAT/AIR/AirSquadron.cs`, AirSquadronVisuals, existing aircraft effects |
| Strength authoring | `CATALOG/BattleRatingCalculator.cs`, `BATTLE_RATING.md`, `../../UI/Editor/BattleRatingControls.cs` |
| Recruitment/production | `../../LEVELS/AutoBattler/PROGRESSION/DefaultAutoBattlerRecruitment.tres`, `../PRODUCTION/ProductionRecipes.cs`, `../PRODUCTION/FabricatorRecipes.tres` |
| Budget Skirmishes | `../../LEVELS/Runtime/SkirmishArmyBudget.cs`, `../../LEVELS/Runtime/SkirmishForceEstimate.cs`, `../../UI/Editor/SkirmishBudgetEstimator.cs` |

Prefer the smallest change: copy a nearby definition, reuse an existing outline and weapon behavior, register the new ID, and add a distinct cached mesh if needed. Extend an existing typed resource and shared runtime only when the requested behavior cannot be expressed by existing data. No parallel unit class hierarchy or node/scene per soldier.

## 2. Existing roster as reference

The following is the reviewed catalogue, not a balance prescription. Ground types have 22 dense runtime indices (0–21) at this review; aircraft use a separate compiled view. Use the current resources for exact values. The tier is physical interaction class, not purchase price or automatic power ranking.

| Definition file (under DEFINITIONS/) | Stable ID | Tier | Design / reuse reference |
| --- | --- | ---: | --- |
| CircleInfantry.tres | circle_infantry | 1 | Cheap general-purpose melee, round robot, sword and gait |
| SquareInfantry.tres | square_infantry | 1 | Strong melee, hammer and cosmetic shield |
| TriangleArcher.tres | triangle_archer | 1 | Fragile ranged infantry, LaserBolt, spread/forest deflection |
| DiamondCavalry.tres | diamond_cavalry | 1.5 | Fast flanker, charge and trample |
| PentagonElite.tres | pentagon_elite | 2 | Slow elite melee, cleave and axe |
| HexagonSiege.tres | hexagon_siege | 3 | Heavy cleave, periodic stomp, opt-in blocking wreck |
| ChevronArtillery.tres | chevron_artillery | 3 | Indirect explosive fire, units and buildings |
| HBreacher.tres | h_breacher | 1.5 | Twin ram melee, structure preference |
| LongTriangleMarksman.tres | long_triangle_marksman | 1.5 | Longer-range precision infantry, LongLaserBolt |
| Worker.tres | worker | 3 | Noncombat utility, small economic rating floor (30 in BATTLE-RATING2), Citadel worker production |
| Pikeman.tres | pikeman | 1 | Single-target melee bonus versus Cavalry |
| Dreadnaught.tres | dreadnaught | 5 | Super-heavy melee hull, independent miniguns and rocket cannon |
| TwinRocketLauncher.tres | twin_rocket_launcher | 2 | Fixed alternating mounts, indirect splash |
| PrismLance.tres | prism_lance | 3 | Charged, piercing beam |
| MobileGenerator.tres | mobile_generator | 2 | Melee support and shield aura |
| Obliterator.tres | obliterator | 2 | Single-target first-hit bonus |
| SiegeRam.tres | siege_ram | 3 | Structures-only melee, tracked vehicle |
| Interceptor.tres | interceptor_infantry | 2 | Melee plus guided anti-air launcher |
| RallyCommander.tres | rally_commander | 2 | Timed allied rally pulse |
| Tank.tres | tank | 4 | Independent primary cannon, nested roof minigun, tracks/casings |
| LightTank.tres | light_tank | 3.5 | Smaller swept tracked hull, single independent cannon, smaller shell |
| TankDestroyer.tres | tank_destroyer | 5 | Fixed low casemate, ±15° frontal cannon, direct shell |
| VWing.tres | v_wing | 1 (air) | Air interceptor |
| HeavyBomber.tres | heavy_bomber | 2 (air) | Ground-attack aircraft, payload and exhaust |

Suggested design workflow: select a role first, compare health, damage, interval, range, speed, tier, footprint and BattleRating against 2–3 neighbors, then document trade-offs. A support unit's contribution need not be reflected by direct DPS alone. Do not silently tune the neighbors.

## 3. Definition and catalogue registration

### A. Author a typed resource

Create a PascalCase file in DEFINITIONS/ with a unique stable snake_case Id, human DisplayName, short Role, BattleRating, Shape, Width, Height, SizeMultiplier, SizeTier, movement, defense and attack settings as appropriate. Use [Export] fields, not hardcoded scattered values. Godot enum integers in .tres are serialized values: verify the current enum before assigning a number. Existing shapes are reusable; Tank and Siege Ram both use SiegeRam shape (15), and the Commander reuses Pentagon. A new outline is only necessary when existing geometry cannot represent the role.

- BattleRating is the saved strength estimate used for painted strength, roster presentation and Skirmish balance, not the purchase price. Follow the rating and pricing workflow in section 3D and the [Battle Rating audit](BATTLE_RATING.md); save the chosen rating explicitly. Worker uses a small economic floor.
- Interval is seconds between attacks (not attacks per second). Verify compiled effective speed, since the catalogue applies the global movement multiplier.
- Health, normal attack Damage, Speed and other positive fields may fall back to defaults when invalid or zero. A truly noncombat unit uses AllowedTargets = None, as Worker does.
- Keep all factions on the same definition and allow the shared palette to supply visual identity.

### Unit tags

Use **Unit Tags** in the in-game Entity Editor to assign independent checkboxes to a ground or aircraft definition, then choose **Save to Project**. Assigned tags appear under the mesh preview in category colours. Unit Class contains Infantry, Vehicle, Tank and Aircraft. Combat Style contains Melee and Ranged. Utility contains Fighter, Support and Anti-Air.

`UnitDefinition.Tags` serializes the shared `UnitTags` bitmask. Each bit has a stable value. Preserve existing bit assignments when extending the vocabulary. Categories organize the editor. For example, Vehicle and Tank can both be checked. Assignments are explicit and independent of SizeTier, weapon eligibility and role text. Empty tags remain valid for legacy/custom definitions, but assign appropriate tags to every newly authored unit. All 24 stock definitions are now classified. Every tank must explicitly carry both Vehicle and Tank; non-tank ground vehicles carry Vehicle only, and aircraft carry Aircraft rather than Vehicle. Anti-Air (`AntiAir`, bit 8) marks explicitly designated anti-air specialists; the ground Interceptor carries Infantry, Melee, Ranged, Fighter and Anti-Air. Walker (bit 9) identifies legged vehicles explicitly classified as walkers; Strider retains Vehicle, Ranged and Fighter alongside Walker. The tag alone grants no locomotion, clearance or tilt behavior. Mixed-weapon units may have both combat style tags. Noncombat Workers have no combat style. Support specialists need not be tagged Fighter merely because they can attack. Tier remains independent. Tags are classification metadata, not automatic weapon permissions or new combat behavior. Adding a tag requires an unused stable enum bit and an entry in `UI/GameplayHUD/UnitTagPresentation.cs`; keep the shared editor and targeting UI in sync.

Use `RuntimeUnitCatalog.HasTag`, `HasAnyTags` or `HasAllTags` with a compiled type index. Ground simulation can use its existing numeric `UnitState.Type` directly. Outside combat loops, `TryResolveTagType` also resolves authored aircraft IDs to the shared tag index. Tag type indices are runtime handles. Persist stable unit IDs or the authored bitmask as appropriate.

### B. Register ground units correctly

The current catalogue is **not fully dynamic**: adding a .tres alone is insufficient.

1. Add the resource to DefaultUnitCatalog.tres's Definitions array (unique ext_resource ID; maintain resource counts).
2. Append the new stable ID constant, byte index and OrderedIds entry in RuntimeUnitCatalog. Never renumber or reorder existing runtime indices or serialized UnitShape values. Existing ground indices are 0–21 at this review. Keep arrays based on Count/OrderedIds.Length; audit any fixed counts and byte limits.
3. Follow the existing missing-definition fallback for older/custom catalogues. Do not overwrite custom overrides. The constructor requires unique IDs, a complete known ground set and at least one melee unit; Dreadnaught shape is reserved for its own ID.
4. Compile settings once at battle start. Check MaxFootprint, MaxSpeed, mesh array order, feature-state allocation and reinforcement append paths. Save formats reference textual IDs, not new numeric indices.
5. If a new UnitShape is approved, append its enum entry; update UnitOutline construction/vertices/footprint and rendering dispatch together. Inspect all shape-special cases, not only the preview.

### C. Aircraft are a separate registration path

Use the Aircraft array in DefaultUnitCatalog.tres, not the ground OrderedIds list. Reuse UnitDefinition for authoring but inspect AirSquadron's flight, dogfight, bomb registration, altitude, target eligibility and crash cleanup. AircraftMesh/AircraftIcon, CanTargetAircraft, CanBombGround and BombProjectile are existing fields. AirSquadronVisuals selects an authored mesh or existing fighter/bomber fallback; enhanced V-wing and bomber art/exhaust have ID-specific hooks. Do not assume a new aircraft automatically gets those effects, ground movement or ground recruitment. Verify aircraft placement, faction lists, AA targeting and applicable battle modes separately. Follow AIR1 and live runtime; planned features are not proof of implementation.

### D. Choose an appropriate Battle Rating and credit cost (mandatory for new units)

**Keep three independent authoring decisions:** SizeTier is physical interaction class; BattleRating estimates combat effectiveness; purchase cost controls economic balance. Neither tier nor rating is an automatic price. Read the live [Battle Rating audit](BATTLE_RATING.md) and [production guide](../PRODUCTION/README.md) alongside this standard before choosing either rating or cost.

#### Step 1 — Calculate and review the rating

- Establish the intended role, HP, damage, actual firing cadence, target restrictions, range, movement, special abilities and weapon mounts first. Compare with two or three nearby units (including a possible counter or alternative in the same role).
- Use the existing `CATALOG/BattleRatingCalculator.cs` as the baseline, not an independent formula. Its current calculation is `100 × ((HP / reference HP) × (effective DPS / reference DPS))^0.70`, normalized to the live Circle Infantry definition (reference rating 100). It uses compiled weapon stats and documented expected-hit/uptime assumptions, not maximum theoretical AoE damage.
- Include primary and genuinely independent secondary weapon DPS; do not double-count replacement primary mounts or alternating barrels. Include charge plus recovery for Prism, expected splash/falloff, cleave and shockwave replacement cadence, conditional trample/first-hit/anti-cavalry damage, and actual target eligibility. Support/aircraft/structure-only roles require careful specialist review; don't assume ordinary ground DPS captures their value.
- Review the existing specialist factors and floors in the calculator and BATTLE_RATING.md. The Worker economic floor is 30 and the ordinary baseline floor is 10. Some assumptions are ID-specific (Tank alignment, Dreadnaught prow/legacy guns, Commander, Interceptor, H Breacher); a new unit with analogous mechanics does not automatically inherit every factor. Inspect the compiled behavior, extend the shared calculator only if needed for the approved role, and document any new assumption.
- Apply the documented specialist factor and optional author adjustment before rounding. Round **up** to increments of 10 below 500, 50 from 500 to below 1,000, and 100 thereafter, preserving exact multiples and respecting the existing 0–1,000,000 rating range.
- Save the final `BattleRating` in the unit's .tres. The calculator is an authoring recommendation, not a runtime stat multiplier. In the Entity Editor use Calculate Recommended Rating / Apply Recommended Rating (shared `BattleRatingControls`, adjustment 0.1–5×), then save; the owner can also enter a manual rating. The Godot editor add-on lists aircraft; the in-game editor's unit-test workflow remains ground-only. Do not overwrite manual ratings on unrelated edits or recalculate an existing roster without authorization.
- BATTLE-RATING2 examples (snapshot, not fixed balance requirements): Circle 100, Square 240, Hexagon 2,200, Tank 5,600, Dreadnaught 14,900, Mobile Generator 290. Check live resources before using a figure; the audit is not a promise of current stats or win probability.

#### Step 2 — Author a per-unit Credit price

- Give every ground and air definition a positive `CreditPrice` in its existing resource. A zero price means unconfigured and disables purchases. Credits are independent of Battle Rating and physical size. Compare cost per unit and rating per Credit with comparable roles.
- A purchase costs quantity × Credit price. Missions uses its explicit recruitment roster and unlock list. Budget Skirmishes use their existing purchase roster and authored scenario restrictions. Conquest uses its existing batch availability and sizes.
- Fortress Defense keeps its independent `FabricatorRecipes.tres` Carbon costs, batch sizes and production durations. Add production recipes only when that unit is intended to be produced.

#### Step 3 — Check impact on Skirmish authoring

- `SkirmishForceEstimate` totals saved ratings × authored Red quantities (ground, staged/legacy reserves and aircraft). Defense count is reported separately. `SkirmishArmyBudget` uses the same saved ratings for live Blue selection strength and the exact shared batch-price arithmetic for purchases.
- `UI/Editor/SkirmishBudgetEstimator.cs` calculates equivalent Red cost; for an unpriced ground unit with a comparable priced role it estimates cost using rating and a comparison selected by tier then rating. Unknown/uncomparable units (including unpriced aircraft) make the recommendation incomplete. Estimates are not purchasable prices.
- The reference budget is **Red equivalent cost only**. The illustrative Blue mix chooses the lower median rating-per-credit offer within each eligible role and distributes budget and capacity among those role representatives. It is advisory: never increase the budget to make that mix reach parity. Warn about shortfalls, eligibility/capacity limits and affordable single-type purchases above 125% of Red rating. This is a heuristic, not a combat prediction or optimal army search. Respect whitelist, positive recipes, ground/air availability, Blue limit and arena slots. Difficulty and manual adjustment apply to Red equivalent cost; suggested credits round upward to 50 below 5,000 and 100 thereafter.
- The Level Editor's Apply Suggested Budget changes the draft Starting Credits; normal Map Settings apply/save persists `SkirmishCredits`. Rating or recipe changes affect future estimates and live shopping, **not** previously authored budget values automatically. Flag affected existing maps for owner review when a unit is materially rebalanced; do not change their budgets without authorization.
- All recommendations run during authoring or roster changes. Combat continues to use the saved/compiled integer rating without per-soldier rating calculations.

## 4. Physical size, movement and collision

- SizeMultiplier controls linear physical size, normally clamped to 0.5–3.0. UnitOutline.EffectiveSize and FromDefinition compile the footprint; Height and melee Reach scale with it. Ranged Reach is authored weapon range, not multiplied simply because a model grows. Mount positions/muzzle/casing/recoil distances use the compiled size. Shockwave base radius scales with size. Avoid applying the multiplier again in rendering.
- SizeTier is independent of the size multiplier. Runtime rounds to half-tier increments with a minimum of 1. Use existing tiers 1, 1.5, 2, 3, 4, 5 as references. A two-tier gap anchors a heavier unit against the lighter unit's shove (CanShove). Do not bypass tier-aware separation, yielding or trample.
- Collision follows the compiled outline/circular footprint, not every decorative bevel, gun or antenna. Keep the rendered hull grounded, preserve painter clearance, bridge width restrictions and navigation around obstacles. A visually dramatic extension may need explicit clearance/muzzle review.
- Reuse Speed, AccelerationSecondsOverride, TurnDegreesPerSecond and existing ground movement/terrain modifiers. Do not add a separate Update loop for each unit. Circular infantry may be visually oriented without changing its rotationally symmetric simulation.
- When resizing an existing unit, check old authored placements, dense formations, separation and turret alignment. Never change tier, damage or weapon range unless requested.

Read [navigation](../NAVIGATION/README.md), [simulation](../SIMULATION/README.md), [deployment](../DEPLOYMENT/README.md), and [UNIT1](UNIT1_SIZE_SCALING_PLAN.md) for context; use live implementation for current contracts.

### Natural slope movement limits

**Required for newly authored ground units.** Set `MaximumSlopeDegrees` explicitly in the unit's `.tres` resource. It is exported by `DEFINITIONS/UnitDefinition.cs` with a 0–90° range and 1° Inspector step; `RuntimeUnitCatalog` clamps the compiled value to 0–90° (fallback 90°). Angles measure terrain inclination from horizontal, not percentage grade, turn rate, chassis pitch or maximum map elevation. The 90° default deliberately imposes no natural slope restriction; it does not bypass other obstacles. A slope strictly above the limit is a potential movement blocker, subject to conservative occupancy and footprint clearance.

**Existing authored ground reference values — checked 2026-12-02, main at `c665526`:**

| Maximum slope | Current units | Authoring reference |
| ---: | --- | --- |
| 50° | Circle Infantry, Square Infantry, Triangle Archer, Pikeman | Light, agile Tier 1 infantry |
| 45° | Pentagon Elite, H Breacher, Long Triangle Marksman, Obliterator | More substantial infantry |
| 40° | Diamond Cavalry, Worker, Interceptor, Rally Commander | Mounted/mobile and utility roles |
| 35° | Hexagon Siege, Twin Rocket Launcher, Prism Lance, Mobile Generator, Light Tank | Heavier equipment and light armor |
| 30° | Chevron Light Artillery, Siege Ram, Standard Tank | Heavy or less agile ground platforms |
| 25° | Dreadnaught, Tank Destroyer | Heaviest tracked/armored roles |

These are existing authored values, not a universal tier formula or authorization to rebalance them. Choose the closest role/locomotion reference and account for mass, footprint and tactical purpose. Keep the six existing angle profiles where reasonable to avoid unnecessary occupancy and navigation-profile compilation. Both deployable aircraft (V-wing, Heavy Bomber) omit the field and retain the inherited 90°; it is not used by their flight simulation.

**Activation and runtime contract**

- Both gates must be true: shared simulation `EnableNaturalSlopeMovement` and level metadata `EnableNaturalSlopeMovement`. The checked-in `GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` currently explicitly enables the master; the C# fallback and legacy level metadata without an explicit value remain off. Newly created blank levels opt in by default. Use **Map Settings → Map → Use unit slope limits on this map** to enable or disable the map gate. The generator's natural-cliff/traversability preview angle is not a unit stat or a saved global movement threshold. Generated-map opt-in follows its existing review/finalize/save flow. Reopen the editor or battle after changing the shared setting or unit definitions.
- `WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs` compiles occupancy from finalized terrain once per distinct restricted ground angle and reuses it in the shared movement field. `WORLD/OBSTACLES/ObstacleField.cs` selects movement occupancy via `ForUnit` / `ForMovementProfile` using the compiled angle and tier. Preserve the existing bounded router, footprint clearance, exact contact, bridge/deck and trench crossing overrides and other terrain obstacles. Do not reuse slope-only blockers as line-of-sight, cover or projectile blockers.
- Compilation is bounded (including a shared 4,096 slope-rectangle ceiling); overflow fails explicitly rather than silently dropping restrictions. Prefer reusing profiles over unique arbitrary angles for every unit. No per-soldier heightfield slope scan or extra pathfinding system. Check both legal and too-steep terrain, approach clearance, authored placement, reserve entry and reinforcements. The generator's raw slope preview is not proof of legal placement or connectivity.
- Author the value in the resource/Inspector and verify the compiled stat. The runtime Entity Editor does not yet list it explicitly in General → Movement; its field grouping has an Advanced fallback. The legacy addon Movement panel also lacks a dedicated slope control. Do not claim a dedicated movement slider exists until wired and tested.

**Separate visual terrain alignment:** `ArmyRenderer.TryTerrainTilt` is a cosmetic response to the terrain height gradient, independent of the movement limit and activation gates. It skips tier ≤ 1, airborne ground units and terrain without elevation. For other units the visual tilt cap is 35° for Vehicle-tagged units; other units use a damped gradient (0.45 multiplier) capped at 15°. The optional per-unit `TerrainTiltPercent` defaults to 100 and compiles to a 0–1 multiplier of the final capped rotation angle. Zero skips terrain-gradient sampling for tilt, and only partial values interpolate the original rotation. Strider uses 25% (up to 8.75° instead of 35°). This affects the entire rendered chassis, including legs, not per-leg grounding; feet can clip or float on steep terrain. Independent Dreadnaught weapon visuals share the same helper. Actual combat origins, hit geometry, heavy-impact reactions and movement remain unchanged. Strategic icons do not use this chassis tilt. Use the shared path rather than individual per-unit tilt code; a tank's visual cap does not grant permission to climb a steeper slope. Preserve the existing terrain/trench grounding and weapon-mount visual alignment.

**Source references:** [Terrain runtime and authoring notes](../../WORLD/TERRAIN/README.md), [terrain navigation roadmap](../../plans/Navigation/NAV-AND-NATURAL-TERRAIN-ROADMAP.md), `CATALOG/UnitCatalog.cs`, `../../WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs`, `../../WORLD/OBSTACLES/ObstacleField.cs`, `../../VISUALS/RENDERING/ArmyRenderer.cs`. Live resource values and master settings take precedence over earlier roadmap notes describing the dormant/default-off development phase. Source reviewed; runtime navigation and visual acceptance remain owner checks.

## 5. Combat and weapon selection

| Desired behavior | Reuse |
| --- | --- |
| Ordinary melee | Style = Melee, Damage, Interval, Reach, MeleeFacingAngleDegrees; shared contact and facing checks |
| Bonus damage against a unit tag | DamageBonusTargetTag + DamageBonusTargetMultiplier (Tank Destroyer). Evaluated per ground victim for direct and splash weapon hits before mitigation. |
| Anti-specific-unit melee | MeleeBonusTargetId + MeleeBonusMultiplier (Pikeman) |
| First strike against each enemy | FirstHitMultiplier, single-target melee only (Obliterator) |
| Cleave | CleaveEnabled, CleaveExtraReach, CleaveAngleDegrees, CleaveSecondaryFraction, CleaveMaxAdditionalTargets (Pentagon, Hexagon) |
| Periodic radial secondary attack | ShockwaveEveryAttacks, ShockwaveBaseRadius, ShockwaveDamage, ShockwaveOuterDamage, ShockwaveRespectsCover (Hexagon) |
| Charge/trample | TrampleEnabled and existing run-up, distance, efficiency, hit-cap and resistance fields (Cavalry) |
| Ordinary direct ranged | Style = Ranged, Projectile, Reach, MinimumFireRange, AimSpreadDegrees, ForestDeflectionChance (Archer/Marksman) |
| Indirect splash | ProjectileDefinition obstacle/arc/explosion settings and existing AreaDamage path (Light Artillery, rockets) |
| Beam | PrismBeamEnabled and charge/radius/max-hit/flash fields (Prism Lance); not a normal projectile |
| Buildings-only attack | AllowedTargets = Structures, PreferredTarget = Structures (Siege Ram) |
| Support shield | ShieldEmitterEnabled and ShieldRadius/Capacity/RegenerationPerSecond/DecayPerSecond (Mobile Generator) |
| Commander buff | RallyPulse, Commander registration and actual recipient list (Rally Commander; not currently a generic exported rally flag) |
| Ground anti-air | Existing Interceptor and AirSquadron integration; inspect ID-specific registration before extending |

TargetCategory flags are None=0, Units=1, Structures=2, Both=3; TargetPreference is a separate setting, not a restriction. Ground AllowedTargets is not an aircraft-target flag. Set structure detection range and actual firing range deliberately; check both unit and structure paths. Prism's compiled target mask is limited to units. PreferredTarget can be interpreted differently by the mode, so test the relevant shared combat path rather than assuming identical target priorities.

DamageType and ArmourClass resolve through the shared DamageMatrix; Armour is a fraction in 0–1. UnitDamagePercent and StructureDamagePercent use -1 to retain the damage-type matchup or a nonnegative explicit percentage for that target category. Keep existing shields, hit feedback, kill accounting and structure health paths authoritative. Do not manually subtract HP or duplicate projectile hits for new effects. Use existing movement padding and capped grid queries for area damage, and obey cover and minimum range.

Ground melee, cleave, charges, direct-fire projectiles and piercing beams receive the shared situational elevation modifier. For projectiles, author the firing behavior through the selected projectile's obstacle-fire mode. A direct Tank shell can have splash, and a direct arrow can have a shallow arc. Use indirect fire for artillery and arcing rockets that clear obstacles. Radial abilities, air weapons and anti-air are exempt. Keep situational terrain damage out of base Battle Ratings, prices and Skirmish budgets. See [combat elevation rules](../COMBAT/README.md#elevation-combat).

### Weapon mounts: fixed, primary independent, secondary, nested

Read [combat guide](../COMBAT/README.md), RocketMount.cs, UnitCatalog.cs, [projectile guide](../PROJECTILES/README.md) and the live `../COMBAT/TURRETS/` sources before adding a mounted weapon. RocketMount is a historical name and supports non-rocket weapons.

- **Fixed alternating mounts:** TwinRocketLauncher.tres; existing launch path chooses the active mount and advances only on an accepted launch. Position, YawDegrees, ModelScale and projectile overrides are authored once.
- **Independent primary:** Tank's PrimaryCannon has IndependentAim and ReplacePrimaryWeapon. Requires ranged style and no Prism beam. A unit can have one primary replacement; it uses the normal target and attack cooldown, rather than adding a second primary shot. The hull keeps its movement facing. RotationSpeed, RotationArc, AlignmentTolerance and FireWhileMoving control aiming. Intersect mount and unit AllowedTargets. Negative override fields inherit the applicable compiled defaults; inspect CompileMount because secondary defaults differ.
- **Secondary independent weapons:** Dreadnaught uses independent mounts and its own bounded weapon state. Use existing support where applicable; do not assume every arbitrary ground unit automatically gets the Dreadnaught's secondary weapon scheduler. Inspect registration and state for the requested unit.
- **Nested roof weapon:** Tank has AttachToPrimaryTurret and IndependentAim with an explicit projectile; catalogue permits one roof weapon. Inspect RoofWeaponState and its registration/rendering. It has separate targeting/aim/cooldown and a 12-unit minigun range in the reviewed resource. Do not add arbitrary nested hierarchies or duplicate primary shots.
- **Model selection:** Integrated uses the unit's authored turret geometry; CompactCannon is the reusable procedural option for other vehicles. Set MuzzleOffset and CasingPortOffset in the correct local space, verify actual muzzle and receiver against the mesh, and preserve rotation/recoil alignment. The fixed mount convention runs from pivot toward local -Z. Respect shape-specific facing conventions and independent turret shader tags.

## 6. Visual authoring and optional feature checklist

New units must also follow requirements [09–13](#09-full-detail-mesh-lod0) and [16–19](#16-movement-and-attack-animations) above. Mesh LOD registration, strategic artwork and cosmetic effect LOD assessment are explicit creation deliverables, not optional omissions. See the linked visual guide for implementation; unsupported capabilities must be reported.

The [visual guide](../../VISUALS/authoring.md) remains the authority for geometry and shaders. Prefer original, recognizable low-poly hard-surface silhouettes, layered armor, bevels, strong top/side contrast, gunmetal mechanisms and recognizable faction panels. Infantry and small units should retain strong faction identity. Tanks and armored military vehicles should favor a predominantly metal finish, using primary faction paint as the main colored accent and secondary faction paint more sparingly, with neutral gunmetal/charcoal/steel chassis and meaningful faction-colored glacis, roof or skirt plates visible at normal zoom. See [Unit Visual](UNIT_VISUAL.md) for the flexible vehicle color balance and six-finish experiment. Avoid exact percentage claims unless measured. Use the shared faction palette, not red/blue literals.

Use the same cached mesh builder for combat, placement preview and Entity Editor. Preserve existing enhanced/legacy switches when changing existing units. Unit armor encodes material kind and baked brightness in UVs; tower RGB masks are a different contract. Preserve animation tags, fracture/attack alpha packing, optional instance custom channels, and lit/unlit/reinforcement/shield-shell paths. Do not add a draw call or custom data channel just to recolor one plate.

Select only the features appropriate to the role. The following are reusable where supported; **not all are universal opt-ins**. Check the listed owner and defaults before adding an effect.

| Feature | Existing authoring / owner | Reference / caveat |
| --- | --- | --- |
| Hit flash, pulse, damage cracks, death fragments | shared HitFeedback/FX2, UnitVisualConfig | Preserve standard path; PulseOnAttack controls firing pulse, not a damage multiplier |
| Recoil | RangedRecoilEnabled/Distance/ReturnSeconds; mount BarrelRecoilEnabled/RecoilDistance/RecoilRecoverySeconds | Use accepted-shot feedback; Tank barrel independent of hull |
| Casings | EjectShellCasings, ShellCasingScale; mount override/port; ShellCasingEffects | Tank/Broadside; capped cosmetic pool, not new physics or ammo |
| Tread marks | LeavesTreadMarks; TreadMarks | Siege Ram/Tank; distance sampled, temporary, nonblocking |
| Burning wreck | BurningWreckEnabled and WreckFire settings | Requires successful creation of an opted-in visible wreck. See [battlefield fires](../../VISUALS/FEEDBACK/FIRE/README.md). |
| Cosmetic death wreck | LeavesVisualWreck, WreckBurialPercent and VisualWreckLifetime | Square Infantry. Independent visual pool with no collision. Uses the same [charcoal armor finish as blocking wrecks](../../VISUALS/authoring.md#cosmetic-unit-wreckage). |
| Blocking death wreck | LeavesNavigationWreck and SizeTier >= 3; WreckField | Hexagon; movement-only, same/lower tiers block, higher crush; shared 32-slot cap with husks |
| Projectile impact sparks | existing direct-hit path and pooled MeleeEffects | Actual body contact; no extra collision query |
| Shield ricochets | ProjectileDefinition.ShieldRicochetEnabled, existing shield contact/ricochet paths | Light bolts/minigun rounds; projectile-level flag, not a blanket unit flag; inspect current dome and individual shield rules |
| Muzzle smoke / launch trails | ProjectileDefinition.UseLaunchEffects, UseFlightSmoke; UnitVisualConfig.UseMuzzleSmoke/UseProjectileLaunchEffects | Use actual successful launches and shared pools |
| Ground glow | ProjectileDefinition.UseGroundGlow and TintByFaction | Laser bolts/minigun examples |
| Infantry gaits and attacks | UnitVisualConfig per-type toggles, FacetedSoldierMeshes and shared animation shaders | Existing robot animation tags; new shape may require explicit wiring |
| Vehicle exhaust / chassis motion | existing Tank/Siege Ram rendering hooks | Type-specific today; do not assume an exported universal vehicle-smoke flag |
| Aircraft exhaust / crash | AirSquadronVisuals, AircraftExhaust and crash aftermath | Fighter/bomber hooks; verify mesh anchors, no per-aircraft particle nodes |
| Fake ground glow | UseGroundAura, GroundAuraScale, GroundAuraOpacity; ArmyRenderer | Mobile Generator; capped additive visual underglow, not a real light or shield radius |
| Shield shell | ShieldSystem and ShieldShellRenderer | Real recipients only, capped, faction tinted; no new gameplay |
| Rally pulse/marker | RallyPulse and ShockwaveRenderer | Existing active-recipient visual; no extra buff logic or scans |
| Piercing beam flash | PrismBeamEffects and shared beam glow | Bounded shot effects; not continuous per-unit lights |

If adding a property, define a clear default (usually disabled), expose it in the appropriate Entity Editor form/Inspector, compile or cache it at initialization where useful, and wire actual firing/movement/death events. A checkbox with no runtime consumer is not an implemented feature. Keep visual settings independent of damage and simulation RNG.

## 7. Editors, placement, recruitment and production

A unit should be usable in all **requested** workflows, not merely appear in a catalogue.

- Entity Editor: the ground definition list is catalogue-fed, with editable resource drafts and previews. Inspect RefreshCatalogue and the relevant field form (including weapon mounts). Ensure the new data is visible, saves, reloads, previews correctly, and validates. Aircraft may require a separate workflow; check rather than assume.
- Benchmark and Level Editor: inspect catalogue-fed selectors, painting/deployment, all factions, strength display, save/load, reinforcement staging and opening orders. Check any fixed roster choices, arrays and preview switches. Verify stable ID resolution and physical placement clearance.
- Campaign/Missions/Skirmishes: keep existing authored rosters and levels intact. For recruitment, the current AutoBattlerRecruitment reads ground Definitions and DefaultAutoBattlerRecruitment.tres RecruitableUnitIds and InitiallyAvailable. Author a positive Credit price for each unit; keep locked versus starting availability explicit. BattleRating is not price. Do not insert a unit into starting armies or unlock lists without authorization.
- Fortress Defense and Budget Skirmishes: follow section 3D for the shared recipe price, effective per-unit cost, availability and strength review. Add a recipe only when the intended production/purchase availability is authorized; check release clearance, rally and queue behavior. Workers use separate Citadel production. Aircraft currently lack supported budget purchasing/deployment.
- Current integration gap to remember: catalogue registration does not imply an offer or recipe. Tank has a Fabricator recipe and is outside the default Missions recruitment roster. Rally Commander and Siege Ram also have Fabricator recipes. Dreadnaught is in the Missions recruitment roster and has no Fabricator recipe. Missing Fabricator recipes are intentionally unavailable, not an error; explicitly malformed recipes still fail validation. This is a scope check, not permission to change those defaults.

Read [production guide](../PRODUCTION/README.md) and relevant mode docs. Search the live tree for the reference unit ID, index and shape to find hardcoded branches, not to blindly copy every occurrence.

## 8. Performance, lifecycle and validation

Follow CodePreferences and the shared simulation budgets. The goal is mass battles, not one highly detailed actor per unit.

- No per-soldier Godot nodes, rigid bodies, individual materials, lights, unbounded particles or per-frame mesh building. Use shared MultiMeshes, compact arrays, sparse state only for eligible units, lazy bounded effect pools and existing tick/acquisition budgets.
- Use shared spatial grid queries and local candidates, never all-pairs scans or new per-soldier path searches. Preserve movement/targeting cadence and route budgets. Keep cosmetic scatter independent of simulation RNG.
- State must initialize correctly on spawn, append on reinforcements, stop on death, and clear on reset/scene exit. Reuse existing allocation and compact-pool lifecycle; do not reset all existing units when reinforcements arrive.
- For visuals, validate preview/battle parity, all faction colors, grounded pose, real muzzle and recoil, casing port, shield shell size and damage feedback. Visual-only changes should not alter gameplay except where the owner explicitly requests physical size or collision.
- For gameplay, check target restrictions, damage/armour/shields, range/minimum range, movement/turning, blocked terrain, bridge clearance, crowd separation, structure attacks and relevant special abilities. For ground units, verify the explicit slope angle, compiled profile and both activation gates; check legal/illegal ramps, bridge/trench exceptions, placement/reserve entry and routing around restricted terrain. Check appropriate visual tilt separately.
- For integration, check catalogue compile, placement/save/load, Entity Editor, reinforcements and only the authorized recruitment/production modes.
- AI validation: small source/diff review and at most one practical basic build for C# changes per CodePreferences. Owner does extensive Godot visual/gameplay/FPS testing. No claim of verified performance without measurement.

## 9. AI delivery checklist

- [ ] Read the mandatory guides and live nearest reference unit.
- [ ] Confirm role, scope, tier, proposed stats, target categories and modes; assign the appropriate shared Unit Tags and verify their intended effects on tag-based targeting and damage rules.
- [ ] Author resource and append stable registration; preserve old IDs/indices.
- [ ] Use the shared rating calculator, review specialist assumptions, round and save the final BattleRating; report the comparison with nearby units.
- [ ] Author a positive individual Credit price for every new unit, verify rating/credit and review any separately authorized Carbon recipe, and check Skirmish availability and estimator impact; do not automatically rewrite existing prices or level budgets.
- [ ] Reuse existing combat, targeting, movement and visual paths; add only missing approved behavior.
- [ ] Explicitly author and justify the ground unit's `MaximumSlopeDegrees` against existing slope profiles; verify runtime compilation, both activation gates, terrain/bridge/trench rules and applicable shared visual tilt. Aircraft: record ground slope restrictions as not applicable.
- [ ] Verify canonical LOD0, registered LOD1/LOD2 where supported, strategic artwork, menu thumbnails, faction palette and mesh/outline/vertical hitbox alignment.
- [ ] Verify weapon/mount/animation feedback, reusable typed VFX assignments and applicable cosmetic effect LOD registrations. Report the style, owner, parameters, event, inherited defaults and unsupported paths; do not create duplicate providers for cosmetic variants.
- [ ] Account for all 26 creation requirements as implemented/existing reuse, not applicable with reason, or blocked/not verified with reason; distinguish source implementation from owner acceptance.
- [ ] Verify editor fields, placement, save/load and reinforcement lifecycle; recruitment/production if authorized.
- [ ] Update unit README, relevant feature docs and devlog; document any restrictions or unconnected features.
- [ ] Perform focused source/diff review and practical build if applicable.
- [ ] Make one focused commit, push as authorized without overwriting concurrent work, report SHA, affected files, choices, limitations and owner test checks.

### Example instruction to a future AI

> Read UNIT_IMPLEMENTATION_STANDARD.md, CodePreferences.md, root README, endgoal.md, VISUALS/authoring.md and VISUALS/VFX_AUTHORING.md. Inspect the latest main source and closest existing unit. Implement the requested unit using existing authored resources, catalogue, combat/mount systems and cached meshes. Explain which existing opt-ins apply and enable only those appropriate to the requested design. Use section 3D to calculate and round BattleRating, compare individual Credit price and rating per Credit; inspect independent Carbon recipes only where authorized, and report provisional choices. Fulfill all 26 numbered creation requirements, including an explicit justified MaximumSlopeDegrees for ground units, appropriate visual terrain tilt assessment, canonical LOD0, registered reduced/minimal meshes where supported, an appropriate strategic icon, explicit tags, thumbnails, cosmetic effect LOD assessment and hitbox alignment. Ensure Entity Editor and deployment support; add recruitment/production only within the authorized scope. Preserve all existing IDs, units and gameplay, keep simulation/visual budgets intact, update docs/devlog and push one focused commit. Report unverified behavior and owner validation steps.

### AIRFRAME-VISUALS1 / AIR-LOD2B — Six-channel palette and stricter aircraft LOD budgets

AIRFRAME-VISUALS1 / AIR-LOD2B: Enhanced deployable aircraft now reuse Tank Destroyer's six shared UV armor channels (steel, charcoal, exposed steel, primary paint, secondary paint, emissive trim). LOD0 geometry and gameplay attachment locations are unchanged; lower tiers are independently composed from the original outlines, merged parts and single-ring convex plates with 4*n-4 triangles. Source-derived triangles Full/Reduced/Minimal: V-wing 570/220/96; Heavy Bomber 834/216/108. The aircraft cache rejects tiers above half the preceding tier or with mismatched canonical AABB. Custom/legacy meshes, support actors, ground units, effects and simulation remain unchanged. Owner build, actual mesh diagnostics, visual and FPS checks pending.
