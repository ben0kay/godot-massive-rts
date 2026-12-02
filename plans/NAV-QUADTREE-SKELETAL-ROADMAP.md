# NAV-QUADTREE — Skeletal Roadmap: Adaptive Terrain Navigation

**Repository:** ben0kay/godot-massive-rts · main  
**Date:** 2026-12-02  
**Status:** Proposal only; subject to multiple owner revisions. No implementation authorized.  
**Scope:** Investigate a BAR-inspired adaptive traversability graph for massive autonomous ground battles. Keep existing gameplay and collision semantics.

## 1. Motivation and current architecture

The current system works but increasingly relies on bounded refinement for irregular terrain. Source references:
- `WORLD/TERRAIN/SHARED/NaturalSlopeOccupancy.cs`: native steep-triangle mask -> conservative 1-world-unit occupied cells -> merged rectangles; 65,536 cells and 1,024 rectangles per slope profile.
- `WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs`: distinct maximum slope angles compile separate rectangle sets (4,096 combined slope rectangles); authored crossing exceptions and placement validation.
- `WORLD/OBSTACLES/ObstacleField.cs`: exact circle/swept rounded-rectangle queries using a BVH; movement fields filtered by tier and angle. This remains valuable collision infrastructure.
- `GAMEPLAY/NAVIGATION/ObstacleNavigation.cs`: direct approaches, shared routes, footprint-aware visibility/corner graph (256 candidate budget, 2,048 candidate-rectangle limit), bridge portals; over-budget graphs can discard ordinary corners and rely on refinement.
- `GAMEPLAY/NAVIGATION/ObstacleNavigation.Refinement.cs`: request-start-relative 1/0.5-unit lattice, bounded A* (4,096 pops per search, base 512 per update), repeated exact node/edge checks, request-local node memo (1B), optional partial progress.
- [Master performance roadmap](../claude-optimize.md) owns existing optimization ordering and evidence.

Owner capture: 256 map, 745 initial soldiers, 29.19 s, 136.4 average FPS, SIM60 with zero skipped ticks; 11,838.074 ms cumulative refinement CPU, 1,620,004 pops, 5,238,125 corridor and 2,042,656 overlap queries. Just 13 specialist units account for approximately 98.6% of refinement CPU. A prior 679-unit capture attributed 92.3% of measured search CPU to refinement. Earlier owner reports include route queue saturation, platoons waiting near rivers and tanks pursuing inaccessible mountain infantry. These are signals, not proof that rectangles alone cause stalls; target choice, footprint, goal semantics and congestion matter.

## 2. External reference: Beyond All Reason (BAR)

BAR's Recoil engine uses QTPFS (Quad-Tree Pathfinding System), announced as its default after a major overhaul. It uses adaptive map subdivision, movement definitions shared across compatible units, path sharing/partial paths and isolated search-worker state. Variable-sized nodes cover map areas rather than just obstacle vertices: simple uniform areas can be large, while mixed passability/cost areas subdivide. This is an architectural reference, not a proposal to port Recoil or assume its performance will transfer. Do not copy GPL engine source into this project without explicit licensing review. Implement independently.

