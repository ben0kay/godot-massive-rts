# Navigation and Natural Terrain — Ordered Implementation Roadmap

**Repository:** ben0kay/godot-massive-rts, main
**Engine:** Godot 4 .NET / C#
**Status:** NAV-TERRAIN1A–C and TERRAIN-SLOPE1A.1–A.2 source implemented, awaiting owner validation. All later terrain passes remain planned. This document defines execution order, not authorization to start all milestones at once.

## 1. Required sequence

**Separate performance roadmap:** [BATTLE-LOAD-ROADMAP.md](BATTLE-LOAD-ROADMAP.md) is independent, not a prerequisite for terrain milestones. NAV-TERRAIN1A–C are source implemented; do not repeat them. NAV-REGIONS1 is the conditional NAV-TERRAIN1D follow-up; WORLD-ACTIVITY1 is separately conditional. Owner validation of bounded routing remains a gate before introducing slope movement blockers.

| Order | Milestone | Scope | Dependency | Status |
| --- | --- | --- | --- | --- |
| 1 | NAV-TERRAIN1A | Audit and separate budgets; diagnostics | None | Source Implemented / Awaiting Owner Validation |
| 2 | NAV-TERRAIN1B | Bounded shared routing with accurate collision and refinement | 1A | Source Implemented / Awaiting Owner Validation |
| 3 | NAV-TERRAIN1C | Relax river/lake authoring restrictions safely | 1B + owner review | Source Implemented / Awaiting Owner Validation |
| 4a | TERRAIN-SLOPE1A.1 | On-demand natural slope math and triangle mask | 1C source | Source Implemented / Awaiting Owner Validation |
| 4b | TERRAIN-SLOPE1A.2 | Generator toggle and threshold; invoke analysis after height generation | A.1 | Source Implemented / Awaiting Owner Validation |
| 4c | TERRAIN-SLOPE1A.3 | Traversability preview and proposed blocked-area diagnostics | A.2 | Planned |
| 4d | TERRAIN-SLOPE1B | Actual movement blockers and navigation integration | A.3 + navigation acceptance | Planned |
| 4e | TERRAIN-SLOPE1C | Persistence, editor invalidation and placement validation | 1B | Planned |
| 5 | TERRAIN-RUGGED1 | Separate terrain ruggedness from elevation | SLOPE1 | Planned |
| 6 | TERRAIN-SLOPE2 | Slope-based terrain finishes and scenery suitability | RUGGED1 | Planned |
| Optional | NAV-TERRAIN1D | Hierarchical shared navigation | Only if evidence shows 1A–C cannot adequately handle terrain complexity | Conditional |
| Optional | TERRAIN-SLOPE3 | Unit-specific climbing capabilities | Accepted SLOPE1, RUGGED1, SLOPE2 | Conditional |

For navigation details, see [NAV-TERRAIN1.md](NAV-TERRAIN1.md), which contains the full navigation implementation plan, trade-offs, source baseline and acceptance checks for 1A–D. Do not replace that plan with this summary. If 1D is proven necessary to support complex slope blockers safely, obtain approval and complete it before SLOPE1; otherwise defer it. Unit-specific climbing is not a prerequisite.

## 2. Design and preparation

Read AGENTS.md and all mandatory root documentation before every implementation task. Read the relevant feature guides, including WORLD/TERRAIN/README.md, WORLD/OBSTACLES/README.md, GAMEPLAY/NAVIGATION/README.md, WORLD/WORLD_PAINT/README.md, WORLD/SCENERY/SCENERY_AUTHORING.md, VISUALS/RENDERING/LIGHTING_AUTHORING.md and UI/SciFi/README.md when applicable.

Review the live source:
- WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs
- WORLD/TERRAIN/SHARED/TerrainHeightField.cs
- WORLD/TERRAIN/AUTHORING/TerrainCliff.cs
- WORLD/HABITAT/HabitatAnalyzer.cs, HabitatMap and settings
- Existing Natural Earth terrain shaders/materials and terrain renderer
- WORLD/OBSTACLES, GAMEPLAY/NAVIGATION, WORLD/WORLD_PAINT, CommandSandbox, CommandBuildings
- UI/Editor/LevelEditor.Procedural.cs, elevation authoring, map settings, saving and deployment validation
- Shared tactical, Fortress Defense and benchmark navigation assembly.

