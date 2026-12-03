# SCENERY ROADMAP — Modular scenery, climates and procedural habitats

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** SCENERY-STANDARD1, CLIMATE1, Birch, SCENERY-REGIONS1, SCENERY-LAYERS1A/B/C and SCENERY-HABITAT1A/B/C completed at source level; fallen wood habitat integration (1D) also implemented. Awaiting owner validation. Final SCENERY-AUTHORING1 consolidation and further CONTENT-EXPANSION remain open.

## 1. Objective and handoff

Build on the existing scenery catalogue, forest renderer, world paint, chunked MultiMesh batches and adaptive LODs. Make new trees, shrubs, rocks, ground vegetation, fallen logs, ruins, fungi and exotic vegetation primarily content-authoring tasks rather than core programming tasks.

Climate determines eligibility; scenery definitions determine appearance and supported placement; future regional/habitat generation determines distribution; shared rendering handles efficient presentation.

**Codex: implement SCENERY-STANDARD1 and CLIMATE1 sequentially when authorized. Do not implement the birch tree. The owner will have regular ChatGPT add Birch after the first two milestones, as a practical demonstration of the new authoring contract.** Birch must be able to use distinctive white bark, slender proportions, its own foliage palette and appropriate LODs, with catalogue-driven editor discovery and climate eligibility. Do not add birch-specific infrastructure or placeholder assets in advance. If its later authoring exposes a missing shared capability, report it and address the narrowly scoped gap with owner approval.

Milestone 3 is source implemented. Milestone 4 is a detailed future plan, and milestones 5–7 remain briefs. Future implementation requires the owner's direction. Preserve existing content, gameplay and saves throughout.

## 2. Mandatory reading and workflow

Read `AGENTS.md` and all mandatory referenced documents in full: root `README.md`, `CodePreferences.md` and `endgoal.md`.

Inspect live source and feature documentation, especially:

- `WORLD/SCENERY/README.md`, `WORLD/SCENERY/SceneryCatalog.cs`, `WORLD/SCENERY/OakTreeMesh.cs`.
- `WORLD/WORLD_PAINT/ForestCover.cs`, `ForestTree.gdshader`, `ForestBatchSettings.cs`, `SceneryLodSettings.cs`, `ForestCrushing.cs`, `ForestFloor.cs` (all under WORLD/WORLD_PAINT).
- `WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs`.
- `UI/Editor/LevelEditor.Procedural.cs`, `UI/Editor/RuntimeEntityEditor.Scenery.cs`.
- World paint data, appearance resolution, serialization, editor brushes, dense species selection, rock and undergrowth providers.
- `plans/Scenery/SCENERY-BATCH1.md`, `plans/Scenery/SCENERY-BATCH2.md`, `plans/Scenery/SCENERY-LOD1.md`.
- `UI/SciFi/README.md` before modifying the procedural UI.

Historical plans may not match current source. Follow existing ownership conventions and prefer extending working systems over introducing parallel ones. Follow the owner's minimal validation policy: focused source/diff review and one basic C# build per implemented milestone where practical; no extensive simulations, visual tests or performance benchmarks by default. Report unavailable checks honestly. Append one concise entry to `devlog.md` per completed implementation, update relevant documentation, and prefer one focused commit per milestone on the authorized branch. Report changed files, commit SHA, authoring interfaces, migration decisions, actual checks and owner-side acceptance work. No measured FPS claims without measurements.

---

# 01 — SCENERY-STANDARD1: Shared scenery authoring architecture

**Status:** Source implemented — awaiting owner validation.
**Dependency:** Existing scenery catalogue, batching and LOD systems.

## 3. Objective

Extend the existing `SceneryCatalog` into the authoritative source of scenery identity, appearance, rendering capabilities, placement compatibility and climate eligibility. Remove species-specific assumptions from shared forest rendering where required for new content, while preserving current appearance and generation behaviour.

No new scenery assets, procedural regional distribution or new placement/rendering layers in this milestone.

## 4. Standardized scenery definitions

Extend existing definitions with appropriately typed common metadata:

| Field | Responsibility |
| --- | --- |
| Stable ID | Persistent identity across saves and editors |
| Display name / description | Editor metadata |
| Category | Trees, rocks, undergrowth and future categories |
| Placement type | Compatible implemented placement provider |
| Climate tags | Supported environmental climates |
| Mesh / preview providers | Shared canonical geometry and editor representation |
| LOD capabilities | Supported visual quality tiers |
| Gameplay classification | Decorative versus gameplay-affecting |

Use typed category-specific settings rather than one oversized record containing irrelevant fields. Preserve existing registrations and IDs. Future categories may be representable, but do not expose them as functional editor tools without implemented placement infrastructure.

## 5. Tree-specific settings

Introduce tree visual definitions supporting:

- Height and width multipliers; seeded height and width variation.
- Crown radius and positioning; consistent terrain-relative origin.
- Trunk geometry and material providers, dimensions and positioning.
- Foliage appearance and optional seasonal and snow support.

The live forest renderer uses pine-oriented dimensions and shared trunk construction for custom species. Migrate existing pine and oak values into the new contract so current visuals, seeded transforms and placement remain equivalent. A future birch, willow or palm should configure its proportions and trunk without new species-specific branches inside shared rendering.

Use shared defaults wherever reasonable. Keep these dimensions cosmetic: do not change authoritative painted forest cell footprints, navigation restrictions, concealment, line-of-sight or density mechanics.

## 6. Shared trunk and crown providers

Allow species to supply trunk and crown geometry/materials independently through compatible shared providers. The existing forest renderer remains responsible for terrain anchoring, seeded transforms, cosmetic lean, wind sway, canopy fading, shadows, destruction/falling, crushing, chunking, MultiMesh batching and LOD selection.

Keep the shared lifecycle and shader contracts. Cache reusable meshes/materials by compatible species, component and LOD; batch appropriately where species have distinct trunk geometry or materials. Avoid per-tree nodes and materials. Falling trees and destruction must continue using the correct species appearance. Existing pine and oak are migration references, not a request to rebuild their meshes.

