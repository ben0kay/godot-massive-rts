# STRATEGIC-PURSUIT1 — Shared Brain for Long-Distance Pursuit (Skeletal Roadmap)

**Status:** Future proposal / not authorized for implementation.
**Recorded:** 2026-12-02.
**Scope:** Autonomous ground armies; start with ordinary melee infantry and archers.

## Owner's idea

Massive RTS differs from Beyond All Reason (BAR): soldiers autonomously seek enemies across the battlefield, rather than normally receiving a player-selected strategic movement destination. Borrow BAR's separation of fast execution and slow, staggered decisions, not its player-order assumptions.

Example: two opposing platoons of 100 Circle Infantry on a large map, each arranged in five rows of 20. Soldiers in multiple rows often select the same opposing front-row soldiers. While the armies are far apart, exact enemy identity is not particularly useful: the shared objective is to advance toward the opposing platoon. Nearby compatible soldiers could share one strategic pursuit decision ("one brain"), periodically reconsider nearby enemy groups, then resume ordinary individual targeting as enemies approach.

This is not a proposal to merge soldiers into one simulated entity, require rigid platoons, or reduce SIM60.

## Existing foundations and opportunity

- `GAMEPLAY/COMBAT/CombatSystem.cs`: staggered local acquisition, scheduled distant pursuit (0.8 seconds; optional retained pursuit refresh 1.6 seconds), bounded pursuit queries, shared spatial index. `PrepareTargets` and distant acquisition still select per-unit enemies.
- `GAMEPLAY/NAVIGATION/README.md` and [NAV-RESPONSIVENESS1](NAV-RESPONSIVENESS1.md): existing shared sector/type routes, exact entry/finish validation, shared route followers and bounded queues. Do not assume 100 soldiers currently cause 100 independent A* searches.
- Owner's 1C-enabled 2,049-unit recording (256 map, seed 12345): targeting 0.375 ms/frame, movement 3.654 ms/frame, route construction 1.810 ms/frame, engagement planning 0.006 ms/frame (included in movement), peak route queue 964/2048. SIM60 maintained. These are measured for that run only; the potential benefit here is chiefly stable destinations, reduced route churn and shared navigation work, not a guaranteed FPS gain.
- NAV-ENGAGEMENT1F concerns sharing tactical engagement investigations, not long-distance strategic pursuit; NAV-REGIONS1 concerns shared regional corridors. Coordinate with those and NAV-PERF1/2 rather than creating a competing router. Finish/validate 1D and 1E first.

## Proposed architecture

1. **Far pursuit:** compatible nearby soldiers share a target region/direction and retained strategic intent. Start with existing spatial sectors or occupied-cell summaries rather than a permanent platoon manager. Group by faction, compatible movement permissions and relevant target eligibility; avoid grouping incompatible terrain profiles or filtered orders. Suggested experimental strategic refresh 0.5–1 Hz, staggered and budgeted; preserve useful intent between refreshes.
2. **Near combat:** individual units regain ordinary acquisition, target priority, detection/concealment, weapon range, firing positions and engagement recovery. Local threats interrupt distant pursuit on the existing local cadence, independently of the group's slow refresh. Use distance hysteresis and account for weapon ranges and closing speed. Separate strategic waypoint/region from actual attack target; do not invent a live enemy or grant attack eligibility.
3. **Execution:** keep normal SIM60 movement, separation, facing, footprint collision, terrain/slope, damage and projectiles. Share a corridor only where legal, with per-unit exact entry/exit checks. Avoid sending everybody to one exact point; retain individual local approach/spread. Preserve explicit orders, guards, objectives, faction symmetry, support behavior, and existing target filters. Aircraft remain separate.

Groups can split/merge naturally as soldiers move, enemies die, or objectives change. Avoid per-tick clustering, full army pair comparisons, per-unit pathfinders, leader dependencies, permanent target exclusions, or another unbounded queue. If no valid shared result exists, fall back to normal pursuit. No omniscient target discovery beyond current rules.

## Tentative milestones (separate approval)

| ID | Scope |
| --- | --- |
| PURSUIT1A | Measure distant acquisition queries, eligible units, equivalent goal changes, route-key churn, queue deduplication and cache reuse. Establish whether group selection overhead is justified. |
| PURSUIT1B | Opt-in minimal shared distant target-region intent for compatible infantry; reuse existing spatial data and scheduling, bounded memory and stable goals. |
| PURSUIT1C | Near-combat handoff, local-threat interruption, hysteresis, group split/merge and fallback; preserve individual targeting behavior. |
| PURSUIT1D | Conditional reuse of strategic navigation corridors, coordinated with NAV-REGIONS1 and existing route sharing; only if profiling shows benefit. |
| PURSUIT1E | Validate changing enemy groups, target recovery, filters, multiple factions, terrain, and measured large-battle scaling. |

Keep an independent master switch default OFF; disabled feature must bypass its work. Do not implement from this skeletal roadmap alone. Specific grouping size, refresh intervals, thresholds and routing integration remain open decisions.

## Owner acceptance and profiling

- Mirrored 100 vs 100 (5 rows of 20) on open ground: reduce redundant far queries while keeping natural movement and local combat.
- Large 512/1024 maps with infantry-heavy armies; multiple nearby enemy groups, flank interception, enemies dying or moving away, different terrain permissions, river/bridge and steep mountain cases.
- Compare identical army/seed/camera/speed/duration/settings with feature OFF/ON via PERF-CAPTURE1; track far queries, grouping overhead, movement CPU/tick, route builds, queue peak/age, cache hits, goal churn, SIM60, FPS and 1% lows. Record startup separately.
- Require actual gameplay and performance benefit before default enablement. Preserve exact terrain and combat rules; no promised speedup.

## Priority

Deferred concept for later iterations. Current priority remains engagement correctness (1D/1E), then measured movement/navigation optimization in Section 8 of NAV-RESPONSIVENESS1. Do not interrupt ongoing Codex work or duplicate that plan.
