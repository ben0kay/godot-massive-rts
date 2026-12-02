# BATTLE-PACING1 — Skeletal Roadmap

**Status:** Draft proposal / not approved for implementation.  
**Created:** 2026-12-02.  
**Purpose:** Capture the owner's desired direction for future iterations. This document is not authorization to implement any milestone.

## 1. Desired battlefield feel

The owner likes the deliberate, weighty pace of the current 0.5× battles, especially the movement of armies and the time between combat actions, but dislikes slow projectile flight. Make that slower army pace the prospective new normal (1×), with projectiles retaining their current 1× flight speed. This is a change to the gameplay baseline, not a global Godot engine time-scale change or simply relabeling the existing 0.5× button.

Preserve smooth rendering, responsive controls, terrain traversal rules, unit roles, relative movement speeds and mass-army performance. Do not rebalance every authored unit individually to achieve a shared pacing change. Preserve stable unit IDs, authored levels and saves.

## 2. Tentative pacing contract

All factors below are relative to today's 1× behavior, before the player's battle-speed multiplier.

| System | Initial proposed factor / behavior |
| --- | --- |
| Ground and air locomotion, acceleration/braking, hull turning | 0.5× temporal pace |
| Melee cadence, firing, reloads, aim and turret rotation | 0.5× temporal pace (intervals approximately double) |
| Autonomous decision cadence and engagement planning | Aim for the feel of 0.5×; audit responsiveness and existing scheduled budgets |
| Shield recharge, status effects, ability durations, charge and recovery | Candidate 0.5× temporal pace; preserve internally consistent damage and timing |
| Projectile flight, guidance and collision | 1×; retain current flight behavior, arc and authored ranges |
| Muzzle, impact and explosion feedback | Prefer current 1× feel; audit animation/event synchronization |
| Camera, UI, input acknowledgement | Unchanged |
| Route queue service, correctness-critical invalidation and work budgets | Do not intentionally slow; preserve responsiveness and bounded work |
| Reinforcements, waves, construction, economy, mission timers, weather and cosmetics | Open decisions; audit per owner/system before changing |

Keep collision, slope limits, terrain penalties, spatial-index correctness, separation and targeting eligibility coherent. Avoid blindly halving every timer or update rate. Slower targets with normal-speed projectiles can alter hit probability and combat outcomes; exact legacy balance is not guaranteed.

### Player speed buttons (proposal)

| Button | Army factor vs old 1× | Projectile factor vs old 1× |
| --- | ---: | ---: |
| 0.5× | 0.25 | 0.5 |
| 1× (default) | 0.5 | 1 |
| 2× | 1 | 2 |
| 4× | 2 | 4 |

Pause must suspend authoritative combat and in-flight projectiles. Preserve existing controls and legacy behavior when the experiment is disabled.

## 3. Temporary master toggle / A-B comparison

Introduce one discoverable experimental master boolean in the existing shared simulation configuration (provisional name: `EnableBattlePacing`), not a second configuration framework. Default OFF for initial development and comparison; when ON, 1× becomes the proposed baseline. Keep the existing movement multiplier and other authored balance settings intact; apply effective pacing once, not twice. Expose an initially 0.5 army pace factor and 1.0 projectile factor if useful for owner tuning.

- OFF: original timing, scheduling, projectile behavior and speed buttons; no experimental scheduling or extra hot-loop work where practical.
- ON: new pacing, with the same speed buttons acting relative to the new baseline.
- Snapshot the setting at battle initialization/reset; require a restart for A/B switching rather than changing clocks or cooldowns mid-flight. Document actual resource path, property and semantics after implementation.
- Make the chosen pacing mode visible in benchmark/performance capture metadata. Compare identical map, seed, armies, camera, rendering and controls; report wall time and simulation time separately.
- Keep the compatibility switch at a small shared boundary, not scattered throughout units, weapons, modes or effects. Do not maintain two permanent simulations.
- If the owner accepts the new pace, a separately approved cleanup milestone removes the temporary toggle and obsolete legacy-only branches, makes the accepted pace the baseline, and updates docs/configuration. Until then retain the ability to compare and revert. Do not remove it automatically.

## 4. Current implementation anchors (preliminary source review)

