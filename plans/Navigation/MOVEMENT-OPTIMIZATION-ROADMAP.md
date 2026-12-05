# MOVE-PROD — Experimental production movement optimization roadmap

**2026-12-04 · PROD1 and PROD4 source implemented; strong preliminary owner performance evidence, correctness acceptance pending.** All experiments remain optional and default OFF.
Repository: `ben0kay/godot-massive-rts` · main · Godot 4 .NET/C# · SIM60.

**Current sequencing:** The [unified master performance roadmap](../../claude-optimize.md#ordered-implementation-and-ownership) is authoritative (2026-12-04). PROD1/4 and BATTLE-LOAD1/2 retained, QT1 removed, NAV-REGIONS1 source implemented with positive routing evidence. NAV-REGIONS1A met BENCH-MOUNTAIN1 disconnected-pursuit performance objective; broader correctness pending. Next: validation and Claude follow-up, not implementation. Conditional grid A* for expensive reachable detours; MOVE-PROD2 alternative if ordinary corridors dominate. See [latest handoff](MOVEMENT-OPTIMIZATION-HANDOFF.md#resume-snapshot--latest-state-read-first). No quadtree or duplicate cache.

## 1. Direction and scope

The owner wants to experiment directly in Level Editor → Test Clash on actual authored/generated maps, rather than reproduce the full terrain/navigation pipeline in Movement Lab. Preserve the lab and its separation experiments. Primary goal: approximately 5,000 simultaneously active soldiers with smooth, legal movement on representative terrain. 10,000 is optional stress testing, not a production target.

Read the [conversation history and measurements](MOVEMENT-OPTIMIZATION-HANDOFF.md) for why this direction changed. This document is the detailed experimental test/rollout specification under the [master performance roadmap](../../claude-optimize.md), not a competing cache or navigation implementation. Coordinate with existing NAV-CACHE1, NAV-PERF1A/B, NAV-PERF2A/B and NAV-PERF3; reuse their owners and existing field/graph/cache lifetimes. Do not repeat completed work. Prioritize measured independent low-risk improvements after the attribution pass; static/dynamic proof dependencies must be satisfied before enabling cache experiments.

## 2. Required preparation for each authorized milestone

Read AGENTS.md, README.md, CodePreferences.md, endgoal.md and relevant lessons-learned.md and feature documentation. Inspect current source, including:

- GAMEPLAY/SIMULATION/MovementSystem.cs, UnitState and movement-related callers.
- WORLD/OBSTACLES/ObstacleField.cs and its supporting field/profile, terrain, bridge and dynamic obstacle owners.
- GAMEPLAY/NAVIGATION/ObstacleNavigation.cs and partial/refinement files, existing route/corridor/waypoint reuse.
- GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs and .Parallel.cs.
- GAMEPLAY/SIMULATION/CONFIG/SimulationSettings.cs and DefaultSimulationSettings.tres.
- BENCHMARK/BenchmarkArena.cs, BenchmarkArena.Lighting.cs, BenchmarkArena.DetailedCapture.cs, BenchmarkArena.PerformanceCapture.cs, BenchmarkArena.SeparationCapture.cs, BENCHMARK/UI/BenchmarkPanel.cs.
- BENCHMARK/README.md, GAMEPLAY/SIMULATION/README.md, GAMEPLAY/NAVIGATION/README.md, WORLD/OBSTACLES/README.md and the master performance roadmap.
- All other movement and obstacle-query consumers, including FortressWaves and command-driven movement, as relevant.

Verify the actual code and source ownership. The list is a starting point, not a claim all dependencies have been audited. Current observations: MovementSystem obtains a unit-specific movement field and calls ClipMove; obstacle fields have tier/slope-aware profiles. LabMovement is only a batch goal-to-proposal implementation, LabTerrain has simple swept rectangles and slope regions, and LabNavigation currently offers Direct. Production has much more complex state and legality checks.

## 3. Experimental controls — required throughout

Put the controls in the owner's **actual** visible Test Clash menu: **Debug → Simulation & Combat → Experimental Movement**, near Physical Separation and Autonomous Engagement. The existing Test Clash entry is AddClashLightingDebug in BenchmarkArena.Lighting.cs. Do not repeat SEP-PRODUCTION1's original mistake of adding controls only to the hidden benchmark panel.

- Add a visible **Enable Movement Experiments** master switch (default OFF) and **Open-space clearance (PROD1)** independent toggle (default OFF). Original / Reset to Original clears experimental options, not separation or engagement. Master OFF suspends all experimental work and preserves selected child preferences; show requested/effective state. A master ON with no child enabled still uses Original. Original remains permanent; no dummy future controls.
- In the same PROD1 task, tidy the actual Test Clash debug panel with existing collapsible section helpers and compact scrollable layout. Group Experimental Movement, Physical Separation, Autonomous Engagement, existing Terrain Navigation and Combat/Targeting controls under Simulation & Combat; keep lighting/environment and rendering/effects separate, move capture/selected-unit diagnostics into Diagnostics & Profiling where appropriate. Only relocate real controls; preserve visibility, bindings, defaults, shortcuts, restart semantics, and shared state. No duplicate UI or gameplay refactor. Show obvious expand/collapse affordances and active status even when subsections are collapsed where practical.
- Add one independently selectable control per implemented compatible optimization. Alternative algorithms for the same operation use a mutually exclusive selector. Explicitly show prerequisite dependencies and prevent incompatible combinations. Do not offer nonfunctional future options or an All Experimental preset before compatibility is established.
- Maintain one authoritative battle-owned requested/active configuration, with relevant defaults in existing SimulationSettings or the appropriate owner. Avoid duplicate independent UI state or unrelated settings frameworks. Keep existing modes and saves compatible.
- Apply requests at a safe simulation tick boundary; never switch while jobs or authoritative writes are in flight. Preserve unit state, targets, orders, routes, health and positions. Turning off cannot undo already accepted motion. For cache-dependent experiments, show Pending / Preparing / Active / Fallback / Error and continue using the safe baseline until ready. If hot activation cannot safely be supported, document the specific restart requirement rather than pretend it is live.
- Inactive variants do no query, dispatch, buffer clearing, background cache build or per-unit diagnostic work. Bound memory and preparation; dispose or retire unused resources safely. Avoid per-unit nodes, tasks or per-pair allocations.
- Keep separation backend and worker count, and engagement preset, independent. Original movement must work with Original separation or SEP-A.3. Optimized 2 Hz is a restart-applied engagement preset; do not change that system here.
- Other modes remain on their existing defaults. Audit common call paths; do not silently activate an experiment in Campaign, Skirmishes or Fortress Defense.

## 2026-12-04 — Owner deep capture and revised priority

PERF-MOVEMENT-DEEP1, 256 map seed 12345, 1,495 → 914 soldiers, 1,138 ticks in 18.96 s, 102.5 FPS, SIM60 zero skipped, camera 42.0 → 79.6, Original movement, SEP-A.3/4, Legacy engagement (master OFF), walker pass-over ON. Tick CPU 9.427 ms; movement 5.953, separation 1.835 (apply/clearance 1.392, scan .245), queued routing .591. Sampled movement steering 2.475 (nested direct approach 1.409, detour/following .864), clipping 1.403, range .720, slope .276, profile .172 ms/tick. Estimated phase sum exceeds measured movement by .566 ms/tick; deep profiling overhead unisolated. No matched standard capture or 4k deep run yet. Do not treat these as precise normal-game costs.

- Voluntary clip 1,178,556 calls; 18,387 samples, 12.8 average BVH nodes, only 44 exact leaf tests and zero sampled blocked returns. At least 99.76% of sampled requests needed no exact leaf test.
- Separation clip 989,738 calls; 15,416 samples, 13.5 average nodes, 127 leaf tests; 15,314 clear (99.34%). Deep estimated movement/separation clip costs 1.473/1.300 ms/tick; these overlap parent timings. Broadphase traversal on clear steps is a promising target, not proven avoidable by any specific certificate.
- Direct pursuit corridor 712,433 calls, estimated 1.442 ms/tick; route-following corridor 399,637, .811; sampled blocked returns 5,770/11,222 and 3,312/6,356. Long corridors require different proof coverage from short clips.
- Geometry before profile filtering: 628 natural slope, 280 dense forest, 52 water, 30 rock rectangles; no live field refresh. Sampled leaf tests by source: slopes 7,120, rocks 5,347, forest 1,655, water 71; not CPU attribution. 2,584,016 profile lookups, 2,532,158 consecutive same-field/profile; small measured phase, no new cache justified alone. Observed exact clip repeats near zero with lossy 1/64 sampling; not proof of no repeats. Basic infantry dominates aggregate movement; refinement 950/963 solved, not proof all navigation problems solved.
- Proceed with bounded, reversible MOVE-PROD1 as the next experiment on this evidence. Keep Legacy engagement OFF for first A/B; engagement and separation remain independent. Obtain matched Shift+F6 off/on captures and optional Shift+F7 evidence, especially on the earlier ~4,039-unit preset, before accepting performance or advancing. Do not require a full quadtree or full-map cache before testing a small safe proof.

## 2026-12-04 — PROD1 owner A/B evidence and next gate

Four captures on 256 map seed 12345, identical 2,018 starting roster, camera 116.8 fixed, speed 1x, Legacy engagement OFF, SEP-A.3/4, Normal one pass/budget 32. No skipped ticks, no live field refreshes; verification OFF in all four. Capture duration/population and route workload vary.

| Metric | F6 Original | F6 PROD1 | F7 Original | F7 PROD1 |
| --- | ---: | ---: | ---: | ---: |
| Ticks | 1267 | 1236 | 1199 | 1195 |
| Ending count | 1430 | 1442 | 1480 | 1423 |
| Avg FPS | 40.2 | 45.0 | 31.2 | 44.6 |
| 1% low FPS | 17.5 | 22.9 | 12.4 | 17.9 |
| Tick CPU ms | 11.300 | 10.316 | 12.304 | 10.875 |
| Movement ms/tick | 6.947 | 5.722 | 7.834 | 6.396 |
| Separation ms/tick | 1.994 | 2.116 | 2.099 | 2.094 |
| Separation application ms/tick | 1.414 | 1.536 | 1.520 | 1.515 |
| Queued route work ms/tick | 1.490 | 1.815 | 1.337 | 1.628 |
| Walker pass-over | ON | OFF | ON | ON |

F6 movement -17.6%, tick -8.7%, FPS +11.9% observed; not controlled for walker pass-over. F7 movement -18.4%, tick -11.6%, sampled voluntary clip phase 1.986 → .592 ms/tick (-70.2%); steering 3.096 → 3.025, slope .420 → .412. F7 voluntary clip query mean nodes 11.8 → .7, estimated query CPU 2.109 → .440 ms/tick; query timings nested, not additive to phase savings. F7 measurement overhead unisolated and estimated phase residual negative in both. Strong evidence for the targeted shortcut, not a guaranteed overall gain or correctness acceptance.

PROD1 F6 certified 1,696,079/1,802,332 (94.1%), F7 1,684,252/1,779,807 (94.6%), all reported fallback due occupied tiles; F7 lookup .203 estimated ms/tick, 10 fields, 665,640-byte proof array payload. Both captures started ready: zero builds inside capture is not zero preparation cost. Original reports zero proof arrays and attempts. All verification comparisons 0, mismatches 0: no runtime equivalence test yet. No dynamic invalidation observed. Keep optional and default OFF; owner still needs bounded verification, near-obstacle/dynamic checks, matched F6 walker settings and larger-map/army validation.

Remaining target: F7 PROD1 separation clip 1,095,981 requests, 17,120 samples, 17,012 clear (99.37%), mean 12.8 nodes, estimated 1.378 ms/tick (nested in 1.515 application), pair scan .288. Direct pursuit corridor estimated 2.364 ms/tick, refinement corridor 1.355, route-following .294; many blocked, not equivalent to short-step proof workload. Prioritize PROD4 normal correction clearance using the existing certificate before wider corridor/steering work. No separate separation grid or solver. Owner requests next Codex plan; code remains separately authorized through that prompt. Preliminary performance evidence suffices to plan an independent OFF-by-default PROD4, but first audit proof correctness/lifecycle and perform bounded exact parity checks for PROD1 and PROD4; if unsafe or dependencies missing, stop and report blocker, do not bypass. No final acceptance or default change.

## 4. Ordered milestones

Implement one explicitly authorized milestone at a time. The owner tests each, records the results, then chooses keep/refine/retire before the next. Never turn experimental movement on by default based on build success.

| ID | Scope | Gate |
| --- | --- | --- |
| MOVE-PROD0 | Experimental foundation and detailed movement attribution | Source Implemented — Awaiting Owner Validation |
| MOVE-PROD1 | Voluntary short-step clearance fast path + debug panel organization | Source implemented; promising owner A/B; correctness acceptance pending |
| MOVE-PROD2 | Shared traversability/clearance proofs | Conditional after connectivity-first results; reuse appropriate existing proof ownership |
| MOVE-PROD3 | Redundant query elimination | Measured repeat rate and exact semantic equivalence |
| MOVE-PROD4 | Separation correction clearance reuse | Source implemented; strong preliminary owner results; correctness pending |
| MOVE-PROD5 | Bounded parallel movement proposals / read-only queries | Thread-safety audit and remaining CPU evidence |
| MOVE-PROD6 | Consolidate owner-accepted combination | Matched whole-game results; separate approval for defaults |

Revised execution priority is maintained exclusively in the unified master roadmap linked above. PROD1/4 retained; NAV-REGIONS1A source implemented after positive NAV-REGIONS1 evidence. PROD2/3/5/6 and other optimizations conditional on measured need; no separate cache prerequisite.

### MOVE-PROD0 — Experimental movement foundation and performance attribution

**Source Implemented — Awaiting Owner Validation.** Open **Level Editor → Test Clash → Debug → Simulation & Combat → Experimental Movement**. The original recorder and backend remain available. The current Test Clash panel exposes capture buttons under Diagnostics & Profiling.

- **Shift+F6** starts/stops the standard **PERF-CAPTURE2** report. The existing metrics and clipboard workflow are preserved.
- **Shift+F7** starts/stops **PERF-MOVEMENT-DEEP1**, which includes the standard context and adds voluntary movement phase/role attribution, query caller and traversal samples, obstacle source counts, bounded exact-repeat observations and separation acceptance counts.
- One recording owns the shared profiler at a time. The shortcut that started it stops it, removes the timing override and copies the report. Reset finishes the active recording and scene exit cancels it. Both modes show elapsed time.
- Future backend selection belongs to the battle owner at the fixed-step boundary before dispatching movement. MOVE-PROD0 has one backend, so there is no pending change or reset button. PROD1 introduces the actual movement master and first child toggle. Profiling does not select separation or engagement settings.

Use the [capture guide](../../BENCHMARK/README.md#movement-diagnostics) for sampling, definitions and limitations. Run matched saved deployments on flat ground and then on rocks, rolling slopes, dense forest, or a river crossing. Keep speed, camera, roster, engagement and separation fixed and match simulation ticks. Preserve detailed reports from a mixed infantry/archer/heavy-vehicle run to compare per-unit, profile and refinement costs. Owner validation determines the next milestone.

### MOVE-PROD1 — Conservative open-space fast path

**Source Implemented — Awaiting Owner Validation.** [Test Clash controls and owner procedure](../../BENCHMARK/README.md#experimental-movement-in-test-clash).

The pilot uses one coarse occupancy prefix grid per immutable effective obstacle field. Each accepted swept bounding box includes the actual footprint and a rounding margin. The live battle prepares up to one demanded field per tick and clears its proofs on field replacement or disable. Shared queries outside voluntary final clipping continue through their existing paths. Verification is optional and fails closed.

Optimize a measured hot exact query or movement acceptance path, not the entire solver. If the full swept footprint is provably inside a region clear for the actual field/profile/revision, return the same result the original query would produce. Otherwise use the original exact path. A centre or endpoint being free is not proof of a free segment. Preserve boundary clipping, slope restrictions and penalties, bridge/trench openings, water, tier-dependent forest/terrain permissions, interior-escape semantics and dynamic blockers. Do not use visual distance/LOD or distance from enemies as a proxy for clearance. Reuse existing index/bounds if feasible; any new static proof data must share the NAV-CACHE1 owner, not a competing field. Include full footprint and numerical tolerances, including diagonal/near-edge/zero-length segments.

Limit PROD1 to voluntary movement's final short ClipMove acceptance; leave separation, corridors, range/LOS, route search and other callers unchanged. Prefer a simple conservative bounded certificate from current immutable effective field geometry (e.g. sparse/tiled clearance lower bounds or empty-region certificates); only implement if exact proof and cheap lookup are defensible. A lower bound must account for whole swept disc, cell extent, map edge, contact tolerance and escape semantics; never infer a free segment from a free center. Bind proof to actual field identity/revision and radius/permissions, not tier alone. A fully compiled field proof is safe only for that exact field and while its geometry is current; immediately invalidate/disable on any mutation/replacement; dynamic/unknown/missing profiles use original exact path. Do not add an incomplete static-only proof without dynamic checks. Reuse NAV-CACHE1 ownership/lifecycle or a minimal field-owned pilot explicitly intended to become that substrate; do not require full preflight or quadtree. Bound preparation and memory, make pending state visible, no synchronous large rebuild on toggle; baseline while unavailable. No background work while master OFF.

Report attempts, certified hits, exact fallbacks by reason, verification mismatches, bypassed BVH calls, lookup cost, preparation time/memory and effective state in F6/F7. Optional bounded verification compares identical inputs against original ClipMove, preserving diagnostic accounting and authoritative result; mismatch fails closed and disables offending proof/experiment with visible status. Include adversarial near-edge/diagonal/contact/inside escape cases in one focused check where practical. Keep both settings independent of engagement and separation. No weaker collision precision in exchange for speed.

### MOVE-PROD2 — Shared traversability and clearance caching

**Conditional ChatGPT recommendation:** BENCH-MOUNTAIN1 with REGIONS1A ON has zero refinement but direct pursuit/route following cost 2.716/1.543 estimated ms/tick. Await Claude follow-up and reachable-detour/valid-combat tests before selecting over NAV-REGIONS2. No implementation authorized. Investigate conservative full-swept-corridor proof, never optimistic component membership as a clear-path certificate. Historical conditional corridor consumer; use existing proof ownership and revised NAV-REGIONS1/2 validity rules where applicable, not a new cache project. Reuse exact compatible proofs across units with equivalent effective movement profiles (footprint, tier, slope angle and applicable permissions/field semantics). Positive/negative proof identity and full swept region coverage must be explicit. Do not quantize arbitrary positions or profile attributes into unsafe equivalence; a lattice node does not certify a whole tile or diagonal. Uncertain, stale, missing or changing data falls back to the exact query. Respect bridge gaps, destructible forests/walls, wreck creation/removal, revisions and newly spawned types. Scope/prewarm only needed profiles and tiles; cap memory and cold/warm build costs on 256/512/1024 maps. Do not recreate the historical long Fight delay. Report actual cache coverage, dynamic invalidation, builds, memory, fallback and total elapsed. Independent toggle only after dependencies ready.

### MOVE-PROD3 — Redundant obstacle-query elimination

Audit repeated queries within/between movement stages and existing route/corridor/waypoint reuse. Establish measured repeat rate and useful cost before adding memoization. Reuse only exact matching inputs and semantic result or a conservative proven implication, including query kind, direction when relevant, full endpoints, footprint, field/profile identity, geometry revision, and any interior-escape/fallback policy. Do not treat a boolean corridor result as a clipped position without proof. Invalidate when movement, goal, profile or obstacles change. Preserve route queue admission, partial-route behavior, attack approach and movement ordering. Keep NAV-PERF-REFINEMENT1B's request-local node memo separate; reuse existing mechanisms rather than add duplicate caches. Measure bookkeeping versus saved work. Independent toggle, bounded lifetime and memory.

### MOVE-PROD4 — Separation terrain acceptance

**Source Implemented — Awaiting Owner Validation.** The original 128 × 128 proof now serves the Normal serial correction pass for Original and SEP-A.3 through a separate default-off child. Both modes share preparation and invalidation and have independent verification and capture counters. Hard and strong-enemy-only separation take the exact path. See the [Test Clash controls and protocol](../../BENCHMARK/README.md#experimental-movement-in-test-clash).

Reuse the existing `WORLD/OBSTACLES/OpenSpaceClearance.cs` 128x128 occupancy prefix grid per immutable effective field, owned by `GAMEPLAY/SIMULATION/MovementExperiments.cs`. Do not build duplicate grids, change representation, relax bounds or add per-soldier cache. Audit exact ClipMove semantics and root/filtered-field replacement, geometry mutations, pending/unsupported fields, verification and lifetime before integration. The current pilot limits include 8-unit axis step, footprint and rounding margin; uncertain cases retain exact fallback. If current data cannot certify a correction, use original. Stop/report if the shared proof cannot safely be used.

- Add independent **Separation Clearance (PROD4)** OFF child toggle under existing Movement Experiments master, in actual Test Clash menu. PROD1 and PROD4 independently selectable with master ON; master OFF disables both, reset clears both. Preparation runs if either effective child needs it and shares one field cap, pending queue, proof dictionary and lifetime. Do not clear/rebuild shared data merely when switching one child while the other remains active. Keep requested/effective status, safe tick boundary, other modes, separation backend/workers and engagement independent.
- Scope: normal separation's serial final correction ClipMove for both Original and A.3 pair backends. Certify each actual current start, proposed end, radius and effective field at its existing application point; no proof reuse from a voluntary move at different coordinates. Keep original normal/strong-enemy settings, walker pass-over, tier shove, contact caps, damping, allied yield, trample, order, positions, movement flags, grounding, wreck handling and dirty flags. Hard separation and other special/unsupported paths remain original; expose effective N/A or fallback, no global interception. No new threads or altered pair scan/reduction. Preserve precise original return position and side effects where required.
- Existing verification should explicitly cover both callers with bounded per-caller budget (do not let PROD1 exhaust PROD4's comparisons). Check actual accepted output against Original; fail closed on any mismatch, log caller, safely invalidate shared offending evidence and revert to exact path. Do focused adversarial parity checks for edge, diagonal, overlapping start, narrow passage, mixed footprint, map boundary and replacement/invalidation. No runtime verification claim without actual comparisons. Keep verification OFF for timing captures.
- F6/F7: independent per-caller attempts, certifications, bypasses, fallbacks by reason, sampled lookup costs, comparisons/mismatches; shared preparation/invalidation/payload counted once. Record actual effective toggles/normal or unsupported hard mode, mixed config, existing separation scan/reduce/application and caller clip timing. Keep diagnostics dormant when off; no per-query allocations or worker diagnostic changes. Show preparation cost when capture includes it, not falsely zero if prewarmed.
- Owner test matrix: master OFF both off; master ON PROD1 only; PROD4 only; both ON. First compare PROD1-only vs both ON with same saved deployment, ~2k then 4–5k, camera 116.8 or fixed, Legacy OFF, walker pass-over ON, SEP-A.3/4, 1x, Normal. F6 matched ticks and F7 representative deep reports; separate verification pass with nonzero comparisons for both. Check Original separation backend too and near obstacles, bridge edges, slopes, dynamic wrecks/forest changes. Only accept if legal behavior preserved and measured net cost improves. No default change or PROD2/corridor work in this milestone.

### MOVE-PROD5 — Parallel movement (conditional)

Only after earlier experiments and a fresh profile. Audit reads/writes and sequential dependencies: movement may observe other units' already-updated positions, mutable route queues/cache, engagement intent, trample and obstacle changes. Do not assume the full loop is independent or move mutable Godot objects/authoritative state to workers. If snapshot semantics would change gameplay, retain serial order or isolate only proven independent computations. Use immutable per-stage data, bounded reusable worker buffers, serial fallback for small work, safe join, failure reporting and no partial apply. Keep final position/terrain acceptance and all mutable gameplay updates serial unless separately proven safe. Compare one-worker parity and legal progress; use stable reduction/order as applicable. Coordinate with SEP-A.3 worker limits to avoid oversubscribing the CPU; no new global job framework unless separately approved. Expose Auto / supported 1,2,4,8 workers when applicable, including effective count and contention timings. Retain exact original backend and test with separation Original and A.3. No other systems parallelized here.

### MOVE-PROD6 — Consolidation

Record owner-accepted experiments and rejected variants with results. Offer a named preferred preset composed only of compatible accepted options; retain Original and individual controls for diagnosis. Never silently enable defaults across modes. Decide production default only after owner approval based on matched terrain-heavy tests, flat regression tests, legality and movement responsiveness. Document maintenance/invalidation and remove dead experimental work only with approval.

## 5. Common validation and measurement

Use actual Level Editor Test Clash saved deployments. Keep map revision, seed, composition, deployment, camera/zoom, time of day, renderer/effects, game speed, profiling, power profile, separation settings and engagement preset fixed. Change one experiment at a time. Hot switching is excellent for visual troubleshooting, but it cannot undo changed positions/casualties; restart the same preset for performance comparisons. Match simulated tick counts and comparable active-population trajectories, not just wall seconds, particularly below SIM60. Prefer repeated alternating runs (Original, variant, Original) if noisy. Record cold preparation and warm battle separately.

Suggested owner sequence: flat 1k–2.5k, 4–5k dense infantry, same 4,039 mixed-unit terrain-heavy preset if available, scattered rocks, dense forest, river/bridges, cliffs/steep slopes, narrow passages, tanks/cavalry/artillery plus infantry, stationary ranged/held units, dynamic wrecks/forest destruction and reinforcement/reset. Keep separation fixed at one backend/worker setting for movement comparisons; separately test interactions after an individual improvement is accepted. 5,000 active is primary; no requirement to run 10k. Avoid expensive owner-unrequested regression campaigns.

Record simulation ms/tick, movement exclusive and nested costs, separation application/scan, exact and logical query counts, sample overhead, hit/fallback/rebuild rates, prep/memory cost, FPS, 1% lows, worst tick/frame, achieved Hz, skipped ticks, starting/ending count, and qualitative progress/route waits, stuck/jitter, illegal movement and overlap. Reject improvements that bypass correctness, freeze units, weaken slope/footprint rules, reduce simulation frequency, or merely defer work beyond the capture. SIM60 budget ~16.667 ms/tick is not a full rendered-frame FPS guarantee. A 50% reduction of the observed 11.611 ms movement would illustratively reduce 19.029 ms/tick to 13.224; not a prediction.

## 6. Workflow

Use one focused commit per approved milestone, append devlog on source changes per repository policy, update this status and handoff with owner evidence, push main unless directed otherwise. No extensive AI runtime benchmarking; owner performs Godot acceptance. Keep nav graph redesign, quadtree/regions, walker mechanics, balance and GPU compute out of this work unless separately authorized. Read the master roadmap before overlapping NAV-CACHE work. Do not implement a later milestone just because it appears here.
