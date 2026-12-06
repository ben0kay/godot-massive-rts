# Movement optimization — conversation handoff and benchmark history

**Updated 2026-12-06 (owner local) · Resume here in a new ChatGPT or Codex conversation.**
Companion: [MOVE-PROD roadmap](MOVEMENT-OPTIMIZATION-ROADMAP.md). This is a condensed factual handoff from owner discussions and supplied captures, not a full transcript or implementation authorization.

## Resume snapshot — latest state (read first)

- **Latest owner direction:** Stop stacking optimization layers. HORIZON1 has preliminary owner evidence. MOVE-MARCH1 is source implemented and awaiting owner validation. It replaces the eligible distant Circle execution chain with a short fixed leg and cheaper SIM60 integration. MARCH2 conditional. Keep Original/CRUISE1/2/HORIZON1 and existing defaults for comparison, PROD1/4 ON PROD2 OFF, SEP-A.3/4. See [next contract](MOVEMENT-OPTIMIZATION-ROADMAP.md#move-march1--replace-distant-infantry-execution-next). HORIZON2, CRUISE3 and SIM30 deferred. Separate autonomous navigation responsiveness remains a priority; no heavy route changes in MARCH1.

- QT1 rejected/removed; REGIONS1 and REGIONS1A source implemented. Retain exact collision, existing router, PROD1/4, SEP-A.3 and loading/capture controls.
- BENCH-MOUNTAIN1 is the owner's new saved high mountain preset: 384x384, 800 units including six tanks. OFF vs ON refinement 5.078 -> 0 ms/tick, routing 5.673 -> .032 ms/tick, starts 368 -> 0, pops 1,338,880 -> 0. Both SIM60, no skips. Zero budget unknowns ON, 20.194 ms build work and 600,576 B retained. Performance objective met; wider correctness pending. FPS 133.2 -> 271.5 observed with different zoom. Full measurements and settings below.
- Claude follow-up received: direct-pursuit/route-following corridor cost 2.716/1.543 sampled ms/tick. MOVE-PROD2A/B source implemented, awaiting owner validation: conservative EDT field + positive continuous corridor certificate/margin reuse in existing ApproachMemo; C paused after mixed PROD2 results. Reachable detour and legal fire/alternative-target tests still pending. NAV-REGIONS2 deferred unless real reachable refinements costly.
- Owner accepts up to ~10 s useful pre-battle prep for smoother gameplay. Primary target 5k mostly infantry SIM60. No quadtree or duplicate cache.
- Follow [master sequence](../../claude-optimize.md#ordered-implementation-and-ownership); read AGENTS.md and mandatory documents and inspect current main.

## Owner decisions

- Practical production target ~5,000 simultaneously active soldiers; 10k was a successful optional lab stress test, not a production requirement.
- Keep SEP-A.3 only as the preferred lab separation research variant, with 4 or 8 workers. Keep Original permanently selectable; do not pursue A.3.1 now. Production A.3 is optional and Original remains default.
- Owner tests extensively in Godot and wants one milestone at a time, independently switchable, without reverting/rebuilding to compare algorithms. Maintain SIM60 as baseline, exact terrain collision and per-unit slope/footprint permissions. Later SIM30 pilot is conditional and separately authorized.
- Owner initially asked about moving next to movement research in Movement Lab, then explicitly chose actual levels/Test Clash instead: "this might be better for me jiust to test in my actual level instead. but done so i can hotswap the different movement milestones incase one is worse. etc."
- Preferred design: actual Test Clash Debug → Simulation & Combat → Experimental Movement, individual compatible optimization toggles, mutually exclusive alternatives where necessary, Original reset, requested/effective state and safe tick-boundary hot switching. Cache-dependent changes may need preparation; restart only if unavoidable and clearly labeled. Keep separation and engagement independent.
- MOVE-PROD0 is **Source Implemented — Awaiting Owner Validation**. Use **Shift+F6** for PERF-CAPTURE2 and **Shift+F7** for PERF-MOVEMENT-DEEP1 in Test Clash. Compare matched simulation ticks and keep the camera, roster, separation and engagement settings fixed. The deep report includes collection overhead and is for attribution.

## Separation research chronology

Independent Movement Lab has modular target/engagement/movement/navigation/terrain/separation stages. Original SEP-A is the stable lab reference. Earlier SEP-B (directional probing) stalled, C (soft repulsion) overlapped excessively, D (predictive avoidance + physical) had similar quality but higher CPU; retired from the main dropdown, source retained. A.1 collision math and A.2 group rejection did not establish improvement. A.2 rejected only ~0.97% of candidates in one run and preparation outweighed benefit.

A.3 parallelized pair scanning with balanced bounded worker ranges, lane-local corrections, synchronous join and stable reduction. It worked well visually in lab. A.3.1 slot-major reduction was tried, preliminarily slower, owner explicitly chose A.3 only. Preserve A.3.1 for historical research, not production integration. Detailed prior benchmarks in [lab-local separation roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md).

Owner rendered dense melee, flat, all Circle, seed 12345, 1x, combat on, two passes, budget 64, gap 0, cap .3, strength .8:

| Starting count | Variant | Separation ms/tick | Sim ms/tick | Avg FPS |
| --- | --- | ---: | ---: | ---: |
| 5,000 | Original A | 6.455 | 9.617 | 370.3 |
| 5,000 | A.3 / 4 | 3.971 | 7.052 | 534.1 |
| 5,000 | A.3 / 8 | 3.720 | 6.785 | 588.0 |
| 5,000 | A.3.1 / 8 | 3.990 | 7.148 | 508.2 |
| 10,000 | Original A | 10.604 | 16.953 | 50.4 |
| 10,000 | A.3 / 4 | 7.489 | 13.943 | 100.2 |
| 10,000 | A.3 / 8 | 7.077 | 13.247 | 162.4 |

Populations declined and durations differed. 10k eight workers achieved SIM60 with zero skipped ticks. These are not matched fixed-tick results or production guarantees. No further lab separation optimization requested.

## Production transfer and UI lesson

SEP-PRODUCTION1 source commit `0f84f6b5f089ad61fe6bfde82fc8c3b91182a7b1` added optional parallel backend using actual production pair rules. It preserved original mode/tuning, one pass per production caller, serial authoritative application, strong enemy, weighted footprints, allied yielding, trample and exact terrain acceptance. Original remains default. Config: GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres, DefaultSeparationBackend=0, DefaultSeparationWorkers=0 (Auto).

Initial controls were mistakenly placed only in BenchmarkPanel's Live separation section; owner tests in Level Editor → Test Clash with a different visible Debug menu. Fix commit `d96ef882946ea494b726f84c76e47c15217f2694` synchronized those controls in **Debug → Simulation & Combat → Physical Separation**, via BenchmarkArena.Lighting.cs AddClashLightingDebug and BenchmarkPanel shared requested backend/worker state. Later captures confirm A.3 actually executes. Shift+F6 detailed PERF-CAPTURE2 reports requested and actual backend, worker counts, nested timings and setting changes. Do not repeat the wrong-panel mistake.

Optimized 2 Hz is a different system: Autonomous Engagement preset enables weapon-aware approaches, 2 Hz staggered planning, cached firing positions and ordinary-combat fast paths; it does not change SIM60 movement/combat frequency and requires restart. SEP-A.3 parallelizes pair scanning and can switch live. They can be selected independently. The owner reported similar FPS after reverting Optimized 2 Hz to Legacy on the slow terrain map, but did not supply the second full report; do not infer movement timings or causal equality from FPS alone.

## Actual production flat-map comparison

Owner supplied two 256 map, seed 12345 PERF-CAPTURE2 reports. Both start 4,541 Basic Infantry (Blue 2,291 / Red 2,250), 581 steps, ~9.67 seconds, 1x, engagement master off/legacy, one separation pass, budget 32, gap 0, cap .175, weighted true, allied yield true, strong enemy false, sidestep/hold true. Both no route planner and no obstacle field. Camera differed (79.6 vs 116.8).

| Metric | Original | A.3 / 4 |
| --- | ---: | ---: |
| End count | 3,486 | 3,478 |
| Avg FPS | 167.0 | 150.7 |
| 1% low FPS | 49.5 | 45.2 |
| Worst frame ms | 43.18 | 27.21 |
| Achieved Hz / skipped | 60.1 / 0 | 60.0 / 0 |
| Total tick CPU ms | 7.415 | 7.341 |
| Movement ms/tick | 2.389 | 2.558 |
| Separation ms/tick | 2.227 | 1.762 |
| Grid within sep | .325 | .348 |
| Scan within sep | 1.548 | .759 |
| Reduction within sep | 0 | .220 |
| Apply/clearance within sep | .342 | .354 |
| Targeting ms/tick | 1.476 | 1.613 |
| Combat ms/tick | .920 | .979 |
| Candidates | 29,099,528 | 29,115,951 |
| Budget hits | 25,291 | 33,109 |
| Overlaps | 9,409,975 | 9,409,376 |
| Penetration mean/max | .204/.765 | .205/.763 |
| Managed memory avg MiB | 10.56 | 18.67 |

A.3 had four effective workers, all 581 passes parallel; 1.14x peak candidate imbalance. Separation elapsed improved 20.9%, scan 51.0%, but overall tick only ~1%. Other subsystem costs increased. Camera difference and run variability confound FPS; do not claim A.3 caused reduced FPS or established a whole-game win. A.3 at 8 in this exact production workload has not been supplied. Physical quality in these captures is similar, not proof of complete equivalence.

## Terrain-heavy production capture — why focus changed

Owner pasted PERF-CAPTURE2 (20261203-213331), 256 map seed 12345, 27.24 wall seconds, 1x, camera zoom 90.4 → 132.7. Blue start 2,146: 2,005 infantry, 5 tanks, 135 archers, 1 light artillery. Red start 1,893: 1,840 infantry, 3 tanks, 2 tank destroyers, 1 light artillery, 32 archers, 15 cavalry. Total 4,039 → 3,079. A.3 four workers, all 1,294 passes parallel; Optimized 2 Hz on. Same separation settings as flat comparison. Report says 9.5 FPS, 1% low 6.7, worst frame 157.40 ms; 47.5 Hz achieved, 338 skipped, average tick 19.029 ms, worst tick 45.143 ms. GPU ~1.08 ms average HUD snapshot; this points primarily toward CPU simulation pressure in that capture, not proof all other frame cost is negligible.

| CPU attribution | ms/sim tick |
| --- | ---: |
| Movement (includes steering/planning) | 11.611 |
| Separation total | 3.806 |
| Separation apply/clearance (nested) | 2.738 |
| Separation scan (nested) | .501 |
| Separation grid (nested) | .301 |
| Separation reduction (nested) | .204 |
| Targeting | 1.404 |
| Combat | 1.289 |
| Grounding | .403 |
| Grid rebuild | .363 |
| Queued routing | .343 |
| Refinement search (within routing) | .319 |
| Projectiles | .089 |

Movement breakdown: sidestep ~.300, hold ~.139, cavalry .007, remaining ~11.165 ms/tick. Engagement planning .016 ms/frame (~.003 ms/tick), 1,012 decisions, 14,449 deferred. No field/router refresh in capture. Route queue final 466/2048 peak 571, oldest request peak 150 router updates; 395,053 cache misses/waits, 703 hits, 487 built, 0 failed. Existing reuse: shared 450, corridor 3,779,079, waypoint 159,442, finish 16,747. Refinement CPU total 412.591 ms, 110 starts, 100 solves, 9 inconclusive, 57,604 pops. Queue responsiveness is still a separate gameplay issue even though measured route-building CPU is small.

| Obstacle query | Total calls | Calls/sim sec | Estimated aggregate sampled ms |
| --- | ---: | ---: | ---: |
| Clip | 6,615,459 | 306,745 | 7,855.185 |
| Corridor | 2,141,344 | 99,290 | 3,698.607 |
| Sight | 513,975 | 23,832 | 716.365 |
| Circle | 56,951 | 2,641 | 58.455 |
| Sweep | 23,025 | 1,068 | 38.330 |

Clip + corridor ~8.76 million calls, estimated ~8.93 ms/tick combined across callers; **nested sample estimates, not additional tick CPU and not attributed solely to MovementSystem**. Capture enabled obstacle sampling 1/64 per kind, movement sampling, and targeting/routing timers; profiling adds overhead. Separation apply/clearance ~72% of separation; the stage includes more than exact queries. Total candidates 134,139,768, budget hits 3,444,030, overlaps 2,437,124, penetration mean/max .094/1.724, peak imbalance 1.00x. The original production terrain-heavy baseline was not provided in this conversation; do not attribute 9.5 FPS to A.3 or compare it as a controlled A/B to flat infantry. Owner said FPS was the same with Legacy engagement; full repeat capture missing.

**Interpretation:** movement is ~61% of measured tick CPU in this capture. Scanning collisions is already comparatively inexpensive. Need better phase/caller attribution of movement/clearance and proof reuse before choosing optimization. Avoid simply throwing more threads at movement or replacing the pathfinder. Historical navigation refinement bottlenecks were real in different workloads (see master roadmap); this capture does not prove all route work solved. The 19.029 ms tick exceeds the 16.667 ms SIM60 budget; halving movement would hypothetically yield 13.224 ms assuming no other changes, not a measured target or FPS promise.

## 2026-12-04 — Owner deep capture and revised priority

PERF-MOVEMENT-DEEP1, 256 map seed 12345, 1,495 → 914 soldiers, 1,138 ticks in 18.96 s, 102.5 FPS, SIM60 zero skipped, camera 42.0 → 79.6, Original movement, SEP-A.3/4, Legacy engagement (master OFF), walker pass-over ON. Tick CPU 9.427 ms; movement 5.953, separation 1.835 (apply/clearance 1.392, scan .245), queued routing .591. Sampled movement steering 2.475 (nested direct approach 1.409, detour/following .864), clipping 1.403, range .720, slope .276, profile .172 ms/tick. Estimated phase sum exceeds measured movement by .566 ms/tick; deep profiling overhead unisolated. No matched standard capture or 4k deep run yet. Do not treat these as precise normal-game costs.

- Voluntary clip 1,178,556 calls; 18,387 samples, 12.8 average BVH nodes, only 44 exact leaf tests and zero sampled blocked returns. At least 99.76% of sampled requests needed no exact leaf test.
- Separation clip 989,738 calls; 15,416 samples, 13.5 average nodes, 127 leaf tests; 15,314 clear (99.34%). Deep estimated movement/separation clip costs 1.473/1.300 ms/tick; these overlap parent timings. Broadphase traversal on clear steps is a promising target, not proven avoidable by any specific certificate.
- Direct pursuit corridor 712,433 calls, estimated 1.442 ms/tick; route-following corridor 399,637, .811; sampled blocked returns 5,770/11,222 and 3,312/6,356. Long corridors require different proof coverage from short clips.
- Geometry before profile filtering: 628 natural slope, 280 dense forest, 52 water, 30 rock rectangles; no live field refresh. Sampled leaf tests by source: slopes 7,120, rocks 5,347, forest 1,655, water 71; not CPU attribution. 2,584,016 profile lookups, 2,532,158 consecutive same-field/profile; small measured phase, no new cache justified alone. Observed exact clip repeats near zero with lossy 1/64 sampling; not proof of no repeats. Basic infantry dominates aggregate movement; refinement 950/963 solved, not proof all navigation problems solved.
- Proceed with bounded, reversible MOVE-PROD1 as the next experiment on this evidence. Keep Legacy engagement OFF for first A/B; engagement and separation remain independent. Obtain matched Shift+F6 off/on captures and optional Shift+F7 evidence, especially on the earlier ~4,039-unit preset, before accepting performance or advancing. Do not require a full quadtree or full-map cache before testing a small safe proof.

## MOVE-PROD1 delivery

**Source Implemented — Awaiting Owner Validation.** Use **Debug → Simulation & Combat → Experimental Movement** to enable the movement master and Open-Space Clearance (PROD1). Both default off. Tick-boundary switching preserves the battle. The panel reports readiness or exact fallback. The standard/deep controls are under Diagnostics & Profiling, and both shortcuts include movement experiment state and interval counters. Keep Autonomous Engagement off and SEP-A.3 at four workers for the first matched A/B. [Test protocol and proof limits](../../BENCHMARK/README.md#experimental-movement-in-test-clash).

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

## MOVE-PROD4 delivery

**Source Implemented — Awaiting Owner Validation.** Normal separation's serial final correction clip uses the same immutable-field proof as PROD1 with a separate default-off switch. Both consumers have independent verification budgets. A mismatch discards shared data and uses exact clipping for both until reset. Compare PROD1-only with combined PROD1 and PROD4 first and check the Original separation backend as well. [Matched and verification capture procedure](../../BENCHMARK/README.md#experimental-movement-in-test-clash).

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

## Next direction

Owner wants one roadmap and fewer overlapping systems. Historical LOAD1/2 and QT1 planning below records previous decisions; QT1 removed and connectivity implemented. The latest Claude cruise/integration sequence in the master supersedes those execution priorities.

### 2026-12-04 — LOAD1 owner results and revised next step

Owner Fight-to-ready reports: 256 map, 1,547 ground units, 276.604 ms (235.671 measured slices; router 9.729 ms; base field 8.861 ms; 990 rectangles including 628 natural slope); 768 map, 2,156 ground units (13 Tanks), 294.971 ms (236.562 measured slices; router 3.869 ms; base field 6.459 ms; 683 rectangles, no natural slope reported). Both bounded routing ON, all catalogue graphs deferred, zero unused eager graphs. Different rosters/terrain/experiment settings and no controlled warm retry; pre-Fight terrain/asset work excluded. No current evidence for rewriting eager or incremental legacy graph construction. Loading is not the live FPS bottleneck in these captures.

Owner prioritizes live navigation/refinement CPU and detailed large maps. Temporary slope capacity update source implemented: 4,096 rectangles per angle, 16,384 combined, 65,536 occupied cells per angle unchanged; preview shows per-angle and aggregate estimates. Exact blockers retained, routing candidate limits unchanged. Capacity is not an FPS improvement and large mountainous workloads remain unmeasured.

**Next BATTLE-LOAD2:** narrow optional staged pre-Fight preparation for expensive participating profiles, with a small real pilot prewarming the existing PROD1/4 field-owned short-step certificates if safe. No new navigation data structure or legacy graph rewrite. If pilot unsafe, deliver scheduler/demand diagnostics only and report blocker. NAV-CACHE1/NAV-QT1 then selects and pilots a native traversability representation (compact tiled grid/validated neighbor links versus adaptive quadtree); NAV-REGIONS1 consumes it for heavy-unit route avoidance and regional search. Long-term replace rectangle-derived natural terrain routing only after measured improvement and legality; exact local collision remains authority. Preserve optional baseline, engagement, separation, and existing capture toolbar. No extra roadmap files.

### 2026-12-04 — LOAD2 owner evidence, 512 mountainous map

Loading report: 512 seed 12345, 2,066 deployed (1,874 Basic Infantry, 136 Archer, 39 Elite, 11 Tank, 2 Tank Destroyer, 4 Strider), 475.421 ms Fight-to-ready, 429.660 ms measured work, largest slice 182.380 ms. 9,638 source rectangles including 9,318 slope, 301 forest, 19 rock. Router 63.134 ms, base movement field 59.384 ms, spawn validation 42.096 ms. All graphs deferred. LOAD2 all participating selected five fields, attempted/prebuilt one, skipped four on budget, 12.745 ms elapsed, 66,564 B payload. Demand selection 7.853 ms, clearance phase total 1.819 ms. Source audit: NavigationPreparation.Measure(firstBuild:true) measures from stage start, folding demand and inter-frame elapsed into first build/work/largest-slice values; correct accounting rather than interpreting 8.413 ms as actual certificate CPU. Existing 8 ms work ceiling/4-build cap is restrictive; allow configurable bounded total prewarm work (proposed 100 ms, separate elapsed and max-build caps) without lengthening individual frame slices. Keep original default-OFF switches.

Deep capture: 512 seed 12345, 2,040 -> 351 active, 19.74 s, 1185 ticks SIM60, no skips, 60 FPS, 42.5 1% low, 6.016 ms average tick (37.443 worst), fixed zoom171.4, Normal SEP-A.3/4, walker OFF, Legacy engagement OFF. Movement 3.442, separation .853 (application .460), targeting .569, queued route .780, refinement .759, render sync 1.611 ms/tick. Not sustained 2k workload. PROD1/4 certified 98.3%/97.8%, 1,690,467 bypasses combined, 5 fields ready / 4 prebuilt at both endpoints, no live builds or replacements, zero exact verification comparisons. Loading/deep reports differ in initial roster and prebuilt count (1 vs 4), so not a matched handoff or controlled ON/OFF. Do not infer LOAD2 speedup or final proof acceptance. Report attempt/config identity consistently.

11 Tanks account for 886.124/899.986 ms refinement (98.46%), 86,112/86,573 pops (99.47%), 26,253 stale entries, 24 starts / 3 solves / 21 inconclusive. Remaining 53 refinement starts all solved; Tank Destroyers held in range without movement requests in this capture. Heavy-unit fields 2,940 rectangles (2,620 slope), tier1 1,328 (1,309 slope). Refinement corridors 272,209 calls, .625 estimated ms/tick; 2,046/2,054 sampled refinement corridor exact leaf tests were natural slope. Direct pursuit .435, weapon visibility .760 estimated ms/tick. Sampled query timings overlap subsystem costs. Low solve rate and stale entries are not proof of disconnection; avoid changing footprint/slope/target balance. Priority remains reusable heavy-profile traversal data and regional routing, not additional loading infrastructure or unrelated visibility/separation optimization.

**Decision:** LOAD2 source implemented, useful pilot observed; matched handoff and exact verification remain open but do not block a default-OFF NAV-CACHE1/NAV-QT1 pilot. No new roadmap files. 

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

**Conditional NAV-REGIONS2 / grid A*:** only if refinement remains a measured hotspot after NAV-REGIONS1. Reuse same raster source and clearance data. Conservative positive proof uses lower bounds (outer obstacle coverage, EDT to occupied cell centers minus cell half-diagonal and rounding error, then swept footprint/segment margin); round radius upward only for positive proofs, retain exact radius collision. A free center does not certify the entire cell or diagonal. Validate actual arbitrary fractional starts/goals and bridges with exact hops, retain current attack-stop goals and bounded exact string pulling, fallback original refinement for gaps/unknown/dynamic blockers. No separate permanent backend; replace expensive refinement within existing router, retire fallback/corner graphs only after owner acceptance and measured evidence. Defer quadtree/hierarchy/flow fields, native collision conversion and new authoring limits. No assumed 50x speedup or subsecond build guarantee.

Use the master connectivity-first technical contract. NAV-QT1-REMOVE is Source Implemented — Awaiting Owner Validation. NAV-REGIONS1 is Source Implemented — positive owner evidence, correctness acceptance pending. NAV-REGIONS1A met BENCH-MOUNTAIN1 performance objective; wider correctness pending. NAV-REGIONS2 conditional on reachable-detour cost and separate approval. No more loading foundations.

### 2026-12-04 — NAV-REGIONS1 owner results and next optimization

Source implementation `69ae57162d8defaf7ff89126d2fa6ffea09b9232` uses whole-cell row rasterization of inward-margined rounded rectangles and 8-neighbor component flood fill, not EDT or exact per-cell BVH queries. Restricted profiles only, ordinary direct-fire ranged pursuit, default OFF. 512 seed 12345 (9,638 rectangles, 9,318 natural slope, 301 dense forest, 19 rock): loading ON attempt 4 completed 2/2 maps (Tank/TD, 31 components each, 65,888 excluded cells each), 58.402 ms work, 112.299 ms elapsed, 2,101,248 B retained / 3,149,824 B peak array payload; Fight-to-ready OFF 276.693 ms vs ON 440.752 ms. Deep attempts 3/5, different start timing/rosters, 2,163/2,176 starting units, 150.8/161.4 FPS, 1/2 refinements all solved, ON 12 route + 1,173 attack checks, 116 potential / 1,069 no-profile / 0 rejected. Not evidence of live savings in easy workload. Preparation is useful and complete, unlike QT1.

Deliberately split-slope 256 map (964 source natural slope rectangles, tank effective field 236, infantry 144, no bridges): ON loading attempt 2, 5.255 ms build work, 6.715 ms elapsed, 263,168 B retained / 525,312 B peak, one Tank map, 2 components, 6,556 excluded cells; Fight-to-ready 114.233 ms. Initial nearby enemies (attempt 3, 904 soldiers, 5 tanks, 19.72 s) yielded 347 potential results, no rejects, 286 refinement starts / 0 solves / 280 inconclusive, 966,149 pops, 3.232 ms/tick refinement; almost all refinement CPU from tanks. Current generous attack envelope may touch accessible ground; not proof of a map error.

Owner moved Blue infantry farther from the slope. OFF attempt 6 vs ON attempt 5: same 947 deployed/active throughout (445 Blue infantry, 497 Red infantry, 5 Red tanks), 10.05/10.37 s, 603/623 ticks, SIM60, zero skips, SEP-A.3 four workers, Walker pass-over ON, legacy engagement, PROD1/4 ON verification OFF. Queue CPU 6.399 -> 1.266 ms/tick (-80.2%); refinement 5.501 -> 1.100 (-80.0%); 236 -> 45 starts, 0 solves both, 886,784 -> 184,832 pops, peak queue 43 -> 6, longest completed wait 158 -> 48 router updates, tank pending/queue-full visits 3,015 -> 226. ON 2,918 route checks / 2,873 rejected, 411 attack checks / 265 rejected, zero potentially reachable/no-profile/outside-or-escape, 191 budget unknowns, 0 invalidations. 172.3 -> 429.8 FPS observed, camera OFF 171.4 -> 194.7 versus ON fixed 251.5, different duration/attempt and capture phase; do not attribute whole FPS difference or claim a controlled identical simulation. Tick CPU 4.114 -> 4.103, movement 3.217 -> 3.194; routing is separately timed, do not sum overlapping metrics blindly. Tanks did not move in either capture; reachable alternate-target and legal firing tests remain pending. Counts are rejection checks, not distinct canceled jobs. The earlier 5.255 ms prep is from same geometry but not matched attempt 5. Strong positive routing CPU evidence; correctness and generalized acceptance pending.

**Owner policy:** up to roughly 10 seconds of useful pre-battle/map-loading preparation is acceptable when it demonstrably improves sustained gameplay; not a mandatory delay or license for unbounded work. Favor complete useful data over partial unusable prep. Keep existing default 1,500 ms / 24 MiB connectivity budgets initially; account for added payload/scratch and elapsed slices; increase tunable cap only with owner approval or measured necessity, not as a substitute for cheaper runtime queries. Future static map-load preparation, deployment profile selection, safe same-map/retry reuse and minimal Fight setup are desired, but not this milestone.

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

### 2026-12-05 — Claude follow-up and revised next milestone

Claude confirms the disconnected benchmark is the easy case; reachable awkward detours and legitimate firing positions must still be owner-validated. Keep connectivity OFF/ON and the exact fallback; Claude suggested deleting the old path after validation, but no removal is authorized, and unknown/unsupported/dynamic cases always need exact fallback. Defer grid A* unless real reachable refinements cost significant milliseconds; defer component-filtered firing candidates (1C extension) until needed. Recommends EDT now for ordinary corridor queries rather than a new pathfinder: sphere-trace a segment with a safe clearance lower bound minus footprint, and reuse a positive clearance margin when endpoints drift. Also suggests infantry components/melee reachability later, and coarse max-height LOS fast accepts only if profiled. His expected speedup and tens-of-ms build times are estimates, not measurements; actual movement per tick depends on unit speed, not a universal 1–2 cm.

**MOVE-PROD2A/B is Source Implemented — Awaiting Owner Validation.** Stage C (route-following) follows only after measured A/B benefit and separate authorization. Owner validation of REGIONS1A remains an outstanding gate for broader adoption, not a reason to remove fallback or change defaults.

Current source review: `GAMEPLAY/NAVIGATION/ObstacleNavigation.cs` already has `CanApproachSoldier`, `ApproachMemo`, `ReuseCorridors`, fixed `CorridorMargin` / `ProofInset`, positive expanded-radius proof and negative `CrossesWallInterior` proof; `Follower`, `CanReuseWaypoint` and `RememberWaypoint` handle waypoint proof. `CanApproach` can accept full-radius direct corridor OR shortened movement corridor plus radius-zero sight segment. Preserve both cases and the existing blocked proofs. BENCH-MOUNTAIN1 has many blocked corridors (10,976 hits / 11,097 sampled direct-pursuit natural-slope leaf tests); clear-only certificates cannot skip all these. Measure actual net savings; no assumed near-total bypass.

**Technical contract for A/B:**
- Build one immutable compact conservative distance-to-blocker lower-bound field per demanded effective geometry identity, independent of radius when semantics permit. Basic Infantry and Archer share field geometry in the benchmark; verify actual identity. Include all blockers relevant to the exact corridor query, including dynamic snapshot blockers, not optimistic permanent-only components. Use effective rectangle raster with every touched cell included (including thin/tangent features), linear separable EDT to occupied cell centers, subtract obstacle cell half-diagonal, query-to-sample offset, numerical/quantization tolerance; round stored lower bounds down. Clamp against exact relevant boundary if required, and use explicit safe empty/unsupported cases. Do not interpolate upward, assume slope class alone defines geometry or use center occupancy as a swept proof. A coarse grid may be pessimistic; Unknown retains exact fallback. No exact BVH build query per cell/edge. Reuse current preparation scheduler/demand and lifecycle; explicitly include participating infantry/archer fields even under restricted connectivity policy without changing REGIONS1 profile selection. Bounded sliced work, time/peak/retained memory; no partial publication, no new workers. Owner accepts ~10 s useful preparation but start with measured bounded defaults, no forced delay. No live synchronous full rebuild or cross-retry cache.
- Bounded positive-only sphere tracing: for a sampled point lower bound L and actual query radius r, prove the entire interval using 1-Lipschitz distance. If advancing distance h, certified residual margin is at most L-r-h (minus safety tolerance). Prefer h <= a fraction of positive slack, clamp to remaining segment; accumulate minimum strictly positive residual across ALL covered intervals, including final endpoint; handle degenerate segments, nonfinite input, tiny progress, hard iteration/length limits by exact fallback. Do not take full slack steps then reuse sample-point margins, skip endpoint checks, or return blocked from insufficient clearance. Full-radius segment certification can fast accept CanApproach; if not certified, retain original compound approach incl. shortened stop and zero-radius segment. Initially certify only full-radius direct branch; no changed stop/LOS semantics or special caller behavior.
- Reuse existing ApproachMemo rather than parallel per-unit cache. A positive certificate stores original segment endpoints and proven full-segment margin, query radius/field/semantic identity as needed. Max endpoint displacement bounds all interpolated point displacements (same t); strict max displacement < proven margin minus tolerance is safe. Never rebase anchors without consuming margin/re-certifying, do not reuse a margin derived from discrete sample minimum alone, or infer clear from optimistic component membership. Avoid redundant expanded-radius BVH query on a successful full-clear certificate. Preserve original exact fallback incl. positive fixed-margin and blocked proof, existing queue/scheduler, stop handling, bounds/escape/contact/portal semantics. Audit memo lifetime/identity, radius/permission changes, unit reuse and router replacement; preserve baseline behavior for unsupported paths, no scope creep into correcting unrelated legacy memo issues. If proof covers only static geometry, dynamic blockers require exact remaining checks; simpler first implementation includes all effective snapshot blockers and invalidates on any relevant change/addition/removal/replacement (unlike optimistic negative proof). No stale positive proofs, no unsafe broadened negative reuse.
- Independent default-OFF `Direct Pursuit Corridor Certificates (PROD2)` child in existing Movement Experiments controls, master/reset and requested/effective state; keep ordinary ReuseCorridors semantics, independent PROD1/4/SEP/engagement/REGIONS1. Preparation on next Fight; disabled dormant; do not silently build when toggled mid-battle. Existing exact path remains available even after acceptance. Keep debug capture dock. Existing verification mechanism or same owner, bounded samples by consumer against exact original CanApproach, fail closed and invalidate on mismatch, report actual comparisons. No per-query allocations or full-map runtime scans.
- Existing Copy Load/Perf/Deep reports: selected/built fields, dimensions/pitch, build work/wall/max slice, retained/peak bytes, actual attempts, field cert successes, positive margin reuse, exact fallbacks by cause (missing/invalid/limit/near geometry/dynamic), ordinary memo reuse and negative proof retained, exact BVH calls avoided, bounded sphere steps and sampled proof CPU including failed attempts, verification counts/mismatches; distinguish logical calls from exact calls, avoid double counting nested costs. Compare direct pursuit CPU incl overhead, movement and tick CPU, route following unchanged, SIM60, queue, behavior and memory. Verification ON separate from timing. Small focused proof checks including adversarial near thin blocker/corner, diagonal, empty map, touching, boundaries, zero-length, varying radii, moved endpoints, dynamic blocker addition/removal, narrow bridge and shortened firing approach. Random exact parity checks supplement mathematical proof, not replace it.
- Owner A/B: BENCH-MOUNTAIN1 384/800 fixed zoom 251.5 ~20s matched captures, REGIONS1A ON, PROD1/4 ON, SEP-A.3/4, legacy engagement, 1x, PROD2 OFF/ON after Fight, Copy Load + Deep. Then open/rolling mixed ~2k and representative 5k infantry/archers, reachable detour, valid firing and mixed forest/bridges; include clear corridors (mountain has many blocked). No guarantee of savings; retain optionality if coverage/CPU tradeoff poor. No acceptance from lower exact count alone. Owner performs extensive gameplay tests.
- PROD2C later: reuse proven same field/variable margin in existing waypoint/follower paths without duplicating data, preserve waypoint advancement/progress and existing subsegment reuse. NAV-REGIONS1B infantry/melee eligibility later separately (must preserve useful partial progress and melee semantics); 1C candidate filter and NAV-REGIONS2 conditional on reachable-detour evidence; LOS max-height grid conditional on actual sight hotspot, no changes now.


## 2026-12-05 — Claude architecture review and owner-approved roadmap direction

Owner wants the entire latest Claude review captured. Source review: architecture is reasonable, repeated per-unit decisions fused with integration are the concern; not a call to replace shared paths. See [master evidence and revised priority](../../claude-optimize.md#2026-12-05--claude-architectural-review-scheduled-cruise-and-cheaper-integration) and [detailed cruise/integration contract](MOVEMENT-OPTIMIZATION-ROADMAP.md#2026-12-05--scheduled-cruise-and-integration-roadmap).

Recent owner captures (file names as supplied; not committed benchmark assets):
- Pasted text(20261205-061249).txt — 512 seed12345 marching PROD2 ON, 1161→969, 1191 ticks, 19.85 s, 99.9 FPS, 1% low 22.8, tick 7.065 ms, movement 5.117, separation .612, queued routing .389, refinement .375, viewport GPU .82. 783,508 corridor calls, zero clipped moves; PROD1 99.7% certified, PROD4 99.2%; PROD2 1,016,723 eligible, 1,771 fresh, 89,395 variable memo, 772,151 legacy memo, unsupported 150,726. Verification OFF. No Deep phase table.
- Pasted text(20261205-061447).txt — matching 512 marching PROD2 OFF, 1164→965, 1265 ticks, 21.09 s, 115.5 FPS, 1% low 36.5, tick 6.410, movement 4.599, separation .585, queue .533, refinement .518 ms/tick, viewport GPU .81. 910,321 corridor calls, zero clipped moves; PROD1/4 certified 99.7/99.3%. Both camera 285.8, SIM60 no skipped; legacy engagement OFF, SEP-A.3/4, Normal 1pass32, walker ON. OFF faster despite more queued work; durations and casualties differ; repeat before claiming causal gain. Keep optional PROD2 OFF as marching baseline.
- Pasted text(20261205-063042).txt — 192 seed12345, 804 Basic Infantry vs 18 armor, 822→205, 1213 ticks, 20.21 s, camera90.4, 221.4 FPS, 1% low75.2, tick3.007, movement1.990, separation.301, queued routing.005, refinement0, GPU.53; all PROD1/2/4 ON, walker OFF, legacy engagement OFF, SEP-A.3/4 (2 peak effective). 615,433 direct approaches, 809,495 profile lookups, 588,693 corridor reuse, only15 routes built, 556,169 variable memo reuse. Steering .549 + Intent .171 + Approach .026 = .746 estimated ms/tick (37.5%); Range .266, Clip .267, Slope .163, Sidestep .139, Profile .122, Direction .182. Sampling phase residual -.345 ms/tick; no nested double-count. Average active Basic Infantry513, not 804 throughout. Normalize using actual eligible unit-visits where available; Claude's estimates using starting counts understate cost per active visit.
- Pasted text(20261205-064953).txt — Claude's review: phase-table gate (~40%); scheduled cruise with certificate expiry; pre-type field access, prepared surface/gradient maps, target-side detection cache, conditional LOS cache, optional-feature specialization, possible proof consolidation; parallel integrate pass, SIM30 only later. Claude's ~1–1.2 us open-terrain goal, <5% Steer and positional/battle comparison tolerances are hypotheses, not measured. Source not fully inspected by Claude; expiry must include separation and all displacement or retain endpoint guards. Clear corridor alone does not permit stale combat/visibility decisions. Full proposal and safety refinements in roadmap.

**Next owner test only:** reload 512 marching preset, keep PROD1/4 ON and PROD2 OFF, record Deep Shift+F7 for ~20 s, same camera/roster/settings. Decide cruise versus measured terrain-input work after inspecting phases; no code implementation authorized yet. Keep existing controls and correctness validation. No flow-field/GPU/quadtree rewrite; defer PROD2C and grid A* until measured need. SIM60 stays baseline; SIM30 is a separately gated future experiment.

## 2026-12-05 — MOVE-CRUISE2 implementation

Source implemented, awaiting owner validation. The Test Clash backend selector
preserves Original and CRUISE1 for comparison. CRUISE2 bypasses full decisions
for distant Circle and Square infantry with valid direct or waypoint guidance.
The normal router handles waypoint advancement. Both modes share the existing
SIM60 integration and combat paths. CRUISE2 adds battle-prepared terrain surface
flags and exact triangle gradients when selected before Fight, uses the router’s
per-type fields, and shares target-side detection facts. Details and the
controlled test matrix are in [the benchmark guide](../../BENCHMARK/README.md#move-cruise2--scheduled-movement-decisions).

## 2026-12-05 — MOVE-CRUISE0 owner Deep gate

**MOVE-CRUISE0 — Owner measurement gate met (2026-12-05).** Owner report `Pasted text(20261205-180509).txt`: 512 seed12345, 1164→968 units, 1198 ticks in 19.99 s, fixed camera285.8, 1x, 59.9 Hz, zero skips, FPS171.2 / 1% low51.0, tick5.970 ms, movement4.290, separation.570, targeting.266, queue.363, refinement.347, GPU viewport.92. PROD1/2/4 ON (PROD2 was intended OFF but explicitly reported active with 7 fields), verification OFF, SEP-A.3/4, legacy engagement OFF, walker ON. Steering1.996 + Intent.265 + Approach.042 = 2.303 estimated ms/tick, 53.7% of measured movement, or 47.5% of summed sampled phases (4.845 ms/tick; residual -.555). Both exceed Claude's heuristic 40%. Range .694, Clip .335, Slope .244, Profile .166. Nested direct approach1.325 and detour/following .490 are not additive to Steering. 1,134,758 direct approach calls, 325,673 waypoint proof checks vs 56 advancements, 1,521,507 movement-profile lookups (1,497,094 consecutive same field/profile), 0 clipped moves. Basic Infantry 992→861, avg active886, 1,054,464 move requests, 730,269 direct / 324,195 following outcome counts (other outcomes overlap), sampled 4.49 us/active visit. No conclusion that every decision is redundant or that all soldiers qualify for cruise. PROD2 mixed evidence remains; this Deep capture is not a matched F6 A/B and does not establish a speedup or correctness. Obtain matched PROD2-OFF baseline for Cruise1 testing, not another mandatory pre-implementation capture. Owner explicitly wants less total work, not more code/overlapping layers. Next: MOVE-CRUISE1 only; prepared inputs, parallelism, SIM30 remain deferred.

**MOVE-CRUISE1 initial implementation contract (owner 2026-12-05):** One narrow reversible steering fast path for ordinary distant autonomous Basic Infantry, using existing ApproachMemo positive clearance and current router lifetime. Do not duplicate MovementSystem or create another cache/scheduler. At the existing steering call site, after current intent/range/hold checks, try the cheap certified-direct path before calling Steer; preserve the same direct-route outcome/follower/debug semantics (inspect Finish and all consumers). Retain all other per-tick work initially, including live target/detection, local melee Hold/Steer, speed/terrain, ClipMove, effects and separation. Skipping only Steer is intentional first-pass isolation; do not add speculative intent caches or skip mutable gameplay checks to chase the full 53.7% share. Use existing legacy positive expanded-radius proof (Clear && HasMargin, valid full-radius proof) independent of PROD2; optional existing variable-margin proof only if proven compatible without new representation. Negative and shortened-only results do not qualify. Preserve exact proof anchors, type/field/radius identity, lifecycle, target identity/generation and follower state. Expiry cap up to 30 ticks is a proposed maximum, not proof: retain cheap strict anchored endpoint checks (both endpoints, including separation displacement), unless a rigorously established all-writes displacement bound permits omission. Never rebase an existing proof, enlarge its margin, reuse stale guidance or reinterpret an unknown as clear. Check boundary/escape semantics; no new geometry query on a successful cruise hit. Existing full Steer fallback on miss, expiry, target/order/profile/field change, contact/near range, invalid state or lack of progress; do not throttle a safety fallback. Route-following cruise is explicitly later within Cruise1 follow-up only after direct pilot acceptance; roughly 31% of infantry movement outcome counts in this capture were following, so direct-only savings will be limited. Preserve shared detours and route admission. One default-OFF Cruise toggle under existing Movement Experiments; no work/allocations when disabled beyond cheap outer gate, no new config framework, no per-unit nodes, no new capture mode. Existing F6/F7 report compact cruise attempts/hits, actual full Steer calls avoided, fallbacks/renewals and net movement CPU; reuse counters/instrumentation and keep diagnostics dormant outside captures. Implement only if the short guard demonstrably substitutes for existing work; if the memo already eliminates nearly all intended work or guard duplicates equivalent work, report blocker rather than layering on more code. Source review, one practical build, owner A/B with same saved 512 deployment PROD1/4 ON PROD2 OFF, Cruise OFF vs ON; compare matched active visits/ticks, normal FPS and F6 movement/tick, separate F7 and safety checks. Then 5k active mostly infantry/archers if warranted. Do not claim savings from phase totals or hit rate alone; preserve legal motion, immediate combat response, no new stalls, same baseline when OFF.

### 2026-12-05 — Owner CRUISE2 evidence (source baseline ee8296e)

CRUISE1 remains a comparison backend, not independently accepted. CRUISE2 is source implemented and provisionally retained for further optimization; it has promising owner performance evidence but not full correctness/5k acceptance. At the time of these captures the direction was CRUISE3; superseded by the later Horizon decision below. Implementation still requires separate approval.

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

## 2026-12-06 — HORIZON1 evidence and replacement march decision

**2026-12-06 owner evidence and Codex structural review (reviewed source 097205a0).** HORIZON0/CRUISE2 mixed 512 map, 1908 starting soldiers: mean completed interval 6.8 ticks, direct endpoint exits 103895, zero scheduled direct refreshes, movement 5.328 ms/tick, Basic Infantry ~2.85 us/active visit. HORIZON1 paired Deep captures 2004 starting soldiers, same seed/camera, ~20 s: PROD2 OFF/ON movement 5.606/5.418 ms/tick, Basic Infantry 2.56/2.43 us/visit, tick 8.358/8.137 ms, FPS 58.7/59.0, SIM60 zero skips. OFF: 20.0-tick mean, 52984 issues, 47854 with 3-unit margin, 32351 scheduled direct refreshes, 422 soldier endpoint exits, 1021569 voluntary clip entries avoided; guard ~.453 ms/tick versus historical .280. Direct geometry 486390 OFF / 443745 ON versus historical 676749. Different populations/durations and Deep overhead prevent a controlled CRUISE2 speedup claim; all verification OFF. Many bypassed clips would already use cheap PROD1 (97.6% certification in HORIZON0). Codex reviewed actual source, no new benchmark: successful Horizon visits still pay live target/contact/detection, capsule endpoint checks, progress, direction, slope and final sweep proof. Longer proof lifetime solved a real renewal problem but did not remove the full execution chain. Owner explicitly wants replacement/removal of work rather than more optimization layers.

**Separate navigation responsiveness priority:** In the 2004-unit 19.5 s mixed Deep capture with engagement/alternatives/partials ON, Monolith waited all 1170 ticks, zero movement requests, 39 refinement starts (2 solved, 29 inconclusive, 8 expired), 1001.952 ms refinement; nine tanks + Monolith ~92.9% of refinement CPU. Alternative positions accepted 172 army-wide; zero accepted partial approaches. Investigate persistent strategic routes, reachable engagement goals, prepared profile-aware routing, attachment/invalidation and controlled retries in a separate owner-approved navigation milestone. Inconclusive is not disconnected. Do not replace the router or implement heavy-unit fixes in MARCH1. Lower march CPU may free whole-frame headroom, but does not automatically increase the router budget or fix reachability/queue delays. No path-budget changes without separate evidence and approval.

Codex review recommends an exclusive short fixed leg, independent local sweep proof, one progress owner, existing authoritative wakeups, prepared static terrain facts and cheap live contact; serial first. Owner approved roadmap refinement only. No additional research gate. MARCH1 implementation requires the next explicit instruction; no runtime/default changes from this doc update.

## Resume instructions for new chat

Read AGENTS.md and mandatory docs, master roadmap, movement roadmap and this handoff. Next MOVE-MARCH1 per current contract; compare against HORIZON1 in matched F6/F7 and separate nonzero exact verification. Do not repeat HORIZON0 or add another certificate layer. Preserve safe fallback, exact collision, SIM60 and old selectable baselines. Claude had no current repo access; Codex reviewed 097205a0, no new benchmarks. Inspect current main before coding.
