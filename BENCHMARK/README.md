# BENCH0 — Source Implemented / Awaiting Owner Validation

Standalone 3D army workload arena. No performance target is claimed. No campaign, economy, research, final combat rules or advanced formation system is included.

The default Benchmark ground uses [Steel Slate](../WORLD/TERRAIN/RENDERING/SteelSlate.tres). Tune the tint, relief, seams and sheen in the material Inspector. The material shades the existing flat ground plane. Preset Tests use their authored battlefield instead.

## Launch and controls

1. Import root `project.godot` in **Godot 4.7 .NET** with its required .NET SDK installed. The standard non-.NET Godot editor cannot compile C#.
2. Build the C# project, then press **F6** with `UI/Editor/GameEditor.tscn` open and choose **Benchmark**. You can also run `BENCHMARK/BenchmarkArena.tscn` directly with **F6**. Neither launch needs a profile. **F5** opens the project’s profile picker.
3. The standalone Benchmark opens in Ranged mode with 2,000 mixed-roster units (1,000 per side). The Mixed Roster layout uses wide, shallow ranks with a 16-unit gap between the front ranks. Select total count, mode, layout and seed, then click **Spawn / Reset selected**. The button always rebuilds from the current controls, resetting deaths, projectiles, timings and simulation ticks.
4. **WASD / arrows** pan; **wheel** zooms; **Space** or the button pauses simulation. **F1** hides both left controls and the entire right diagnostics HUD, then shows both again. **F2** toggles only the left control panel and leaves the right diagnostics unchanged. **F4** or the checkbox toggles only the expanded right-hand performance details; the compact top-right metrics remain. Camera remains active while paused.
   - Open the left-side **Camera** section: **Rotation** is a live 0–360° slider (1° steps). **0°** aligns the view with the battlefield axes; **45°** restores the original diagonal. **Reset camera rotation (45°)** restores the default. WASD/arrow panning stays relative to the current view; zoom and pitch are unchanged. Click the battlefield to release keyboard focus from text/spin controls if necessary.
5. **Clear all** releases the current workload. Firing rate is live; other deployment settings take effect on spawn/reset. Pause does not interrupt a deployment already being prepared.

Supported total counts: 1k, 2k, 5k, 10k, 20k, 25k, 50k, 100k, split across blue/red. Status distinguishes requested count, prepared count and final spawned count. The overlay distinguishes spawned from currently living soldiers.

| Mode | Work performed |
| --- | --- |
| A — Rendering only | Stationary primitive MultiMeshes. No movement, grid, combat, projectile or recurring instance-sync pass. |
| B — Movement | Fixed-step marching between mirrored endpoints in separate lanes, continuously reversing at endpoints. No targeting or combat. |
| C — Melee | Grid rebuilding, staggered local acquisition, nearest-enemy pursuit, health, attack cooldowns, damage flashes and deaths. |
| D — Ranged | Mixed melee/ranged force plus pooled, moving projectiles with swept first-enemy hit checks and lifetime expiry. |

Layouts: **Opposing lines** uses rectangular opposing blocks; **Dense clusters** decreases spacing; **Distributed battlefield** uses seeded offsets across a wider battlefield. The five tactical layouts below add full-roster formations. All remain reproducible with the same count, mode, composition, resource settings and seed. Hexagon Siege Infantry is available in painted battles. Seeded presets use the original five types.

## Wider benchmark controls

