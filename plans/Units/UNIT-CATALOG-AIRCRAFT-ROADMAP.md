# UNIT CATALOGUE, AIRCRAFT LOD AND PLACEMENT ROADMAP

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** Core milestones 01–06 completed at source level: UNIT-CATALOG1–3, AIR-LOD1/2 and UNIT-PALETTE1. AIRFRAME-VISUALS1 / AIR-LOD2B also completed. Owner validation pending. AIR-LOD3 and AIR-DEPLOYMENT1 remain separate optional/follow-on work. AIR-GUNSHIP1A–C added as planned independent aircraft combat/flight extensions (2026-12-05).
**Source review baseline:** main at `e3b4f38` (2026-12-01). Reinspect live code before each milestone.

## 1. Owner objective

Make deployable ground units and aircraft first-class members of one authored unit catalogue, with the same identity, authoring, common stats, presentation, selection and visual-quality contracts. Retain the separate specialized ground and air simulations. Extend the existing adaptive unit mesh LOD system to aircraft without replacing their distinctive models or flight behavior. After the catalogue and air visual foundations, improve the bottom painting UI so all eligible units can be browsed together or grouped into useful categories.

**Not a rewrite of the battle simulation.** One logical catalogue does not mean one physical simulation array. Ground units must continue to use the compact ground state and spatial grid; aircraft must continue to use their flight state and air spatial grid. The catalogue is the source of identity, metadata and routing; domain-specific compiled payloads remain specialized.

Worker is intentionally deferred from the ground LOD migration because the owner plans to redesign it. Do not alter its model or register a fake lower tier. Do not treat the existing ground Interceptor (anti-air infantry) as an aircraft.

## 2. Current architecture and anchors (verify, not assumptions)

- `GAMEPLAY/UNITS/DEFINITIONS/UnitDefinition.cs` already defines common authoring resources plus aircraft-specific fields, tags, cost, BattleRating, health, weapon and VFX settings. `GAMEPLAY/UNITS/CATALOG/DefaultUnitCatalog.tres` currently contains 22 ground entries in Definitions and V-wing / Heavy Bomber in Aircraft (24 deployable types in total). `UnitCatalog.cs` compiles 22 explicit dense ground indices; TryResolve resolves only ground IDs, while TryResolveTagType extends the tag table with air entries. Ground indices and stable string IDs are compatibility contracts, not UI ordering.
- `GAMEPLAY/COMBAT/AIR/AirSquadron.cs` compiles flight parameters from UnitDefinition on spawn into Fighter[], uses AirSpatialGrid, fixed-step flight and terrain clearance, bombing, target eligibility, crash state and army totals. Current authored battle cap is 64 aircraft per faction; aircraft availability varies by mode. Ground `UnitState` and `ArmyRenderer` assume ground-only counts and indices in numerous paths. Do not simply append aircraft to their existing arrays.
- `GAMEPLAY/COMBAT/AIR/AirSquadronVisuals.cs` caches one colored MultiMesh batch per aircraft definition, has separate shadows/tracers/exhaust, and switches Full to strategic symbols. `AirframeMeshes.cs` supplies enhanced single-surface airframes and shared armor. `AircraftMesh` overrides and legacy wing meshes are supported. Flight forward is +Z; do not copy ground -Z orientation blindly. Support aircraft, repair drones/pods are separate ability/VFX actors, not catalogue deployables; preserve them.
- `VISUALS/RENDERING/UnitLodPolicy.cs`, `UnitLodMeshes.cs`, `ArmyRenderer.cs`, existing UnitVisualConfig and UnitEffectLod establish the projected-size thresholds, hysteresis, diagnostic override, cache, type-wide batch swapping and effect-quality contracts. Existing ground LOD registrations cover 21 types; do not regress any or expand unrelated scope. Ground retained wrecks and fragments already have independent quality paths.
- `UI/Editor/LevelEditor.PlacementPalette.cs` appends aircraft after ground cards and routes to Tool.Aircraft versus Tool.Soldiers. `LevelEditor.Aircraft.cs`, `GAMEPLAY/COMBAT/AIR/AircraftPaint.cs`, `LEVELS/AutoBattler/BenchmarkArena.Air.cs`, `BENCHMARK/UI/UnitPlacementBar.cs` handle separate brush/preview input. `UI/Editor/RuntimeEntityEditor.cs` joins the arrays for drafts but disables aircraft LOD preview. `UI/Menus/LevelBriefing.cs` and other thumbnail consumers distinguish air/ground.
- `LEVELS/AutoBattler/AutoBattlerRules.Aircraft.cs` stores starts by faction and string unit ID and preserves old V-wing starts/counts. Audit the actual current map, scenario, save, profile, recruitment, conquest, skirmish, reinforcement and wave owners before changes. `LEVELS/Runtime/SkirmishArmyBudget.cs` currently labels aircraft deployment unavailable. `BattleRatingCalculator.cs`, budget estimators and some screens concatenate the two arrays or branch by array membership. Do not silently turn availability checks into unconditional permission.

## 3. Workflow and non-negotiable constraints

