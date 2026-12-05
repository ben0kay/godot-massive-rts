# NAV-TERRAIN1 — Detailed Terrain, Bounded Shared Navigation

> **2026-12-04 sequencing override:** [current unified connectivity-first sequence](../../claude-optimize.md#ordered-implementation-and-ownership) supersedes any older NAV-CACHE1 / NAV-QT / NAV-REGIONS1 / NAV-TERRAIN1D preflight and regional-search proposals. QT1 removal is next; revised NAV-REGIONS1 is rasterized optimistic connectivity and sound route-admission/attack-zone filtering, not a new router. NAV-PERF2A/B validity work only as needed, grid A* conditional. Implement nothing else without approval; retain completed features and historical evidence.


**Status:** Core NAV-TERRAIN1A–C completed (source implemented) — awaiting owner validation. See the [navigation audit](../../GAMEPLAY/NAVIGATION/README.md#nav-terrain1a). NAV-TERRAIN1D remains conditional and unimplemented.
**Execution order:** See [combined navigation and natural terrain roadmap](NAV-AND-NATURAL-TERRAIN-ROADMAP.md). Complete NAV-TERRAIN1A, 1B and 1C before TERRAIN-SLOPE1. NAV-TERRAIN1D is conditional, not a mandatory dependency unless the initial navigation architecture cannot safely support slope blockers.
**Repository:** ben0kay/godot-massive-rts, main
**Source baseline:** b12360ee9fc184fd7a15dab7daca6a53debb143f
**Goal:** Allow natural rivers, lakes and rocky landscapes without forcing visual/gameplay terrain to fit a small dense routing graph. Preserve the mass-army simulation and existing tactical rules.

## 1. Current architecture and actual problem

- WorldPaint.CellSize is 2 world units. The water mesh, sand overlay and ripple shader are not navigation geometry. The existing water cell mask is already a whole-cell approximation.
- WorldPaint.MaxPaintedCells = 16384; MaxPaintedRectangles = 128. TryMerge shares the rectangle and cell limits between rocks and water. It also checks the water rectangles after bridge openings. Dense forest has a separate 4 × 128 rectangle limit; industrial walls have their own budget.
- ObstacleCellCompiler.Merge greedily combines occupied cells into deterministic exact rectangles. It returns null when the supplied rectangle cap is exceeded. It does not approximate a boundary.
- ObstacleField spatially indexes exact rectangles for swept circle contact, clearance, cover and corridor checks. Do not discard this working system.
- ObstacleNavigation.Graph currently uses rectangle corners plus valid bridge approaches for each applicable catalogue footprint/type. It allocates a dense float[,] edge matrix and checks every candidate pair with BlocksCorridor. Candidate corners are rejected if not clear. Shared routes are cached by sectors and type; requests are budgeted. Clear corridors bypass graph routing.
- Dynamic dense forest already has a limited contribution to the corner list (128 sampled rectangles), while the field retains exact collision. This is a useful precedent, not a guarantee that arbitrary sampling preserves connectivity.
- RIVER-SHAPE1 currently reduces river profile resolution when the rectangle budget is exceeded. LAKE-SHAPE1 rejects extra shapes that do not fit. Thus authoring complexity is limited by the routing representation, not the water shader.
- Example only: 128 rectangles can supply 512 candidate corners before rejection; 512 rectangles can supply 2048. A dense all-pairs graph has quadratic candidate-pair and matrix growth. Actual graphs also include other blockers and bridges; do not present these theoretical figures as measured timings.

## 2. Design decision

Keep three representations with explicit ownership:

1. **Visual:** existing terrain, water surface, shoreline and scenery providers. No navigation work based on individual mesh triangles. Future smoothed edges may differ slightly from cell coverage.
2. **Authoritative occupancy/contact:** existing rock/water paint cells, exact merged rectangles (or a proven equivalent index), map bounds, bridge openings, tier-aware forest and other blockers. Preserve actual collision, construction, cover, projectile and terrain queries. If a future visual water contour is rasterized, mark the intersected cell conservatively; do not silently change the occupancy of already authored maps.
3. **Route planning:** bounded shared candidates/corridors derived from occupancy; no need for a waypoint at every tiny shoreline notch. A coarse route is a suggestion, never authority for permitting movement.

Conservative coarse cells can mark an entire 4–8 unit tile occupied when any fine cell intersects it. This is an optional planning aid, not a replacement for fine collision. A coarse tile can falsely close a narrow passage, so never use coarse blockage alone as a final unreachable result. Preserve bridge portals and allow exact local refinement/fallback.

### Alternatives and trade-offs

| Option | Benefit | Risk / decision |
| --- | --- | --- |
| Raise 128 directly | Minimal edits | Quadratic dense graph growth, per-type memory and loading spikes; reject as standalone fix. |
| Coarsen actual water/rock masks | Fewer rectangles | Can alter gameplay, hide safe land or close bridges; not the default. |
| Simplify candidate generation while retaining exact contact | Reuses current steering, caches, fields and route scheduler | May lose necessary corners; require validation and bounded fallback. Recommended first. |
| Hierarchical occupancy / portals / sparse routing | Scales by local regions rather than every shoreline corner | More architecture, clearance/invalidation complexity; conditional follow-up only. |
| Godot navigation agents per soldier | Engine tooling | Conflicts with large-unit data-oriented architecture; out of scope. |

## 3. Mandatory preparation

Read AGENTS.md, README.md, CodePreferences.md, endgoal.md and the relevant feature docs. Inspect live code rather than relying on this snapshot:
- GAMEPLAY/NAVIGATION/README.md and ObstacleNavigation.cs (Graph, request processing, cache, stop ranges, failure handling)
- WORLD/OBSTACLES/README.md, ObstacleCellCompiler.cs, ObstacleField and obstacle rectangle/layout definitions
- WORLD/WORLD_PAINT/WorldPaint.cs, WorldPaintData.cs, ForestCrushing and related forest/navigation refreshes
- WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs
- UI/Editor/LevelEditor.Procedural.cs, painting/bridge tools, UI/Editor/SAVING/LevelEditorSave.cs
- CommandSandbox and CommandBuildings; tactical, editor Test Clash, Fortress Defense and benchmark field assembly and navigation lifecycle.
- Search all MaxPaintedCells, MaxPaintedRectangles, Merge, BlocksCorridor, obstacle field construction, graph construction and refresh callers. Distinguish authoring limits, actual movement/cover limits, wall/cliff/dense forest budgets and route-only limits.

## 4. NAV-TERRAIN1A — Audit, explicit budgets and diagnostics

**Status:** Completed (source implemented) — awaiting owner validation. (`8dbf5c9b`)

**Implement first.** No relaxed limits or changed movement behavior yet.

- Trace paint → generator/editor validation → exact merged fields → per-type graph → route queue/cache.
- Record counts for raw paint cells, exact rock/water rectangles before/after bridges, other blocker kinds, route candidates after clearance/deduplication, edge checks/matrix size and graph build time, cache hits/failures and queue depth where available. Reuse existing debug/benchmark reports; do not add per-unit logging or continuous map scans. Distinguish generated versus compiled counts.
- Clarify and separate naming/ownership of paint safety, exact-field safety and route-candidate budgets, retaining numeric legacy defaults and all current behavior. Identify whether ObstacleRectangle carries sufficient provenance through field assembly to classify water/rock without confusing cover or tier flags. If absent, propose a minimal explicit source tag or side metadata; do not infer kind solely from a tier field.
- Add a discoverable opt-in master switch in the existing owning navigation/obstacle config for the next phase (default off initially). Settings sampled at battle initialization and shared consistently with authoring/validation where relevant. Document exact config path and restart behavior. No new parallel configuration service.
- Produce a short audit note with real source bottlenecks, proposed candidate budget and fallback bounds. If timing cannot be measured, label it unmeasured.

**Acceptance:** existing maps, bridge placement, generation and routes unchanged. Owner can inspect the actual counts on a complex river and dense forest. No new hot-loop work.

## 5. NAV-TERRAIN1B — Bound route planning, preserve exact fields

**Status:** Completed (source implemented) — awaiting owner validation. (`6e2a9c46`)

Use the existing ObstacleNavigation and ObstacleField, not a second per-unit navigation stack.

- Start with water/rock candidate simplification and deduplication. Keep legacy candidate path for simple maps and as a switch-off baseline.
- Derive route-only candidate points from exposed occupied-cell contours, conservative merged bands or coarse tiles. Remove interior/shared rectangle corners and redundant collinear boundary vertices; retain significant turns, ends of obstacles, gateways and bridge approaches. Avoid arbitrary every-N sampling of critical turns. Use deterministic ordering and bounded spatial/local work.
- For each supported footprint, validate candidates against the exact movement field (map boundary, circle clearance, correct tier blocking), then validate every proposed graph link with exact BlocksCorridor. Keep existing stopping/attack range semantics, start/goal clearance exit, route follower and exact local movement.
- Reserve explicit capacity for valid bridge approaches and real passable corridors. A large tank must not use an infantry-only crossing. Water at map edges cannot be routed around outside the map. Keep authored wall/building and cliff choke-point behavior.
- Bound total candidate count and graph preparation work, accounting for all blocker kinds and bridge points rather than only the new water/rock category. If mandatory candidates cannot fit, use an explicit safe fallback, not silent truncation. Do not allocate an unbounded all-pairs matrix or rebuild one for every soldier. Keep simple map direct-corridor fast path.
- If a simplified graph cannot find a route that may exist, use a bounded shared fine-grid/local contour refinement request within the existing route queue. Verify diagonal sweeps and endpoints with exact clearance; validate and smooth resulting segments through the exact field. A coarse closed portal is not proof of unreachable. Reuse route results by existing sector/type/field-version keys; do not run A* per soldier per frame.
- Distinguish pending, budget-exhausted, and proven unreachable. Budget exhaustion must not permanently poison the route cache or mark reachable targets impossible. Retry with backoff or continue shared refinement across updates; prevent queue floods. On unsupported/overflow cases keep safe exact movement and surface diagnostics; no ghost traversal.
- Preserve target acquisition behavior, faction parity, melee and ranged approach goals, attack-move, charges, trample, separation, aircraft and building interactions. No AI aggression or enemy targeting changes.
- Dynamic forest crushing, wreck/husk updates and building changes must invalidate or version affected graph/cache data. Reuse existing deferred refresh; coalesce changes. Never follow stale edges through a changed blocker. No per-frame full-map rebuilding.

**Acceptance:** same legacy map and footprint, valid shared routes around water/rock, through bridges and along narrow passages; every accepted route segment clears the exact field. Compare graph size and route queue with simplification off/on using identical settings. No claims of FPS improvement without measurement.

## 6. NAV-TERRAIN1C — Unlock natural terrain authoring within safe limits

**Status:** Completed (source implemented) — awaiting owner validation. (`96b34733`)

Only after 1B is source implemented and owner validates representative maps.

- Introduce an independently bounded exact terrain rectangle capacity for rock/water, no longer tied to route-candidate count. Choose a conservative initial configurable ceiling after 1A/1B evidence; do not assume 512/1024 is safe. Retain the 16384 cell cap initially. The exact field must contain every occupied cell; never truncate or replace it with a bounding box.
- Update procedural river adaptive profile, lake acceptance, rock reserve logic, WorldPaint.TryMerge (including post-bridge movement water), editor stroke and bridge validation, save/load checks, field compilation in all modes and preview diagnostics together. Audit the actual cap users before changing any. Keep industrial wall and dense forest limits unchanged in this pass unless separately authorized.
- Prefer finer river profiles and natural lake outlines where supported; keep simplification only as a bounded fallback. Show precise limiting factor: cell safety, exact rectangle safety, route simplification, or available land. Do not claim visual profile was simplified merely because route candidates were simplified.
- Preserve water surface, natural sandy/industrial bank selection, saved paint cells and map format, seed determinism, bridge landing heights, forest/scenery exclusions and habitat analysis. No new water geometry, physical excavation or shape sliders required.
- Legacy maps load unchanged. Maps created beyond old limits must not silently load with missing blockers when the master switch is disabled. Define a safe compatible fallback for such maps (bounded alternate routing on exact collision, or explicit load/authoring refusal with actionable message). Do not discard paint or alter saved terrain. Do not require recreating old maps.

**Acceptance:** same map/seed/settings with more natural river/lake detail can retain a greater exact rectangle count while route complexity remains bounded. Both factions traverse legal bridge openings; rocks/water remain solid to ground movement; water still allows projectile sight. Generate → review → finalize → save/reopen → Test Clash agree. No new per-unit or per-frame terrain work.

## 7. NAV-TERRAIN1D — Conditional longer-term hierarchical routing

**Brief only; not part of the initial implementation.** Reconsider if bounded corner graphs still have costly preparation, poor routes or repeated fallback on 512/1024 maps.

- Prototype a coarse occupancy region/portal graph (e.g. 16–32 world-unit regions, values subject to measurement). Track clearance classes and actual navigable crossings; connect regions through verified portals.
- Resolve shared long-distance routes on the sparse graph, refine nearby portions on the fine grid/field and keep direct corridor fast path. Reuse sector caches and budgets; consider shared goal fields only if profiling supports them.
- Dynamic changes invalidate affected regions and route versions; no full graph refresh for every small tree/wreck event.
- Keep legacy router selectable during evaluation. Migrate only if correctness and owner measurements justify complexity. No automatic switch to a Godot agent per unit.

## 8. Owner acceptance / performance guardrails

Use repository minimal validation: source review plus one practical build, optionally a small focused check; owner handles extensive Godot tests. Use identical seeds, terrain, roster, camera and counts. Suggested comparisons:
- 256 / 512 / 1024 maps, straight and highly winding rivers, irregular/branched lakes, scattered rocks, dense forest, with and without bridges.
- Narrow and wide bridges, multiple crossings, closed river from map edge to edge, isolated pond, tiny coves, narrow land corridors, inaccessible island, footprint differences for infantry vs heavy vehicles, targets on opposite banks, targets close to obstacles.
- Editor painting/erasing/undo, generated review/back/finalize, save/reopen, tactical and Fortress Defense.
- Existing 1k / 10k / 25k unit workloads as owner chooses. Compare graph setup time, candidate counts/edge storage, route queue wait, failed/refined requests, cache reuse and frame time. Do not claim a playable count or performance gain without actual measurements.
- Test enable/disable behavior and dynamic invalidation. Never sacrifice correct collision or route reachability just to meet a theoretical candidate target.

## 9. Scope / handoff

Implement 1A first, then 1B, then 1C only after owner review. Each approved implementation is a focused commit with devlog, relevant README updates, reported checks and push to main. Do not implement 1D without separate approval. The final goal is that natural-looking terrain is limited by genuine map/collision safety, not the number of visual shoreline corners in the long-distance navigation graph.