## 7. Shared foliage palettes

Generalize `OakFoliage` into a reusable appearance sampling contract with:

- Base and secondary foliage colours.
- Seeded brightness and colour variation.
- Optional seasonal palette, progression, coverage and variation.
- Optional snow appearance.

Preserve existing oak autumn colours and controls (including seeded coverage, progression and spread) and subtle pine brightness variation. Future species must be able to supply their own palette rather than inherit oak colours.

Preserve existing shader instance RGB, alpha/opacity and custom-data semantics. Share sampling between runtime forest rendering, Entity Editor, procedural map preview and seasonal swatches. Avoid duplicated species-specific palette logic and keep the current seed behaviour for existing content.

## 8. LOD contract

Reuse the existing adaptive scenery LOD system:

| Tier | Tree representation |
| --- | --- |
| LOD0 | Full-detail geometry |
| LOD1 | Simplified geometry |
| LOD2 | Distant geometry |
| LOD3 | Overhead representation |

Maintain existing LOD distances, transitions, debug overrides and strategic/overhead behaviour. Providers must preserve origins, proportions and recognizable silhouettes across tiers; trunk/crown components participate in applicable tiers. Do not unnecessarily change existing meshes. Rocks and undergrowth retain their own compatible LOD capabilities rather than being forced into tree semantics.

## 9. Climate compatibility metadata

Introduce shared queryable climate tags applicable to all scenery categories. Proposed initial tags: Temperate, Boreal, Snowy, Arctic, Tropical, Arid and Exotic. Support multiple tags per definition; optional coniferous/deciduous distinctions or other typed metadata may be used where needed to represent existing presets unambiguously.

Illustrative compatibility: pine supports temperate, boreal and snowy environments; oak supports temperate; dead trees retain broad compatibility. These are game-authoring categories rather than strict botanical rules.

Keep snow appearance and legacy snowy variants distinct from biological species identity. Preserve existing stable IDs and mappings. Do not change procedural climate filtering or generation defaults until CLIMATE1.

## 10. Editor integration and migration

Preserve catalogue-driven discovery for Level Editor brushes, ordinary/dense forest species selection, Entity Editor categories/previews and existing LOD controls. Ensure compatible new registrations appear without per-species UI branches, and use canonical proportions, materials and palettes for previews. Manual painting remains unrestricted by climate.

Migrate pine, oak, existing dead and snowy variants, rock outcrop and undergrowth registrations. Migrate common metadata for rocks and undergrowth only; do not rewrite working providers or add new categories' placement infrastructure.

Preserve:
- Stable IDs, existing exported properties/resources and legacy compatibility mappings.
- Existing saved maps, default forest families and sparse per-cell species overrides.
- Existing seeded placement and seasonal settings, visuals, mechanics and procedural defaults.

No mandatory map conversion or regeneration.

## 11. Authoring documentation

Create `WORLD/SCENERY/SCENERY_AUTHORING.md`, referenced by `AGENTS.md` and the scenery README. Require agents adding or materially changing scenery to read it and inspect the closest live provider.

Document registration, stable IDs, categories, implemented placement compatibility, climate tags, species dimensions, trunk and crown providers, shared materials and palettes, LODs, canonical previews, gameplay classification, batching/performance and save compatibility. Use pine and oak as references. Record unsupported capabilities instead of implying planned systems exist. Extend the standard in later milestones.

## 12. Acceptance

- Existing pine and oak look and behave as before, including seasonal and snow variation.
- Existing falling, destruction, canopy fading, crushing, shadows, LODs and dense forest remain functional.
- Existing saves open without conversion; current procedural defaults and deterministic placement remain unchanged.
- Level and Entity Editors discover compatible registrations and display canonical appearance.
- A future species can register different dimensions, trunk and foliage providers without species-specific shared renderer changes.
- No new trees or other assets are created.

Complete and review this milestone before CLIMATE1.

---

# 02 — CLIMATE1: Centralized climate catalogue and scenery eligibility

**Status:** Source implemented — awaiting owner validation.
**Dependency:** SCENERY-STANDARD1.

## 13. Objective

Centralize environmental compatibility and procedural defaults. Replace hardcoded climate dropdown indices and pine-versus-oak selection branches with climate definitions. Enable a catalogue-driven single-species selector while preserving the three existing presets and their default outputs.

Do not implement regional/mixed species generation, new scenery assets, terrain textures or weather mechanics.

## 14. Climate catalogue

Introduce a small shared climate definition/catalogue under appropriate world ownership (suggested `WORLD/CLIMATE/`). Each definition supports:

| Field | Responsibility |
| --- | --- |
| Stable climate ID | Persistent identity where climate is stored |
| Display name / description | Authoring UI |
| Climate compatibility tags | Scenery eligibility |
| Default forest species | Existing single-species generation |
| Compatible base terrain styles | Available terrain selections |
| Default base terrain style | Initial terrain selection |
| Snow support | Relevant snow controls and appearance |
| Seasonal foliage support | Relevant seasonal options |

Support future extensions without speculative infrastructure. Do not couple climate to runtime weather, temperature or time-of-day systems.

## 15. Migrate existing presets

Register the current three climate choices; preserve their visible names, existing defaults, terrain compatibility and behavior.

- **Temperate / Coniferous:** default living pine woodland and existing compatible base terrain styles.
- **Temperate / Deciduous:** default living oak woodland and existing autumn settings and terrain compatibility.
- **Snowy / Arctic:** default pine with existing snowy appearance and dead-tree variation, snow controls and snowy terrain choices.

Additional climate tags can exist but do not expose unsupported tropical, arid, boreal or alien presets. A future climate should become selectable when suitable terrain and content exist.

## 16. Eligibility queries

Provide shared catalogue queries for eligible scenery by climate and category, and the climate's default forest species. Match explicit climate compatibility tags; distinguish living species from dead and snow appearance variants. Eligibility is not an instruction to generate every matching asset.