Before each milestone read AGENTS.md, root README.md, CodePreferences.md, endgoal.md in full and relevant feature README/authoring standards (Unit Creation Standard, visual authoring, Lighting and Material Authoring, VFX Authoring for effects, SciFi UI README for palette styling). Reinspect current source; this is a living plan, not a frozen patch. Confirm milestone predecessors and check concurrent edits. Prefer small focused changes, shared reusable code and straightforward names. One focused commit per milestone; update this roadmap's status and relevant feature documentation and append the required devlog entry for source implementation. Push to main as authorized without overwriting unrelated work.

- Preserve all stable IDs, .tres references, legacy V-wing map behavior, profile/roster/save formats or explicitly compatible readers/migrations. Never persist display order or a new runtime index in place of a stable string ID. No destructive map or save migration.
- Preserve ground indices 0–21 and dense hot-path arrays, current air and ground gameplay stats/roles, collision, targeting, mode availability, costs, battle ratings, faction tint, night lighting, firing origins, bank/crash behavior, strategic symbols and existing LOD overrides. No balance changes.
- Preserve 10k–25k ground performance goal: no per-unit nodes/material allocations, per-tick catalogue LINQ/reflection, new per-unit LOD checks, unnecessary buffer recreation, or independent rendering loops where existing paths suffice. Compile/cache by type at initialization; dispatch on domain at authoring/spawn boundaries.
- Explicit movement domain is independent of UnitTags (tags may classify multiple roles and must not grant permissions). Do not infer flight from CanBombGround, mesh shape, UI order, AntiAir, or a display string. Shared stats do not force ground-specific footprint or speed multipliers on air.
- Separate mechanical availability (mode, faction, mission restrictions, cap, budget, ownership) from UI filters and catalogue membership. No new air deployment permissions, cap changes or air reinforcement features without a deliberate scoped decision.
- Follow minimal validation policy: source/diff review and one practical C# build per source milestone; owner handles extensive playtests, visuals and FPS tests. Document any unavailable checks, and never claim a performance improvement measured without a measurement. Include exact commit and remaining issues.

## 4. Ordered milestones

| Order | Milestone | Dependency | Status |
|---|---|---|---|
| 01 | UNIT-CATALOG1 — unified authored identity and domain | None | Source complete (`635fd04`) |
| 02 | UNIT-CATALOG2 — shared runtime metadata, specialized compiled views | 01 | Source complete (`626b18d`) |
| 03 | UNIT-CATALOG3 — migrate catalogue consumers and placement dispatch | 02 | Source complete (UNIT-CATALOG3 implementation commit) |
| 04 | AIR-LOD1 — shared adaptive visual integration | 02–03 | Source complete (AIR-LOD1 implementation commit); owner validation pending |
| 05 | AIR-LOD2 — production V-wing / Heavy Bomber mesh tiers | 04 | Source complete (AIR-LOD2 implementation commit); owner validation pending |
| 06 | UNIT-PALETTE1 — All / grouped unit painting UI | 03, 05 | Source complete (UNIT-PALETTE1 implementation commit); owner validation pending |
| 07 | AIR-LOD3 — optional cosmetic quality pass | 05 | Planned; after core milestones |
| 08 | AIR-DEPLOYMENT1 — permissions and lifecycle audit | 03, 06 | Decision gate; no automatic unlock |
| 09 | AIR-GUNSHIP1A — variable-speed pursuit and hover | 02–03 | Planned; owner implementation approval required |
| 10 | AIR-GUNSHIP1B — direct air-to-ground weapons and synchronized emitters | 09 | Planned |
| 11 | AIR-GUNSHIP1C — independently aimed air turrets | 10 | Optional; deferred |

Implement dependent milestones in order; do not bundle all milestones. AIR-LOD3 and AIR-DEPLOYMENT1 are separate follow-on work, not blockers for the core catalogue, LOD and palette deliverables or AIR-GUNSHIP1A/B within existing supported deployment modes.

---

## 01 — UNIT-CATALOG1: Unified authored catalogue and movement domain

**Status:** Completed (source implemented) — awaiting owner validation. (`635fd045`)

**Objective:** One authoritative deployable UnitDefinition collection. Retain old readers long enough to migrate safely.

**Implementation contract**
1. Inventory every caller of UnitCatalog.Definitions, Aircraft, Compile and direct .tres catalogue references, including addons and test constructors. Record exact IDs and counts, ordering requirements and any custom catalogues. Verify the current baseline.
2. Introduce a stable explicit movement domain (suggest UnitDomain.Ground = 0, Air = 1). Make Ground the compatible default for legacy ground resources. Set V-wing and Heavy Bomber explicitly Air; ensure support ability actors and ground Interceptor are not misclassified. If migrating legacy Aircraft-array entries that omit the domain, classify from their legacy membership through a compatibility adapter; do not overwrite a conflict silently.
3. Establish one canonical authored collection, preferably the existing Definitions collection generalized to all deployable definitions. Update DefaultUnitCatalog.tres to include aircraft exactly once after preserving their stable IDs. Provide a single read/normalize entrypoint with All, Ground and Air views. During migration retain legacy Aircraft input as a compatibility source only; deduplicate by ID with actionable conflicts, not last-writer-wins. No permanent second source of truth. Avoid mutating shared Resource instances simply to normalize legacy data.
4. Keep ground consumers on an explicitly filtered ground view and aircraft consumers on an air view before changing the canonical collection; do not allow aircraft to leak into old ground loops. Migrate editor draft creation, validation and save/reload to round-trip domain. Preserve resource paths, stat values and authoring fields. Do not reorder dense indices.
5. Document the new registration workflow and transitional legacy handling. Remove old writable split fields only after caller and backwards-compatibility audit, not merely because the default resource is migrated.