- `BENCHMARK/BenchmarkArena.cs`: the shared battle loop accumulates `delta * BattleSpeed`, advances fixed steps using `Config.TickSeconds`, and calls movement, combat, air, support and projectile systems. Navigation queue servicing already occurs outside the inner fixed-step loop.
- `LEVELS/AutoBattler/BenchmarkArena.TacticalHud.cs`: existing 0.5×, 1×, 2×, 4× controls.
- `GAMEPLAY/SIMULATION/CONFIG/SimulationSettings.cs`: existing shared simulation settings and movement-speed multiplier (code default 0.8 at initial review).
- `GAMEPLAY/SIMULATION/MovementSystem.cs`, `GAMEPLAY/COMBAT/CombatSystem.cs`, `GAMEPLAY/PROJECTILES/Shared/ProjectileSystem.cs`: explicit delta-time paths, cooldowns, tick-based decisions and projectile elapsed flight; projectile collision padding also depends on unit movement.
- Inspect aircraft, guided AA, towers, status effects, terrain interactions, navigation, benchmark/real battle entry paths and mode-specific timers before choosing implementation. This is not a complete timing inventory.

## 5. Proposed milestones (all Planned)

| ID | Scope |
| --- | --- |
| PACING1A — Audit & foundation | Read AGENTS.md and mandatory docs; inventory wall-clock, battle-clock, projectile-clock and tick-based timing owners, including all runtime modes. Decide timing semantics and introduce the reversible shared configuration. |
| PACING1B — Army pace | Integrate shared movement, combat, turning, cooldowns and eligible decision timing. Preserve terrain/collision correctness, authored ratios and existing budgeted navigation. |
| PACING1C — Projectile pace | Separate flight timing from army pace; preserve flight trajectory, guidance, interception, impact and lifetimes. Audit swept collision, stale spatial data and actual target displacement padding. B/C may ship together to avoid a misleading intermediate comparison. |
| PACING1D — Cross-system parity | Integrate aircraft, towers, secondary weapons, beams, shields, status effects, abilities and support. Resolve the open mode timer/effect decisions before altering them. Ensure pause/reset/end and all relevant battle entry paths behave consistently. |
| PACING1E — Performance & owner comparison | Investigate lower army decision/update frequencies without reducing route throughput or correctness; compare legacy 1×, legacy 0.5× and new 1×. No automatic reduction of all simulation work. |
| PACING1F — Optional acceptance cleanup | Only after explicit owner approval: adopt the chosen baseline and remove the temporary legacy comparison toggle and compatibility-only code. |

Each phase should be separately reviewable. Exact implementation sequencing and clock architecture remain subject to future iterations. Follow the repository's minimal validation policy; no broad implementation or benchmark campaign is authorized by this draft.

## 6. Performance and acceptance guardrails

- Maintain data-oriented batched simulation, existing navigation budgets, deterministic seeded workloads and efficient rendering/interpolation. Do not introduce per-unit timers, nodes or extra full-army passes just to scale time.
- Preserve the existing fixed-step foundation initially; audit whether a scaled gameplay delta or separately scheduled army ticks best fits existing dependencies. Keep projectile flight on bounded fixed steps, not arbitrary large render-frame deltas. Account for tick-count expiry, cadence, separation pushes, cache ages, interpolation and skipped steps.
- Consider reduced decision frequencies only where demonstrated safe. Slowing unit movement does not itself reduce CPU work; do not claim FPS gains without measurement.
- Do not repeat route-queue starvation: maintain bounded route service, shared routing and immediate target/order invalidation. Compare stalls and queue age as well as FPS.
- Owner comparison scenarios: large low-tier infantry melee, mixed ranged infantry, modest tank battles, river/bridge and steep terrain, aircraft and AA, and towers/shields. Compare advance time, turning, shot cadence, projectile flight, attack feedback, target response, actual battle outcomes and performance. Include high-speed and pause/reset checks.
- Useful diagnostics: rendered FPS/frame time, fixed steps per real second, skipped steps, movement/targeting/engagement/separation/projectile costs, queue depth/age, concurrent projectiles, casualties and elapsed time.

## 7. Open design questions for later revisions

- Should projectile speeds vary by weapon type under the new baseline, or remain exactly as authored today?
- Which secondary effects should feel fast (recoil, muzzle smoke, death fragments, shield impacts) and which should follow the deliberate army pace?
- Should gameplay countdowns and mode-specific economy/production/wave timers follow army pace or retain their old real-time duration at 1×?
- How should battle HUD time and benchmark time represent the new baseline?
- Should decision work stay more responsive than the old 0.5× behavior where it improves gameplay? Which update rates can safely be reduced?
- Does the changed projectile-to-target speed relationship require later balance tuning? Do not change damage, range, HP or unit costs preemptively.

**Next step:** owner review and roadmap iteration. No code changes until explicitly approved.