Define explicit behavior for unrestricted and legacy definitions, missing/invalid climate IDs, no eligible content, invalid defaults, and appearance-only variants. Preserve current defaults as safe fallbacks. A procedural asset requires an implemented compatible placement provider, not merely a matching tag.

## 17. Procedural generator UI

Refactor `UI/Editor/LevelEditor.Procedural.cs` to populate the climate dropdown from the shared catalogue rather than hardcoded indices. Selected climate controls terrain choices/defaults, default forest species, snow and seasonal capabilities, and eligibility queries.

Reuse shared SciFi UI components and retain existing Climate & Environment, Map & Terrain, Liquid, Forest and Rock Settings layout and behavior.

Add a forest species selector with:
- **Climate default** (reproduces existing default).
- Compatible registered living tree species.

One selected species becomes the map's default living forest family. Keep dead tree percentage separate; snowy variants are appearance choices, not duplicate species options. Show applicable snow and seasonal settings based on selected climate and species capabilities. No mixed weights, regional distribution or random individual species selection yet.

## 18. Generator / preview consistency

Update `ProceduralBattlefield` and related paint/appearance paths to use the same resolved climate, species and settings for preview and generation. Keep current deterministic layout and appearance for equivalent existing settings/seeds.

For newly selected species, respect catalogue compatibility and appearance support; avoid unconditional snowy-to-pine substitution for supported future species. Preserve existing snowy default output and fallback behavior. Use shared palette/preview information rather than additional hardcoded species colours. Dead selection, snow, seasonal coverage and seeded appearance remain deterministic.

## 19. Persistence

Use stable climate and species IDs wherever climate settings are actually persisted. Preserve existing authored world paint data, default species and sparse per-cell overrides. Existing painted species remain authoritative. When older data lacks climate metadata, retain existing inferred terrain/climate behaviour. Do not regenerate existing levels on load or reject manually painted scenery due to climate restrictions.

## 20. Future regional contract (not implementation)

The future regional generator will query eligible species, choose dominant woodland species for geographical regions, control diversity and region size, blend boundaries and preserve determinism. Retain an extensible data contract compatible with existing default forest family and sparse per-cell override storage where practical. Do not implement these features now.

## 21. Acceptance

- Existing three presets preserve default generation, snow, seasonal appearance and terrain options.
- Climate dropdown and compatible living species selector are catalogue-driven; no per-species UI branches are needed.
- Climate default reproduces pine, oak and snowy default behavior.
- Snow and seasonal controls reflect supported capabilities.
- Preview and final generation use matching resolved species and appearance settings.
- Manual painting is unrestricted; legacy saves load correctly.
- A compatible new registered species becomes eligible without modifying the generator; a supported new climate can be registered without rewriting the procedural UI.
- No new scenery assets or mixed/regional generation.

## 22. Shared performance constraints for milestones 1–2

Continue existing MultiMesh batches, chunking, shared materials/geometry and LOD/culling/destruction lifecycles. No individual scenery nodes, timers or processing scripts. Resolve climate eligibility at generation/authoring, not per tree per frame. Avoid per-instance material duplication and unnecessary per-frame scans. Keep decoration separate from gameplay; new cosmetic appearance must not silently alter collision, navigation or line of sight.

Owner validation: compare existing pine, oak and snowy maps; preview/generate identical seeded settings; inspect Entity Editor and manual/dense painting; force existing LODs; exercise falling/crushing, undo/redo and save/reopen. Owner performs full visual and FPS acceptance.

## 23. Post-CLIMATE1 handoff — Birch (regular ChatGPT, not Codex)

**Status:** Completed (source implemented) — awaiting owner validation. (`7ca23514`)

After both milestones are completed and reviewed, the owner intends to have **regular ChatGPT** author Birch as the first new content example. Use the new scenery standard: a stable ID, distinctive trunk and foliage geometry/materials, species dimensions, four appropriate tree LODs, own seasonal palette, compatible climate tags, canonical previews and existing shared runtime infrastructure.

No new bespoke renderer, generation branches or gameplay effects. Verify that the existing authoring/editor/eligibility mechanisms discover the registration. Do not include Birch in either Codex foundation milestone.

---

# 03 — SCENERY-REGIONS1: Regional woodland composition

**Status:** Source implemented — awaiting owner validation. Single species and Regional woodlands are available. Mixed woodland remains optional future work.
**Dependency:** SCENERY-STANDARD1 and CLIMATE1 source implemented and owner-reviewed. Birch is a separate regular ChatGPT content pass after milestones 1–2; preferably validate with Birch first, but never hardcode a dependency on it.  
**Scope:** Forest species assignment during procedural generation, supporting authoring/persistence and preview integration. No new species meshes or new gameplay mechanics.

## 3.1 Objective

A large temperate battlefield should contain coherent, visually distinct woodlands: e.g. pine in one grove, oak in another, and birch in a third if registered and eligible. A large connected forest may contain several dominant-species regions. Avoid randomly scattering every species through every woodland by default. A little compatible blending at boundaries is optional. Small maps or isolated groves may use fewer species than are available.

Climate remains a map-level eligibility filter in this milestone. Do not implement multiple climatic zones on one map, temperature simulation or habitat-specific species selection yet.

## 3.2 Mandatory reading and source audit

Follow section 2 and read the implemented `WORLD/SCENERY/SCENERY_AUTHORING.md`, `WORLD/CLIMATE/README.md` and `ClimateCatalog.cs`. Inspect `SceneryCatalog.cs`, `TreeAppearance.cs`, `ProceduralBattlefield.cs` (especially BuildForest, SelectDenseForest, candidate preview), `LevelEditor.Procedural.cs`, `WorldPaintData.cs`, `ForestCover.cs` (Variant, ResolveVariant, CountBatches), editor world-paint snapshots, save/load, duplication, resize, erase and dense/regular conversion paths.

Live source at planning time already uses a climate catalogue and species-specific tree appearance. Verify current source at implementation; do not redo the foundations. Confirm exactly how generated family data is copied into a level, how manual painting changes it, and how the preview resolves the representative tree of dense cells.