**Acceptance:** canonical roster contains exactly 24 unique deployable IDs at reviewed baseline, 22 ground / 2 air; old split catalogue resolves the same roster; duplicate/conflicting IDs fail clearly; existing maps and ground-only catalogues still compile; a new air definition enters the common roster without another UI array; existing ground IDs/indices unchanged. No gameplay permission changes.

**Implementation record:** The authored roster keeps the 22 original ground IDs at their existing indices and adds `v_wing` and `heavy_bomber` to Definitions. Caller audit covered compilation, battle rating, arena/editor drafts, waves, placement/save, campaign, Conquest and skirmish. The default resource is the only tracked UnitCatalog resource. Legacy split input is normalized without modifying the source resources. Owner checks include reopening old maps and round-tripping Entity Editor saves. C# build passed after consolidating the pre-existing duplicate keyboard override while retaining both shortcuts.

## 02 — UNIT-CATALOG2: Common runtime identity and domain-specific stats

**Status:** Completed (source implemented) — awaiting owner validation. (`626b18d5`)

**Objective:** Shared read-only runtime lookup and compiled metadata for all deployable units while retaining domain-specialized data layouts.

**Implementation contract**
- Introduce a common compiled catalogue entry/metadata view by stable ID: definition, domain, name/role, tags, tier, cost, battle rating, health and common authored combat values as appropriate. Provide O(1) ID lookup and explicit domain-filtered enumerations. Keep the existing ground index mapping, ground count and ground-specific UnitStats contract; add explicit GroundCount / AllCount / AirCount or equivalent where necessary. Do not silently change RuntimeUnitCatalog.Count or TryResolve semantics for legacy ground callers.
- Build an air-specific compact compiled payload (e.g. AirUnitStats) with speed/turn units, range, fire interval, damage/resistances, targeting capabilities, projectile/payload references, VFX styles and relevant shared metadata. Move repeated air spawn compilation into this path only after proving exact parity with existing clamps, damage type fallback, projectile registration and air movement behavior. Preserve bomber special behavior, authored VFX, formation/altitude and existing flight cap.
- Make common lookup, battle rating, tags and domain routing authoritative. Audit the extended tag index mapping; retain existing ground tag indices and air lookup semantics during transition. Do not conflate tag indices, common unit identity, ground type indices and per-battle fighter array indices.
- Keep shared DamageRules/ProjectileCatalog ownership and existing compact arrays. Aircraft remain in AirSquadron, ground in UnitState. Never feed aircraft to ground nav, collision, wreck, separation or occupancy loops.
- Keep the compatibility APIs during staged migration. Document new APIs and explicitly scope any obsolete wrappers for removal in 03 once no callers remain.

**Acceptance:** common lookup resolves both V-wing and Heavy Bomber; ground simulation sees exactly the original ground population; aircraft compiled stats and spawned behavior match old definitions; target tags and battle totals remain correct; mixed battle, ground-only battle and no-air battle work without new per-frame overhead. Verify authored changes in Entity Editor are reflected when compiling a draft.

**Implementation record:** Shared runtime lookup now resolves both domains. Ground indices 0–21 and air tag indices 22–23 retain their existing meanings. Flight groups carry stable IDs, and spawn copies per-type compiled flight stats into the existing fighter state. Bomb projectile registration remains in flight spawn order. C# build passed. Mixed, ground-only and no-air battles still need owner playtesting.

## 03 — UNIT-CATALOG3: Consumer migration and common placement identity

**Status:** Completed (source implemented) — awaiting owner validation. (`0fe31333`)

**Objective:** Make all roster and selection consumers use one identity/metadata source, while preserving specialized mechanics. This is foundation work, not the visual bottom-bar redesign.

**Implementation contract**
- Replace redundant Definitions.Concat(Aircraft), raw membership tests and duplicated metadata lookup with the common catalogue API. Audit Entity Editor and addon, deployment/test clash, level editor, briefing, skirmish estimator/budget, campaign roster/recruitment, conquest, HUD/selection, targeting, tactical minimap, benchmark, serialization and reinforcement/wave consumers as applicable.
- Introduce a common unit selection payload (stable ID + catalogue entry/domain) and shared placement dispatch. Reuse current ground brush and AircraftPaint handlers; dispatch at selection/placement boundaries, not per entity per frame. Aircraft-specific altitude, bombing order, faction permissions and saved start positions remain specialized. Ground facing, zones, brush density, formation, erase/undo and reserve handling remain intact.
- Share thumbnail identity and provider selection (ground canonical mesh or aircraft icon/mesh) without changing existing artwork. Preserve authored custom mesh/icon support, faction tint and previews.
- Keep common catalogue metadata separate from an availability result (eligible, unavailable, reason). Do not grant aircraft recruitment or budget deployment merely by enumerating all units. Read mission-owned caps, allowed units and existing availability rules; expose reasons where appropriate.
- Preserve saved level data format, including legacy V-wing compatibility, unless a migration is essential; a unified UI does not require ground and air storage formats to be identical. If an old caller must stay specialized, name and document its deliberate domain-specific contract.

