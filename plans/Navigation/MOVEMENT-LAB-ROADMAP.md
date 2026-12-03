# MOVEMENT-LAB1 — Isolated Movement and Separation Laboratory

> The [lab-local SEP-A optimization roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md) tracks the active separation versions. Earlier experiments are documented below for research.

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

**Off, SEP-A Original, SEP-A.1, SEP-A.2 and SEP-A.3 are selectable.** Original is the startup default and permanent reference. Weighted Grid and SEP-B through SEP-D are retired from the dropdown. Their source and IDs remain available for research, and older snapshots stage Original with a load notice.

| Experiment | Scope |
| --- | --- |
| SEP-A · Optimized physical separation | Lab-only footprint-sized grid and contiguous pair scanning. Owner observed 5,000-unit SIM60 in a short rendered run. |
| SEP-B · UEBS-inspired directional cell probing | Swept directional probes and limited overlap relief. Owner rejected the current dense-melee movement behavior. |
| SEP-C · Unity ECS-inspired soft repulsion | Bounded snapshot steering with local overlap relief. Owner rejected excessive dense-melee overlap. |
| SEP-D · BAR-inspired predictive avoidance and physical pushing | Staggered predictive steering and the unchanged SEP-A physical correction. Completed research. Owner retired D after similar visible quality with roughly 30% higher total simulation CPU in the latest rendered captures. |
| GPU-EXP1 · Isolated GPU compute simulation investigation | Evaluate transfer, synchronization, authoritative state and end-to-end cost in a separate sandbox. Deferred. |

### Historical SEP-A acceptance against Weighted Grid

Use Dense melee at **1,000, 2,500 and 5,000** total soldiers. Run **Fixed-tick A** with Weighted Grid and **Fixed-tick B** with Optimized Physical Separation (A). Keep seed, attributes, combat, solver settings, and tick duration fixed. Compare total simulation CPU, separation and nested grid cost, candidates, budget hits, observed penetration, and actual progress. Repeat with rendered **Timed run** captures at 1× to check achieved SIM60 and visually assess movement. Pair-observed penetration varies with candidate coverage, so check final overlap visually as well.

The SEP-A grid width uses the largest deployed radius and configured gap. Far-separated formations may coarsen the grid to stay within its allocated cell budget. Both solvers can leave contacts unresolved when the candidate cap is reached. Targeting still queries its original index at the original radius. No production changes or follow-up experiments are part of SEP-A.

### SEP-A owner measurements

Dense melee, flat, seed 12345, all Circle infantry, spacing 0.8, initial distance 10, combat enabled.

| Metric | 1,000 | 2,500 | 5,000 |
| --- | ---: | ---: | ---: |
| Average FPS | 60.1 | 60.1 | 60.1 |
| Simulation CPU/tick | 2.991 ms | 7.628 ms | 10.005 ms |
| Separation CPU/tick | 1.868 ms | 5.053 ms | 6.591 ms |
| Mean observed penetration | 0.143 | 0.169 | 0.190 |
| Budget hits | 0 | 0 | 0 |
| Skipped ticks | 0 | 0 | 0 |

These are owner-rendered SEP-A runs with differing lengths and surviving unit counts. The 5,000-unit result establishes observed SIM60 for that short run. It does not establish an A/B win.

### Archived SEP-B owner finding and transfer

The owner observed an almost complete stop for about three seconds after opposing armies met. Only a few soldiers then moved sideways. The current dense-melee behavior was rejected. Strict unit sweeps and sequential reservations are plausible contributors. SEP-B is retained as a source reference. SEP-A remains the preferred production candidate based on current evidence. SEP-A formed broad, relatively natural battlefronts in the owner's runs.


Use SEP-A as fixed-tick A and **Directional Cell Probing (B)** as fixed-tick B. Run Dense melee at 1,000, 2,500 and 5,000, then Mixed infantry and tanks, Stationary armies, Tank through allied infantry and Narrow passage. Enable **Sample final overlaps (captures)** on both arms. Keep profiles, deployment and duration matched. Check natural attack movement, congestion and terrain first. Compare total simulation time, shared final overlap depth, blocked units and progress. Repeat rendered at 1× for FPS, 1% lows and achieved SIM60. Probe checks and collision pairs measure different work.

SEP-A is `LabOptimizedSeparation.cs` / `sep.optimized-a`. It needs position, alive state, effective radii, mass/resistance and terrain acceptance. It is a post-movement pair solver with a contiguous grid. Adapt it independently at the production separation stage with production correction limits, clearance and mixed-footprint validation.

