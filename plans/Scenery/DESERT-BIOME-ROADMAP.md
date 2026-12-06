# Desert Biome — Scenery, Rocks and Climate Roadmap

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Planning date:** 2026-12-06  
**Status:** Planned — owner approval required for each implementation milestone.  
**Dependency:** TERRAIN-SAND1 source implemented (commit `5f0c90ab`); owner visual acceptance remains separate.

## 1. Objective and order

Build a distinctive, naturally varied desert biome around the five existing textured sand profiles. Add small, reusable content packs first and integrate a complete procedural desert climate last. The result should range from nearly barren sand plains to rocky deserts, sparse acacia woodland and palm-lined water edges. Use muted semi-realistic pigments and readable faceted geometry consistent with the existing low-poly battlefield art.

| Order | Milestone | Deliverable | Status |
| --- | --- | --- | --- |
| 1 | DESERT-SCENERY1 | Cacti, acacia, palms, desert shrubs, dead shrubs and dry grass | Partial — Saguaro and Acacia source implemented; remaining assets planned |
| 2 | DESERT-ROCKS1 | Four desert rock formation profiles | Planned |
| 3 | DESERT-CLIMATE1 | Desert / Arid procedural climate, sparse defaults, sand composition and habitat-aware selection | Planned |

Implement and review one milestone at a time. SCENERY1 and ROCKS1 must be independently useful via manual editor brushes before the climate exists. CLIMATE1 depends on both catalogues being registered. Do not use this roadmap as authorization for dunes, new mechanics or movement changes.

## 2. Mandatory preparation and current source anchors

Read AGENTS.md and its mandatory root documents in full, then the applicable current standards and live providers:

- WORLD/SCENERY/SCENERY_AUTHORING.md, WORLD/SCENERY/README.md, WORLD/SCENERY/SceneryCatalog.cs, TreeAppearance.cs, OakTreeMesh.cs, BirchTreeMesh.cs and the existing decorative mesh providers.
- VISUALS/RENDERING/LIGHTING_AUTHORING.md and the shared scenery lighting/finish implementations.
- WORLD/WORLD_PAINT/README.md, WorldPaintData, forest/rock/decoration mesh providers, placement tools, preview and runtime batching.
- WORLD/HABITAT/README.md, WORLD/CLIMATE/README.md, ClimateCatalog.cs, WORLD/TERRAIN/TERRAIN_AUTHORING.md, TerrainCatalog.cs and current procedural generator/editor code.
- plans/Scenery/ROCKS-STANDARD-ROADMAP.md, existing scenery and terrain roadmaps, and relevant lessons-learned entries.

Planning snapshot: TERRAIN-SAND1 registered Golden, Pale, Red, Rocky and White Sand, with same-family composition. The sand definitions currently carry Temperate eligibility, not Arid. ClimateCatalog currently has three presets; its ResolveForest fallback returns pine when no eligible living trees exist. Existing Layered Rock Outcrop is already Arid-compatible. Existing habitat preferences primarily govern decorative assets; do not assume they automatically influence forest-family assignments.

Use the actual latest main source when implementing. Preserve the active movement optimization roadmap and existing benchmark presets.

## 3. DESERT-SCENERY1 — Desert vegetation catalogue

**DESERT-SCENERY1A:** Saguaro Cactus source implemented / awaiting owner validation. Uses the existing decorative shrub provider, two cached mesh tiers, Arid tag and habitat metadata. Height 1.55 world units before seeded scale, approximately half an ordinary pine. 

**DESERT-SCENERY1B:** Acacia source implemented / awaiting owner validation. Four crown LODs, branching trunk, Arid tag and species-level forest-floor opt-out. No ground overlay on acacia cells; woodland gameplay and other species' floor behavior preserved. Five assets remain planned.