## 3.3 Composition settings and defaults

Add typed generation settings, preferably a small immutable composition settings value attached to the existing ProceduralBattlefield.Settings. Preserve existing constructor callers with backward-compatible defaults.

| Control | Proposed default | Semantics |
| --- | --- | --- |
| Distribution | Single species | Existing climate-default / explicit species behaviour unchanged |
| Species pool | All eligible living species | Optional checklist to include/exclude eligible IDs in regional/mixed modes |
| Species diversity | 100% | Maximum share of the selected pool to use; 0% means one dominant species, 100% permits all, subject to space |
| Region size | 60% | Small-to-large characteristic woodland region size; independent of the existing forest pattern |
| Species blending | 10% | Probability/strength of compatible secondary species near region boundaries; 0% means no blending |

These defaults are proposed tuning values, not established balance. Keep single species the default so legacy generator calls and unchanged controls produce existing maps. Keep forest coverage, dense forest, dead trees, snow, autumn settings and forest pattern exactly as independent controls. No forced diversity when only one living species is eligible. In single mode retain climate default plus explicit compatible species selector.

Implement **Single species** and **Regional woodlands** first. If straightforward after both are correct, add **Mixed woodland** as a bounded optional subpass using the same pool and deterministic assignment; it may intentionally intermix species throughout existing woodland. Do not delay regional mode for mixed mode. Document whether mixed mode is implemented and show only working controls.

For regional mode diversity controls the number of species considered, not guaranteed map coverage per species. Choose a stable subset from the enabled pool using map seed; include the climate default if enabled, otherwise choose from enabled IDs. Select at most the available region count for dominant assignments. No separate weights editor is required in this milestone.

## 3.4 Eligibility resolution

Use ClimateCatalog's existing queries and registered living tree roles, supported ForestCell placement and stable IDs. Exclude dead and snow-appearance variants as candidate species. Sort candidates by stable ID before seeded selection so catalogue order and hash iteration cannot change a result. Resolve pool once per candidate generation; do not query catalogue per cell or frame.

On climate change refresh the pool, keep still-compatible explicit choices, and default newly eligible species according to a documented policy. Empty manual selection: prevent generation with a clear inline explanation or restore climate default through the established fallback; never silently choose an excluded asset unless using an explicitly communicated fallback. Missing/invalid IDs use the existing safe climate resolution contract. One eligible species collapses to uniform assignment with no needless region allocation.

## 3.5 Placement pipeline

Preserve the existing terrain, water, cliffs, rock outcrops, forest mask and dense forest selection algorithms and their random streams. Introduce species assignment **after** rankedForest/forest and denseForest are known. Species composition does not add, remove or move forest cells. It must not alter roads, water, protected areas, relief, obstacle compilation or any battle rules.

Recommended approach:
1. Resolve the climate and living species pool once.
2. Build a deterministic 4-connected component map over the existing forest cells, using stable sorted traversal and fixed neighbour order. Include both ordinary and dense forest. Use iterative traversal, not recursion.
3. For small connected groves choose one dominant species. For large components subdivide into coherent territories using seeded region anchors and multi-source traversal (or an equally bounded seeded region field clipped to the component). Region size governs anchor spacing in world/cell units; avoid one region per tree. Use stable tie-breaks. Tiny or narrow slivers attach to a neighbouring region rather than forming noise.
4. Assign dominant species to regions using a separate salted seed. Distribute the selected species across major regions where possible before repeating; avoid forcing every species into tiny isolated pockets. Adjacent regions may have the same dominant species.
5. Compute a narrow boundary belt from cells adjacent to another dominant species. Optionally apply stable per-cell secondary assignment using only the adjacent eligible species, with a probability controlled by blending and distance to the boundary. Interiors remain dominant. Never blend across water, rocks, cliffs or gaps by accident.
6. Resolve a living family for each existing forest cell. Dense cells use the same family for all constituent trees in this milestone; their appearance/dead variation remains per-tree seeded. Do not move or regenerate tree positions.

Exact algorithm may be simplified if it meets coherence, determinism, complexity and acceptance requirements. Use a separate random stream/hash salt from terrain, forest masks, dead/snow and palette sampling. Avoid all-pairs nearest-anchor scans; prefer bounded grid traversal, chunk-local lookup or equivalent. Document region size endpoints and world-scale behaviour; tune on both 192 and 1024 maps. No requirement to force a specific number of woods on every layout.

## 3.6 Persistence and manual painting — critical

Current WorldPaintData stores DefaultForestFamily and ForestFamilies per-cell overrides. Existing ForestCover.ResolveVariant treats an explicit painted family differently from a generated default: the painted flag suppresses random dead-tree replacement. Simply putting all generated regional assignments into the current manual override dictionary would suppress the dead-tree slider for those cells.

Preserve this distinction. Recommended minimal contract: add a serialized sparse generated-family mapping (e.g. GeneratedForestFamilies), leaving ForestFamilies as explicit manual overrides. Resolve:
- Explicit manual family first; preserve existing manual dead-tree semantics.
- Generated regional family next; apply normal seeded dead/snow variation.
- DefaultForestFamily last; apply the existing default variation.

An equivalent explicit origin representation is acceptable if it preserves old save semantics. Store stable string IDs, never transient variant indexes. Choose the most common generated family as map default if that reduces sparse storage and does not affect any existing appearance assumptions; for single mode retain the existing default exactly. Store only non-default generated assignments. Unknown species IDs must use a safe fallback without crashing; manually authored species must never be rejected just because of climate.

Inspect and update all copy/clone/export/import, procedural candidate application, scene save/load, resize, brush erase, undo/redo and dirty chunk paths as needed. Erasing a forest cell removes its generated and manual data; converting regular/dense preserves its existing species. Explicit manual painting overrides a generated region; document how repaint/erase interacts with hidden generated data so stale assignments cannot reappear unexpectedly. Ensure save/reopen never regenerates assignments from the seed. Older maps lacking new metadata retain identical appearance. Do not require climate IDs on old maps.