**Acceptance:** all active roster consumers obtain IDs and metadata through the common entrypoint; no duplicate cards/definitions; selection and paint still select the correct ground/air handler; saving/reopening mixed levels, undo/redo, test clash and deployment retain their existing behavior; existing mission caps and ownership restrictions remain enforced. No UI cosmetic redesign yet.

**Implementation record:** Level Editor, Benchmark and Test Clash cards select an authored identity and route through the existing ground and aircraft handlers. Briefing and selection use the same thumbnail dispatcher where they render unit artwork. Skirmish pricing and force estimates use the normalized domain while preserving unavailable reasons. Campaign ownership, mission allowances and Conquest recipes retain their existing filters. Ground waves, reinforcements, occupancy and the tactical ground filter deliberately use ground indices. Aircraft starts and legacy V-wing counts continue to use the existing map reader. C# build passed. Owner checks remain for mixed placement, undo/redo, save/reopen, Test Clash, and mission eligibility.

## 04 — AIR-LOD1: Reuse shared adaptive mesh policy for aircraft

**Objective:** Extend the existing unit visual LOD infrastructure to AirSquadronVisuals without rewriting flight simulation or creating a parallel policy.

**Implementation status:** Shared Assets and aircraft stable-ID provider/cache implemented; existing aircraft batches evaluate shared quality per type using actual canonical XZ span; strategic exit restores active mesh; editor quality selector and CPU diagnostics connected. At AIR-LOD1 the registry was intentionally empty; AIR-LOD2 now registers the two enhanced airframe builders. Source review only; owner build/runtime validation pending.

**Implementation contract**
- Generalize the mesh registration/asset cache to accept common unit identity and a domain-appropriate builder while preserving existing ground builder API, authored mount/definition context and live-vs-static variants. Ground LOD providers and WreckBatch behavior remain unchanged. If a small separate aircraft mesh provider is cleaner, it must use the same policy, assets contract, override and settings; do not duplicate policy thresholds or introduce per-aircraft switches.
- In AirSquadronVisuals maintain cached Full/Reduced/Minimal mesh references and current requested/effective tier per existing type batch, using UnitLodPolicy.PixelsPerUnit, existing hysteresis and master toggle, and actual canonical airframe XZ span (max width/length or explicitly justified reference size). Use mesh dimensions in world units consistent with existing transform scale; never use the ground UnitOutline for aircraft. Full for free-roam/invalid projection per shared policy.
- Change MultiMesh.Mesh only when effective quality changes. Do not rebuild instance arrays, buffers, materials, or shadows on camera zoom. Preserve per-instance color/pose, banking, crashing, and culling. Match the live AircraftMaterial override and shader UV/color contract; do not assume the mesh surface alone contains the material.
- Strategic view takes precedence over 3D mesh quality. Maintain the selected 3D tier while strategic mode is active or recompute it before leaving, then restore the correct active mesh/material, not always Full. Preserve existing strategic icon sampling, exhaust suspension, shadows and cull margins.
- Expose aircraft Full/Reduced/Minimal in Entity Editor using the same asset provider; report requested vs actual fallback truthfully. Default menu/painter thumbnails remain canonical unless an explicit LOD preview is requested. Honor existing forced LOD debugging (verify actual bindings) and include aircraft triangle/instance diagnostics in the existing diagnostics where practical.
- Explicit custom AircraftMesh and legacy primitive aircraft fallback to Full until compatible tiers are authored. Do not pretend fallback is supported LOD.

**Acceptance:** forced tiers, automatic threshold changes, master disable and strategic entry/exit use one quality policy; ground tiers remain unchanged; no per-aircraft allocations/LOD checks; provider fallback is honest. This milestone may have only infrastructure and canonical fallback until 05; do not mark production aircraft LOD complete yet.

## 05 — AIR-LOD2: Authored V-wing and Heavy Bomber tiers

**Objective:** Production LOD1 and LOD2 meshes for both deployable aircraft; no silhouette redesign.

**Implementation status:** Both enhanced IDs registered; shared original AirframeMeshes builder omits decorative parts in Reduced and uses flat convex plate geometry in Minimal. Initial AIR-LOD2 source counts (superseded by AIR-LOD2B): V-wing 570/438/268; Heavy Bomber 834/618/380. Asset validation checks actual triangle counts and full canonical AABB when constructed; no geometry is claimed valid at runtime until Godot is run. Entity Editor shares live aircraft material override. Canonical geometry, support actors, gameplay and effect paths unchanged; custom/legacy fallback unchanged. Source review complete; owner runtime validation pending.

