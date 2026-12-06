# SIMULATION

`UnitState.cs` owns stable-ID, world-space soldier arrays and the flat-ground height seam. `MovementSystem.cs` performs shared marching; `SpatialGrid.cs` reuses linked-cell storage with faction-separated heads and bounded queries. BENCHMARK configuration supplies limits. Dead IDs remain allocated until reset, but are excluded from simulation/indexing and removed from rendering. Positions are authoritative; there are no per-unit scene nodes. Terrain elevation uses a flat placeholder.

## MOVE-PROD0 profiling

The [battle recorder](../../BENCHMARK/README.md#movement-diagnostics) owns the Shift+F6 PERF-CAPTURE2 and Shift+F7 PERF-MOVEMENT-DEEP1 lifecycles. Deep instrumentation is present only inside synchronous battle and queued-routing scopes. The voluntary pass records timing and responsiveness, the router identifies pursuit/following/refinement, and obstacle queries sample actual BVH traversal and leaf provenance. Normal separation records correction outcomes during its serial application after worker reduction. Guard and morale movement, force effects and routing jobs contribute to aggregate reports without per-unit voluntary timing. Phase and query samples overlap. Original is the active movement backend, and the simulation tick boundary is the seam for future backend configuration.

## SEP1 — Soldier separation

The [SEP1 plan](SEPARATION/SEP1_IMPLEMENTATION_PLAN.md) is source implemented and awaiting owner validation. After movement, a shared XZ grid indexes living soldiers from both teams. Each pass counting-sorts living soldiers into padded cells and reads neighbouring candidates from two contiguous ranges. Cells align to world coordinates at a given width. Sparse spreads widen the cells to bound the grid scan. Over-budget searches sample a deterministic rotating window. The solver accumulates pushes, damps corrections with multiple contacts, then applies the results together. Normal uses one pass. Strong rebuilds the grid for its second pass and shares the same per-tick push cap. Off bypasses the solver.

The defaults are a 0.05-unit gap, 32 examined entries per soldier per pass, and a 0.175-unit push cap per default 60 Hz tick (scaled from 0.35 units per 1/30 second). Melee holds near the edge of its existing attack reach to avoid walking into packed bodies each tick. Projectile queries pad the pre-movement grid lookup by the maximum ordinary movement plus the separation cap. Allied-yield correction caps use the same time scaling. The candidate budget and displacement cap can leave overlap in crowded fights. SEP1 resolves local overlap and uses direct pursuit on the flat battlefield.

## SEP-PRODUCTION1 — Optional parallel normal separation

**Source implemented · Awaiting owner gameplay and performance validation.** IDs in `SeparationBackend` are `Original = 0` and `ParallelA3 = 1`. `GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` exposes `DefaultSeparationBackend` (Original) and `DefaultSeparationWorkers` (0, Automatic). BenchmarkArena reads them when building its panel. BenchmarkConfig still owns collision tuning. The right-hand Live separation controls stage changes until the next eligible tick. Level Editor Test Clash exposes the same controls and active status in Debug → Simulation & Combat → Physical Separation, synchronized with the benchmark controls. Switching releases worker resources as applicable without recreating the battle. FortressWaves uses Original independently. Hard retains its own solver. Off with Strong enemy still runs the normal pair scan with enemy-only rules.

A.3 partitions source slots by budgeted candidate counts on the existing production counting-sort grid. Each source retains the original forward stencil, salt and rotating candidate window. Lane zero is the simulation thread. Other lanes use reusable .NET thread-pool work items and private X/Z, contact and optional yield buffers. Workers read packed attributes and the faction array while the main thread waits. Tier comparisons are pure, and the trample exemption only reads charge slots, bypass flags and hit history between the trample movement stage and subsequent run-up/combat work. Only the simulation thread writes live position, health or terrain state. Synchronous joining prevents work from carrying across passes or scene transitions.

Results reduce in lane order before the existing damping, allied-yield addition, cap, terrain clearance, wreck crushing, grounding and dirty notifications. One effective lane runs the original whole scan and preserves accumulation order. Multiple lanes may round floating-point sums differently. A failed dispatch or scan joins all submitted workers, discards partial results, logs the failure and reruns Original against the same pass inputs. Failure is latched for that configuration until backend/worker selection changes or the battle is restarted. Shift+F6 marks affected captures.

Automatic uses up to four logical CPUs, reserving two where possible. Below 512 live ground soldiers or 8,000 budgeted candidates, the scan stays serial. Larger scans use roughly one lane per 4,000 candidates subject to the configured limit. Extra storage is about `8 + 12 × (workers - 1)` bytes per reserved slot, plus `8 × (workers - 1)` bytes when all optional yield buffers are allocated. Eight lanes with yielding use about 0.74 MB at 5,000 reserved slots and 14.8 MB at 100,000. Buffers allocate only when the corresponding path is used. Reinforcements normally use preallocated UnitState capacity. Original creates no worker buffers.

Source checks verified that the grid, pair rules and application match Original apart from the accumulator destination. A standalone model matched candidate traversal in 480 combinations of budgets, salts, layouts and range counts. The .NET SDK was unavailable for a build and Godot runtime checks.

For first acceptance compare Original with A.3 / 1 on a small flat saved deployment. Switch live and switch back. Then compare Original, A.3 / 4 and A.3 / 8 at 5,000 using the same deployment, scene, camera and duration. Repeat with mixed tiers, allied ranged units, stationary blockers, cavalry trample, steep terrain, walls and bridge congestion. Check sustained movement, reinforcements, pause/resume, late-battle serial fallback and exit. Compare total separation elapsed per simulation tick, SIM60 and physical quality before full-game adoption.

## SEP2 — Allied crowd yielding (planned)

[SEP2 plan](SEPARATION/SEP2_IMPLEMENTATION_PLAN.md) proposes a narrow **allies-only** exception to SEP1: advancing melee (including basic Circle infantry) can move through **stationary allied ranged** soldiers with 50% of the normal combined footprint clearance, while standing archers yield only a tiny amount. All enemy interactions and other soldier pairs retain SEP1 separation. SEP2 reuses SEP1's existing neighbour grid and remains **planned, not implemented**.

## SEP2 — Allied archer yielding

When enabled alongside Normal or Strong, advancing melee can approach stationary allied ranged soldiers to half the sum of their footprint radii. When closer, a small correction is split 70% to melee and 30% to ranged. Other allied melee–ranged pairs return to full clearance with a soft correction cap. Opposing pairs and same-role pairs use SEP1. Both corrections share SEP1's overall displacement cap. A dense allied wall can still slow or stall units.

Combat movement ramps to the authored top speed over 0.15 seconds for melee and 0.32 seconds for ranged, with braking near the existing stop distance. The benchmark resource exposes both ramp durations. A zero duration gives immediate movement for that role. Movement-only keeps its constant-speed lanes.

Stationary ranged soldiers hold their position while a living target is in exact attack range and wait for a replacement target after a kill. An advancing ranged soldier settles up to 0.25 world units inside range to absorb small shifts in target distance. Firing still uses the authored range.

Blue, Red and Green treat every other team as hostile. Local targeting picks the nearest examined enemy within its existing candidate budget. Long-range pursuit compares the nearest live candidates across opposing team trees. Area attacks and projectile sweeps use the same faction filter, and SEP2 compares the full team ID for ally yielding.

### Circle Infantry facing optimization

Round Circle Infantry does not calculate or update a movement heading. Other soldier types still turn toward deliberate movement; Circle position, movement, combat, separation and hit feedback are unchanged.

### Test Clash walker pass-over

In **Debug → Simulation & Combat → Physical Separation**, set **Walker pass-over** before starting a battle. `SimulationSettings.EnableTestClashWalkerPassOver` defaults to off. Normal separation uses the immutable catalogue pair rule with either backend. Changes apply to the next battle and Shift+F6 reports the active setting. Author a positive `PassOverMaximumTier` on a tall ground unit to test passage. Hard separation uses its existing packing rules. Intentional attacks, including charge/trample, use their existing contact rules.

## MOVE-BRAIN2

The Test Clash experiment owns the staggered 30-tick autonomous decision
phase. Ground targeting and aircraft selection share the phase without
sharing their domain-specific executors. Circle March continues to own
its existing short-step execution. Other ground units use ordinary
movement with retained distant detectability where applicable. Applied
commands, filter changes and forced displacement invalidate retained
instructions. Weapon timing, separation and the Autonomous Engagement
planner retain their existing ownership. See the [capture guide](../../BENCHMARK/README.md#move-brain2--shared-autonomous-decisions).