The left benchmark interface is approximately **440 px wide**, up from about 310 px. Most editable settings (soldier count, mode, layout, seed, camera yaw, ranged %, paint tool, soldier type/size, faction, each team's battle order, guard radius and separation settings) now show their labels and controls side-by-side. Collapsible category headers have a contrasting blue-grey accent and their contents have recessed backgrounds to distinguish category titles from individual parameters. Long dropdown options truncate visually without expanding the entire panel; open the dropdown to read the full option. Mouse input, debug controls and actual benchmark values are unchanged.

**F1** toggles both panels as a pair. **F2** toggles the left control panel only, without changing right-side compact statistics or the optional F4 expanded diagnostics. No simulation or rendering changes are involved.

## Army balance HUD

A thin top-centre bar from [UI/GameplayHUD](../UI/GameplayHUD/README.md) reflects the current **relative number of living soldiers**. Blue occupies the left, Red the right; Green takes a middle segment in three-faction battles. Counts appear alongside the bar, and the colored proportions ease smoothly as soldiers die. It reads only existing faction counters during the 0.3-second UI update. It appears after the army has fully spawned and disappears while clearing or editing; no soldier-level scans, additional damage calculations or benchmark metric changes are involved.

## Placement grid in deployment editor

**Edit painted deployment → Paint tools → Show placement grid** displays a faint, ground-aligned placement grid (on by default), behind soldiers, obstacles and defenses. The same cells are used for placement snapping. The one-surface shader grid fades out at distant zoom, follows world coordinates under camera rotation/panning, and hides outside edit mode. The checkbox affects only presentation; save files and placement validity remain unchanged. See [DEPLOYMENT](../GAMEPLAY/DEPLOYMENT/README.md) for the rendering details and flat-terrain limitation.

## Painted battle orders

Under **Edit painted deployment → Paint tools → Battle orders**, choose **Auto Attack** or a Hold Ground variant independently for Blue, Red, and Green. Set the shared melee guard radius (default 12 world units). Melee detects and retains enemies within the full guard radius. Ranged first detects enemies within half its attack range and can retain them out to its full attack range. Both distances are measured from the painted post. The melee guard radius also bounds voluntary movement for all guards. When its area clears, plain **Hold Ground** stops in place and **Return to Position** walks back to the post. **Hold Ground – Auto Attack** switches only that faction once it has detected an enemy, gone a full local scan cycle without contact, and enemies remain alive. Guards skip cavalry charges until promoted to Auto Attack. Separation and enemy charge impacts can still displace guards. The arena reads these settings at battle start. Presets use Auto Attack. Orders are session settings.

## Movement diagnostics

Enable **CPU and separation → Profile movement** for a per-tick breakdown. Melee sidestep and contact-hold timings are estimates from a rotating 1-in-32 soldier sample. The calls and blocked counts show the actual sample, including sidestep calls that return no movement during their wait period. Cavalry run-up is timed directly. Remaining movement is the estimated residual and includes the rest of the soldier loop and charge movement. Separation and terrain grounding have their own existing measurements. Switch profiling off for baseline FPS comparisons.

**PERF-CAPTURE2 · Shift+F6** starts a detailed interval recording in the live
Benchmark or shared tactical battle arena. Press it again to copy the report.
Shift+F4 still copies the latest HUD snapshot. Recording activates existing
movement, obstacle, targeting and navigation profiling without changing the
manual switches or battle settings. Stop, reset or scene exit removes the
recording overrides. Reset completes and copies the active recording.

The report subtracts the start baseline, tallies each HUD window before
its counters reset and flushes old router and grid counters before replacement.
Movement and sight obstacle fields, including lazily derived profiles, feed one
recording total. Calls and recorded events are exact for the existing profiled
APIs. Melee timing uses the existing 1-in-32 stride and obstacle timing samples
one in 64 calls per query kind. Estimated query totals can overlap subsystem
timings. Viewport timing, draw calls, object count and memory are sampled at HUD
cadence and unsupported metrics show unavailable. The separate Fortress
Defense command scene, startup preparation and unsampled query APIs are
outside the recording. Recording has instrumentation overhead.

For an owner check, make a short capture, then a 30-second one with the same
seed and camera. Repeat with manual profiling initially on and off. Check
consecutive recordings, dynamic obstacle/router replacements and a battle
reset during recording. Confirm Shift+F4 still works.

**PERF-MOVEMENT-DEEP1 · Shift+F7** starts/stops a deep movement recording in the same arena. In Level Editor Test Clash, open **Debug** and use the always-visible **Record Perf** or **Record Deep** button at the top. The active button becomes **Stop & Copy**, the other is disabled, and the recording indicator shows the recording type and elapsed time. The existing shortcuts remain optional. Stop the active recording before starting the other mode. Deep uses the same reset, exit and clipboard lifecycle as the standard recording and includes all standard context.

Deep diagnostics count instrumented requests and sample about 1 in 64 queries and 1 in 32 eligible voluntary unit-visits using capture-local sampling. Query timing includes sampled traversal bookkeeping and overlaps the owning phase. Estimated phase totals and their residual are subject to sampling noise. The report includes logarithmic p50/p95 node ranges, exact maxima among samples, tested and hit leaf sources, and clipped/rejected/applied normal separation corrections. Grounding and pair/worker reduction remain in the existing subsystem timing. Live field/router refreshes are in the standard context.

The repeat observation table has 8,192 slots and an eight-tick window. It uses exact effective arguments and immutable field identity. It can miss repeats through sampling or slot replacement, and it does not drive gameplay reuse. Circle overlay checks and standalone rectangle tests for crushing are outside BVH query totals. A leaf test may represent multiple geometric primitives. Source totals do not estimate per-source CPU. The base field snapshot describes compiled geometry at stop time. Dynamic refreshes can change which geometry was sampled earlier.

Run comparable flat, rocky, mountainous, forested and river crossings with a fixed deployment, camera, speed, engagement and separation settings. Include a mixed roster. Compare equal simulated tick counts. Use standard captures for A/B FPS and deep captures to investigate movement cost. Deep collection overhead is included in measured durations and has not been isolated.

## Experimental movement in Test Clash

Open **Debug → Simulation & Combat → Experimental Movement**. The **Enable Movement Experiments** master gates **Open-Space Clearance (PROD1)** for voluntary movement and **Separation Clearance (PROD4)** for Normal separation. For the first Test Clash in a running game session, the master, PROD1 and PROD4 start ON, HORIZON1 selected, PROD2 and verification OFF, Normal separation with SEP-A.3 / four workers and Walker pass-over ON. Ordinary Test Clash launches and loaded preset maps both retain the previous Test Clash's requested movement, separation backend/workers, walker, navigation preparation/connectivity, smooth motion and damage-number choices when the arena is exited. These choices are session-only, not stored in map presets or written to disk; restarting the game restores the initial defaults. Other modes retain the shared `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` defaults. Changes take effect at the next simulation tick. Turning off the master retains both child preferences and releases prepared fields. **Reset to Original** clears the master, both children and verification. Autonomous Engagement and Physical Separation keep their own settings.

The pilot rasterizes complete compiled ground blocker rectangles into a 128 × 128 occupancy grid for each exact movement field. Cells are at least four world units wide, growing in powers of two with the field. Four summed-area reads test the full padded swept bounding box. Occupied cells, edges, oversized steps and unsupported fields use exact clipping. Empty fields use the existing path. Preparation is demand-driven after Fight and limited to one effective field per tick, 16 fields and 16,384 rectangles per field. Proof array payload is 66,564 bytes per field, at most about 1 MiB. Active proofs are invalidated when the compiled movement field changes, including changes from destructible geometry. Newly encountered profiles use exact clipping until they have a proof. Both consumers use the same field budget and retain valid proofs while either remains effective. PROD4 uses the shared serial correction clip for Original and SEP-A.3. Hard and strong-enemy-only separation use exact clipping.

**Verify sampled clearance steps** (`VerifyOpenSpaceClearance`, default off) compares every 128th certified step, starting with the first, up to 512 comparisons per consumer per battle. A mismatch names the caller, uses the exact position, discards the shared proofs and latches Original for both consumers until Reset to Original is applied or the battle is restarted. Verification reads the exact clip for those samples, which are excluded from BVH bypass counts.

The compact dock below **Debug** stays visible even when settings are collapsed. **Record Perf**, **Record Deep**, **Copy Load** and **Copy Nav** invoke the original performance, deep, loading and navigation report handlers; full descriptions remain in tooltips. The active recording button becomes **Stop & Copy**, and the dock shows elapsed time and brief clipboard confirmation. Drag the **↔ Drag** handle beside the Debug header to move the entire panel; click Debug to expand/collapse settings. The panel fits the viewport, and narrow windows can scroll settings horizontally rather than clipping controls. Position is retained for the panel's lifetime, not saved across scenes. **Diagnostics & Profiling** retains the selected-unit debug visual toggle. **Shift+F6** and **Shift+F7** both report per-consumer interval counts and sampled lookup estimates at a 1-in-64 stride. They list shared preparation elapsed and proof array payload once, with ready-field counts at both ends of the capture. Counts exclude zero-length, empty-field and disabled requests. A setting change during recording marks the run mixed. Initial proof preparation is visible in the report and can be excluded from steady-state comparisons by waiting for Active before recording.

Start with a separate verification run near walls, narrow gaps, slopes, bridge edges and after an obstacle change. Capture from early in the battle so both callers report nonzero comparisons. For timing, turn verification off and compare PROD1 only against PROD1 + PROD4 on the same saved deployment. Start around 2,000 soldiers, then repeat at 4,000–5,000 with Normal separation, SEP-A.3/four workers, Walker pass-over on, Autonomous Engagement off, 1× and fixed zoom. Match simulated ticks. Compare separation apply/clearance in Shift+F6 and check the Separation/Clip traversal row in Shift+F7. Also test Original separation and the master-off and PROD4-only configurations.

## Pursuit diagnostics

In the CPU overlay, **Scheduled acquisition causes** splits global searches by whether the soldier had a previous target. Loss rows use the distance to the retained dead target **at search time**, compared with that soldier's local search radius. Rows show searches per real second and CPU ms per simulation tick.

Budget and nearby-result counts cover the current HUD sample. An exhausted step used all 128 extra replacement queries. Deferred replacements count eligible attempts blocked by the cap, so a soldier can count again on a later step. Nearby results measure distance only. A local search can still reject those enemies due to cover, minimum range, or its candidate limit.

**Live combat** has two independent comparison toggles, both **on by default**. **Delay distant melee retargeting** skips scheduled and extra pursuit for about 0.4 simulation seconds after a melee soldier first observes the target loss. Local acquisition continues, and getting within local search range of the old waypoint makes pursuit eligible early. **Cap long-range searches (512/step)** shares 512 queries across all live pursuit reasons per acquisition step (normally 30 Hz), with a rotating starting unit ID. The 128-query extra replacement cap still applies. Skipped searches retry on existing slots. The CPU overlay reports deferred attempts for each toggle over its current sample.

## Configuration and ownership

`CONFIG/DefaultBenchmark.tres`, assigned to the arena's exported `Config`, controls benchmark workloads. Defaults and fields live in `CONFIG/BenchmarkConfig.cs`:

- 60 Hz core simulation, at most five steps per rendered frame. Excess elapsed ticks are discarded and counted. The CPU overlay shows the achieved and configured tick rates.
- Maximum 100,000 soldiers; prepare 4,000 array entries per frame before initializing visuals. Combat modes prepare initial targets in groups of 512 per rendered frame before the battle starts. GPU buffers and initial renderer upload are still a single finalization pass, which may briefly hitch at large counts.
- Spatial cell 6; targets refreshed every 6 ticks, staggered by ID; maximum 96 enemy candidates/query.
- Unit speed, health, damage, reach and interval come from the [roster](../GAMEPLAY/UNITS/DEFINITIONS/STARTING_ROSTER.md). The shared [hit feedback settings](../VISUALS/FEEDBACK/README.md) control the 0.12-second flash and 0.18-second scale pulse. Disable Pulse Enabled and respawn for a white-only comparison.
- Projectile cap 30,000, lifetime 4 sec, minimum hit radius 0.8. Full pools drop new shots and count drops. The live ranged fire-rate multiplier defaults to 1× and scales the authored attack rate.

Only necessary major folders exist. `SCENARIOS/` owns deterministic deployment; `UI/` owns controls and overlay. `BenchmarkArena.cs` handles lifecycle and orchestration. `GAMEPLAY/SIMULATION/` owns compact arrays, movement and spatial indexing. `GAMEPLAY/COMBAT/` owns benchmark damage/attacks and projectiles. `VISUALS/RENDERING/` owns instance slots and geometry. `VISUALS/CAMERA/` owns independent pan/zoom.

Flow: prepare unit arrays → allocate up to ten mesh/faction batches → fixed-step spatial/targeting/movement/combat/projectile passes → dirty render sync → throttled overlay. No soldier or projectile has its own Node, processing callback, scene, timer or physics body. Flat ground uses a shared height-query seam; elevation-aware combat is future work. Benchmark flat ground and the plateau terrain now use a lighter, neutral cool-grey palette for improved readability against the red/blue units and dark obstacle shadows.

Target acquisition rejects queries outside the opposing faction’s bounds before scanning cells. Under **CPU and separation**, **Targeting** shows the full acquisition pass. **Local enemy search**, **Long-range pursuit**, and **Pursuit tree build** show its query and lazy index build costs in milliseconds per rendered frame over the same HUD interval. The total also includes acquisition bookkeeping such as target validation and refresh scheduling. The breakdown excludes initial deployment target preparation. **Live combat → Prune pursuit cells** is on by default. Turn it off to compare the original leaf scan, keeping the retargeting cadence fixed. The checkbox takes effect on the next simulation tick.

Preset types are seeded. The **original three layouts remain unchanged for performance baselines**: Melee-only picks Circle, Square, Diamond and Pentagon in approximate proportions 60/25/10/5; Render-only and Movement use about 20% ranged; Ranged uses the selected ranged percentage.

**Five new tactical formation layouts** use the **entire six-unit roster**, including Hexagon Siege Infantry, in mixed Rendering Only, Movement and Ranged modes. Melee mode intentionally omits Triangle Archers, keeping it melee-only. Ranged % of each force is allocated in rear ranks (default 20% for Movement and Rendering Only). The five new layouts are deterministic, generated incrementally on spawn, and reserve clearance using the largest type footprint including the scaled Hexagon. They do not introduce live formation AI or per-soldier scene nodes.

| Layout | Formation and stress-test purpose |
| --- | --- |
| **Layered ranks — full roster** | Square infantry front, Circle infantry mid-ranks, scattered Pentagon/Hexagon anchors, Triangle Archers behind, Diamond Cavalry on the sides |
| **Cavalry pincer — flanking wings** | Separate forward Diamond wings flanking heavier mixed infantry centres and archers |
| **Wedge assault vs shield wall** | Blue forms a pointed wedge with heavy central support; Red forms a flat shield-heavy defence |
| **Encirclement — defenders vs ring** | Blue holds the centre square while Red deploys in spaced concentric rings around it |
| **Three-way clash — Blue / Red / Green** | Three full-roster armies spawn 120° apart and converge toward the centre |

The original three layouts retain their historical composition and spacing so before/after FPS comparisons remain valid. On new formations the initial camera framing is expanded; zoom and rotation remain live. Terrain and wall preset toggles work as before. Owner visual and performance testing is still required.

## Painted deployments

The **Paint tools** radio buttons switch between **Soldiers**, **Obstacles** and **Defenses**. The bottom placement bar shows two rows of unit cards or a row of defense cards. Faction color buttons set the paint faction and tint the icons. Cards list base HP and damage. The **Game Editor** button beside the Benchmark title returns to the editor hub.

Click **Edit painted deployment** to clear the live battle and open the placement tools. Pick a faction in Paint tools and select a unit card in the bottom placement bar. Scroll the cards horizontally on narrower windows. The left panel still controls brush type, size and density. Larger bodies need extra clearance. Left drag paints a 3×3 area and right drag erases. Blue, Red and Green can be placed anywhere across the battlefield within footprint clearance and the map boundary. Painted armies have no troop-count cap. The count selector applies to seeded presets. **Clear all** clears soldiers and walls from the draft while editing.

**Save deployment** and **Load deployment** use one local slot at `user://deployment.json`. Version 5 saves record the grid size alongside fine-grid soldier coordinates, walls, and defenses. Version 2 saves include wall rectangles and stable unit IDs. Version 1 and legacy layouts load with no walls. Older melee and ranged placements load as Circle and Triangle. **Start painted battle** requires at least two different teams and uses melee or ranged combat based on the placed units. Reopen the editor to revise or replay the same draft. The preset spawn button still runs the selected Blue vs Red benchmark layout. Existing saves keep Blue and Red IDs, and Green uses ID 2.

New deployment cells are 2 world units wide and independent of the combat grid. Legacy deployments keep their 2.1-unit cells. The combat index uses direct cell lookups within its central array, a dictionary outside it, and clears only occupied array entries each tick. Both paths retain the same soldier order within each cell.

## Soldier separation

Choose **Off**, **Normal** (default), or **Hard** under Live separation. **Strong enemy separation** can be toggled while running with Normal or Off. With Normal, allies keep regular separation and enemies use tighter contact in the same solver pass. With Off, only enemies separate. In either case, a charging cavalry unit can shove an enemy based on momentum and resistance, and stops if that enemy survives.


**SEP-PRODUCTION1** adds **Separation backend** and **Separation workers** to the right-hand **Live separation** section (F1 panels, F4 performance details). In Level Editor → Test Clash, open the battlefield **Debug → Simulation & Combat → Physical Separation** section instead. Both views share the same requested backend, workers and active status; no separate solver or setting is created. Original remains the default outside Test Clash and works as the master disable; Test Clash starts with SEP-A.3 / four workers unless session choices were retained. SEP-A.3 uses Automatic, 1, 2, 4 or 8 workers, including the simulation thread. The 8 option requires eight logical CPUs. The status shows the requested and actual backend, whether the latest pass ran serially or in parallel, pending changes, and worker errors. Hard and Off without Strong enemy disable worker selection.

Backend and worker changes apply on the next eligible simulation tick, including after resuming from pause. Use BenchmarkArena and its tactical editor playtests for A/B. Shipped settings keep campaigns and Fortress Defense on Original, and Fortress has no new selector. Existing deployment files need no migration. Shift+F6 records requested and actual backend, serial and parallel pass counts, effective workers, elapsed time per simulation tick and nested timings. Settings changes and failure-driven fallback mark a capture unsuitable for controlled A/B. Adaptive serial execution is part of a valid A.3 capture. See the [simulation guide](../GAMEPLAY/SIMULATION/README.md) for the implementation and owner checks.

**Separation** is CPU milliseconds per rendered frame in the current reporting window. Compare **Separation per tick** across runs with different numbers of ticks per frame. **Separation pairs / caps** sums overlap pairs that produced a correction and neighbour queries cut short in the latest simulation tick. Penetration measures only sampled overlaps before correction. Checks per soldier per pass show how much of the candidate budget is used.

Compare the instrumentation-only revision and the dense solver with VSync disabled, fixed seed/layout/zoom, and 20,000 soldiers. Test A, B Off/Normal, and C Off/Normal. Compare equivalent battle stages and living counts across three runs. Record FPS, worst simulation tick, separation per tick, render sync, skipped ticks and viewport GPU milliseconds when reported. Upload timings cover the army upload loop, and write counts count staged writes rather than unique instances. Tunables are in the benchmark resource under Separation.

**Allied archer yielding** is a live comparison toggle, enabled by default. It applies only alongside Normal. SEP2's skip, push, and exit counts report relaxed overlaps accepted, yield corrections applied, and soft-exit corrections capped in the latest tick. Tunables are under **Allied crowd yielding** on the benchmark resource.

## Measurements

Frame average and worst use up to the latest **120 rendered frames**, based on `_Process(delta)`. UI refreshes at approximately 0.3 sec. FPS is Godot's engine counter. These include engine/presentation scheduling, unlike scoped game CPU timers.

`Stopwatch` scopes measure simulation total, movement, grid rebuild, targeting, combat, projectile updates and renderer sync separately. Displayed CPU values are **accumulated milliseconds divided by rendered frames in that UI reporting window**, including zero-step frames. Simulation total includes its child scopes; do not add them together. Renderer sync measures C# update/submission cost, not completed GPU execution. Spawn preparation and initial GPU upload are outside those steady-state scopes. Simulation per tick and average/peak ticks per frame use the same reporting window. Samples reset on clear/spawn.

Draw calls and rendered objects are whole-viewport Godot counters, including the interface and ground; they are not soldier counts. Soldier instances count live, visible batch entries. Memory reports Godot static allocations and the managed heap separately; neither is total process or GPU memory. Godot static allocation tracking may be unavailable in some builds (shown as N/A). GPU frame time and GPU utilization are N/A; there is no fabricated utilization estimate.

Skipped ticks, capped local queries (latest completed combat tick) and dropped shots expose workload limiting. Fixed simulation time slows relative to wall time when ticks are skipped. Pause/finished combat still renders the viewport, but does not imply meaningful combat workload. Do not compare an army after mass deaths with a newly spawned army.

## Simplifications and fair comparison

- Candidate-bounded queries search cells center-out and may miss better targets in dense cells. The grid indexes factions separately so friendly crowds cannot exhaust enemy-query budgets. This is approximate targeting, not guaranteed global nearest selection.
- Combat soldiers pursue living targets directly. Local searches use the existing candidate cap. After a target dies, a soldier can continue toward its last position while waiting for a replacement. Up to 128 extra long-range searches per tick can replace lost targets on the local refresh schedule. Long-range nearest-enemy searches use a shared tree over occupied cells. **Live combat → Slower long-range retargeting** is on by default and doubles the staggered refresh interval for soldiers pursuing a living target outside local range (roughly 1.6 simulation seconds at default settings). Soldiers without a living target keep the original roughly 0.8-second schedule and the existing extra replacement budget. Turn the toggle off to compare the original cadence during the same battle. Movement-only mode keeps mirrored march lanes. Combat can bunch at the front and will need obstacle navigation for maps with impassable terrain.
- Basic arrows follow a shallow arc to the target's launch-time position. They use swept hits and disappear on their first enemy impact, arrival, or lifetime expiry. The arrow mesh faces along the flight path. Tune the arc in the [projectile definition](../GAMEPLAY/PROJECTILES/Types/BasicArrow/BasicArrow.tres).
- Smooth soldier motion interpolates positions and turns between fixed steps. Disable it for tick-only benchmark uploads. MultiMesh batches have broad aggregate bounds, without spatial chunk culling or per-instance LOD. The dirty pass scans IDs and stages changed slots in reusable buffers. Batches with more than 64 staged writes upload their buffer once, while smaller changes use individual setters. Deaths pack active slots using swap removal. Render-only skips the pass entirely.
- Array allocation, deployment finalization, clear and GPU allocation can hitch. Spawning is bounded but not a background loading pipeline. UI allocations are throttled; dictionary storage is reused after capacity grows. No multithreading.
- State determinism assumes identical settings and simulation tick counts, not identical wall-clock results across different FPS or live rate edits. Melee applies damage in stable ID order; it is a workload, not a fairness/balance model.

For a fair owner test, keep hardware, renderer, window size, camera zoom, seed, config and composition identical. Reset before each run; exclude preparation, use the same number of simulation ticks/army stage, and record alive counts and limiting counters alongside FPS. Compare A→B→C→D and layouts at increasing counts. Test pause, clear, repeated respawn, mass casualties and projectile caps. Confirm distinct geometry/factions, white flashes and visible projectiles at an appropriate zoom. No owner-hardware FPS or visual acceptance has been performed here.

## Validation

Implementation validation is limited to source/diff review. No .NET executable is available in the implementation environment, so no C# build ran. The available Godot binary is 4.6.3, below this project's 4.7 target; no editor or headless simulation was run. Owner build, visuals and measurements remain required.

## OBST1 — Obstacle benchmark

In **Edit painted deployment**, choose **Paint tool → Obstacles**. Drag left to draw a rectangle and drag right to erase a rectangular area. Release to commit the preview. Switch back to **Soldiers** to paint the teams and click **Start painted battle**. Painted walls persist through Save and Load. See [DEPLOYMENT](../GAMEPLAY/DEPLOYMENT/README.md) for clearance and edit limits.

For a reproducible obstacle comparison, leave the layout, seed, and soldier count fixed and toggle **Test wall in preset** before spawning. The preset wall crosses the middle lanes. Movement and combat modes use it for routing and collision. Rendering Only shows the mesh with no route or LOS work. The overlay shows wall count, LOS checks and blocks, clipped movements, steering time per tick, route build time per rendered frame, cache activity, queue depth and max route wait in frames for the current sample.

## Live melee comparisons

- **Melee sidestep** checks for room on either side when a pursuing soldier repeatedly loses forward progress. A soldier waits briefly if both sides are crowded. Requires separation.
- **Hold melee contact** gives engaged soldiers a small release margin so they can hold through tiny changes in distance. Separation can still move them.
- **Footprint-weighted separation** switches ordinary overlap correction between footprint weighting and equal shares. The Allied archer yielding toggle remains separate.

All three are on by default. Toggle them during the same battle, or restart the painted deployment for a comparison from identical starting positions. Turning all three off restores the previous melee steering with equal-weight ordinary separation. To reproduce the previous weighted baseline, leave the weight toggle on.

## TERR1-A terrain preset

Select **Test plateau** under **Preset terrain**, then reset. Opposing Lines puts Red near the raised top and Blue on the plain. Movement mode makes both sides traverse the shoulder. Compare with **Flat ground** using the same count and seed. The overlay reports terrain compilation, mesh setup, and grounding cost. Painted deployments use flat ground. See [Terrain](../WORLD/TERRAIN/README.md).

The left panel scrolls independently of the battlefield. Click a section header to fold it. **Live combat → Ranged target variety** is on by default. Approximately 80% of ranged soldiers prefer the closest target, 15% prefer the second, and 5% prefer the third, based on the battle seed and soldier ID. Alternate picks come from the existing bounded local query and must be visible for direct-fire weapons, within range, and within 10% plus 0.5 units of the nearest valid candidate. Toggle off to restore the original closest-target selection on subsequent refreshes.

The right overlay keeps the battle summary visible and folds CPU, obstacle, and rendering details into independently scrollable sections. Enable **Obstacles and terrain → Sample obstacle queries** during a wall scenario to see calls per HUD interval and approximate microseconds per call. Timing samples one in 64 calls per category. Clip and LOS calls are counted separately from standalone sweeps and corridors. Route building still reports milliseconds per rendered frame.

**Reuse corridor checks** (on by default) reuses direct-approach results while the endpoints match or stay within a verified half-unit margin. Inset wall crossings prove a blocked approach and enlarged clear corridors prove an open approach. Wall clipping, route work budgets and corner selection still use the existing checks. Compare with the toggle off in the same wall layout and watch **Corridor results reused**, corridor calls, and simulation time per tick.

## DEF1 — Static laser defense

Open **Edit painted deployment → Paint tools → Defenses** to place Railgun Tower. Defenses support Blue, Red and Green. A painted battle can start with a tower faction opposing a soldier faction. Save and load preserve defense type, faction and footprint position. See [BUILDINGS](../WORLD/BUILDINGS/README.md) for configuration and limits.

## SIM60 — Core and acquisition clocks

Movement, separation, terrain grounding, charge contacts, cooldowns, and projectile sweeps use the 60 Hz fixed step. The combat spatial grid is rebuilt every core tick for current positions. Expensive acquisition uses a separate 30 Hz schedule. With default settings, local soldier searches and tower reacquisition stagger over 0.2 seconds. Scheduled pursuit keeps its 0.8-second cadence, and slower live pursuit remains at 1.6 seconds. The extra replacement cap is 128 per acquisition step. Pursuit trees are built on demand on those steps.

Navigation retains its existing rendered-frame route budget and retry clock. **Display and controls → Smooth soldier motion** remains enabled by default. Projectile meshes use the latest simulated position when a frame advances the simulation.

### Pursuit diagnostics and panel shortcuts

Under **CPU and separation**, the pursuit breakdown shows live refresh, scheduled acquisition without a living target, and extra replacement. Each row reports searches per wall-clock second, CPU milliseconds per simulation tick, and average microseconds per search. Live refresh also reports the percentage that changed targets. Tree construction remains in its own timing, and initial deployment preparation is excluded.

**F1** hides or restores the left controls and right performance details while keeping the compact battle summary visible. **F4** controls the right-hand details independently.

**Reuse route waypoints** (on by default) keeps the current waypoint while the soldier stays inside its verified corridor. Waypoint arrival, leaving that corridor or losing the route restores normal waypoint selection. Wall clipping still runs on each movement step. Compare **Route waypoints reused**, corridor calls and movement time in the same obstacle layout.

### Named painted battles

In **Edit painted deployment → Paint tools**, enter a **Preset name** and click **Save as preset**. The preset stores the painted soldier positions, types and teams, walls, defenses, team orders, guard radius, and seed in `user://benchmark_presets`. Names are unique. Choose it under **AutoBattler → Saved battle** and click **Spawn / Reset selected** to replay the deployment, including after restarting Godot. Choose **Generated battle** to use the standard benchmark controls. Saved battles use the current unit definitions and live tuning settings. The existing single deployment slot still loads into the painter.


## Fortress Defense Command Sandbox

Open `BENCHMARK/RTS/CommandSandbox.tscn` in Godot and press **F6**. Left-click to select one Blue soldier, or drag a box to select the Blue soldiers it touches. Right-click the ground to move into a centered 5×4 formation. Hold and drag right-click to set the front line. Wider drags fit more columns, up to a single rank of 20. The faint circles show the destination slots, and the dimension arrows show the line length in world units. Release to issue the previewed order. Press Escape to clear selection.

The sandbox uses the shared unit catalog, renderer and camera. Command input and preview live in `BENCHMARK/RTS/`, and the movement pass lives in `GAMEPLAY/SIMULATION/COMMANDS/CommandMovement.cs`. Movement goes directly to assigned slots on flat ground. Obstacle routing, collision avoidance and combat orders are outside this first pass. The Auto-Battle Benchmark remains runnable from `BENCHMARK/BenchmarkArena.tscn`.

Both benchmark scenes use `BENCHMARK/UI/BenchmarkSummary.cs` for the top-right FPS, frame times and unit counts. In the Command Sandbox the top-center bar tracks faction totals, and the bottom-left selection readout shows the squad composition and pooled health.

### FAB1 production loop

Open `BENCHMARK/RTS/CommandSandbox.tscn` with F6. The sandbox starts with 10,000 Carbon, the original 20 Circles, and a selectable Citadel. Tap either Ctrl key to open or close Build. Choose Fabricator and left-click a cyan preview to place it for 500 Carbon. Right-click or Escape during placement returns to Build without spending. A successful placement also returns to Build.

After five seconds of construction, select the Fabricator, choose a unit type, and watch the paid batch release through the front gate. Right-click terrain with a completed Fabricator selected to set its rally point. Clear it from the bottom panel to use the nearby holding area.

The command sandbox supports 2,048 starting and produced soldier IDs plus separate slots for up to 2,048 authored wave enemies, and up to 32 Fabricators. A blocked exit, full holding area or soldier cap retains the paid batch. Units route around buildings, and the normal command movement still allows soldiers to cross paths outside release clearance. FAB1 runs on the sandbox's flat map. The playable Fortress Defense level remains separate.

### Fortress Defense waves

In the Command Sandbox, build up and press **Start Wave 1**. Three editable waves release from the selected map edge, South by default. See the [wave editor instructions](../GAMEPLAY/WAVES/README.md). The HUD shows Citadel health and enemies still alive or waiting to spawn. Once the wave is resolved, the next wave begins after a 12-second countdown. Clear the final wave to win, or lose if the Citadel is destroyed.

Wave units march toward the Citadel and engage defenders in their detection range until the Citadel footprint enters that range. Melee units strike the Citadel once on contact and die. Ranged units fire from their normal range. Idle melee defenders detect enemies at twice the wave melee detection range and move to intercept. Defenders with active move orders can attack within reach while following those orders.

### Command Sandbox orders and profiling

Right-click or right-drag issues a normal move order. Select soldiers, press **K**, then left-click the ground to attack-move toward a centered formation, **or hold K and left-drag to preview and issue a straight-line attack-move formation**. The drag uses the same column count, spacing, ghost destination footprints and straight width measurement as ordinary right-drag; the attack flag is applied when the left mouse button is released. Tapping K to arm the command remains supported, so K then left-drag also works. Ordinary left-drag still box-selects when attack-move is not armed. Attack-moving soldiers interrupt their route to fight detected enemies and resume toward their original slots after losing their target. Escape cancels the armed command. Units with ordinary move orders can still attack within reach.

The right-side performance panel stays visible. **Normal separation** uses the shared one-pass solver and defaults on. Toggle it off for an A/B comparison. Movement, separation, combat grid rebuilds and army render sync report average CPU milliseconds per physics tick over the latest HUD interval. Compare an idle selection, a stationary right-drag preview, and the same formation while moving. The FPS summary measures the whole frame.


### Freeform move formations (Right Shift + right-drag)

In the Command Sandbox, select Blue soldiers, then **hold Right Shift and right-drag** to draw a freeform line. The preview traces the cursor stroke and shows exactly where the selected soldier footprints will be ordered. On mouse release, soldiers receive move goals spaced along the stroke's arc length; extra ranks are offset behind the local path tangent. The measurement remains a **straight start-to-end distance** in world units, not the drawn stroke length. Regular right-click and straight right-drag, building rally, and K + left-click attack-move are unchanged.

The stroke stores at most 512 sampled world points (thinning old samples if needed); destinations are cached on stroke edits and reuse ordinary map/obstacle order validity checks. No soldier nodes, expensive per-tick formation logic, or changes to combat. Very tight loops or self-intersections can crowd destination positions; collision resolving for complex drawn curves is outside this feature.

### Estimated Army Strength

**Edit painted deployment** shows a top bar comparing the sum of painted soldiers' **Battle Rating** values for each painted faction. Edit a unit's Battle Rating under **Identity** in Entity Editor and reload the benchmark to use the saved values. Circle Infantry is the 100-point reference and the Worker starts at zero. Ratings are rough planning weights independent of production cost and combat. Defenses and terrain are outside this estimate. The bar hides when a battle starts.

### Faction catalogue

[DefaultFactionCatalog.tres](../GAMEPLAY/SIMULATION/FACTIONS/DefaultFactionCatalog.tres) supplies the paint menu, battle orders, unit colours and both top bars. The deployment bar uses ratings and the live bar uses surviving soldier counts. Blue, Red, Green and Yellow are available for painted battles.

To add a faction, append a definition with the next unused ID, a name, a colour and a display order, then restart the game. Keep existing IDs stable for saved deployments. The simulation currently supports up to 32 catalogue entries. Fixed scenarios still use their authored factions.

### DREAD1 first playtest

Open **Edit painted deployment**, choose **Dreadnaught** under **Soldier type**, and place a hull apart from allies with a single click using the smallest brush. Paint the opposing force and select **Start painted battle** with Auto Attack selected. Place enemies on several sides to see the four guns pick different targets while the hull turns and advances. Prow contact starts at 60 damage per enemy with a 0.5-second repeat delay. Side and rear collisions only push units.

The full turret and prow behavior runs in this benchmark. The first pass uses local hull-to-soldier contact and keeps the shared separation cell size tied to ordinary footprints. Painter spacing, obstacle routing, hull-to-hull collisions and incoming projectile hit volumes are still approximate. Fortress production and campaign integration are outside this first pass.

**Hard** in **Live separation** validates each accepted position against soldier footprints and obstacles. Its live **Hard overlap** slider defaults to **0%** (no footprint overlap). At **10%**, units may approach to 90% of their combined footprint radii. Walls and map boundaries still use full footprints. Lowering the allowance can reposition units to make room. If packing fails, movement stops until you relax the allowance or switch modes.

Blocked units try short sidesteps, and melee pressure can nudge up to four allied ranged units sideways. The same overlap allowance applies to those moves. Hard skips cavalry trample and render interpolation while active. Meshes, hit pulses and death effects can extend beyond gameplay footprints.


### Terrain speed

On maps with elevation, units adjust movement speed to the grade in their travel direction. Changes ramp from a 2% grade to full strength at a 35% grade. Downhill movement gains up to 10%. Uphill penalties follow Size Tier, capped at 3% for Tier 1, 8% for Tier 2, 15% for Tier 3 and 22% from Tier 5 onward. Intermediate tiers interpolate. Benchmark, AutoBattler playtests and Fortress Defense share the rule. Route selection keeps its existing costs.


### Weather

Open **Weather** in the left panel of Benchmark or the Level Editor's AutoBattler playtest. Enable it to adjust **Mist density**, **Drift speed**, and **Haze** while the battle runs. Broken cloud patches drift across the map, with softer haze toward the far side. Painted rivers have a denser drifting mist that feathers onto their banks. **Mist density** controls both ground and river mist. Weather is off by default and applies only to the current test session. It uses one camera pass and affects presentation only.

### Shield diagnostics

Open **Shields** in the left panel to toggle gameplay shields, shells and generator radii or to adjust the coverage interval. See the [shield system](../GAMEPLAY/SHIELDS/README.md) for tuning and the CPU panel metrics.

The playtest **Camera** panel has yaw and tilt controls for the default orthographic view. Turn on **Perspective free roam** to fly with arrows or WASD, hold right-click to look, use E/Q to rise or descend, and hold Shift to fly faster. Turning free roam off returns to the saved orthographic framing. Use the orthographic mode for right-click terrain or deployment erasing in the playtest painter.

The default generated battle uses **Mixed roster** in Ranged mode. Each side starts with every ground unit type, including one Dreadnaught, and fills the remaining slots with tier-weighted picks. Aircraft fly in small flights above the ground battle.

## Elevation combat comparison

Under **Live combat**, toggle **Elevation combat modifiers** to compare otherwise identical battles. It defaults to on. In-flight direct shots keep the damage stored when fired. The **Elevation combat** group on `BenchmarkConfig` exposes the default toggle, uphill penalty, downhill bonus and height thresholds. Uphill and downhill movement use their existing settings.

### Forest rendering comparisons

Use **Rendering → Forest Rendering** in Benchmark or **DEBUG → Rendering & Effects → Forest Rendering** in editor Test Clash. Choose Automatic, the map-wide baseline, or fixed 128-, 64- or 32-unit chunks. Keep the same forest and camera position for comparisons. The performance details show generated and live trees, forest cell counts, the requested strategy, effective chunk size, populated groups, allocated tree batches and rebuild time. **Shift+F4** copies the latest performance details to the clipboard. Allocated batches are reported independently of engine draw calls.

## BATTLE-LOAD0 — Fight loading progress

Painted battles (including Campaign, Skirmish and Level Editor Test Clash) use a shared modal navy/cyan progress overlay. It appears after deployment validation, before the frame-driven preparation begins. Ground unit and initial target counts are real; overall percent is approximate weighted stage progress, not a time estimate. Legacy navigation graphs are prepared one per frame; NAV-TERRAIN1B's bounded opt-in keeps its on-demand graphs. The existing normal benchmark Spawn path remains unchanged. Fight input is locked until successful startup or cleanup; invalid spawn returns to deployment with its existing error. No new combat steps occur while loading. Individual synchronous field/graph/renderer operations can still stall the bar. LOAD1 adds diagnostics; LOAD2 remains planned. Source implemented, awaiting owner validation.


### BATTLE-LOAD1 — Retained Fight startup report

After Fight, press **Shift+F4** to copy the combined navigation and startup
report. In Test Clash, **Debug → Copy Loading Report** at the top of the menu
copies just `PERF-BATTLE-LOAD1`. The snapshot belongs to the
painted battle attempt and stays fixed while live simulation runs. Deployment
validation that rejects Fight produces no startup snapshot. Spawn failures
after acceptance can be copied after returning to deployment. Plain Benchmark
Spawn and Fortress Defense use separate startup paths.

**Enable Battle Loading Profiling** defaults on in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`.
Reopen the arena after editing the resource. Profiling records accepted
Fight-to-ready wall time, preparation slices, frame gaps, available stage
timings and managed allocations on the calling thread. Graph diagnostics
report existing filtered field sharing, eager and deferred graph states, and
the costs of eager graphs for unused types. Graph constructor time is nested
within the graph slice and matrix bytes measure the float payload. Preview
terrain/scenery costs, individual graph subphase timings and native/GPU
allocations are outside the report.

For owner validation, compare a saved 256 terrain-heavy mixed battle with the
same-map retry, then repeat on a 768/1024 map and with infantry only. Keep
settings and seed fixed across repeats. Compare total elapsed, largest slice,
router/field stages and unused eager graphs. Interpret retry measurements in
the context of engine and asset cache state.

### BATTLE-LOAD2 — Optional clearance preparation

In Level Editor Test Clash deployment, open **Debug → Simulation & Combat →
Navigation Preparation**. **Enable Experimental Navigation Preparation** applies
on the next Fight. Both `EnableExperimentalNavigationPreparation` and
`PrepareAllParticipatingNavigationProfiles` default off in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`.

The restricted policy selects participating ground profiles (including known
reserves) with tier 3.5 or higher and a slope limit of 35° or less. **Prepare All
Participating Profiles** includes the remaining ground profiles. Certificates
are keyed by the already-built effective obstacle field, so profiles can share
one proof and each short move still checks its own footprint. The pilot needs
the Movement Experiments master and PROD1 or PROD4 (with Normal separation).
It builds at most one certificate per loading frame, with four attempts,
a configurable 100 ms default certificate-work budget and a 150 ms elapsed budget checked between attempts. Demand selection and frame gaps are reported separately.
The existing cap on each certificate bounds the final attempt. Maximum
prebuilt array payload is 266,256 bytes. Replaced fields invalidate proofs;
unprepared fields use existing demand-driven certificates and exact fallback.

Use the pinned **Copy Load** button for per-profile demand, field
sharing, prewarm time, payload and fallback reasons. Standard and deep
captures show the number of prebuilt fields still valid alongside existing
live build counters. Compare preparation off and on with matched 256 and
768/1024 terrain-heavy battles, separately for mixed and infantry-only armies.
Test PROD1 alone, PROD4 alone in Normal mode, both disabled, retry and a dynamic
field replacement. The pilot prepares short-step clearance for movement and
separation. Heavy-unit corridor and refinement improvements remain future work.

### NAV-REGIONS1 — Optimistic terrain connectivity

At Test Clash deployment, open **Debug → Simulation & Combat → Navigation
Preparation** and turn on **Enable Terrain Connectivity**, then press Fight.
The option defaults off and works independently of certificate prewarm,
PROD1/PROD4, separation and engagement. It uses the existing restricted or
all-participating profile policy. Loaded map and reinforcement rosters supply
the demand. The setting and the default **1,500 ms elapsed / 24 MiB array**
preparation limits live in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`.
Work yields at approximately 4 ms per slice. Incomplete maps are unavailable,
while already finished profiles can still be used.

The builder uses effective movement rectangles, scans row ranges contained
by an inward-margined rounded footprint expansion, and labels all remaining
closed cells with 8-neighbor flood fill. Every excluded cell lies wholly
inside one blocker for that footprint. Leaving a narrow or ambiguous cell
open can reduce rejection coverage and preserves legal continuous paths.
Labels share only the same effective field and exact footprint. Static dense
forest uses its effective tier/permission-filtered geometry. Crushable
dense forest, wrecks and destructible structures are omitted from negative
proofs. Marsh remains a speed modifier. The exact obstacle field and original
pathfinder remain authoritative. Any router replacement drops battle-local
connectivity data with no live rebuild or retry reuse.

Supported ordinary ground ranged pursuit can decline a new queue request
when the entire possible attack area is disconnected. On scheduled legacy
pursuit acquisition and replacement the same check can skip an impossible
target and search for an alternative within the existing tree. The envelope
allows for stopping distance, maximum weapon range, target footprint, rally,
mount offsets and the roof weapon where applicable. LOS stays in its existing
combat path. Initial target preparation, local attack selection, guards,
explicit orders, melee, indirect or special weapons and firing-point partial
approaches use their existing paths. Exact clearance-contact checks protect
escape starts before issuing a negative result. Uncertainty and spent query
budgets preserve the original behavior.

Use **Copy Load** to compare completed profiles, components, elapsed and memory
cost. **Record Perf** and **Record Deep** show route/attack checks and rejections,
unknown reasons and invalidation alongside the existing refinement metrics.
Start with matched OFF/ON runs on the mountainous 512 map with about 2,000
soldiers, tanks, plateau enemies and reachable alternatives. Check that tanks
keep valid shots from below, then try a narrow bridge, static and
crushable forest, a 768/1024 map and a dynamic obstacle replacement.

### NAV-REGIONS1A — Accelerated connectivity area queries

The same **Enable Terrain Connectivity** control prepares an 8×8 block index
from completed component labels. A block stores an empty or single-ID header,
or an offset and count into a packed array of distinct IDs. Queries skip
blocks missing the starting component. Fully covered blocks can answer
directly, while intersecting blocks scan the relevant cells.

The supported ordinary ranged attack and stopping envelope uses a closed
disk with outward tolerance. Its radius retains the existing reach, rally,
mount, roof weapon, splash, target footprint and stop allowance. Whole-cell
intersection includes tangencies. Area memo entries use the exact center,
radius, map and starting component. A negative result still requires an
exact start-contact check. If preparation runs out of time or memory after
the labels are ready, the completed map keeps the bounded fine-cell scan.

**Copy Load** includes block build time, retained bytes and peak array payload.
**Record Perf** and **Record Deep** distinguish oversized envelopes, lookup
budget and contact budget fallbacks, along with blocks skipped, cells read,
memo hits and sampled eligibility time. Refinement starts carry their actual
admission category so a budget unknown can be distinguished from an admitted
request that never starts refinement. The existing per-render-frame budgets,
capture dock and configuration defaults remain in use.

For acceptance, repeat the 947-unit disconnected slope battle at the same
camera, deployment and capture duration. Compare the three budget reasons,
refinement starts by admission, routing CPU and sampled query time. Then check
tanks that can fire from below a slope, narrow bridge crossings, dense
forest and a router refresh after obstacle removal.

### MOVE-CRUISE1 — Cruise Movement

In Test Clash, open **Debug → Simulation & Combat → Experimental Movement**.
Enable the Movement Experiments master and select **Movement: CRUISE1**.
Original remains selectable; Test Clash starts with HORIZON1 or the last session choice. Changes apply at the next fixed tick. It runs
independently of PROD1, PROD2 and PROD4, with the ordinary corridor reuse
switch enabled. The pilot uses the legacy expanded-radius approach memo for
distant autonomous Basic Infantry pursuing live ground targets. Live range
and melee checks, terrain speed, collision clipping and separation still run.

Use the same saved 512 marching infantry deployment for both runs. Enable
PROD1 and PROD4, disable PROD2, use SEP-A.3 with 4 workers, and keep SIM60,
seed, camera, game speed and capture window fixed. Compare Shift+F6 movement
and simulation CPU with Cruise off and on. Use separate matched Shift+F7
captures to compare full Steer calls and movement cost per active visit.
Both reports show full Steer calls avoided and coverage among eligible
steering visits. Check contact, target death, crowd displacement, slopes
and Reset to Original. Advance to the 5,000-active-soldier comparison if
the 512 runs show a repeatable gain.

### MOVE-CRUISE2 — Scheduled movement decisions

In Test Clash, enable the Movement Experiments master and select
**Movement: CRUISE2** under **Debug → Simulation & Combat → Experimental Movement**.
Distant autonomous Circles and Squares can bypass the full per-tick movement
decision while following a certified direct approach or ordinary verified
waypoint. Invalid clearance, arriving at a waypoint, combat proximity, command
changes and blocked progress return the soldier to normal decisions. Movement
execution, local avoidance, separation and combat use the existing SIM60 code.

Select CRUISE2 before Fight to prepare surface flags from authored roads, marsh
and heavy rubble, and exact directional gradients from the terrain triangles.
Mid-battle switching applies decision scheduling on the next fixed tick.
Without prepared data, execution uses the original surface and slope queries.
Terrain gradient arrays are limited to 16 MiB and surface preparation is limited
to 262,144 input entries. Forest and disruption effects are evaluated live.

Compare Original, CRUISE1 and CRUISE2 on the saved 512 marching deployment
with PROD1 and PROD4 on, PROD2 off, SEP-A.3 with four workers and legacy
engagement. Keep the deployment, camera, seed, speed and capture window fixed.
Use Shift+F6 for movement and simulation CPU and Shift+F7 for decision phases,
steering and obstacle-query attribution. Then check 5,000 active soldiers on
open, rolling, wooded and detour maps. Include new orders, contact, route
advancement, target death, obstacle changes and reset.

### MOVE-HORIZON1 — Safe-window movement

In Test Clash, enable Movement Experiments and select **Movement: HORIZON1**
before Fight. HORIZON1 is the initial Test Clash default; Original remains selectable. HORIZON1 uses the CRUISE2
movement path and prepared surface and gradient data. Distant ordinary
Circle and Square direct pursuit can issue a wider corridor proof. Existing
verified waypoint scheduling remains available.

The router tries one padded query per eligible renewal attempt. It uses
the existing occupancy prefix for supported short envelopes when available,
and otherwise performs one padded exact corridor query. Failure returns to
ordinary steering and applies an eight-tick backoff before trying another
padding. Successful proofs retain the original segment and a 1, 1.75 or
3 unit residual. Both live pursuit endpoints must remain in its convex
capsule. Windows cap at 30 fixed ticks and remain conditional on those
live guards. The movement pass skips voluntary clipping only when the
actual desired step stays in the same proved region. Separation continues
to check its own corrections.

The existing melee sidestep still runs. Strong direct proof can survive
local recovery, including up to three consecutive nonadvancing visits.
Persistent lack of progress returns to a full decision, which can reuse
evidence that remains valid. HORIZON1 also skips neutral surface speed
queries and redundant grounding marks for already-grounded movement on an
exactly flat field. Live heading, braking, terrain transitions and
optional movement side effects use the existing execution path.

Compare CRUISE2 and HORIZON1 in matched Shift+F6 and separate Shift+F7
runs. Keep PROD1 and PROD4 on, PROD2 off, SEP-A.3 at four workers, SIM60,
and legacy engagement. Start with the saved 3,175 marching and 1,908 mixed
deployments. Capture the longer certificate lifetimes, actual geometry work
and total movement CPU. For a separate safety run, enable **Verify sampled
clearance steps** and confirm that the HORIZON1 exact comparisons count is
nonzero and mismatches are zero. A mismatch uses the exact step and disables
the HORIZON1 shortcut for that battle. Relaunch after editing or replacing
the battlefield.

### MOVE-MARCH1 — Distant infantry march

In Level Editor → Test Clash, open **Debug → Simulation & Combat →
Experimental Movement**, enable the master, and select **Movement: MARCH1**.
The backend changes on the next simulation tick. HORIZON1 is the initial Test Clash default, with MARCH1 and Original selectable.
A direct decision at steady speed can issue a fixed heading, refreshed on
the normal movement path after a staggered 9–12 ticks at SIM60. Circle
Infantry can march on mixed maps, including slopes. MARCH1 reads surface
speed at the soldier's actual start position and keeps the authoritative
directional slope calculation where the battlefield has elevation. Select
MARCH1 before Fight to prewarm the existing surface and gradient inputs.
The capture reports the leg array payload.

MARCH1 keeps live target, concealment and contact checks, melee progress
and sidestep, facing and allied-yield intent. Local surface speed changes,
expired legs and other failed guards hand back to the existing HORIZON1
path where applicable. A clipped move, barricade slowdown or recovery
action ends the leg for the next tick. Every actual march sweep uses the
profile's normal clipping API with PROD1 where available and exact
clipping on a miss. Both paths apply the same terrain effects and mark
elevated movement for grounding after separation. Fixed headings can
change distant trajectories and crowd flow.

Compare HORIZON1 and MARCH1 with matched deployments and camera settings.
Keep PROD1/4 on, PROD2 off, SEP-A.3 at four workers, SIM60 and legacy
engagement. Use Shift+F6 for whole-tick and movement timing and separate
Shift+F7 captures for detailed cost attribution. Review Circle visit
coverage, issues, expiry, local speed interrupts, clipping and recovery alongside the
route queue and frame lows. In a separate run, enable **Verify sampled
clearance steps** on a mixed map with open marching space and a nonempty movement obstacle
field and verify nonzero comparisons and zero mismatches in the March / Brain
clearance row. A mismatch applies the exact result and rejects shared
clearance shortcuts. Empty fields use their normal clip path and produce no
PROD1 comparisons. Follow the open march with a funnel, a melee transition,
dynamic invalidation, rolling-terrain marches and local surface transitions, and a representative
5,000-active battle.

### MOVE-BRAIN1 — Low-frequency autonomous infantry decisions

In Test Clash, select **Movement: BRAIN1** under **Debug → Simulation &
Combat → Experimental Movement** with the master enabled. Select it before
Fight to prewarm the existing terrain inputs. The experiment applies to
SIM60 autonomous Circle Infantry in Clash. Commanded soldiers, specialists
and soldiers near combat use the existing responsive paths. Original,
HORIZON1 and MARCH1 remain selectable.

Direct march instructions retain the heading and last sampled objective.
The next decision is staggered by soldier ID on a 30-tick interval. The
existing acquisition pass evaluates a retained soldier at its last
opportunity before expiry or on the expiry tick. On that beat it validates
the target and searches locally. Long-range pursuit keeps its existing
budget, with lost targets eligible on the decision beat and living distant
targets refreshed on alternating beats (every fourth with slower pursuit).
A dead or hidden target can therefore remain a movement objective for up
to half a second. Unsupported routes and cases without a retained
instruction keep the existing acquisition cadence.

Verified standard detours advance corners in the existing follower without
validating the moving target every tick. Unverified corners, route ends,
nearby enemy cells, contact distance, hazards, legal movement interruptions
and applied commands return control to the existing movement path. Each
step keeps exact slope, terrain modifiers, swept collision and separation.
An ordinary far attack can exit early after cooldown advancement using
post-separation distance. Actual attacks still use live target eligibility,
concealment, range and weapon timing.

Compare all three backends on the same sustained 5,000-Circle march and
mountainous mixed deployment. Keep the map, seed, roster, camera, SIM60,
SEP-A.3 workers, PROD1/4 and engagement settings matched. Use Shift+F6 for
movement, targeting, combat and whole-tick time, route queue and achieved
Hz. Use Shift+F7 separately for corridor attribution. BRAIN1 reports
scheduled acquisitions per Circle visit-second, acquisition detection and
searches, retained movement and detour visits, transitions and combat range
rejections. The rate includes all observed Circle visits in its denominator.
Run **Verify sampled clearance steps** separately on a nonempty obstacle
field and look for nonzero comparisons with zero mismatches in the March /
Brain row. Check target death and concealment, new orders, combat entry,
corner advancement, collision and separation.

### MOVE-BRAIN2 — Shared autonomous decisions

Select **Movement: BRAIN2** in Test Clash → Debug → Simulation & Combat →
Experimental Movement. Keep SIM60 and use the existing Movement Experiments
master. The default and all comparison backends remain available. Select
before Fight to prepare the existing terrain inputs.

The existing acquisition pass processes one stable ID cohort per SIM60
tick. The intervening cohorts use that same pass and the preceding
acquisition budget. Its normal 30 Hz callers remain on their original
cadence for commanded units and units managed by other decision owners.
Slower ordinary local and pursuit searches round up to a whole number of
decision beats. Ground units can retain their last distant detectability
result while executing their existing movement, including units that never
use Circle march. Close range, actual fire, collision, terrain and
separation still use live state.

Aircraft use the same phase for ordinary target selection. Flight, target
lead, live weapon checks and bomb-run interruption keep their execution
cadence. Dreadnaught and Monolith gun target searches use the shared phase
for autonomous hulls. Interceptor launch opportunity and missile
guidance retain their weapon timing. Explicit orders, guard assignments
and weapon-aware ranged units owned by Autonomous Engagement use their
existing paths. The engagement subsystem retains its own controls and
behavior.

Use matched BRAIN1/BRAIN2 mixed deployments with Autonomous Engagement
OFF, SIM60, PROD1/4 ON, PROD2 OFF and SEP-A.3 at four workers. Shift+F6
and Shift+F7 show per-type coverage, decisions per enrolled unit-second,
target validation and search counts, retained distant detection,
wakeup reasons and estimated ground gate CPU, separately from Circle
march execution. Test standing units, an open march, difficult terrain,
vehicle turrets, mixed ranged contact, aircraft and command transitions.
Compare elapsed movement, targeting, combat and total tick time. Use a
separate exact-reference verification capture for any collision proof
bypasses.

### MOVE-PROD2A/B — Direct pursuit corridor certificates

In Test Clash deployment, open **Debug → Simulation & Combat → Experimental
Movement**. Enable **Enable Movement Experiments** and **Direct Pursuit
Corridor Certificates (PROD2)** before Fight. PROD2 defaults off in
`GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` as
`EnableDirectPursuitCorridorCertificates`. Switching the child or master
off discards the prepared fields. Re-enabling applies on the next Fight.
The existing verification switch samples PROD2 positives as well.

Preparation groups participating units and reserves by actual effective
obstacle field, including infantry and archers regardless of the restricted
connectivity policy. Every touched one-unit cell is marked from the complete
effective snapshot. The separable Euclidean distance transform finds the
nearest occupied center. Subtracting both cell half-diagonals covers the
obstacle extent and the query point's offset. Values are rounded down to
1/16 world unit in a 16-bit array and capped by distance to the raster edge.
The stage uses approximately 4 ms slices with a 2,000 ms elapsed limit and
32 MiB peak array-payload cap. Only completed fields are installed.

The certificate supports ordinary direct pursuit up to 96 world units and
radius 16. Each step advances at most 75% of available clearance after the
footprint and safety allowance. The reusable margin is the minimum residual
across the covered intervals, including the last endpoint. The existing
approach memo keeps its original anchors, and both endpoints must remain
strictly within that margin for the same router and catalogue type.
Missing or uncertain proofs run the original exact full and shortened
approaches. Field or router replacement discards the experiment data.
Sampled mismatches disable the pilot for that battle.

**Copy Load** shows fields, pitch, time and array bytes. **Record Perf** and
**Record Deep** show proofs, memo hits, fallback reasons, steps, sampled
lookup time including misses, and exact comparisons. Compare matched
BENCH-MOUNTAIN1 runs, then open and rolling terrain (~2,000 soldiers and
a representative 5,000). Run verification separately from timing. Look
for lower net direct-pursuit CPU and valid movement and firing. Waypoint
and route-following certificates are a separate milestone.

### NAV-PERF-REFINEMENT1A

Shift+F6 attributes refinement CPU, pops, stale entries, bridge checks,
outcomes and queue pressure by unit movement profile, request detail,
goal kind and lattice pitch. Node counts include boundary/footprint attempts,
goal counts include the existing compound approach check, and smoothing
is shown separately from neighbor edges. The CPU timing includes search
initialization and slices, with 1D reconstruction reported separately.

Exact-repeat observations use every 32nd recorded refinement and 8,192
replaceable slots. Matching requires the same router, field, footprint,
exact coordinates and query kind. Directed edges preserve their ordering,
and goal checks also match stop distance. Same- and cross-refinement counts
are observed lower bounds, with no extrapolation. Recording never uses the
observations to answer collision or navigation queries.


### NAV-PERF-REFINEMENT1B

For matched Shift+F6 captures, toggle **Enable Refinement Node Clearance
Reuse** under **Terrain Navigation** in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` and restart
the battle. The shared resource default is on (owner request, 2026-12-02); disable it for the baseline comparison. The option also applies to Fortress routing.

A visited node already proves exact footprint clearance, so an improving
link can reuse that fact. Other exact node results use one lazy 1,024-slot
memo per router, with an estimated 12 KiB slot payload. Each refinement
starts a new generation, so previous requests cannot supply answers.
Hits and misses are actual counters per attribution group. Positive hits
include visited nodes. With reuse off, attempts equal actual evaluations
and memo capacity is zero. The 1A sampled repeat counts remain separate.
Each swept neighbor edge still receives its existing corridor check.

### MOVE-CORE1 — Simplified Autonomous

In Level Editor → Test Clash, open **Debug → Simulation & Combat →
Experimental Movement**, enable **Movement Experiments**, and select
**CORE1 — Simplified Autonomous**. Selection applies on the next simulation
tick and the default backend stays unchanged. CORE1 applies to autonomous
Circle Infantry during SIM60 field battles. Other unit types, orders,
special objectives and custom targeting retain established behavior.

The infantry shares the existing acquisition pass, selects targets at 2 Hz
and keeps each valid movement instruction between decisions. The production
route queue resolves detours. Combat, terrain movement and separation run at
their existing frequencies. A soldier waiting for its first valid route may
pause. A soldier with a valid route can continue while a replacement is pending.

Use **Shift+F6** for an interval comparison and **Shift+F7** to attribute
costs. The CORE1 section reports mean enrollment, decisions per enrolled
unit-second, target changes, physical steps toward dead targets, route
probes, queue admissions, pending request reuse, direct updates and route
retention. Probe and installation totals are attributed to initial acquisition,
target switches, destination drift, obstruction, completion and geometry or
settings. Tactical and navigation timers cover the decision pass. Sampled contact is included in sampled
physical time. Shared combat, route building, separation, total tick CPU,
achieved Hz and skips appear elsewhere in the same capture. Compare Original,
BRAIN2 and CORE1 on the same deployment and terrain at 1,000, 2,500 and 5,000
units. Runtime validation and measured savings are pending.

### SIM30-PILOT

Choose **Simulation Frequency** under **Debug → Simulation & Combat** in
Test Clash or the Benchmark debug panel. **SIM60 — 60 Hz** is the default.
**SIM30 — 30 Hz** takes effect on the next fight or restart. The status
shows when a choice is pending. Test Clash retains the request for the
current game session. The separate Fortress Defense clock is unchanged.

At SIM30, choose **Original** or **CORE1 — Simplified Autonomous** where
CORE1.1 is available. CRUISE1/2, HORIZON1, MARCH1 and BRAIN1/2 fall back to
Original. CORE still makes approximately two decisions per enrolled Circle
Infantry per simulated second. PROD1 and PROD4 remain independent of the
movement backend. Keep **Smooth Motion** enabled for interpolated ground
soldier positions and facing. Hard separation retains its existing
non-interpolated rendering. Aircraft and projectile visual positions still
update on simulation ticks.

Compare equal simulated durations on the same map, deployment, camera,
battle speed and supported movement backend. Shift+F6 and Shift+F7 report
requested, effective and achieved rates, skips, average and worst tick
cost, and CPU per simulated second. Route builds are also reported per
wall-clock second. Start around 2,000 Circle Infantry, then 5,000 and a
mixed army. Check tight separation, fast projectiles and units, steep
terrain, bridges and combat timing. Per-tick budgets, contact sampling
and timing quantization can produce different results at 30 Hz.
