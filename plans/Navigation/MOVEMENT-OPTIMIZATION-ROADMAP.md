# MOVE-PROD — Experimental production movement optimization roadmap

**2026-12-04 · PROD1 and PROD4 source implemented; strong preliminary owner performance evidence, correctness acceptance pending.** All experiments remain optional and default OFF.
Repository: `ben0kay/godot-massive-rts` · main · Godot 4 .NET/C# · SIM60.

**Current sequencing (2026-12-07)** — CORE1.1 remains the Circle Infantry backend. MOVE-CORE2 was reverted following owner testing, restoring original Triangle Archer behavior. Legacy baselines and defaults, PROD1/4, SIM60 and separation are preserved. Older March, Horizon and parallel work remains historical or deferred. SIM30-PILOT is source implemented and awaiting owner validation. See the [master roadmap](../../claude-optimize.md#ordered-implementation-and-ownership).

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
| MOVE-PROD2 | Shared traversability/clearance proofs | A/B implemented, mixed results; C paused |
| MOVE-PROD3 | Redundant query elimination | Measured repeat rate and exact semantic equivalence |
| MOVE-PROD4 | Separation correction clearance reuse | Source implemented; strong preliminary owner results; correctness pending |
| MOVE-PROD5 | Bounded parallel movement proposals / read-only queries | Thread-safety audit and remaining CPU evidence |
| MOVE-PROD6 | Consolidate owner-accepted combination | Matched whole-game results; separate approval for defaults |
| MOVE-CRUISE0 | Deep phase measurement gate | Gate met; owner Deep evidence below |
| MOVE-CRUISE1 | Scheduled cruise | Source implemented; direct-only pilot awaiting owner validation |
| MOVE-CRUISE2 | Scheduled movement decisions and prepared inputs | Source implemented; promising owner measurements, correctness/5k acceptance pending |
| MOVE-HORIZON0 | Exit attribution and proof-readiness audit | Owner evidence recorded |
| MOVE-HORIZON1 | Safe-window movement | Source implemented; owner verification and A/B pending |
| MOVE-MARCH1 | Replacement distant infantry execution | Source implemented; local eligibility correction awaiting owner validation |
| MOVE-BRAIN1 | Low-frequency distant Circle autonomous decisions with SIM60 execution | Source implemented; preliminary owner Deep evidence; matched A/B and safety pending |
| MOVE-BRAIN2 | Shared autonomous decision phase across ground and air | Source implemented; owner mixed-army validation pending |
| MOVE-MARCH2 | Compatible units/waypoint expansion and consolidation | Conditional on accepted March/Brain kernel |
| MOVE-HORIZON2 | Renewal burst control | Conditional after March evidence |
| MOVE-CRUISE3 | Parallel integration, same scope as PROD5 | Deferred until accepted serial March residual evidence |
| SIM30-PILOT | Optional 30 Hz with interpolation | Source implemented, owner validation pending |

Revised execution priority is maintained exclusively in the unified master roadmap linked above. The active gate is BRAIN1 owner validation; the older milestone descriptions below remain technical reference. No separate cache prerequisite.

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

Optimize a measured hot exact query or movement acceptance path, not the entire solver. If the full swept footprint is provably inside a region clear for the actual field/profile/revision, return the same result the original query would produce. Otherwise use the original exact path. A centre or endpoint being free is not proof of a free segment. Preserve boundary clipping, slope restrictions and penalties, bridge openings, water, tier-dependent forest/terrain permissions, interior-escape semantics and dynamic blockers. Do not use visual distance/LOD or distance from enemies as a proxy for clearance. Reuse existing index/bounds if feasible; any new static proof data must share the NAV-CACHE1 owner, not a competing field. Include full footprint and numerical tolerances, including diagonal/near-edge/zero-length segments.

Limit PROD1 to voluntary movement's final short ClipMove acceptance; leave separation, corridors, range/LOS, route search and other callers unchanged. Prefer a simple conservative bounded certificate from current immutable effective field geometry (e.g. sparse/tiled clearance lower bounds or empty-region certificates); only implement if exact proof and cheap lookup are defensible. A lower bound must account for whole swept disc, cell extent, map edge, contact tolerance and escape semantics; never infer a free segment from a free center. Bind proof to actual field identity/revision and radius/permissions, not tier alone. A fully compiled field proof is safe only for that exact field and while its geometry is current; immediately invalidate/disable on any mutation/replacement; dynamic/unknown/missing profiles use original exact path. Do not add an incomplete static-only proof without dynamic checks. Reuse NAV-CACHE1 ownership/lifecycle or a minimal field-owned pilot explicitly intended to become that substrate; do not require full preflight or quadtree. Bound preparation and memory, make pending state visible, no synchronous large rebuild on toggle; baseline while unavailable. No background work while master OFF.

Report attempts, certified hits, exact fallbacks by reason, verification mismatches, bypassed BVH calls, lookup cost, preparation time/memory and effective state in F6/F7. Optional bounded verification compares identical inputs against original ClipMove, preserving diagnostic accounting and authoritative result; mismatch fails closed and disables offending proof/experiment with visible status. Include adversarial near-edge/diagonal/contact/inside escape cases in one focused check where practical. Keep both settings independent of engagement and separation. No weaker collision precision in exchange for speed.

### MOVE-PROD2 — Conservative distance-field corridor certificates

**MOVE-PROD2A/B is Source Implemented — Awaiting Owner Validation. C remains conditional.** Claude's follow-up recommends clearance-guided positive full-segment certificates and endpoint-margin reuse rather than another pathfinder. See [master technical contract](../../claude-optimize.md#2026-12-05--claude-follow-up-and-revised-next-milestone). Direct pursuit 2.716 and route following 1.543 estimated ms/tick in BENCH-MOUNTAIN1. Extend existing ApproachMemo/waypoint proof; include complete effective obstacle geometry, conservative distance lower bounds, continuous interval margin, exact fallback and strict invalidation. Independent default-OFF direct-pursuit experiment, same preparation/capture owners. Stage C is paused following mixed A/B evidence; requires new measured justification and separate authorization. No changes to route search, blocked proofs, collision or targeting cadence. Preserve all existing master switches. See handoff for baseline and test matrix.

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

## 2026-12-05 — Scheduled cruise and integration roadmap

**Status: Planned — owner-approved direction only, implementation separately authorized.** Supersedes earlier execution priorities. Read the [master evidence and sequence](../../claude-optimize.md#2026-12-05--claude-architectural-review-scheduled-cruise-and-cheaper-integration) and handoff. Preserve SIM60, current unit behavior, exact geometry and independent toggles. The design goal is a cheap cruise state for soldiers far from combat whose existing guidance remains valid; not sleeping units, rigid group formations, a replacement router, or reducing physical simulation frequency.

### MOVE-CRUISE0 — Measure before coding

**MOVE-CRUISE0 — Owner measurement gate met (2026-12-05).** Owner report `Pasted text(20261205-180509).txt`: 512 seed12345, 1164→968 units, 1198 ticks in 19.99 s, fixed camera285.8, 1x, 59.9 Hz, zero skips, FPS171.2 / 1% low51.0, tick5.970 ms, movement4.290, separation.570, targeting.266, queue.363, refinement.347, GPU viewport.92. PROD1/2/4 ON (PROD2 was intended OFF but explicitly reported active with 7 fields), verification OFF, SEP-A.3/4, legacy engagement OFF, walker ON. Steering1.996 + Intent.265 + Approach.042 = 2.303 estimated ms/tick, 53.7% of measured movement, or 47.5% of summed sampled phases (4.845 ms/tick; residual -.555). Both exceed Claude's heuristic 40%. Range .694, Clip .335, Slope .244, Profile .166. Nested direct approach1.325 and detour/following .490 are not additive to Steering. 1,134,758 direct approach calls, 325,673 waypoint proof checks vs 56 advancements, 1,521,507 movement-profile lookups (1,497,094 consecutive same field/profile), 0 clipped moves. Basic Infantry 992→861, avg active886, 1,054,464 move requests, 730,269 direct / 324,195 following outcome counts (other outcomes overlap), sampled 4.49 us/active visit. No conclusion that every decision is redundant or that all soldiers qualify for cruise. PROD2 mixed evidence remains; this Deep capture is not a matched F6 A/B and does not establish a speedup or correctness. Obtain matched PROD2-OFF baseline for Cruise1 testing, not another mandatory pre-implementation capture. Owner explicitly wants less total work, not more code/overlapping layers. Next: MOVE-CRUISE1 only; prepared inputs, parallelism, SIM30 remain deferred.

Use the saved 512 marching infantry benchmark, PROD1/4 ON, PROD2 OFF, existing legacy engagement, SEP-A.3/4, fixed camera 285.8, 1x. Deep for ~20 s from Fight, matched tick window and actual active/moving visits. Claude's gate: Steering + Approach + Intent around or above 40% of movement supports cruise first. If below, inspect Range, Profile, Slope, Clip, local steering, surface/effects and residual before choosing terrain preparation or another measured target. Do not simply add nested caller times to phase totals. The 192 circles/armor sample is ~37.5%, not the requested marching workload; no conclusion yet. Optional external C# CPU profile if the phase attribution leaves unexplained cost. No instrumentation rewrite unless genuinely needed. F6 and uninstrumented FPS are acceptance comparisons, F7 diagnostic estimates only.

### MOVE-CRUISE1 — Certificate-scheduled cruise (decision / integration split)

**Source implemented — awaiting owner validation.** Test Clash uses consecutive fixed ticks of autonomous Basic Infantry direct pursuit and the legacy expanded-radius proof in the existing approach memo. Both live endpoints stay strictly within 0.5 world units of their original anchors, with a 30-tick maximum. Expiry, missed visits and blocked progress return to normal steering. Full Steer calls are counted in Deep capture, and both capture types report attempts, bypasses, observed exits and proof starts/renewals. See the [benchmark guide](../../BENCHMARK/README.md#move-cruise1--cruise-movement) for the comparison.

**MOVE-CRUISE1 initial implementation contract (owner 2026-12-05):** One narrow reversible steering fast path for ordinary distant autonomous Basic Infantry, using existing ApproachMemo positive clearance and current router lifetime. Do not duplicate MovementSystem or create another cache/scheduler. At the existing steering call site, after current intent/range/hold checks, try the cheap certified-direct path before calling Steer; preserve the same direct-route outcome/follower/debug semantics (inspect Finish and all consumers). Retain all other per-tick work initially, including live target/detection, local melee Hold/Steer, speed/terrain, ClipMove, effects and separation. Skipping only Steer is intentional first-pass isolation; do not add speculative intent caches or skip mutable gameplay checks to chase the full 53.7% share. Use existing legacy positive expanded-radius proof (Clear && HasMargin, valid full-radius proof) independent of PROD2; optional existing variable-margin proof only if proven compatible without new representation. Negative and shortened-only results do not qualify. Preserve exact proof anchors, type/field/radius identity, lifecycle, target identity/generation and follower state. Expiry cap up to 30 ticks is a proposed maximum, not proof: retain cheap strict anchored endpoint checks (both endpoints, including separation displacement), unless a rigorously established all-writes displacement bound permits omission. Never rebase an existing proof, enlarge its margin, reuse stale guidance or reinterpret an unknown as clear. Check boundary/escape semantics; no new geometry query on a successful cruise hit. Existing full Steer fallback on miss, expiry, target/order/profile/field change, contact/near range, invalid state or lack of progress; do not throttle a safety fallback. Route-following cruise is explicitly later within Cruise1 follow-up only after direct pilot acceptance; roughly 31% of infantry movement outcome counts in this capture were following, so direct-only savings will be limited. Preserve shared detours and route admission. One default-OFF Cruise toggle under existing Movement Experiments; no work/allocations when disabled beyond cheap outer gate, no new config framework, no per-unit nodes, no new capture mode. Existing F6/F7 report compact cruise attempts/hits, actual full Steer calls avoided, fallbacks/renewals and net movement CPU; reuse counters/instrumentation and keep diagnostics dormant outside captures. Implement only if the short guard demonstrably substitutes for existing work; if the memo already eliminates nearly all intended work or guard duplicates equivalent work, report blocker rather than layering on more code. Source review, one practical build, owner A/B with same saved 512 deployment PROD1/4 ON PROD2 OFF, Cruise OFF vs ON; compare matched active visits/ticks, normal FPS and F6 movement/tick, separate F7 and safety checks. Then 5k active mostly infantry/archers if warranted. Do not claim savings from phase totals or hit rate alone; preserve legal motion, immediate combat response, no new stalls, same baseline when OFF.

The broader design below remains the eventual direction, not authorization to implement every suggested shortcut in this first pass. The initial implementation contract above takes precedence.

- Inspect MovementSystem.Step, UnitState, MeleeSteering, ObstacleNavigation (Steer, CanApproachSoldier, ApproachMemo, Follower), CorridorClearanceField, effective obstacle fields, combat/target acquisition and mutation ordering. Current Steer calls direct approach before shared routes; existing memo reuse is not a cruise state. Start with ordinary autonomous Basic Infantry far from engagement in Test Clash; widen to compatible ground types only after owner validation. Orders, ranged holds, structures, trample, clearance exits, partial routes, special locomotion, retreat, forest exit and unsupported state use existing path initially.
- One compact per-unit record, preferably reuse/extend existing memo/follower state rather than duplicate proof caches: target identity/generation, type/profile/field and revision, original endpoints, proven full-radius margin, expiry tick, guidance and necessary intent identity. No allocations per tick. Entry only after valid positive certificate and safe intent; use existing exact expanded-radius positive proof or optional PROD2 positive field proof as appropriate, not negative/shortened approach or optimistic connectivity. PROD2 OFF must remain a usable baseline; do not require enabling a regressed backend to test cruise. If existing proof cannot support safe expiry, fall back. No new pathfinder, no long-distance cap expansion without separate proof and measured justification.
- Claude's proposed expiry: ticks = clamp(floor((margin - epsilon)/(v_bound * dt)), 1, 30); expiry measured from original certified anchors. This is a proposed upper limit, not an unconditional correctness proof. Both endpoints must remain strictly within the certified margin. A bound must include voluntary movement, separation, shove/trample, buffs, target movement (including air/special unsupported cases), external reposition, and all actual writes in the relevant phase. MaximumTravelSpeed alone is NOT sufficient. Use a cheap anchored displacement check or immediate reliable invalidation wherever a rigorous bound is absent; no resetting anchors without re-certification or consuming margin. Do not claim a guaranteed no-check schedule until demonstrated. Stagger redecision/renewal with bounded work where safe; expiry never extends merely because a budget is exhausted.
- While valid, bypass only decision work whose dependencies are demonstrably unchanged: redundant intent/terrain eligibility, Steer/corridor queries and optional expensive decisions. Continue aim at current target position, arrival and contact/hold/range gates at SIM60, speed ramp, live slope/terrain modifiers (until separately proven equivalent), local sidestep/avoidance and separation, per-step ClipMove (existing PROD1 proof or exact BVH), facing, actual position/grounding/dirty flags and all gameplay side effects at their original ordering. Keep combat and target acquisition cadence. Never defer a near-range reaction just because a geometric corridor is clear.
- Invalidate/re-evaluate immediately for dead/reused/changed targets, new orders or hold, changed permissions/revision/geometry, retreat, detection/forest transitions, combat proximity or attack eligibility, effects/buffs affecting assumptions, sidestep or displacement outside certificate, blocked/clipped/no-progress motion, spawn/reset/reinforcement/scene exit. Keep conservative per-tick guards for observer/target state until event-based versions are proven. No stale visibility or terrain rules. Exact clip prevents some illegal motion but does NOT make stale target/intent/range behavior correct. Keep ordinary behavior when uncertain; allow fewer renewals near obstacles rather than force cruise coverage.
- Extend to already verified waypoint guidance only after initial direct cruise acceptance, preserving progress, waypoint arrival, attachment/finish legality and fallback; use existing follower proof, not separate path storage. Independent default-OFF Cruise child under existing Movement Experiments master; apply safely at tick boundary or next Fight, clear state on disable/reset, original path dormant-free, independent of PROD1/4, SEP and engagement. Expose status and expiry tuning only if useful; initially cap expiry at proposed 30 ticks (0.5 s SIM60). No changes to base tick rate.
- Measure entries/eligible visits, active cruise fraction, renewals and lifetime distribution, exits by reason, avoided Steer/intent calls, fallback/guard/proof CPU and total movement CPU, actual active and moving visits, preparation/memory and safety/behavior. Separate counters from normal timing as appropriate. Claude's hypotheses: movement ~1–1.2 us per active unit visit (~5–6 ms at 5k), Steer calls below ~5% of eligible moving visits on open-ground workload. These are research targets not guaranteed acceptance or a reason to force unsafe shortcuts; if >~2.5 us after Steer reduction, revisit phase data rather than extend blindly.

### MOVE-CRUISE2 — Scheduled movement decisions and prepared inputs

**Source implemented, awaiting owner validation.** This milestone expands the
earlier prepared-input scope. Original, CRUISE1 and CRUISE2 are mutually
exclusive under the existing Test Clash experiment master. CRUISE2 evaluates
distant autonomous Circle and Square guidance before the full movement decision
path. It shares the SIM60 integrator and reuses the router’s positive direct
and waypoint evidence. Refreshes are staggered and cap at 30 fixed ticks.
Proof drift, missed progress, changed intent and contact can wake units sooner.
Normal steering handles waypoint arrival and changes in route attachment.
Ranged and special movement remain on full decisions.

CRUISE2 also reuses the router’s per-type fields and reads target detection
facts by fixed tick and live target position. Fight prepares bounded static
surface flags and exact triangle gradients, with live forest and
disruption checks. See [benchmark setup](../../BENCHMARK/README.md#move-cruise2--scheduled-movement-decisions).
Follow-up opportunities from the earlier plan:

- Claude identified MovementSystem profile lookup (ForUnit), UnitState.CanDetectGroundTarget (target retreat/dense forest), repeated forest queries/RangedReach, TravelSpeed terrain HashSet lookups/disruptors, SlopeSpeedFactor/heightfield Grade, and repeated ranged visibility/terrain sight. Audit actual methods, boundaries and mutation order. Prepare per-type effective field references once per Step/snapshot where immutable and invalidated correctly. Use stamped per-target-per-tick shared target-side facts where ordering is safe; observer-specific eligibility, faction/detection, moving target cell/position and same-tick changes still matter. Cache only facts with stable dependencies; do not silently change target selection.
- Prepared surface byte/flag maps per existing terrain cells for static road, marsh, forest and other relevant terrain cost information; use actual predicates, authored overlaps, tier modifiers, dynamic forest changes, disruptions and buffs. Prepare exact-equivalent directional grade/gradient sampling only if heightfield interpolation, cell/triangle boundaries and direction semantics permit; otherwise exact sample or proven safe equivalent. Do not approximate steep terrain or change road/forest speed, slope permission, bridge clearance or combat range. Inspect source before choosing representation; use current terrain owner and map revisions. Static preparation at map/deployment/Fight using existing bounded loading owner, complete-only publication, timing/memory and fallback; no duplicate loader. Owner accepts up to ~10 s useful preparation, not a required delay.
- Cache ranged BlockedSight/HasTerrainSight results for several ticks only if measured expensive and safe validity proven for moving endpoints, terrain height, mutable blockers, visibility and fire conditions; preserve immediate valid firing and no shooting through obstacles. Prefer existing sight owner, bounded invalidation, exact fallback and no changes to projectile rules. Optional conservative LOS acceleration stays separate from movement proofs.
- Conditional absent-feature specialization: hoist map-wide invariant checks or use existing struct-generic pattern (separation Scan<T,TPair>) if profiling shows real benefit from removing optional barricade/wreck/forest/crushing branches. Do not create combinatorial variants or duplicated full movement loops. Features that can appear dynamically need a wake/reselection path. Diagnostic measured.Mark overhead only after a normal profile demonstrates cost.
- Claude suggests consolidating PROD1 and PROD2 into one distance representation and replacing per-call dictionary lookup with indexed data. Treat as measured consolidation candidate, not prerequisite or immediate change: distinct short-step and full-corridor proofs have different coverage, cost and tolerances. PROD1/4 are proven promising; keep existing 128x128 prefix proof and EDT optional until a single representation demonstrably preserves exact semantics, coverage, performance, memory and independent baseline. Do not merge merely for code neatness; do not widen unsupported length by assumption. Any proof simplification must retain full-radius continuous bounds and exact fallback.
- Measure each candidate independently and retain only net improvements; group static facts by shared ownership, not new competing caches. If cruise gate favors terrain inputs, bring forward measured subset of this milestone before Cruise1.

### 2026-12-05 — Owner CRUISE2 evidence (source baseline ee8296e)

CRUISE1 remains a comparison backend, not independently accepted. CRUISE2 is source implemented and provisionally retained for further optimization; it has promising owner performance evidence but not full correctness/5k acceptance. The current owner direction is to proceed toward CRUISE3, not another sequence of minor serial shortcuts. Implementation still requires separate approval.

**512 marching preset, seed 12345:** PROD1/4 ON, PROD2 OFF, verification OFF, SEP-A.3 four workers, walker pass-over ON, legacy engagement, 1x. Historical F6 Original 4.599 ms movement/tick, 6.410 ms tick CPU, 115.5 FPS; CRUISE1 `Pasted text(20261205-184930).txt` 1165→963 units, 1323 ticks/22.08 s, zoom285.8, movement3.580, tick5.052, FPS172.3, refinement2.686, 592,880 Steer bypasses (55.7% eligible). CRUISE2 `Pasted text (3)(2).txt` 1164→968, 1196 ticks/19.95 s, zoom251.5, movement3.029, tick4.614, FPS214.3, 1% low68.2, refinement.289, zero skips, 804,170 Steer bypasses (89.4% of attempts), 434,825 full decisions, 231,801 waypoint execution visits, completed decision interval9.1 ticks, 1,011 scheduled refreshes. Observed movement -34.1% vs historical Original and -15.4% vs CRUISE1, not causal matched A/B (camera, build, population, route workload and possible background load differ). F7 `Pasted text(20261205-190516).txt` 1161→968, 1220 ticks/20.31s, zoom285.8, movement3.639, tick5.332, FPS174.0, zero skips; 453,093 full decisions of 1,261,835 eligible ground visits, 344,419 full Steer calls, 808,742 bypasses, 233,291 waypoint executions, 286,886 profile lookups, 109,863 waypoint proof checks; mean completed interval9.2 ticks. This is genuinely reduced decision work, not a universal decision frequency. Prepared gradient payload1,015,808 B; prewarm1.808–2.263 ms across these runs; surface table0 cells, so no road/marsh effectiveness proof. Separate LOAD report `Pasted text (2)(4).txt` 473.576 ms Fight-to-end, 34 frames, 105.215 ms largest slice, connectivity96.095 ms work, 3/3 maps; do not attribute whole loading time to cruise.

**Larger paired F7 runs (same build, 3175 starting units):** 512 seed12345; Blue2966 (2896 Circle Infantry, 44 Siege Infantry, 19 Tank Destroyer, 7 Light Artillery), Red209; same experiment settings above. CRUISE2 `Pasted text(20261205-190755).txt`, attempt4, zoom221.3, 10.08s/596 ticks, end3032; Original `Pasted text (2)(5).txt`, attempt5, zoom171.4, 10.09s/598 ticks, end3034.

| Metric | Original | CRUISE2 |
| --- | ---: | ---: |
| Average FPS / 1% low | 28.3 / 10.4 | 39.5 / 8.8 |
| Achieved Hz / skipped | 59.3 / 4 | 59.1 / 9 |
| Tick CPU avg / worst (ms) | 13.072 / 58.487 | 11.676 / 27.201 |
| Movement ms/tick | 9.399 | 8.056 |
| Separation ms/tick | 1.153 | 1.067 |
| Refinement ms/tick | .127 | .167 |
| Basic Infantry sampled us/active visit | 3.52 | 2.96 |
| Eligible ground visits | 1,849,920 | 1,842,715 |
| Full intent decisions | 1,849,920 | 547,905 |
| Full Steer calls | 1,802,703 | 500,335 |
| Range visits | 1,848,698 | 546,695 |
| Movement-profile lookups | 1,948,315 | 99,816 |
| Direct-pursuit corridor calls | 433,863 | 428,371 |
| All corridor calls | 467,748 | 469,474 |
| Clipped moves (incl separation) | 5 | 0 |

Observed movement -14.3%, tick -10.7%, full Steer -72.2%, full intent -70.4%, profile lookups -94.9%. CRUISE2 1,294,810 bypasses / 1,463,072 attempts (88.5%), 7,610 waypoint executions, 43 scheduled refreshes, mean completed interval8.2 ticks. Actual expensive direct corridor calls almost unchanged (~-1.3% raw, ~-0.9% per tick); most avoided steering calls were cheap already-memoized work. CRUISE2 Deep estimates ms/tick: Steering2.106, Clip1.102, Direction.954, CruiseGuard.910, Slope.861, Apply.693, Sidestep.659, Range.579, Wrecks.383, Profile.323, Forest.252, Intent.195; residual -1.500 (sampling error); nested query/caller times overlap, not additive. GPU viewport1.26 vs1.21 ms, render sync2.383 vs1.741 ms/tick (different frame counts/zoom); no proof GPU-limited. Different zoom and F7 collection overhead confound FPS and CPU, and skips/1% lows are worse on CRUISE2 despite lower mean tick. Both runs below strict SIM60. No claim that 5k production acceptance has passed. Same-build F6, same camera and repeated runs remain the acceptance protocol, not a new prerequisite research milestone. Collision verification OFF in all these captures, so zero mismatch counters are not proof. Normal legitimate clipping is allowed. Preserve Original/CRUISE1, exact fallback and current defaults.

**2026-12-05 — Claude follow-up and owner sequencing change.** Claude's review (owner-supplied `Pasted markdown(4).md`) used benchmark numbers and an older source snapshot, not current repo access. In paired 3175-unit F7, CRUISE2 reduced movement9.399→8.056 ms/tick and Steer1,802,703→500,335, but direct corridor433,863→428,371; 176,683 exits vs43 scheduled refreshes, 176,748 starts/renewals, mean completed interval8.2 ticks vs30 cap. This suggests expensive renewals and premature expiry, not a proven cause; counters may have different scopes. CruiseGuard .910 sampled ms/tick and integration remain significant; phase residual -1.500 ms/tick. Claude hypothesizes weak legacy margins, endpoint drift/separation, retargeting and contact eligibility. HORIZON0 must distinguish them. Current MovementSystem.Step source confirms scheduled guidance still reads target state/position, checks contact/detection and invokes TryScheduledGuidance before shared integration. Goal: remove work through bounded safe windows rather than parallelize the old workload. Claude's .3–.6 us/visit floor, ~3 ms integration threshold at 5k, and frame-budget model are estimates, not acceptance guarantees. Off-screen ground batch LOD was independently implemented in 419a48f; rebaseline rendering comparisons on current build. No gameplay or default changes from this roadmap update.

### MOVE-HORIZON0 — Exit attribution and proof-readiness audit

**Source implemented, awaiting owner captures.** See [safe-window audit and counter semantics](MOVEMENT-HORIZON0-AUDIT.md).

**Next planned; separately authorized diagnostics-only pass.** Read mandatory docs and actual current source. No repeat of CRUISE0 general attribution. Resolve why almost all measured cruise endings are exits instead of scheduled refreshes and what can be safely eliminated.

- Inspect MovementSystem.Step, MovementExperiments(.PreparedInputs), actual router cruise/scheduled state, Steer/CanApproachSoldier/ApproachMemo, CorridorClearanceField.Trace and support/margin predicates, OpenSpaceClearance, ClipMove and PROD1/4 consumers, UnitState speed/detection, terrain grade/height/grounding, MeleeSteering, wreck/forest/barricade/trample, separation, tick driver, render sync and DeepMovementCapture. Enumerate every authoritative writer of target, orders, hold, retreat, displacement/position, velocity/speed modifiers, lifecycle, terrain/obstacle/visibility revisions and local engagement; map each to invalidation or a conservative bound. Include same-tick ordering, separation corrections, teleports, slot reuse and reset. Inspect current field identity/permission/radius, not only slope class.
- Use existing F6/F7 capture infrastructure; fixed-size aggregate histograms/counters only when recording. Count attempted/issued/renewed/expired/rejected proofs separately, mutually exclusive first exit reason with unknown bucket, direct vs waypoint, time-at-issue bound/margin, actual completed lifetime and censored live-at-stop count, scheduled vs early wake, exact corridor queries at issue/renewal (including nested/multiple tests) vs normal routing, full decision and valid execution visits. Report units/ticks/denominators and avoid double counting. Reasons include target identity/liveness/detection, endpoint drift separately, field/profile revision, expiry, orders/hold/contact, stalls/sidestep, integration clip/displacement and unsupported. Match actual branches; do not invent reasons if counters cannot distinguish. Histograms for tick p50/p95/p99/max with existing timing, renewal burst peak and capture duration; attribute broad tick/render costs only if not already available, no per-unit traces or extra timers everywhere. Distinguish F6 baseline from F7 overhead.
- Output source-based dependency table for each proposed skip: invariant, owner, all writes, bound/event, fallback, behavioral risk. Evaluate reuse/extension of existing conservative clearance field (EDT) vs legacy expanded margin and prefix proof, coverage/length, cost of renewal, memory/prewarm. Do not enable PROD2 globally or remove PROD1/4. Review whether an infantry connectivity map would help truly disconnected route work; defer without evidence (refinement .167 ms/tick in latest larger run). Assess packed terrain facts and exact triangle Y/gradient boundaries. Check actual sidestep activation/progress semantics; no stall-only bypass by assumption.
- Owner captures same saved 3175 marching scenario CRUISE2, fixed camera, seed, build, PROD1/4 ON PROD2 OFF, SEP-A.3/4, 1x, legacy engagement; F6 normal and separate F7 ~10–20 simulated seconds. Include a 512 open/rolling march and optional one surface-bearing map. Verify counts reconcile and capture-only overhead remains bounded. Codex delivers diagnostics + source audit in one focused pass, then owner supplies capture for HORIZON1 contract refinement. No repeated research milestones; do not change movement behavior, default settings or proof policy in HORIZON0.

### MOVE-HORIZON1 — Safe-window movement execution

**Source implemented.** The owner’s 1,908-unit, 512-map HORIZON0 capture
recorded 164,978 direct issues, 103,895 soldier endpoint exits and zero
scheduled direct refreshes. Sidestep and lack of progress accounted for
49,370 more direct exits. Mean completed interval was 6.8 ticks.
Subsequent direct issues were associated with 238,988 corridor geometry
calls inside their issuing Steer calls. PROD1 and PROD4 remained 97.6%
and 96.7% certified respectively.

HORIZON1 now reuses one stronger padded direct corridor as an anchored
capsule, retains it through brief recovery, and proves each skipped
voluntary sweep. Shared short-envelope prefix use and exact padded sweeps
avoid a new clearance grid. The existing waypoint proof path, live
heading, directional slope, braking, separation and collision fallback
remain in use. The cap is conditional on live drift checks because all
position writers lack a common conservative displacement bound. See the
[benchmark guide](../../BENCHMARK/README.md#move-horizon1--safe-window-movement)
for settings and verification. Performance and gameplay remain subject
to owner capture.

**Original design contract.** Supersedes CRUISE3 as the next architectural implementation. Retain Original and serial CRUISE2 for comparison. Horizon is an exclusive optional backend in existing Test Clash experiment controls; default unchanged. Reuse current shared integration/state and proof owners, not a third independent pathfinder or a stack of cruise guards. Start with eligible ordinary distant Circle/Square direct pursuit and existing certified waypoint following wherever their semantics can be preserved; full path for special/ranged/contact/dynamic unsupported conditions. Broader eligibility only after evidence.

- Compact SafeUntil (exclusive simulation tick), cached guidance/heading/stop and necessary speed/terrain inputs, identity/version and invalidation state in existing ownership. Renewal establishes a conservative maximum number of complete fixed steps; use the minimum of corridor validity, local swept-clearance, terrain cell/triangle/feature boundary, arrival/contact/waypoint, and heading drift bounds, plus applicable gameplay validity. Integer compare and compact invalidation is desired hot path, not permission to omit unresolved guards. Conservative floor with numerical inset, correct tick ordering and nonpositive/unknown bound → ordinary execution. 30 ticks is initial maximum, not a minimum; stagger by shortening safe expiry, never extending it.
- Corridor proof: continuous full-footprint segment clearance, correct effective field/revision and profile, both moving endpoints and all external writes. Consider weighted endpoint displacement along the segment (Claude's time-to-invalid idea), only with rigorous lower bounds over continuous spans, not isolated samples or an assumed max speed. No negative/shortened-only certificate or rebasing without new evidence. Reuse/extend existing EDT and exact router fallback. Local swept horizon: prove every possible voluntary step and separation correction inside a certified region, including all cumulative push/acceleration/displacement and boundary/escape rules. If this cannot be guaranteed, retain exact ClipMove/PROD1/4. Do not skip physical separation or change its corrections; use a proof for both consumers only if each is independently valid. Dynamic geometry invalidates before next relevant operation.
- Retain heading and exact-equivalent prepared speed/grade/plane inputs only within proven validity. Cache heading only with an explicit bounded angular/position error policy and owner acceptance of changed distant pursuit trajectories; no stale heading near contact, no skipped arrival/braking or waypoint advancement. Terrain triangle, surface overlap, slope direction, forest/water/bridge boundaries, grounding Y and speed/disruption changes must all be handled; do not assume constant values throughout a grid cell. Prefer exact-equivalent prepared inputs; use existing height sampling when not safe. Preserve acceleration, speed caps, turn/facing, dirty flags, and existing gameplay effects. Sidestep may be omitted only after proving all triggers (not merely stall counter). Hoist absent-feature and per-type gates only if dynamic additions invalidate immediately; collision-disabled wrecks may still have gameplay effects, inspect source.
- Invalidate at authoritative event sites for target replacement/death, orders/hold/retreat, status/speed/profile changes, unexpected displacement, terrain/forest/barricade/wreck/visibility edits, route change, lifecycle and reset. Avoid all-to-all fanout, per-unit timers or scanning the army on each event. Use existing generation/revision and dependency ownership; retain inexpensive per-visit guards where event coverage/cost cannot be guaranteed. Preserve same-tick combat, detection and near-contact behavior. Do not freeze units or delay safety fallbacks to satisfy a budget. Actual movement/position updates, separation, combat, projectile and targeting cadences stay SIM60.
- Preparation: evaluate one conservative clearance source per compatible effective field/profile (not just slope), possible finer .5-unit sampling if budget/evidence support. At 512 full 0.5 pitch is about 1024² samples; byte count depends on encoding, plus scratch. Reuse existing loaders and data; conservative lower-bound quantization, swept continuous proof, full publication, revision/lifecycle and exact fallback. Cap preparation/memory, report slices/peak/retained, accept up to ~10 seconds useful prep not required delay. Do not indiscriminately replace PROD1/4 fast prefix with slower EDT; common representation must match semantics and net cost. Existing prepared triangle gradients and surface facts retained; no duplicate terrain or clearance owner. Consolidate Horizon-active evidence paths where demonstrated, preserve prior baselines; physical deletion of accepted/rejected backend machinery only after separate owner approval. No infantry component-map expansion unless HORIZON0 proves relevant and separately authorized.
- Renewal should be staggered, with counters for burst peak and expiry causes. Optional budget may defer only nonessential refresh of still-valid guidance; expired/invalid units must immediately receive safe ordinary processing. Dedicated HORIZON2 only if measured renewal spikes warrant it.
- Use existing F6/F7 counters plus compact horizon coverage/lifetime/exit/renewal, true geometry calls, actual skip counts for each phase, verification comparisons, preparation and memory. Diagnostic verification must compare certified skipped moves with exact reference at bounded sampling; check nonzero comparisons, zero unsafe mismatches, legal swept steps and no newly illegal positions. On mismatch fail closed and invalidate/disable affected fast path. Separate verification runs from normal performance. No guaranteed identical trajectories with cached heading; report and validate any bounded behavior change. Compare matched CRUISE2/Horizon F6 and F7 at 3175 then 5000 active (mostly infantry/archers), open/rolling, forests/roads/marsh, narrow bridges/obstacles, moving targets and dynamic changes, near combat, high separation, order/reset/death. Require real reductions in movement elapsed incl guards/renewals and corridor work, preserved progress/contact/terrain correctness, achieved Hz/skips and 1% lows. Claude's .3–.6 us/visit favorable floor and ~4 ms movement budget at 5k are research aspirations; actual benchmark decides. Do not promise 60 rendered FPS. No multithreading, SIM30, new navigation algorithms or unrelated gameplay/render changes in HORIZON1.
- Implementation: source review and one practical basic build, owner acceptance; update master/roadmap/handoff/feature docs and one concise devlog per source milestone, push one focused commit to main. HORIZON0 and HORIZON1 are separate approvals; HORIZON1 is not another sequence of tiny isolated optimizations. If safe bounds fail for a specific skip, keep the exact operation and document limitation rather than adding redundant guards or weakening correctness.

**2026-12-06 owner evidence and Codex structural review (reviewed source 097205a0).** HORIZON0/CRUISE2 mixed 512 map, 1908 starting soldiers: mean completed interval 6.8 ticks, direct endpoint exits 103895, zero scheduled direct refreshes, movement 5.328 ms/tick, Basic Infantry ~2.85 us/active visit. HORIZON1 paired Deep captures 2004 starting soldiers, same seed/camera, ~20 s: PROD2 OFF/ON movement 5.606/5.418 ms/tick, Basic Infantry 2.56/2.43 us/visit, tick 8.358/8.137 ms, FPS 58.7/59.0, SIM60 zero skips. OFF: 20.0-tick mean, 52984 issues, 47854 with 3-unit margin, 32351 scheduled direct refreshes, 422 soldier endpoint exits, 1021569 voluntary clip entries avoided; guard ~.453 ms/tick versus historical .280. Direct geometry 486390 OFF / 443745 ON versus historical 676749. Different populations/durations and Deep overhead prevent a controlled CRUISE2 speedup claim; all verification OFF. Many bypassed clips would already use cheap PROD1 (97.6% certification in HORIZON0). Codex reviewed actual source, no new benchmark: successful Horizon visits still pay live target/contact/detection, capsule endpoint checks, progress, direction, slope and final sweep proof. Longer proof lifetime solved a real renewal problem but did not remove the full execution chain. Owner explicitly wants replacement/removal of work rather than more optimization layers.

**Separate navigation responsiveness priority:** In the 2004-unit 19.5 s mixed Deep capture with engagement/alternatives/partials ON, Monolith waited all 1170 ticks, zero movement requests, 39 refinement starts (2 solved, 29 inconclusive, 8 expired), 1001.952 ms refinement; nine tanks + Monolith ~92.9% of refinement CPU. Alternative positions accepted 172 army-wide; zero accepted partial approaches. Investigate persistent strategic routes, reachable engagement goals, prepared profile-aware routing, attachment/invalidation and controlled retries in a separate owner-approved navigation milestone. Inconclusive is not disconnected. Do not replace the router or implement heavy-unit fixes in MARCH1. Lower march CPU may free whole-frame headroom, but does not automatically increase the router budget or fix reachability/queue delays. No path-budget changes without separate evidence and approval.

<a id="move-march1--replace-distant-infantry-execution-next"></a>

### MOVE-MARCH1 — Replace distant infantry execution

**Source implemented — awaiting owner validation.** The Test Clash pilot executes
staggered 9–12-tick direct legs for steady-speed Circle Infantry on mixed
terrain. Local surface speed, concealment, directional slope and swept
clearance use existing authorities. Ineligible soldiers use the HORIZON1
fallback where applicable. The pilot reuses existing terrain preparation. See the [benchmark guide](../../BENCHMARK/README.md#move-march1--distant-infantry-march)
for capture and verification requirements.

Source review by Codex on 097205a0 and owner direction on 2026-12-06 supersede the old next-step Horizon/parallel priority. Make soldiers lazy about decisions, not physical simulation. Replace the eligible HORIZON1 execution chain, rather than wrap it in another cache or guard layer. Keep Original, CRUISE1/2 and HORIZON1 selectable as comparison baselines; do not physically delete their code or change defaults until owner acceptance. One mutually exclusive MARCH1 backend in existing movement controls, dormant when not selected. No new global configuration or job framework.

- Initial direct-pursuit pilot: ordinary Circle Infantry, distant from contact, live eligible ground target, no special movement/order/structure/recovery override. Architecture based on capability/eligibility, not permanent Circle-only special casing. Use current router at scheduled decision time to choose a short fixed march leg (heading/destination, expiry, effective field/profile and minimal execution inputs). Start conservatively with a bounded interval (e.g. 12 ticks, maximum 30 only with adequate bounds; choose and document actual policy). Schedule/stagger decision refreshes without freezing or postponing safety-critical work. Keep current targeting cadence and autonomous combat. Do not require target to stay inside the old full pursuit capsule every movement tick; distinguish pursuit freshness from legality of the actual local sweep.
- On a valid march tick, use a small execution path that bypasses full intent/range/Steer, old scheduled-guidance/endpoint/progress chain and unnecessary repeated direction/speed work. Keep cheap liveness, order/lifecycle, field/revision, contact and actual sweep checks where necessary. Fixed heading/leg may intentionally produce bounded distant trajectory changes; no change to authored speed, SIM60, acceleration/braking, contact or weapon timing. Preserve immediate ordinary fallback on interruption, expiry, concealment-sensitive detection, uncertain safety, crowd recovery, orders, unsupported terrain and arrival. No double movement or double decision chain on successful march visits.
- Reuse existing positive clearance/PROD1 and prepared gradient/surface owners. Prove the actual continuous swept footprint and boundary legality independently of target motion; check both actual start and end unless a rigorous bound covers every intervening displacement. Include separation, shoves, dynamic field changes, footprint/permissions, bridge and escape rules; exact fallback whenever unknown. No duplicate full-map proof cache, no unchecked extrapolation, no new NavMesh/flow field. Keep PROD4/SEP-A.3 unchanged. Use exact terrain triangle/plateau facts and directional slope factors only while valid; ground final accepted positions after separation, preserve mutable surface/forest/wreck/barricade effects and render dirtiness. Hoist absent-feature/type constants, use steady-speed arithmetic only if arrival/braking excluded. If a shortcut costs more than it replaces or cannot be proven, omit it.
- Consolidate duplicate progress tracking only when existing stall and sidestep response is preserved; one authoritative observation including actual accepted movement, separation, clipping and other displacement. Reuse existing recovery; do not simply disable sidestep. Prefer cheap existing validity reads or authoritative writer invalidation, no all-army scans, per-target fanout or per-unit allocations. Preserve target detection where concealment matters. Final combat uses live post-separation positions. Keep stateful effects and ordered commits serial.
- Preparation: reuse existing LOAD2/terrain owners; direct-indexed static facts only if they replace repeated work and justify memory/time. Up to ~5–10 s useful preparation accepted; no artificial delay, new loader or duplicate map. Bound slices, publish complete immutable data, revision/reset handling; report prep/peak/retained memory.
- Include a short replacement ledger: old operations removed from ordinary march visits, operations retained and why, actual new per-tick reads/checks, costs moved to renewal/preparation, and any duplicated path left. A reduction in total elapsed CPU, not merely bypass counts, decides success. Reuse existing F6/F7 capture and bounded exact verification; count march enrollment/visits/renewals, exits/fallbacks, actual geometry, preparation, total movement/tick cost and route queue delay. No separate diagnostic-only milestone. Verify nonzero exact-reference comparisons, zero unsafe mismatches, fail closed. Legitimate clipping is allowed.
- Owner acceptance: matched HORIZON1/MARCH1 same-build, map, seed, deployment, camera, simulation ticks, settings, active population; PROD1/4 ON, PROD2 OFF, SEP-A.3/4, SIM60, legacy engagement initially. F6 normal performance separately from F7 attribution and verification ON. Start sustained Circle march, include rolling terrain, funnel/bridge, dense combat transition and dynamic invalidation; then representative 5000 mostly infantry/archers. Require lower elapsed movement and whole-tick cost incl renewal/guards/fallbacks, responsive progress, safe sweeps, preserved combat/terrain behavior, achieved Hz/skips and frame lows. A .5 us saving at 5000 active and 60% eligibility is 1.5 ms/tick before overhead; illustration, not a predicted saving. No guaranteed FPS. Source review + one basic build if practical; owner does extensive runtime validation. One focused commit, devlog, status and handoff update.
- Exclusions: no parallel integration, SIM30, broad route overhaul, heavy-unit workaround, new targeting scheduler, new general cache or separate profiling milestone. Exact melee out-of-range rejection before detection is a promising distinct simplification, but keep outside first pilot to isolate measured benefit. Do not generalize to waypoint/ranged units until direct pilot evidence.

### MOVE-BRAIN1 — Low-frequency autonomous decisions

**Source implemented; preliminary owner evidence, matched validation and safety pending.** The opt-in SIM60 Test
Clash backend reuses MARCH1 legs and the existing acquisition pass for
staggered half-second tactical decisions. Direct march and verified detour
execution retain live physical checks and transition back for nearby combat,
orders, blocked movement, route ends and forced displacement. Combat keeps
its current timing and can reject distant ordinary melee before detection.
See the [benchmark guide](../../BENCHMARK/README.md#move-brain1--low-frequency-autonomous-infantry-decisions)
for validation. Specialist route budgets are independent of this work.

**2026-12-06 — First owner BRAIN1 Deep evidence (implementation 3382fc9).** 512 map, seed 12345, 1,908 → 1,112 units (1,558 → 776 Circle), 1,231 ticks / 20.54 s, zoom 251.5, speed 1x, BRAIN1 active, PROD1/4 ON, PROD2 OFF, legacy engagement, SEP-A.3/4, normal one pass/budget 32, walker pass-over ON, verification OFF. 73.0 FPS, 35.0 1% low, 59.9 Hz / zero skipped, tick 7.074 ms (worst 15.390), movement 4.817 ms/tick, Basic Infantry estimated 2.27 us/active visit, separation .885, targeting .426, queued routing 4.471 ms/tick (separately timed; do not add to tick total). BRAIN1 executed 654,881/1,453,496 Circle visits (45.1%), 31,719 legs, 23,289 scheduled acquisitions (.96 per all Circle visit-second, not a direct measure of eligible cadence), 21,679 current-target detections, 18,238 navigating visits, 680,068 early combat rejects; shared PROD1 certified 649,236/654,881 (99.1%), 5,645 exact fallbacks, zero reported clipped Brain legs. HORIZON1 fallback remains active; direct/following geometry 476,135/225,418, refinement 1,441,141. Compared descriptively with earlier HORIZON1 PROD2-OFF Deep evidence (5.606 ms/tick movement, 2.56 us/Circle visit, 8.358 ms tick), movement is ~14% lower and Circle estimated cost ~11% lower, but populations/settings and capture windows are not matched; no causal speedup or correctness acceptance. All exact verification comparisons zero. Routing remains a separate major issue: 5,442.533 ms refinement total, tanks + Monolith 5,321.105 ms (~97.8%); Monolith zero movement requests, 1,223 waiting visits, 34 starts, one solve, 28 inconclusive and five expired. Inconclusive is not disconnected. Route queue peak 145, oldest peak 147 updates. Next: same-build matched BRAIN1/MARCH1/HORIZON1 Shift+F6 and F7, sustained 5,000 Circle march and mixed/near-contact/detour scenarios, separate nonzero exact verification; no expansion/default change before acceptance.

### MOVE-BRAIN2 — Shared autonomous decisions

**Source implemented, awaiting owner validation.** Stable ID phases extend
the 30-tick tactical cadence beyond retained Circle march legs. Ground
acquisition, aircraft target selection and autonomous hull gun searches
use existing owners and preserve execution timing. Ground movement may
reuse distant detectability and returns to live checks near combat.
Autonomous Engagement remains independent. Its weapon-aware ranged
decisions and explicit command paths retain their original behavior.
See the [coverage and mixed-army validation guide](../../BENCHMARK/README.md#move-brain2--shared-autonomous-decisions).

#### MOVE-BRAIN2.1 — Nearby enemy scan cadence

**Rejected — Removed.** Two owner captures estimated nearby-check CPU
savings of −0.182 and −0.186 ms/tick. The rollback restores the original
BRAIN2 nearby-enemy check for march enrollment and execution. The universal
2 Hz tactical decision cadence remains in place.

### MOVE-CORE1 — Simplified autonomous Circle Infantry

**Source implemented. Awaiting owner validation.** Select **CORE1 — Simplified Autonomous**
in Test Clash under Debug → Simulation & Combat → Experimental Movement.
The existing default and other backends remain selectable. In SIM60 Test
Clash, Circle Infantry on ordinary autonomous orders use CORE1. Guarded or
structure-objective scenarios, manual or opening orders, custom target
filters and incompatible Circle loadouts use established behavior.

The existing acquisition pass assigns 15 stable ID cohorts at 30 Hz. Each
soldier reconsiders its target and destination at 2 Hz, retains an incumbent
while another route is pending, and follows a dead target's last known
destination while seeking a replacement. Existing local and pursuit
searches supply bounded candidate work, connectivity can rule out a
candidate, and the production router validates an approach before a
replacement is adopted. A cached or queued result can take several
acquisition beats to become usable. The bounded search can miss a better
candidate, and a blocked soldier may still wait for the production queue.

The movement pass advances retained waypoints and uses shared acceleration,
terrain speed, immediate PROD1/exact movement clearance, facing and
grounding. Changes to the movement field invalidate the instruction's route.
Existing SIM60 separation, PROD4, melee contact and combat remain in use.
No extra map preparation is required. Check F6 and F7 captures for decision
rate, route reuse and costs alongside total tick CPU and skipped ticks.

Compare Original, BRAIN2 and CORE1 with matched terrain, deployment,
camera and simulation settings at 1,000, 2,500 and 5,000 active soldiers.
Test steep ground, river and bridge traversal, rock detours, tight melee
congestion, continued pursuit after a target dies and live commands.
Judge performance by total CPU and achieved SIM60. Gameplay and measured
savings remain pending. See the [capture guide](../../BENCHMARK/README.md#move-core1--simplified-autonomous).

### MOVE-CORE1.1 — Route retention and navigation simplification

**Source implemented. Awaiting matched owner validation.** The owner's
initial 512-map comparison with 2,069 Circle Infantry kept SIM60 without
skips on BRAIN2 and CORE1. Movement CPU fell from 3.397 to 2.722 ms/tick
and total simulation CPU from 5.719 to 5.413 ms/tick. Targeting rose from
0.485 to 0.731 ms/tick and queued routing from 0.918 to 1.544 ms/tick.
Peak route queue fell from 1,450 to 468 while refinement searches rose
from 262 to 880. Average FPS increased from 167.4 to 177.2. CORE1 logged
61,652 decisions, 58,747 navigation probes, 54,249 instruction installations
including direct travel, 6,523 retention events and 18,300 target changes.
The original capture could not attribute the installations to specific causes.

CORE1.1 starts with a 2-world-unit horizontal drift threshold for direct
instructions. Detours keep their remaining corners while the incumbent moves.
At the final corner, a drifted destination requests an updated approach on
the next tactical decision. Reaching an obsolete stopping point also
triggers an update. Closer reachable replacements may reuse a detour
after the production router validates the final approach. Pending requests
use the existing sector keys and deduplication. A failed or pending probe
leaves the old legal route available. A long detour can still delay
redirection to a moving incumbent while it has waypoints left.

Shift+F6 and Shift+F7 report route probes and installations by initial
acquisition, target switch, drift, obstruction, completion and geometry or
settings. Direct updates, queue admissions and pending reuse are shown
alongside route retention. Compare matched 15-second Shift+F6 captures
before and after CORE1.1 at about 2,000 Circle Infantry, then at 5,000 if
total CPU improves and movement and combat remain sound. Use Shift+F7 for
attribution. The counts alone do not establish a speedup.

**2026-12-07 owner evidence:** CORE1.1 retained provisionally. Owner observed natural movement in CORE1. F6 CORE1 vs CORE1.1 (512 seed12345, 2069 vs 2110 starting Circle, 15.54 vs 14.61 s, camera changed): total tick 5.413→5.180 ms, movement 2.722→2.660, queued navigation 1.544→.138, peak queue 468→5, refinement starts 880→151 (all 151 solved), corridor calls/sec 37,033→4,813, decisions 61,652→58,876 at 2 Hz, retention events 6,523→28,807, both SIM60 zero skips. Different deployment/camera/windows preclude controlled speedup attribution; exact verification OFF and bridge/5k validation pending. Owner requests first Triangle Archer expansion next, preserving CORE1.1 and physical rules.

### MOVE-CORE2 — Ranged unit foundation (Triangle Archer)

**Reverted — rejected following owner testing.** Owner testing found stationary unit clusters, circling and excessive navigation workload. The rollback restores the pre-CORE2 implementation. See the [historical plan](MOVE-CORE2.md).

### MOVE-MARCH2 — Conditional expansion and consolidation

If the March/Brain pilot achieves meaningful net savings and safe behavior, extend the same execution kernel to compatible Square Infantry, waypoint legs and other ordinary ground units as their dependencies permit. Prioritize common infantry/archers, not per-unit forks; preserve ranged standoff, detection, firing, route corner and arrival semantics. Consolidate overlapping cruise/progress/proof paths with owner approval; retire redundant experimental code only after comparison and explicit acceptance. Any further prepared terrain facts belong here only if measured residual costs warrant them. No speculative MARCH3 cache milestone.

### MOVE-HORIZON2 — Conditional renewal burst control

Only if measured horizon renewal spikes remain. Shorten/stagger safe windows and budget nonessential work while preserving immediate safe fallback, never run expired guidance or freeze soldiers. Avoid a new scheduler. Profile non-movement and render budget after Horizon1 using current build (including independent off-screen LOD changes); SIM30 and parallel integration remain conditional, compare measured residual costs before choosing either. No implementation authorization here.

### MOVE-CRUISE3 — Parallel integration (existing MOVE-PROD5)

**Deferred candidate — CRUISE3 / PROD5 (one coherent parallel movement implementation, not another speculative optimization layer).** Latest paired ~3.2k measurements justify investigating independent integration; they do not prove a specific parallel fraction. Start from the accepted serial execution backend (MARCH if accepted) and keep SIM60; the older CRUISE2 comparison contract below is historical and must be updated to the chosen baseline. Read actual MovementSystem (current shared execution after scheduled/full decisions, TravelSpeed, MeleeSteer, SlopeSpeedFactor, ClipMove, wreck handling, Position/grounding writes), navigation/follower/cruise proof owners, UnitState, terrain/gradient and separation worker implementation. Audit all cross-unit reads, mutable state and engine-thread calls before extracting the independent kernel. Keep router/target/intent decisions, route admissions, effects and mutable side effects serial; parallelize genuinely independent integration on immutable/stable inputs in reusable disjoint ranges, with deterministic ordered publication and serial fallback for unsupported/dynamic cases. Account for old sequential position visibility: snapshot semantics are not automatically equivalent; preserve or explicitly document and validate differences, do not silently alter combat or same-tick wakeups. Preserve exact ClipMove and proof tolerances, per-profile slopes/footprints, local avoidance/stall/contact, all terrain and combat effects. Do not share unsafe diagnostics counters, mutable dictionaries, scene-tree objects or lazy proof creation across workers; prepublish immutable data or use serial fallback, worker-local counters and bounded deterministic reduction. Reuse SEP-A.3 bounded worker pattern, avoid simultaneous oversubscription, per-unit tasks, per-tick allocation, duplicate loops or a new generic scheduler. One optional selectable CRUISE3 backend (CRUISE2 serial retained), worker selector consistent with existing convention; default Original unchanged. One-worker equivalence against CRUISE2 first, then 4 workers (owner's current setting), optionally 8 if warranted; serial fallback for small workloads. Measure total wall-clock movement including preparation, snapshot/copy, dispatch, join, ordered apply, fallback and downstream costs, not only worker kernel. Use current 3175 preset for same-camera F6 CRUISE2/3 and then 5000 active mostly infantry/archers, representative forest/rolling/detour and close combat; measure FPS/1% lows/skips/achieved Hz, actual movement CPU, route workload, legality, progress and outcomes. Target 5k active SIM60, no promised speedup. 8.056 ms measured movement at ~3.2k is not all independent; the 60% parallel share illustration was hypothetical. If only small independent fraction or semantics require costly synchronization, report limitation and retain serial. No new cache/pathfinder/flowfield/GPU, no SIM30 or balance changes, no new standalone profiling milestone; later conditional SIM30 and consolidation unchanged.

Conditional after HORIZON1 and remaining integration profile; use the cheapest accepted backend, not necessarily CRUISE2. Keep router/decision scheduling serial until independently proven thread-safe. Review sequential target/observer position reads, melee grid and state, mutable obstacle/damage/forest/wreck/barricade/trample state, grounding and dirty writes. Snapshot/double-buffer positions and immutable inputs only where gameplay semantics allow, use reusable bounded disjoint worker ranges and one stable apply/reduction; preserve ordering of stateful effects serially. Snapshotting may change behavior relative to sequential baseline; test explicitly. Reuse SEP-A.3 worker scheduling patterns and coordinate worker limits/dispatch/join; no new job framework, Godot scene-tree worker writes or racing mutable dictionaries. Start with 1 vs 4 workers and serial fallback, report end-to-end cost including snapshot, dispatch, join, apply and contention. Existing MOVE-PROD5 contract below remains binding.

### SIM30-PILOT — Alternative fixed-step rate and smooth interpolation

**Source implemented. Awaiting owner validation.** Benchmark and Test Clash
offer SIM60 and SIM30 under Simulation & Combat. The choice is latched at
battle start. SIM60 remains the default. Test Clash keeps the requested
rate as a session preference. The separate Fortress Defense simulation
keeps its own clock.

SIM30 supports Original and CORE1.1 Circle Infantry, with CORE retaining
15 staggered cohorts on the shared 30 Hz acquisition clock. CRUISE1/2,
HORIZON1, MARCH1 and BRAIN1/2 fall back to Original at SIM30. PROD1/4 can
remain active independently. Existing movement sweeps, terrain restrictions,
grounding, separation passes and projectile sweeps use the active step.
The existing elapsed-time Normal separation cap scales with the step.
Per-pair, Hard and workload limits keep their existing meanings.
Melee recovery tick counts are rounded up to preserve their duration.
Primary and Dreadnaught gun cooldowns carry the fraction of a tick from
the expiration frame into the next interval when firing immediately.
Router work and expiry continue on router updates, with no scaling by SIM Hz.

Smooth Motion uses the existing ground-soldier position and facing
interpolation when enabled. Hard separation disables it as before.
Aircraft and projectiles remain simulation-tick visual updates. Animation
and transition effects without pose history may still show coarser updates.
Timing quantization, larger projectile sweep chords and fewer contact
samples need in-game comparison. Use equal simulated durations and report
CPU per simulated second alongside achieved Hz, skips and FPS. See the
[Benchmark guide](../../BENCHMARK/README.md#sim30-pilot).

### Owner acceptance for the complete sequence

First same-build matched A/B at 1.1k marching, then 5,000 simultaneously active primarily melee/archers, open plus forest/rolling terrain, repeat on obstacles/bridges, target changes, near-contact battles, terrain revisions, reachable detours and disconnected heavy-vehicle case. Match map/deployment/seed, camera, settings, simulated tick windows and active population. Preserve separate verification ON runs; zero mismatches with nonzero comparisons and no newly illegal positions, not zero ClipMove clipping (legitimate clipping is expected). Check progress, stall/overlap, reaction latency, movement speed, kill totals/battle duration and replay differences. Claude suggests median positional divergence under .5 world units at 30 simulated seconds and battle metrics within a few percent as illustrative comparison targets, not strict proof of correctness: compare surviving matching IDs, deterministic controlled marches separately from chaotic combat. Report any intended behavior difference; never hide it in performance results. Reject or refine if savings do not survive accounting for guard/renewal/snapshot/diagnostic costs. Use F6 and normal FPS separately from Deep; keep 16.667 ms tick budget distinct from rendered frame budget. No source implementation, default change or acceptance follows from this plan alone.

## 5. Common validation and measurement

Use actual Level Editor Test Clash saved deployments. Keep map revision, seed, composition, deployment, camera/zoom, time of day, renderer/effects, game speed, profiling, power profile, separation settings and engagement preset fixed. Change one experiment at a time. Hot switching is excellent for visual troubleshooting, but it cannot undo changed positions/casualties; restart the same preset for performance comparisons. Match simulated tick counts and comparable active-population trajectories, not just wall seconds, particularly below SIM60. Prefer repeated alternating runs (Original, variant, Original) if noisy. Record cold preparation and warm battle separately.

Suggested owner sequence: flat 1k–2.5k, 4–5k dense infantry, same 4,039 mixed-unit terrain-heavy preset if available, scattered rocks, dense forest, river/bridges, cliffs/steep slopes, narrow passages, tanks/cavalry/artillery plus infantry, stationary ranged/held units, dynamic wrecks/forest destruction and reinforcement/reset. Keep separation fixed at one backend/worker setting for movement comparisons; separately test interactions after an individual improvement is accepted. 5,000 active is primary; no requirement to run 10k. Avoid expensive owner-unrequested regression campaigns.

Record simulation ms/tick, movement exclusive and nested costs, separation application/scan, exact and logical query counts, sample overhead, hit/fallback/rebuild rates, prep/memory cost, FPS, 1% lows, worst tick/frame, achieved Hz, skipped ticks, starting/ending count, and qualitative progress/route waits, stuck/jitter, illegal movement and overlap. Reject improvements that bypass correctness, freeze units, weaken slope/footprint rules, silently reduce simulation frequency, or merely defer work beyond the capture. Only the separately authorized SIM30-PILOT may intentionally change the base rate. SIM60 budget ~16.667 ms/tick is not a full rendered-frame FPS guarantee. A 50% reduction of the observed 11.611 ms movement would illustratively reduce 19.029 ms/tick to 13.224; not a prediction.

## 6. Workflow

Use one focused commit per approved milestone, append devlog on source changes per repository policy, update this status and handoff with owner evidence, push main unless directed otherwise. No extensive AI runtime benchmarking; owner performs Godot acceptance. Keep nav graph redesign, quadtree/regions, walker mechanics, balance and GPU compute out of this work unless separately authorized. Read the master roadmap before overlapping NAV-CACHE work. Do not implement a later milestone just because it appears here.