**Implementation contract**
- Inspect live AirframeMeshes.Build and the existing AirframeArmor shader, canonical airframes, exhaust locations, wingtip positions, mesh bounds and artwork. Keep LOD0 byte-for-byte equivalent in geometry/material behavior. Reuse existing faceted geometry builder and baked brightness/masks; avoid creating a separate material or shader for each tier.
- V-wing: preserve distinctive swept V-shaped wings, central nose/fuselage, tail/engine silhouette. LOD1 merges small armor plates, trims and bevel details. LOD2 uses simple recognizable wings/body/engine pieces; keep the correct +Z forward direction.
- Heavy Bomber: retain wide heavy wings, hull, cockpit/engine silhouette, distinct proportions from V-wing; remove small vents, edge trim and layered plates first. LOD2 retains its heavy silhouette and engine nacelles. Preserve the existing bomb release and engine/wingtip attachment positions.
- Keep canonical overall bounds, origin, faction masks, normal/winding conventions and special UVs needed for existing shader effects. Do not apply uniform size reduction to get lower triangle counts. Preserve real launch positions and existing shadows; adjust only purely visual geometry where needed for matching silhouettes. Support aircraft, repair drone/pod meshes are unchanged.
- Register both enhanced providers with the shared quality assets; use cached meshes by actual asset identity/definition as appropriate. Validate nonempty triangle surfaces, bounds, strictly decreasing triangle counts (report actual indexed/nonindexed counts), and stable appearance for both factions, day/night, banked turns and crash poses. Do not automatically replace crash behavior with ground wrecks.
- Update Unit Creation Standard: compatible new ground and air units now require all three authored tiers, shared registration and appropriate static previews; explicitly note legacy/custom fallback and deferred Worker.

**Acceptance:** two aircraft use actual reduced/minimal geometry in combat and Entity Editor; LOD0/1/2 count comparison, recognizable silhouette, same muzzle/trails/engine locations and existing flight/crash behavior; strategic zoom restores correct tier; current ground models remain unchanged.

## 06 — UNIT-PALETTE1: Unified All / grouped unit painting UI

**Objective:** Make the shared bottom placement bar usable as the roster expands. Aircraft should be ordinary unit cards, not an appended special-case list. Categorization is a browsing aid, not gameplay permission.

**Implementation status:** UNIT-PALETTE1: shared UnitPaletteFilter in UnitPlacementBar provides All, Infantry, Cavalry, Vehicles, Tanks, Siege / Artillery, Aircraft, Support and Other (only nonempty groups shown). Current ground IDs have a single explicit presentation group, air domain groups automatically, new ground entries fall back to tank/support/vehicle/infantry tags or Other. The Level Editor, Benchmark placement bar and player deployment/Test Clash HUD keep their existing card layouts and selection dispatch, including existing eligibility, aircraft paint restrictions, faction colors, counts, brush/reserve and undo paths. Filters only hide/show existing cards and reflow the two-row grids, never invoke a selection or recreate thumbnails. If a selected card is outside the filter, its existing brush remains active. Empty filters revert to All when eligibility changes. Existing tabs remain intact. Source review only; owner build, viewport layout, mouse input and mixed deployment checks pending. No search field or persisted category preference added. Default All.

**Suggested UX (owner direction; exact labels/layout are implementation choices)**
- Units page: a compact filter strip with **All**, **Infantry**, **Cavalry**, **Vehicles**, **Tanks**, **Artillery / Siege**, **Aircraft**, **Support** (combine categories when empty or crowded). All shows every catalogue unit available in the current context; optionally show unavailable entries disabled with clear reason when useful. Grouped browsing can be a category filter or collapsible groups, whichever best fits the existing bar. Keep a predictable default All view and an obvious way back to it.
- Derive grouping from explicit authored presentation category or a centralized deterministic mapping based on domain/tags/role, not names or local UI hardcoded index ranges. If adding a presentation category enum, do not confuse it with combat tags, tier, or movement domain. Decide a stable primary display group for each unit so one card appears once in All. Multi-role filter membership is allowed only if it is clear and consistent. Include an exhaustive mapping for the existing 24 types and a safe fallback for new units. No changing combat tags just to make the category UI work.
- Reuse UnitPlacementBar, shared SciFi styles, existing mesh thumbnails/stat displays/faction colors, selected card highlighting and two-row compact style. Add horizontal scroll or responsive row wrapping only as needed for the viewport; keep the battlefield view usable and the brush controls accessible. Consider compact search by display name/role if it does not crowd the bar; do not overbuild.
- Keep current tabs for Defenses, Terrain, Scenery and any other live tools; do not move non-unit entities into this list. Reuse one card list model and common selection dispatcher in the Level Editor and player deployment/Test Clash bars wherever applicable. Mode-specific actions and editor-only tools remain local.
- Maintain selected stable ID across filter changes where eligible; never auto-paint a different unit when the selected card becomes hidden. Make active category/faction obvious. Changing category must not reset brush size/density, Ctrl rectangle, faction, opening order mode or deployment settings. End active stroke cleanly before switching domain.
- Aircraft cards call the same unit selection entrypoint, which routes to the existing air placement behavior; no ground occupancy test on a flying unit. Preserve aircraft bombing-order controls when an applicable aircraft is selected. Preserve ground facing toward deployment line, erase, move, undo/redo, reserve handling and deployment rules. Existing ineligible aircraft must not become paintable just because All includes them.
- Build/filter card views when roster, mode, faction or filter changes, not on every frame. Reuse/cap expensive 3D thumbnail viewports; do not instantiate all thumbnails anew on filter toggles. Audit small-window behavior, scrolling, mouse-wheel input capture and click-through to battlefield. Persist filter preference only if existing settings infrastructure makes it cheap and appropriate; default All otherwise.

