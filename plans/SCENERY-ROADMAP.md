# SCENERY ROADMAP — Modular scenery, climates and procedural habitats

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** SCENERY-STANDARD1 and CLIMATE1 source implemented; awaiting owner validation. Future milestones require authorization.

## 1. Objective and handoff

Build on the existing scenery catalogue, forest renderer, world paint, chunked MultiMesh batches and adaptive LODs. Make new trees, shrubs, rocks, ground vegetation, fallen logs, ruins, fungi and exotic vegetation primarily content-authoring tasks rather than core programming tasks.

Climate determines eligibility; scenery definitions determine appearance and supported placement; future regional/habitat generation determines distribution; shared rendering handles efficient presentation.

**Codex: implement SCENERY-STANDARD1 and CLIMATE1 sequentially when authorized. Do not implement the birch tree. The owner will have regular ChatGPT add Birch after the first two milestones, as a practical demonstration of the new authoring contract.** Birch must be able to use distinctive white bark, slender proportions, its own foliage palette and appropriate LODs, with catalogue-driven editor discovery and climate eligibility. Do not add birch-specific infrastructure or placeholder assets in advance. If its later authoring exposes a missing shared capability, report it and address the narrowly scoped gap with owner approval.

Milestones 3–7 below are briefs for future work, not authorization to implement them. Preserve existing content, gameplay and saves throughout.

## 2. Mandatory reading and workflow

Read `AGENTS.md` and all mandatory referenced documents in full: root `README.md`, `CodePreferences.md` and `endgoal.md`.

Inspect live source and feature documentation, especially:

- `WORLD/SCENERY/README.md`, `WORLD/SCENERY/SceneryCatalog.cs`, `WORLD/SCENERY/OakTreeMesh.cs`.
- `WORLD/WORLD_PAINT/ForestCover.cs`, `ForestTree.gdshader`, `ForestBatchSettings.cs`, `SceneryLodSettings.cs`, `ForestCrushing.cs`, `ForestFloor.cs` (all under WORLD/WORLD_PAINT).
- `WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs`.
- `UI/Editor/LevelEditor.Procedural.cs`, `UI/Editor/RuntimeEntityEditor.Scenery.cs`.
- World paint data, appearance resolution, serialization, editor brushes, dense species selection, rock and undergrowth providers.
- `plans/SCENERY-BATCH1.md`, `plans/SCENERY-BATCH2.md`, `plans/SCENERY-LOD1.md`.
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

After both milestones are completed and reviewed, the owner intends to have **regular ChatGPT** author Birch as the first new content example. Use the new scenery standard: a stable ID, distinctive trunk and foliage geometry/materials, species dimensions, four appropriate tree LODs, own seasonal palette, compatible climate tags, canonical previews and existing shared runtime infrastructure.

No new bespoke renderer, generation branches or gameplay effects. Verify that the existing authoring/editor/eligibility mechanisms discover the registration. Do not include Birch in either Codex foundation milestone.

---

# Future milestones — briefs only

These require separate owner authorization and detailed plans when implementation is requested. Keep scope incremental and verify dependencies against live source.

## 03 — SCENERY-REGIONS1: Regional woodland composition

**Dependency:** CLIMATE1; ideally validate extensibility with the separately authored Birch first.

Generate distinct woodland regions within one large map using the selected climate's eligible living species. Prefer a dominant species per coherent region or connected grove rather than random mixtures across every cell. For example, separate pine and oak forests and a future birch grove can coexist on a large temperate map.

Proposed UI: distribution (single species, regional woodlands, optionally mixed woodland), species diversity, region size and species blending. Climate controls what is eligible; region logic controls where it appears. Preserve existing total forest coverage, forest pattern, regular/dense pockets and dead/snow/seasonal settings. Single-species climate default remains a compatibility mode.

Use deterministic seeded regional fields or connected grove assignments; optionally blend near boundaries. Reuse default family plus sparse overrides if practical, and keep preview and final output aligned. Avoid runtime per-tree climate/distribution work, unnecessary batches and unbounded storage overhead on large maps. No new assets or habitat layers. Expand authoring documentation with procedural composition metadata and acceptance checks.

## 04 — SCENERY-LAYERS1: Additional procedural scenery layers

**Dependency:** Shared scenery/climate foundation and regional generation where relevant.

Add compatible placement/rendering infrastructure for bushes, shrubs, grasses, ground vegetation, ferns, flowers, fungi, fallen logs and small decorative stones as incremental subpasses. Reuse existing undergrowth and rock providers where suitable instead of duplicating them.

Separate decorative placement from gameplay-affecting forest/rock cells. Provide climate-filtered category availability, independently adjustable density, clustering, deterministic generation, preview and editor paint/save support where applicable. Author only a minimal representative asset for a new placement family if authorized; leave bulk content authoring to later passes.

Use existing or appropriately shared chunked batches, bounded instance budgets, culling and LODs; aggressively simplify/hide small decorations at distance or strategic view. No automatic collision/navigation/LOS for decorative scenery. Any gameplay-affecting variant is a separate explicit design decision.

## 05 — SCENERY-HABITAT1: Environment-aware placement

**Dependency:** SCENERY-REGIONS1 and applicable SCENERY-LAYERS1 placement providers.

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
| 1 | SCENERY-STANDARD1 | Detailed — shared definitions, tree appearance, LODs, migration and initial authoring standard |
| 2 | CLIMATE1 | Detailed — climate catalogue and eligible single-species generation |
| Handoff | Birch | Regular ChatGPT, after 1–2; not part of Codex scope |
| 3 | SCENERY-REGIONS1 | Brief — coherent regional forest composition |
| 4 | SCENERY-LAYERS1 | Brief — additional decorative scenery layers |
| 5 | SCENERY-HABITAT1 | Brief — environment-aware local placement |
| 6 | SCENERY-AUTHORING1 | Brief — complete and maintain the scenery authoring standard |
| 7 | CONTENT-EXPANSION | Brief — gradual authoring of additional assets and supported climates |
