# Performance

## Planned changes — at a glance

All intervals are simulation seconds. Nothing below has been implemented yet.

| ID | Operation | Current | Planned |
| --- | --- | ---: | ---: |
| PERF1 | Nearby enemy search — no valid target | 0.2 s | **0.3 s** |
| PERF1 | Nearby enemy search — valid living target | 0.2 s | **0.5 s** |
| PERF2 | Recheck blocked line of sight | Up to every 0.0167 s | **0.2 s** (test 0.1 s too) |

Keep core simulation, movement and attack execution at 0.0167 s (60 Hz).

## PERF1 — Reduce local enemy search frequency

**Status:** Planned — not implemented.

- Apply to shared ground-unit Auto Attack acquisition; stagger searches (9 and 15 acquisition steps at 30 Hz).
- Preserve target validity checks, long-range pursuit intervals and separate aircraft, tower, independent weapon and explicit tactical-order targeting behavior.
- Expose both intervals in the Benchmark UI for live comparison.
- At 20,000 eligible units, scheduled local searches fall from 100,000/s to roughly 66,667/s without targets or 40,000/s with valid targets. These are theoretical search counts, not measured FPS gains.

**Implementation:** `BENCHMARK/CONFIG/BenchmarkConfig.cs`, `GAMEPLAY/COMBAT/CombatSystem.cs`, and the existing Benchmark UI.

## PERF2 — Cache blocked line of sight

**Status:** Planned — not implemented.

- When an obstacle blocks sight to a target, remember the blocked result for 0.2 s; avoid repeating the same expensive query during that period. Make the interval configurable (including 0.1 s for comparison).
- Share compatible blocked results between movement and combat. Key by attacker, target and relevant sight/obstacle context; invalidate on target change, significant endpoint movement or changes to the obstacle field.
- Keep steering toward a position with clear sight. A cached blocked result must not freeze pursuit indefinitely.
- Do not authorize a hit using a stale clear result. Keep authoritative attack-time LOS checks, including existing terrain and weapon-specific rules. Do not confuse projectile sight with traversable navigation corridors.
- Initially focus on the shared ground-unit path; leave separate aircraft and tower targeting alone.
- Expose the blocked-sight cache interval and an off/baseline option in the Benchmark UI; measure query counts, CPU time and responsiveness near cover.

**Implementation:** Inspect `GAMEPLAY/SIMULATION/MovementSystem.cs`, `GAMEPLAY/COMBAT/CombatSystem.cs`, shared obstacle sight queries, and Benchmark configuration/UI. Reuse existing obstacle revision/cache mechanisms where applicable.

## Investigation only — navigation corridor rechecking

**Status:** Deferred for owner testing; not approved for implementation.

Current: navigation steering can run every 0.0167 s while pursuing; verified corridors and route waypoints are already reused. A possible experiment is a 0.1 s revalidation interval, but only after profiling existing cache misses. Longer reuse could delay recognizing a blocked or newly opened route, worsen congestion at bridges/corners, or cause unnecessary detours. Preserve per-tick movement collision checks, immediate invalidation on relevant obstacle/goal changes, and route progress checks. Do not change navigation as part of PERF2.

## Validation

Compare targeting/navigation CPU time, LOS queries, FPS and responsiveness in equivalent large battles before and after each independent change. Test moving enemies near cover, obstacle destruction, wreck creation and narrow passages. Keep measured results separate from theoretical savings.
