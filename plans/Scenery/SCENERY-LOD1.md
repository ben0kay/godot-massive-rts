# SCENERY-LOD1 — Automatic zoom-dependent tree and rock rendering

**Status:** Completed (source implemented) — awaiting owner visual and performance validation.
**Dependencies:** SCENERY-BATCH1; SCENERY-BATCH2 recommended first for shared rock chunk ownership.
**Scope:** Painted regular/dense forest and painted rock visual LOD. No unit LOD, terrain mesh simplification, camera tilt changes or strategic icon mode.

## 1. Objective
Adaptive batching removes off-camera submission cost. LOD reduces visible geometry and shading cost, especially when thousands of trees and rocks occupy only a few pixels at full zoom. Keep the original close-up appearance and all gameplay unchanged. Reuse existing deterministic layout and chunk ownership. Use a single reversible presentation pipeline, not separate scenes or altered paint data.

Read AGENTS.md and mandatory documents, plans/Scenery/SCENERY-BATCH1.md (including strategic view), plans/Scenery/SCENERY-BATCH2.md, WORLD/WORLD_PAINT/README.md, ForestCover.cs, ForestFloor.cs, ForestCrushing.cs, ForestTree.gdshader, WorldPaint.cs, WorldPaintMeshBuilder.cs, RockSurface.gdshader, ForestBatchSettings, VISUALS/authoring.md, IsometricCamera.cs, current winter appearance/material path, debug/perf and editor/playable initialization. Inspect live state before editing.

## 2. Visual tiers
| Tier | Trees | Rocks |
| --- | --- | --- |
| LOD0 — Full | Current trunks, multi-whorl crowns, fake shadows, canopy opacity, sway/fall, climate materials | Current faceted boulders, broad rocks, loose stones, shadows |
| LOD1 — Simplified 3D | One low-poly crown/cone or compact pine silhouette; trunk integrated where practical; omit separate small shadows | Low-sided simplified faceted boulders preserving major shape and ground contact; omit loose stones and individual shadows |
| LOD2 — Flat impostor | Batched textured/cutout quads or similarly cheap flat tree silhouettes with ground anchor, tint and appropriate climate variant | Flat rock silhouettes or cached ground-conforming patch/coverage geometry; preserve readable rock footprint |

At LOD0 use the existing resources without visual regressions. LOD1/2 asset creation should use original procedural/simple artwork matching the game, shared meshes and materials. For LOD2 angled views, use upright/camera-facing or crossed quads only where appropriate; maintain stable ground anchors during yaw/pitch changes. Avoid expensive layered transparency (alpha cutout/opaque geometry where feasible), and do not add full-detail shadows back to the simplified paths. Flat representations must remain recognizable and not disappear on steep terrain or at camera angles. If a chosen impostor is costlier than a few triangles on measured hardware, prefer simpler silhouettes. No new per-object nodes, lights or materials.

Strategic-view integration: LOD2 supports far angled 3D views without requiring automatic overhead camera. When STRATEGIC-VIEW2 is later implemented, reuse flat data/assets where suitable, but its top-down region representation may be different. Do not use upright quads viewed edge-on at vertical pitch; provide a ground-plane representation or deliberate full/simplified fallback for existing manual TopDown mode. Do not implement camera tilt, strategic unit icons or tactical map UI here.

## 3. Orthographic LOD policy
Choose tiers from projected screen size, not raw camera distance. For a normal orthographic camera with height-preserving projection, pixels per world unit is viewport height / current smoothed Camera3D.Size; account for KeepAspect/viewport dimensions if width-preserving, and camera tilt/vertical footprint where relevant. Use representative tree/rock sizes cached at rebuild; no per-object projection/raycast. Derive separate effective tree and rock tiers from the shared camera scale. Start with reference-size thresholds (provisional):
- Tree/rock reference silhouette ≥16 px: LOD0.
- 6–16 px: LOD1.
- Below 6 px: LOD2.
- Hysteresis: e.g. downgrade below 16/6, upgrade above 19/7.5 pixels; large zoom jumps may skip intermediate tier. Apply independently per scenery category. Thresholds and reference sizes are tunable; actual values depend on visuals and viewport.
 
Use category-wide tiers initially, preserving existing geographical chunks for culling. Orthographic scale is uniform, so per-tree/per-chunk distance classification is unnecessary. Do not rebatch/reseed objects on zoom. Cache the last camera scale/mode and effective tiers; only switch when thresholds cross, relevant viewport/projection changes, or a debug override changes. A small cooldown may supplement hysteresis, not replace it. Update on actual smoothed zoom, not target zoom.

For FreeRoam/perspective, default to full detail unless a valid separate projected-size policy is explicitly implemented and validated; never apply the orthographic formula blindly. Handle no camera, resize, camera replacement and explicit editor plan view without glitches. No new camera controller.

