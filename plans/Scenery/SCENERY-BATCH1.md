# SCENERY-BATCH1 — Automatic Adaptive Forest Batching

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Status:** Completed (SCENERY-BATCH1 source implemented) — awaiting owner visual and performance validation. Linked follow-ups have independent statuses.
**Priority:** Rendering performance on large battlefields.

## 1. Objective

Improve forest rendering efficiency on large maps by dynamically selecting an appropriate geographical batching strategy based on the actual number of trees.

Preserve the existing benefits of MultiMesh rendering while allowing Godot to cull off-screen forest regions independently.

This is a rendering architecture optimization, not a reduction in graphical quality or forest gameplay complexity.

## 2. Mandatory reading

Read [AGENTS.md](../../AGENTS.md) and all mandatory referenced documents.

Inspect:

- WORLD/WORLD_PAINT/ForestCover.cs
- WORLD/WORLD_PAINT/ForestFloor.cs
- WORLD/WORLD_PAINT/ForestCrushing.cs
- WORLD/WORLD_PAINT/ForestTree.gdshader
- WORLD/WORLD_PAINT/WorldPaint.cs
- WORLD/WORLD_PAINT/README.md
- VISUALS/authoring.md
- Existing rendering configuration and debug settings.
- Existing performance diagnostics and SHIFT+F4 capture workflow.
- Level Editor, Benchmark and normal battlefield initialization paths.

Inspect current source rather than assuming historical implementation details remain unchanged.

## 3. Existing problem

ForestCover currently uses three map-wide MultiMeshes:

- Tree trunks.
- Tree crowns.
- Tree shadows.

This minimizes draw calls but prevents effective geographical culling within a forest batch.

On large maps with thousands of trees, a small visible portion of the forest can cause the entire batch to be submitted for rendering.

## 4. Automatic adaptive batching

Calculate the actual generated tree count when rebuilding the forest.

Include both regular forest trees and additional dense forest trees.

Use the following initial configurable thresholds:

| Total trees | Automatic strategy |
| --- | --- |
| 0 | No active tree batches |
| 1–1,000 | Single map-wide batch group |
| 1,001–5,000 | 128×128 world-unit chunks |
| 5,001–15,000 | 64×64 world-unit chunks |
| Above 15,000 | 32×32 world-unit chunks |

These are provisional tuning defaults, not measured optimal thresholds.

A chunk should only exist where trees are present.

Clamp the strategy sensibly to the occupied map extent. Do not create unnecessary subdivisions on small maps.

Calculate the strategy during map initialization or an actual forest rebuild, not every frame.

Do not dynamically repartition forests when the camera moves or individual trees are destroyed.

## 5. Chunk rendering architecture

Each populated forest chunk should contain the applicable shared MultiMesh batches for:

- Trunks.
- Crowns.
- Ground shadows.

Reuse the existing mesh resources, shaders and materials across all chunks.

Do not create individual scene nodes, materials or processing callbacks for each tree.

Maintain accurate, conservative chunk bounds that account for:

- Terrain elevation.
- Tree heights and widths.
- Canopy overhang.
- Ground shadow extent.
- Supported tree swaying and falling animation extents.

Allow Godot's existing frustum culling to reject entire off-screen batches.

Avoid custom per-tree camera visibility calculations or additional per-frame full-forest scans.

Preserve deterministic tree positions, sizes, orientations and colour variation regardless of the selected batching strategy.

## 6. Tree identity and existing effects

Refactor existing tree instance references as necessary to resolve a tree to its owning chunk and local instance index.

Preserve all existing forest effects:

- Tree opacity and canopy fading.
- Heavy-unit tree crushing.
- Tree destruction.
- Swaying.
- Falling tree animations.
- Falling leaves.
- Ground shadows.
- Forest floor updates.

Ensure changes to an individual tree affect the correct chunk-local rendering instance.

Do not rebuild all forest batches simply because one tree falls or changes opacity.

Preserve correct cleanup during map reloads, editor rebuilds, retries and scene transitions.

## 7. Gameplay isolation

Rendering chunks must not become the authoritative forest gameplay representation.

Preserve existing:

- Regular and dense forest masks.
- Movement penalties.
- Navigation blockers.
- Concealment.
- Line-of-sight restrictions.
- Ranged combat modifiers.
- Forest destruction gameplay state.

Off-screen trees must retain their normal gameplay effects.

Culling a chunk must not remove trees from collision, navigation or combat queries.

Existing authored levels and save formats must remain compatible.

## 8. Forest floor rendering

Inspect the existing forest floor mesh and destruction-related chunk infrastructure.

