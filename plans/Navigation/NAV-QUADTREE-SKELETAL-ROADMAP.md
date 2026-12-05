# NAV-QUADTREE — Skeletal Roadmap: Adaptive Terrain Navigation

**NAV-QT1 pilot:** Source Implemented — Awaiting Owner Validation. Shares the
[NAV-CACHE1 tiled traversability pilot](../../BENCHMARK/README.md#nav-cache1--nav-qt1--shared-traversability-pilot).
Adaptive subdivision and regional search remain conditional follow-ups.

**Repository:** ben0kay/godot-massive-rts · main  
**Date:** 2026-12-02  
**Status:** Proposal only; subject to multiple owner revisions. No implementation authorized.  
**Scope:** Plan a BAR-inspired adaptive traversability graph as the intended long-term replacement for rectangle-based terrain navigation, carrying forward existing navigation and combat optimizations. Keep existing gameplay and collision semantics. Final migration remains gated on owner acceptance.

**Current sequencing:** The [unified master performance roadmap](../../claude-optimize.md#ordered-implementation-and-ownership) is authoritative (2026-12-04). This file retains its technical scope and IDs. BATTLE-LOAD1/2 source implemented; next NAV-CACHE1/NAV-QT1 selective heavy-profile preparation precede regional routing and PROD2; conditional later quadtree migration reuses the same substrate. No duplicate cache or solver.

The initial NAV-QT1 substrate is the same selective preflight as NAV-CACHE1, not a separate layer. Follow the [current focused pilot specification](../../claude-optimize.md#nav-cache1--nav-qt1--focused-shared-traversability-pilot-next): compact canonical tiled/lattice nodes and validated neighbor edges first, exact oracle, bounded shadow diagnostics, no new route backend. Native terrain migration and adaptive subdivision remain separately gated. NAV-REGIONS1 may use a simple validated grid/portal pilot; only build adaptive leaves if measurements justify them, carrying forward connectivity and cache ownership. No false unreachable result from conservative graph omission.

## 0. Design distinction — BAR reference, Massive RTS auto-battle workload

Owner direction: imitate BAR's useful terrain/navigation architecture, but design for Massive RTS's own predominantly autonomous mass-battle workload and potentially much larger simultaneous armies. BAR is a conventional command-driven RTS with autonomous unit behavior too; Massive RTS must not assume that BAR's usual route-demand patterns, search budgets, update rates, memory choices or performance targets transfer directly.

- **Scale target:** design primarily for approximately 5,000 total simultaneously active soldiers across all factions, subject to hardware and measured performance. Prioritize smooth, responsive battles at this scale rather than engineering around 10,000–25,000 soldiers. Larger battles are optional stretch tests, not requirements or grounds for additional architecture complexity. This is a target, not a proven capacity or a claim about BAR's maximum unit count. Preserve SIM60 and the existing data-oriented, batched simulation/rendering architecture.
- **Autonomous routing demand:** many soldiers independently choose and replace moving enemy targets, advance at battle start and re-engage after kills. A single player-issued route or shared group destination cannot be assumed. Simultaneous initial requests, target churn, route retry storms and rapidly changing firing positions must be explicitly benchmarked.
- **Shared work first:** reuse terrain samples, equivalent movement-profile layers, regional/portal paths, local clearance proofs and validated compatible route segments. Investigate shared route/engagement regions or local flow fields only where actual destinations and movement permissions align. Do not impose one target or formation per army or sacrifice autonomous combat behavior. Preserve per-unit targeting and local steering.
- **Bounded responsive service:** prefer useful legal progress, fair scheduling, request coalescing and throttling of redundant repaths over per-unit full pathfinding. Keep one global workload/memory budget, prevent infantry swarms from starving heavy specialists and prevent a few expensive specialists from monopolizing the queue. Never resolve overload by allowing illegal movement or silently discarding valid orders.
- **Terrain-heavy and water-heavy scenarios:** include rivers, lakes, islands, bridges and steep approaches that concentrate autonomous armies into narrow crossings. Distinguish genuinely unreachable destinations from temporarily congested routes and reachable firing positions. This is a stress-test requirement for existing ground/water mechanics, not an authorization to add naval units or change water traversability.
- **Crowd scale:** avoid rebuilding terrain navigation from moving soldiers. Keep existing optimized separation, bounded neighbor processing and combat scheduling; consider the deferred NAV-QT-SEP experiments only on evidence. Any optional worker pools must share a controlled CPU budget with the rest of the simulation.
- **Acceptance:** compare identical army-heavy battles at progressively increasing counts (1k, 2.5k and 5k total active soldiers; larger counts only as optional stretch tests), including mass battle-start movement, repeated target loss, mixed-footprint bottlenecks, and sustained fights. Track total simulation cost, FPS/1% lows, route latency and starvation, time to useful movement, memory, load time, path legality and skipped ticks. Do not prioritize an isolated pathfinder microbenchmark over real battle performance.

BAR is the architectural reference, not the game design specification. Adopt its principles only where they deliver measurable benefit for Massive RTS; preserve all compatible existing optimization switches and gameplay semantics.

## 1. Motivation and current architecture

The current system works but increasingly relies on bounded refinement for irregular terrain. Source references:
- `WORLD/TERRAIN/SHARED/NaturalSlopeOccupancy.cs`: native steep-triangle mask -> conservative 1-world-unit occupied cells -> merged rectangles; 65,536 cells and 4,096 rectangles per slope profile.
- `WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs`: distinct maximum slope angles compile separate rectangle sets (16,384 combined slope rectangles); authored crossing exceptions and placement validation.
- `WORLD/OBSTACLES/ObstacleField.cs`: exact circle/swept rounded-rectangle queries using a BVH; movement fields filtered by tier and angle. This remains valuable collision infrastructure.
- `GAMEPLAY/NAVIGATION/ObstacleNavigation.cs`: direct approaches, shared routes, footprint-aware visibility/corner graph (256 candidate budget, 2,048 candidate-rectangle limit), bridge portals; over-budget graphs can discard ordinary corners and rely on refinement.
- `GAMEPLAY/NAVIGATION/ObstacleNavigation.Refinement.cs`: request-start-relative 1/0.5-unit lattice, bounded A* (4,096 pops per search, base 512 per update), repeated exact node/edge checks, request-local node memo (1B), optional partial progress.
- [Master performance roadmap](../../claude-optimize.md) owns existing optimization ordering and evidence.

Owner capture: 256 map, 745 initial soldiers, 29.19 s, 136.4 average FPS, SIM60 with zero skipped ticks; 11,838.074 ms cumulative refinement CPU, 1,620,004 pops, 5,238,125 corridor and 2,042,656 overlap queries. Just 13 specialist units account for approximately 98.6% of refinement CPU. A prior 679-unit capture attributed 92.3% of measured search CPU to refinement. Earlier owner reports include route queue saturation, platoons waiting near rivers and tanks pursuing inaccessible mountain infantry. These are signals, not proof that rectangles alone cause stalls; target choice, footprint, goal semantics and congestion matter.

## 2. External reference: Beyond All Reason (BAR)

BAR's Recoil engine uses QTPFS (Quad-Tree Pathfinding System), announced as its default after a major overhaul. It uses adaptive map subdivision, movement definitions shared across compatible units, path sharing/partial paths and isolated search-worker state. Variable-sized nodes cover map areas rather than just obstacle vertices: simple uniform areas can be large, while mixed passability/cost areas subdivide. This is an architectural reference, not a proposal to port Recoil or assume its performance will transfer. Do not copy GPL engine source into this project without explicit licensing review. Implement independently.

- [BAR developer announcement](https://www.beyondallreason.info/microblogs/48)
- [Recoil QTPFS source directory](https://github.com/beyond-all-reason/RecoilEngine/tree/master/rts/Sim/Path/QTPFS)
- [Recoil movement definitions](https://github.com/beyond-all-reason/RecoilEngine/wiki/Move-Definitions)
- [Recoil engine performance notes](https://github.com/beyond-all-reason/RecoilEngine/blob/master/coding-agents/ENGINE_PERFORMANCE.md)
- [Recoil path search limits and incomplete-path refresh](https://recoilengine.org/changelogs/changelog-105-2314/)

### 2A. Source-backed BAR terrain and navigation architecture — imitation target

Owner direction: closely imitate the architectural principles of BAR/Recoil, not just its tree shape. This comparison is based on the named Recoil master source files inspected 2026-12-02 and published engine notes; master is a moving reference, not a guarantee of the precise engine build running in BAR. Implement independently in C# and preserve Massive RTS gameplay.

| Layer | Recoil / BAR reference | Massive RTS now | Target adaptation |
| --- | --- | --- | --- |
| Terrain data | ReadMap maintains height, derived slope, normals and terrain-type arrays | TerrainHeightField holds elevation and triangle slope queries; WorldPaint holds gameplay coverage | Retain heightfield; compile canonical shared slope, terrain type, water/crossing and blocker data from finalized map. Stop duplicating mountain geometry for every angle in final backend. |
| Movement definition | MoveDef includes pathType, footprint dimensions, slope ceiling/modifier, depth and crushing strength | UnitStats footprint radius, tier, MaximumSlopeDegrees and existing terrain/forest rules | Derive shared navigation profile identity from actual movement permissions and footprint, not combat archetype or faction. Preserve authored values; do not adopt BAR's balance. |
| Terrain passability/cost | MoveMath samples terrain type/height/slope; GroundMoveMath gives zero mobility for forbidden slope/depth, otherwise computes a speed modifier | Slope mask to rectangles; terrain slowdowns applied during movement | Separate impassable terrain from slow terrain in native map-aligned data. Preserve current slowdown formulas, with optional measured cost-aware routing; no new amphibious rules or universal water-height assumption. |
| Adaptive map layers | NodeLayer holds speed samples/bins; PathManager indexes layers by pathType | ObstacleField caches tier/angle rectangle filters; graph built for unit type/footprint | Build reusable profile-specific adaptive leaf layers over one terrain substrate; allocate only needed compatible profiles. |
| Subdivision | QTNode::UpdateMoveCost examines speed bins, closed squares and split conditions | Rectangle compiler merges blocked cells; corner graph truncates/falls back at complexity limits | Keep large homogeneous regions; split around mixed passability or significant movement-cost variation. Never treat partially obstructed leaf as universally clear. Bound memory and provide safe fine resolution. |
| Graph links | Node neighbor relationships and edge transition points, PathSearch iterates neighbors | All-pairs candidate corner visibility graph and bridge portals | Sparse adjacency/validated portals across shared edges of different-sized leaves; exact footprint-aware crossings and arbitrary endpoint attachment. No all-pairs rectangle corner matrix. |
| Direct movement | Raw move threshold can avoid extremely slow as well as forbidden squares | CanApproach, corridor proofs, stop ranges | Keep cheap direct path fast path, adapt proof reuse; optional cost-aware shortcut threshold only if approved and benchmarked. |
| Sharing | Full and partial shared path maps and partial-search hashes | Shared route reuse by source sector/type and validated entry/finish; request-local refinement memo | Extend existing toggle to compatible profile/node/goal region sharing, validated joins, suffixes and partial repairs; cache clearance independently of specific unit start where safe. |
| Changed terrain/obstacles | Map-damage tracking, incremental NodeLayer updates, neighbor cache refresh; damaged-path repair | Field replacement / graph rebuilding on forest or wreck updates | Dirty tiles/leaves, selective portal rebuild, revision-aware route repair and dynamic collision; no whole map rebuild for isolated edits. |
| Bounded work/repath | Search limits, progress-check/repath cooldowns, incomplete path refresh controls | Route budget, retries, independent scheduling, optional partial approach | Keep one budget and migrate optimizations; measured cooldowns/fairness and incomplete-path recovery; no direct copy of Recoil frame constants. |
| Worker execution | SearchThreadData per worker; isolated search state | Reviewed C# router bounded in simulation scheduling | Optional immutable snapshot worker search after single-backend profiling; deterministic result admission and stale-version rejection. Preserve SIM60, not Recoil's 30 Hz. |
| Debugging | Debug path visualization and pending changed-region visibility | Selected-unit restricted-cell shading, route status, PERF-CAPTURE2 | Profile-specific passability/cost/leaf/portal overlays, dirty tiles, active backend, shared hits, queue wait, frame times; dormant when disabled. |

**BAR-style terrain pipeline to aim for:** map height + derived slope + terrain types -> movement profile evaluates legal terrain and speed -> reusable adaptive navigation layer -> neighbor/portal search and shared paths -> movement controller and exact local collision.

**Current Massive RTS pipeline:** heightfield -> separate thresholded steep cell masks -> merged slope rectangles -> profile-filtered BVH -> rectangle corner visibility graph or repeated request-local refinement -> existing follower and collision.

This is the key migration: make traversable terrain and movement profiles the primary navigation substrate. A quadtree still uses rectangular/square *regions* internally, but those describe searchable map areas, not merged blocking rectangles or their corners. Retain exact physical structure geometry where appropriate. Do not introduce a separate map format or modify authored terrain/units merely to match BAR.

Recoil references inspected (file paths and selected symbols are stable investigation starting points, not copied implementation):
- [ReadMap.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Map/ReadMap.h): GetSlopeMapSynced, GetTypeMapSynced, UpdateHeightMapSynced.
- [MoveDefHandler.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/MoveDefHandler.h): MoveDef, pathType, footprint, slope/depth and crush fields.
- [MoveMath.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/MoveMath/MoveMath.cpp) and [GroundMoveMath.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/MoveMath/GroundMoveMath.cpp): terrain sampling and movement speed/passability.
- [NodeLayer.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Path/QTPFS/NodeLayer.cpp): speed bins and incremental update; [Node.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Path/QTPFS/Node.cpp): UpdateMoveCost and GetNeighborEdgeTransitionPoint.
- [PathManager.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Path/QTPFS/PathManager.h) and [PathManager.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Path/QTPFS/PathManager.cpp): node layers, dirty-map tracking, full/partial path maps, thread scratch and incremental neighbor updates.
- [PathSearch.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Path/QTPFS/PathSearch.h): IterateNodeNeighbors, SharedFinalize, partial search and smoothing.
- [BAR November 23, 2023 announcement](https://www.beyondallreason.info/microblogs/48); [Recoil 105-2314 pathfinding controls](https://recoilengine.org/changelogs/changelog-105-2314/); [105-2590 movement changes](https://recoilengine.org/changelogs/changelog-105-2590/): QTPFS can prefer shortest or speed-weighted paths; directional slope pathing is not supported by QTPFS in that release; actual movement can still be directional. Do not promise directional path costs just because movement slows differently.
- [BAR damaged-path repair update](https://www.beyondallreason.info/microblogs/116); [Recoil performance notes](https://github.com/beyond-all-reason/RecoilEngine/blob/master/coding-agents/ENGINE_PERFORMANCE.md): worker-state separation.

Imitation priorities: (1) native terrain samples and effective movement profiles, (2) adaptive leaf/neighbor topology, (3) shared full/partial routing and one budget, (4) localized updates and path repair, (5) optional parallelism last. BAR also tunes path quality, memory and responsiveness; neither its FPS nor exact behavior is guaranteed to transfer. Keep the existing legacy baseline until the owner accepts equivalent legality and improved performance. Do not import Recoil's engine architecture, game balance, simulation frequency, network model, or implementation code.

## 3. Architecture comparison

| Aspect | Existing rectangle/corner router | Uniform map-aligned grid | Adaptive quadtree / hybrid |
| --- | --- | --- | --- |
| Representation | Exact obstacle rectangles + sampled exterior points | Fixed-size traversability cells and validated links | Variable-size traversable leaves and validated neighbor portals |
| Open fields | Excellent direct movement; sparse graph | Many cells unless direct shortcuts/hierarchy | Large uniform leaves; direct shortcut retained |
| Irregular mountains | Many boundary corners; graph caps can trigger fallback | No corner explosion but potentially many expansions | Split around relevant boundaries/cost changes; fewer nodes in simple areas |
| Footprint/slope | Exact filtered field and per-angle masks | Shared slope samples + profile clearance and edges | Same underlying data, adaptive profile layers |
| Reachability | Search results may be inconclusive | Component labels possible | Coarse connectivity / portals possible; uncertainty requires fallback |
| Long paths | Visibility graph or bounded fine refinement | Grid A* may expand many cells | Neighbor graph A* over large regions, local refinement |
| Sharing | Existing routes/proofs, local memo | Canonical nodes/edges reusable | Shared regions, portals, route suffixes |
| Runtime updates | Field rebuild/invalidation | Dirty tiles and links | Dirty leaves/portals; more bookkeeping |
| Cost | Existing BVH and graph costs, limited candidate count | Simpler implementation, memory grows with area and profiles | More complex build, adjacency, smoothing, update and debugging |
| Failure cases | Over-budget graphs, refinement exhaustion | Narrow gaps, diagonal corner cutting, discretization | Fragmented terrain can approach fine-grid size; coarse portals can miss legal routes |
| Suitability | Keep as baseline and exact collision oracle | Good foundational experiment | Promising long-term option; benchmark before committing |

Expected benefits: reduce repeated static geometry work and fine searches; lower queue demand; allow predictable large-map routing; share traversable regions among units with equivalent capabilities. Trade-offs: startup/memory, dynamic updates, boundary conservatism, profile proliferation, path quality, implementation risk. Multithreading is not a prerequisite and does not fix search complexity.

## 4. Proposed architecture (not finalized)

Finalized heightfield + authored paint -> shared immutable terrain samples and blocker provenance -> footprint/angle/tier-aware occupancy and validated clearance/neighbor links -> adaptive traversable leaf graph and legal portals -> bounded route search/cache -> existing follower/steering and exact swept collision.

- XZ simulation remains continuous; nodes are compact data, not Godot Node3D objects. No per-soldier graph or NavigationAgent3D. Keep direct approach for open terrain.
- Retain authored MaximumSlopeDegrees and all size/tier restrictions. Share only identical effective movement permissions; footprint matters even at identical angle. Avoid quantizing unit limits or enlarging passages without approval.
- Grid/leaf centers alone do not establish clearance; certify entire usable corridor or validate exact swept segments. Attach arbitrary starts and goals safely, preserve bridge/ramp portals and fine fallback for unresolved narrow passages. A coarse graph miss is not proof of impossibility.
- Separate permanent terrain from dynamic blockers (structures, crushed forests, enabled wrecks); exact overlay and revision-aware revalidation. Do not bake moving soldiers into the static graph. Preserve local crowd/separation.
- Keep water, rock, walls, buildings, forest and trench semantics, slope speed penalties, placement/knockback/trample, aircraft and weapon LOS. Existing BVH remains the transitional authority while the planner is compared; the intended final state replaces natural terrain rectangle compilation and rectangle-derived route generation with native terrain occupancy, clearance and adaptive traversal queries. Physical structure geometry may remain rectangular for exact collision, without driving the pathfinder. Any replacement must preserve exact current cell-union blocking or explicitly approved gameplay changes; never silently drop cells/obstacles.
- Target location is not necessarily a movement goal: tanks may engage mountain infantry from reachable firing positions. Integrate with NAV-ENGAGEMENT, do not conflate reachability with weapon visibility or override target priorities.
- Master experimental backend selector (Legacy Rectangles / Experimental Adaptive Navigation), legacy default until owner acceptance, restart-required; exactly one backend active, inactive path incurs no build/work (see 4A). Preserve save compatibility and map/global slope toggles.
- Preparation: reuse existing BATTLE-LOAD stages and NAV-CACHE1 lifecycle, prepare participating profiles lazily where useful, reuse immutable same-map data across retries, keep battle-local state fresh. Bound memory, load time, searches and queues. No all-pairs routes. At 1-unit pitch, a 1024-square map has 1,048,576 cells, 1 MiB per byte/cell/profile (0.5 pitch quadruples this); excludes graph, proofs, dynamic overlays and scratch memory.

## 4A. Backend isolation and FPS-first controls (owner requirement, 2026-12-02)

The purpose is to improve FPS and navigation responsiveness, not to stack another router on the existing optimizations. Select **one route-generation backend per battle**: Legacy Rectangle or Experimental Quadtree. Use a common movement/route-result contract, not two live routing instances. No implementation authorized by this amendment.

### Source-verified switch inventory

Defaults below are from `GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` and `BENCHMARK/UI/BenchmarkPanel.cs` on main, not a claim about the owner's current session. `SimulationSettings.cs` defines the resource and effective engagement prerequisites. Inspect live source again before implementation.

| Existing switch | Current default | Quadtree policy |
| --- | --- | --- |
| EnableBoundedTerrainNavigation | ON | Superseded by backend selection for quadtree; legacy-only switch during transition, retire with legacy after approval |
| EnableNaturalSlopeMovement | ON | Preserve gameplay semantics and map-level opt-in; do not disable slopes for speed |
| EnableIndependentRouteScheduling | OFF | Adapt the scheduling optimization to prioritize ordinary and detailed quadtree work within one shared budget; preserve the on/off comparison, not the old queue implementation |
| EnableSharedRouteReuse | ON | Preserve as independently switchable backend-compatible route reuse; no legacy route index alongside it |
| EnableRefinementNodeClearanceReuse | ON | Adapt the proven optimization intent to reuse profile/version-aware exact node clearance and compatible edge proofs in quadtree/local refinement; preserve independent on/off control where there is optional work to compare; never allocate the old memo alongside the new one |
| ExactTerrainRectangleLimit | 192 | Transitional rectangle compiler only; replace with measured quadtree memory/work limits as terrain sources migrate, never use a low rectangle cap to restrict final quadtree routes |
| Reuse corridor checks | ON (panel) | Adapt to quadtree-compatible exact corridor/clearance proofs; preserve the switch, no duplicate proof cache |
| Reuse route waypoints | ON (panel) | Preserve the switch and adapt follower/waypoint verification to new route results |
| EnableAutonomousEngagement / EnableWeaponAwareApproaches | OFF / OFF | Orthogonal combat switches; quadtree must work with both off and with supported combinations on |
| Engagement decision scheduling, firing-position cache, stagger, fast paths, current-shot/arc prediction, alternative positions, partial approaches | OFF (resource) | Preserve independently switchable engagement features and prerequisites; no duplicate planner or implicit activation |
| EngagementDecisionFrequency | 2 Hz (resource) | Preserve if effective; do not silently change decision cadence |
| Engagement diagnostics / sample obstacle queries / movement profiling | OFF (resource/panel) | Optional instrumentation; no forced expensive diagnostics or per-unit debug overlays |

Other BenchmarkPanel optimizations (long-range target throttling, pursuit query cap/pruning, target variety, allied yielding, melee sidestep/hold and footprint-weighted separation) remain independent; do not alter their existing settings or gameplay behavior to make the new backend appear faster.

### Required dispatch and lifecycle

- Resolve the backend once at battle setup/restart. Inspect both `BENCHMARK/BenchmarkArena.AutoBattlerPlaytest.cs::RebuildBattleNavigation` and `BENCHMARK/RTS/CommandSandbox.cs` / `GAMEPLAY/SIMULATION/COMMANDS/CommandMovement.cs`, including startup preparation and forest/wreck rebuild paths. Existing slope/paint rules can force bounded legacy routing even when the legacy checkbox is off. With quadtree selected, those rules must require safe traversal, **not instantiate the legacy corner router**.
- In legacy mode: no quadtree nodes, profile grids, cache allocation, queue, workers, traversal or dirty-tile update work. Preserve current behavior and stored legacy settings.
- In pure quadtree mode: no legacy visibility graph construction, all-pairs edge matrix, request-relative refinement loop, legacy queue admission/retries, legacy route-cache population or node memo. Existing exact obstacle BVH is collision authority initially, not a second pathfinder. A local fine search may belong to the quadtree backend, sharing its one work budget and canonical substrate.
- Remove implicit automatic legacy-route fallback from the experimental comparison. If a safe route is unresolved, return an explicit inconclusive/partial outcome (where supported), do not cross blocked terrain. A separately approved, opt-in bounded fallback may be investigated later; it must be lazy, counted, share the single global budget and remain off for pure-backend benchmarks. Legacy backend is always selectable on restart. No silent dual-running or full-map parallel path calculation.
- Reuse NAV-CACHE1 / NAV-PERF2A/B static lifecycle and dynamic invalidation; do not maintain parallel caches for the same evidence or rebuild both graphs on a forest/wreck/structure change. Keep authoritative local movement, collision, slope and separation live.
- Settings UI: backend selector in existing Debug -> Terrain Navigation area (exact placement to be checked), legacy-only controls visibly disabled/N/A when quadtree selected; existing optimization switches remain individually selectable with adapted semantics wherever useful. Preserve stored values when switching back. Show configured and effective backend, forced safety rules, active budgets and fallback status. No new master toggle per implementation pass if the backend selector or existing shared switch suffices.
- Global route budget: bound total graph/leaf search, exact attachment, refinement, retries and smoothing across all ground requests; do not give every subpass an independent full budget. Bound startup memory and preparation, stage work through existing progress UI, no per-unit graph or full-map rebuild per simulation tick. Any optional workers must have their own bounded execution and deterministic admission, not compete unchecked with SIM60.

### Long-term replacement and optimization continuity

Owner clarification: quadtree should eventually **replace rectangle-based terrain navigation**, not be an unrelated alternate system forever. The backend selector exists for safe migration and A/B tests. Preserve the behavior and benefit of existing debug optimization switches by sharing or adapting their implementation rather than discarding years of tuning. Do not require turning all optimizations off to run quadtree, and do not run the legacy machinery in order to provide an optimization.

| Optimization intent | Final quadtree implementation direction |
| --- | --- |
| Direct movement / corridor reuse | Cheap proven-clear direct routes, cache valid swept clearance by movement profile and geometry revision |
| Waypoint reuse | Existing follower and verified waypoint semantics adapted to quadtree portals and smoothed routes |
| Shared route reuse (NAV-RESPONSIVENESS1D) | Compatible shared regional/portal paths and validated route joins, avoiding repeated per-unit searches |
| Node clearance reuse (NAV-PERF-REFINEMENT1B) | Shared canonical clearance evidence plus request-local reuse as measured; no duplicate cache or repeated exact tests solely to mimic legacy |
| Refinement1C | Skip stale priority-queue entries, streamline hot loops and bound local refinement |
| Independent route scheduling | One bounded scheduler, optional prioritization/fairness between long-distance and local work, prevent starvation |
| Static preflight (NAV-CACHE1) | Shared immutable terrain/clearance/node/portal substrate, prepared once per compatible map/profile |
| NAV-PERF2A/B | Dirty-region updates, revision-aware invalidation of affected routes and proofs |
| Engagement, pursuit, targeting, separation optimizations | Same settings and gameplay semantics; consume quadtree reachability/route results where needed |
| PERF-CAPTURE2 and debug controls | Preserve comparable metrics and individual A/B controls; expose effective settings and counters |

Required correctness work (e.g. mandatory clearance checks and node topology) cannot be switched off; only optional optimization work can be toggled. For an optimization made intrinsic/obsolete by the new architecture, document why, show the effective state and obtain owner approval before retiring its toggle. Keep configured values through the transition and do not add duplicate toggles for the same purpose. Compare each adapted optimization's benefit using the same backend and identical battle settings, in addition to comparing the two backends.

Final ownership: native terrain masks and profile-aware adaptive traversable regions drive all ground navigation. Rectangular geometry for buildings/walls or physical collision is not the same as rectangle-based pathfinding and may remain where it is the best representation. Once all natural terrain sources are migrated, no legacy terrain rectangle compiler or rectangle-corner pathfinder work should remain active in quadtree mode. After owner acceptance, remove redundant legacy routing infrastructure and retire only genuinely obsolete controls; preserve useful optimization settings.

### A/B and acceptance

1. Record current legacy settings and a fixed saved battle. Compare legacy with all existing chosen optimizations unchanged vs pure quadtree with identical applicable shared/combat settings. Keep slope, footprints, terrain, speed, roster and camera identical.
2. Compare independently with shared route reuse and compatible corridor/waypoint reuse off/on; compare engagement master off/on and advanced settings separately. Do not silently force optimized engagement or remove gameplay features as a prerequisite.
3. Assert inactive-backend counters and allocations are zero (legacy graph builds, legacy refinement pops, legacy queues/cache entries in pure quadtree; quadtree builds/queries/updates in legacy). Instrument optional fallback independently if ever approved.
4. Measure route queue p95/max wait, time to useful movement, route success/inconclusive, refinement and total navigation CPU, movement CPU, frame-time/1% lows, SIM60 skipped ticks, cold/warm load and memory; compare open plains, river and steep tank maps and larger scales. Inspect exact collision and reachable ranged engagement behavior.
5. If quadtree is slower, has persistent latency spikes or reduces legal route success, keep it experimental/off; investigate and simplify before further migration. Do not compensate by increasing legacy budgets or disabling gameplay. Owner acceptance required for default switch. No speedup guarantee.

## 5. Skeletal milestone sequence (all proposed)

| ID | Milestone | Scope / acceptance gate |
| --- | --- | --- |
| NAV-QT0 | Audit & baseline | Same saved battle, fixed seed, roster, map, settings, camera and speed. Capture exact-query costs, profile demand, graph fallback and route success. Compare simple and fragmented maps. Confirm existing optimization status before proceeding. |
| NAV-QT1 | Shared traversability substrate | Reuse/extend NAV-CACHE1 canonical lattice/proofs and static terrain lifecycle; read-only overlay and correctness comparisons against existing exact field. No change to live routing. |
| NAV-QT2 | Adaptive navigation nodes | Build BAR-inspired movement-profile layers with speed/passability-driven adaptive leaves and validated neighboring portals; debug draw node sizes, blocked/unknown areas, portal widths and profile selection. Compare uniform/hierarchical grid vs quadtree size, construction and connectivity. No live routing by default. |
| NAV-QT3 | Experimental routing backend | Bounded region/leaf A*, legal start/goal attachments, bridge portals, exact-checked smoothing, explicit inconclusive/partial on uncertainty; no implicit legacy fallback; use a single budget and compatible follower/cache interface. Master selector and A/B on static maps. |
| NAV-QT4 | Connectivity & combat integration | Profile-aware reachable regions, access to legal firing positions, route failure semantics, target-recovery integration with NAV-ENGAGEMENT; no false definitive unreachable results. |
| NAV-QT5 | Shared routes & dynamic state | Complete optimization migration: compatible route suffixes/portal paths, node/edge clearance reuse, corridor and waypoint reuse, stale-entry skipping, bounded independent scheduling and selective invalidation using NAV-PERF2A/B. Preserve forest crushing, construction/destruction, reinforcements and exact dynamic collision. Optional localized flow fields only after evidence. |
| NAV-QT6 | Natural slope representation migration | After planner acceptance, migrate natural slope occupancy, then water/rock/dense forest and other natural movement blockers in separate accepted subpasses into native terrain masks/clearance and adaptive navigation. Remove their rectangle compilation and caps from the active backend after equivalent exact movement/placement/overlay queries pass validation. Keep rectangular physical structure shapes where appropriate for collision only; no structure corners as primary route nodes. |
| NAV-QT7 | Scale, optional workers, acceptance | Profile 256/512/768/1024 and 1k/2.5k/5k total active soldiers; larger counts optional. Consider isolated immutable-snapshot worker search only if measured need; deterministic bounded result admission and revision checks. Owner approves quadtree as default, then retire the legacy rectangle-derived navigation graph, queue, refinement and obsolete terrain rectangle compiler/controls in a separate cleanup pass once compatibility and performance are accepted. |

Each phase must be independently approved, playable, reversible and documented. Quadtree is the intended final backend; if it fails A/B acceptance, keep legacy available, investigate and return to the owner before changing direction.

## 6. Relationship to current Claude optimization

[claude-optimize.md](../../claude-optimize.md) remains the authoritative master performance roadmap. This file is the intended future architecture migration, not a second active implementation sequence or an authorization to alter current order.

- Retain PERF-CAPTURE2, completed NAV-PERF-REFINEMENT1B and planned 1C; carry their useful optimization principles (clearance reuse, stale-entry filtering, hot-loop reduction and profiling) into the quadtree backend. Legacy-specific implementations remain only during transition.
- NAV-QT1 is a possible extension of NAV-CACHE1, not a duplicate cache. BATTLE-LOAD1/2 owns staged preparation and timings.
- NAV-QT2/3/4 are a candidate realization of conditional NAV-REGIONS1/NAV-TERRAIN1D; do not implement both independently.
- NAV-PERF2A/B owns static/dynamic lifecycle, NAV-ENGAGEMENT owns firing positions and target recovery. Keep current targeting and separation optimization independent.
- No further rectangle budget increases solely to mask search costs. Keep low-risk current work; decide future corner-graph-specific tuning after measurements. If owner approves this direction, update master ordering and detailed ownership before implementation.

## 7. Owner comparison and acceptance

Use reproducible identical battles (saved preset if available), fixed configuration and paired legacy/new captures, not subjective FPS alone. Include flat infantry/open field, irregular slope tanks vs infantry, armored battle, narrow and wide bridges, river detour, unreachable island, trenches, dense/crushable forest, dynamic structures, retry and reinforcements. Test generated and hand-authored maps.

Record load time (cold/warm), memory/profile/node/portal counts, direct success, graph fallback/refinement CPU and pops, route solves/inconclusive, queue latency/overflow, time to useful movement, shared route hits, movement CPU, FPS/1% lows, SIM60 skipped ticks, legal slope/clearance and weapon behavior. Verify no false passage, clipping, artificial blocked gaps, or new targeting stalls. Measure actual speedup; no FPS or maximum army-size guarantee.

Open decisions for future revisions: grid resolution, maximum leaf sizes/cost variation, clearance representation and exact fallback, number of movement layers, region connectivity proof, dynamic tile updates, worker scheduling and migration order. Begin with proof of benefit and correctness; do not implement or change defaults from this skeletal document alone.

## 8. Deferred BAR-inspired crowd movement and separation investigation (NAV-QT-SEP)

**Status:** Skeletal proposal only; no implementation authorized. Preserve the existing separation algorithms, debug switches and behavior during the quadtree migration. Baseline crowd measurements may be gathered with NAV-QT0 and NAV-QT7, but investigate substantial crowd changes separately after the experimental router is stable and its performance is understood. The master `claude-optimize.md` still owns ordering and existing separation investigations; consolidate any approved follow-up with that work instead of creating parallel systems.

### Architecture comparison

Source review of Recoil master and Massive RTS main, 2026-12-02:

| Aspect | BAR / Recoil | Massive RTS | Investigation direction |
| --- | --- | --- | --- |
| Global pathfinding | QTPFS guides travel through terrain | Rectangle routing, intended quadtree migration | Keep global route search separate from local crowd response |
| Local spatial indexing | QuadField nearby-object queries, reusable thread-local query storage | SeparationSystem counting-sort cell grid with contiguous arrays and forward half-stencil; SpatialGrid for other local queries; HardSeparation has its own occupancy index | Keep cache-friendly pair-once scanning; investigate candidate volume in mixed-footprint crowds, not an automatic rewrite to QuadField |
| Preventive avoidance | GetObstacleAvoidanceDir predicts near-term relative positions and biases desired steering; filters by movement, range, direction and blocking/crush rules | Existing yielding, melee sidestep and movement steering; no equivalent general predictive avoidance established by this review | Test bounded local anticipatory steering as a distinct optional feature |
| Avoidance frequency | Frame + unit ID stagger, retained previous direction, early exit for units that want to stop | Existing SIM60 separation passes and bounded neighbor work | Stagger optional avoidance updates only; retain physical separation and legal terrain checks at existing required cadence |
| Contact response | Footprint, relative mass/speed, push resistance and sliding; some idle allies can be pushed rather than actively avoided | Footprint-weighted and tier-aware corrections, allied yielding, trample rules, optional strong enemy contact, hard mode with bounded yield chains | Preserve current response; investigate only demonstrated pinning, oscillation or throughput issues |
| Parallel work | GroundMoveSystem uses parallel traversal planning, position computation and collision detection phases, with controlled synced updates and event processing | Reviewed separation loop is sequential, pair-once accumulation into both units' correction slots | Optional deterministic parallel detection/accumulation after profiling; no naive parallel writes to shared correction arrays |

Recoil reference files:
- [GroundMoveType.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/GroundMoveType.cpp#L1843): GetObstacleAvoidanceDir, predicted relative positions, distance/direction filters, stagger and mass-weighted steering.
- [GroundMoveType.cpp collision handling](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/GroundMoveType.cpp#L2787): HandleUnitCollisions and CalculatePushVector.
- [QuadField.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Misc/QuadField.h): local broadphase and reusable query buffers. This dynamic spatial index is distinct from QTPFS terrain nodes.
- [GroundMoveSystem.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/Systems/GroundMoveSystem.cpp): staged parallel and sequential movement/collision phases.

Massive RTS source owners: `GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs`, `HardSeparation.cs`, `SpatialGrid.cs`, `MovementSystem.cs`, `MeleeSteering.cs`, current movement/terrain clearance interfaces, benchmark diagnostics and `claude-optimize.md` crowd/obstacle proposals.

### Skeletal follow-up milestones (conditional, separately approved)

| ID | Investigation | Scope / gate |
| --- | --- | --- |
| NAV-QT-SEP0 | Profile and isolate crowd costs | Repeat same preset with stable quadtree and existing separation controls. Attribute grid build, candidate scan, contact correction, terrain clip, steering, hard-mode work, route waits and actual progress. Distinguish terrain-related waiting from blocked movement despite a valid route. |
| NAV-QT-SEP1 | Mixed-footprint broadphase | Current normal separation cell width is driven by maximum footprint (and can grow to stay within grid memory budget). Measure candidates, cap hits and build cost for infantry-only vs mixed infantry/heavy vehicles. If evidence supports it, test smaller cells + bounded large-body index or size-aware layers, conservative cross-layer queries, deduplicated unordered pairs and stable fairness. Preserve existing contiguous arrays and pair-once accumulation wherever possible. Do not assume BAR's QuadField is faster. |
| NAV-QT-SEP2 | Predictive local avoidance | Optional simple velocity-aware steering for units that intend to move, using nearby relevant blockers and their predicted short-horizon positions. Reuse a suitable existing spatial snapshot only if fresh enough; do not build a new expensive index or scan the army for each mover. Bound lookahead, neighbors, steering strength and work per tick. Smooth steering and preserve melee closure, ranged standoff, orders, facing, allied yielding and crushing. Avoidance cannot override terrain or valid contact semantics. Compare against current steering with same physical separation. |
| NAV-QT-SEP3 | Stagger and reuse avoidance | Stable unit-ID/tick scheduling, cached avoidance direction, skip stopped/irrelevant units; immediate bounded reconsideration when a material goal/velocity/obstacle change invalidates the cached result. Tune cadence with matched captures; never stagger away correctness-critical physical overlap resolution, terrain sweeps or combat. Integrate with SEP2 as one optional feature, not a second solver. |
| NAV-QT-SEP4 | Chokepoint/contact response | Only if measured congestion persists: investigate wall-aware push weighting and legal tangent movement, mass/footprint response, directional yielding and short-range local congestion. Reuse existing Claude crowd proposals and hard/normal separation settings. Do not reintroduce previous wall-slide regression or change combat balance without approval. |
| NAV-QT-SEP5 | Optional parallel collision work | Only if separation remains a measured bottleneck: parallelize read-only candidate detection or partitioned correction accumulation; deterministic bounded reduction, stable ordering, exact terrain validation and serial authoritative application where needed. No unsafe concurrent pair writes, duplicated passes, scene-tree access, or unbounded workers competing with pathfinding/SIM60. |
| NAV-QT-SEP6 | Acceptance and cleanup | Keep only changes that improve total CPU/frame time or meaningful crowd throughput at acceptable cost and preserve gameplay. Owner decides defaults and retirement of any redundant switches. |

### Integration and FPS guardrails

- Desired route from quadtree -> optional local avoidance -> existing movement and collision/separation pipeline. This is conceptual, not authorization to reorder current authoritative movement passes. Exact terrain clearance applies to every displacement, including corrective pushes. Moving soldiers do not become static quadtree blockers or trigger a terrain-tree rebuild every tick.
- Do not add a second hard/normal separation solver alongside the existing selected one. Maintain existing tier, footprint, ally/enemy, melee contact, trample and slope restrictions. Preserve the existing master and debug settings.
- New substantial avoidance experiments default OFF with a discoverable independent debug switch; off path has no avoidance index/queue/allocation/update cost. Keep optional broadphase or threading changes independently comparable; do not force them on with quadtree.
- Share a bounded local-neighbor work budget where feasible; avoid stacking a full extra neighbor scan per unit per SIM60 tick. No per-unit Godot NavigationAgent3D/physics bodies. No ORCA/RVO rewrite or movement-speed rebalance assumed.
- Avoidance may cost more than it saves. Do not promise fewer separation passes or reduce them automatically. Compare total movement + avoidance + separation + routing CPU and 1% lows, not merely the isolated separation time. Preserve progress and combat outcome quality.

### Owner validation

Use saved, identical battles with fixed seed, roster, camera, speed and settings. Include open-field opposing infantry, mixed heavy tanks and small soldiers, two-way traffic, a narrow bridge, wall corner/mountain pass, stationary allied archers, melee contact, trample and tier-restricted slopes. Compare existing separation against each independent experiment at representative 1k/2.5k/5k total active soldiers where practical. Record grid build/scan ms, candidates per soldier (including tail), budget hits, overlap count/depth, clipped pushes, throughput (units crossing per second), stationary time despite valid route, time to contact, avoidance CPU and skip/reuse rate, route requests and queue latency, simulation ms/tick, FPS/1% lows and skipped SIM60 ticks. Reject false passage, lost melee contact, jitter, persistent starvation or worse total frame-time tradeoffs. No performance claim until measured.