## 4. Shared renderer integration and memory
- Keep the stable tree IDs/TreeSlot and rock layout context independent of active LOD. Reuse existing chunk grouping; build only required visual assets, cache shared resources and lazily allocate/cap alternative buffers as appropriate. Do not retain three full copies of every chunk by default without measuring memory trade-offs.
- Prefer mesh swaps/shared compatible instance buffers where safe. Where LOD requires different batches or static meshes, create once or lazily at transition and reuse under bounded lifecycle; no per-frame allocations, geometry rebuilds or resource loads.
- Only active tiers submit geometry. Disable inactive views and avoid writing inactive render buffers or producing invisible purely cosmetic effects. Do not merely draw simplified assets on top of detailed geometry. Prefer a clean switch with hysteresis over costly dual-render crossfades.
- Preserve current batching strategy/debug remaps, deterministic positions, colors, size, yaw, broad rock ownership and terrain grounding. Ensure conservative bounds for every tier.
- ForestFloor remains the existing terrain layer, separate from tree mesh LOD. Do not remove it or change its gameplay/paint meaning. Preserve current winter forest-floor shader. Any later simplification of floor geometry is separate.

## 5. Forest state, winter and dynamic effects
WINTER1 already uses climate-selected snow caps via mesh UVs/shared crown shader and scene-local winter floor material. All applicable tree tiers must retain recognizable snowy vs temperate appearance; use shared climate material/texture variants and preserve seeded tint. Do not change climate selection, weather, authored snow coverage or existing rock coloration.
 
Keep authoritative tree identity, dense/regular masks, crushing/removal and forest-floor dirty-region updates running regardless of view tier. Existing canopy fading for troop readability must remain correct in full tier and be meaningfully represented in simplified tiers (e.g. supported opacity/cutout or cheap hide/fade policy). Do not expose concealed units. Lower tiers may omit sway/falling leaf particles and detailed falling animation as purely cosmetic optimizations, but trees must disappear when destroyed; restore current surviving/falling poses and canopy state when returning to LOD0 without resurrecting trees or resetting active destruction. Inspect existing falling lifecycle before gating any work; keep state required by future full detail separate from expensive cosmetic updates. Rock visual LOD never changes obstacle height, density or geometry used for gameplay.

## 6. Debug settings
Extend existing scenery debug panel with independent Tree LOD and Rock LOD controls: Automatic (default once implemented), Force Full 3D, Force Simplified 3D, Force Flat. Include a master Enable Adaptive Scenery LOD switch; automatic off selects full, explicit comparison overrides remain clearly labeled. Configurable enter/exit thresholds and reference sizes in shared resource; no authored level changes. Runtime switches must be reversible and independent of forest/rock batching selectors.

Display current orthographic scale, estimated representative pixel size per category, effective tiers, active batch/view/instance counts, transition count and last transition cost if cheap. Include effective tiers/strategies in SHIFT+F4 diagnostics. Only report real submitted draw metrics from existing instrumentation, not guessed counts. Avoid extra hot-loop diagnostics.

## 7. Performance guardrails
No per-tree or per-rock processing nodes, full scenery scans per frame, repeated chunk rebuild on camera movement, per-object camera queries, shader/material duplication, unbounded texture/mesh caches, simulation tick changes, or gameplay mask changes. Preserve existing authoring saves, navigation, LOS, projectile interception, terrain penalties, forest destruction and other gameplay. Rebuild alternative representations only when their underlying data changes; release on scene exit. Keep the implementation focused, not a universal LOD framework.

## 8. Acceptance and owner tests
- Full detail visually matches current game at close zoom, including winter pine caps, forest floor, shadows and existing geometry.
- Medium zoom simplifies both scenery types; extreme zoom uses recognizable cheap flat representations; no blank scenery, popping due to threshold jitter or edge-on disappearing trees in plan view.
- Zoom in/out, rotate, pan, resize, switch camera modes and force tiers; no continuous rebuilds or duplicate active render tiers.
- On identical seeded maps, tree counts/positions, rock footprint, obstacle rules, forest clearing and concealment remain unchanged. Destroy trees while simplified, zoom in, verify correct surviving trees/fading and floor updates. Edit scenery and terrain, undo/reload, retry battle.
- Compare same map, camera zoom, climate, viewport and FPS/VSync settings in Automatic vs Force Full, independently of batching. Test empty 512×512 scenery maps and populated battles, plus smaller sparse maps. Record actual frame time, GPU utilization, available render primitives/draw stats, transition spikes, memory where available. No guarantees; transparent impostors can increase fill cost, and small maps may see little benefit.
- Owner chooses final thresholds after visual/performance validation. Follow minimal validation policy; source review and at most one practical basic build.

Update relevant scenery, visuals, camera/debug documentation and devlog. Mark status accurately, commit/push to main. No UNIT-LOD or STRATEGIC-VIEW implementation in this pass.
