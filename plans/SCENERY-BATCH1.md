# SCENERY-BATCH1 — Automatic Adaptive Forest Batching

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Status:** Planned — execute only when the owner requests implementation.  
**Priority:** Rendering performance on large battlefields.

## 1. Objective

Improve forest rendering efficiency on large maps by dynamically selecting an appropriate geographical batching strategy based on the actual number of trees.

Preserve the existing benefits of MultiMesh rendering while allowing Godot to cull off-screen forest regions independently.

This is a rendering architecture optimization, not a reduction in graphical quality or forest gameplay complexity.

## 2. Mandatory reading

Read [AGENTS.md](../AGENTS.md) and all mandatory referenced documents.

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

Record the future SCENERY-BATCH2, SCENERY-LOD1 and UNIT-LOD1 milestones as planned, not authorized for implementation.

Append SCENERY-BATCH1 to devlog.md upon implementation.

Follow CodePreferences.md and the minimal validation policy.

Commit and push to main.

## Future rendering roadmap — planned, separate authorization

| Milestone | Scope |
| --- | --- |
| SCENERY-BATCH1 | Adaptive forest batching and debug comparisons (this plan). |
| SCENERY-BATCH2 | Apply adaptive spatial batching principles to rocks and other static scenery. Preserve deterministic broad boulders, scattered stones, terrain grounding and gameplay footprints. |
| SCENERY-LOD1 | Trees and rocks: existing full 3D geometry, simplified low-poly geometry, then flat billboard/impostor representations at extreme zoom. Use projected screen size for the orthographic camera; preserve all gameplay masks and collisions. |
| UNIT-LOD1 | Simplified unit meshes and eventually flat faction-colored silhouettes at extreme zoom; reduce small cosmetic details without changing simulation, targeting, collision or unit counts. |

Adaptive batching reduces unnecessary off-screen submissions; LOD reduces visible geometry complexity. Measure each milestone independently. No performance gains are guaranteed until profiled on representative maps.