Where appropriate, spatially partition the initial forest floor mesh using compatible existing mechanisms.

Preserve continuity across chunk boundaries, including blending and forest-edge geometry.

Do not introduce visible seams or duplicate forest floor geometry.

Reuse existing dirty-region updates when trees are destroyed.

## 9. Debug controls

Add a Forest Rendering section to the existing rendering/debug settings.

Expose the following batching strategy options:

- Automatic — adaptive batching (default).
- Single map-wide batch — legacy comparison.
- 128×128 chunks.
- 64×64 chunks.
- 32×32 chunks.

Provide configurable automatic tree-count thresholds through the existing configuration architecture.

Changing the strategy should perform one controlled rendering rebuild.

If switching during combat, preserve destroyed trees, existing gameplay masks and active tree effects. If safe live rebuilding cannot be supported within this milestone, restrict strategy changes to map loading or battle restart and clearly communicate that limitation.

Never reset forest gameplay state when changing a rendering option.

Keep debug overrides separate from authored level data.

## 10. Performance diagnostics

Expose lightweight diagnostics through the existing performance tools:

- Total generated trees.
- Remaining live trees, if cheaply available.
- Regular forest cell count.
- Dense forest cell count.
- Selected batching strategy.
- Effective chunk size.
- Populated forest chunks.
- Allocated forest rendering batches.
- Forest rebuild duration, if practical.

Include relevant statistics in SHIFT+F4 performance captures where appropriate.

Only report visible/submitted chunk counts if reliably available. Do not introduce an expensive duplicate camera visibility pass solely for diagnostics.

Distinguish allocated batches from actual draw calls, which may include additional rendering passes.

## 11. Future LOD compatibility

Design the chunk representation so it can support alternative mesh resources in a later milestone.

Future forest rendering may support:

- LOD0: Existing full-detail 3D trees.
- LOD1: Simplified low-poly 3D trees.
- LOD2: Flat billboard or impostor representations.

Future LOD selection should account for orthographic camera zoom and projected screen size, rather than simply camera-to-object distance.

Allow future LOD changes to occur without changing authoritative forest gameplay data.

Do not implement LOD, billboard assets, new shaders or visual quality reductions during SCENERY-BATCH1.

Do not implement a general-purpose LOD framework prematurely.

## 12. Performance guardrails

- No per-tree nodes.
- No per-tree processing callbacks.
- No new full-forest scans every frame.
- No repeated allocation of identical meshes or materials.
- No unnecessary empty chunk objects.
- No batch rebuilds caused by camera movement.
- No unnecessary GPU buffer updates.
- No changes to soldier simulation.
- Preserve the low-overhead single-batch path for small forests.

Prefer a straightforward configurable implementation over a complex spatial streaming framework.

## 13. Acceptance criteria

Verify through focused source review and minimal practical validation:

1. Small forests automatically retain map-wide batching.
2. Large forests automatically use geographical chunks.
3. Dense forest trees contribute correctly to the automatic tree count.
4. Empty regions create no batches.
5. Off-screen chunks can be culled independently.
6. Debug overrides select the appropriate rendering strategy.
7. Tree geometry and appearance remain unchanged.
8. Forest destruction, fading and other existing effects continue working.
9. Forest gameplay remains unchanged.
10. Existing levels load without migration.
11. Level Editor, Benchmark and normal gameplay use the shared implementation.
12. Scene cleanup releases all owned rendering resources.

The owner will compare GPU utilization, FPS and frame times on identical maps using different batching strategies.

Do not claim performance improvements without measurements.

## 14. Out of scope

- Rock batching.
- Tree or rock LOD meshes.
- Billboard or impostor rendering.
- Unit LOD.
- Terrain streaming.
- Changes to forest density.
- Changes to forest gameplay.
- Global rendering quality changes.
- FPS caps.

## 15. Documentation and delivery

Update the forest rendering documentation and relevant debug/performance documentation.

Record the future SCENERY-BATCH2, SCENERY-LOD1, UNIT-LOD1, STRATEGIC-VIEW1 and STRATEGIC-VIEW2 milestones as planned, not authorized for implementation.

Append SCENERY-BATCH1 to devlog.md upon implementation.

Follow CodePreferences.md and the minimal validation policy.

Commit and push to main.

## Related rendering roadmap — independent milestones

