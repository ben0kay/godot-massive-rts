# Functional Terrain, Marsh and Liquids — Ordered Roadmap

**Repository:** ben0kay/godot-massive-rts  
**Branch:** main  
**Planning date:** 2026-12-01  
**Status:** TERRAIN-CATALOG2A/2B, MARSH-VISUAL1 LIQUID-BASIN1A/1B and TERRAIN-SAND1A–1D completed (source implemented); awaiting owner validation. LIQUID-SURFACE1, LIQUID-CATALOG1, MARSH-GEN1 and MARSH-HABITAT1 remain planned; ICE1/LAVA1 remain future design.

## 1. Objective

Extend the existing terrain catalogue to include functional painted surfaces and specialized liquid surfaces without conflating visual pigments with authoritative terrain mechanics. Improve marsh first, then introduce optional genuinely recessed lake basins and more convincing water. Design reusable foundations for future lava and ice without implementing those mechanics prematurely.

The owner wants natural-looking terrain for a mass-army auto-battler, not fluid physics or expensive interaction. Preserve current performance, saved maps, industrial water, shared lighting, existing game balance and recent procedural generation improvements.

This roadmap is separate from [navigation and natural terrain](../Navigation/NAV-AND-NATURAL-TERRAIN-ROADMAP.md) and [lighting](../Visuals/LIGHTING-ROADMAP.md). Read their current statuses and do not redo completed milestones. Reconcile actual source on main before implementing; this planning snapshot is c9f84cd.

## 2. Sequence and execution boundaries

| Order | Milestone | Scope | Suggested executor | Status |
| --- | --- | --- | --- | --- |
| 1 | TERRAIN-CATALOG2A | Shared functional/specialized terrain registry, compatibility adapters | Regular ChatGPT, focused pass | Source implemented / Awaiting owner validation |
| 2 | TERRAIN-CATALOG2B | Independent appearance and gameplay bindings for existing marsh/road | Regular ChatGPT, focused pass | Source implemented / Awaiting owner validation |
| 3 | MARSH-VISUAL1 | Dedicated marsh material, organic boundaries, wet soil and pools | Regular ChatGPT or Codex | Source implemented / Awaiting owner validation |
| 4 | LIQUID-BASIN1A | Basin geometry contract and opt-in saved settings | Codex recommended | Source implemented / Awaiting owner validation |
| 5 | LIQUID-BASIN1B | Actual terrain recess, horizontal lake surface, authoring/preview integration | Codex recommended | Source implemented / Awaiting owner validation |
| 6 | LIQUID-SURFACE1 | Depth-aware lake material and restrained reflections | Codex or focused shader pass | Planned |
| 7 | LIQUID-CATALOG1 | Reusable liquid definitions and existing water migration | Depends on basin implementation | Planned |
| 8 | MARSH-GEN1 | Procedural marsh generation and controls | Regular ChatGPT or Codex | Planned |
| 9 | MARSH-HABITAT1 | Optional wetland vegetation | Separate approved task | Planned |
| 10 | ICE1 / LAVA1 | Future surface and gameplay types; design only until approved | Separate roadmap | Planned |

All phases require independent approval unless the owner explicitly authorizes a sequence. Each should leave the game playable. Source implementation does not equal visual/gameplay acceptance. Owner review of marsh appearance precedes MARSH-GEN1; owner review of natural basin geometry and navigation precedes LIQUID-SURFACE1 and any liquid type expansion.

## 3. Mandatory preparation and current source anchors

Read AGENTS.md and its mandatory root documents in full. Read WORLD/TERRAIN/TERRAIN_AUTHORING.md, WORLD/TERRAIN/README.md, WORLD/WORLD_PAINT/README.md and the current relevant lighting and scenery authoring standards. Inspect actual implementations and all callers before changing contracts.

Known starting facts (verified in current source around planning snapshot):

