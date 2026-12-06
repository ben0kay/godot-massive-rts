# TEST-ROBOTS1 — Independent Battlefield Simulation

**Repository:** ben0kay/godot-massive-rts
**Branch:** main
**Status:** Source implemented. Awaiting owner validation.
**Delivery:** One focused implementation pass.

Controls, baseline values and capture instructions are in the [feature guide](../../DEBUG/TEST_ROBOTS/README.md).

## 1. Preparation and scope

Read AGENTS.md and all mandatory documents, the Level Editor and deployment guides, Benchmark guide, relevant terrain/obstacle documentation and relevant lessons learned. Inspect the actual editor-to-Test-Clash handoff, battle lifecycle and Circle Infantry authored/runtime defaults. Follow the shared UI and lighting standards where applicable.

Create an experimental robot benchmark inside the real Level Editor and Test Clash maps. These are debug entities, not production catalogue units. The owner explicitly requests independent code under `DEBUG/TEST_ROBOTS/` (DEBUG already exists). Keep the existing production optimization roadmap and Movement Lab unchanged.

## 2. Isolation and lifecycle

Keep robot state, settings, deployment records, spatial index, targeting, movement, separation, combat, rendering and diagnostics inside the debug feature folder. Prefer a few small files rather than empty folders or a new framework. Use compact arrays and batched MultiMesh visuals; no per-robot nodes, physics bodies or timers.

Reuse the existing map, camera, terrain height, static terrain obstacle geometry and low-level read-only collision queries. Build an independent robot query context if a production utility contains mutable caches/counters or unit dependencies. Do not use production UnitState, MovementSystem, CombatSystem, ObstacleNavigation routing, production spatial grids, BRAIN/MARCH/CRUISE/HORIZON, Autonomous Engagement or production separation backends.

Robots never target, damage, push, obstruct, buff or otherwise influence normal soldiers, structures, resources, projectiles, objectives or results; production units likewise ignore robots. Robots do not create wrecks or alter terrain. Do not register them in the catalogue, economy, production army totals or normal save formats.

Only minimal additive editor, deployment and test-session lifecycle hooks outside DEBUG/TEST_ROBOTS are permitted. Default master OFF: no robot runtime allocation, grid, updates or render batches while disabled; no extra normal per-unit work. Enable/disable and reset cleanly, preserve painted starting placements during a temporary test session, and release runtime state on scene exit. Use a robot-only test session path that can start without production armies and cannot be prematurely ended by production victory logic; normal Test Clash behavior remains unchanged. Do not change Campaign, Skirmishes or Fortress Defense.

## 3. Deployment and controls

Add a separate collapsible Debug Robots panel in Level Editor and Test Clash deployment, without replacing existing unit UI. Provide master enable, Red/Blue faction, paint/erase brush with count/density and radius, separate faction counts, clear robots and reset test. Use existing world picking and placement UI conventions but separate robot data. Carry editor-painted robots into Test Clash; allow adding either faction there. Default to temporary session data only; normal map saves remain untouched. Support repeated Fight/reset on the same layout.

Expose independent Movement, Auto Target, Combat, Robot Separation, Terrain Collision and Slope Restrictions toggles. Defaults ON when feature enabled; master OFF by default. Settings apply at test start/reset, clearly labeled; live master disable must stop and hide the robot runtime safely. Provide simple presets: Movement only (targeting on, combat and separation off), Collision only (combat off, movement/targeting/separation on), Melee battle (all on), and stationary separation (movement/targeting/combat off). Keep terrain safety toggles explicit; map bounds always enforced. Combat off means no damage/death or attack cooldown processing; robots still approach opponents and can press against each other. Targeting off clears targets and disables pursuit unless an explicit debug goal exists; no hidden targeting.

## 4. Basic melee robot and universal simulation

One type only, simple distinct low-poly robot with red/blue color; no animation, effects or complex unit authoring. Independent robot settings snapshot Circle Infantry baseline: 50 HP, 5 melee damage, 50-degree maximum slope. Copy actual effective Circle speed, footprint, melee contact reach and attack interval after inspecting the runtime conversion (do not assume raw resource radius equals runtime radius). Keep these values in independent debug settings, not live dependencies on production definitions. Match baseline slope slowdown where applicable with a simple read-only terrain calculation; no production combat special abilities or modifiers.

