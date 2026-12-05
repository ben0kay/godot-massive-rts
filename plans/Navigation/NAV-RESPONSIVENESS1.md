# NAV-RESPONSIVENESS1 — Eliminate prolonged route waiting in large battles

> **2026-12-04 sequencing override:** [current unified connectivity-first sequence](../../claude-optimize.md#ordered-implementation-and-ownership) supersedes any older NAV-CACHE1 / NAV-QT / NAV-REGIONS1 / NAV-TERRAIN1D preflight and regional-search proposals. QT1 removal is next; revised NAV-REGIONS1 is rasterized optimistic connectivity and sound route-admission/attack-zone filtering, not a new router. NAV-PERF2A/B validity work only as needed, grid A* conditional. Implement nothing else without approval; retain completed features and historical evidence.


> **Master performance sequencing:** [claude-optimize.md](../../claude-optimize.md#master-performance-roadmap--2026-12-02) governs current performance priorities, including NAV-PERF-REFINEMENT1 and the static-preflight extension of NAV-CACHE1. Sections below remain detailed specifications and historical status; do not implement competing caches or repeat completed passes.

**Status:** 1A, 1B and same-type 1D source implemented, including exact finish-check optimization in `5f80f99`. Owner baseline and gameplay validation pending. Section 8 consolidates new NAV-TARGET1A/B and NAV-PERF1A–3 follow-ups with NAV-CACHE1.
**Repository:** ben0kay/godot-massive-rts · **Branch:** main  
**Source reviewed:** `34cbd6e495d004986ba3f415ddffc8221d61278c` (2026-12-02). Reinspect current main before coding.  
**Engine:** Godot 4 .NET / C#

## 1. Owner report and objective

On a 384 × 384 Test Clash with approximately 1,000 units per side, rear units can take tens of seconds to start moving or stop for approximately 30 seconds during travel. The selected-unit red target line shows a valid enemy, and the selected-unit debug box reports "Waiting for route". The owner specifically describes an entire rear platoon on the opposite side of a river becoming stationary together while awaiting routes. Units sometimes resume movement eventually. The earlier 768 × 768 Fight startup delay (~60 seconds) is related performance context, but is a separate measurement from live navigation stalls.

Goal: when a legal crossing or detour exists, get compatible units moving towards it promptly, without a CPU spike or sacrificing exact obstacle rules. Preserve mass-army performance, including the intended 10k–25k-unit scale. A genuinely disconnected bank or unsuitable crossing may correctly prevent movement. Do not promise that queue changes alone will solve every river crossing.

No runtime trace of the reported battle was supplied; the source mechanisms below are verified, but their actual relative costs and the legality of that particular crossing remain unmeasured.

## 2. Mandatory preparation

Read AGENTS.md and its required root documents in full, lessons-learned.md, GAMEPLAY/NAVIGATION/README.md, WORLD/OBSTACLES/README.md, WORLD/TERRAIN/README.md and relevant benchmark/simulation documentation. Review [NAV-TERRAIN1](NAV-TERRAIN1.md), [natural terrain roadmap](NAV-AND-NATURAL-TERRAIN-ROADMAP.md) and [BATTLE-LOAD roadmap](../Battle/BATTLE-LOAD-ROADMAP.md). NAV-TERRAIN1A–C already exist; do not repeat them. NAV-REGIONS1 is the same conditional regional-routing scope as NAV-TERRAIN1D, not another parallel system. BATTLE-LOAD2 already owns incremental graph preparation; coordinate rather than duplicating it.

Inspect these live source owners and actual callers:
- GAMEPLAY/NAVIGATION/ObstacleNavigation.cs and ObstacleNavigation.Refinement.cs.
- BENCHMARK/BenchmarkArena.LiveCommands.cs (selected-unit diagnostics); BENCHMARK/BenchmarkArena.cs (queue updates, timing, startup); BENCHMARK/BenchmarkArena.AutoBattlerPlaytest.cs (router construction/refresh).
- BENCHMARK/CONFIG/BenchmarkConfig.cs and DefaultBenchmark.tres.
- GAMEPLAY/SIMULATION/MovementSystem.cs and COMMANDS/CommandMovement.cs; structure route probes and other consumers of Steer/ProbeStructureRoute.
- WORLD/OBSTACLES/ObstacleField.cs, bridge paint/opening compilation, WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs, simulation settings and map opt-in.

## 3. Source findings

### A. "Waiting for route" is a real pending request, not a missing enemy

In ObstacleNavigation.cs around lines 71–85, ObservedRouteState returns "Waiting for route" when pending.Contains(key); "Refining route" refers to the active head search. Around 373–378:

```csharp
QueueRoute(key, start, goal, stop, fineGrid);
if (observe)
    Record(pending.Contains(key) ? "Waiting for route" : "Route queue full", key);
```

Steer first checks the direct approach and existing validated follower/cache routes. If no usable answer is available it queues a request and returns start (around 369–371), or returns start during individual retry cooldown (around 351–359). MovementSystem converts that detour into a zero movement offset and stops the unit. This is why a unit may have a target yet not move. The debug panel samples existing state roughly every 0.25 seconds; it does not itself cause extra path searches. Do not confuse an acquired target, a valid movement route, and a clear firing position.

### B. Head-of-line blocking is confirmed

ObstacleNavigation.BuildQueuedRoutes (around 176–242):

```csharp
for (int i = 0; i < budget && requests.TryPeek(out Request request); i++)
{
    // ... graph lookup/build and initial route search ...
    if (usedRefinement)
    {
        if (!refinement.Step(out points)) break;
        // ...
    }
    requests.Dequeue();
    // ... publish result ...
    if (usedRefinement) break;
}
```

One active refinement owns the head of the FIFO. An unfinished refinement breaks the entire update; even completion ends that update. Deferred graph construction also breaks when another graph is needed in the same update. These mechanisms delay otherwise straightforward requests behind difficult ones.

Current defaults (BenchmarkConfig.cs, around 37–39): RouteSectorSize = 12, RouteCacheCapacity = 2048 (also queue cap), RoutesPerFrame = 8. Refinement (ObstacleNavigation.Refinement.cs, around 21–22) allows 512 frontier pops per update and 4096 per request, i.e. up to eight update slices. Each pop can do multiple exact corridor and clearance checks, including bridge links; a pop is not a fixed CPU time. Tactical processing is currently rendered-frame-driven; check all consumers including Fortress commands before changing cadence.

Illustration only: 300 ordinary requests at eight/frame and 60 FPS need ~0.63 s of ideal queue service; 300 maximum-length refinements at eight frames each need ~40 s. No actual request mix or route timings were measured. Raising RoutesPerFrame alone cannot eliminate the single-refinement blockage.

### C. A distant platoon can generate many related requests

RouteKey currently includes source sector, destination sector, unit type, detail and optional soldier ID. Steer first uses 12-unit sectors, then 0.5-unit sectors, then individual fallback. Cached routes require exact entry/exit compatibility. Moving enemy targets and widely spread formations can change sector keys, while pending requests retain representative endpoints. QueueRoute deduplicates keys and rejects overflow but does not update their representative endpoints or track all interested units. Investigate stale work and repeated coarse/fine/individual requests; do not assume every soldier requests a distinct route.

Graph candidates are bounded at 256; inspection is capped at 2048 blocker rectangles. PortalOnly fallback retains reserved fitting bridge approaches on detailed fields when candidate budget is exceeded. A refinement uses a 1-unit lattice, half-unit on retry, and bridge portal attachment near the entry (distance squared <= 4). A limited grid search may fail to discover a far crossing even when a legal route exists. A failed bounded search is inconclusive, not proof of disconnection. The existing 120-update refinement retry backoff can compound delays.

### D. Terrain permissions matter

Natural slope movement now has a global enabled setting and a map-level opt-in. Verify current config and saved map. Ground units have six authored slope profiles (25/30/35/40/45/50 degrees); footprint, forest-tier eligibility, map bounds and bridge clearances also differ. Slope occupancy is compiled separately from visual terrain, and existing bridge/trench overrides must remain. A visible water surface, bridge model or target line does not prove a connected movement corridor. Do not weaken collision, paint or slope rules to make a route appear to succeed.

## 4. Ordered implementation passes

| Pass | Scope | Status |
| --- | --- | --- |
| NAV-RESPONSIVENESS1A | Diagnose queue and selected-unit wait age | Source implemented |
| NAV-RESPONSIVENESS1B | Independent ordinary/refinement scheduling | Source implemented |
| NAV-RESPONSIVENESS1C | Safe bounded progress while awaiting a route | Planned |
| NAV-RESPONSIVENESS1D | Same-type route reuse and unused-request expiry | Source implemented |
| NAV-REGIONS1 / NAV-TERRAIN1D | Conditional shared regional/bridge routing if required | Conditional; separate authorization |

### 1A — Measure the failure

Extend existing Shift+F5 selected-unit debug and Shift+F4 capture, not a second profiler. Report current request age in router updates (and elapsed unpaused seconds if sampled accurately), queue stage and oldest pending age, ordinary/refinement depths and capacity, admissions/duplicates/overflow, completed wait age, graph construction time and candidates/PortalOnly state, refinement pops and outcomes, cache usability/fallback level, and router refresh count/reason where available. Distinguish waiting, actively searching, cooldown, inconclusive, proven blocked, ready, following, and later movement/crowd/combat stops. Report current unit footprint, slope profile, start/goal and actual movement delta; optional selected-unit bridge diagnostics may use already compiled graph data without starting a search. Keep hot-loop bookkeeping constant-time, no all-unit debug scans per frame, and expensive snapshots on demand. Queue-position scans, if any, only for selected-unit samples.

Capture owner baseline on same seed, unit mix, map, settings, camera and battle speed. Compare open field vs river with accessible crossing, inaccessible crossing, and natural slopes off/on on separate runs. Record actual route build ms/frame, FPS/frame time, live queue age, moving/stationary counts if cheaply available. Separate startup from live waits. No extended benchmark without owner request.

Implementation: Shift+F5 shows selected steering state and wait age in router updates. Shift+F4 captures live queue state, graph and search diagnostics, the latest route timing interval and visible selected-unit details. Compare the same battle in Godot to establish the baseline.

### 1B — Remove head-of-line blocking

Refactor existing scheduler, not collision or route solver. Maintain ordinary FIFO and deferred refinement FIFO with one active refinement workspace initially. Move graph misses to refinement queue instead of leaving them at the ordinary head. Maintain one canonical pending-key admission across both stages, combined capacity and original request age; never publish partial or invalid routes. Process ordinary graph work while refining other requests, within an explicit combined bounded budget. Start conservatively: existing 8 ordinary work slots/update and 512 refinement pops/update are ceilings, not additive guarantees. Reserve part of ordinary allowance when refinement is active, account for graph builds (at most one per update, avoid adding a full graph build plus full budgets blindly), and tune with route timings. Ensure both queues make progress; no unbounded scan of deferred graph work. Keep 4096 total pops/request and 120-update backoff initially. If necessary expose small shared config knobs and a master toggle with documented defaults/fallback. Use no threads or per-unit pathfinding.

Preserve completion semantics (cache eviction order, pending removal, failure vs inconclusive, attack-point metadata, individual clearance-exit recovery), structure probes, field refresh/reset and queue counters. Preserve exact footprint and corridor validation. Retain old router cadence initially if changing it would expand the pass; evaluate a fixed-simulation-tick work budget separately with consistent pause/battle-speed semantics across callers. No wall-clock-dependent correctness decisions or claims of deterministic replay until verified.

Acceptance: a difficult refinement no longer prevents an already admitted ordinary request from completing within its own fair scheduling budget. Total pending count includes active and deferred work, cap cannot be exceeded, and neither queue starves. Compare current route CPU and frame spikes before increasing any budget. Report remaining search failure rate separately from latency.

Implementation: bounded routing uses independent FIFO queues and one refinement workspace. Mixed updates use half of each lane’s standalone allowance, or alternate lanes at one configured ordinary slot. Cold graph builds occupy their own update. The owner reported fewer units moving with independent scheduling enabled, so the original scheduler is the default while collecting comparable captures. To compare, enable **Enable Independent Route Scheduling** in `DefaultSimulationSettings.tres` and restart the battle. Use identical seed, unit mix, camera, map opt-in and battle speed. Check the accessible bridge, narrow bridge and disconnected bank cases, with slope limits enabled and disabled. Compare pending/active ages, solved versus inconclusive counts and route timing before tuning budgets. Source review completed. Godot .NET build and the owner’s river-battle timing comparison remain pending.

### 1C — Useful safe movement during pending work

Use existing validated follower/corridor reuse first; do not discard a still-relevant safe leg solely because the target moves a little. If no follower exists, consider a short bounded approach toward the destination or a proven useful bridge approach, stopping outside exact footprint clearance. Use the existing field sweep/corridor and movement clipping, map bounds, terrain speed, combat stopping and separation paths. No blind straight-line step into blocked terrain, no crossing unverified water, no per-tick multi-ray fan or full search. Memoize/stagger a small local attempt and stop retrying until meaningful movement, goal, route result or field revision changes. A validated approach waypoint is not a validated full route.

Important: moving while waiting can churn source-sector keys, strand requests or concentrate units at the river edge. Coordinate pending representative/source identity with 1D; retain useful pending work if still relevant, revalidate entry on use, and cap new request admission. Do not simply move every unit to the closest shoreline regardless of crossing direction. Preserve Hold Ground and other orders, combat/attack stop behavior, structure approaches, clearance escape and charge rules. If useful progress cannot be certified cheaply, hold and report the reason.

Acceptance: rear troops can make safe progress where possible instead of freezing in open space; no collision leakage, oscillating banks, accidental order completion, or FPS regression. Truly blocked units may remain stationary.

### 1D — Shared routing and request lifetime

Implementation: index the latest successful cached route per source sector and unit type. A blocked unit may join a validated suffix if its own entry and final approach pass exact clearance. Probe the current and nearest adjacent source sector on a staggered eight-update cadence. Live steering renews shared requests by key and preserves representative endpoints. After 120 unused updates the scheduler can drop a request when it reaches service, including an active refinement. Structure probes retain their lifetime semantics. The existing FIFO and capacity remain the admission policy. Cross-type sharing and regional route discovery require separate evidence. The original scheduler remains the default.

Measure why cache reuse fails before adding infrastructure. First improve reuse for same type/profile: retain a valid route through small target changes, allow a bounded search for a usable entry farther along an existing route (exact validation), keep stable representative goals while pending where semantically correct, and avoid repeatedly issuing equivalent or stale coarse/fine/individual requests. Coalesce interest by source/destination sectors or shared corridor where valid; don't treat every moving enemy as a separate long-distance planning problem.

Then evaluate reuse across compatible types only with proof of equivalent movement permissions and clearance (including slope profile, tier/forest/bridge eligibility and radius); conservative larger-clearance reuse must still pass the receiving field checks. Never key solely by size tier or angle. Prefer shared validated corridor segments over unsafe merging of full routes with different attack ranges or endpoint semantics.

Use age-based fair admission/retry and bounded stale-request handling. Do not cancel shared requests when one subscriber retargets; only discard if no relevant consumers or a safe expiry policy is established. Invalidate all derived work on relevant obstacle/terrain revision; avoid unnecessary full-router resets for unrelated events and preserve existing correctness on forest crushing, structures/wrecks and bridge edits. Track churn and queue age without new all-unit scans. Keep caches and workspaces bounded. Avoid multiplying expensive refinement workspace counts; if still needed trial a small round-robin number under the same total work cap.

Acceptance: fewer duplicate/retry requests and better cache use for a distant platoon targeting enemies across the river, with unchanged legal route checks and no starving rear units.

## 5. If the platoon is still stuck: decision tree

| Evidence | Next action |
| --- | --- |
| Ordinary age high, queue near capacity | Inspect admission/retry churn and measured budgets; do not blindly increase cache/queue size. |
| Refinements dominate and often hit 4096 pops | Inspect graph PortalOnly fallback, crossing distance, source/goal attachment and exact bridge approach connectivity; scheduler fixes alone do not make these searches succeed. |
| Bridge visible but no legal crossing | Inspect actual water opening, width vs footprint, approach slope limits, rock/forest/wall overlap and map edge routes. Test slope master/map opt-in off in a controlled comparison. Fix authoring/compile error if present; never remove valid obstacles. |
| Valid route ready/following, unit stationary | Investigate MovementSystem stop conditions, separation/contact and bridge congestion. Do not solve this with more A*. |
| Frequent router refresh or target churn | Identify invalidation owner or repeated goal-sector changes; preserve valid work where revision permits. |
| No crossing and disconnected banks | Report unreachable only with adequate connectivity proof; consider reachable alternate enemy selection as a separate gameplay decision. |

### Conditional NAV-REGIONS1 — strategic crossing corridors

If exact legal far crossings exist but local searches cannot reliably find them, implement the existing NAV-TERRAIN1D/NAV-REGIONS1 direction under separate approval. Build bounded coarse regions and exact-checked portal links from movement occupancy, explicitly including valid bridges, narrow passages and bank approaches. Plan a shared long-distance corridor between compatible navigation regions; local steering handles entry, passage and exit. Cache by terrain revision, compatible clearance and permissions; use bounded demand-driven or startup-staged construction consistent with BATTLE-LOAD2/NAV-CACHE1. Validate all edges and final steps in authoritative field. A coarse connectivity miss is not automatically proof of disconnection. Avoid dense per-unit grids, per-unit Godot agents, repeated whole-map searches or flow fields for every moving target. Consider bounded shared destination/bridge flow fields only after profiling demonstrates repeated local convergence as a remaining bottleneck.

This is the more direct architectural remedy for hundreds of soldiers needing the same distant bridge. It should not be built speculatively before the simpler responsiveness passes and owner testing, but do not declare the river problem resolved merely because queue latency improves.

## 6. Delivery and validation

- Work one authorized pass at a time, inspect the current source and update status here and relevant feature docs. Preserve stable IDs, saved maps, ground/air separation, exact obstacles, tier/slope rules, combat, rendering and existing optimizations.
- Prefer focused diff review, one basic C# build where practical and a small directly relevant smoke check under the repository's minimal validation policy. Owner handles extended gameplay/FPS tests. Record actual checks, no invented measurements.
- Owner acceptance: same 384 × 384 river battle, 1k vs 1k; repeat on 256 and larger 768/1024 maps as practical. Include distant legal bridge, narrow bridge fitting infantry only, genuinely disconnected banks, changing targets and a destroyed/crushed obstacle. Compare time to first safe movement, current/oldest pending age, time to first validated crossing route, successful traversal vs queue throughput, failed/inconclusive searches, route CPU and frame-time spikes. Aim for prompt useful movement (ordinary requests within a few seconds under representative load) without repeated tens-of-seconds stalls where a valid route exists; numerical latency/FPS targets require owner baseline.
- Do not increase total CPU load without measuring tradeoffs. Do not change scenery, unit balance, global slope values, or unrelated battle features as part of this work.
- Append concise devlog entry for each completed implementation; push focused commits to main per owner instructions. This document alone is not source implementation.

## Codex handoff prompt

Read AGENTS.md and plans/Navigation/NAV-RESPONSIVENESS1.md in full. Verify current main. Do not repeat source-complete 1A, 1B or same-type 1D. Follow the ordered section 8 follow-up when authorized: NAV-TARGET1A/B first for the mountain target-lock report, then measured gameplay-preserving optimizations. Preserve exact movement permissions and bounded CPU budgets; retain the river platoon acceptance scenario. Finish remaining 1C/1D extensions only when evidence and separate authorization warrant them. Do not automatically implement NAV-REGIONS1 or change terrain balance. Follow minimal validation, update documentation and milestone status, and commit/push each authorized pass to main. Report measured vs unverified findings and blockers.

## 8. Unified navigation follow-up — reachable combat targets and gameplay-preserving performance

**Owner direction (2026-12-02):** Merge the movement/terrain optimization audit into this existing navigation plan. The detailed Claude-informed engagement roadmap, including independent toggles, is in section 9 and governs the NAV-TARGET1A/B implementation. This section is the ordered live-navigation follow-up, not a separate competing roadmap. Source baseline `5f80f999b30b625fb88e1207141a3a8ae708c9b4`. The commit already caches exact route-end checks by field identity, exact goal, footprint and stop; reuses sector keys, gates formatted route debug strings, and avoids redundant clearance-overlay clearing. Preserve those changes. Source findings are not measured profiler results.

| Order | Milestone | Scope | Status |
| --- | --- | --- | --- |
| 1 | NAV-TARGET1A / NAV-ENGAGEMENT1A | Diagnose and expose route/target outcomes to acquisition; no change to combat policy yet (see section 9) | Source Implemented · Awaiting Owner Validation |
| 2 | NAV-TARGET1B / NAV-ENGAGEMENT1B–1E | Weapon-aware approaches and bounded alternate target recovery (see section 9); 1F–1H are follow-ups | 1B Source Implemented · 1C–1E Planned |
| 3 | NAV-PERF1A | Per-type field references, no-op displacement and exact flat-ground fast paths | Planned |
| 4 | NAV-PERF1B | Exact query acceleration and terrain LOS reuse | Planned, profile first |
| 5 | NAV-PERF2A | Separate static and dynamic obstacle indexing (live part of NAV-CACHE1) | Planned |
| 6 | NAV-PERF2B | Revision-aware selective route/queue invalidation (live part of NAV-CACHE1) | Planned |
| 7 | NAV-PERF3 | Reuse slope triangle analysis across authored slope profiles | Planned, startup-focused |
| 8 | NAV-RESPONSIVENESS1C / NAV-REGIONS1 | Useful safe progress and regional crossings where still justified by evidence | Existing conditional scope |

Do not redo completed 1A/1B/same-type 1D or the exact memo optimization from 5f80f99. Independent scheduling remains default-off unless separately tuned with owner evidence. Existing BATTLE-LOAD1/2 startup diagnostics and incremental graph preparation retain their own scope and dependencies. NAV-PERF2A/B refine the existing NAV-CACHE1 work, not a second static/dynamic cache. Coordinate with its startup/retry caching requirements; do not duplicate graph slicing or regional planners. Preserve SIM60, exact footprint, movement angle, tier and terrain speed rules, combat targeting priorities, crowd separation, bridges, trench overrides, wreck destruction, faction fairness and bounded workloads.

### NAV-TARGET1A — Mountain target lock: diagnosis and shared result contract

Owner screenshot/report: large steep mountain between northern and southern tank groups; Tier 1 infantry climb it from both sides and fight on the summit. Tanks cannot climb their authored slope profile but choose summit infantry and remain stationary even while other enemies exist. At the illustrated late stage the HUD shows 7 Blue and 122 Red remaining; the screenshot does not identify actual selected targets, exact route states, map dimensions, or legal alternate firing positions. Reproduce and capture a selected tank with Shift+F5/F4 before asserting the precise cause of every stall.

Verified source gap at 5f80f99:
- `CombatSystem.PrepareTargets` uses `SpatialGrid.FindPursuitEnemy`; `CombatSystem.Acquire` retains a live detectable target, performs budgeted nearby searches, and uses scheduled far pursuit refresh. These paths do not consult a ground movement reachability outcome. `SpatialGrid.FindEnemy/SearchLocal` and pursuit tree search (including filtered variants and incumbent) use distance, tags, detection and applicable sight, not an engageable approach proof. Ordinary local acquisition can pick the closest target again. A retained target inside local range may not trigger the far-pursuit refresh.
- `ObstacleNavigation.Steer` tries exact direct approaches, shared followers and cache routes; pending/full queue, cached failure, blocked goal or inconclusive retry can return the current position. `MovementSystem.Step` then stops the unit for zero remaining movement. No general feedback from that result to automatic target selection exists. The end-of-acquisition fallback to previous target intentionally preserves a dead target as a temporary movement waypoint; do not reuse a rejected **live** enemy through that fallback.
- Natural slopes are unit-owned movement restrictions (Tier 1 examples 50°, standard Tank 30°, Light Tank 35°, Tank Destroyer 25°), not inherently LOS blockers. A target on inaccessible ground can still be perfectly engageable by a direct weapon from a legal firing position or by indirect artillery. Do not test only the target center against the tank's movement field or require the tank to reach its exact location.

Add a compact shared route/engagement outcome from the existing router/steering and actual combat approach checks: clear/engageable now, following validated route, pending/queue full, inconclusive/budget exhausted, failed attempt for representative endpoints, exact goal blocked, and proven no reachable engagement approach (only where adequate proof exists). Use stable target identity plus relevant movement profile, source/goal context, attack stop/range, field revision and weapon/LOS inputs. Do not treat a shared route failure or coarse blocked cell as proof for every follower; do not add synchronous A* in acquisition or per-candidate long-distance LOS/routing. Keep route outcome distinct from target eligibility and from actual movement due to combat/crowd/turning. Report current target, rejection/retry reason, bounded alternate attempts, selected replacement and revision in existing selected debug and capture aggregate counters without per-frame army scans. Preserve current behavior in this diagnostics pass.

### NAV-TARGET1B — Engageable alternative targets, without cheating terrain

Owner-approved design direction to plan: autonomous units should prefer a legal, useful enemy they can engage over indefinitely holding for an inaccessible enemy. If no usable alternative is known, holding safely/retrying is valid; never force a tank onto the mountain. Implementation requires separate authorization.

- First preserve valid firing positions, including legal approach to a standoff point, current range/terrain/cover sight, indirect fire and actual attack/weapon timing. Determine engagement accessibility rather than whether the enemy's center is traversable. Keep direct terrain sight separate from slope-only movement obstacles. Do not prematurely abandon a reachable enemy on the other bank with a legal distant bridge.
- Feed verified/attempt-specific route results to existing staggered acquisition. Proven unavailable engagement approaches can be excluded for the relevant profile and endpoints/revision. Repeated bounded individual failures or inconclusive searches can temporarily deprioritize the exact enemy for a short documented retry window **without declaring unreachable**. Queue full, pending, cold graph or transient congestion alone is not failure. Require a useful alternative or bounded fair retry; no immediate target churn on each SIM60 tick. Allow current legal firing even if old route attempt failed.
- Reuse existing local search and pursuit tree candidate budgets, staggered intervals, target variety, concealment, darkness, range/minimum range, tags/priority and stable tie breaks. Apply exclusion/deprioritization consistently to incumbent, local ordinary/ranked/filtered search, global pursuit and preparation where appropriate, not just clearing `Target[i]`. Prevent immediately selecting the same rejected live target via previous-target fallback. Keep separate last-position intent if needed for legitimate dead-target pursuit. Limit attempts per acquisition/update and memory per active unit/shared profile; no all-enemy scan, per-enemy path request, or per-unit nav agents. Existing shared route/queue scheduler remains authoritative; request at most bounded alternate work and renew shared requests fairly.
- Keep exclusion scoped and reversible: expire on meaningful target/source motion, current field revision/change, legal shot availability, relevant range/weapon/filter/order change, death, reset or documented retry expiry. Do not clear player Only Target or tag settings because an eligible enemy is unreachable; the already implemented exhausted-tag reset is only for no living eligible enemies. Preserve explicit Focus Target, Hold, Move/Attack Move, opening orders, structure objectives and reserve rules. Explicit focus on a blocked enemy should report the blocked condition, not silently pick a different enemy. Review automatic order acquisition separately; no unapproved command policy changes. Aircraft unaffected.
- Acceptance: reproduce mountain scenario with tanks north/south and summit infantry, plus reachable opposing tanks/infantry around base. Tanks must engage legal targets/approaches instead of permanent summit fixation. Test infantry climbing unchanged, direct tank firing at summit from a clear legal position, hill crest occluding shot, indirect artillery, reachable summit via legal low-gradient ramp, far legal bridge, inaccessible bank, only inaccessible enemies remaining, enemy descending mountain, obstacle removal/new wreck, target death, priority/Only Target and explicit focus. No false "unreachable" from bounded search miss; no endless oscillation; both factions symmetric. Track time to useful alternate acquisition, route demand, wait ages, LOS, FPS and CPU using same seed/settings. Owner runtime acceptance required.

**PERF-CAPTURE2 — Source Implemented · Awaiting Owner Validation.** Shift+F6
aggregates existing movement, obstacle, routing, targeting and rendering
profiles across HUD resets and live field/router replacements. Use the detailed
captures to prioritize NAV-PERF1A/1B and NAV-PERF2A/2B. The capture changes
measurement only.

### NAV-PERF1A — Low-risk movement hot-loop cleanup

- `ObstacleNavigation` already stores per-type movement field references. Share a revision-bound per-catalogue array with `MovementSystem`, normal/hard separation, command movement and other hot consumers of `ObstacleField.ForUnit`. Cache exactly the existing profile (tier, slope, boundary, forest/wreck rules) and renew on field identity/revision/catalogue change. No duplicated field rebuild or permission changes.
- Audit no-op displacement after exact clipping, barricade traversal, crowd correction, forest/wreck contact and landing: skip redundant position writes/grounding marks only when position truly unchanged and no independent grounding need. Retain facing/animation/damage/dirty work that is required even while stationary; preserve interaction side effects including contact, wreck crushing and movement flags. Do not skip legitimate collision correction.
- Skip height gradient work for provably flat terrain via existing `HasElevation` contract after verifying plateau semantics; preserve uphill/downhill factors, rounding and exact grounding for non-flat terrain. Profile these small changes separately and keep one focused pass.

### NAV-PERF1B — Exact query acceleration

- Retain existing BVH/rounded swept-circle collision, map boundaries and interior escape. Optional conservative spatial empty-space accelerator may bypass the exact tree only when the **entire swept footprint** is proven clear for the current field; uncertain or near-obstacle cases always use exact checks. No coarsening terrain, destination-only checks, tunneling or new false-blocked paths. Include dynamic revisions and clearance radius. Measure hit rate vs lookup/build overhead; omit if unhelpful.
- Investigate exact terrain sight reuse at existing `ProjectileSystem.HasTerrainSight` / `TerrainHeightField.SurfaceHit` callers. Cache only equivalent muzzle/aim geometry, turret/mount/weapon mode, relevant terrain revision and actual query semantics; preserve prism, indirect fire, range and real projectile collision. No stale time-based sight shortcut or reducing firing/target cadence. Audit existing BlockedSightCache before adding new state.
- Profile corridor/clip/sight queries and reuse counters, compare exact returned results including boundary, corners, grazing, overlapping wrecks/escape and moving targets. No speculative new memory-heavy grid without demonstrated benefit.

### NAV-PERF2A/B — NAV-CACHE1 live obstacle revisions

`WreckField.Combine` currently copies static rectangles and constructs a new field; `BenchmarkArena` calls `RebuildBattleNavigation` on consumed wreck changes (0.15s coalescing interval) and destroyed defenses/dense changes. New router allocates follower/memo arrays and drops existing routes, queues and lazy graphs. Natural slope occupancy can add thousands of rectangles. This is a source-confirmed whole-field rebuild, not proof that it dominates any specific capture.

2A: retain immutable static obstacle index and separate small dynamic blocker representation; exact composed queries preserve nearest hit, any hit, overlap, escape, clearance, boundary, bridge, tier/slope, and sight/projectile distinctions. Dynamic additions/removals and dense forest/structures need explicit provenance/version rules. Preserve authored structures and tower husks correctly; not every change is purely cosmetic. Avoid rebuilding unchanged static profile indexes or carrying mutable battle-local state across retries. Reuse existing NAV-CACHE1 identity and bounded memory design.

2B: preserve valid followers, cache entries, queued work and static graph data across unrelated changes where proof permits. Invalidate/revalidate every affected remaining segment, entry/finish, pending representative path, refinement and graph edge before use; any uncertain result falls back to current full invalidation. Additions must not allow stale corridors through wrecks; removals must reopen failed/blocked route results and permit new shorter approaches, without permanent stale negative results or indefinite old detours. Maintain current exact clipping as final guard and don't use it as substitute for route validation. Update the 5f80f99 exact finish memo, approach margin and waypoint proofs with current field identity/revision. Keep bounded local invalidation and fair request ages; no full-route all-unit scan each frame. Preserve dynamic forest/defense/fortress and retry lifecycle; coordinate with BATTLE-LOAD2 graph slicing. Measure refresh cost, route/queue retention and revalidation counts; test new wreck on/away from route, destroyed structure, removed blocker and simultaneous changes. Use conservative reset when incompatible.

### NAV-PERF3 — Shared slope analysis for startup

`NaturalSlopeMovement.Compile` invokes `NaturalSlopeOccupancy.Compile` per distinct ground slope angle, each running `BuildNaturalSlopeMask` over finalized heightfield triangles. Existing 25/30/35/40/45/50-degree profiles can share exact triangle gradient magnitudes/classification work. Retain strict threshold comparison, native 2.1-unit triangles, 1-unit conservative rasterization, crossing overrides, deterministic merging and current per-profile/aggregate cell/rectangle safety limits. No silently dropped blockers, altered angles or approximate slope thresholds. Profile load time and memory; verify identical resulting occupancy for all six profiles, flat maps, authored plateaus, bridges, trenches and revision invalidation. Reuse existing immutable map cache where appropriate, not per-frame slope scans.

### Delivery

Follow AGENTS.md and lessons-learned.md, current navigation/terrain/obstacle and unit authoring docs. Implement one authorized pass at a time, prioritize NAV-TARGET1A/B for the current mountain symptom, then measure and address low-risk hot-loop work before larger dynamic cache architecture. Run focused source/diff review and basic build where practical; owner tests representative river/mountain/open terrain battles at 256/384/768/1024 sizes and target army counts. Preserve all existing performance settings and record actual measurements only. Append devlog per implementation, update statuses, push focused commits to main. This addition is documentation only.


## 9. NAV-ENGAGEMENT1 — Weapon-aware autonomous engagement and recovery

**Status:** 1A, 1B, 1B.1–1B.5, 1C, 1D and PERF-CAPTURE1 source implemented, awaiting owner validation. Later passes are planned.
**Origin:** Owner's mountain/plateau scenario, source audit and independent Claude assessment of the supplied code excerpts. Claude had no repository access. Reinspect live main before coding; runtime hypotheses and performance benefits are unmeasured.
**Relationship:** This section is the detailed implementation contract for NAV-TARGET1A/B in section 8, not a parallel target system. NAV-ENGAGEMENT1A fulfills NAV-TARGET1A; 1B–1E together fulfill NAV-TARGET1B. 1F–1H extend the contract. Preserve existing NAV-RESPONSIVENESS1, NAV-PERF, NAV-CACHE, BATTLE-LOAD and terrain roadmap work. Do not duplicate completed instrumentation or route reuse. Coordinate pending safe progress in NAV-RESPONSIVENESS1C with 1D. Implement only explicitly authorized milestones.

### 9.1 Scenario and objective

A steep-sided mountain with a relatively flat plateau separates Blue tanks/infantry to the north and Red tanks/infantry to the south. Tier 1 infantry climb and fight on the plateau. Tanks (standard Tank max slope 30 degrees) acquire summit infantry but may stay at their original positions, even when approaching a legal firing position or engaging opposing tanks would be useful. The screenshot's surviving counts (7 Blue, 122 Red) do not prove exact target IDs, route statuses, terrain geometry or accessibility. Capture the selected tank and existing diagnostics to distinguish the causes. The tight infantry clump may also indicate a separate destination-spreading problem; inspect rather than assume.

Keep the terrain restrictions. Infantry-only summit access is desirable combined-arms gameplay. A ranged unit should seek a legal place to attack, not require physical access to its enemy's location. A crest can genuinely hide plateau-interior infantry from direct fire; no valid shot is an acceptable tactical outcome, but indefinite fixation when another legal enemy exists is not. Apply the solution to compatible ground melee, direct fire and indirect fire across mountains, rivers, bridges, dense forests, walls, trenches, rubble and structures. Preserve air simulation, weapon damage/balance, existing orders and game mode objectives.

### 9.2 Source evidence and required investigation

- MovementSystem.Step ordinarily uses units.Position[target] as destination; computes effective reach and actual terrain sight via ProjectileSystem.HasTerrainSight. The stop expression sets zero when terrainBlocked, converting a blocked shot into an exact-point pursuit. Check all attack and turret/minimum-range paths and use actual weapon semantics, not an assumed universal range formula.
- ObstacleNavigation.CanApproach uses the movement field for both travel to a standoff point and BlocksCorridor(end, goal, 0f). TryFindAttackPoint similarly tests eight alternate bearings against the movement field. CanFinish revalidates attack endpoints with the same kind of corridor test, and RouteRefinement.Step uses CanApproach for completion. A movement-only natural-slope rectangle can reject a valid shot corridor. The early full-corridor branch may also accept a route without verifying actual weapon sight. Inspect actual field construction and separateSight/StructureCombat.Sight callers; do not assume physical projectile sight is also contaminated.
- NaturalSlopeMovement compiles movement-only blockers by authored slope angle; ObstacleField.ForUnit selects tier/angle-specific movement permissions. Preserve exact collision, slope, footprint, bridge and forest rules. Existing sight fields may already separate some sources: audit/reuse those instead of duplicating obstacle layers.
- Steer returns start for pending, denied, failure, cooldown or inconclusive search. CombatSystem.Acquire and SpatialGrid/OccupiedCellTree can retain or reacquire the same nearby detectable target. The previous-target fallback intentionally supports dead-target last-position pursuit; do not let it restore a rejected live target.
- The existing bounded graph caps (256 points, 2048 inspected blockers), shared sector caches and refinement (nominal 512 pops/update, 4096 total, 120-update retry backoff) must remain. A sampled candidate miss or exhausted bounded search is not proof of global unreachability. Do not raise these budgets as a fix.

### 9.3 Mandatory configuration and performance contract

Extend the existing SimulationSettings resource and res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres, with a clearly grouped Autonomous Engagement section. Expose controls in existing DEBUG Simulation & Combat UI where practical; do not create another settings system. Exact identifiers below are proposed; document final names, defaults, dependency behavior and paths. All gameplay settings are sampled at battle initialization/restart initially. Do not promise safe live switching; a debug-panel change must clearly indicate restart required. Keep Shift+F4/Shift+F5 and existing selected-unit debug visual master semantics.

| Proposed switch | Scope | Initial rollout |
| --- | --- | --- |
| EnableAutonomousEngagement | Master for 1B–1H | Off until approved A/B; master off restores existing gameplay and existing router optimizations |
| EnableEngagementDiagnostics | Additional counters/selected details | Off; can be used independently with master off |
| EnableWeaponAwareApproaches | 1B movement vs fire distinction | Independently selectable; required for new firing searches |
| EnableFiringPositionSearch | 1C alternate weapon-valid goals | Independently selectable |
| EnableClosestReachableApproach | 1D safe partial approaches | Independently selectable |
| EnableAutomaticTargetRecovery | 1E target failure feedback | Independently selectable |
| EnableRegionalTargetExclusion | 1E coarse temporary penalty | Requires recovery |
| EnableSharedEngagementCache | 1F shared positive/negative results and leases | Independently selectable; requires relevant engagement consumer |
| EnableFiringPositionDistribution | 1G spread among verified candidates | Requires shared positive positions and firing-position search |
| EnableEngagementStalemateDetection | 1H battle-level terminal policy | Off until explicit outcome approval |

Recommended rollout: introduce new switches default-off for isolated owner comparisons; after validation the owner can enable the master and accepted features together. Stalemate remains off by default and is not authorized to change outcomes without a separate design decision. The status contract in 1A can remain a cheap value return, not an optional extra processing system. No disabled-feature queues, cache allocations, candidate sampling, timers, LOS probes, maintenance scans or diagnostic formatting. Master off bypasses new gameplay logic early and preserves existing configuration values and behavior. Existing safety/collision checks and old diagnostics are not disabled by the new master. Dependencies must degrade clearly to a supported mode without silently enabling disabled children. Reset all feature-owned state on battle reset/unload, relevant changes and invalidation. Do not disable an existing core feature in order to enable these switches.

Starting experimental tuning (not measured or final): 8 bearings x up to 3 distinct range radii, short failure retry ~4 seconds, repeat backoff capped ~30 seconds, deterministic per-unit retry staggering, up to 4 verified cached positions per compatible region, one investigation in flight per compatible key. Bound new candidate work, LOS queries, total active searches, pending keys, retries, cache entries and workspace bytes globally per update as well as per key. Choose conservative caps using existing scheduler/timing data; share its overall work envelope rather than multiplying workloads. No per-unit allocations or all-unit/all-enemy scans in the SIM60 hot loop. Use existing spatial queries, route scheduler and exact clipping. Ordinary unobstructed engagement must stay on its cheap path. No independent NavigationAgent3D, behavior trees, new physics bodies, synchronous A* in targeting or speculative connectivity/flow-field rewrite.

### 9.4 Ordered milestones

| Pass | Deliverable | Status |
| --- | --- | --- |
| NAV-ENGAGEMENT1A | Reproduction diagnostics and structured route outcomes (NAV-TARGET1A) | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B | Separate movement restrictions from weapon validity | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.1 | Scheduled and cached weapon-aware decisions | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.2 | Ordinary combat and visibility fast paths | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.3 | Legacy fallback, route outcome semantics and explicit firing-point validation | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.4 | Trouble-driven admissions, latched decisions and predictive weapon controls | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.5A | Demand-based scheduling and independent prediction budgets | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1B.5B | Engagement debug presets and effective settings | Source Implemented · Awaiting Owner Validation |
| PERF-CAPTURE1 | Shift+F6 tactical performance recording | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1C | Shared candidate generation, incremental investigation and retained routed positions | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1D | Optional closest-reachable partial approach | Source Implemented · Awaiting Owner Validation |
| NAV-ENGAGEMENT1E | Autonomous recovery and regional temporary exclusions (completes NAV-TARGET1B) | Planned |
| NAV-ENGAGEMENT1F | Shared engagement verdicts, cache and single-flight search | Planned |
| NAV-ENGAGEMENT1G | Distribute compatible units among verified firing positions | Planned |
| NAV-ENGAGEMENT1H | Optional genuine stalemate recognition and separately approved resolution | Planned |

**1A — Diagnostics and outcome API, no combat policy change.** Reuse existing selected-unit box and Shift+F4 capture. Owner reproduction: identical mountain map/seed, infantry plus tanks on each side, legal alternative enemies at base, direct shot at summit edge versus occluded interior. Record out-of-range versus terrain-blocked stops, current target and source/goal, actual progress, range/LOS, pending age and route outcome. Introduce a compact status alongside Steer waypoint (out parameter or value struct, retain compatibility for other callers): clear/following, pending, denied/queue full, cooldown, bounded/inconclusive, exact point blocked, proven engagement impossible only if adequate exhaustive proof exists. Preserve actual route semantics and original statuses across structure probes, tactical commands, clearance exits and refinement. Do not infer failed engagement solely from zero movement or cooldown; carry underlying outcome. Capture counts and selected-unit context cheaply when diagnostics enabled. No behavior change; source/diff review and one practical build. Owner confirms or refutes failure paths using actual trace.

**1B — Movement clearance versus weapon visibility.** Audit obstacle provenance and actual sight assembly. Reuse existing separation or add explicit movement/fire/sight distinctions only where absent; natural slope restrictions remain movement-only, actual terrain determines occlusion. Keep wall, water, forest, trench, wreck, cover and concealment semantics appropriate to each weapon and movement profile. Split movement endpoint validity (boundary, footprint, swept travel) from weapon validity (actual candidate height, muzzle/aim geometry, effective min/max reach, direct/indirect/projectile rules and cover). Use existing terrain/projectile sight calculations, with a position-based query if needed; never teleport a unit or spoof its state to query LOS. Review CanApproach, TryFindAttackPoint, refinement completion, CanFinish, shared route attachment and approach/finish memos; keep melee physical-contact and explicit point/structure movement semantics distinct. A route can be geometrically valid without its firing position being valid. Keep weapon-specific LOS out of generic movement route keys where possible: choose/check firing goals in engagement policy, route to points using existing router; if any shared attack-goal route remains, its validation and key must include the relevant weapon semantics. Do not simply remove all obstruction checks. Actual firing remains authoritative. Acceptance: slope-only corridor permits legal shooting across it, true crest/solid cover still blocks where appropriate; water can block driving without blocking a valid shot; melee cannot attack across impassable barriers. Switch off restores prior approach behavior.

**1B.1 — Staggered engagement decisions.** Schedule the existing weapon-aware approaches independently of SIM60. Optionally reuse per-unit positive and negative decisions until the next refresh or invalidation. Cap admissions and preserve the existing route queue and actual firing checks.

**1B.2 — Engagement fast paths.** Keep ordinary legal shots on a cheap path, reuse equivalent visibility inputs, and remove repeated speculative checks from tactical, guard and Fortress movement where possible. Measure with engagement diagnostics before changing defaults.

**1B.3 — Correctness follow-up.** 1B.1 already corrected the CommandMovement constructor and forwarded diagnostics to the Fortress router. This pass preserves legacy ranged stopping when a new point is rejected, separates endpoint generation and typed validation, and distinguishes timed cooldown from retry suppression for unchanged failed requests. Captures distinguish steering calls from unique units for each outcome.

**1B.4 — Planning follow-up.** 1B.1/1B.2 already supplied the shared scheduler, reuse and flat-geometry checks. This pass admits speculative work on blocked approaches or cached decisions needing refresh, keeps a valid cached point across successful route attachment, and backs off unsuccessful attempts. Optional current-shot and indirect-arc predictions default off. The indirect fallback uses a conservative obstacle and terrain chord. Ground-only candidate validation and normal weapon execution remain separate.

**1B.5 — Performance foundation.** Schedule by eligible engagement requests at a fixed configured cadence, independent of allocated army capacity. Reuse pursuit outcomes and separate admission, candidate and terrain-query limits. Cache retained intentions whenever scheduling is active. The tactical debug menu can stage Legacy or Optimized 2 Hz and displays active and next-battle settings.

**PERF-CAPTURE1 — Performance recording.** Copy a tactical battle interval with Shift+F6. Compare identical seeds, composition, camera and battle speed. Compare 1C independently from the existing Optimized preset.

**1C — Bounded firing-position search.** Cheap priority: fire now if legal; use existing direct advance to a weapon-valid stopping position if possible; only on obstruction/failure request alternative candidate selection. For terrain-blocked ranged units do not set combat pursuit to the inaccessible enemy center under the enabled feature. Sample up to eight deterministic bearings around enemy (initially oriented toward attacker) and up to three radii within actual usable min/max range, e.g. near 90% reach, intermediate and closer legal distance. Include current useful positions; closer is not necessarily better under a cliff. Reject illegal footprint/map position first, then range and actual weapon visibility using correct height/cover/arc predicates. Indirect weapons use their real trajectory/eligibility semantics, not a blanket bypass of all collision. Route to the best validated candidate as an ordinary point goal with zero point-stop; candidate legality does not guarantee reachable route. Try bounded alternatives asynchronously through existing router; preserve valid existing approach/follower while searching when safe. Revalidate on target movement, relevant geometry/weapon changes and arrival; avoid unnecessary retargeting/replanning. Keep target entity separate from firing waypoint; do not conflate live order destination or dead-target waypoint. Share budgets and limit outstanding candidate/route attempts even before 1F. Acceptance: tank can advance to a valid edge-infantry firing position, cannot shoot through crest or climb illegal slopes, seeks another angle when appropriate, and no unbounded search or per-tick sampling.

**1C delivery —** A deterministic sequence uses up to eight bearings and three standoff distances. Each shared admission consumes at most three alternative slots. The existing candidate and terrain budgets remain in effect. Investigations retain their cursor, and accepted positions retain their point route across scheduled revalidation. A bounded unsuccessful point route advances the investigation without changing the target. 1C defaults off and requires the master and weapon-aware approaches. Enable it separately after selecting Optimized 2 Hz.

**1D — Closest reachable approach fallback.** Independently gated, coordinate with NAV-RESPONSIVENESS1C. When no firing candidate has been found, optionally retain the best useful reached node of the existing bounded search as an explicitly partial route, based on validated progress toward a useful engagement or crossing, not distance alone if it would lead away from a viable alternative. Reconstruct only existing validated predecessor edges and recheck exact entry/segments, footprint, map bounds and actual field revisions. Do not publish as a successful complete path, trigger final order arrival, or infer a proved disconnect. Hold and reassess at endpoint. Prefer already available viable enemies over mass cliff/shoreline convergence once recovery exists. Require meaningful improvement, bounded retries and hysteresis; no oscillation or blindly marching into cliff faces. Pending queue work is not a failure and must not be canceled merely because one unit uses a partial approach. Acceptance: useful movement toward reachable attack area where justified; no illegal crossings, premature order completion, repetitive movement or mass piling. Owner can disable independently if it worsens gameplay or FPS.

**1D delivery —** Failed bounded firing-point refinement can retain one scored endpoint and reconstruct up to 24 existing links. Partial progress stays in the same bounded result cache but never enters the complete-route index. Direct and available complete routes retain priority. At the endpoint, hold for at least two planning periods before advancing the existing 1C investigation. 1D requires 1C and defaults off.

**1E — Autonomous target recovery and regional embargo.** Integrate structured outcomes into existing staggered acquisition, not a new per-tick behavior tree. Compact failure/backoff and context (e.g. expiry tick, count, target cell and source context; exact layout determined from live state). A queued/denied/cold request or transient congestion alone incurs no penalty. Inconclusive/repeated actual failed attempts allow short temporary deprioritization, never a proof of no route. Exact blocked point does not prove a ranged target is impossible. Proven no engagement needs stronger evidence than bounded candidate sampling; longer finite cooldown only when justified. Distinguish valid-route no-progress (sampled time/distance and combat/crowd/turning context) from search failure. Reuse bounded local and pursuit candidate budgets, test exclusions for incumbent, local/ranked/filtered and occupied-cell searches, and prevent rejected-live-target fallback. Initially support per-target recovery and separately switchable regional exclusion: penalize a small target cell for the relevant source sector, movement permissions and weapon class rather than sequentially rejecting each of 122 plateau infantry. Use short expiry and deterministic jitter/backoff; preserve legal current shots, prefer viable replacements, hold/retry if none. Clear or bypass stale negatives after meaningful target/source movement, relevant weapon/range/eligibility or field changes, expiry, death or reset. No permanent blacklist, no global region ban or hard denial based on another unit's inconclusive search. Preserve Only Target and prioritization (do not clear merely because targets are inaccessible), explicit Focus/Hold/Move/Attack Move and structure objectives. Explicit focus can report blocked rather than silently switch. Acceptance: tanks switch to other valid targets within bounded acquisition/retry time, re-engage descending infantry, no oscillations, no penalty for pending requests, no changes to infantry climbing or aircraft. Validate 1B/1C and 1E together before claiming plateau symptom resolved.

**1F — Shared engagement cache and single-flight lease.** Reuse existing shared navigation ownership/lifecycle, not another pathfinder. Bounded allocation-free or preallocated table keyed conservatively by compatible movement profile (actual clearance/tier/slope/forest/bridge permissions), weapon/range/LOS class, target cell, source supersector, relevant faction/eligibility where needed. Entry holds investigating lease, positive candidate(s), or short-lived attempt-specific negative with confidence, expiry and generation/context. One compatible investigation per key; others reuse valid work or hold/continue existing useful movement. Lease expires/cancels safely on owner death, target motion, supersession, reset and invalidation; ensure fairness and bounded table replacement without orphaning in-flight requests. Do not share across incompatible weapons or geometry. Recheck actual unit entry, travel, target and firing validity before using positive result; a cached negative is a temporary hint, not proof for every member. Short TTL for dynamic negative hints, with relevant local revision or conservative invalidation for static changes where supported; do not rely on TTL alone for collision/positive safety. Coordinate with NAV-PERF2A/B revision-aware obstacle caching rather than inventing global invalidation architecture. Preserve existing exact field refresh fallback; no stale route through new wreck or wall. Track cache hit/miss, leases, expiry, duplicate work, negative rejection and actual costs. Acceptance: 500 compatible tanks approaching same plateau group do not independently schedule hundreds of equivalent investigations; different sides/weapon classes can legitimately require separate work. Measured improvement required before enabling by default.

**1G — Firing-position distribution.** Independently gated on shared positive candidate support. Store up to four verified distinct candidate points initially; choose deterministically using unit ID and compatible available positions, bounded local congestion checks only if needed. Validate each assigned goal and actual LOS, use existing separation, and allow alternative if a point becomes invalid. Do not claim four points can physically accommodate 500 tanks; evaluate spread and consider limited legal nearby offsets only with exact validation. Avoid synchronized convergence, reshuffling on every tick and repeated path churn. Do not change formation or melee clumping outside this scope without evidence. Acceptance: compatible tanks use multiple legal positions when available, no worse pile-ups, route demand and combat effectiveness measured, disabling restores normal choice.

**1H — Stalemate detection, separate opt-in.** First report a potential genuine stalemate via cheap existing damage/kill/progress and engagement counters over a configurable unpaused simulation-time window. No per-frame whole-army scan; distinguish pending/refining, unresolved bounded searches, viable progress, defensive orders, reinforcements, timers and changing terrain. No damage alone is not sufficient; uncertain navigation does not prove all enemies impossible. Validate separately for Clash, Offense, Defense and Fortress Defense (objectives/timers differ). Owner must approve draw/result/timeout policy before enabling automatic resolution; no unapproved victory/defeat, progression, rewards or campaign effects. Default off. Acceptance: isolated armies reported correctly without ending live battles during ordinary delays or intentional Hold Ground; only approved modes conclude under approved rules.

### 9.5 Owner acceptance and delivery

Read AGENTS.md and all required root docs, lessons-learned.md, navigation/obstacle/terrain/combat/projectile/command docs and applicable unit authoring requirements; inspect live source and all call paths. Preserve existing stable IDs, saves, exact movement, SIM60, combat timing, projectile behavior, structure/air semantics, faction fairness, route caches and workload caps. No new gameplay scope outside the authorized pass.

Owner A/B matrix: same seed/map/settings/army counts/camera/battle speed with master off, then individual features on, and cumulative accepted settings. Mountain cases (edge target visible, interior occluded, accessible ramp, alternative tanks, no alternatives, infantry descends); open plains with thousands of units; river with legal far crossing, no crossing and narrow bridge; forest concealment and dense heavy restriction; wall/ruins; indirect artillery and minimum-range weapons; target death/tag priorities/explicit focus; dynamic obstacle add/remove; tactical Test Clash and applicable shared modes. Capture selected unit decisions, time to useful movement/attack/alternate target, route status counts, queue ages, failed/inconclusive attempts, candidate and LOS work, cache reuse, actual CPU/frame time and FPS. Include large map and mixed army trials; never claim performance without measurement. Stop and investigate regressions before proceeding; if a feature costs too much disable it individually, compare, and revise rather than silently raising budgets. No extensive AI-run testing; follow minimal validation policy (source/diff and one practical build), leave gameplay/FPS acceptance to owner. Update roadmap status, relevant docs and devlog in each authorized implementation commit; push to main.

### 9.6 Deliberately deferred

No regional connectivity preprocessing, hierarchical routing, flow fields, larger graph or refinement limits, per-unit AI agents, permanent exclusion, or new tactical behavior framework. Reconsider NAV-REGIONS1 only if measured inconclusive rates/valid far crossings demonstrate a need. Regional target embargo here is a lightweight temporary selection hint, not regional pathfinding. Keep NAV-PERF1A/1B and subsequent existing optimization work available as separate measured passes; do not conflate engagement correctness with FPS optimization.