Share a family-and-origin resolver between preview, runtime batch counting and instance creation. Preserve per-tree seed and the existing dead/snow logic; do not change the meaning of DeadTreeFraction or explicit dead brushes. Inspect canopy edge margins, trunk batching, shadows, falling/crushing and LODs with multiple variants present.

## 3.7 Seasonal appearance

Use the registered shared appearance/palette for each resolved variant, not the climate default's palette for the whole map. Show autumn controls if at least one selected living species supports seasonal appearance and the climate permits it. Snow visibility and sampling respect existing climate/species capabilities. Retain legacy serialized autumn fields where needed; use the same values for all eligible species in this milestone, with species-specific palettes. No per-region season settings or dynamic seasonal simulation.

## 3.8 Procedural generator UI and preview

In the existing collapsible Forest Settings section use shared SciFi controls. Place composition mode after forest pattern or species selection; show pool and relevant sliders only when regional/mixed mode is active. Keep current coverage and dense/dead/snow/season controls visible as appropriate. Preserve preview invalidation and the existing Generate / Apply workflow; do not apply a stale candidate if settings changed.

Preview must draw actual resolved cell family/appearance, with dense forest still distinguishable. Use shared family/origin and representative per-tree appearance seed logic. Keep water/cliff/rock priority and protected zones visible. A lightweight species legend and counts of forest cells per assigned family, optionally regions per dominant species, help distinguish similar green palettes. Label counts as cells rather than rendered trees; dead appearance does not change living assignment counts. Legend uses registered representative colours and is hidden if irrelevant. Optional preview species overlay is a later refinement unless needed for readable debugging; do not build a second generator.

## 3.9 Performance and debugging

Species placement runs only on generation/preview, never during battle. Bound work by grid/forest cells and eligible regions, use compact transient arrays or collections, and avoid allocations per rendered tree. No additional runtime nodes, timers, per-frame species queries or climate processing. Reuse existing chunk+variant batching, cached meshes/materials, scenery LOD/culling and canopy effects. Avoid per-region materials or batches; regional boundaries are data, not new render groups. Track candidate counts and actual per-variant batch counts using existing diagnostics where practical; no fabricated FPS claims. Regional mode is the optional master control and single mode bypasses all regional work.

## 3.10 Implementation sequence

A. Audit data lifetime and introduce shared family resolution/persistence with legacy-equivalent output.
B. Implement deterministic region assignment with single-mode bypass and regional controls, preview and stats.
C. Integrate authoring operations and inspect mixed-species rendering; add optional mixed mode only if straightforward.
D. Update scenery/climate/editor docs and authoring standard with pool, composition, origin rules and supported settings. Follow section 2 validation/logging workflow.

## 3.11 Acceptance and owner checks

- Same old settings/seed in single mode produce the same existing forest/dense masks and living/appearance choices; no legacy level changes.
- Regional mode creates visibly coherent forests with different dominant species when multiple eligible species and sufficient forest regions exist.
- Region size and diversity have understandable effects; zero blending keeps clean boundaries and increased blending affects boundaries rather than entire interiors.
- Species exclusions, climate changes, empty/one-species pools and no-forest maps behave safely.
- Same seed/settings produce identical assignments; changing only composition does not alter terrain, water, rock or forest masks.
- Dense and regular forest retain gameplay rules. Dead percentage works across generated regions while explicit manual overrides retain old semantics. Seasonal and snow appearance remains appropriate per species.
- Preview and applied map agree; manual paint, erase, undo/redo, resize and save/reopen preserve correct species origin and no stale data.
- Owner inspects 192 and 1024 maps, all relevant LODs, strategic view, canopy fading and crushing/falling across species. One basic C# build where practical; no extensive AI testing by default.

**Out of scope:** New trees (including Birch), new climates, multiple climate zones, habitat-dependent placement, new decorative layers, forest mechanics changes and dynamic seasons.

---

# 04 — SCENERY-LAYERS1: Additional procedural scenery layers

**Status:** LAYERS1A, LAYERS1B and LAYERS1C source implemented — awaiting owner validation.
**Dependencies:** SCENERY-STANDARD1 and CLIMATE1. Complete SCENERY-REGIONS1 first per roadmap; reuse its resolved forest masks but do not require regional mode for decorative generation.  
**Scope:** Shared decorative authoring, placement, persistence and rendering foundation; small production examples only. Bulk asset creation belongs to regular ChatGPT/content expansion.

## 4.1 Objective

Make it possible to create rich maps with independently configurable bushes, ground vegetation, fallen logs and small decorative stones, extending existing undergrowth rather than creating separate systems for every asset. Support future ferns, flowers, moss, fungi and exotic flora as compatible registrations. Keep battle simulation untouched: new layers are decorative by default, not obstacles, concealment, projectile blockers or speed modifiers.

The plan intentionally introduces layers in subpasses. Do not attempt to build a complete ecosystem, a large asset library or sophisticated habitat rules at once.

## 4.2 Mandatory reading and source audit

Follow section 2. Read implemented scenery authoring and climate docs, `SceneryCatalog.cs`, `ClimateCatalog.cs`, `WorldPaintData.cs`, `WorldPaint.Undergrowth.cs`, `UndergrowthMeshes.cs`, `WorldPaint.cs`, `WorldPaintMeshBuilder.cs`, `SceneryLodSettings.cs` and actual adaptive scenery owners, `UI/Editor/LevelEditor.Undergrowth.cs`, procedural and Entity Editor files. Inspect existing undergrowth blockers, terrain surface anchoring, editor brush/rectangle/erase, undo/redo, persistence and battle/preview scene lifecycle. Inspect actual shared lighting/shader conventions and LOD debug controls.