| Milestone | Scope |
| --- | --- |
| SCENERY-BATCH1 | Completed — adaptive forest batching and debug comparisons (this plan). |
| [SCENERY-BATCH2](SCENERY-BATCH2.md) | Completed — adaptive painted-rock batching; other scenery types remain future work. |
| [SCENERY-LOD1](SCENERY-LOD1.md) | Completed — automatic tree/rock LOD, including winter appearance, debug controls and strategic-view compatibility. |
| [UNIT-LOD1](../Units/UNIT-LOD1.md) | Completed — shared automatic unit mesh LOD; Standard Tank-only example, other meshes authored in separate passes. |
| [UNIT-LOD2](../Units/UNIT-LOD2.md) | Completed — shared cosmetic quality policy; Standard Tank casing example only. |
| [UNIT-BATCH1](../Units/UNIT-BATCH1.md) | Planned — experimental opt-in spatial unit batching; Tank pilot, default disabled pending profiling. |

| STRATEGIC-VIEW1 | Completed — automatically transition the orthographic camera to a vertical strategic overhead view at extreme zoom, reversing on zoom in. Camera-only pass. |
| STRATEGIC-VIEW2 | Completed — replace expensive 3D rendering at strategic zoom with batched moving unit icons and flat scenery/structure representations. |

Adaptive batching reduces unnecessary off-screen submissions; LOD reduces visible geometry complexity. Measure each milestone independently. No performance gains are guaranteed until profiled on representative maps.

## STRATEGIC-VIEW — Automatic strategic zoom

The owner wants the same real-time battle to transition from the normal angled 3D view to a massive, effectively 2D overhead tactical map at extreme zoom out. Zooming back in restores the angled 3D battlefield automatically. The strategic view is not a separate scene, minimap, game mode or auto-resolve system.

### Intended zoom progression

| Zoom | Camera | Rendering |
| --- | --- | --- |
| Close / normal | Existing angled orthographic camera | Existing detailed units, scenery, animations and effects. |
| Distant | Smooth tilt toward vertical in the transition band | Existing 3D rendering, with simplified meshes/effects when separately implemented by the LOD milestones. |
| Extreme / strategic | Fully vertical top-down orthographic camera | Batched faction-colored moving unit symbols; flat forest, rock and structure representations; simplified terrain and essential combat feedback. |

Both camera and render transitions must reverse naturally when zooming back in. Preserve the battlefield, selection, camera focus, orders and real-time simulation throughout.

### STRATEGIC-VIEW1 — Automatic top-down camera transition

**Status:** Source implemented; awaiting owner validation. Force 3D isolates the camera pass for testing.

Read AGENTS.md and its mandatory documents. Inspect VISUALS/CAMERA/IsometricCamera.cs, existing camera configuration, map framing, projection/picking, tactical selection overlays and movement commands, Level Editor camera controls, Benchmark and playable battlefield camera initialization.

The current shared IsometricCamera already has orthographic zoom smoothing, cursor-centered zoom, orbit/pan, a TopDown option, overview framing and a separate FreeRoam mode. Reuse these contracts rather than introducing a second independent camera or changing the world coordinate system.

- Add an optional automatic strategic-zoom mode for the normal battlefield camera. Enable automatic behavior by default for supported playable battlefield views once accepted; preserve explicit editor top-down/angled authoring controls and FreeRoam.
- Define configurable zoom thresholds and transition band appropriate to map extent and orthographic viewport size. Exact thresholds are owner-tunable; no fixed world distance is approved. Small maps should not require zoom beyond their allowed range to reach a useful overview.
- Smoothly interpolate the current normal isometric pitch toward 90 degrees downward as the camera zooms through the band, with the same continuous movement reversed on zoom in. The existing normal angle (approximately 45 degrees, where applicable) must be restored, not overwritten. Maintain yaw/orientation and a stable screen-up basis at vertical; avoid singular LookAt up vectors or flips.
- Retain a coherent ground focus, screen-relative pan, zoom-at-cursor behavior, camera bounds, terrain/height projection and visible-map framing. Account for pitch changes when preserving cursor focus; existing zoom-only compensation may need adaptation.
- Expose one shared camera presentation state (normal, transitioning, strategic or equivalent), with a stable threshold/hysteresis for future render switches. Do not use per-object camera distance as the strategic mode trigger.
- Preserve selection, drag-box selection, picking, formation placement, movement, focus orders, deployment, minimap interaction and UI overlays. Confirm compatibility with both ground and aircraft selection where supported.
- Add debug settings for Automatic, Force Angled and Force Strategic Top-down, plus transition threshold/band tuning and a readout of current camera pitch, zoom and effective mode. Overrides are presentation settings, not authored gameplay changes.
- Keep the existing 3D scene fully rendered in this milestone. No sprite assets, icon batches, changes to effects or LOD implementation are required.