- WORLD/TERRAIN/TerrainCatalog.cs: eight existing base profiles, stable string IDs and legacy BaseTerrainStyle enum adapter; Natural Earth and three grass profiles support composition slots. TerrainDefinition currently assumes base-style identity and either Slate or NaturalEarth material family. Existing selectors and composition resolution depend on this contract.
- WORLD/WORLD_PAINT/WorldPaintData.cs retains separate MarshCells, RoadCells, ForestCells, DenseForestCells and WaterCells. These are authoritative cell masks, not visual texture samples.
- WORLD/WORLD_PAINT/WorldPaint.cs collects valid marsh cells excluding rock/water and constructs a terrain-following marsh mesh via ForestFloor.Build. The material duplicates ForestFloor.tres and sets marsh=true. Road and forest also use this shared floor infrastructure.
- WORLD/WORLD_PAINT/ForestFloor.gdshader has a directional marsh noise/channel branch, animated ripples and baked exposure. Organic boundary UV masks are currently used only by forest; road and marsh retain legacy fading.
- GAMEPLAY/SIMULATION/UnitState.cs computes forest/marsh/heavy rubble minimum speed and then road multiplier using existing spatial cell membership. Marsh speed is 0.85 at tier 1, 0.75 at tier 2, 0.60 at tier 3+ with linear interpolation and clamping. Preserve actual formula, order and all aircraft exclusions. Road has existing map-authored bonus (default +20%).
- WORLD/TERRAIN/AUTHORING/CommandTerrain.cs MarshDepth averages four paint samples and subtracts 0.08 per sample (maximum 0.32 units). Do not confuse this terrain depression with a separate unit animation.
- WORLD/WORLD_PAINT/PaintedWaterMesh.cs already builds indexed 3D water meshes; vertices follow terrain.At + 0.09. UV.x encodes distance to shoreline, not real depth. Natural sandy shore and industrial rim are existing distinct paths; bridge exclusions and original full-water footprint matter.
- WORLD/WORLD_PAINT/PaintedWater.gdshader uses shoreline-based depth coloration, procedural ripple normals, analytic sky reflection and centralized battlefield lighting. Water is not currently a flat independent liquid level filling a carved natural basin.

Check current slope mask/occupancy and terrain rebuild contracts before altering any terrain heights. Preserve all completed navigation work and do not assume older roadmap handoff notes are up to date.

## 4. TERRAIN-CATALOG2A — Registry extension (bounded)

**Status:** Completed (source implemented) — awaiting owner validation. (`b7ed9d08`)

Goal: one discoverable terrain catalogue with explicit categories/authoring capabilities, while preserving the existing base/visual-layer API and serialized data.

1. Add a typed functional/specialized definition model, exposed through the same catalogue entry point. Keep TerrainDefinition, ForStyle, Find and Eligible semantics for existing base callers unless a fully audited compatible adapter is used. Prefer separate typed collections and a unified discovery view over nullable fake legacy enums or forcing unrelated material families through ApplySurface.
2. Register existing marsh, road, forest floor and water with stable lowercase IDs, names, descriptions, feature category, supported authoring use, provider references and explicit mechanics identity. Forest floor appearance must not be interpreted as creating forest gameplay; authoritative woodland membership remains separate. Water has specialized geometry and blocker rules. Record natural/industrial bank variants without adding a fake base terrain.
3. Audit other painted/specialized terrain (rubble, natural shore, cliffs, trenches, bridge, hazards). Record what is registered now and deferred; do not claim unsupported authoring modes or migrate unrelated providers.
4. Base/Layer1/Layer2 pickers must still expose exactly the valid existing profiles with their existing numeric IDs and ordering. Functional entries are not pigment layer candidates. Preserve climate compatibility and unknown-ID fallback behavior. Existing paint tools keep their IDs and permissions.
5. Expose functional metadata through a typed lookup and reuse it for existing marsh/road authoring labels or descriptions where this is a small safe integration. No new generic editor tool, save schema, shader, placement rule or simulation system. Future ice/lava may be documented as planned but must not be selectable as implemented surfaces.