Current source at planning time already has Grassland/Rocky/Marsh undergrowth presets with mixed grass, fern, scrub, stone, twig, reeds and cattail shapes. WorldPaintData.UndergrowthCells stores packed integer preset/density/scale stamps; WorldPaint.Undergrowth rebuilds 16-cell chunks and batches by shape, with existing road/water/rock/building/bridge blockers and terrain checks. This is useful infrastructure, not a reason to duplicate it. Catalogue registration currently supplies preset previews and an undergrowth placement type, but does not imply that arbitrary decorative species have live placement or adaptive LOD support. Verify implementation before choosing integration.

## 4.3 Layer model and scope

| Layer | Initial placement/rendering reference | Examples | Gameplay |
| --- | --- | --- | --- |
| Ground vegetation | Extend/reuse existing undergrowth | Grass tufts, ferns, reeds, flowers, fungi | Decorative |
| Shrubs / bushes | Shared decorative scatter provider with larger footprint | Low-poly bush, scrub | Decorative |
| Small decorative stones | Same scatter provider or compatible undergrowth shape | Pebbles, stone clusters | Decorative; distinct from RockCells |
| Fallen wood | Same scatter provider with elongated pose and clearance | Fallen log, branch | Decorative; distinct from fallen live-tree destruction |

Existing painted Grassland/Rocky/Marsh and gameplay-affecting forest, large rocks, marsh, roads and rubble retain their behavior. Do not silently convert existing terrain effects to decoration or vice versa. Ground-cover material painting (e.g. large moss texture patches) is not required; initial ground vegetation means inexpensive instanced geometry or existing undergrowth. No per-blade nodes. Ruins, exotic content and separate gameplay-interactive props are future content.

## 4.4 Catalogue and authoring contract

Extend existing typed scenery definitions only as needed to support compatible decorative placement families. Provide explicit category/layer and gameplay classification (do not rely on an implicit rule that all non-UndergrowthCell types affect gameplay), stable asset ID, climate tags, canonical mesh/preview provider, supported LODs, shared material, preview colour, physical visual footprint, origin, scale range, yaw and optional tint variation. Add optional simple default density/relative selection weight if needed; do not invent complex ecological metadata yet. Future habitat rules should be able to query layer/asset/footprint metadata.

Keep authoring simple: a new compatible asset registers a provider and metadata, not its own generator, renderer or UI branch. A registration should automatically appear in compatible catalogue queries, Entity Editor and supported paint/selection UI. Filter out unsupported placements; do not expose empty/placeholder categories as functional. Legacy undergrowth preset IDs and numeric stamp encoding remain valid; distinguish preset recipes (mixtures) from individual selectable decorative assets.

Reuse existing shape/mesh providers, lighting, palettes and material contracts where compatible. For a new asset family author only the minimum working production example: reuse grass/fern/scrub/stone shapes first; if a larger shrub or fallen log has no suitable provider, authorize at most one simple reference mesh per missing family as part of the scoped foundation. No Birch or extra species/content library in this milestone. Report which examples are reused versus newly authored.

## 4.5 Persisted placement and editing

Choose a compact sparse, serializable representation keyed by stable asset ID and cell/layer, using existing WorldPaintData ownership where practical. Prefer cell stamps with deterministic local scatter over thousands of individual scene nodes/resources. Each supported layer may overlap another on the same eligible cell; avoid one dictionary entry overwriting another layer. A stamp can specify asset/preset ID, bounded density/scale and deterministic seed/variation where required. Do not persist transient mesh indexes. Keep existing UndergrowthCells encoding and loading behavior; if introducing a new representation, use an additive field or explicit backward-compatible adapter, not forced conversion.

Use a single authoritative generated placement result for candidate preview, apply, editor and runtime. Resolve chosen asset IDs at generation; do not reselect them based on changed catalogue contents at level load. Persist seed/stamp identity needed for deterministic positions. Missing asset ID: safely omit with bounded diagnostic or documented fallback; preserve data for future recovery where feasible. Do not regenerate previously authored maps.

Support appropriate Level Editor tools using existing brush infrastructure: category/asset or preset selection, density/scale, brush/rectangle and per-layer erase. Manual painting is unrestricted by climate but still respects legal placement/visual clearance. Erasing one layer leaves others and gameplay masks intact. Check undo/redo, cloning, applying candidate, map resize, reset, save/reopen and playtest paths. Preserve manual paint on normal edits; explicit Generate/Apply follows existing replacement confirmation/semantics. Changing a runtime visual quality toggle does not delete authored data.

## 4.6 Procedural scatter

Add a small reusable generator over existing map bounds/masks after water, rocks, cliffs, forest assignment and terrain height are resolved. Use the existing Candidate and preview pipeline. For each enabled layer:
1. Resolve climate-compatible registered assets with implemented providers once; stable ordering by ID.
2. Build eligible cells using existing gameplay terrain and protected-space masks. Exclude water, cliffs, roads, bridges, walls, building/resource footprints, existing solid blockers and fortress/deployment protected spaces as applicable. A forest cell may host compatible decorative vegetation if visually clear; don't automatically exclude all woodland. No habitat weighting yet.
3. Select bounded coverage using a seeded field or stable ranked candidates. Cluster through inexpensive low-frequency noise/seeded patches, not per-instance searches. Use layer-salted seeds independent of terrain, forest and all other decorative layers.
4. Select a compatible asset/preset and stamp for each accepted cell; generate deterministic within-cell offsets, rotation, scale, tint and terrain anchoring using shared logic.
5. Enforce per-layer and overall budgets, physical footprint clearance and stable tie-breaks. For elongated logs check the full conservative footprint against water/cliffs/solids and terrain discontinuities, not just the centre point. Reuse existing undergrowth terrain checks/blocker queries. Use bounded local occupancy where larger props would overlap excessively; avoid global pairwise comparisons.
6. Store resolved stamps and generate a lightweight preview from the same data. If a provider expands a stamp into several pieces, budget actual instances as well as cells.

Defaults are **off/zero for all new procedural layers** so legacy settings generate identical maps. Existing manually painted undergrowth continues rendering. Toggling or changing one new layer must not change terrain, forest or other independent layer random streams; shared budget contention, if any, must be documented and deterministic. No eligible assets or zero coverage skips work; no unsupported fallback asset from another climate. Use stable sampling rather than iteration-order dependence.

