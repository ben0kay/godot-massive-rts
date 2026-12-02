# NAV-RESPONSIVENESS1 — Eliminate prolonged route waiting in large battles

**Status:** 1A, 1B and same-type 1D source implemented. Owner baseline and gameplay validation pending.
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

Read AGENTS.md and plans/NAV-RESPONSIVENESS1.md in full. Verify current main. Implement NAV-RESPONSIVENESS1A followed by 1B first; preserve existing exact movement permissions and bounded CPU budgets, and keep the owner-reported distant river platoon as the acceptance scenario. Implement 1C and 1D in focused passes when authorized, using the measured results to guide safe movement and reuse. Do not automatically implement NAV-REGIONS1 or change terrain balance. Follow minimal validation, update documentation and milestone status, and commit/push each authorized pass to main. Report measured vs unverified findings and blockers.
