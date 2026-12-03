# SCENERY-BATCH2 — Adaptive spatial rock batching

**Status:** Completed (source implemented) — awaiting owner visual and performance validation.
**Dependency:** SCENERY-BATCH1 source implementation; review its owner validation and live code first.
**Scope:** Painted rock rendering only. No changes to forest batching behavior, rock appearance, gameplay or LOD.

## 1. Objective and source context
SCENERY-BATCH1 already selects map-wide/128/64/32 world-unit forest groups from actual tree count and provides a debug override. Reuse its conventions without treating rocks as identical instances. WorldPaint.RebuildViews currently assigns one mesh from WorldPaintMeshBuilder.BuildRocks to RockPreview. BuildRocks generates irregular boulders, globally selected non-overlapping 2×2 broad boulders, loose stones and a separate contact-shadow surface. It is a static combined mesh, not a MultiMesh. The entire mesh may be submitted when its bounds intersect the camera.

Read AGENTS.md and its referenced documents, plans/Scenery/SCENERY-BATCH1.md, WORLD/WORLD_PAINT/README.md, VISUALS/authoring.md, ForestBatchSettings.cs/.tres, ForestCover.cs, WorldPaint.cs, WorldPaintMeshBuilder.cs, RockSurface.gdshader, terrain grounding, Level Editor refresh paths, BenchmarkPanel and performance capture integration. Verify the current source, including any intervening scenery changes.

## 2. Automatic batching policy
Count actual eligible painted rock cells after existing map bounds/overlap filtering, not map area or obstacle rectangles. Use separate rock settings, not the forest thresholds. Starting proposals (not benchmarked):
 
| Painted rock cells | Effective strategy |
| --- | --- |
| 0 | No active rock meshes |
| 1–500 | One map-wide group |
| 501–2,000 | 128×128 world-unit chunks |
| 2,001–6,000 | 64×64 world-unit chunks |
| Above 6,000 | 32×32 world-unit chunks |

Expose ordered configurable thresholds and a default-on adaptive master switch through a resource consistent with ForestBatchSettings. Explicit overrides win over Automatic; disabled Automatic uses legacy map-wide. Clamp to occupied extent; collapse a single populated chunk to one group; never allocate empty chunk views. Use floor-based world coordinate keys including negative coordinates and the existing paint cell size. Choose at load/rebuild, not on camera movement. Report actual generated geometry counts where cheaply available; rock cells are an initial proxy for cost, not exact boulder or triangle counts. Tune independently from forests based on profiling.

## 3. Preserve rock geometry across chunk strategies
Do not call the existing BuildRocks separately with isolated cell subsets. This would change neighbor counts, broad-boulder selection and per-cell geometry at boundaries.

- Compute the existing full-map rock layout/neighbor context once: filtered cells, globally seeded broad-anchor and covered sets, and existing deterministic per-cell decisions.
- Partition emission into populated groups by owning cell/anchor. Each ordinary rock, loose stone and its shadow is emitted exactly once. A broad boulder crossing a boundary is owned by its anchor chunk; do not split it, duplicate it or require all four cells in one chunk.
- Reuse current AddBoulder/AddLooseStones logic, terrain grounding, tint, seeded scale, outline, shadow shape and materials. Preserve same map-wide visual result at full detail under every strategy, modulo irrelevant draw ordering.
- Generate chunk-local combined meshes (rock and shadow surfaces), not per-rock nodes. Reuse the shader/material resources across chunks, keeping scene-local variation where necessary. Keep top-level/world transforms consistent with existing RockPreview.
- Use conservative geometry-derived AABBs that include broad-boulder overhang, loose stones, height and shadows; let Godot frustum-cull them. No per-rock camera tests.
- Preserve a genuine map-wide comparison path using the same geometry generator. Do not introduce a generic streaming system or convert rocks to MultiMesh merely for consistency.

## 4. Rebuild and lifecycle
Integrate rock group ownership with WorldPaint.RebuildViews, editor preview, gameplay initialization and existing Compile flow. Changes to painted rock cells, terrain heights, rock height/tint, map bounds, reload/undo/redo or relevant settings must invalidate/rebuild the appropriate visuals. First pass may rebuild all rock groups once per existing valid rebuild event: global broad-anchor selection can propagate beyond a local edit, so do not claim safe dirty-chunk updates without proving the dependency. Avoid redundant rebuilds for unrelated changes when existing interfaces allow. No repeated frame rebuilds. Remove/release old views, resources and empty groups safely; no orphan nodes or stale geometry.

Live debug strategy switching must rebuild rock visuals only from current filtered data, without invoking gameplay Compile or rebuilding water, bridges, forests, navigation or restarting a battle. If unavailable in a specific mode, document restart-only behavior. Ensure runtime and editor ownership work, including tool/editor lifecycle and scene transitions.

## 5. Gameplay isolation
RockCells, authored RockHeight, obstacle merging, collision, projectile LOS, air-height ranges, nav clearance, paint limits, water precedence and bridge rules are authoritative and unchanged. Chunk bounds are rendering bounds only. No changes to procedural generation or save formats. Do not optimize decorative undergrowth, cliffs, ruins, wrecks, water or terrain here; consider those independently after measurements.

## 6. Debug and diagnostics
Extend existing Forest Rendering/related debug UI with a separate Rock Rendering selector: Automatic, Map-wide, 128, 64, 32. Keep controls independent and session-only; settings thresholds live in a resource. Ensure Benchmark and editor/playable contexts reuse the same strategy rather than forking implementations. Reuse existing debug entry points; do not introduce a competing HUD.
 
Report requested/effective strategy, rock cell count, occupied groups, allocated mesh views/surfaces, generated triangle count if inexpensive, and rebuild time. Include cheap stats in existing SHIFT+F4 capture where supported. Distinguish allocated mesh views/surfaces from actual draw calls; do not add a full scene scan per frame.

## 7. Acceptance and owner measurement
- Zero rocks: no active rock geometry; sparse maps use original map-wide strategy.
- Populated chunks independently cull, including negative coordinate and boundary cases.
- Same seed, layout, height and tint look identical across all strategies; inspect broad boulders crossing chunk boundaries, terrain slopes and shadows.
- Painting/erase/undo/redo, reload, terrain editing and switching debug strategies work without stale or doubled geometry.
- Rock collision, LOS, air clearance, navigation and existing forest behavior unchanged.
- Compare identical sparse and dense 512×512 maps (plus larger supported maps), close/medium/full zoom, empty battle and normal battle. Record frame time, GPU utilization, FPS, draw/primitive statistics where available and rebuild time; isolate forest strategy and LOD settings. Chunking can increase CPU submission overhead when all groups are visible.
- Source review and at most one practical basic build per CodePreferences. Owner handles extended visual/FPS testing. Do not claim a measured gain without measurement.

Update relevant WORLD_PAINT and debug docs, mark plan source implemented only when appropriate, append one concise devlog entry, commit and push to main. Do not implement SCENERY-LOD1 in this pass.
