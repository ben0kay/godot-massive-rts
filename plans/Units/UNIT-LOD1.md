# UNIT-LOD1 — Shared adaptive unit mesh LOD foundation

**Status:** Completed (source implemented) — awaiting owner visual and performance validation.
**Owner scope:** Codex builds the reusable infrastructure and authors reduced meshes for the standard Tier 4 Tank (stable ID `tank`, Tank.tres) ONLY. Regular ChatGPT will author other units in separate, individually approved visual passes. Do not convert the full roster. This is not permission to implement UNIT-LOD2, UNIT-BATCH1 or strategic icons.

## 1. Mandatory reading and integration points
Read AGENTS.md and its mandatory root documents, GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md, VISUALS/authoring.md, relevant unit/visual READMEs, plans/Scenery/SCENERY-LOD1.md and the strategic-view section of plans/Scenery/SCENERY-BATCH1.md.
Inspect VISUALS/RENDERING/ArmyRenderer.cs, FacetedSoldierMeshes.cs, the current mesh factory/catalog compilation, UnitDefinition, GAMEPLAY/UNITS/UnitVisualConfig.cs/.tres, GAMEPLAY/UNITS/DEFINITIONS/Tank.tres, lit/unlit armor shaders and independent weapon mount visuals, IsometricCamera.cs, existing debug and SHIFT+F4 paths, battle setup and deployment previews. Inspect AirSquadronVisuals for the future integration boundary; aircraft migration is out of scope.
ArmyRenderer currently uses packed type/faction MultiMeshes, dense/sparse uploads and swap removal. Preserve that architecture. The Tank has independent turret/barrel aim and recoil and a roof minigun; read the current asset and mount contracts rather than assuming old dimensions or weapon positions.

## 2. Shared authoring contract
| Tier | Representation |
| --- | --- |
| LOD0 | Exactly the current selected full mesh and material |
| LOD1 | Optional simplified 3D mesh, retaining the unit's identity |
| LOD2 | Optional minimal geometric 3D mesh |
| Strategic icons | Separate STRATEGIC-VIEW2 milestone, not implemented here |

Provide optional per-type LOD1/LOD2 asset registration using the existing mesh factory/catalog conventions (stable ID or compiled type, not display name). Procedural builders or cached Mesh resources are both acceptable. Resolve assets at initialization or effective tier changes, never in the per-unit hot loop. Missing or invalid asset falls back to the nearest available more-detailed tier: LOD2 -> LOD1 -> LOD0. No generic replacement or invisible units. All other units continue rendering their existing assets in this initial pass. Do not automatically adopt every legacy mesh. A later author must be able to register one unit without editing the core renderer or adding a unit-specific renderer branch.

## 3. Automatic orthographic LOD
Reuse the scenery camera-scale helper if present. Use actual smoothed Camera3D.Size and viewport dimensions/KeepAspect to derive pixels per world unit (height-preserving ortho: viewport height / Size). Multiply by a cached reference silhouette width or other documented compiled visual dimension per type. Optional reference-size overrides are visual-only. Use category/type-wide tiers, not per-unit camera distance, projections or raycasts. Larger units may remain detailed longer.
Provisional thresholds: downgrade LOD0 to LOD1 below 32 px, LOD1 to LOD2 below 12 px; upgrade above 38 and 15 px respectively. Expose thresholds and enforce valid ordering. Handle large jumps, initial tier resolution, hysteresis, viewport resize and camera replacement. Evaluate shared scale cheaply; apply only actual tier changes. Distinguish requested tier from effective tier after asset fallback. Unsupported perspective/free-roam/no-camera contexts use full detail; preserve existing manual TopDown controls. No camera tilt or icons in this pass.

## 4. Renderer foundation
- Prefer cached compatible mesh-reference swaps at type/faction batch boundaries; verify Godot behavior. Retain membership, capacity, transform/color/custom-data layout and dirty upload machinery. Reupload once only if required by a swap. No duplicate live buffers per tier without a demonstrated need.
- Both factions share the same assets and existing faction color conventions. Preserve material override, lit/unlit mode, compatible 16/20-float buffer formats, armor mask/UV and hit/clip shader contracts. Ensure conservative bounds for rotation, recoil, slope and reinforcement entry.
- Preserve stable simulation identity, interpolation, spawn/death, selection, terrain tilt, concealment and visibility. Zoom back in or master-off restores the original configured full mesh. No changes to simulation, stats, weapons, collision, orders or saves.
- Keep canonical mesh paths for editor thumbnails, deployment cards, preview, wreck generation and shield shell fitting; separate canonical geometry from active display geometry wherever necessary. Do not let LOD modify combat muzzle or footprint calculations.
- Any independent-mount visual compatibility work is narrowly scoped to the reference Tank. Actual aim, shot timing, launch position, minigun and cannon remain authoritative. Do not modify hit-feedback timing for visual LOD.
- No per-unit nodes, extra full roster scans per frame, repeated mesh construction/material creation or generic framework. Future spatial batches must be able to reuse the same resolved per-type mesh.

## 5. Tank reference assets ONLY
LOD1: simplify the existing standard Tank into an inexpensive faceted hull, two track silhouettes, simple turret and barrel. Preserve gunmetal/faction accent distribution, role silhouette, current size, forward axis and ground contact. Retain inexpensive turret aiming with existing tags where feasible; a visually omitted component must still function in combat.
LOD2: minimal geometric armored hull with a compact turret/barrel silhouette, no tiny panels or wheel details. Use shared compatible materials.
Do not modify the canonical full-detail Tank, Light Tank, Tank Destroyer, Dreadnaught or other models. Read current size and mount data at implementation time; recent armored-unit changes are not to be reverted. Preserve all Tank.tres gameplay fields. Build/cache assets once; record triangle counts for each tier if readily available. No additional effect reductions here.

## 6. Debug / diagnostics
Add a master EnableAdaptiveUnitMeshLOD in the appropriate existing config resource (default on for opted-in types). Provide session-only Automatic / Force LOD0 / Force LOD1 / Force LOD2, with missing-tier fallback in force modes too. Master-off Automatic is legacy full detail; define explicit force-mode precedence. Keep enhanced-mesh and lighting choices independent. Use existing debug UI. Show thresholds, camera scale, requested/effective tier, opted-in types, live instance counts by effective tier and Tank mesh triangle counts if cheap. Add a lightweight SHIFT+F4 summary where supported. Do not call allocated batches real draw calls or add telemetry hot loops.

## 7. Required regular-ChatGPT handoff
Update VISUALS/authoring.md and relevant unit docs with exact registration files/API, geometry/UV/material rules, Tank reference example, fallback rules, force-tier preview workflow, canonical mesh/mount/wreck/shield contracts and a short step-by-step recipe for adding another unit without touching core renderer logic. Future authoring remains individually authorized, not a roster migration.

## 8. Acceptance and delivery
Check both factions and mixed armies: Tank switches/reverses through all available tiers; unregistered units remain unchanged. Confirm force modes, master-off, spawn/death, reinforcement entry, selection, zoom/pan/yaw/resize, pause, lighting and reload. Owner compares identical Tank-heavy and mixed benchmarks at representative zooms using frame time, GPU load, primitive statistics and upload diagnostics. One example does not prove whole-roster savings. Focused source review and one practical basic build if available, not extended tests; owner validates in Godot. Update docs, one concise devlog entry, status and push authorized work to main.