Acceptance: scroll out/in repeatedly on small and large maps, confirm smooth reversible tilt, coherent cursor focus and pan, no vertical-camera singularities, functional selection/orders, no simulation resets, and correct behavior of manual editor camera/FreeRoam modes. Record any limitations. Camera transition alone is not a claim of improved GPU performance.

### STRATEGIC-VIEW2 — Batched strategic icon and scenery presentation

**Status:** Source implemented for ground armies, aircraft, painted forests and rocks, and tower/objective batches; awaiting owner validation. Existing terrain, essential effects and reserve entry clipping remain in place.

At the strategic zoom threshold, replace the detailed 3D visual representation rather than merely drawing icons on top of it.

| Component | Strategic representation |
| --- | --- |
| Ground units | Small faction-colored geometric symbols, readable by unit type or role (circle, triangle, square, armor silhouette, etc.). |
| Aircraft | Directional aircraft symbols using actual position and heading. |
| Forests | Flat canopy silhouettes, textures or region coverage; distinguish dense and regular forest. |
| Rocks | Flat rocky terrain silhouettes based on actual painted areas. |
| Buildings and objectives | Simplified structure and objective symbols, preserving ownership and state. |
| Terrain and crossings | Readable top-down terrain, water, bridges, roads, cliffs, deployment areas and other gameplay-relevant features. |
| Combat | Optional bounded simplified tracers, impact rings and essential selection/order feedback. |
| Decorative effects | Suppress detailed shadows, debris, casings, cosmetic particles and other tiny details where safe. |

Implementation requirements:

- Keep the underlying 3D simulation and world XZ coordinates authoritative. Icons follow interpolated live unit positions, headings, faction, life state and supported selection state. Spawns, reinforcements, death, destruction and ownership changes update the corresponding visuals. Never reconstruct gameplay state from icons.
- Preserve existing visibility, fog/concealment and hidden hazard rules. Do not reveal enemies, mines or intelligence that the player could not otherwise see.
- Batch moving unit symbols using shared MultiMesh/instancing or an equivalently efficient renderer; no per-unit Control, Sprite3D, process callback or material. Reuse existing interpolation and compact unit state where practical. Static scenery should use cached chunk geometry or textures updated only when relevant map data changes.
- Suppress detailed 3D render submissions while their strategic replacements are active. Avoid merely hiding behind opaque overlays, and avoid updating inactive visual buffers or emitting unnecessary cosmetic effects. Preserve authoritative damage, navigation, targeting, physics and effect lifecycles. Restore 3D rendering from current state when returning to normal view, not from stale snapshots.
- Maintain normal selection and orders through world projection and the existing simulation identities. Do not use icon size as a collision hitbox. Use readable icon sizes and deterministic layering without hiding important objective markers.
- Keep transition stable with hysteresis. Avoid repeated allocation/rebuilds at the threshold, dual full-detail rendering indefinitely, per-frame scenery scans, or excessive overdraw from transparent quads. If a brief crossfade is used, bound its cost.
- Use the shared camera mode rather than implementing a second independent zoom controller. Intermediate low-poly LOD remains a separate optional optimization; do not require it merely to enter strategic view.
- Add debug options for Automatic strategic representation, Force 3D and Force Icons (where camera mode supports them), plus lightweight diagnostics for active render tier, icon instance counts, active scenery batches and available rendering metrics. Integrate with SHIFT+F4 where appropriate.
- Verify on identical paused and active battles at representative zoom levels and army sizes. Compare GPU utilization, FPS/frame time and available draw/primitive statistics; distinguish presentation savings from unchanged simulation costs. Do not claim measured gains unless actually measured.

Acceptance: full real-time overhead view with moving symbols and flat scenery; no expensive detailed 3D submissions for replaced objects; smooth, reversible return to current 3D battlefield; correct selection, movement, combat, reinforcements, forest destruction and visibility across transitions; no new per-entity nodes; no saved-map migration.

### STRATEGIC-VIEW3 — Strategic symbol refinement

**Status:** Completed (source implemented) — outlined screen-space symbols, stable-ID artwork and live sizing controls; awaiting owner validation (see development log).

### Delivery and sequencing

Keep SCENERY-BATCH1 scoped to adaptive forest batching. STRATEGIC-VIEW1 and STRATEGIC-VIEW2 are separate implementation passes, not requirements for completing SCENERY-BATCH1. The owner can choose their ordering relative to rock batching and intermediate LOD. Do not prematurely implement later milestones while working on an earlier one.

When each strategic milestone is requested, inspect live source, update relevant camera/rendering/gameplay HUD documentation, append one concise devlog entry, follow minimal validation, and commit/push the authorized scope to main. Exact thresholds, icon artwork and debug layout are provisional design choices; report them for owner tuning.
