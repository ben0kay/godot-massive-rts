# MOVE-PROD — Experimental production movement optimization roadmap

**2026-12-03 · Planned · Owner requested roadmap and handoff, not implementation of all milestones.**
Repository: `ben0kay/godot-massive-rts` · main · Godot 4 .NET/C# · SIM60.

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

- Original / Reset to Original button disables all experimental movement options, not separation or engagement. Original is the permanent baseline; all experiments default off.
- Add one independently selectable control per implemented compatible optimization. Alternative algorithms for the same operation use a mutually exclusive selector. Explicitly show prerequisite dependencies and prevent incompatible combinations. Do not offer nonfunctional future options or an All Experimental preset before compatibility is established.
- Maintain one authoritative battle-owned requested/active configuration, with relevant defaults in existing SimulationSettings or the appropriate owner. Avoid duplicate independent UI state or unrelated settings frameworks. Keep existing modes and saves compatible.
- Apply requests at a safe simulation tick boundary; never switch while jobs or authoritative writes are in flight. Preserve unit state, targets, orders, routes, health and positions. Turning off cannot undo already accepted motion. For cache-dependent experiments, show Pending / Preparing / Active / Fallback / Error and continue using the safe baseline until ready. If hot activation cannot safely be supported, document the specific restart requirement rather than pretend it is live.
- Inactive variants do no query, dispatch, buffer clearing, background cache build or per-unit diagnostic work. Bound memory and preparation; dispose or retire unused resources safely. Avoid per-unit nodes, tasks or per-pair allocations.
- Keep separation backend and worker count, and engagement preset, independent. Original movement must work with Original separation or SEP-A.3. Optimized 2 Hz is a restart-applied engagement preset; do not change that system here.
- Other modes remain on their existing defaults. Audit common call paths; do not silently activate an experiment in Campaign, Skirmishes or Fortress Defense.

## 4. Ordered milestones

All milestones planned as of this handoff. Implement one explicitly authorized milestone at a time. The owner tests each, records the results, then chooses keep/refine/retire before the next. Never turn experimental movement on by default based on build success.

| ID | Scope | Gate |
| --- | --- | --- |
| MOVE-PROD0 | Experimental foundation and detailed movement attribution | First; instrumentation only, behavior unchanged |
| MOVE-PROD1 | Conservative open-space fast paths | Attribution supports meaningful clearance work; exact proof |
| MOVE-PROD2 | Shared traversability/clearance proofs | Existing NAV-CACHE1 and dynamic invalidation foundations ready |
| MOVE-PROD3 | Redundant query elimination | Measured repeat rate and exact semantic equivalence |
| MOVE-PROD4 | Separation correction clearance reuse | Only reuse accepted query improvements; preserve pair solver |
| MOVE-PROD5 | Bounded parallel movement proposals / read-only queries | Thread-safety audit and remaining CPU evidence |
| MOVE-PROD6 | Consolidate owner-accepted combination | Matched whole-game results; separate approval for defaults |

Sequence is provisional after MOVE-PROD0. If the evidence favors query reuse before precomputation or identifies a different hot loop, revise the roadmap instead of forcing the proposed algorithm. Avoid parallelizing work that can be removed more cheaply. The existing master roadmap controls shared prerequisites and implementation ownership.

### MOVE-PROD0 — Experimental movement foundation and performance attribution

**Next recommended Codex task.** No optimization algorithm, terrain cache, query semantics change or new threading in this milestone.

1. Audit the production movement pipeline and all important call sites for movement field selection, steering, route following and corridor revalidation, direct pursuit, final clipping, height/slope/speed adjustment, position application, melee hold/sidestep, opening orders, trample and grounding. Identify which callers contribute to total obstacle queries, including separation application, routing and sight. Separate actual measured costs from guesses. Check existing cached proofs and repeat tracking before proposing new ones.
2. Add the minimal Test Clash Experimental Movement section and shared requested/active config foundation described in section 3. Initially expose Original baseline and a meaningful optional detailed attribution control/status; no dummy backend. Make the instrumentation opt-in or capture-scoped and restore pre-capture settings afterwards. Preserve existing Shift+F6 behavior.
3. Extend PERF-CAPTURE2 with movement phase totals in ms/sim tick, raw totals, relevant call/sample counts and ownership. Attribute route following/corridor validation, movement intent and range math, field/profile lookup, clipping and alternative motion, terrain/slope calculation, final state writes, and residual cost where source boundaries permit. Preserve existing sidestep, melee hold, cavalry, engagement and grounding measurements; clearly mark nested costs, avoid double counting. Report calls by movement, separation, navigation and other relevant stages, distinguishing logical requests from underlying exact tests. Prefer bounded sampled timing or phase timers over a stopwatch per hot query. Do not claim uninstrumented residual is one particular operation.
4. Record requested/effective movement options, profiling mode, existing separation backend/workers and engagement mode in capture metadata. Mark captures mixed/invalid for A/B if behavior-affecting settings change. Report sampled versus exact counts/costs, overhead, capture duration/ticks and skipped ticks. Show useful active/pending status without per-frame expensive rebuilds.
5. Document call graph, known reuse and mutation points, top remaining hotspots from owner follow-up captures, and candidate safe boundary for next optimization. Include actual test menu path and capture instructions. Stop after this milestone; wait for owner reports before proposing a specific fast-path representation.

