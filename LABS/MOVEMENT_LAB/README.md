# Movement Lab

Open **Movement Lab** from the Level Editor or run `MovementLab.tscn` directly with F6. **Return to Editor** restores the suspended session. The lab owns its terrain, unit catalogue and simulation state.

## Run an experiment

1. Pick a scenario, unit count and seed. Edit Blue and Red spawn weights independently. Formation width, spacing, density and initial distance control the deployment. The surround scenario uses one Red heavy vehicle and the remaining units on Blue. The allied push scenario places a designated heavy vehicle behind Blue infantry.
2. Select targeting, engagement, movement, separation and terrain. The settings show the selected configuration, while the main panel shows the active algorithm IDs. **Reset** applies changes immediately and leaves the simulation paused. **Start** also applies pending changes by resetting first.
3. Use **Unit attributes** to edit the five experimental definitions. Preferred range is capped at attack range. **Reset unit attributes** restores the catalogue defaults. Profile and slope settings are independent of production.
4. **+1 tick** and **+10 ticks** advance a paused simulation. **Timed run** resets and records for the requested number of SIM60 ticks, or until combat finishes. Playback changes the real-time pacing only.
5. Press **Shift+F6** to arm or start a real-time capture and press it again to copy the report. Pause, Reset, a speed change or battle completion also closes an active capture. **Detailed profiling** enables per-phase CPU timing and additional quality counters while recording. Grid and clearance inside separation are explicitly nested. The 1% low is estimated from a bounded histogram, with frames above 250 ms grouped together. Off-mode separation has no pair metrics unless you turn on the independent visual overlap overlay.
6. Save, load or duplicate snapshots by name in the settings panel. The snapshots include unit attributes, formation, algorithms, terrain, timing and profiling choices. Loading a snapshot stages it for Reset.

## Compare two algorithms

Select a tick count and press **Fixed-tick A**. Keep everything else the same, change one algorithm selector, and press **Fixed-tick B**. The lab checks deployment fingerprint, settings and tick count before accepting B. It copies both reports together. The fixed-tick path uses a fresh simulation, excludes renderer synchronization and FPS, and executes the full scheduled tick count even if an army is defeated. Compare the alive counts and quality outcomes to identify early finishes. **Cancel** stops a run between UI batches. For a rendered comparison, use Timed run twice with matched settings and keep the camera and debug overlay the same.

Start with **Dense melee** or **Mixed infantry and tanks** at 100 units. Compare corrective displacement, overlap depth, progress and attack outcomes. Then repeat at 1,000 and 5,000. Use **Stationary armies** to measure idle contact work and **Narrow passage** or **Two-way passage** to measure traffic at the centre line. Use **SteepHill** to check that the same slope and footprint limits apply to normal movement and physical pushes. A lower FPS alone does not establish worse movement, and a higher FPS does not establish better movement.

Turn on **Debug visualization** and click a unit for target, footprint, attack and preferred range, intent, accepted movement, separation and local candidates. White is intent, green is accepted movement, orange is separation. The global overlays are optional. The terrain overlay samples standability for the selected type, or the heavy vehicle by default. Overlap visualization is a bounded diagnostic query and can miss pairs in the densest cells.

## Adding an algorithm

Register a stable ID, display name and run factory in `LabAlgorithms.cs`. The selectors populate from that registry. Keep the implementation in its own source file, reuse its work buffers, and keep all Godot scene and UI dependencies in the controller or renderer.

| Category | Contract and scheduling | Cost and transfer boundary |
| --- | --- | --- |
| Targeting | `ILabTargeting.Acquire` updates target IDs and clears old engagement holds. Slot reference retains live targets and supplies a cheap distant fallback. Local nearest refreshes on ID-staggered ticks and requires the shared grid. | Slot O(N). Local adds a bounded near-cell and candidate scan per scheduled seeker. Adapt to production target IDs, priorities, visibility and refresh budgets. |
| Engagement | `ILabEngagement.Plan` supplies direction and travel budget from target, weapon reach, both footprints or a fixed order. Preferred range enters at its inner threshold and releases outside weapon reach. | O(N), no index. Adapt to production melee contact, legal firing positions and weapon rules. |
| Navigation | `ILabNavigation.Route` transforms engagement goals into route directions and can mark a request as waiting. Use the lab terrain query for legal segments. Direct leaves the goal unchanged. | Direct is O(1) dispatch. Future routers must explicitly own terrain caches, budgets and invalidation, and adapt to production requests or a quadtree backend. |
| Avoidance | `ILabAvoidance.Steer` updates directions before movement. Select Off for baseline. Set the registry entry's `NeedsIndex` flag if it reads the pre-move index. | Off owns no work buffers. Future candidates must account for stationary blockers and keep work bounded. |
| Movement | `ILabMovement.Plan` reads snapshots, definitions and steered goals and writes proposals. Keep the half-distance reference available. Clamped approach budgets against predicted closure and never intentionally travels beyond the active goal. | O(N), no index. Apply through authoritative production terrain/obstacle clipping. |
| Separation | `ILabSeparation.Step` corrects positions using the shared index, accumulates per-unit correction, and submits corrections through the terrain legality contract. Rebuild the shared index after positions change. | O(passes × units × bounded candidate budget). Transfer the solver separately from production terrain, yielding, trample and debug policy. |
| Terrain / index | `ILabTerrain` supplies height, standability and swept acceptance. `LabSpatialIndex` indexes living centres in reusable sparse buckets, with deterministic insertion and a bounded nearest query. | Terrain is proportional to the small preset obstacle list. Revisit footprint clearance, slope rules, terrain revisions and bounds when transferring to production. |

Tick order is grid and acquisition, engagement, navigation, avoidance, movement planning, authoritative displacement, physical separation, final range and simultaneous damage. Proposed, accepted, corrective and final displacement are separate. The movement reference preserves the old half-distance rule. The refactored lab uses the same final-position combat check for both planners.

The slope baseline uses analytical surfaces and conservative expanded rectangles for obstacles and steep faces. Direct navigation reports obstruction when a legal move is clipped. It has no detours or recovery. Water and walls block movement and separation; they do not implement weapon line of sight. The grid and solver are deterministic but a saturated candidate budget can leave overlaps unresolved. No new production algorithms or advanced lab experiments are adopted as part of the foundation. Transfer measured results and known failures into the roadmap before proposing production changes.

## Optimized Physical Separation (A)

In **Physical separation**, the Weighted Grid reference and Off remain available. SEP-A builds an independent padded grid from deployed footprints, rearranges live units into contiguous cell ranges, and scans only own-cell successors and four forward cells. Unit types with zero deployments do not enlarge these cells. Both moving and stationary living units are packed on each pass. The reference push model, correction cap, and terrain query also apply here. Sparse formations can widen the cells to keep memory bounded. Targeting retains its original index and search radius.

For SEP-A, use Dense melee at 1,000, 2,500 and 5,000. In each case run Fixed-tick A with Weighted Grid and Fixed-tick B with SEP-A. Compare total simulation ms/tick, separation cost, candidates, budget hits, penetration, stuck units and progress. Then use rendered Timed runs at 1× to check skipped ticks and movement quality. Pair observations may differ as cell layout and budget coverage change, so observed penetration is not a complete census of remaining overlaps.

Average and maximum profiled tick time now use the same stopwatch samples. The phase summary includes any unattributed tick time. Render sync is separate in ms/frame. Rendered elapsed time uses a monotonic clock while the simulation is running. Fixed-tick wall time includes the gaps between UI batches, while its simulation CPU covers only the tick work. Use rendered captures for achieved SIM60 and the simulation CPU line for solver performance comparisons.