- [BAR developer announcement](https://www.beyondallreason.info/microblogs/48)
- [Recoil QTPFS source directory](https://github.com/beyond-all-reason/RecoilEngine/tree/master/rts/Sim/Path/QTPFS)
- [Recoil movement definitions](https://github.com/beyond-all-reason/RecoilEngine/wiki/Move-Definitions)
- [Recoil engine performance notes](https://github.com/beyond-all-reason/RecoilEngine/blob/master/coding-agents/ENGINE_PERFORMANCE.md)
- [Recoil path search limits and incomplete-path refresh](https://recoilengine.org/changelogs/changelog-105-2314/)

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
- Keep water, rock, walls, buildings, forest and trench semantics, slope speed penalties, placement/knockback/trample, aircraft and weapon LOS. Existing BVH can remain the authority while a new planner is compared; replacing natural-slope rectangles is a later independent decision, not required for prototype. Any replacement must preserve exact current cell-union blocking or explicitly approved gameplay changes; never silently drop cells/obstacles.
- Target location is not necessarily a movement goal: tanks may engage mountain infantry from reachable firing positions. Integrate with NAV-ENGAGEMENT, do not conflate reachability with weapon visibility or override target priorities.
- Master experimental backend selector (Legacy Rectangles / Experimental Adaptive Navigation), legacy default until owner acceptance, restart-required; exactly one backend active, inactive path incurs no build/work (see 4A). Preserve save compatibility and map/global slope toggles.
- Preparation: reuse existing BATTLE-LOAD stages and NAV-CACHE1 lifecycle, prepare participating profiles lazily where useful, reuse immutable same-map data across retries, keep battle-local state fresh. Bound memory, load time, searches and queues. No all-pairs routes. At 1-unit pitch, a 1024-square map has 1,048,576 cells, 1 MiB per byte/cell/profile (0.5 pitch quadruples this); excludes graph, proofs, dynamic overlays and scratch memory.

## 4A. Backend isolation and FPS-first controls (owner requirement, 2026-12-02)

The purpose is to improve FPS and navigation responsiveness, not to stack another router on the existing optimizations. Select **one route-generation backend per battle**: Legacy Rectangle or Experimental Quadtree. Use a common movement/route-result contract, not two live routing instances. No implementation authorized by this amendment.

### Source-verified switch inventory

Defaults below are from `GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` and `BENCHMARK/UI/BenchmarkPanel.cs` on main, not a claim about the owner's current session. `SimulationSettings.cs` defines the resource and effective engagement prerequisites. Inspect live source again before implementation.

| Existing switch | Current default | Quadtree policy |
| --- | --- | --- |
| EnableBoundedTerrainNavigation | ON | Legacy-only route selection; not a prerequisite for quadtree |
| EnableNaturalSlopeMovement | ON | Preserve gameplay semantics and map-level opt-in; do not disable slopes for speed |
| EnableIndependentRouteScheduling | OFF | Legacy-only ordinary/refinement scheduling; quadtree gets one bounded scheduler, may reuse common scheduler code |
| EnableSharedRouteReuse | ON | Preserve as independently switchable backend-compatible route reuse; no legacy route index alongside it |
| EnableRefinementNodeClearanceReuse | ON | Legacy request-relative refinement only; not required by quadtree, no legacy node memo allocated for pure quadtree |
| ExactTerrainRectangleLimit | 192 | Retain while exact rectangle collision is authoritative; do not mistake it for quadtree node cap |
| Reuse corridor checks | ON (panel) | Shared exact proof reuse only where compatible; keep switch or mark not applicable; no duplicate proof cache |
| Reuse route waypoints | ON (panel) | Compatible follower optimization only; keep switch or mark not applicable |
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
- Settings UI: backend selector in existing Debug -> Terrain Navigation area (exact placement to be checked), legacy-only controls visibly disabled/N/A when quadtree selected, applicable shared and engagement controls remain individually selectable. Preserve stored values when switching back. Show configured and effective backend, forced safety rules, active budgets and fallback status. No new master toggle per implementation pass if the backend selector or existing shared switch suffices.
- Global route budget: bound total graph/leaf search, exact attachment, refinement, retries and smoothing across all ground requests; do not give every subpass an independent full budget. Bound startup memory and preparation, stage work through existing progress UI, no per-unit graph or full-map rebuild per simulation tick. Any optional workers must have their own bounded execution and deterministic admission, not compete unchecked with SIM60.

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
| NAV-QT2 | Adaptive navigation nodes | Build bounded profile-aware quadtree leaves and validated neighboring portals; debug draw node sizes, blocked/unknown areas, portal widths and profile selection. Compare uniform/hierarchical grid vs quadtree size, construction and connectivity. No live routing by default. |
| NAV-QT3 | Experimental routing backend | Bounded region/leaf A*, legal start/goal attachments, bridge portals, exact-checked smoothing, explicit inconclusive/partial on uncertainty; no implicit legacy fallback; use a single budget and compatible follower/cache interface. Master selector and A/B on static maps. |
| NAV-QT4 | Connectivity & combat integration | Profile-aware reachable regions, access to legal firing positions, route failure semantics, target-recovery integration with NAV-ENGAGEMENT; no false definitive unreachable results. |
| NAV-QT5 | Shared routes & dynamic state | Compatible route suffixes/portal paths, selective invalidation/rebuild using NAV-PERF2A/B; preserve forest crushing, construction/destruction, reinforcements, and exact dynamic collision. Optional localized flow fields only after evidence. |
| NAV-QT6 | Natural slope representation migration | If planner A/B and profiling justify it, replace duplicated natural slope rectangle occupancy with a compact shared slope/clearance representation and equivalent exact movement query backend. Validate all collision/placement/overlay consumers; consider water/rock/forest separately. Do not remove structure BVH. |
| NAV-QT7 | Scale, optional workers, acceptance | Profile 256/512/768/1024 and 1k/5k/10k+ where practical. Consider isolated immutable-snapshot worker search only if measured need; deterministic bounded result admission and revision checks. Owner decides default backend and whether to retire legacy code. |

Each phase must be independently approved, playable, reversible and documented. If a simpler canonical grid/hierarchical solution wins the A/B, stop the quadtree branch rather than forcing it.

## 6. Relationship to current Claude optimization

[claude-optimize.md](../claude-optimize.md) remains the authoritative master performance roadmap. This file is a future architecture investigation, not a second active implementation sequence or an authorization to alter current order.

- Retain PERF-CAPTURE2, completed NAV-PERF-REFINEMENT1B and planned 1C where useful; they improve existing baseline/fallback and diagnose search costs.
- NAV-QT1 is a possible extension of NAV-CACHE1, not a duplicate cache. BATTLE-LOAD1/2 owns staged preparation and timings.
- NAV-QT2/3/4 are a candidate realization of conditional NAV-REGIONS1/NAV-TERRAIN1D; do not implement both independently.
- NAV-PERF2A/B owns static/dynamic lifecycle, NAV-ENGAGEMENT owns firing positions and target recovery. Keep current targeting and separation optimization independent.
- No further rectangle budget increases solely to mask search costs. Keep low-risk current work; decide future corner-graph-specific tuning after measurements. If owner approves this direction, update master ordering and detailed ownership before implementation.

## 7. Owner comparison and acceptance

Use reproducible identical battles (saved preset if available), fixed configuration and paired legacy/new captures, not subjective FPS alone. Include flat infantry/open field, irregular slope tanks vs infantry, armored battle, narrow and wide bridges, river detour, unreachable island, trenches, dense/crushable forest, dynamic structures, retry and reinforcements. Test generated and hand-authored maps.

Record load time (cold/warm), memory/profile/node/portal counts, direct success, graph fallback/refinement CPU and pops, route solves/inconclusive, queue latency/overflow, time to useful movement, shared route hits, movement CPU, FPS/1% lows, SIM60 skipped ticks, legal slope/clearance and weapon behavior. Verify no false passage, clipping, artificial blocked gaps, or new targeting stalls. Measure actual speedup; no FPS or maximum army-size guarantee.

Open decisions for future revisions: grid resolution, maximum leaf sizes/cost variation, clearance representation and exact fallback, number of movement layers, region connectivity proof, dynamic tile updates, worker scheduling and migration order. Begin with proof of benefit and correctness; do not implement or change defaults from this skeletal document alone.