Acceptance: existing selectors, materials, paint tools and saved maps unchanged in behavior; stable IDs documented, no duplicate identities, explicit category/slot filtering. Source review of catalogue callers and one practical build if available. Stop here for owner review. Expected to be small enough for regular ChatGPT.

## 5. TERRAIN-CATALOG2B — Appearance and mechanics profiles (bounded)

**Status:** Completed (source implemented) — awaiting owner validation. (`411d6045`)

Goal: distinct reusable appearance and mechanics references, with real consumers for existing marsh and road; no full terrain simulation abstraction.

- Add immutable typed appearance profiles (provider/material, boundary mode and existing parameters) and typed gameplay profiles (existing marsh tier-speed curve, depression amount, road bonus defaults/map override semantics). Do not introduce generic arbitrary effect dictionaries, per-unit polymorphic dispatch, new per-soldier catalogue queries or resource loads in hot loops.
- Bind the current marsh and road rendering paths at existing rebuild/material setup points. Preserve their exact current visuals, resource choices, layer order, depth offsets and lighting. Do not begin the marsh redesign here.
- Move or expose existing marsh constants/formula through a small typed shared mechanics helper if this can be done without new per-unit work. Keep existing MarshCells/RoadCells membership, strongest-slowdown then road multiplication, existing aircraft handling, map-specific road setting and terrain height rebuild behavior. Resolve static/profile values once or use compile-time constants; no per-tick dictionary lookup or allocations.
- Forest and water entries may reference their existing specialized providers/mechanics contract without migrating their complex systems. No changes to existing forest crushing, targeting, dense blocking, water/bridge navigation or obstacle budgets.
- Preserve save schema, undo, editor review, battle entry, serialized enums and map overrides. Add no configurable gameplay tuning UI in this pass.

Acceptance: exact parity for tier-speed endpoints/interpolation, overlap order, four-sample marsh depression and road override; unchanged paint visuals and old maps. Document actual profile APIs and authoring steps. If inspection shows a broad simulation migration is needed, stop and split a separately approved 2B follow-up. Regular ChatGPT can handle the bounded version independently of 2A; no requirement to migrate every terrain mechanic at once.

## 6. MARSH-VISUAL1 — Wetland appearance

**Status:** Completed (source implemented) — awaiting owner validation. (`1aaa0e06`)

**Implementation:** Dedicated MarshSurface material/profile, shared organic boundary helper and geometry, stationary irregular pools, mud/moss and restrained directional wet glints. Existing weather ordering, paint masks and mechanics retained. See terrain authoring for provisional tuning. Awaiting owner shader import and visual acceptance; do not begin procedural marsh until accepted.

After catalogue bindings, replace the marsh-specific appearance with an independently authorable material/finish while reusing batched terrain-following overlay geometry. Target saturated ground rather than a green striped river: irregular shallow puddles, dark damp earth, muted olive moss, small subtle glints, gently varied wetness, natural soft perimeter. Avoid strong repetitive directional channels, conspicuous animation and bright shiny patches.

Generalize the existing organic floor-boundary mesh/UV contract only as needed for marsh; preserve the current forest and road paths and skip edge math for surrounded cells. Reuse existing noise resources/mipmaps, shared lighting helpers and correct world-space mist/fog ordering. Dedicated marsh material may sample bounded static wetness and cheap ripple detail; no additional meshes per cell, full-screen refraction or dynamic reflection camera. Keep gameplay mask, movement and depression unchanged. Separate actual water lakes from puddle shading; no new water blockers within marsh. Author provisional settings centrally and allow owner tuning.

Acceptance: owner visual comparison on grass/earth, day/night, fog, near/far zoom, adjacent forest/road/water and sloped terrain. Existing forest/road appearance and mechanics unchanged. If lighting/pool refinements need a second pass, use MARSH-VISUAL2 before procedural marsh. No procedural marsh placement yet.

## 7. LIQUID-BASIN1 — Recessed natural lake bodies

### A — Contract and opt-in settings