Current baseline: Elevation 0–24 is relief amplitude, not maximum height. Below 9 the effective relief is elevation squared divided by 9. Above that it equals elevation. Terrain uses seeded broad hills and foothills, flatness masks, river/fortress protections and sampled heightfield. HabitatAnalyzer already calculates approximate slope angles for scenery, not authoritative traversal. Authored TerrainCliff compiles a separate plateau and blocked rim. Natural cliffs should retain the elevation surface instead of spawning that geometry. Keep visual terrain, authoritative movement blockers and route-only simplification separate.

## 3. TERRAIN-SLOPE1 — Automatic natural cliffs

**Precondition:** NAV-TERRAIN1A–C source implemented for analysis-only SLOPE1A; representative navigation accepted by owner before SLOPE1B movement integration. Verify the bounded route candidate system can accept slope blockers as an explicit source, with exact contact and safe refinement. Do not add arbitrary cliff rectangles to an unbounded legacy corner graph. If unavailable or inadequate, document blocker and request approval for necessary navigation follow-up.

### Focused implementation passes

- **A.1 (source implemented):** On-demand natural slope analysis from compiled heightfield triangles, with clipped native-cell Near/Far bits and point slope query. A.2 now invokes the analyzer only during enabled procedural generation. No live processing. Not world-paint occupancy. Shared bounded navigation setting now on by owner request, independently of slope analysis.
- **A.2 (source implemented):** Generator enable/angle controls invoke the shared analyzer after final natural height shaping only when enabled. Candidate retains native triangle mask and threshold; disabled mask is null. No blockers or saved data. True Random rolls angle, not the enable choice.
- **A.3:** Proposed traversability preview and counts/area diagnostics. Clearly label these as potential restrictions until B. All three A passes preserve slope gameplay.
- **B:** Convert candidate slopes to authoritative movement-only occupancy, resolve explicit authored plateau/trench/bridge rules and integrate exact movement and bounded routing. Validate safe fallback and limits; no incomplete gameplay activation.
- **C:** Finalize map-local persistence, editing/invalidation and placement checks. Any settings needed for safe B activation must be wired or gated in B; never leave a saved map with silently missing blockers. Each pass must be independently usable.

### Controls and persistence

Add a Natural Cliffs section to the Terrain tab. Proposed defaults: Automatic natural cliffs enabled for newly generated maps, Maximum traversable slope 40 degrees (range 15–75, step 5). Existing authored maps default disabled. Expose the same saved map-local settings in Map Settings for opt-in and editing. Include the threshold in True Random but leave the enable choice under author control. Persist the flag and angle using the existing level-owned terrain/settings resource. Use the enable flag as a master bypass, with an appropriate documented shared config override if needed by the navigation architecture. No per-frame processing when disabled.

### Mandatory terrain generation order

Natural cliff classification is a **post-height-generation pass**, not an input to the elevation noise or flatness algorithm.

1. Resolve map size, seed, layout, elevation strength and the future ruggedness controls.
2. Establish the accepted water/river geometry and protected fortress/bridge landing regions required by the height generator.
3. Complete the existing Flatness coverage selection and its smooth transition envelope, along with all other terrain height shaping. Preserve the existing flatness semantics: it reserves an approximate share of flat ground, not a height clamp or guaranteed slope angle. Higher flatness may leave narrower raised regions and sharper transitions; it does not necessarily increase every slope.
4. Finish sampling, quantization/near-zero handling and actual terrain surface compilation. Account for authored cliff/trench modifications and traversable bridge surfaces where applicable. Preserve their existing explicit blocker and crossing rules; do not double-classify authored obstacles or block legal deck/ramp access.
5. Analyze the **final** natural terrain triangle gradients against Maximum traversable slope. Include steep faces created by the flatness mask's transition, river/fortress protection envelopes and all other final height operations. Compile only the resulting impassable regions into movement-only blockers. Do not change terrain heights, replace geometry with painted cliffs, or add artificial rock cover as part of classification.
6. Use this final mask for placement eligibility and diagnostics, then finish scenery/habitat generation and validation as appropriate. The current generator places some scenery before elevation; SLOPE1 must ensure placement validation uses final blockers, and SLOPE2 can reorder dependent placement stages as needed without disturbing independent seeded streams. Build shared navigation only once final obstacle data is ready.