**SCATTERED-TREES2:** Source implemented / awaiting owner validation.
The generator can scatter Acacia on sand with zero forest coverage through
the existing decorative tree stamps. The independent species picker is
available before DESERT-CLIMATE1, and both scatter modes expose cluster size.
See the [scattered tree controls](../../WORLD/SCENERY/SCENERY_AUTHORING.md#scattered-trees2--independent-placement-and-clustering).

### A. Species and visual design

Add the following proposed stable lowercase IDs, descriptions, previews and compatible placement providers. Final IDs must be unique and remain stable once persisted.

| Proposed ID | Display name | Design | Placement |
| --- | --- | --- | --- |
| desert-saguaro | Saguaro Cactus | Upright ribbed green column, irregular raised arms, restrained tonal variation | Decorative shrub |
| desert-barrel-cactus | Barrel Cactus | Small rounded ribbed body, subtle spines represented by low-cost geometry or tonal detail | Decorative ground vegetation or shrub, based on actual footprint |
| desert-acacia | Acacia | Broad flat umbrella crown, sparse irregular foliage, branching slender brown trunk; no floor overlay | ForestCell tree |
| desert-date-palm | Date Palm | Tall segmented trunk, splayed curved fronds, varied silhouettes and muted green crown | ForestCell tree |
| desert-scrub | Desert Scrub | Low irregular sparse woody shrub, muted olive/brown leaves | Decorative shrub |
| desert-dead-shrub | Dead Desert Shrub | Barren twig clusters, dry brown/grey branches, sparse silhouettes | Decorative shrub |
| desert-grass-tuft | Dry Desert Grass | Small irregular groups of straw-coloured blades, dry tan tips | Decorative ground vegetation |

Use original faceted meshes and seeded scale, rotation and colour variations. The cactus palette should be naturally muted, never fluorescent. Avoid uniformly symmetrical crowns or perfectly regular clusters. Keep texture/geometry detail appropriate to normal battle zoom; no individual animated spines, leaves or branches.

Register Arid compatibility for new assets. Manual painting must be available in any climate through supported existing Scenery tools; do not enable procedural desert assets in existing temperate or snowy climates by default.

### B. Placement, LOD and lighting contracts

- Reuse SceneryCatalog, shared mesh providers, TreeAppearance, seeded palettes and existing decorative layer definitions. New acacia and palm trees must provide all four forest mesh tiers, stable ground pivots, correct crown/trunk separation or baking, bounds, shadow behavior, sway and fall/crush compatibility. Preserve existing tree indices and family IDs. Both use ordinary/dense forest mechanics if painted as woodland; isolated cosmetic vegetation must not implicitly create forest cells.
- Cacti, scrub, dead shrubs and dry grass are cosmetic only: no blocking, forest cover, concealment or speed effects. Use the existing decorative ground/shrub placement and LOD paths (full/simplified for shrubs, ground vegetation tier policy, hidden far/strategic). Keep footprints within the documented supported bounds; a tall saguaro may need a conservative compact authored scale and verified height/bounds. If tall decoration cannot fit the provider's supported envelope, keep a smaller saguaro or report a separately scoped provider limitation, never register it as a forest cell merely to get a taller mesh.
- Use shared MatteFoliage, WoodBark and existing compatible decorative finishes; ground anchor meshes correctly on slopes and preserve instance colour/alpha/custom-data semantics. No asset-specific night brightness or duplicate lighting.
- Preserve batching, chunk culling, shared materials, existing scenery instance caps and toggles. No per-prop nodes, processing callbacks, physics bodies, material allocations or runtime habitat queries.
- Expose catalogue-driven Level Editor brush cards and production mesh previews in Entity Editor, including supported LOD tiers, dimensions and habitat metadata. Reuse existing tools, paint/erase, undo/redo and save/load paths.
- Use existing seeded habitat preference metadata for decorative assets. Suggested profiles: saguaro/barrel cactus favour open/rocky ground; scrub favours open/rocky ground and edges; dead shrubs favour dry open/rocky ground; dry grass favours open ground with modest water-edge preference. Treat these as relative weights, not guaranteed percentages. Do not add new habitat tags merely for sand; no per-unit checks or sampling of render masks for gameplay.

### Acceptance

Manually paint each asset on flat and sloped sand, compare near/far/strategic views, day/night, brush and Entity Editor previews, undo/redo, save/reopen. Verify decorative-only stamps add no authoritative blockers, woodland rules remain unchanged and existing temperate/snowy assets render identically. Inspect all new tree and shrub LOD tiers and bounds. Document any scale limitation and owner visual tuning required.

## 4. DESERT-ROCKS1 — Desert rock formations

### A. Four profiles

Build on the existing ROCKS-STANDARD1 catalogue and formation-stamp provider, not a new rock renderer.

| Proposed ID | Display name | Design |
| --- | --- | --- |
| sandstone-outcrop | Sandstone Outcrop | Warm tan/ochre weathered, broad sedimentary slabs with irregular stacked layers |
| desert-rock-spires | Desert Rock Spires | Narrow upright eroded columns, varied heights, clustered silhouettes |
| desert-weathered-boulders | Weathered Desert Boulders | Rounded but faceted irregular boulders with softer edges and warm neutral pigments |
| red-layered-outcrop | Red Layered Outcrop | Muted rust/red sedimentary bands, broad stepped profiles with low mesa-like silhouettes |

Reuse existing layered-rock and original outcrop builders where suitable. Add small reusable mesh providers only where a distinct silhouette cannot be achieved via profile settings. Prefer seeded geometry variation and baked vertex colours; use Natural Stone or the appropriate shared existing finish. Avoid saturated orange, noisy striping and unnecessarily high triangle counts. These are rock-cell appearances, not generated terrain cliffs or new heightfield features.

### B. Integration

- Register stable IDs, Arid tags, production geometry providers, compatible brush labels, previews, bounds and all existing rock mesh tiers. Preserve adaptive chunking, contact shadows, existing LOD behavior and strategic presentation.
- Use existing rock appearance assignment, per-cell override, default and mixed formation pathways. New assets must work with manual painting and be eligible for climate selection once CLIMATE1 exists.
- Preserve RockCells as authoritative blockers. Appearance changes must not alter occupancy, compiled obstacle rectangles, clearance, slopes or route costs. Respect existing footprint and type-boundary limits; keep spires and wide formations anchored and inside supported footprints so they do not misleadingly obstruct neighbouring passable ground.
- No changes to rock-density algorithms, ridge geometry, navigation budgets, water/bridge rules, or existing snow accumulation. Desert rocks need no snow variant in this pass; existing snowy rock behavior stays unchanged. Manually selected incompatible climates may use the bare appearance through the existing policy.

### Acceptance

Compare each profile at all rock LOD tiers and day/night. Paint adjacent types, undo, save and reopen; verify preview matches live mesh. Generate or repaint the same rock-cell mask with existing and new appearances and confirm rock-cell and obstacle rectangle counts are identical. Check that changing the rock appearance is purely cosmetic. Owner validates visual style and performance.

## 5. DESERT-CLIMATE1 — Procedural Desert / Arid

### A. Climate and eligibility

- Register a new stable climate ID (proposed `desert-arid`), display name Desert / Arid, with ClimateTags.Arid, Golden Sand as default, acacia as default living family if forest coverage is enabled, Snow=false and Seasonal=false.
- Add Arid compatibility to all five existing sand profiles while retaining their current Temperate eligibility, numeric IDs, material profiles and same-family composition behavior. Do not remove sand from existing generator choices.
- Use catalogue eligibility for desert trees, rocks, shrubs and ground vegetation. Prefer the new desert rocks plus the already compatible Layered Rock Outcrop. Respect intentionally Unrestricted assets; inspect actual eligible lists and avoid unintended lush ground vegetation or forest-family fallbacks.
- Preserve all current climate IDs, ordering, default terrain/species, snow/seasonal controls and legacy inference. Explicit desert selection must be reliable; ambiguous legacy sand maps must not silently change climate. Saved maps retain their resolved terrain, composition, cell masks and appearance IDs; no migration or mandatory new climate field.
- Make zero forest coverage a valid desert configuration: do not require a selected regional species when forest/scattered-tree work is disabled, do not silently generate pine, and do not fabricate empty woodland. ResolveForest's legacy pine fallback must remain compatible for existing climates; guard desert generation/selection at the appropriate boundary. Positive forest coverage must use a valid Arid living species or give an actionable validation message.
- Keep manual editor brush access independent of procedural climate.

### B. Sparse desert generation and composition

Use existing generator controls, masks, seed streams, budgets and map size/elevation options.

Suggested initial tuning for a fresh Desert / Arid selection (provisional owner-adjustable values, not universal hardcoded limits):

| Control | Suggested default |
| --- | --- |
| Base terrain | Golden Sand |
| Layer 1 | Pale Sand, approximately 15–25% coverage |
| Layer 2 | Rocky Sand, approximately 5–15% coverage |
| Forest coverage | 0% by default; user can enable |
| Dense forest share | 0% |
| Decorative ground vegetation | Sparse, around 3–6% on existing amount control |
| Shrub amount | Sparse, around 3–6% on existing amount control |
| Fallen wood | 0% |
| Rock outcrops | Low/modest, around 5–10% on existing density control |
| Habitat influence | Enabled at a moderate/high value for the new desert preset only, if supported |

Clarify actual slider semantics before choosing exact values; decorative Amount is not literal map coverage. Default changes apply only to newly chosen Desert / Arid settings, not existing presets/maps or repeated preview refreshes. Preserve explicit user overrides using the existing settings lifecycle. All coverage controls must still support zero. A completely barren sand map with no trees, decorative plants or rocks must generate successfully. Retain existing optional water, roads, elevation and rolling-terrain controls. No new dune height shaping.

Use existing TERRAIN-SAND1 composition controls and deterministic mask for optional organic sand variations. Keep sand-to-sand composition only and preserve disabled composition behavior. Do not infer authoritative slope, habitat or collision from sand pigments. No new textures or material changes required.

### C. Habitat and water edges

- Reuse current HabitatPreferences and shared map-generation habitat analysis for decorative scatter. Prefer sparse desert plants on open and rocky terrain; avoid water, blocked areas and incompatible terrain via existing placement validation.
- Palms should be favoured around water when woodland/scattered trees are enabled, while acacia can populate dry open woodland. Current habitat preferences do not automatically apply to trees. Inspect existing forest regional assignment and water-edge data: if needed, implement a bounded, deterministic, desert-only species assignment preference at generation time, using existing eligible forest cells and cached habitat/distance information. Do not create forest cells, alter masks, force water generation or perform new per-frame work just to place palms. Preserve explicit single-species choice and regional exclusions. If no water exists, allow a sensible acacia-first distribution when both are eligible; explicit palm-only selection must remain possible.
- No new oasis geometry, hydrology, plant simulation or terrain-specific movement mechanics. If palm habitat selection requires a broad generator refactor, document the limitation and retain manual/single-species placement rather than changing unrelated forest behavior.

### D. Editor and preview integration

Expose the climate in the existing generator picker. Populate compatible terrain and scenery controls from the shared catalogues. Refresh previews and tooltips coherently; hide or disable snow/seasonal settings as appropriate and allow a valid empty forest configuration. Reuse current generation preview, review/finalize and save/reopen workflows. Preserve existing generated layout for existing climates and equivalent settings/seeds. No duplicate desert-specific generator.

### Acceptance

Generate a barren desert, a rocky desert and a sparse desert with optional water and palms. Try all five sands, optional composition, single/mixed rock selection, zero forest coverage, explicit acacia/palm choice, regional exclusions, and climate switching. Check same-seed determinism, old temperate/snowy generation parity, map previews, finalize, saved map reopen, and a live battle. Compare map sizes including 256 and 1024 if practical for owner testing. Ensure no unintended pine, snow or lush forest generation and no new work in movement/targeting/separation loops. Keep existing pathfinding and obstacle budgets intact.

## 6. Shared scope and performance boundaries

- No changes to SIM60, movement, navigation, targeting, separation, combat, slope rules, clearance, collision, or terrain height data algorithms. New tree/rock placements use only existing authoritative woodland/rock mechanics; decorative props remain visual only.
- Existing scenery LOD/instance budgets and feature switches govern new compatible assets. Reuse existing batch material caches, static/seeded generation and chunk rebuild lifecycle. Any necessary new substantial optional feature requires an appropriate master toggle per CodePreferences; avoid inventing new toggles for simple catalogue entries.
- Keep existing performance-test maps and defaults untouched. Do not claim FPS or GPU cost without actual measurement.
- Out of scope: new sand textures/materials, dunes, sandstone cliff shader, oases as new geometry, sandstorms, haze/weather, footprints, vehicle tracks, sand deformation, new props/buildings or POIs, sand movement penalties, new unit content, unrelated refactoring.

## 7. Completion and validation for each milestone

Follow the minimal validation policy: focused source/diff review, one basic C# build if practical, and specific owner-side visual/gameplay/performance checks. Do not run large suites or lengthy benchmarks by default. Record what was actually tested and what was not.

Update the existing scenery, rock or climate authoring documentation with new IDs, parameters, eligibility, LOD/placement requirements and any limitations. Update this roadmap's milestone status, append one concise devlog.md entry for source implementation, and commit/push one focused milestone at a time to main unless directed otherwise. Report changed files, commit SHA, validation, unresolved limitations and decisions. Do not mark a milestone Accepted until the owner has validated it.