**Status:** Completed (source implemented) — awaiting owner validation. (`bcf77c68`)

Design explicit per-body surface elevation, basin depth, bank slope/transition and stable identity or deterministic connected-component mapping. Choose a minimal backwards-compatible saved representation after inspecting WorldPaintData and terrain authoring/undo. Legacy maps and industrial banks retain current terrain-following rendering by default; natural 3D basin is opt-in until owner accepts. Do not infer gameplay or liquid levels from shader colours. Define how paint/erase, merging/splitting bodies, map resize, elevation edits and saved overrides invalidate derived basin geometry. Document limits and fallback/rejection for impossible bodies. No actual basin deformation or movement change in A.

The saved settings are `WorldPaintData.RecessedNaturalLakes` (off by default) and `LakeBasinDepth` (1.5 world units, range 0.5–4). Only Natural Sandy water uses them. Existing water cells remain authoritative. A body is a four-neighbour connected component of valid water paint after rock and map-bound filtering. Its level, bank transition and geometry are derived at rebuild time from the final authored height samples, so merges, splits, undo, resize and elevation edits need no persistent body IDs or mesh data. Narrow, overlapping or unsuitable bodies retain the current surface path. The depth setting targets the interior of an eligible body.

### B — Geometry and integration

**Status:** Completed (source implemented) — awaiting owner validation. (`6dbf4561`)

Source implemented. The Water tool exposes Natural Sandy, Recess natural lakes and Lake depth. Eligible components lower only native samples whose adjacent triangles fit inside the paint, and use a horizontal surface slightly below the lowest affected original sample. Bridges, authored cliffs, trenches, painted deployment zones and fortress locations retain the existing path. Procedural generation defaults remain legacy; generated maps can opt in after opening in the Level Editor. See the world-paint guide for setup and validation.

Start with still natural lakes/ponds, not flowing sloped rivers. For each eligible body, derive a recessed terrain basin with shallow banks and deeper interior, plus a separate approximately horizontal liquid surface at its authored level. Generate deterministic terrain data and shared render mesh at map build or paint commit. Avoid clipping, leaks, disconnected geometry, false shores, unsupported spill simulation and steep terrain discontinuities; reject invalid combinations rather than flooding arbitrary land. River bodies may keep legacy terrain-following path until a separately approved stepped/flowing-water design.

Integrate basin shaping at the correct height rebuild stage, after natural shaping/flatness and before final slope classification, occupancy, grounding, habitat and scenery suitability. Preserve authored cliff/trench/bridge precedence, protected fortress/deployment areas and existing navigation exact cell/rectangle budgets. Review how native slope triangles under water and bank edges interact with water blockers so they do not create duplicate/incorrect blockers or prevent bridge crossings. Preserve bridge deck height and clearance; do not accidentally add sand bars at bridge cutouts. Do not change dry land outside bounded bank influence. Keep legacy water mask authoritative unless a separately approved migration changes it.

Preview/review/editor/battle must share the same effective geometry and body level. Cache derived meshes and height data by existing revision; do not rebuild per frame. Use existing mesh batching/chunking and terrain compiler. No fluids, buoyancy, physics bodies per cell, interaction, erosion, or gameplay damage. Preserve old saves with no basin settings.

Acceptance: several lake shapes/sizes, irregular terrain, shallow/deep edges, editing and undo, save/reopen, bridge crossing, slope diagnostics, deployment, legacy industrial and River Divide maps. Owner validates geometry/navigation before surface phase. This phase crosses heightfield, save/editor and navigation boundaries; Codex recommended, split further if necessary.

## 8. LIQUID-SURFACE1 — Depth-aware water