"At the end" means after **every height-changing operation**, not after navigation or all scenery has already been finalized. A preview must classify the same final terrain that Generate/Review/Test Clash uses. Recompute on changes to elevation, flatness coverage, map size, seed, layout, river settings, future ruggedness, or slope threshold; invalidate on any later editor height change. Never reuse a pre-flatness slope mask. When Automatic natural cliffs is disabled, bypass the classification.

The current Flatness coverage = 100% or Elevation = 0 path produces flat base terrain; it must produce no automatic natural-slope blockers on that unchanged flat surface. Separately authored cliffs/trenches and existing obstacles retain their own rules. Do not force the resulting blocked percentage to equal any requested flatness percentage.

### Authoritative classification

- Analyze actual final compiled terrain triangles: slope angle = atan(length of horizontal height gradient), converted to degrees. Use triangle plane gradients or normals in world space and account for actual sample spacing, interpolation, map edges and final terrain edits. Habitat's central-difference slope can inform visuals but must not miss steep local triangles for collision.
- Classify local triangles/cells, not whole render chunks. Conservatively rasterize steep triangle footprints into fine movement cells when using a cell representation. Avoid classifying a flat summit merely because a nearby face is steep. Block both uphill and downhill traversal across steep faces; retain gentle access paths and walkable hilltops.
- Reuse exact-field compilation and bounded route planning from NAV-TERRAIN1. Maintain explicit slope obstacle provenance, independently bounded compile safety, exact footprint clearance, validated route links and refinement. Never drop excess blocker cells or silently mark whole chunks impassable.
- Compute once per generation/load/elevation revision; invalidate on height, cliff, trench or map-boundary edits as applicable. Preserve Undo/Redo, save/reopen and editor-to-battle parity. Reuse shared invalidation/versioning. No separate per-unit slope queries or physics bodies.
- Keep existing painted cliffs, bridge clearances, water and forest restrictions. Evaluate actual bridge deck/approach traversal without allowing slope obstacles to falsely seal legal crossings or creating new bypasses. Ensure fortress protected areas and authored access rules remain intact.

### Movement and placement

- Route and clip ordinary movement, separation, charges, trample, knockback and landing as applicable through the shared movement field. Both factions use identical rules. Preserve attack stop ranges and existing unreachable-goal behavior; no enemy AI rewrite. Aircraft flight unchanged.
- Slope blockers are movement-only; do not introduce fictitious vertical rock cover into projectile or line-of-sight fields. Preserve actual terrain height-aware projectile/LOS queries and uphill/downhill damage rules. Document any existing limitations instead of silently altering combat.
- Validate new deployment, reinforcement entry/landing and building placement using the same footprint-aware traversal/placement rules. Report invalid pre-existing placements after elevation changes; do not silently delete or relocate authored entities. Distinguish walkable but isolated summits from inherently blocked ground.

### Preview and diagnostics

Add slope/traversability preview mode (green = gentle, yellow = steep but legal, red = blocked). Show threshold, blocked map area, steep cell count, exact rectangle count, route candidate count when available, and actual safety-limit warnings. Preview must correspond to the final compiled terrain; review/editor/Test Clash and normal play share the same source of truth. If a map cannot fit safe limits, show actionable validation rather than dropping obstacles.

### Acceptance

Test flat maps, ordinary hills, natural steep faces, gentle summit access, isolated summit, river/bridge crossing near elevation, cliffs/trenches and forest edges. Compare identical seed/map size/elevation at 0%, 25%, 65%, 90% and 100% Flatness coverage (including elevation 24). Verify steep transition faces are classified from actual final slopes, not pre-mask relief, and that legal flat ground remains clear. Change flatness after preview, regenerate, and verify review/save/reopen and Test Clash match the updated mask. Ground units detour around impassable slopes, stay off steep faces during crowd interactions, and can occupy legal summits. Existing maps with feature disabled retain behavior. No geometry replacement, additional rendering nodes or per-soldier slope work.

## 4. TERRAIN-RUGGED1 — Procedural shape variation

**Precondition:** TERRAIN-SLOPE1 accepted sufficiently to evaluate rugged terrain.

