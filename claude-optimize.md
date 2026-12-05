# Claude’s obstacle, separation, and targeting optimization notes

**SEP-PRODUCTION1 · Source implemented, awaiting owner validation.** The [production separation experiment](GAMEPLAY/SIMULATION/README.md#sep-production1--optional-parallel-normal-separation) adapts A.3 worker scheduling to the existing normal pair solver. Original remains the default. Compare per-tick elapsed with matched saved battles and Shift+F6 before adoption.


## Master performance roadmap — 2026-12-02

**Owner direction:** This is the single ordered entry point for movement, navigation and battle-loading performance work. Retain the historical Claude review below as evidence and design background. The current sequence here supersedes historical priority lists where they differ; detailed existing milestone specifications remain in their owning files. Do not create competing mini-roadmaps or implement multiple overlapping caches. Each implementation requires separate owner approval.

### Current evidence and status

- NAV-ENGAGEMENT1A–1D and PERF-CAPTURE1/2 are source implemented; owner acceptance is not complete (1D has not yet produced an accepted partial route in the supplied captures). 1E–1H remain gameplay follow-ups, not prerequisites for performance work. Do not repeat completed passes.
- Latest owner PERF-CAPTURE2: 256 map, seed 12345, 679 starting ground units (535 infantry, 134 archers, 10 tanks), 31.55 s, 188.6 FPS, 59.9 Hz achieved, 3 skipped ticks. Movement 3.235 ms/sim tick, ordinary route search 731.825 ms total, refinement 8,776.354 ms total (92.3% of measured search CPU), 1,891 refinement starts, 1,337 solves, 500 inconclusive, 2,082,833 pops. Corridor calls 7,968,428; circle calls 2,616,016; clip calls 1,631,404. No live field/graph refresh in this run. Long-range pursuit 0.028 ms/tick; melee sidestep and hold each ~0.023 ms/tick. Sampled query costs overlap subsystem timing. This is a single workload, not a controlled A/B or proof all repeated work is redundant. Historical 10k flat-ground pursuit measurements below remain relevant at different scales.
- Source: the existing router already shares compiled exact fields, corner graph edges, routes, corridor/waypoint proofs and bounded requests. Refinement uses a request-start-anchored 1-unit or 0.5-unit lattice, validates occupancy and swept neighbour links during search, and discards search-local workspace at completion. Equivalent static checks across searches are not automatically shared. Exact alignment and field/profile identity matter.

- Owner's later 256 × 256 capture started with 745 soldiers and ran 29.19 s at 136.4 FPS average, SIM60 with zero skipped ticks. Refinement took 11,838.074 ms for 1,620,004 pops. The capture recorded 5,238,125 corridor and 2,042,656 circle-overlap calls. Refinement CPU by type was Tank Destroyer 5,975.590 ms, Tank 3,104.542 ms, Light Artillery 2,205.531 ms, Twin Rocket Launcher 387.224 ms, Archer 101.235 ms and Basic Infantry 63.953 ms. The 13 specialists accounted for about 98.6%.
- Tank Destroyer fine-sector pursuit sampled 30,973 exact node checks, with 14,452 same-refinement and 1,618 cross-refinement repeats. This supports request-local clearance reuse first. The supplied evidence does not quantify directed-edge reuse sufficiently to justify an edge memo. Substantial stale priority-queue entries are evidence for 1C. Very low heavy-unit solve rates are evidence for later connectivity investigation and NAV-ENGAGEMENT1E, rather than proof of unreachable targets.

**2026-12-03 owner update:** Movement experiments will be conducted in actual Test Clash levels with independent safe live controls. See [MOVE-PROD experiment roadmap](plans/Navigation/MOVEMENT-OPTIMIZATION-ROADMAP.md) and [conversation/benchmark handoff](plans/Navigation/MOVEMENT-OPTIMIZATION-HANDOFF.md). Latest 4,039-unit terrain-heavy capture: 19.029 ms/tick, movement 11.611, separation 3.806 (application/clearance 2.738), route builds .343, 9.5 FPS, 338 skipped ticks. MOVE-PROD0 is **Source Implemented — Awaiting Owner Validation**. Shift+F6 preserves PERF-CAPTURE2; Shift+F7 adds PERF-MOVEMENT-DEEP1 with sampled production phase, caller, BVH and source attribution. Use matched owner captures before selecting optimizations. This is a detailed test/rollout plan for existing movement and NAV-CACHE1 work, not another cache implementation. Shared static/dynamic proof dependencies below remain authoritative; re-evaluate priority from fresh captures and obtain owner approval per milestone.

**2026-12-04 deep capture update:** 1,495 → 914 soldiers, Original movement, Legacy engagement OFF, SEP-A.3/4; 9.427 ms/tick, movement 5.953, sampled steering 2.475 and clip 1.403; separation application/clearance 1.392. 18,387 voluntary clip samples visited 12.8 BVH nodes on average but needed only 44 exact leaf tests; 99.34% of sampled separation clips clear. This supports a bounded MOVE-PROD1 voluntary short-step proof pilot before broad NAV-CACHE1 rollout, followed by conditional PROD4 after acceptance if dependencies permit. Reuse the same field/proof ownership; no duplicate cache. Full static/dynamic expansion and quadtree remain separately gated. Deep timing overhead not isolated; no measured optimization gain. See [revised MOVE-PROD roadmap](plans/Navigation/MOVEMENT-OPTIMIZATION-ROADMAP.md) and handoff. Master movement experiments default OFF; first child OFF; independent of separation/engagement; compact collapsible Test Clash controls included in PROD1.

**MOVE-PROD1 · Source implemented; promising owner A/B, correctness pending.** Four 2,018-unit captures: F6 movement 6.947→5.722 ms/tick (walker setting differed); F7 matched walker ON movement 7.834→6.396, clip phase 1.986→.592, 94.6% certified (1,684,252 bypasses), 10 fields 665,640-byte payload, separation clip still ~1.378 ms/tick. Verification was OFF (zero comparisons), preparation outside capture, no dynamic refresh; no final acceptance/default changes. Next conditional MOVE-PROD4 reuses the existing field proof for normal separation serial correction acceptance (Original/A.3), independent OFF child under the same master; audit exact semantics/lifecycle and bounded parity first, fail closed or report blocker. No new grid, solver, threads or corridor work. Then assess shared proof expansion and steering/corridors under NAV-CACHE1/PROD2; see detailed roadmap/handoff. [Benchmark instructions](BENCHMARK/README.md#experimental-movement-in-test-clash).

**MOVE-PROD4 · Source Implemented — Awaiting Owner Validation.** An independent default-off child reuses the PROD1 certificate in the Normal serial separation clip for Original and SEP-A.3. Proof preparation and lifetime are shared. Verification budgets and lookup counts are per consumer. Owner combined captures now available below; matched and correctness acceptance remain pending.

### 2026-12-04 — PROD4 evidence and selective navigation preflight decision

Two combined PROD1+PROD4 deep captures on 256 seed 12345, camera 132.7 fixed, SEP-A.3/4, Walker ON, Legacy engagement OFF, Normal separation. Compare historical PROD1-only F7 (2,018 start, camera 116.8) cautiously: army compositions/deployment and route workload differ; not a controlled FPS comparison.

| Metric | PROD1 only | Combined A | Combined B |
| --- | ---: | ---: | ---: |
| Start soldiers | 2018 | 1884 | 2066 |
| Sim ticks | 1195 | 1075 | 1196 |
| Skipped ticks | 0 | 3 | 0 |
| FPS | 44.6 | 72.9 | 69.5 |
| Tick CPU ms | 10.875 | 8.439 | 8.949 |
| Separation ms/tick | 2.094 | 1.114 | 1.124 |
| Application ms/tick | 1.515 | .545 | .525 |
| Pair scan ms/tick | .288 | .286 | .296 |
| Correction attempts | 1095981 | 949991 | 1052620 |
| Application us/correction | 1.652 | .617 | .597 |
| Sampled separation clip ms/tick | 1.378 | .267 | .241 |
| Mean BVH nodes/clip | 12.8 | .9 | .7 |
| PROD4 certificate hits | n/a | 94.1% | 95.2% |

Combined B bypassed 1,827,195 voluntary and 991,977 separation BVH traversals; 8 shared fields, 532,512 bytes payload. Application per attempted correction fell ~64% relative to historical PROD1-only. Strong targeted performance evidence, not final acceptance. All captures have zero verification comparisons (verification OFF), no live field replacement, and preparation outside capture; matched standard A/B and correctness/dynamic/large-map tests remain open. Retain independent default-OFF experiments.

Remaining combined B query estimates: refinement corridors 1.918, direct pursuit 1.489, route-following .229 ms/tick; all corridors 3.662, overlapping subsystem CPU. Refinement total 2799.295 ms; eight tanks 1340.936 and two tank destroyers 1086.539 (86.7% combined); 1892 basic infantry 197.844 (7.1%). Infantry 455/455 refinements solved, tanks 43/83, destroyers 2/41; inconclusive/expired searches do not prove physical disconnection. Tank/TD 30-degree slope limits and radii 2.04/2.193, versus basic infantry 50 degrees/.40, in this capture; effective fields 543 vs 163 rectangles. Do not change authored values for performance. Prioritize expensive heavy profiles for advanced preflight, not all tier 1 soldiers; infantry can still benefit from inexpensive clearance and direct pursuit improvements.

### 2026-12-04 — LOAD1 owner results and revised next step

Owner Fight-to-ready reports: 256 map, 1,547 ground units, 276.604 ms (235.671 measured slices; router 9.729 ms; base field 8.861 ms; 990 rectangles including 628 natural slope); 768 map, 2,156 ground units (13 Tanks), 294.971 ms (236.562 measured slices; router 3.869 ms; base field 6.459 ms; 683 rectangles, no natural slope reported). Both bounded routing ON, all catalogue graphs deferred, zero unused eager graphs. Different rosters/terrain/experiment settings and no controlled warm retry; pre-Fight terrain/asset work excluded. No current evidence for rewriting eager or incremental legacy graph construction. Loading is not the live FPS bottleneck in these captures.

Owner prioritizes live navigation/refinement CPU and detailed large maps. Temporary slope capacity update source implemented: 4,096 rectangles per angle, 16,384 combined, 65,536 occupied cells per angle unchanged; preview shows per-angle and aggregate estimates. Exact blockers retained, routing candidate limits unchanged. Capacity is not an FPS improvement and large mountainous workloads remain unmeasured.

**BATTLE-LOAD2 (source implemented):** Test Clash can selectively prewarm existing PROD1/PROD4 short-step certificates during battle loading. Historical next step was NAV-CACHE1/NAV-QT1; superseded by the connectivity-first decision below. Exact local collision remains authoritative.

### 2026-12-04 — LOAD2 owner evidence, 512 mountainous map

Loading report: 512 seed 12345, 2,066 deployed (1,874 Basic Infantry, 136 Archer, 39 Elite, 11 Tank, 2 Tank Destroyer, 4 Strider), 475.421 ms Fight-to-ready, 429.660 ms measured work, largest slice 182.380 ms. 9,638 source rectangles including 9,318 slope, 301 forest, 19 rock. Router 63.134 ms, base movement field 59.384 ms, spawn validation 42.096 ms. All graphs deferred. LOAD2 all participating selected five fields, attempted/prebuilt one, skipped four on budget, 12.745 ms elapsed, 66,564 B payload. Demand selection 7.853 ms, clearance phase total 1.819 ms. Source audit: NavigationPreparation.Measure(firstBuild:true) measures from stage start, folding demand and inter-frame elapsed into first build/work/largest-slice values; correct accounting rather than interpreting 8.413 ms as actual certificate CPU. Existing 8 ms work ceiling/4-build cap is restrictive; allow configurable bounded total prewarm work (proposed 100 ms, separate elapsed and max-build caps) without lengthening individual frame slices. Keep original default-OFF switches.

Deep capture: 512 seed 12345, 2,040 -> 351 active, 19.74 s, 1185 ticks SIM60, no skips, 60 FPS, 42.5 1% low, 6.016 ms average tick (37.443 worst), fixed zoom171.4, Normal SEP-A.3/4, walker OFF, Legacy engagement OFF. Movement 3.442, separation .853 (application .460), targeting .569, queued route .780, refinement .759, render sync 1.611 ms/tick. Not sustained 2k workload. PROD1/4 certified 98.3%/97.8%, 1,690,467 bypasses combined, 5 fields ready / 4 prebuilt at both endpoints, no live builds or replacements, zero exact verification comparisons. Loading/deep reports differ in initial roster and prebuilt count (1 vs 4), so not a matched handoff or controlled ON/OFF. Do not infer LOAD2 speedup or final proof acceptance. Report attempt/config identity consistently.

11 Tanks account for 886.124/899.986 ms refinement (98.46%), 86,112/86,573 pops (99.47%), 26,253 stale entries, 24 starts / 3 solves / 21 inconclusive. Remaining 53 refinement starts all solved; Tank Destroyers held in range without movement requests in this capture. Heavy-unit fields 2,940 rectangles (2,620 slope), tier1 1,328 (1,309 slope). Refinement corridors 272,209 calls, .625 estimated ms/tick; 2,046/2,054 sampled refinement corridor exact leaf tests were natural slope. Direct pursuit .435, weapon visibility .760 estimated ms/tick. Sampled query timings overlap subsystem costs. Low solve rate and stale entries are not proof of disconnection; avoid changing footprint/slope/target balance. Priority remains reusable heavy-profile traversal data and regional routing, not additional loading infrastructure or unrelated visibility/separation optimization.

**Historical decision:** LOAD2 source implemented, useful pilot observed; QT1 was subsequently implemented and rejected below. Exact verification and matched handoff remain open. 

### 2026-12-04 — QT1 rejection and Claude's connectivity-first review

Owner loading attempt 2 (512 map, seed 12345, 6,561 rectangles including 6,054 natural slope): 1,271.496 ms Fight-to-ready. QT1 used 1,000.011 ms wall, 642.757 ms build work, 161 slices, 312,147 exact queries, 104,448 B tile payload; 11/289 complete tiles per Tank, Tank Destroyer and Light Tank profile (~3.8%). LOAD2 independently prebuilt all three selected short-step certificate fields, 1.470 ms certificate work, 199,692 B. Keep LOAD2's corrected measurements and configurable 100 ms certificate-work budget.

Deep attempt 3: 2,102 -> 477 active soldiers, 19.90 s, 111.9 FPS, SIM60 with 0 skips, 6.776 ms/tick, movement 3.984, separation .821, refinement .042 ms/tick, 58/58 solved. Prepared traversal shadow: 271 lookups, 271 unknown, 0 comparisons, 0 bypasses. Different attempts and terrain/army from earlier expensive run; not an A/B. Integer canonical node keys cannot match most request-start-relative fractional lattice points; limited coverage also contributes, but unknown reasons were not separately measured. No parity or performance benefit established. Prior captures show heavy searches expensive, not that all inconclusive goals were impossible.

Claude's independent review recommends rasterized clearance, optimistic connected components first, safe route-admission and attack-zone eligibility, then conditional compact grid A* with exact endpoint attachments. No quadtree for now. Estimated speedups/load times are hypotheses, not measurements. Owner approved this direction and requested QT1 removal first, with separate authorization for subsequent implementation. Keep historical evidence, stop extending the exact-query tile builder. Do not revert useful LOAD2 fixes shipped in the QT1 commit.

### Connectivity-first technical contract

**Core principle:** retain exact rectangles/BVH, current slope permissions and collision. A compact uniform grid is an inexpensive topology aid, not a second physical simulation. Rasterize actual finalized movement blocker geometry (or proven equivalent source cells), not scenery visuals and not weapon sight geometry. Derive keys from actual effective permissions, not just slope or unit names. Current catalogue includes 30/35/40/45/50-degree thresholds and different forest, crushing, bridge, trench and other permissions. Dense forest must block only profiles it currently blocks; future shooting-through-forest changes are independent, not authorized here. Include rock, water, boundaries, permanent walls/cliffs and crossing overrides consistent with current field; destructible/clearable blockers may be omitted from the optimistic proof to remain permissive, never assumed permanent. Preserve bridges including width/footprint rules; if traversal semantics or escape exceptions cannot be safely modeled, return unknown or over-connect the proof graph, never false disconnection.

**First live milestone NAV-REGIONS1 (revised; no new router):** build full-domain optimistic components for demanded restricted profiles in existing LOAD2 stage, using efficient rasterization and linear-time distance transform or simpler provably safe whole-cell exclusion. A component map used to reject routes must be a supergraph of every legal continuous center trajectory. Any-overlap rasterization expands obstacles and gives a *lower* clearance estimate, so Claude's proposed r-minus-half-diagonal threshold is NOT automatically a sound optimistic proof. For optimistic exclusion, use a proven upper clearance bound: e.g. EDT to guaranteed forbidden obstacle sample points (subset of actual permanent blocker union) gives an upper bound at cell center; add cell half-diagonal, account for quantization/numerics, exclude only when every point in the cell is strictly forbidden for the actual radius. Empty seed sets remain permissive. Alternative direct whole-cell covered-by-inflated-blocker proof is valid if contact and escape semantics are preserved. Never round radius upward for negative proofs; exact radius or downward class. Use 8-connected inclusive adjacency, handle boundaries and crossing/portal cases permissively; use sufficient label width (int or checked ushort with safe fallback). Start cell and all possible legal endpoint/attack-zone cells must be represented; invalid start, escape, incomplete map, ambiguous boundary or unsupported movement -> unknown. A same-component result means potentially reachable, not a guaranteed route. No partial map may prove disconnected. No false negatives from narrow diagonal gaps, thin obstacles, quantization, bridges, geometry revisions or incomplete preparation.

Integrate one optional default-OFF live feature in existing preparation/routing UI, restricted participating profiles initially (existing LOAD2 policy tier >=3.5 and slope <=35, all-participating optional), independent of PROD1/4, SEP and engagement switches. Reuse one owner and existing queue; no per-unit grids, no hot-loop full-map scans, no new search algorithm. Before expensive route admission reject only goals proven disconnected; preserve route kind, actual stopping radius, partial approach/order and guard semantics. For combat, reject a target only if **every potentially valid attack position** is outside the attacker's possible component(s), using a conservative superset of actual weapon ranges, offsets, target footprint, elevation/LOS and goal semantics. Ignore LOS for negative proof (it can only restrict a valid attack zone); current-position valid fire, aircraft/unsupported weapons, special attacks, uncertain ranges, reachable partial progress and unknown cases must retain existing behavior. Use conservative cell/area overlap, not only center-in-ring tests. Cheap per-block component presence may be used only if needed; no large per-target caches or timers by default. Apply in existing acquisition/replacement/pursuit paths consistently, including legacy engagement, with bounded checks and original fallback. If a particular caller cannot be proven safe, skip its rejection hook and report why; do not invent false terrain immunity. Avoid immediate requeue/target thrash; honor existing target filters, priorities and explicit orders. Keep 1C existing, 1E/1F deferred pending results.

**Validity:** publish only complete verified snapshots, default OFF and no dormant work. Reuse existing loading and report ownership; configurable bounded time/memory with safe unavailable fallback, no exact query per node/edge, no new threads unless separately approved. For static optimistic components omit mutable blockers wherever sound; additions alone do not invalidate an optimistic superset, but removal of included obstacles, new crossing/terrain permissions, geometry edit/replacement or ambiguous lifecycle immediately disables negative proofs for affected profiles until safely rebuilt. No synchronous live full-map rebuild; existing navigation proceeds when unknown. Keep exact dynamic collision always. Cache across retries only with proven stable identity and measured need; otherwise rebuild. NAV-PERF2A/B subsumed only as needed for this validity contract, no separate overlay project. Correctness cases: disconnected plateau, narrow legal gap, diagonal corner, water/bridge/trench, dense forest tier rules, footprint differences, target fire from outside obstacle, current-position firing, obstacle removal, escape and boundaries. Bounded focused checks must establish soundness; random samples supplement rather than prove it.

**Then measure:** loading work/bytes, components/profile and unknowns, route admission attempts/rejections, target eligibility attempts/rejections, refinement starts/CPU/pops/solves, valid firing and movement, queue delays, FPS/SIM60, matched map/roster/settings/attempt/ticks. Use existing retained loading report and standard/deep captures; no separate profiler. Start on known plateau scenario with reachable alternative enemies and mixed ~2k; scale to 5k and 768/1024. Do not claim target savings from a failed search alone.

**Conditional NAV-REGIONS2 / grid A*:** only if refinement remains a measured hotspot after NAV-REGIONS1A. Reuse same raster source and clearance data. Conservative positive proof uses lower bounds (outer obstacle coverage, EDT to occupied cell centers minus cell half-diagonal and rounding error, then swept footprint/segment margin); round radius upward only for positive proofs, retain exact radius collision. A free center does not certify the entire cell or diagonal. Validate actual arbitrary fractional starts/goals and bridges with exact hops, retain current attack-stop goals and bounded exact string pulling, fallback original refinement for gaps/unknown/dynamic blockers. No separate permanent backend; replace expensive refinement within existing router, retire fallback/corner graphs only after owner acceptance and measured evidence. Defer quadtree/hierarchy/flow fields, native collision conversion and new authoring limits. No assumed 50x speedup or subsecond build guarantee.

### 2026-12-04 — NAV-REGIONS1 owner results and next optimization

Source implementation `69ae57162d8defaf7ff89126d2fa6ffea09b9232` uses whole-cell row rasterization of inward-margined rounded rectangles and 8-neighbor component flood fill, not EDT or exact per-cell BVH queries. Restricted profiles only, ordinary direct-fire ranged pursuit, default OFF. 512 seed 12345 (9,638 rectangles, 9,318 natural slope, 301 dense forest, 19 rock): loading ON attempt 4 completed 2/2 maps (Tank/TD, 31 components each, 65,888 excluded cells each), 58.402 ms work, 112.299 ms elapsed, 2,101,248 B retained / 3,149,824 B peak array payload; Fight-to-ready OFF 276.693 ms vs ON 440.752 ms. Deep attempts 3/5, different start timing/rosters, 2,163/2,176 starting units, 150.8/161.4 FPS, 1/2 refinements all solved, ON 12 route + 1,173 attack checks, 116 potential / 1,069 no-profile / 0 rejected. Not evidence of live savings in easy workload. Preparation is useful and complete, unlike QT1.

Deliberately split-slope 256 map (964 source natural slope rectangles, tank effective field 236, infantry 144, no bridges): ON loading attempt 2, 5.255 ms build work, 6.715 ms elapsed, 263,168 B retained / 525,312 B peak, one Tank map, 2 components, 6,556 excluded cells; Fight-to-ready 114.233 ms. Initial nearby enemies (attempt 3, 904 soldiers, 5 tanks, 19.72 s) yielded 347 potential results, no rejects, 286 refinement starts / 0 solves / 280 inconclusive, 966,149 pops, 3.232 ms/tick refinement; almost all refinement CPU from tanks. Current generous attack envelope may touch accessible ground; not proof of a map error.

Owner moved Blue infantry farther from the slope. OFF attempt 6 vs ON attempt 5: same 947 deployed/active throughout (445 Blue infantry, 497 Red infantry, 5 Red tanks), 10.05/10.37 s, 603/623 ticks, SIM60, zero skips, SEP-A.3 four workers, Walker pass-over ON, legacy engagement, PROD1/4 ON verification OFF. Queue CPU 6.399 -> 1.266 ms/tick (-80.2%); refinement 5.501 -> 1.100 (-80.0%); 236 -> 45 starts, 0 solves both, 886,784 -> 184,832 pops, peak queue 43 -> 6, longest completed wait 158 -> 48 router updates, tank pending/queue-full visits 3,015 -> 226. ON 2,918 route checks / 2,873 rejected, 411 attack checks / 265 rejected, zero potentially reachable/no-profile/outside-or-escape, 191 budget unknowns, 0 invalidations. 172.3 -> 429.8 FPS observed, camera OFF 171.4 -> 194.7 versus ON fixed 251.5, different duration/attempt and capture phase; do not attribute whole FPS difference or claim a controlled identical simulation. Tick CPU 4.114 -> 4.103, movement 3.217 -> 3.194; routing is separately timed, do not sum overlapping metrics blindly. Tanks did not move in either capture; reachable alternate-target and legal firing tests remain pending. Counts are rejection checks, not distinct canceled jobs. The earlier 5.255 ms prep is from same geometry but not matched attempt 5. Strong positive routing CPU evidence; correctness and generalized acceptance pending.

**Owner policy:** up to roughly 10 seconds of useful pre-battle/map-loading preparation is acceptable when it demonstrably improves sustained gameplay; not a mandatory delay or license for unbounded work. Favor complete useful data over partial unusable prep. Keep existing default 1,500 ms / 24 MiB connectivity budgets initially; account for added payload/scratch and elapsed slices; increase tunable cap only with owner approval or measured necessity, not as a substitute for cheaper runtime queries. Future static map-load preparation, deployment profile selection, safe same-map/retry reuse and minimal Fight setup are desired, but not this milestone.

### NAV-REGIONS1A — Accelerated connectivity area queries

**Status:** Source Implemented — BENCH-MOUNTAIN1 performance objective met; broader correctness pending. The [block index and capture controls](BENCHMARK/README.md#nav-regions1a--accelerated-connectivity-area-queries) use the existing default-OFF connectivity lifecycle. The reported 191 prior budget unknowns cannot be split retrospectively.

Directly follows Claude's recommendation to precompute per-block sets of present component IDs. Extend the **existing** immutable component map; no new navigation backend, no new independent preparation stage. The NAV-REGIONS1 baseline scanned every cell of an inclusive AABB, memoized 256 exact integer AABBs, and combined a 16,384-area cap, 49,152 read allowance and 256 exact escape-contact allowance under one Budget counter. The 191 unknowns are not yet attributed to individual limits; verify reset cadence and call order, avoid assuming all fallbacks are scans. Improve cost before raising budgets. Preserve original default-OFF master and scope, live supported callers and escape/contact proof. No change to raster/flood, geometry rules, unit stats, attack LOS, routing algorithms or current unit-specific exclusions.

- Build compact block summaries (e.g. 8x8) from completed labels in the existing sliced builder. Store positive component presence exactly (single-ID/empty fast case, mixed flat sorted unique IDs or equivalent compact representation); no per-block HashSet objects in retained hot path, no per-component full-map arrays, no per-unit/target grid. Include final partial blocks, stride padding excluded, label 0/-1 not a reachable component. Optionally use one bounding AABB per component as an O(1) early-out if cheaper; don't make it a separate cache project. Size peak and retained arrays and bounded work before allocation; if unavailable keep completed label map and original bounded scan. Reuse one map owner and invalidation, never retain stale summaries.
- Use summary absence to skip any block; presence means only that a component occurs somewhere in that block. For wholly contained blocks exact presence may establish potential; for partial overlaps inspect appropriate cells or conservatively return potential, never falsely reject. Prefer exact-equivalent rectangle results with boundary cell scan; measure budget savings. Allow safe bounding rejection and memo hits even when read allowance is exhausted; no unbounded query. Reuse/replace the existing small memo, don't add multiple overlapping caches. A negative answer is valid only after all relevant cells are accounted for and existing exact escape-contact check passes. Budget exhaustion/unsupported -> Unknown. Avoid scans on unprepared profiles before expensive query work, no per-unit allocations, no extra per-frame work when master OFF.
- Tighten the broad square attack envelope to a circumscribed **closed disk** only after source audit proves every legal firing/stopping position falls inside its radius for the currently supported ordinary weapons. Preserve existing maximum reach, rally, hull/muzzle/roof offsets, target footprint, splash and stop semantics (do not shrink authored ranges). Use minimum distance from goal to closed block/cell rectangle with outward numerical tolerance, not center-in-circle. Fully outside blocks skip; fully inside use presence; intersecting blocks scan candidate cells. Cache disk results only with exact center/radius/map/component or a proven conservative enclosing shape, not old AABB-only key (different disks can share bounds). If disk safety cannot be established, deliver block acceleration on existing AABB alone and report blocker. Ignore LOS and minimum range for negative proof. No false disconnection of a tank that could fire from below slope.
- Split diagnostics: oversized envelope, cell/block work budget, contact budget, unavailable summary, exact memo hit/miss, blocks skipped, fine cells examined, negative proofs; report query work/time sampled or bounded, build overhead and retained/peak payload in existing reports. Distinguish supported but unavailable profiles from unsupported callers; only add useful counters. Keep existing aggregate counters compatible. Recheck requests that slip through due to budget vs unsupported/unknown; no new retry/embargo system, no false disconnection from budget. Keep contact memo and exact identity and router replacement behavior.
- Focused checks: compare accelerated AABB against exhaustive label scan for partial/full/mixed/edge blocks, all-empty/single/multi-ID including >64 labels, outside/escape and budget fallback; disk conservatively encloses all legal positions, tangencies/diagonals/near-boundary, memo correctness for same AABB different center/radius; invalidation, forest/crushing, narrow bridge/trench, legitimate firing from lower side. Follow minimal validation (bounded checks and one basic build if practical). Owner repeats 947-unit split slope at fixed camera/duration, compare previous REGIONS1 vs 1A with existing OFF baseline; target near-zero budget unknowns and residual unnecessary refinements without merely shifting CPU to eligibility scans. No guarantee of zero searches; keep actual valid combat and compare ordinary easy battle, representative 5k, 768/1024 where feasible. Only revisit REGIONS2 if refinement remains costly after this and reachability tests.

### 2026-12-04 (owner local) — NAV-REGIONS1A / BENCH-MOUNTAIN1

Source [eae5ee9](https://github.com/ben0kay/godot-massive-rts/commit/eae5ee91d93cf02945af15fb0e6ec067412bbf3e): compact exact 8x8 block membership (empty/single header, packed unique IDs for mixed blocks), conservative disk eligibility, exact center/radius/map/component memo, exact start-contact safeguard, bounded label-only fallback, split budgets and refinement admission diagnostics. Same default-OFF Enable Terrain Connectivity switch; no new router, no separate 1A switch.

Owner created a saved high-mountain battle; **BENCH-MOUNTAIN1** is our discussion label, not a verified preset filename. Use this preset unchanged for future comparisons. Map 384x384, seed 12345, SkirmishClash; Blue 291 Basic Infantry + 72 Archer, Red 380 Basic Infantry + 51 Archer + 6 Tank = 800 active throughout both captures. 1,046 natural slope rectangles, no rock/water/dense forest or bridges; effective infantry field 98 leaves, Tank 207 leaves, tier 4/slope 30/radius 2.04. Tanks below mountain, enemies outside possible firing range. Bounded routing/shared routes/corridor and waypoint reuse ON; movement master and PROD1/4 ON, verification OFF; restricted navigation prep ON; SEP-A.3 4 workers, Normal 1 pass, budget 32, cap .175; Walker pass-over ON, legacy engagement (master OFF), 1x. Future capture: Record Deep ~20 s starting immediately after Fight, fixed zoom 251.5, Copy Load preferably same attempt.

| Metric | OFF attempt 3 | REGIONS1A ON attempt 2 |
| --- | ---: | ---: |
| Duration / steps | 19.69 s / 1,181 | 19.83 s / 1,191 |
| Average FPS / 1% low | 133.2 / 51.0 | 271.5 / 60.0 |
| SIM Hz / skips | 60.0 / 0 | 60.1 / 0 |
| Tick CPU ms/tick | 5.928 | 6.854 |
| Movement ms/tick | 4.996 | 5.669 |
| Separation ms/tick | .407 | .424 |
| Targeting ms/tick | .135 | .317 |
| Queued routing ms/tick | 5.673 | .032 |
| Refinement ms/tick | 5.078 | 0 |
| Total refinement CPU ms | 5,996.742 | 0 |
| Refinement starts / solved / inconclusive | 368 / 0 / 289 | 0 / 0 / 0 |
| Refinement pops | 1,338,880 | 0 |
| Queue peak / final | 83 / 52 | 3 / 0 |
| Longest completed wait (router updates) | 166 | 1 |
| Tank waiting visits | 7,086 | 0 |
| Basic Infantry waiting visits | 1,329 | 116 |

All OFF refinement CPU from six tanks. ON ordinary search 37.392 ms total. Observed 100% refinement elimination, ~99.4% lower separately timed routing CPU/tick. FPS ~2.04x observed, camera OFF 285.8 vs ON 251.5 and attempts/duration differ; not a strictly controlled FPS comparison. Movement/tick and tick CPU increased; do not claim every subsystem improved. Both captures had zero shots/sight calls, deaths or tank movement requests. No proof of valid firing or alternate target selection. New map/roster vs 256/947 captures, not direct REGIONS1 vs 1A benchmark.

ON loading attempt 1 (same preset, different attempt from Deep): Fight-to-ready 179.202 ms, 144.850 ms measured slices, 13 frames, largest slice 92.401 ms. Connectivity 1/1 map, 2 components, 8,341 excluded cells, 207 rasterized rectangles, 20.194 ms work / 29.866 ms elapsed / 4.009 ms largest slice. 2,304 blocks, index 9,216 B and 7.083 ms work within total; 600,576 B retained / 1,181,184 B peak array payload. Certificate prewarm .319 ms work, 66,564 B. Defaults 1,500 ms / 24 MiB remain adequate.

ON runtime: route checks/rejects 138/138, attack checks/rejects 20,732/19,200, potential 0, no-profile unknown 1,532, outside/escape 0, all budget reasons 0, no-summary scans 0. Blocks checked/skipped 3,674,892/3,674,892, fine cells 0, memo hits/misses 116/19,222. 327 samples, 2.709 ms sampled at 1/64 => ~.146 estimated ms/tick, not exclusive measured CPU. All refinement admission categories zero; 0 invalidations, 1 map ready. Rejections count checks, not unique targets/canceled jobs. Long-range pursuit .213 ms/tick, 144 scheduled NoPreviousTarget searches / 175.645 ms total; not a demonstrated reason for another timer.

Remaining ON hot paths: direct pursuit 1,190,285 corridor calls / 2.716 estimated ms/tick, route following 715,257 / 1.543; natural slope dominates sampled exact leaf hits. Movement clip .230, separation clip .047, connectivity ~.146, routing .028 estimated ms/tick. Sampled nested timings overlap; do not sum into exclusive tick CPU. 794 infantry/archers dominate movement work. PROD1 931,438/945,538 certifications (98.5%), PROD4 99,936/111,363 (89.7%); verification OFF, no parity claim. Exact-repeat observations are low, no justification for approximate coordinate memoization.

**Verdict:** REGIONS1A met the disconnected-pursuit performance objective. Broader correctness/production acceptance still pending. Keep defaults and exact collision unchanged.

### Current decision gate — review and validation, no next implementation authorized

Owner is seeking Claude's follow-up advice using the latest measurements. No new Claude reply supplied yet. Attribute recommendations accurately: Claude's connectivity-first review proposed optimistic components, attack-zone filtering and block component presence (now implemented), component-filtered alternative firing-position candidates, EDT clearance field, conditional conservative grid A* with exact fractional endpoint attachments and smoothing, eventually retiring old refinement only after evidence. The latter four capabilities are NOT implemented. Claude opposed quadtree/hierarchy/flow fields for now and suggested deferring terrain retry/recovery 1E/1F. Earlier Claude review also identified long BVH corridors as expensive. **MOVE-PROD2 as the specific next milestone is ChatGPT's suggestion**, not Claude's latest recommendation.

- Keep BENCH-MOUNTAIN1 as disconnected regression benchmark. Next test genuinely reachable but difficult heavy detours (tank-sized passage/bridge or mountain route around obstacle, goal beyond direct range); OFF/ON same roster/map/zoom/20 s, inspect actual progress, admission categories, solves, CPU/pops/queue. Verify valid firing from below slopes and reachable alternative target selection. Then normal mixed combat, narrow passages/bridges/trenches, forest permissions, obstacle removal/router invalidation, representative ~5k and 768/1024 maps as practical. No acceptance claim for these yet.
- If reachable detours still incur costly refinement, reconsider Claude's NAV-REGIONS2 inside existing router with conservative positive clearance proof and exact endpoint/fallback, only after explicit owner authorization.
- If refinement remains small, candidate MOVE-PROD2: review Claude's response and actual direct-pursuit/route-following callsites; investigate cheap shared conservative full-swept-corridor clearance certificates reusing existing OpenSpaceClearance and proof ownership. Optimistic component labels cannot prove traversability. Lower bounds must cover cell extent, quantization, footprint and entire swept segment, bridge/dynamic/escape/boundary semantics; exact BVH fallback mandatory. No duplicate cache/backend, unsafe quantization, new workers, speculative timers or blind budget increases. PROD3 only for demonstrated redundancy.
- Owner prioritizes smooth runtime over startup: roughly 10 seconds useful precache acceptable, not a mandated delay. Future map-loading static data, deployment participating profiles, Fight battle-specific completion and valid same-map retry reuse only when safe/beneficial and separately approved.
- Practical target remains 5,000 simultaneously active mainly infantry soldiers SIM60, typical tanks handful per side (larger armored scenarios possible). Owner tests in Godot; one approved milestone at a time, one focused main commit. Do not start another loading foundation or revive QT1. Wait for owner direction before choosing/implementing next milestone.

### Ordered implementation and ownership

**Authoritative revised order (owner 2026-12-04).** Do not implement later milestones without separate owner authorization. Historical plans below and elsewhere are reference only when they conflict.

| Order | Milestone | Scope / gate |
| --- | --- | --- |
| Retain | SEP-PRODUCTION1, PERF-CAPTURE2, NAV-PERF-REFINEMENT1A/B, MOVE-PROD0/1/4, BATTLE-LOAD0/1/2 | Existing source implemented; retain original baseline, capture dock, proof/verification switches and LOAD2 timing/budget fixes. Exact verification and matched tests remain pending. |
| 1 | NAV-QT1-REMOVE | Source Implemented — Awaiting Owner Validation. NAV-QT1 is Rejected — Removed. |
| 2 | NAV-REGIONS1 (revised) | Source Implemented — strong positive owner routing CPU evidence; correctness acceptance pending. Whole-cell row raster and optimistic components gate new ordinary ranged pursuit routes and scheduled pursuit target replacement. See [Test Clash controls](BENCHMARK/README.md#nav-regions1--optimistic-terrain-connectivity). |
| 3 | NAV-REGIONS1A | Source Implemented — disconnected-pursuit performance objective met; broader correctness pending. Compact exact block presence, outward-padded disk eligibility, and split budgets and refinement admission diagnostics. |
| Next — review/validation | BENCH-MOUNTAIN1 + reachable detour + Claude follow-up | No new implementation authorized. Validate combat and select based on evidence. |
| 4 — conditional | NAV-REGIONS2 | Defer unless reachable detours show costly refinement. Conservative clearance grid A* inside existing router, exact endpoint hops and original refinement fallback. |
| Alternative — conditional | MOVE-PROD2 | ChatGPT's candidate if ordinary corridor queries remain dominant; review Claude's follow-up and existing proof ownership. |
| Later, measured need only | MOVE-PROD3/5/6, NAV-PERF1–3, refinement1C | Retain relevant historical specifications; no independent cache or parallel rewrite unless demonstrated. Consolidate accepted features. |
| Deferred / superseded | NAV-QT1 tiled builder, QT2–7, previous hierarchical/portal plan, NAV-ENGAGEMENT1E–H, STRATEGIC-PURSUIT1, WORLD-ACTIVITY1 | QT1 implementation removed; quadtree remains archived. Revisit other ideas only with separate measured justification/authorization. |

**NAV-QT1-REMOVE:** Removed the tiled builder, loading branch, router and refinement shadow hooks, counters, settings and controls introduced in `fd0b1cf`. Preserved LOAD2 certificate prewarming, corrected timing, the configurable certificate budget, attempt identity, exact node memoization and the compact capture dock. The experiment and results above remain part of the research record.

### NAV-CACHE1 extension — precompute once, reuse across the army

Superseded tiled/graph-preflight design: NAV-REGIONS1 now owns selective optimistic connectivity and its validity lifecycle. NAV-REGIONS2 conditionally owns conservative clearance and grid route search. Preserve existing exact collision and separate weapon sight rules. No new cache roadmap; use this master and existing feature docs.

> Historical Claude review and original investigation notes follow. Use the master sequence above for current priority.

Review of `ben0kay/godot-massive-rts`, with implementation status checked against `main` on 2026-11-12. Claude reviewed an earlier snapshot, before mesh-fitted footprints and the obstacle profiling changes. Its original cost rankings were estimates from source review. Keep timings from different battle layouts, hardware, and simulation stages separate.

## What the review found

Keep the static obstacle BVH, exact swept-circle tests, shared corner routes, and dense SEP1 grid for now. Queries reuse memory. The main performance question is how often the battle traverses the BVH.

| Suspected cost | Where to look |
| --- | --- |
| Long corridor queries | `ObstacleNavigation.Steer` and `CanApproach` can test several segments for each moving unit. |
| Movement and separation clips | Ordinary movement and each separation pass can sweep the same soldier against walls in one tick. |
| Line of sight | In-range movement checks and visible-target search can probe multiple candidates behind walls. The visible-target search keeps looking when a candidate is blocked. |
| Route misses and builds | Fine 0.5-unit sector keys can reduce sharing. Each build tests access to graph corners. Waiting units can repeat cache lookups and first-hit queries. |
| Startup | Each unit type builds its corner graph eagerly. Identical footprint radii could share a graph. |
| Crowd grid | A large deployed unit widens SEP1 cells for everyone. Watch candidates per soldier, budget hits, and penetration before changing the grid. |

A painted battle with 3,330 soldiers and six compiled wall rectangles showed about 45 FPS after two middle walls were added, versus the owner’s reported 60 FPS before. One HUD interval showed 64,269 corridor calls, 40,570 movement clips, and 11 route builds. The sample points to repeated queries as a place to investigate. It does not establish the cost of each subsystem in a controlled A/B run.

## Status on main

| Change | Status |
| --- | --- |
| Footprints fitted to meshes | `1e1108a`. A large deployed unit can still increase the separation grid’s cell width. |
| Query counters and timing | `11526bf`. **Obstacles and terrain → Sample obstacle queries** counts corridor, clip, sweep, sight, and overlap calls. Timing samples one in 64 calls per category. The old per-soldier steering stopwatch was removed. |
| Direct-approach corridor reuse | `bfb1efa`. **Reuse corridor checks** caches exact endpoint matches and results with a verified half-unit margin. This covers the direct-approach decision. Waypoint legs and physical clips still run their own checks. |
| Wall sliding | `f1ea1a3`. Clipped ordinary movement and separation try a safe axis-aligned remainder. Reverted after the owner still reproduced clumps at wall ends. The follow-up uses Claude’s bounded waypoint look-ahead, one-corner recovery, and 0.35-unit corner clearance. Gameplay validation is pending. |
| Tick-budgeted route builds | Pending. The queue and retry ages still use rendered frames. |
| Golden trace and fixed benchmark fixtures | Pending. |

## Suggested order

1. **Capture a baseline.** Use the same seed, painted layout, troop mix, zoom, and battle stage. Compare no walls, a single long wall, and a busy layout with multiple rectangles. Keep a corner funnel for crowd throughput. Record simulation and separation ms/tick, obstacle calls and sampled cost, route builds/queue/wait, candidate caps, and skipped ticks. Compare corridor reuse on and off under the same sampling settings.
2. **Make route scheduling tick-based.** Process a bounded number of requests or work units per simulation tick. Use tick-based retry age and wait metrics. A wall-clock budget would still let hardware change route availability. The new schedule intentionally changes when routes become available, so establish a fresh baseline afterward. Verify the same fixed-tick state across different render FPS caps.
3. **Add a conservative clearance shortcut if clips remain expensive.** Consider a sparse or bounded grid with roughly one-unit cells. Store a rounded-down lower bound on distance to the nearest wall or battlefield edge, accounting for the cell half-diagonal. A short move can bypass the BVH when its full swept disc fits within the certified clearance. Keep exact tests for close calls and outside the indexed area. The painter spans roughly 5,000 × 5,000 world units, so a dense one-byte grid would be about 25 MB before overhead. Claude’s smaller estimate assumed a roughly 540-unit arena.
4. **Remove a redundant movement sweep only when the exact step is certified.** A prefix of a verified corridor can reuse that proof. Keep boundary enforcement and sweep any step changed by sidestepping, waiting fallback, or another movement adjustment.
5. **Profile before expanding the work.** Try lazy or shared graphs if setup matters. If route builds dominate, measure fine-sector misses and consider lazy graph seeding. If LOS dominates, evaluate a conservative visibility cache first. A LOS probe cap changes targeting and should be tested as such. A type-pair separation-weight table is a small optimization compared with candidate volume. Leave all-pairs routing, parallel queries, and flow fields for measured needs. Flow fields are a better fit for future shared group destinations than for soldiers chasing individual moving targets.

## Wall funnels and crowd behavior

Wall clipping can cancel lateral movement when a push has an inward component. A pinned soldier also cannot yield its full share of the correction. Claude proposed wall-aware weighting and projecting the remaining push along the wall tangent. These change crowd behavior. Validate them with a funnel using throughput, clipped moves, and penetration, alongside the exact same wall layout for comparison.

The slide patch addressed one movement symptom. For the remaining stall, capture one stuck soldier’s target, next waypoint, route/cache outcome, and displacement before and after separation. This can distinguish a missing or unusable route from a usable route whose exit is crowded. Review `GAMEPLAY/NAVIGATION/ObstacleNavigation.cs`, `WORLD/OBSTACLES/ObstacleField.cs`, `GAMEPLAY/SIMULATION/MovementSystem.cs`, `GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs`, `GAMEPLAY/SIMULATION/MeleeSteering.cs`, and `GAMEPLAY/COMBAT/CombatSystem.cs`. Preserve the exact painted deployment for reproduction.

## Verification

For changes intended to preserve behavior, compare per-tick hashes of position, target, and health against the appropriate baseline. Exercise the accelerated obstacle queries against the original BVH with randomized queries and cases touching corners, walls, and the arena boundary. Keep crowd behavior changes separate from performance comparisons so a faster run can be interpreted alongside its battle outcome.

## Long-range pursuit follow-up — 2026-11-12

The laptop benchmark used 10,000 melee soldiers in Opposing lines on flat ground with the test wall off. At about 9,100 alive, with **Slower long-range retargeting** on, the HUD showed 31.4 ms per simulation tick and three ticks per rendered frame in that sample.

| CPU cost | ms per simulation tick |
| --- | ---: |
| Long-range pursuit queries | 8.28 |
| Pursuit tree build | 0.69 |
| Local enemy search | 4.86 |
| Movement | 7.95 |
| Separation | 5.45 |

Earlier screenshots showed about 8.5–8.7 ms/tick for pursuit, with no verified matched toggle comparison. The toggle doubles the scheduled interval for pursuing a living target from roughly 0.8 to 1.6 simulation seconds. The replacement schedule and extra budget are unchanged. The snapshots leave open how much work the toggle removes and how much time replacements consume. These measurements are separate from the wall-navigation results above.

### Measure query types first

Track counts and CPU time separately for these paths in `CombatSystem.Acquire` and `SpatialGrid.FindPursuitEnemy`. Keep tree-build time separate.

| Query type | When it runs |
| --- | --- |
| Live-target refresh | A soldier has a living target outside local range and its scheduled pursuit phase is due. The toggle can skip this refresh. |
| Scheduled acquisition | The pursuit phase is due and the soldier has no living target, including when its previous target died. |
| Extra replacement | A soldier has a dead target and local refresh failed to replace it. This path has a shared budget of 128 queries per tick and scans soldiers in ID order. |

Start with the three counts and timings in the HUD, plus extra-budget denials. Also useful are live refreshes eligible versus run versus skipped, budget use, and the number of soldiers still following dead waypoints. Frequent denials would warrant checking whether higher IDs wait longer. Compare at the same battle stage with the same seed and settings. Normalize by simulation ticks when rendered frames contain different numbers of ticks.

Claude also proposed a per-tick CSV and deeper counters in `OccupiedCellTree.Search` if the HUD split leaves questions open. Track nodes entered and pruned, leaves and cells scanned, soldiers checked, improvements to the best candidate, checks after the last improvement, and final distance buckets. A diagnostic counter could record how often a scanned cell could have been pruned by its distance bound.

### Candidate optimization — prune cells inside tree leaves

The current tree prunes nodes by their bounds. Once a leaf passes that test, its loop walks the soldiers in each occupied cell. Claude proposed skipping a cell when a conservative lower bound on its distance is at least the current best squared distance. Check that the bound covers the positions the query actually reads, uses the same distance metric, and preserves the existing equal-distance rule. Compare target IDs against the original search before measuring CPU time. The added bounds check is worthwhile only if it avoids enough soldier checks.

Claude described a Python replica using synthetic opposing blocks with 4,550 soldiers per side and 600 seekers. The message cut off before the results, so there is no reported speedup from that replica. The query split, deeper counters, and cell pruning are proposals.

### Additional pursuit diagnostics

- Count target changes per query reason, distinguishing live refreshes that keep their incumbent from those that switch. Track within-local-range and slow-refresh gate skips separately, units with no living target at the start of acquisition, deaths per tick, and ticks that consume all 128 extra replacements.
- Record maximum and p95 soldiers examined per query, split by reason. Use cell and soldier counts to distinguish avoidable scans from genuinely dense cells. The suggested 40% wasted-soldier share is a heuristic. The proposed 15–30 µs per query is an estimate, with no measured per-reason timings yet.
- For a diagnostic run, temporarily reduce `ExtraPursuitQueriesPerAcquisitionStep` from 128 to 0 and compare pursuit ms and query counts. This changes replacement timing and can change the battle, so keep it separate from the cell-pruning comparison.

### Implemented cell-pruning comparison

**Live combat → Prune pursuit cells** defaults to on and can be changed mid-battle. Each visited leaf compares the padded XZ bounds of each cell with the best squared distance so far. If even the closest point in the cell cannot beat the incumbent, the search skips that cell's soldier list. Cell order and strict closer-than tie handling are preserved. The checkbox is independent of the slower retargeting toggle.

For comparison, start the same seeded deployment twice and keep refresh cadence fixed. Compare **Long-range pursuit** over the same simulation tick window and check per-tick target hashes when available. Compare equivalent ticks per rendered frame when using the current HUD's per-frame CPU figures. No in-game speedup or replay match has been measured.

### Conditional proposal — share replacements for the same dead target

If replacement queries dominate, consider caching one replacement per dead target and tick. The first eligible orphan queries normally, and later orphans whose previous target is the same can reuse the result if it is still alive. Keep local acquisition first. Because the shared replacement can change who soldiers pursue, compare the median and p95 extra distance against each orphan's own nearest result. Roughly one cell is a proposed tolerance. Leave this pending until the per-reason measurements justify it.