**Acceptance:** All exposes every eligible ground/air unit in one browseable list, category filters select correct units without duplicate cards, new catalogue entries appear without UI edits, selection remains stable, mixed placement and undo/save/reopen work, existing faction/mission/cap/budget constraints remain enforced, no accidental painting when using filter controls. Check owner UI at actual target viewport and existing performance constraints. Update placement and UI authoring docs.

## 07 — AIR-LOD3: Aircraft cosmetic effect quality (follow-on)

**Objective:** Optional visual-only cost reduction for airframe exhaust, flame, wingtip trails and crash-related cosmetics using existing effect quality policy and VFX authoring contracts.

Inventory supported effect emitters and budgets in AircraftExhaust, AirSquadronVisuals, crash/smoke and shared VFX. Identify which can safely reduce trail samples or emission cadence at lower quality. Prefer existing typed style resources, pooled batches, shared effect controls and strategic suppression. Do not suppress gameplay projectiles, targeting traces that are required feedback, actual crash damage, death cleanup or engine/weapon timing. Keep essential faction and motion cues at minimal tier; preserve existing effect settings and keep effect quality independent from mesh quality where the current policy permits. No new arbitrary global particle system or unbounded pools.

**Acceptance:** reduced effects remain readable, existing lifetimes/cleanup and gameplay identical; no new per-instance work or duplicate shader/pool; document unsupported emitters and measured vs unmeasured improvements.

## 08 — AIR-DEPLOYMENT1: Availability and lifecycle audit (decision gate)

**Objective:** Determine remaining differences between catalogue presence and actual deployment/recruitment capabilities.

Audit current 64-per-faction cap and tactical-only map authoring, budget skirmish Blue aircraft restriction, campaign persistent ownership/mission caps, conquest, reinforcement and Fortress Defense wave support, save/load, faction restrictions, battle completion and scoring. Separate intentional design from missing implementation. Produce a short report with exact source anchors, proposed behavior by mode, migration risks and performance considerations. Owner must approve gameplay/availability changes before implementing them; do not unlock aircraft everywhere or remove caps automatically. If approved later, break each change into an independent plan with tests and compatible storage.

## 5. Completion definition and Codex handoff

Core roadmap complete when one logical authored and compiled catalogue covers all 24 existing deployables, all common UI consumers use stable identity, ground and air keep specialized fast paths, V-wing and Heavy Bomber have real adaptive mesh tiers and Entity Editor previews, and the shared painting bar has All/grouped browsing with correct eligibility/dispatch. Worker remains deferred; optional air effects and new availability mechanics are separate.

For each milestone update the status table (Planned / Source complete / Owner accepted / Blocked), add commit reference, report actual changes, explicit decisions, minimal validation and remaining owner checks. Update the Unit Creation Standard, unit/catalogue and visual authoring docs, relevant editor/deployment docs and devlog as required. If existing code differs from this snapshot, prefer current implementation and adjust the plan rather than introducing duplicate infrastructure.

**Suggested Codex starting prompt:** Read AGENTS.md and this roadmap in full, including its prerequisites. Inspect main and implement UNIT-CATALOG1 only, preserving all stable IDs, ground indices, old maps/saves and existing gameplay/availability. Do not merge the air and ground simulation arrays. Follow minimal validation, update docs and roadmap status, commit and push to main without overwriting concurrent work. Report blockers and the next milestone. Continue with each subsequent milestone in order when authorized.

### AIRFRAME-VISUALS1 / AIR-LOD2B — Six-channel palette and stricter aircraft LOD budgets

**Status:** Completed (source implemented) — awaiting owner validation. (`4361fe7e`)

AIRFRAME-VISUALS1 / AIR-LOD2B: Enhanced deployable aircraft now reuse Tank Destroyer's six shared UV armor channels (steel, charcoal, exposed steel, primary paint, secondary paint, emissive trim). LOD0 geometry and gameplay attachment locations are unchanged; lower tiers are independently composed from the original outlines, merged parts and single-ring convex plates with 4*n-4 triangles. Source-derived triangles Full/Reduced/Minimal: V-wing 570/220/96; Heavy Bomber 834/216/108. The aircraft cache rejects tiers above half the preceding tier or with mismatched canonical AABB. Custom/legacy meshes, support actors, ground units, effects and simulation remain unchanged. Owner build, actual mesh diagnostics, visual and FPS checks pending.

## 09–11 — AIR-GUNSHIP1: Pursuit, hover and direct air-to-ground weapons

**Status:** Planned (owner direction 2026-12-05); no gameplay implementation authorized by this roadmap update.

**Objective:** Enable a flying gunship that follows moving ground enemies, slows or hovers at a preferred firing distance, and maintains repeated direct fire from miniguns instead of performing bombing passes. Build reusable, independently authored flight and attack capabilities for later attack drones, gunships and heavier flying platforms. Do not author a production Gunship, unlock new modes, or alter existing V-wing/Heavy Bomber behaviour in these foundation passes.