Use a single fixed 60 Hz simulation pipeline for every robot, regardless of distance:
- Every 30 ticks, staggered by stable robot ID, choose a living opposing robot using a separate spatial grid with bounded search; ensure distant armies can acquire targets (bounded expanding search or shared faction fallback). Remember the target ID until the next decision. No all-pairs targeting, distance-based AI modes, nearby-enemy scan every tick or special marching executor.
- Every tick, read retained target position and cheaply check valid/living target and contact distance. If invalid, stop until next scheduled acquisition; never attack a dead target. If movement enabled, move directly toward the target using constant speed, clamp to appropriate contact distance when combat enabled, and ground to terrain. With combat disabled continue approaching toward physical contact, not a firing/attack hold. No acceleration, sidestep logic, route requests, alternative firing positions or pursuit refinements.
- Check only the immediate proposed physical step against enabled static terrain collision and slope limits; apply legal movement or stop. Reuse actual map permissions (water, rocks, dense forest, bridge openings, slopes) via read-only low-level data; separate slope toggle must not accidentally disable other obstacles. Apply identical terrain safety to separation corrections. Keep map bounds even when collision off. No full corridor tests, no pathfinding in this first pass: blocked robots may stop; display that clearly as a baseline limitation. Do not silently claim obstacle detours.
- If separation enabled, use one straightforward bounded grid-based physical overlap pass on robot pairs only, deterministic zero-distance handling and safe correction. No production yield/hold or specialist rules. Rebuild/update robot grid at appropriate points; skip grid work when neither targeting nor separation needs it.
- If combat enabled, test current retained enemy at SIM60 for legal melee reach and terrain/contact legality; apply simple cooldown-based damage, remove dead robots from active simulation and visual batch. Use predictable simultaneous damage accumulation if practical. No projectile, VFX, facing-dependent attacks or production death effects.

Keep the loop readable and document actual pass order, every-tick versus scheduled work and toggle dependencies. No near/far variants; same algorithm, different range result.

## 5. Diagnostics and owner acceptance

Separate robot HUD: alive Red/Blue, SIM Hz/skipped steps, robot CPU ms/tick (total, targeting, movement/terrain, separation, combat), target searches, terrain blocked steps, overlap count and attack/death count. Add copyable timed capture including settings, map/seed, count and duration; no expensive diagnostics when disabled. Frame FPS is shared with the scene, not robot-only.

Owner tests: 500 vs 500 on flat map, combat off then on; same layout with separation off/on; slope and static obstacle clipping on real generated terrain; 2,500 vs 2,500 stress test (goal, not FPS guarantee); reset/restart and master OFF; normal soldiers coexist without interaction and unchanged normal Test Clash with robots disabled. Confirm targeting approximately 2 Hz, SIM60 execution, no per-tick enemy searches, no damage with combat off, no cross-system effects. Blocked movement on complex terrain is expected until a separately approved navigation experiment.

## 6. Delivery

Implement only TEST-ROBOTS1 in one sweep. Do not add ranged robots, production optimizations, advanced routing or other future phases. Add feature README with controls, actual settings and limitations; update this roadmap status and append one devlog entry on implementation. Review focused diff and one basic dotnet build if practical, leaving extensive gameplay/performance acceptance to owner. Commit and push main per repository workflow. Report integration hooks, checks, limitations and commit SHA.

## TEST-ROBOTS2 — Shared flow field navigation

**Source implemented. Owner gameplay and performance validation pending.**
The optional backend builds a robot-owned, footprint-aware cardinal grid
and two staggered multi-source fields refreshed in bounded slices. It
retains complete fields while updating destinations and keeps the immediate
physical sweep, separation and melee authorities. Direct remains the
default. The [feature guide](../../DEBUG/TEST_ROBOTS/README.md#test-robots2--shared-flow-field-navigation)
documents grid limits, visualization and A/B capture conditions.

Future optional milestones (not authorized): alternative separation
algorithms, ranged or larger debug robots. Evaluate only after baseline
measurements.