Acceptance: with experiments absent/off, movement rules, ordering, budgets and gameplay remain unchanged. Existing captures continue working. A flat and terrain-heavy saved battle produce interpretable phase attribution, without claiming a performance win from instrumentation. Owner will test; one build if practical, otherwise focused source review per CodePreferences.

### MOVE-PROD1 — Conservative open-space fast path

Optimize a measured hot exact query or movement acceptance path, not the entire solver. If the full swept footprint is provably inside a region clear for the actual field/profile/revision, return the same result the original query would produce. Otherwise use the original exact path. A centre or endpoint being free is not proof of a free segment. Preserve boundary clipping, slope restrictions and penalties, bridge/trench openings, water, tier-dependent forest/terrain permissions, interior-escape semantics and dynamic blockers. Do not use visual distance/LOD or distance from enemies as a proxy for clearance. Reuse existing index/bounds if feasible; any new static proof data must share the NAV-CACHE1 owner, not a competing field. Include full footprint and numerical tolerances, including diagonal/near-edge/zero-length segments.

Independent toggle; report attempts, certified hits, exact fallbacks, verification mismatches and total elapsed including preparation. Compare original and optimized on identical query inputs in a small bounded verification mode. On discrepancy, prefer original, surface it and investigate. No weaker collision precision in exchange for speed.

### MOVE-PROD2 — Shared traversability and clearance caching

This is the movement consumer of existing NAV-CACHE1 / static preparation and NAV-PERF2A/B dynamic overlay, not a new cache project. Reuse exact compatible proofs across units with equivalent effective movement profiles (footprint, tier, slope angle and applicable permissions/field semantics). Positive/negative proof identity and full swept region coverage must be explicit. Do not quantize arbitrary positions or profile attributes into unsafe equivalence; a lattice node does not certify a whole tile or diagonal. Uncertain, stale, missing or changing data falls back to the exact query. Respect bridge gaps, destructible forests/walls, wreck creation/removal, revisions and newly spawned types. Scope/prewarm only needed profiles and tiles; cap memory and cold/warm build costs on 256/512/1024 maps. Do not recreate the historical long Fight delay. Report actual cache coverage, dynamic invalidation, builds, memory, fallback and total elapsed. Independent toggle only after dependencies ready.

### MOVE-PROD3 — Redundant obstacle-query elimination

Audit repeated queries within/between movement stages and existing route/corridor/waypoint reuse. Establish measured repeat rate and useful cost before adding memoization. Reuse only exact matching inputs and semantic result or a conservative proven implication, including query kind, direction when relevant, full endpoints, footprint, field/profile identity, geometry revision, and any interior-escape/fallback policy. Do not treat a boolean corridor result as a clipped position without proof. Invalidate when movement, goal, profile or obstacles change. Preserve route queue admission, partial-route behavior, attack approach and movement ordering. Keep NAV-PERF-REFINEMENT1B's request-local node memo separate; reuse existing mechanisms rather than add duplicate caches. Measure bookkeeping versus saved work. Independent toggle, bounded lifetime and memory.

### MOVE-PROD4 — Separation terrain acceptance

Apply only successful, compatible proof/query improvements to the existing separation Apply/clearance path; separate enable switch so movement and separation effects can be isolated. The A.3 parallel pair scanner is not the target. Keep original normal/strong-enemy/hard modes, contact damping, tier shove, trample, allied yield, gap/budget/caps, correction order and existing legal terrain clipping. Maintain grounding, wreck handling, dirty flags and authoritative writes. Preserve serial application semantics; positions may have changed since voluntary movement, so a previous accepted move does not certify a separation displacement. Validate mixed-footprint pushing at walls, bridge edges, slopes and dynamic wrecks. Capture application clearance cost separately for Original and A.3.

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