Use the basin's actual vertical depth (surface elevation minus effective bed height) instead of only shore distance for opt-in natural lakes. Preserve shore-distance treatment where useful and legacy path for old water. Use muted shallow-to-deep colors, subtle ripple normals, analytic sky/fresnel/specular, optional edge foam/shore variation, correct light-facing highlights and night appearance. Prefer baked/static depth attributes or a bounded generated mask; avoid expensive screen-depth/refraction and real-time reflection cameras by default. Keep opaque or restrained transparency as appropriate to the existing rendering architecture, with correct fog/mist and no excessive overdraw. No interaction required; water can appear volumetric because the terrain actually forms a basin. Author material settings independently of mechanics and preserve industrial trim.

Acceptance: owner visual and GPU review at near/far views and multiple lake sizes; no claim of performance gain without measurement.

## 9. LIQUID-CATALOG1 — Reusable liquid definitions

Once basin and surface contracts are proven, register reusable liquid definitions in the functional terrain catalogue. Each definition references geometry/basin policy, material/appearance, authoring/climate eligibility and independent gameplay behavior. Migrate water first using existing stable cell data and compatibility adapters. Natural/industrial variants should be appearances/geometry options, not different movement rules. Allow future lava to reuse basin geometry with its own molten/crust material and genuine emission; do not create selectable lava or damage until authorized. Frozen water/ice can use solid surface geometry and separate traction profile; do not infer ice from winter pigment. No universal dynamic-liquid simulation.

## 10. MARSH-GEN1 and MARSH-HABITAT1

After marsh visual acceptance, add procedural marsh coverage (default 0), patch size, irregularity and water proximity preference, optional lowland preference if supported by finalized terrain. Use deterministic irregular connected patches, not random cell scatter. Preserve existing terrain/water/rock/cliff/protected-area eligibility and paint budgets. Marsh is passable with current mechanics; do not convert it into lake blockers. Because marsh depression changes height, establish ordering that samples a preliminary finalized natural surface for suitability then applies depression before final slope/grounding analysis and dependent habitat/preview. Do not introduce a cyclic rebuild or silently change existing zero-setting seeds. Preview actual/requested coverage and shortfalls. Reuse saved MarshCells and existing editor brush.

MARSH-HABITAT1 is separate: use existing habitat/scenery catalogue and batching for optional reeds, moss, low shrubs and wetland plants, with density controls and conservative budgets. No new blockers from cosmetic vegetation. Reuse shared lighting and climate compatibility.

## 11. Future ICE1 and LAVA1 (not authorized)

Ice: decide whether solid frozen lake, slippery ground overlay or both; agree on traction/acceleration/turning, traversability, unit classes and climate behavior before implementation. Avoid changing global movement or assuming snow is slippery.

Lava: choose impassable or damage-bearing behavior, thermal effects, exposure timing and unit immunities only after owner approval. Share basin infrastructure where suitable, but keep emissive molten appearance distinct from water reflections. No fluid interactions or new damage mechanics in catalogue/basin phases.

## 12. Workflow, scope and validation

Follow CodePreferences.md. One focused commit per approved milestone, update this roadmap status and actual terrain/paint/lighting authoring documentation, append required dated devlog entry for source implementation, push main without force. Check main for concurrent changes. Prefer source/diff review and one practical C# build if available; shader import only where Godot readily available. Owner handles visual/gameplay/FPS acceptance. Report any unavailable builds, assumptions, changed defaults and remaining validation. Do not advance owner-gated phases without approval. The original planning commit introduced no source changes.


## 13. TERRAIN-SAND1 — Textured sand terrain

**Status** — TERRAIN-SAND1A through 1D source implemented. Awaiting owner validation.

- **1A** adds an opaque sand material with an original packed detail tile, world-space projection and slope-dependent side blending.
- **1B** adds Golden, Pale, Red, Rocky and White Sand as five profiles of the shared material.
- **1C** registers stable IDs and appended enum values. Both temperate presets offer sand as an optional terrain selection.
- **1D** reuses the seeded composition mask and crossfades sand finishes in the existing ground draw.

See the [terrain authoring standard](../../WORLD/TERRAIN/TERRAIN_AUTHORING.md#textured-sand-terrain-sand1)
for tuning and the owner visual, save/load and GPU checks.