SEP-B is `LabDirectionalSeparation.cs` / `sep.directional-b`, with `LabOccupancy.cs`. It needs the proposed step, alive state, positions, effective radii, mass/resistance, weapon reach and terrain acceptance. It sweeps actual footprints through a mutable centre grid, commits legal motion in deterministic order and uses the updated grid for limited contact relief. Its query budget can stop movement conservatively in dense traffic, and sequential reservations can introduce order bias. A production trial would need a movement reservation stage compatible with production motion, fixed SIM60, hold/attack behavior and the same authoritative terrain/obstacle validation for moves and pushes. It can be evaluated independently of SEP-A; production transfer needs separate approval and matched measurements.

The public architectural reference is Brave Games' [SimpleArmy.cs](https://github.com/brilliantgames/BG-C-Software-Renderer/blob/main/Raster%20Engine/Scripts/AiStuff/SimpleArmy.cs). It illustrates directional grid lookups, slowdown, steering, small pushes and smoothed motion. The lab uses independently implemented multi-occupant buckets, swept clearance and reservations.

### Archived SEP-C acceptance and transfer

Use **Optimized Physical Separation (A)** as Fixed-tick A and **Soft Directional Repulsion (C)** as Fixed-tick B. Enable **Sample final overlaps (captures)** in both. Use Dense melee at 1,000, 2,500 and 5,000 soldiers, then Mixed infantry and tanks, Stationary armies, Infantry vs stationary ranged, Tank through allied infantry, and Narrow passage. Compare steering and correction time, total simulation CPU, sample penetration, blocked/stuck units and time to attack range. Run rendered captures at 1× for achieved SIM60. Watch the initial contact line for a prolonged stall, and use the longest crowd stall counter as supporting evidence. The owner rejected SEP-C after observing units nearly on top of one another in dense melee. FPS was acceptable to the owner. The limited contact correction was insufficient for that run. SEP-C is retained as a source reference.

SEP-C is `LabSoftRepulsion.cs` / `sep.soft-c`. It receives planned displacement, the shared pre-movement index, alive state, footprint radii, weight and push resistance. Steering operates on one position snapshot with a bounded neighbor budget, smoothing and a forward component floor. The existing terrain acceptance stage applies steered moves. Optional contact relief rechecks one previously sampled neighbor per unit after movement, computes corrections from the same post-movement snapshot and then submits corrections through terrain acceptance. Newly created overlaps may wait a tick for correction. Heavy congestion can still compress or delay the crowd, and the neighbor cap can miss contacts.