## 4.7 Procedural UI

Add a collapsible **Decorative Scenery** section to the existing procedural generator, styled with shared SciFi UI. Reuse existing preview invalidation and apply path. Initial per-layer controls:

| Control | Purpose |
| --- | --- |
| Enable / coverage (0–100%) | Target share of eligible cells receiving this layer; zero is off |
| Density | Instance density inside covered cells, with bounded provider limits |
| Clustering | Dispersed to clustered distribution |
| Scale | Optional bounded visual scale control |
| Asset/preset selection | Climate default/automatic compatible pool or explicit eligible asset/preset |

Only expose controls actually supported by the provider; reuse existing undergrowth density/scale conventions where possible. Keep labels distinct from gameplay Rock Settings, forest density and marsh. Layer coverage is not guaranteed if clearance or budgets intervene. Show requested versus accepted cells and estimated/actual instance counts where feasible; communicate caps and unavailable eligible assets. Use an overall master generation toggle if useful, with disabled layers bypassing work. Do not change existing default forest/rock/liquid controls.

Preview should remain readable at map scale: use restrained registered colours/markers or an optional decorative overlay; never obscure authoritative water/cliffs/rock/forest masks. Show a concise layer legend/counts. Tiny props need not be individually identifiable in the map preview, but coverage/placement must correspond to applied data. Entity Editor previews use canonical production mesh/material/LOD providers, with representative sample for preset mixtures.

## 4.8 Shared rendering, LOD and budgets

Prefer extending existing undergrowth chunked batching or extracting a small shared decorative scatter renderer owned by WorldPaint/scenery if necessary. Do not create independent renderer per layer. Reuse shared mesh/material cache, terrain surface anchoring, existing blocker suppression and dirty-chunk lifecycle. Batch by spatial chunk and compatible mesh/material/LOD (not per individual prop). Store compact pose/tint arrays. Share geometry/materials; no per-instance material duplication, timers, physics bodies or _Process per prop.

Integrate with current scenery quality/LOD settings and camera/strategic-state update cadence; do not assume existing undergrowth has adaptive LOD just because trees do. Add only necessary shared settings to appropriate config, including a master enable toggle for new decorative rendering, per-layer or global hard instance caps, chunk/batch limits and quality/distance thresholds. Document defaults, scope and live/restart semantics. Keep existing authored content behavior when new layers disabled.

Recommended category-appropriate quality policy:
- Ground vegetation: inexpensive full mesh close, simpler mesh or hide earlier at distance; no shadows by default.
- Shrubs: full then simplified; hide at far/strategic distance; optional close shadows only if justified and bounded.
- Small stones: inexpensive shared mesh close, simplified or hide at distance.
- Fallen logs: retain recognizable silhouette at near/mid if useful, simplify/hide farther; no requirement for overhead tactical representation.

Author only meaningful tiers; providers can explicitly hide at a supported tier instead of inventing expensive geometry. Reuse existing scenery debug force-tier and strategic visibility where applicable; use consistent hysteresis or existing switching policy. Avoid full buffer rebuild each frame, flicker at thresholds and ongoing hidden update work. Static decoration updates only on map/terrain/paint/blocker/quality changes or chunk LOD transition; no wind animation requirement in this milestone. If runtime blockers change, reuse existing event-driven suppression and rebuild affected chunks, not per-prop scans each frame. Free stale chunks and resources on reset/unload; disabled system must become dormant.

Set conservative explicit instance ceilings from source-level cost estimates and current budgets, tunable by owner. Do not allocate worst-case full-map instance arrays for all layers before clipping. Generation and rebuild should be bounded even at 1024 map size; no unbounded loops trying to fill coverage. Record actual counts and batch counts in suitable diagnostics without adding per-frame logging. Do not promise FPS improvements or specific playable counts without measurements.

## 4.9 Gameplay separation — mandatory

New decorative stamps and visuals must not enter ObstacleField, navigation cost fields, line-of-sight, targeting, projectile collision, forest crushing, unit separation or damage queries. Units can walk through decorations. Fallen logs do not block bridges, lanes or infantry; small decorative rocks do not behave like large RockCells. No automatic cover bonuses, harvestable resources, damage or burning. Existing tree destruction remains its own lifecycle; do not automatically convert every destroyed tree into a permanent decorative log. Runtime building footprints suppress conflicting visuals through existing blocker paths where applicable. Any gameplay-affecting scenery variant needs separate authorization.

## 4.10 Implementation sequence

**A — SCENERY-LAYERS1A: Foundation and existing ground vegetation.** Audit existing undergrowth; add shared layer metadata, persisted stamps/compatibility, catalogue-driven generation and common UI/preview/paint workflow. Reuse Grassland/Rocky/Marsh or compatible individual meshes. Establish caps, chunking and LOD/visibility with one representative layer. Preserve legacy undergrowth output.

**B — SCENERY-LAYERS1B: Shrubs and small stones.** Register supported decorative families with existing shapes or one minimal shrub example if needed; add larger-footprint clearance, category-appropriate LOD and layer controls. Verify no gameplay collision and independent layering.

**C — SCENERY-LAYERS1C: Fallen wood.** Add a minimal log reference only if existing geometry cannot be reused; implement elongated footprint, stable yaw, terrain slope/clearance checks, shared rendering, preview and editor integration. Keep static logs separate from live-tree destruction.

**D — Integration/documentation.** Review all supported layers, update the scenery authoring standard, climate/editor docs and relevant feature README with registration examples, exact settings/caps and known limitations. Leave unsupported habitat rules and bulk content to later milestones.

Each subpass should be independently reviewable; prefer one focused commit per authorized completed subpass/milestone in accordance with CodePreferences. Do not build B/C on unfinished A. Report implementation status individually; owner can stop after A or B.

## 4.11 Acceptance and owner checks

