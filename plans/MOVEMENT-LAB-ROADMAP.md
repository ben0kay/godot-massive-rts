# MOVEMENT-LAB1 — Isolated Movement and Separation Laboratory

**Repository:** `ben0kay/godot-massive-rts` · **Branch:** `main` · **Engine:** Godot 4 .NET / C#
**Primary performance target:** 5,000 simultaneously active units.

## 1. Objective

Build an independent simulation for comparing autonomous movement, separation, local avoidance, targeting and movement into combat range. Launch it from the in-game Level Editor. Experiments require separate approval before any production adoption.

## 2. Preparation and references

Read `AGENTS.md` and mandatory documentation. Review current movement, separation, spatial indexing, acquisition, engagement, profiling and Level Editor transitions. Read `claude-optimize.md` and [NAV-QUADTREE](NAV-QUADTREE-SKELETAL-ROADMAP.md), especially Section 8 on BAR-inspired crowd movement and separation.

Research references include [BAR / Recoil](https://github.com/beyond-all-reason/RecoilEngine), [Bevy RTS Sim](https://github.com/ggand0/bevy-rts-sim) and [Unity ECS BattleSimulator](https://github.com/GwahaedirHL/BattleSimulator). Study architecture and design tradeoffs without transplanting code or changing production algorithms.

## 3. Isolation

Keep the scene, controller, catalogue, arrays, movement, separation, spatial indexing, acquisition, combat, renderer, debug UI, diagnostics and scenarios under `LABS/MOVEMENT_LAB/`. Reuse only suitable non-simulation utilities and UI styling. Production `UnitState`, `MovementSystem`, `SeparationSystem`, `SpatialGrid`, `CombatSystem` and `ObstacleNavigation` are outside the lab. Keep the launch and return path as the sole editor integration so removing the lab requires only removing that hookup.

## 4. MOVEMENT-LAB1A — Editor integration and foundation

**Source implemented · Awaiting owner validation.**

- Add **Movement Lab** at the bottom of the normal in-game Level Editor using Sci-Fi styling. Enter the separate scene, suspend the live editor and keep production battles out of the background. Retain unsaved terrain, units and editor settings in the original session. Use **Return to Editor** to dispose of the lab and restore the same session. The lab has independent terrain and units and also runs directly with F6.
- Implement flat-ground XZ simulation, fixed SIM60, data-oriented arrays, MultiMesh batches, independent camera and controls, seeded two-faction deployment, count and composition settings, start/pause/reset, 0.5×/1×/2×/4× playback, initial repeatable presets and individual selection.
- Count presets are 100 for visual debugging, 500 for small tests, 1,000 for baseline, 2,500 for medium tests and 5,000 for the primary performance target. Support custom counts, with larger runs treated as optional stress tests.
- Keep the first comparison baseline simple and bounded. Use no per-unit scene nodes, physics bodies or NavigationAgent3D instances. Complex terrain and quadtree navigation remain deferred.

## 5. Experimental catalogue

| Shape | Experimental role |
| --- | --- |
| Circle | Small melee infantry |
| Square | Heavy melee infantry |
| Triangle | Ranged infantry |
| Rectangle | Light vehicle |
| Large rectangle | Heavy vehicle |

Use simple blue and red faction colours and inexpensive geometric visuals. Definitions store footprint radius, speed, weight, maximum health, damage, attack range, preferred engagement distance, cooldown, turning speed and push resistance. Runtime state records current and previous position, facing, velocity, faction, target, movement intention, actual and separation displacement, engagement state, stationary duration and stuck duration. Optional initial combat applies direct damage without projectiles.

## 6. MOVEMENT-LAB1B — Movement, targeting and engagement

**Strategies A and B source implemented · Awaiting owner validation.** The lab selects one batch strategy per run. The baseline retains the 1A stopping rule. Preferred range enters a hold closer to its target and resumes pursuit beyond weapon reach. Target selection and damage resolution remain lab-owned. Strategies C/D and obstruction-based recovery remain planned.

| Strategy | Scope |
| --- | --- |
| A · Direct pursuit | Baseline movement toward the target. |
| B · Range-aware approach | Valid attack position, melee and ranged reach, preferred range, mixed footprints, hysteresis, repositioning and holding a valid firing position. |
| C · Local repulsion | Bounded steering away from neighbors with tunable avoidance radius and strength. |
| D · Predictive avoidance | Neighbor positions, velocities, directions and footprints, bounded queries and cached steering. May land with 1C. |

Test melee against melee or ranged, ranged against ranged, small versus large, mixed speeds, enemies entering/leaving range, death/replacement and stationary attacks. Distinguish approach, in-range, waiting, voluntary stationary behavior, physical obstruction, corrective displacement and genuine lack of progress. Keep units stationary when they already have a valid position. Use intent, actual displacement, engagement and obstruction to detect stuck units. Bound recovery and retargeting with cooldowns and local queries.

## 7. MOVEMENT-LAB1C — Separation and avoidance

**LAB-SEP1 and the initial LAB-SEP2 solver are source implemented · Awaiting owner validation.** The fixed-default, bounded solver and Off baseline are selectable per run. LAB-SEP2 tuning controls and later separation experiments remain planned. Keep optional avoidance independent from physical separation, with at most one physical solver active.

| Experiment | Scope |
| --- | --- |
| LAB-SEP1 · None | Disable separation and avoidance for the movement/targeting baseline. |
| LAB-SEP2 · Weighted overlap correction | Footprint-aware spatial grid, unordered pair-once checks, different sizes and weights, tunable passes, candidate budget, desired gap, strength, weight influence and tick displacement cap. |
| LAB-SEP3 · Soft directional avoidance | Compare repulsion alone, alongside physical correction and off. Measure avoided overlaps and total CPU. |
| LAB-SEP4 · Stationary pairs | Skip only verified clear, unchanged pairs. Recheck overlapping, newly spawned, displaced or geometry-changed units. Preserve moving vs moving and moving vs stationary checks and stationary blocking. Measure idle ranged formations. |
| LAB-SEP5 · Predictive steering | Bounded relative position, velocity, movement direction, distance, footprint, weight and push resistance. Skip non-movers and expose an independent toggle. |
| LAB-SEP6 · Stagger and cache | Stable ID phases at 60/30/20/15/10 Hz, reuse directions between updates and invalidate on meaningful changes. Preserve correctness-critical checks. |
| LAB-SEP7 · Physical cadence | Compare every tick, every second/third tick and adaptive movement/congestion frequency. Keep movement SIM60 and measure penetration, jitter, crowd stability and CPU. |
| LAB-SEP8 · Mixed footprints | Compare uniform and footprint-aware grid sizing, separate large-body indexes and size-aware layers. Preserve conservative cross-size discovery and deduplication. |
| LAB-SEP9 · Parallel separation | Immutable snapshot, bounded detection, isolated worker corrections, deterministic merge and safe application. Compare sequential and parallel with identical scenarios. |
| LAB-SEP10 · Parallel movement | Immutable position/target/spatial snapshots and independent proposals, controlled authoritative application. Profile worker overhead, synchronization and total cost. |

Use bounded workers and reusable buffers. Avoid per-unit allocations and concurrent writes to shared authoritative state.

## 8. MOVEMENT-LAB1D — Repeatable scenarios

**Planned.** Reproduce seed, starting positions, unit attributes and simulation settings. Use isolated lab obstacles for passage tests.

| Scenario | Purpose |
| --- | --- |
| Opposing infantry blocks | Basic movement and combat |
| Infantry versus ranged army | Movement into attack range |
| Mixed infantry and heavy vehicles | Footprint and weight interaction |
| Stationary allied formation | Stationary pair optimization |
| Infantry advancing through archers | Allied yielding |
| Opposing marching columns | Predictive avoidance |
| Dense melee engagement | Contact stability |
| Encirclement | Movement around crowded targets |
| Narrow passage | Congestion and throughput |
| Two-way narrow passage | Opposing traffic |
| Stationary ranged battle | Repeated collision calculations |
| Continuous movement, no combat | Raw movement performance |
| Repeated target replacement | Retargeting performance |
| Mass battle start | Simultaneous movement demand |

## 9. MOVEMENT-LAB1E — Complete UI and debug visualization

**Planned.** Use a compact, collapsible Sci-Fi panel. Provide playback, scenario, count, composition, seed, combat and return controls. Show effective movement and physical solver settings. Expose soft/predictive avoidance, stationary optimization, parallelism, separation/avoidance rates, neighbor budgets, strengths, footprint and weight. Prevent incompatible selections.

Selected-unit visuals include the target line, footprint, attack and preferred range, desired/actual/separation/avoidance vectors, query radius, movement state, stationary and stuck time. Global overlays include the grid, occupied cells, overlaps, idle/stuck units and units in range. Use a master visual toggle with negligible disabled cost.

## 10. MOVEMENT-LAB1F — Profiling and comparison

**Initial Shift+F6 clipboard capture is source implemented · Awaiting owner validation.** Automated A/B, detailed movement quality, and the full recording breakdown remain planned. Show top-right FPS and triangles. Record average FPS, 1% lows, spikes, tick time, achieved rate, dropped ticks and active units. Attribute CPU to spatial build, acquisition, movement, range checks, physical separation, soft/predictive avoidance, correction application, worker synchronization and render-data updates.

Record candidate/overlapping pairs, mean/max penetration, budget hits, stationary skips, displaced units and avoidance calculations/cache hits. Track moving, stationary, attacking, in-range and stuck units, time to engagement and time obstructed, replacements, passage throughput, displacement and unnecessary reversals. Allow copy/export and matched A/B with identical scenario, parameters, seed and duration. Evaluate total CPU, collision accuracy, engagement responsiveness and movement quality alongside FPS.

## 11. MOVEMENT-LAB2 — Future isolated terrain experiments

The refinement foundation below delivers the isolated terrain presets, slope limits and direct terrain legality baseline. Terrain-aware route alternatives, shared regions, quadtree, flow fields and shared routes remain separately authorized experiments.

## 12. Performance safeguards

Target 5,000 active units with fixed SIM60, bounded work, batched rendering, reusable buffers, minimal allocations and dormant inactive scenes. Disabled experiments should bypass calculations, allocations and indexes. Avoid duplicate workloads and per-unit nodes.

## 13. Production integration policy

Keep experimental results in the lab. After comparable tests, document best and poor performers, CPU changes, movement quality, gameplay tradeoffs, production and future quadtree compatibility and existing optimizations worth preserving or adapting. Production adoption needs separate owner approval and a dedicated milestone.

## 14. Implementation order and status

| Milestone | Scope | Status |
| --- | --- | --- |
| MOVEMENT-LAB1A | Editor integration and simulation foundation | Source implemented · Awaiting owner validation |
| MOVEMENT-LAB1B | Movement, targeting and engagement | Strategies A/B source implemented · Remaining scope planned |
| MOVEMENT-LAB1C | Separation and avoidance experiments | Off baseline and initial weighted solver source implemented |
| MOVEMENT-LAB1D | Repeatable scenario suite | Planned |
| MOVEMENT-LAB1E | Full controls and debug visualization | Planned |
| MOVEMENT-LAB1F | Recording and matched A/B | Initial Shift+F6 capture source implemented |
| MOVEMENT-LAB2 | Terrain and navigation experiments | Deferred |

Introduce essential controls and diagnostics with each milestone so it can be exercised immediately.

## 15. First milestone acceptance

Launch `UI/Editor/LevelEditor.tscn` with F6, edit a level without saving, open **Movement Lab** from the bottom of the tools sidebar, change count and composition, start, pause and reset, pick a unit, then return and verify the editor changes and undo history. Also launch `LABS/MOVEMENT_LAB/MovementLab.tscn` directly and try the 5,000-unit preset. Follow the repository's minimal validation policy. This is the original 1A acceptance checklist. The refinement authorization and acceptance are tracked below.

## 16. MOVEMENT-LAB-REFINEMENT1 — Experimental algorithm testing foundation

All items below are source implemented and await owner build, gameplay and 5,000-unit performance validation.

| Milestone | Implementation |
| --- | --- |
| LAB-FOUNDATION1 | Stable run factories and independent batch contracts for targeting, engagement, navigation, movement, avoidance and separation. Direct navigation and Off avoidance are the initial choices. |
| LAB-FOUNDATION2 | Slot reference and bounded staggered nearest acquisition, independent engagement choices, half-distance reference and clamped movement, post-correction attack range and progress metrics. |
| LAB-FOUNDATION3 | One reusable sparse grid shared by enabled targeting and separation. Off and weighted overlap correction with gap, passes, budget, strength and correction cap. Stationary units remain included. |
| LAB-FOUNDATION4 | Independent Blue/Red weights, editable catalogue and defaults, repeatable formation controls and per-type slope limits. |
| LAB-FOUNDATION5 | Twelve deterministic scenarios with independent hold and march orders. |
| LAB-FOUNDATION6 | Flat, rolling, steep hill, walls, water, river and passage presets. Shared swept legality for accepted movement and separation. Direct navigation surfaces blockage without planning around it. |
| LAB-FOUNDATION7 | Effective algorithm IDs, per-run settings, save/load/duplicate, single- and ten-tick stepping, timed runs and playback controls. |
| LAB-FOUNDATION8 | Shift+F6 with optional detailed phase timings, frame histogram, collision metrics and movement quality. |
| LAB-FOUNDATION9 | Opt-in selected unit and global diagnostic overlays. |
| LAB-FOUNDATION10 | Matched simulation-only A/B with fixed tick count, deployment fingerprint and clipboard reports. |

### Owner acceptance

Check the launch and return path with unsaved Level Editor work. Confirm a fixed-tick A/B rejects a changed seed or duration. Use Dense melee at 100, 1,000 and 5,000 units and record both timing and displacement quality. Use SteepHill and the terrain overlay to compare the tank and infantry limits, including units pushed from behind. Compare the two passage scenes by centre-line crossings per simulated second as well as stuck and overlapped units.

### Production transfer notes

The registry isolates algorithm decisions from scheduling, UI and rendering. The production equivalents are target acquisition, engagement-position selection, steering proposals, authoritative terrain clipping and pair correction. Adapt a measured winner against the production data and legal-movement interfaces, and retain SIM60, the existing diagnostics and rollout switches. Any route proposal should stay independent of the backend where possible so rectangle and future quadtree routers can be compared.

Record the problem, matched CPU and quality measurements at 5,000 units, failure cases, query/data requirements, and compatibility with production unit attributes, terrain, SIM60, debug switches and future quadtree. No candidate has owner acceptance yet. The LAB-EXP1 through LAB-EXP12 sequence starts only after separate authorization.
