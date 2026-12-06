# Navigation and Natural Terrain — Ordered Implementation Roadmap

**Repository:** ben0kay/godot-massive-rts, main
**Engine:** Godot 4 .NET / C#
**Status:** NAV-TERRAIN1A–C, TERRAIN-SLOPE1A.1–A.3/B.1–B.2/C, TERRAIN-RUGGED1 and TERRAIN-SLOPE2A completed at source level; awaiting owner validation. SLOPE2B remains planned, SLOPE3 optional. Global natural slope movement remains default-off pending owner validation.

## 1. Required sequence

**Separate performance roadmap:** [BATTLE-LOAD-ROADMAP.md](../Battle/BATTLE-LOAD-ROADMAP.md) owns startup/retry work and is independent, not a prerequisite for terrain milestones. [NAV-RESPONSIVENESS1 section 8](NAV-RESPONSIVENESS1.md#8-unified-navigation-follow-up--reachable-combat-targets-and-gameplay-preserving-performance) consolidates live navigation performance and terrain-aware alternate targeting, including the NAV-CACHE1 live subpasses. Do not implement duplicate caches or regional planners. NAV-TERRAIN1A–C are source implemented; do not repeat them. NAV-REGIONS1 is the conditional NAV-TERRAIN1D follow-up; WORLD-ACTIVITY1 is separately conditional. Owner validation of bounded routing remains a gate before introducing slope movement blockers.

| Order | Milestone | Scope | Dependency | Status |
| --- | --- | --- | --- | --- |
| 1 | NAV-TERRAIN1A | Audit and separate budgets; diagnostics | None | Source Implemented / Awaiting Owner Validation |
| 2 | NAV-TERRAIN1B | Bounded shared routing with accurate collision and refinement | 1A | Source Implemented / Awaiting Owner Validation |
| 3 | NAV-TERRAIN1C | Relax river/lake authoring restrictions safely | 1B + owner review | Source Implemented / Awaiting Owner Validation |
| 4a | TERRAIN-SLOPE1A.1 | On-demand natural slope math and triangle mask | 1C source | Source Implemented / Awaiting Owner Validation |
| 4b | TERRAIN-SLOPE1A.2 | Generator toggle and threshold; invoke analysis after height generation | A.1 | Source Implemented / Awaiting Owner Validation |
| 4c | TERRAIN-SLOPE1A.3 | Traversability preview and proposed blocked-area diagnostics | A.2 | Source Implemented / Awaiting Owner Validation |
| 4d | TERRAIN-SLOPE1B.1 | Compile natural slope masks into bounded movement-only occupancy | A.3 | Source Implemented / Awaiting Owner Validation |
| 4e | TERRAIN-SLOPE1B.2 | Shared navigation/field integration with safe activation gate | B.1 + navigation acceptance | Source Implemented / Awaiting Owner Validation |
| 4f | TERRAIN-SLOPE1C | Map persistence, editor invalidation, placement checks and complete activation | B.2 | Source Implemented / Awaiting Owner Validation |
| 5 | TERRAIN-RUGGED1 | Separate terrain ruggedness from elevation | SLOPE1 | Source Implemented / Awaiting Owner Validation |
| 6a | TERRAIN-SLOPE2A | Slope-based material finishes | RUGGED1 | Source Implemented / Awaiting Owner Validation |
| 6b | TERRAIN-SLOPE2B | Slope-aware scenery and forest distribution | SLOPE2A | Planned |
| Optional | NAV-TERRAIN1D | Hierarchical shared navigation | Only if evidence shows 1A–C cannot adequately handle terrain complexity | Conditional |
| Optional | TERRAIN-SLOPE3 | Further slope tuning and analysis tools | Accepted SLOPE1, RUGGED1, SLOPE2 | Conditional |

For navigation details, see [NAV-TERRAIN1.md](NAV-TERRAIN1.md), which contains the full navigation implementation plan, trade-offs, source baseline and acceptance checks for 1A–D. Do not replace that plan with this summary. If 1D is proven necessary to support complex slope blockers safely, obtain approval and complete it before SLOPE1; otherwise defer it. Per-unit slope limits are part of SLOPE1.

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

**Historical Codex handoff baseline (2026-12-01, superseded by the status table above):** A.1 and A.2 are already source implemented (commits 490a3d3 and 5d58247). Do not redo them. Verified on main at 8ba3434: `TerrainHeightField.BuildNaturalSlopeMask(Rect2, float)` returns sparse native 2.1-unit cells with Near/Far triangle bits; `SlopeDegreesAt(Vector3)` supplies the grounding-triangle angle. `ProceduralBattlefield.Settings` appends AnalyzeNaturalCliffs and MaximumSlopeDegrees (direct callers default false/40; check newer trailing settings before editing). Generate builds Candidate.NaturalSlopeMask after final natural elevation and retains MaximumSlopeDegrees; null = disabled, empty = analyzed with no steep triangles. UI already has Natural cliffs toggle (on), 15–75° slider (40°, 5° steps), invalidation and True Random angle wiring. Preserve later rock pocket, scattered-tree, composition and other generator improvements. A.3 subsequently added the traversability preview and B.1 added the dormant occupancy compiler.

NAV-TERRAIN1A–C are source implemented. Default bounded routing is enabled in DefaultSimulationSettings.tres; exact rock/water authoring cap is 192 (configurable 128–256) and 16,384 cells. Larger-than-legacy terrain already forces bounded routing. Do not expand these paint caps simply to accommodate natural slopes. The router's 256 total candidate limit is not an occupancy limit. Inspect live code and preserve existing work.

- **A.1 (source implemented):** On-demand natural slope analysis from compiled heightfield triangles, with clipped native-cell Near/Far bits and point slope query. A.2 now invokes the analyzer only during enabled procedural generation. No live processing. Not world-paint occupancy. Shared bounded navigation setting now on by owner request, independently of slope analysis.
- **A.2 (source implemented):** Generator enable/angle controls invoke the shared analyzer after final natural height shaping only when enabled. Candidate retains native triangle mask and threshold; disabled mask is null. No blockers or saved data. True Random rolls angle, not the enable choice.
- **A.3:** Proposed traversability preview and counts/area diagnostics. Clearly label these as potential restrictions until safe gameplay activation. All three A passes preserve slope gameplay.
- **B.1:** Standalone natural slope occupancy compiler and diagnostics, with authored override handling. No live restrictions.
- **B.2:** Integrate the compiled blockers into the existing exact movement field and bounded router. Keep gameplay dormant until the complete persistence/placement contract is ready in C. If C-critical wiring is needed earlier, implement it in B.2 rather than exposing a partially functional switch.
- **C:** Finalize map-local persistence, editing/invalidation, placement checks and safe activation. Every phase must be independently compilable and leave existing maps playable.

### A.3 — Traversability preview

**Status:** Completed (source implemented) — awaiting owner validation. (`d3de78c3`)

- Extend the existing preview view selector in LevelEditor.Procedural.cs with a distinct Natural cliff / Traversability mode. The existing HabitatPreview.Slope is approximate habitat analysis; retain it and its legend/IDs. Do not substitute habitat central differences for A.1 triangle flags.
- Render from the same finalized natural heightfield and Candidate.NaturalSlopeMask used by A.2. Map each pixel's world coordinate to the 2.1-unit native cell and correct Near/Far triangle (diagonal local X + Z = Spacing). Handle negative coordinates, playable bounds and partial edge cells. Use a conservative pixel-footprint representation if needed for small steep features; label approximation. Do not confuse native grid with the 2-unit paint grid.
- Green = gentle natural terrain, yellow = steeper terrain still within the selected angle, red = proposed impassable slope. Choose a simple documented yellow transition relative to maximum slope. Preserve water, rock and explicitly authored cliff distinctions in legend/preview so green does not imply every existing obstacle is traversable. This is natural slope potential, not connectivity or proof of legal unit placement; authored overrides and footprint constraints are not final until B/C.
- Show threshold, count of native cells containing any steep triangle, and estimated horizontal map area above threshold. Count each Near/Far triangle separately for area; clip partial map-edge triangles (or label a bounded approximation), not count full cells or preview pixels as exact area. When analysis disabled, show disabled/no data and never display stale red. Empty analyzed mask means zero proposed steep area. Do not report candidate count as exact obstacle rectangles or route graph metrics before B.
- Preserve normal preview, habitat and existing zoom/pan, seed determinism, Generate/Back/Finalize, True Random and the current Preview invalidation behavior. Preview view selection must not alter generated heights, paint, scenery or RNG decisions. No runtime changes, save schema, geometry or new per-frame work.
- Acceptance: identical seed at elevation 24 with flatness 0/65/90/100; compare 15/40/75° thresholds. Lower angle cannot reduce the raw steep mask for identical heights. Flat base has zero natural steep area. Toggle off/on, change seed/settings, Preview, zoom/pan and return from review; no stale mask or gameplay changes. One source/build check per policy.

### B.1 — Natural slope occupancy compiler (dormant)

**Status:** Completed (source implemented) — awaiting owner validation. (`c9f84cd3`)

- Add a reusable WORLD/TERRAIN-owned compiler, consuming the finalized sampled surface and explicit classification angle; retain the A.1 analyzer rather than implementing a second slope formula. Inspect actual CommandTerrain and its compiled trench, cliff plateau and bridge/deck/approach semantics, including sparse chunks and map bounds.
- Convert only steep triangle footprints into a conservative fine occupancy representation compatible with the existing exact field. For rectangle-backed collision, rasterize positive-area overlaps on the chosen movement lattice, merge deterministically and retain every blocked cell. Document resolution and conservative expansion; ensure gentle ramps, legal plateau tops and bridge approaches are not swallowed by broad boxes. Native 2.1-unit cells must not be silently reinterpreted as 2-unit paint cells. Keep authored overrides explicit; preserve existing cliff rims/trench walls/bridge rules and do not create a route through water/rock by subtracting a slope blocker.
- Introduce explicit movement-only slope provenance and independent bounded occupancy safety. Never consume or arbitrarily enlarge the rock/water authoring budget, truncate cells, or reduce collision fidelity merely to fit 256 route candidates. If exact compile limits are exceeded, return an explicit invalid result with counts and an actionable error. Do not enable partially compiled masks. Prefer existing spatial/merge infrastructure, not a new physics/nav-agent stack.
- Add compiler-level diagnostics (native triangle/cell counts, rasterized cells, exact rectangles, limit/overflow and optional compile time). Reuse shared slope math and final bounds. Leave gameplay dormant and keep save formats unchanged in this pass.
- Acceptance: flat terrain, steep strips, diagonal faces, accessible summit, narrow legal ramp, map-edge faces and explicitly authored terrain. Check all steep regions are represented and no new artificial projectile cover. Source review and one practical build; owner visual/route acceptance at later phase.

### B.2 — Shared movement and navigation integration

**Status:** Completed (source implemented) — awaiting owner validation. (`faa33c37`); activation remains gated.

- Unit definitions own **Maximum slope degrees**. Defaults are unrestricted (90°) for compatibility; gameplay tuning belongs in individual ground-unit resources. Aircraft ignore the field. A map never caps the unit angle. Compile and share exact masks by distinct enabled angle, independently of size tier. Keep the 1B candidate/refinement bounds and reject overflow for the active set instead of dropping profiles. Check movement and separation against the moving unit's profile.

- Before enabling gameplay, owner review of A.3 preview and representative NAV-TERRAIN1B/C routing is required. Source integration may be prepared dormant, but do not claim owner acceptance or activate unfinished behavior. If required tests reveal routing limitations, report them and request approval for a narrowly scoped fix rather than starting the separate battle-load roadmap.
- Integrate B.1 into the shared exact movement-field assembly and navigation lifecycle in tactical encounters, editor Test Clash, Fortress Defense and relevant benchmark paths. Route links, direct steering, route refinement, crowd separation, charges/trample/knockback and ground landing must all respect the same exact blockers and footprints; no new per-unit slope math. Preserve combat stop ranges, aircraft, forest crushing, bridges, structures/wrecks and faction parity.
- Extend bounded candidate treatment to explicit slope provenance as needed. Preserve total route-candidate and refinement budgets, valid bridge approaches, exact edge checks, shared cache keys and retryable/inconclusive outcomes. Force safe bounded routing for active slope maps even if the global bounded-route toggle is off, or refuse unsupported activation with a clear reason. No unbounded legacy graph fallback, silent omission or arbitrary corner truncation.
- Keep slope obstacles out of cover/projectile/LOS fields; use actual terrain heights for sight/damage. Ensure field revision refresh replaces stale route data and no repeated full-map scans occur during battle.
- Keep an explicit master gate in the owning shared config, disabled while activation is incomplete. Do not advertise/enforce slopes on ordinary generated or saved maps before settings, load/rebuild and placement semantics are reliable. A limited benchmark or diagnostic opt-in is acceptable only if it uses the same compiled field and cannot affect normal saves. If implementing the minimum safe persistence or placement checks here is more coherent, do so and document what C still owns.
- Acceptance: existing feature-off maps behave as before, active test fields safely block steep faces and permit verified accessible paths, including separation and narrow bridges. Overflow is reported, no stale routes or unbounded matrix allocations. Record actual diagnostics only; no performance promises.

### C — Persistence, editing, placement and safe activation

**Status:** Completed (source implemented) — awaiting owner validation. (`7e005b4e`); global movement remains default-off.

- Persist the map-local slope movement opt-in through the existing level-owned terrain/settings path. Old and newly blank authored maps default disabled, generated maps follow the author-selected opt-in. Recompute derived blockers from final compiled terrain, not serialized transient masks. Map Settings exposes opt-in/editing, uses the existing undo/redo and save lifecycle. Carry settings across generated review/Back/Finalize and save/reopen.
- Use one authoritative revision of terrain/override data for derived occupancy, preview/validation and battle field. Invalidate on elevation brushes, tiered elevation, map resize, authored cliffs/trenches, bridge changes and other actual height/override edits. Avoid rebuilding per stroke sample or per frame; reuse existing commit/rebuild lifecycle. Validate before battle entry or saving invalid active terrain; do not silently remove blockers on overflow.
- Integrate footprint-aware deployment, reinforcement/spawn/landing and construction checks across applicable modes. Warn for existing authored entities rendered invalid by terrain edits; never silently relocate/delete them. Preserve existing explicit exclusions and distinguish a walkable but isolated summit from blocked terrain.
- Make the global master switch discoverable in the existing shared config; document path, default and restart requirements. After owner validates the safe integration, normal activation uses the saved map-local settings (generator defaults on, legacy maps off) and the global gate. If owner acceptance remains pending, leave the gate off and clearly mark activation pending. No automatic migration of old maps or unrelated default changes. Label preview accurately when movement is off.
- Acceptance: generate/preview/review/finalize, save/reopen and Test Clash agree for the same final surface. Undo/redo and changes to flatness, elevation or unit slope settings do not leave stale blockers. Both sides can detour around faces, traverse legal ramps and occupy accessible hilltops. Legacy disabled maps retain behavior. Check authored invalid placements, overflow and feature toggles. No per-soldier or idle scans.

### Controls and persistence

The existing generator angle is a diagnostic threshold only. It never modifies heights or overrides unit parameters. It is labeled **Preview angle**. During C, add a unit-based view using the selected ground definition's angle. Keep custom preview settings session-local. Persist only the map slope-movement opt-in. Existing authored maps default off; generated maps use the author-selected opt-in once the global gate and safe activation requirements are satisfied. True Random may roll the diagnostic threshold without changing movement rules or heights.

### Mandatory terrain generation order

Natural cliff classification is a **post-height-generation pass**, not an input to the elevation noise or flatness algorithm.

1. Resolve map size, seed, layout, elevation strength and the future ruggedness controls.
2. Establish the accepted water/river geometry and protected fortress/bridge landing regions required by the height generator.
3. Complete the existing Flatness coverage selection and its smooth transition envelope, along with all other terrain height shaping. Preserve the existing flatness semantics: it reserves an approximate share of flat ground, not a height clamp or guaranteed slope angle. Higher flatness may leave narrower raised regions and sharper transitions; it does not necessarily increase every slope.
4. Finish sampling, quantization/near-zero handling and actual terrain surface compilation. Account for authored cliff/trench modifications and traversable bridge surfaces where applicable. Preserve their existing explicit blocker and crossing rules; do not double-classify authored obstacles or block legal deck/ramp access.
5. Analyze the **final** natural terrain triangle gradients against the selected preview angle and against each distinct configured ground-unit angle for movement. Include steep faces created by the flatness mask's transition, river/fortress protection envelopes and all other final height operations. Compile only the resulting impassable regions into movement-only blockers. Do not change terrain heights, replace geometry with painted cliffs, or add artificial rock cover as part of classification.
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

A.3 adds the analysis-only slope/traversability preview (green = gentle, yellow = steep but within limit, red = proposed blocked). B/C add actual compiled occupancy, route candidate counts when available and safety-limit warnings. Keep potential area distinct from final movement occupancy and avoid implying overall reachability. Preview must correspond to the final compiled terrain; review/editor/Test Clash and normal play share the same source of truth. If a map cannot fit safe limits, show actionable validation rather than dropping obstacles.

### Acceptance

Test flat maps, ordinary hills, natural steep faces, gentle summit access, isolated summit, river/bridge crossing near elevation, cliffs/trenches and forest edges. Compare identical seed/map size/elevation at 0%, 25%, 65%, 90% and 100% Flatness coverage (including elevation 24). Verify steep transition faces are classified from actual final slopes, not pre-mask relief, and that legal flat ground remains clear. Change flatness after preview, regenerate, and verify review/save/reopen and Test Clash match the updated mask. Ground units detour around impassable slopes, stay off steep faces during crowd interactions, and can occupy legal summits. Existing maps with feature disabled retain behavior. No geometry replacement, additional rendering nodes or per-soldier slope work.

## 4. TERRAIN-RUGGED1 — Procedural shape variation

**Status:** Completed (source implemented) — awaiting owner validation. (`3782ee3d`)

**Precondition:** TERRAIN-SLOPE1 accepted sufficiently to evaluate rugged terrain.

- Add Terrain ruggedness 0–100% (proposed default 30%) to Terrain tab and True Random. Zero must reproduce the existing elevation formula with identical seed and settings.
- Keep Elevation as vertical strength and Flatness coverage as independent flat-area reservation. Ruggedness changes the shape toward sharper coherent ridges and irregular mountain faces. Consider ridged noise, domain warping or controlled additional coherent layers; choose the simplest appropriate approach. Avoid random spikes, unnecessary extra mesh resolution and unintended substantial height inflation.
- Preserve deterministic seed, existing layouts, elevation response, river landing flattening, fortress protection, flatness masks and final sample spacing. Apply slope classification only after final geometry. Reuse terrain chunks and rendering.
- Acceptance: same seed and elevation, compare 0/25/50/75/100% ruggedness; mountains become sharper without losing protected crossings or producing excessive noise. All flat/elevation-zero behavior stays flat. No continuous processing.

### TERRAIN-ROLLING2 — Procedural spread and smoothness

**Status:** Source implemented, awaiting owner validation.

Adds zero-default spread and smoothness sliders to Map & terrain. The
generator widens the seeded elevation and flatness fields and rounds broad
contours before sampling. Existing protected flat areas and final slope
classification keep their current contracts. See the
[terrain guide](../../WORLD/TERRAIN/README.md#terrain-rolling2--elevation-spread-and-smoothness)
for mappings and owner checks.

## 5. TERRAIN-SLOPE2 — Natural material and scenery transitions

**Precondition:** TERRAIN-RUGGED1 accepted for visual testing. Complete SLOPE2A and SLOPE2B separately; the material-only phase must not affect scenery or movement.

### SLOPE2A — Material finish

**Status:** Completed (source implemented) — awaiting owner validation. (`95b6fa66`)

- Extend existing Natural Earth material with a slope-dependent transition from natural earth/grass through exposed gravel to rock. Use actual world-space surface normals or equivalent precomputed slope. Configurable visual thresholds, strength and exposed rock color; visual thresholds independent from movement threshold. No individual rock meshes required.
- Preserve centralized BattlefieldLighting, baked ground exposure, shared material policy, day/night appearance, fog/mist layering, weather and winter/snow variants. Do not force a material rewrite or independent lighting model. Review existing normal data and shader cost; reuse terrain details and textures.
- Keep the recent terrain catalog, terrain composition and plain-natural-ground defaults; do not re-enable inherited mottling, redesign forest floors or introduce new texture/lighting frameworks. Use shared visual config with a discoverable material blend master switch, independent of movement. No extra rock meshes or continuous CPU work. Disabled restores existing appearance.
- Acceptance: compare natural earth, grass layers, day/night, fog and snow on the same slope; visually convincing exposed rock without extra geometry or changed movement.

### SLOPE2B — Scenery suitability

- Reuse habitat/scenery catalog for optional asset/species slope suitability. Illustrative examples: pine gentle to moderate, oak flatter ground, grass/shrubs gentle terrain, small stones suitable for exposed slopes. Missing settings retain existing behavior on eligible ground.
- Exclude ordinary procedural forest and vegetation from impassable faces by default, preserving accessible summits. Where practical resolve final slope masks before rock/forest/decorative placement. Maintain authoritative regular/dense forest coverage, species-aware visual spacing, saved tree poses, batching/LOD, forest crushing, LOS and habitat diagnostics. Do not infer forest gameplay from visible trees. Preserve manual author control with relevant validation/warnings.
- Use shared visual config with discoverable master switch for optional slope material blend. No additional per-frame placement or geometry scanning. Disabled material mode retains original appearance; disabled movement classification remains a separate decision.
- Acceptance: natural rock faces blend into earth without artificial walls or extra meshes; compare day/night, snow and fog. Check save/reload and scenery exclusions, and ensure gameplay restrictions are unchanged by material-only toggles.

## 6. TERRAIN-SLOPE3 — Optional follow-up tuning

Scope any later capability tools and balance changes separately. The authoritative per-unit parameters and shared profile fields belong to SLOPE1B.2/C. No map-wide slope ceiling is applied.

## 7. Validation, execution and scope

Follow CodePreferences.md: source/diff review, one practical build if available, bounded directly relevant check only if useful; owner handles extensive gameplay, visual and performance acceptance. For each approved milestone, update relevant feature documentation, append one concise devlog entry, push a focused commit to main and record status (Source Implemented / Awaiting Owner Validation / Accepted). Do not advance dependent phases solely because a commit exists; obtain owner review at stated gates.

Suggested owner scenarios: 256/512/1024 maps; flat terrain, high elevation, rugged hills, accessible/isolated summits, complex rivers and lakes, narrow/wide bridges, dense forest at cliffs, mixed infantry/armor and large formations. Compare identical seeds, settings and roster; record actual graph build, route queue, memory and frame-time diagnostics where measured. No promised FPS or arbitrary expanded rectangle caps. No new gameplay scope, unit balancing or navigation agent per soldier.

**Codex handoff:** Read this roadmap and NAV-TERRAIN1.md. SLOPE2B is the next planned phase after owner validation of SLOPE2A. If authorized to complete the entire sequence, work one focused phase at a time, inspect the live source, perform only minimal validation, update relevant docs/status, append one concise devlog entry and commit/push to main per completed implementation. Do not redo A.1/A.2 or NAV-TERRAIN1A–C. Respect owner-review gates; if acceptance is not available, stop before activation or any dependent phase requiring acceptance and provide the next resume milestone. Keep each intermediate commit playable and feature-off paths compatible. Do not implement SLOPE3, NAV-TERRAIN1D/NAV-REGIONS1, WORLD-ACTIVITY1 or the separate BATTLE-LOAD roadmap without distinct authorization.
