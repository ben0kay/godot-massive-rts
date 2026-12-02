# NAV-RESPONSIVENESS1 — Eliminate prolonged route waiting in large battles

**Status:** 1A, 1B and same-type 1D source implemented, including exact finish-check optimization in `5f80f99`. Owner baseline and gameplay validation pending. Section 8 consolidates new NAV-TARGET1A/B and NAV-PERF1A–3 follow-ups with NAV-CACHE1.
**Repository:** ben0kay/godot-massive-rts · **Branch:** main  
**Source reviewed:** `34cbd6e495d004986ba3f415ddffc8221d61278c` (2026-12-02). Reinspect current main before coding.  
**Engine:** Godot 4 .NET / C#

## 1. Owner report and objective

On a 384 × 384 Test Clash with approximately 1,000 units per side, rear units can take tens of seconds to start moving or stop for approximately 30 seconds during travel. The selected-unit red target line shows a valid enemy, and the selected-unit debug box reports "Waiting for route". The owner specifically describes an entire rear platoon on the opposite side of a river becoming stationary together while awaiting routes. Units sometimes resume movement eventually. The earlier 768 × 768 Fight startup delay (~60 seconds) is related performance context, but is a separate measurement from live navigation stalls.

Goal: when a legal crossing or detour exists, get compatible units moving towards it promptly, without a CPU spike or sacrificing exact obstacle rules. Preserve mass-army performance, including the intended 10k–25k-unit scale. A genuinely disconnected bank or unsuitable crossing may correctly prevent movement. Do not promise that queue changes alone will solve every river crossing.

No runtime trace of the reported battle was supplied; the source mechanisms below are verified, but their actual relative costs and the legality of that particular crossing remain unmeasured.

## 2. Mandatory preparation

Read AGENTS.md and its required root documents in full, lessons-learned.md, GAMEPLAY/NAVIGATION/README.md, WORLD/OBSTACLES/README.md, WORLD/TERRAIN/README.md and relevant benchmark/simulation documentation. Review [NAV-TERRAIN1](NAV-TERRAIN1.md), [natural terrain roadmap](NAV-AND-NATURAL-TERRAIN-ROADMAP.md) and [BATTLE-LOAD roadmap](BATTLE-LOAD-ROADMAP.md). NAV-TERRAIN1A–C already exist; do not repeat them. NAV-REGIONS1 is the same conditional regional-routing scope as NAV-TERRAIN1D, not another parallel system. BATTLE-LOAD2 already owns incremental graph preparation; coordinate rather than duplicating it.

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

Read AGENTS.md and plans/NAV-RESPONSIVENESS1.md in full. Verify current main. Do not repeat source-complete 1A, 1B or same-type 1D. Follow the ordered section 8 follow-up when authorized: NAV-TARGET1A/B first for the mountain target-lock report, then measured gameplay-preserving optimizations. Preserve exact movement permissions and bounded CPU budgets; retain the river platoon acceptance scenario. Finish remaining 1C/1D extensions only when evidence and separate authorization warrant them. Do not automatically implement NAV-REGIONS1 or change terrain balance. Follow minimal validation, update documentation and milestone status, and commit/push each authorized pass to main. Report measured vs unverified findings and blockers.

## 8. Unified navigation follow-up — reachable combat targets and gameplay-preserving performance

**Owner direction (2026-12-02):** Merge the movement/terrain optimization audit into this existing navigation plan. This section is the ordered live-navigation follow-up, not a separate competing roadmap. Source baseline `5f80f999b30b625fb88e1207141a3a8ae708c9b4`. The commit already caches exact route-end checks by field identity, exact goal, footprint and stop; reuses sector keys, gates formatted route debug strings, and avoids redundant clearance-overlay clearing. Preserve those changes. Source findings are not measured profiler results.

| Order | Milestone | Scope | Status |
| --- | --- | --- | --- |
| 1 | NAV-TARGET1A | Diagnose and expose route/target outcomes to acquisition; no change to combat policy yet | Planned |
| 2 | NAV-TARGET1B | Bounded reachable/engageable alternate target acquisition | Planned |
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