### Live source anchors (reviewed main `165545e`; recheck before implementing)

- `GAMEPLAY/COMBAT/AIR/AirSquadron.cs`: compact Fighter state, existing air spatial grid, terrain-following cruise altitude (currently 12 units), fixed-step heading, banking, forward motion and air target acquisition. V-wing fires direct air damage in bursts and turns away. Heavy Bomber reuses staggered ground acquisition, target velocity estimation, pooled projectile launch and three-release bombing passes. These are useful reference paths, not a requirement to convert gunships into bombers or share their pass timers.
- `GAMEPLAY/COMBAT/AIR/AirUnitStats.cs` and `GAMEPLAY/UNITS/DEFINITIONS/UnitDefinition.cs`: compile air stats once; current CanTargetAircraft, CanBombGround and BombProjectile describe existing delivery paths, not general air-to-ground gun eligibility. Existing magazine compilation is restricted to eligible fighter guns. Add explicit opt-in capability and extend compilation only for supported combinations.
- `GAMEPLAY/PROJECTILES/Shared/ProjectileSystem.cs`: pooled LaunchFrom accepts a world muzzle, aim, faction, projectile and damage parameters; the optional attacker index is a ground UnitState index. Do not pass an aircraft index to this argument. Inspect swept collision, height-aware terrain/cover, shield and hit-credit paths before reusing this entry point.
- `RocketMount.cs`, `TurretAiming.cs`, current ground weapon mount runtime and minigun projectile/style resources: reuse appropriate authored mount concepts, transforms and effects without moving aircraft into the ground turret arrays or assuming ground -Z axes. `AirSquadronVisuals.cs` and `AirframeMeshes.cs`: existing cached +Z airframe meshes, aircraft poses, tracers, exhaust, LOD and strategic view.
- Preserve current aircraft caps, domain separation, stable IDs and supported placement/battle lifecycle. Follow AGENTS.md and the mandatory standards in section 3; the source reviewed here does not replace that preparation.

### AIR-GUNSHIP1A — Variable-speed pursuit and hovering flight

**Scope:** Flight foundation only. Existing fixed-wing flight remains the default and retains its current movement, bank, edge handling, attack passes and idle behaviour.

- Add an explicit authored flight mode (e.g. LegacyFixedWing / PursuitHover), compiled into AirUnitStats. Keep flight mode independent from attack mode, domain and tags. Author optional cruise altitude, acceleration/deceleration, preferred horizontal standoff distance and suitable speed/turn constraints; validate finite values and retain legacy defaults. The hover-capable mode may reach zero horizontal speed.
- Reuse existing air state and fixed-step integration. Implement a simple approach / maintain distance / hover-or-follow policy with a small distance band or hysteresis to prevent jitter, overshoot and repeated acceleration/braking. Follow moving targets without forcing a pass/turn-away cycle. When too close, reposition safely; when no valid target exists, hold a legal position or use an explicitly documented idle policy. Keep a valid facing even at zero speed and do not derive heading from a zero movement vector.
- Reuse a retained ground target and bounded, staggered acquisition using the shared ground spatial index. Validate target liveness, hostility, eligibility, concealment/detection and domain; acquire again on loss without rescanning every soldier each tick. Reuse the bomber's target acquisition/sampling helpers where semantics match, without changing bombing behaviour. Prefer an inexpensive shared acquisition path over a new global AI scheduler.
- Preserve terrain clearance, predictive elevation checks, climb response, map bounds, banking/crash and anti-air interactions. Hover-capable craft remain aircraft: no ground navigation, slope restrictions, ground separation or occupancy. Inspect stationary air overlap and existing air targeting/avoidance; solve only a demonstrated blocker, not a new full crowd system.
- Expose fields in existing Entity Editor and Inspector, with applicable aircraft-only validation. Add a shared default-off experimental feature gate for pursuit/hover, snapshotted at battle initialization. Feature off preserves every existing aircraft and prevents unsupported newly authored configurations from silently gaining a different combat role. Document fallback (safe inactive configuration or explicit authoring/activation rejection). No live switch requiring unsafe flight-state migration.

**Acceptance:** Temporary test configuration approaches, slows, hovers, follows a moving enemy, respects bounds and clearance over cliffs, and resumes following after target death. Test no ground enemies, enemy reinforcements, reset, battle end and anti-air attack/crash. V-wing and Heavy Bomber remain identical with feature on/off. No new per-soldier processing; compile by aircraft type and allocate additional state only where useful.

### AIR-GUNSHIP1B — Direct air-to-ground weapons and synchronized emitters

**Dependency:** AIR-GUNSHIP1A. Implement a general opt-in air direct-fire ground weapon; do not use CanBombGround as a proxy for it.