- Existing authored undergrowth and legacy maps load and look as before; all new generation layers off preserves old output.
- Supported compatible assets are automatically discoverable by climate and appropriate editors; incompatible procedural assets are excluded without restricting manual authoring.
- Each layer independently generates coherent, seed-repeatable coverage; zero coverage, no eligible assets and high-density/cap conditions are safe.
- Changing one layer does not change existing terrain/forest generation. Multiple layers coexist without overwriting stamps.
- Preview/apply, brush/rectangle/erase, undo/redo, resize, playtest and save/reopen preserve placement and appearance.
- No decoration on forbidden surfaces or obstructing solid footprints; elongated logs do not visibly span invalid terrain. Infantry and vehicles can traverse all new decorations without gameplay changes.
- Reused/shared meshes batch by chunk and compatible asset; near/far/strategic visibility works, caps are enforced, hidden/disabled layers do not perform unnecessary work, reset/unload clears resources.
- Owner checks sparse and high-density 192/1024 maps, near/medium/strategic views, placement around forest/rocks/water/buildings and battle readability/FPS. One basic C# build per authorized implementation step where practical; no extensive AI performance testing.

**Out of scope:** Habitat-specific weighting (riverbanks, forest-edge preferences, elevation bands), new climate presets, bulk asset authoring, seasonal simulations, new weather, gameplay collision/concealment, dynamic fallen tree/log conversion and new terrain shader/texture systems. These remain separate milestones.

---

# Future milestones — briefs only

Milestones 5–7 require separate owner authorization and detailed plans when implementation is requested. Keep scope incremental and verify dependencies against live source.

## 05 — SCENERY-HABITAT1: Environment-aware placement

**Status:** Completed (HABITAT1A/B/C and fallen wood integration 1D source implemented) — awaiting owner validation.

**Dependency:** SCENERY-REGIONS1 and applicable SCENERY-LAYERS1 placement providers; A–C may proceed for existing layers without LAYERS1C.

- HABITAT1A: overlapping generation-only habitat analysis, catalogue metadata and diagnostic preview (implemented; see [habitat guide](../../WORLD/HABITAT/README.md)). Normal preview bypasses analysis when habitat scatter is inactive.
- HABITAT1B: source implemented — opt-in habitat eligibility/weighted asset selection and placement ranking in existing decorative scatter, with zero/off retaining the original path. Existing coverage, clustering, clearance and caps remain in use.
- HABITAT1C: source implemented — adjustable woodland/water/rock proximity distances, reset to defaults, isolated habitat views, read-only Entity Editor suitability and updated authoring guidance.
- HABITAT1D: completed — fallen wood uses the shared habitat metadata and weighting in LAYERS1C (`08a57fae`); owner validation pending.

Introduce reusable habitat eligibility/weighting rules for riverbanks, water edges, elevation bands, slopes, woodland interiors, woodland edges, open plains, rocky ground and suitable ground layers. Climate remains a broad eligibility filter; habitat rules refine local distribution.

Sample terrain and existing placement masks during generation. Allow coherent, seeded patterns (e.g. shrubs at woodland edges, reeds by water, fallen logs within woodland). Respect painted gameplay obstacles, legal crossings and existing placement restrictions. Preserve manual overrides and deterministic preview/generation. Avoid per-frame environmental simulation or per-instance habitat queries.

## 06 — SCENERY-AUTHORING1: Complete scenery creation standard

**Dependency:** Previous applicable placement, regional and habitat milestones.

Consolidate and expand the scenery standard initially created in SCENERY-STANDARD1. Document live category-specific content workflows, climate eligibility, regional and habitat rules, mesh/material providers, canonical previews, appropriate LODs, instance budgets, batching, culling, strategic visibility, save compatibility and gameplay classification.

Ensure AGENTS.md mandates the standard before scenery creation and relevant changes; link nearest production examples for each implemented category. Require explicit assessment of unsupported capabilities and avoid bespoke systems for ordinary content. Documentation must describe actual implemented behavior, not planned APIs. Do not undertake a broad unrelated refactor.

## 07 — CONTENT-EXPANSION: Gradual environment library

**Dependency:** Applicable shared providers and authoring standard; individual assets may be added earlier when supported (including Birch immediately after milestones 1–2).

Grow content in small, reviewable passes, primarily with regular ChatGPT for geometry and authoring, while Codex handles separately authorized infrastructure gaps. Candidate content includes:

| Environment | Illustrative future content |
| --- | --- |
| Temperate | Oak, birch, willow, shrubs, ferns, moss and fallen logs |
| Boreal | Pine, spruce, sparse undergrowth and exposed rocks |
| Snowy | Snow-covered compatible trees, bare branches and winter vegetation |
| Arid | Acacia, cacti, dry shrubs and sandstone |
| Tropical | Palms, broadleaf trees and abundant undergrowth |
| Exotic | Alien flora, unusual mineral formations and fungi |

These are suggestions, not a required asset list or authorization to create them. Add new climate presets only with appropriate terrain and scenery support. For each asset, author canonical geometry/LOD and appropriate materials, register stable ID, category, placement, climate/habitat metadata and preview; reuse existing systems. Keep decorative assets outside gameplay simulation unless explicitly approved. Preserve the game's low-poly sci-fi visual identity, readable battlefields and performance-first architecture.

## Roadmap summary

| Order | Milestone | Scope |
| --- | --- | --- |
| 1 | SCENERY-STANDARD1 | Completed — shared definitions, tree appearance, LODs, migration and initial authoring standard |
| 2 | CLIMATE1 | Completed — climate catalogue and eligible single-species generation |
| Handoff | Birch | Completed — Birch (`7ca23514`); not part of Codex scope |
| 3 | SCENERY-REGIONS1 | Completed — coherent regional forest composition |
| 4 | SCENERY-LAYERS1 | Completed — additional decorative scenery layers |
| 5 | SCENERY-HABITAT1 | A/B/C and fallen wood D completed at source level — environment-aware local placement |
| 6 | SCENERY-AUTHORING1 | Brief — complete and maintain the scenery authoring standard |
| 7 | CONTENT-EXPANSION | Brief — gradual authoring of additional assets and supported climates |