The architectural reference is the Unity ECS BattleSimulator [MoveToTargetSystem.cs](https://github.com/GwahaedirHL/BattleSimulator/blob/main/Assets/Scripts/Systems/MoveToTargetSystem.cs). It combines desired movement with a separation direction built from a neighbor-position snapshot. The lab uses independent footprint, mobility, smoothing and terrain rules. A future production trial would place SEP-C steering after desired movement planning and before terrain clipping, then test its local correction handoff with mixed-footprint combat and stationary holds. Carry production footprint/weight conventions, route-goal limits, terrain rules and SIM60 into that trial. Production transfer requires separate approval.

### Archived SEP-D acceptance and transfer

**Predictive Avoidance + Physical Separation (D)** is `LabPredictiveSeparation.cs` / `sep.predictive-d`. It snapshots planned and actual velocity, checks relative closest approach against summed footprints, and steers laterally with a fixed positive forward component. It uses the shared pre-movement spatial grid when targeting has already built it. Stable unit IDs stagger queries and cached steering is cleared for target, movement, contact and material threat changes. Heading and accepted movement remain owned by the existing lab stages. Actual engagement targets are excluded from predictive steering and holding units do not steer. The existing authoritative terrain sweep accepts movement and pushes.

The physical phase is one `LabOptimizedSeparation` instance with exactly the configured passes, budget, gap, strength and cap. The default stays at two passes each tick. Disabling predictive avoidance yields the SEP-A physical path for the same input and allocates no predictive buffers. The optional avoidance settings default to a 0.30 s horizon, strength 0.45, an update every three ticks per unit, 20 candidates, and previous-direction smoothing weight 0.55.

Use **SEP-A as Fixed-tick A**, **SEP-D as Fixed-tick B**, with common final overlap sampling enabled in both. Run Dense melee at 1,000, 2,500 and 5,000, Mixed infantry and tanks, Infantry vs stationary ranged, Opposing marching columns, Tank through allied infantry, Narrow passage, Two-way passage, and Stationary armies. Run Continuous March with combat off at 5,000 to profile sustained population. For diagnostic comparison, use D on both arms and toggle only predictive avoidance. Use rendered captures at 1× to check SIM60, longest crowd stall and actual front movement. Compare total simulation CPU, steering and physical time, shared grid work, final penetration, initial attack range timing and total pushes. This was the pre-retirement validation recipe.

Reference: Recoil's [GroundMoveType.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/GroundMoveType.cpp), [QuadField.h](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/Misc/QuadField.h) and [GroundMoveSystem.cpp](https://github.com/beyond-all-reason/RecoilEngine/blob/master/rts/Sim/MoveTypes/Systems/GroundMoveSystem.cpp). The lab adapts their staged local prediction, staggered reuse and independent physical response. It retains its own relative-motion model, collision grid and terrain checks. Prediction can miss rapidly changing or unexamined neighbors, and lateral steering cannot route around impassable terrain. A future production trial would need to preserve intended movement and engagement goals, read production XZ velocities and effective footprints, and use production terrain acceptance before the established physical stage. The owner chose to continue optimizing the SEP-A physical solver.

### Versioned SEP-A roadmap

| Version | Scope | Status |
| --- | --- | --- |
| SEP-A — Original | Stable reference (`sep.optimized-a`) | Owner validated at 5,000 infantry and mixed footprints |
| SEP-A.1 | Optimized collision mathematics (`sep.optimized-a.1`) | Preliminary performance results inconclusive |
| SEP-A.2 | Safe elimination of redundant collision checks from Original (`sep.optimized-a.2`) | Source implemented · Awaiting owner runtime validation |
| SEP-A.3 | Parallel physical separation from Original (`sep.optimized-a.3`) | Source implemented · Awaiting owner runtime validation |
| SEP-A.4 | Mixed-footprint spatial indexing if profiling justifies it | Conditional |
| SEP-A.5 | Experimental GPU compute | Requires separate approval |

Each future version starts from the last owner-approved version. Original remains directly selectable for matched comparison.

A.1 caches ordered type-pair contact radii, squared radii and normalized mobility weights. The deployment selects a constant-pair scan if every deployed radius and effective mobility matches, or a mixed-type scan indexed by the two slot types. New run construction rebuilds the constants from edited lab attributes and settings. A.1 retains exact distance and direction operations, accumulation order and the deterministic coincident-position axis. A squared cap precheck avoids the length calculation for below-cap displacement, and borderline or over-cap pushes use the existing clamp. Floating-point boundary behavior should be checked in runtime comparisons. Both versions gate the same counters behind detailed capture profiling and time scan, grid and clearance symmetrically.

To transfer an approved improvement, derive the cache from production effective radii, weight, resistance and gap. Tie it to their lifetimes, including any runtime modifiers and roster changes. Carry over the constants and cap check independently at the production pair-response stage. Retain production traversal, stationary participation, correction limits and authoritative terrain/obstacle clearance. Mixed-path lookups and the uniform specialization need matched profiling in the production pipeline before adoption.

A.2 retains Original’s collision mathematics and rejects provably clear forward-neighbor cell groups within the original candidate budget. The [dedicated roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md) records the validity rules, costs and A.2 acceptance matrix.

#### Matched A.1 acceptance

Use Original for Fixed-tick A and A.1 for Fixed-tick B. Match seed, settings, attributes, profiling, tick count and deployment fingerprint. Enable detailed profiling and independent final overlap sampling in both. Repeat rendered at 1× with the same camera and debug settings.

| Setup | Coverage |
| --- | --- |
| Dense melee, flat, 1,000 / 2,500 / 5,000 Circle units | Uniform fast path and scaling |
| Mixed infantry and tanks, 5,000 | Mixed footprint, weight and resistance path |
| Continuous march, 5,000, combat off | Sustained full population |
| Identical and mixed pairs, including custom radii and mobilities | Correction magnitude, direction and weighted split |
| Coincident pairs of each ID parity, held units and terrain-clipped pairs | Deterministic fallback, stationary participation and legal displacement |

Use per-unit displacement for the small correction cases. Compare total simulation and separation CPU, nested scan/response, grid and correction/clearance CPU, candidate and budget counts, penetration, final overlap sample and incomplete queries, progress and stalls. Compare achieved SIM60 and skipped ticks in rendered captures.

The [SEP-A roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md) records the latest owner benchmark, including the deployment fingerprint and power profile. Compare fresh matched captures for direct scan timing.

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

Record the problem, matched CPU and quality measurements at 5,000 units, failure cases, query/data requirements, and compatibility with production unit attributes, terrain, SIM60, debug switches and future quadtree. SEP-A has limited owner runtime evidence as recorded above. The owner rejected SEP-B and SEP-C for dense-melee behavior. SEP-D is retired following the owner’s rendered captures. GPU-EXP1 requires separate authorization.