- Author explicit ground-direct-fire eligibility, projectile resource, range (define actual 3D firing range separately from horizontal flight standoff), minimum range if needed, firing interval, damage/type, supported magazine/reload, fire-while-moving rule and one or more bounded synchronized muzzle origins. Initially support a single weapon group with one or two emitters; no independent turret targeting. Reuse existing mount/weapon data where compatible. Do not hard-code behaviour to a gunship ID. Reject unsupported mixed bomber/direct-fire combinations until their arbitration is deliberately designed. Ground-only direct fire is the first supported configuration; mixed air/ground priority is deferred.
- Retain a valid ground target across shots and continue firing while following or hovering, without fighter burst turn-away or bomber release cycles. Shared target, cooldown and magazine per synchronized group. For alternating delivery, advance emitter only on successful launch. For simultaneous delivery, attempt each eligible muzzle and consume one activation only if at least one launches. Damage convention: authored per-emitter damage, not accidental multiplication of existing weapons. Reuse existing WeaponMagazine cadence; actual launch rejection or pool exhaustion must not consume a successful-shot counter.
- Use existing minigun projectile/style and projectile pool where practical. Inspect its flight, swept ground collision and intended target handling; use actual elevated world muzzle and target body aim, optionally existing bounded velocity estimate for lead. Validate range, aim limits, terrain/cover, shield and concealment semantics, and actual ray/trajectory agreement. No firing through terrain or friendly-fire changes. Do not replace real projectiles with unvalidated direct damage, or introduce a second gunship projectile engine.
- Define a compatible source identity/attribution contract for air-origin damage, kills, casualties and battle statistics. Never use an aircraft array index as a ground attacker index. Preserve existing faction, mitigation, damage bonuses, status effects, kill and veterancy eligibility rules; audit attribution and scoring explicitly. If the existing source contract is insufficient, extend it minimally or document a limitation rather than inventing credit.
- Author local muzzle positions using the aircraft +Z mesh convention; world transforms must follow actual flight pose, bank and any pitch. Reuse shared muzzle flash/tracer/projectile effects and aircraft batch rendering. No node, light, material or projectile pool per gun or aircraft. Preserve strategic suppression and effect LOD as visual-only. Expose supported aim/pitch cone and muzzle alignment controls in authoring tools. Initial emitters can share a target with downward aim; independent animated turrets are not required.
- Use an independent default-off direct-fire feature gate, preserving existing fighter/bomber paths and safe disabled behavior for opted-in units. Extend editor serialization, clone/save/reload, compiled stats, tactical weapon information and BattleRatingCalculator to handle the new delivery cadence. Do not change existing authored stats, unlocks or ratings. Temporary tests must not ship as changed stock units.

**Acceptance:** Temporary single/twin-minigun test aircraft follows a moving ground target, hovers and repeatedly hits legal targets. Verify blocked muzzles, range/altitude boundaries, target death/replacement, magazine cycle, launch pool saturation, hit attribution, both factions, anti-air and lifecycle cleanup. Validate matching muzzle origin at each LOD, day/night, strategic transitions and save/reopen. Compare feature-off and legacy battles to baseline, including existing bombing and dogfights.

### AIR-GUNSHIP1C — Independently aimed aircraft turrets (optional; deferred)

Only if separately approved after A/B. Consider independently aimed belly/side turrets with per-weapon target eligibility, slew rate, aim limits, cooldown and muzzle transform. Reuse appropriate shared mount concepts and batched presentation; do not import ground-only turret state unmodified or create per-gun scene nodes. Bound additional acquisitions and supported mounts. Mixed targeting, independent beam weapons, flight strafing/orbit variants and larger capital aircraft are later decisions, not prerequisites for the initial gunship.

### First production unit concept (not authorized for creation yet)

After A/B acceptance, author a Gunship under the existing Unit Creation Standard: a compact armored VTOL-style flying ship with twin miniguns, terrain-following flight, pursuit/hover, ground-only direct fire and a preferred horizontal standoff of approximately 10 units at nominal 12-unit terrain-relative altitude. These values are illustrative; its 3D weapon reach must accommodate both altitude and standoff. Final health, damage, speed, tier, price and rating require owner review. Use the existing aircraft catalogue, three mesh LODs, six-channel armor palette, strategic symbol, shared effect resources and currently permitted deployment workflows. The same capabilities can support later attack drones and heavier flying platforms without special-case combat code.

### Performance and completion

Preserve the owner's current 5,000 active ground-soldier SIM60 target, including ordinary battles with no gunships. Maintain domain-specialized compact arrays, existing aircraft caps and projectile/effect budgets. Target acquisition is staggered; movement integrates at the existing simulation cadence; firing/LOS work happens only as needed. No per-tick LINQ, allocations, whole-army scans per aircraft, extra ground navigation fields or unnecessary rendering passes. Two actual projectiles cost more than one: measure high-rate gunfire and projectile pool pressure rather than promising free firepower.

For each authorized milestone, perform source review and one practical C# build; document unavailable checks. Owner acceptance: identical-seed Test Clash with legacy aircraft, a few gunships, a larger allowed aircraft group, and a representative 5,000-soldier ground battle. Compare Shift+F6 simulation timing, FPS, targeting, projectile count/drops and relevant effect counters; use existing diagnostics and only add bounded counters where necessary. Record status, implementation details and exact commit in this roadmap and relevant authoring docs, append devlog for source implementation, and push to main without overwriting concurrent work. No implementation or production unit is authorized solely by this planning entry.
