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

**Next BATTLE-LOAD2:** narrow optional staged pre-Fight preparation for expensive participating profiles, with a small real pilot prewarming the existing PROD1/4 field-owned short-step certificates if safe. No new navigation data structure or legacy graph rewrite. If pilot unsafe, deliver scheduler/demand diagnostics only and report blocker. NAV-CACHE1/NAV-QT1 then selects and pilots a native traversability representation (compact tiled grid/validated neighbor links versus adaptive quadtree); NAV-REGIONS1 consumes it for heavy-unit route avoidance and regional search. Long-term replace rectangle-derived natural terrain routing only after measured improvement and legality; exact local collision remains authority. Preserve optional baseline, engagement, separation, and existing capture toolbar. No extra roadmap files.

### Ordered implementation and ownership

**Unified movement, navigation and battle preparation sequence — owner direction 2026-12-04.** This is the one authoritative ordered roadmap; feature-local plans retain detailed technical contracts and stable milestone IDs, not competing implementation sequences. No milestone is automatically authorized by this document.

| Order | Milestone | Scope / gate |
| --- | --- | --- |
| 0 | SEP-PRODUCTION1, PERF-CAPTURE2, NAV-PERF-REFINEMENT1A/B, MOVE-PROD0, BATTLE-LOAD0 | Source implemented; keep original controls, current 1B default, lab research and capture shortcuts. Owner validation as applicable. |
| 1 | MOVE-PROD1 / MOVE-PROD4 | Source implemented; promising owner evidence above. Preserve shared short-step proof and independent toggles. Outstanding bounded exact verification and matched A/B; do not change defaults. |
| 2 | BATTLE-LOAD1 | Source Implemented — Awaiting Owner Validation. Retained Fight-to-ready timing, phase attribution, existing graph and field diagnostics, and unused graph costs. See the [report controls](BENCHMARK/README.md#battle-load1--retained-fight-startup-report). |
| 3 — NEXT | BATTLE-LOAD2 | Optional pre-Fight preparation stage and demand identification; small existing short-step certificate prewarm pilot only if safe. Bounded routing already defers all graphs; do not rewrite legacy graph construction. Preserve baseline; report actual time/bytes/coverage. |
| 4 | NAV-CACHE1 / NAV-QT1 | One shared immutable traversability substrate, initially heavy-profile pilot: exact sampled occupancy, certified swept neighbor links and safe arbitrary endpoint attachment; compare to exact current field; reuse across identical map/profile retries. No all-pairs paths. First read-only diagnostics, then separately gated live refinement reuse. |
| 5 | NAV-PERF2A/B (integrate as needed with 4) | Shared static/dynamic provenance, current overlays and versioning, invalidation and fallback. Required before live consumption where geometry changes; do not build a separate cache. |
| 6 | NAV-REGIONS1 / NAV-TERRAIN1D (aligned with NAV-QT2–4) | Heavy-profile connected regions and portal pilot, using stage 4. Cheap proven reachability or unknown, validated graph routes on demand, exact attachment, existing useful partial approaches/firing-position behavior; start with diagnostic/shadow mode, then independent opt-in live use. Do not duplicate a later quadtree graph; if uniform hierarchy suffices, defer adaptive migration. |
| 7 | MOVE-PROD2 / NAV-PERF1A/B / NAV-PERF3 | Extend shared proofs to measured direct pursuit, route following and refinement corridor/occupancy callers independently; preserve PROD1/4 and exact semantics. Long corridors and blocked queries need different evidence; don't relax short-step limits blindly. |
| 8 | NAV-PERF-REFINEMENT1C / MOVE-PROD3 | Conditional measured stale-entry elimination and exact redundant work, after reprofile. Can advance independently if explicitly approved and justified; don't duplicate 1B. |
| 9 | NAV-QT2/3/4 | Conditional adaptive quadtree nodes, single experimental route backend, connectivity/combat integration; reuse stage 6 rather than rebuilding regional architecture. Only advance if simpler substrate/region pilot insufficient. |
| 10 | NAV-QT5/6/7 | Conditional reuse, localized updates, native terrain migration, scale/acceptance; no retirement of legacy without separate approval. |
| 11 | MOVE-PROD5 / MOVE-PROD6 | Conditional parallel movement only if remaining measured hotspot; consolidate proven independent experiments and presets, default adoption separately authorized. |
| Deferred | NAV-ENGAGEMENT1E–H, STRATEGIC-PURSUIT1, NAV-QT-SEP, WORLD-ACTIVITY1 | Preserve earlier scope and dependencies; measured need or explicit gameplay authorization required. |

### Selective profile preparation and independent controls

- Owner wants tanks to know terrain accessibility before Fight starts. Initial advanced preparation policy: **Restricted / expensive profiles only** (proposed default selection when the experimental preflight is ON; master OFF by default). Start with measured tank and tank-destroyer profiles; include artillery or others if actual traversal constraints and measured demand justify. Do not use a hard-coded tier threshold or unit-name-specific solver. Policy may use existing data-driven capabilities and explicit profile selection. Basic infantry/archers continue existing cheap routing unless selected or measurements justify expansion. No heavy profiles present means no advanced preparation for the pilot. Reinforcements can request bounded preparation or use original. Keep shared short-step proofs independent for all applicable units.
- Profile identity includes exact footprint, slope angle, effective tier/forest/crushing/water/bridge/trench permissions, movement semantics and map/field revision. Share equivalent data across units/factions, not per soldier. Geometry layers may share storage where exact equivalence is proven; different footprints are not automatically equivalent. Do not precompute all origin/destination routes or freeze targets at loading. Static connectivity/portal graph plus legal local links lets route search answer moving goals cheaply.
- Use existing Test Clash Debug → Simulation & Combat → Experimental Movement master for PROD1, PROD4 and future corridor consumers; add a compact **Navigation Preparation / Routing** subsection with an independent master OFF, actual implemented children (preflight, region routing, later backend selection), profile scope (restricted profiles / all demanded profiles / explicit profiles if supported), requested/effective status, prepared profiles, and reset to Original navigation. Master OFF means no experimental preparation, lookup or rebuild; cache retention bounded and explicitly documented, no inactive work. Do not couple navigation enablement to SEP-A.3 or Autonomous Engagement. Preserve each existing setting. No future dummy controls. Pre-Fight controls must be available before loading; live enable may prepare incrementally while Original remains active, or require clearly labeled restart. Route topology/backend switches require restart unless safe handoff proven; only one routing backend and budget active. Shared substrate can remain alive for other enabled consumers; never clear their valid data just because one switch is off.
- Distinguish **certified reachable** (legal graph path with exact attachments), **proven disconnected** (requires a sound over-approximation of possible continuous traversal or another exact disconnection proof), and **unknown** (coarse grid/portal miss, unresolved narrow gap, unsupported profile, stale geometry). Disconnected conservative free-cell components alone do not prove no physical route; never skip a search or blacklist enemy targets on that basis. Use original bounded search for unknown, and validate dynamic obstacles. A goal inside an inaccessible area is not proof no reachable firing position exists. Preserve legal partial approach, current targeting and LOS; no unconditional target dropping, no balance change.
- Cold prep budget and memory cap, true progress, warm retry reuse, cancellation, map edit and revision invalidation; report cost even if pre-Fight. Do not repeat earlier 60-second startup regression. First owner checks: same mountain/rock preset with few tanks and ~2k soldiers, then representative ~5k; matched F6/F7, load time/memory, heavy refinement starts/solves/expiries/pops, queue waits, route quality/time to movement, profile/region hits/unknowns/fallbacks, proof correctness and dynamic changes. Flat infantry-only scenario should not pay for advanced heavy layers. No measured speedup guarantee. Owner acceptance and separate authorization per stage.

Detailed owners: [NAV-RESPONSIVENESS1 sections 8–9](plans/Navigation/NAV-RESPONSIVENESS1.md) (live movement, routes, engagement), [BATTLE-LOAD roadmap](plans/Battle/BATTLE-LOAD-ROADMAP.md) (preparation/cache lifecycle), [NAV-TERRAIN1](plans/Navigation/NAV-TERRAIN1.md) (authoritative terrain), [performance.md](performance.md) (existing targeting settings), [STRATEGIC-PURSUIT1](plans/Navigation/STRATEGIC-PURSUIT1-SKELETAL-ROADMAP.md) (future shared-brain concept). Existing conditional tick-based scheduling, separation/crowd and pursuit investigations below remain available only when measured need warrants them. Do not conflate NAV-RESPONSIVENESS1D with NAV-ENGAGEMENT1D.

### NAV-CACHE1 extension — precompute once, reuse across the army

Owner wants predictable permanent terrain calculations moved to map loading/deployment/pre-Fight preparation rather than repeated during combat. A modest measured startup cost may be acceptable for lower live CPU, but do not recreate the reported ~60-second Fight delay on 768 maps.

- **Static preparation:** compile authored height/slope, exact blocker provenance, bridge/trench openings, boundaries and static spatial indexes once per finalized map revision. Reuse existing authoritative field and graph machinery. During deployment or pre-Fight, identify required distinct ground movement profiles (actual footprint, tier, slope, forest/water/bridge permissions and other relevant field semantics; not merely unit type or faction). Prepare only demanded profiles, with restricted/expensive profiles first under the selective policy above; stage additional profiles for reinforcements. Aircraft remain separate. Reuse compatible graphs and immutable data across same-map retries and roster changes; never reuse battle-local damaged state, followers or pending requests.
- **Occupancy and edges:** investigate a compact map-aligned lattice or tiled/sparse shared proof cache of exact node clearance and validated neighbouring swept links. A free cell centre does not prove a whole cell or a diagonal is clear. Store exact position/profile/field semantics; conservative full-footprint clearance certificates may cover more positions only with mathematical proof. Cache both matching positive and negative results, including failed edges, not failed target engagements. Start with measured hot tiles/profiles; prewarm predictable tiles in the existing loading stages, use bounded lazy fallback for cold tiles. Do not precompute all origin/destination routes. Actual route requests remain on demand.
- **Refinement integration:** current request-relative lattice origins differ. Do not silently snap starts/goals or declare approximate keys equivalent. Compare a canonical lattice with exact attachment of arbitrary starts/goals and off-grid bridge portals, retaining original bounded refinement as fallback for narrow passages or uncertain results. Alternatively use conservative clearance certificates or exact matching on the existing lattice if more appropriate. Treat any search topology change as a gameplay-sensitive experiment; prove legal swept segments and preserve useful route completion, stopping rules and 1D partial semantics. Do not equate graph miss with unreachable target. Direct approach and movement clipping may reuse static proofs only if the entire actual swept footprint is covered; dynamic checks and authoritative collision remain.
- **Dynamic state:** immutable terrain is not the same as immutable battle field. Destructible structures, building husks, forest crushing, and enabled navigation wrecks can alter permissions. Unit wreck collision currently defaults off; do not assume every obstacle is permanent. Maintain exact dynamic overlay and revision-aware validation; removals may reopen formerly blocked connections, additions may block old ones. Static cache must exclude mutable blockers or version them correctly. Where separation cannot be proven, use the existing full-field exact path. Do not discard all valid static work on unrelated dynamic changes. NAV-PERF2A/B owns this lifecycle, not another parallel system.
- **Budgets:** quantify cold preparation time, warmed retry time, memory and reuse before choosing grid resolution or extent. Illustrative two bytes/cell/profile at 1-unit pitch on 1024 map = 2 MiB/profile (0.5-unit pitch = 8 MiB/profile), excluding metadata, scratch, indexes, overlays, and proofs; actual representation is open. Use hard configurable memory/work bounds and existing incremental loading progress. No dense fine grid per soldier, all-pairs map routes, unbounded cache, background scene-tree access or additional independent pathfinder. Disk persistence is deferred until justified; in-memory revision-keyed cache first.
- **Correctness and controls:** keep SIM60, exact footprint/slope, bridge and terrain collision, melee behavior, weapon LOS and target priorities. Separate movement clearance from firing visibility. New substantial experimental cache defaults OFF and uses existing simulation settings, effective-setting display and restart semantics. Disabled path bypasses new work and allocations. Do not increase current route budgets to mask cost.
- **Measurement:** extend PERF-CAPTURE2 and BATTLE-LOAD1 for static preparation time, cold/warm cache hit/miss, memory, invalidations, occupancy/edge proof hits, exact fallback and dynamic revalidation counts, refinement CPU/pops/solve rate, movement CPU, queue latency, FPS/1% lows, skipped ticks and time to useful movement. Compare fixed map/seed/army/camera/diagnostic settings and equal duration; test 256/512/768/1024, infantry-heavy flat and mountain maps, narrow bridges, changed map geometry, retry, reinforcements, obstacle addition/removal. Preserve original route success and correctness; do not claim improvement before matched owner tests. Follow minimal validation policy and update status after each authorized pass.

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