- Add Terrain ruggedness 0–100% (proposed default 30%) to Terrain tab and True Random. Zero must reproduce the existing elevation formula with identical seed and settings.
- Keep Elevation as vertical strength and Flatness coverage as independent flat-area reservation. Ruggedness changes the shape toward sharper coherent ridges and irregular mountain faces. Consider ridged noise, domain warping or controlled additional coherent layers; choose the simplest appropriate approach. Avoid random spikes, unnecessary extra mesh resolution and unintended substantial height inflation.
- Preserve deterministic seed, existing layouts, elevation response, river landing flattening, fortress protection, flatness masks and final sample spacing. Apply slope classification only after final geometry. Reuse terrain chunks and rendering.
- Acceptance: same seed and elevation, compare 0/25/50/75/100% ruggedness; mountains become sharper without losing protected crossings or producing excessive noise. All flat/elevation-zero behavior stays flat. No continuous processing.

## 5. TERRAIN-SLOPE2 — Natural material and scenery transitions

**Precondition:** TERRAIN-RUGGED1 accepted for visual testing.

- Extend existing Natural Earth material with a slope-dependent transition from natural earth/grass through exposed gravel to rock. Use actual world-space surface normals or equivalent precomputed slope. Configurable visual thresholds, strength and exposed rock color; visual thresholds independent from movement threshold. No individual rock meshes required.
- Preserve centralized BattlefieldLighting, baked ground exposure, shared material policy, day/night appearance, fog/mist layering, weather and winter/snow variants. Do not force a material rewrite or independent lighting model. Review existing normal data and shader cost; reuse terrain details and textures.
- Reuse habitat/scenery catalog for optional asset/species slope suitability. Illustrative examples: pine gentle to moderate, oak flatter ground, grass/shrubs gentle terrain, small stones suitable for exposed slopes. Missing settings retain existing behavior on eligible ground.
- Exclude ordinary procedural forest and vegetation from impassable faces by default, preserving accessible summits. Where practical resolve final slope masks before rock/forest/decorative placement. Maintain authoritative regular/dense forest coverage, species-aware visual spacing, saved tree poses, batching/LOD, forest crushing, LOS and habitat diagnostics. Do not infer forest gameplay from visible trees. Preserve manual author control with relevant validation/warnings.
- Use shared visual config with discoverable master switch for optional slope material blend. No additional per-frame placement or geometry scanning. Disabled material mode retains original appearance; disabled movement classification remains a separate decision.
- Acceptance: natural rock faces blend into earth without artificial walls or extra meshes; compare day/night, snow and fog. Check save/reload and scenery exclusions, and ensure gameplay restrictions are unchanged by material-only toggles.

## 6. TERRAIN-SLOPE3 — Optional unit-specific slope capability

Only after owner approves the earlier milestones. Introduce optional data-driven slope limits on shared ground-unit definitions or movement profiles, with a master toggle. The map-wide angle is a hard ceiling: effective angle = min(map limit, unit limit); unspecified units inherit the map limit. Example tuning only: light infantry 45 degrees, heavy infantry 40, cavalry/light vehicles 35, standard tanks 30, super-heavy vehicles 25. These are not authorized balance changes. Reuse cached shared capability/clearance classes and distinguish incompatible route keys. No per-soldier graph or classification; preserve other blockers, existing authored cliffs, bridge and forest restrictions. Disabled mode restores uniform SLOPE1 traversal.

## 7. Validation, execution and scope

Follow CodePreferences.md: source/diff review, one practical build if available, bounded directly relevant check only if useful; owner handles extensive gameplay, visual and performance acceptance. For each approved milestone, update relevant feature documentation, append one concise devlog entry, push a focused commit to main and record status (Source Implemented / Awaiting Owner Validation / Accepted). Do not advance dependent phases solely because a commit exists; obtain owner review at stated gates.

Suggested owner scenarios: 256/512/1024 maps; flat terrain, high elevation, rugged hills, accessible/isolated summits, complex rivers and lakes, narrow/wide bridges, dense forest at cliffs, mixed infantry/armor and large formations. Compare identical seeds, settings and roster; record actual graph build, route queue, memory and frame-time diagnostics where measured. No promised FPS or arbitrary expanded rectangle caps. No new gameplay scope, unit balancing or navigation agent per soldier.

**Terrain entry point:** Read this roadmap and NAV-TERRAIN1.md. Continue at SLOPE1A.3 when authorized. Complete slope analysis/preview before movement integration, then RUGGED1 and SLOPE2 in order as authorized. Keep battle-load and optional phases separate.
