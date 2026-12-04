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

**MOVE-PROD4 · Source Implemented — Awaiting Owner Validation.** An independent default-off child reuses the PROD1 certificate in the Normal serial separation clip for Original and SEP-A.3. Proof preparation and lifetime are shared. Verification budgets and lookup counts are per consumer. Collect matched PROD1-only versus combined captures before advancing the roadmap.

### Ordered implementation and ownership

| Order | Milestone | Scope / gate |
| --- | --- | --- |
| 0 | PERF-CAPTURE2 | Source implemented. Keep raw aggregate counters and consistent capture settings. |
| 1 | NAV-PERF-REFINEMENT1A | Source implemented · awaiting owner captures. Shift+F6 attributes refinement by profile, request detail and goal kind, with bounded exact-repeat observations. Measure before choosing cache representation. |
| 2 | NAV-PERF-REFINEMENT1B/C | 1B source implemented, awaiting owner A/B. Enabled in the shared default resource at the owner's request; switch off for baseline comparison. Exact node clearance reuse is confined to each refinement. 1C stale-entry and hot-loop work remains planned. |
| 3 | BATTLE-LOAD1 / 2 | Startup timing and staged, demand-aware preparation; reuse existing BATTLE-LOAD0 progress UI. Measure cold/warm startup before relocating live work. |
| 4 | NAV-CACHE1 — static preflight | Extend existing immutable terrain/graph cache with reusable exact clearance and neighbour-link data; see design below. This absorbs the proposed NAV-PREFLIGHT1A–D / REFINE2 scope; not separate implementations. |
| 5 | NAV-PERF2A/B | Existing NAV-CACHE1 live dynamic overlay and selective route/queue invalidation scope; establish static/dynamic provenance before using static proofs in a changing battle. Integrate with stage 4 where necessary, no duplicate index or lifecycle. |
| 6 | NAV-PERF1A/B, NAV-PERF3 | Existing movement hot-loop, conservative exact query acceleration, shared slope analysis. Re-evaluate remaining hotspots after shared cache; move independent low-risk fixes earlier only with evidence. |
| 7 | NAV-REGIONS1 / NAV-TERRAIN1D | Conditional coarse regions/portals if long detours and refinement demand persist. Reuse static data; do not assume coarse grid misses prove disconnection. |
| 8 | Strategic pursuit / further engagement | STRATEGIC-PURSUIT1 remains deferred; evaluate route demand and long-range acquisition at intended scale. Resume 1E recovery when owner prioritizes gameplay, then conditional 1F–1H. |

Detailed owners: [NAV-RESPONSIVENESS1 sections 8–9](plans/Navigation/NAV-RESPONSIVENESS1.md) (live movement, routes, engagement), [BATTLE-LOAD roadmap](plans/Battle/BATTLE-LOAD-ROADMAP.md) (preparation/cache lifecycle), [NAV-TERRAIN1](plans/Navigation/NAV-TERRAIN1.md) (authoritative terrain), [performance.md](performance.md) (existing targeting settings), [STRATEGIC-PURSUIT1](plans/Navigation/STRATEGIC-PURSUIT1-SKELETAL-ROADMAP.md) (future shared-brain concept). Existing conditional tick-based scheduling, separation/crowd and pursuit investigations below remain available only when measured need warrants them. Do not conflate NAV-RESPONSIVENESS1D with NAV-ENGAGEMENT1D.

### NAV-CACHE1 extension — precompute once, reuse across the army

Owner wants predictable permanent terrain calculations moved to map loading/deployment/pre-Fight preparation rather than repeated during combat. A modest measured startup cost may be acceptable for lower live CPU, but do not recreate the reported ~60-second Fight delay on 768 maps.

- **Static preparation:** compile authored height/slope, exact blocker provenance, bridge/trench openings, boundaries and static spatial indexes once per finalized map revision. Reuse existing authoritative field and graph machinery. During deployment or pre-Fight, identify required distinct ground movement profiles (actual footprint, tier, slope, forest/water/bridge permissions and other relevant field semantics; not merely unit type or faction). Prepare only participating profiles; stage additional profiles for reinforcements. Aircraft remain separate. Reuse compatible graphs and immutable data across same-map retries and roster changes; never reuse battle-local damaged state, followers or pending requests.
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
