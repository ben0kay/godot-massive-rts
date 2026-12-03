# COASTLINE1 — Skeletal Roadmap

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** main  
**Planning date:** 2026-12-02  
**Status:** Deferred concept / skeletal draft — not authorized for implementation.

This is a living outline for a possible later development project. Expect several design iterations before approving any implementation. Milestone names, controls, numeric limits and technical choices below are provisional unless explicitly identified as owner requirements. Do not implement this roadmap merely because it exists.

## 1. Concept and owner requirements

Add optional coastal geography to the procedural battlefield generator, independent of existing layouts (Open Plains, River Divide, Mountain Pass, Cliffs). Retain square battlefield bounds but vary the shape of usable land.

- Zero coastal sides: landlocked (existing behavior).
- One side: coastal plains.
- Two adjacent sides: coastal corner; two opposite sides: land corridor.
- Three sides: peninsula.
- Four sides: island.
- Allow control of organic shoreline shape, bays and headlands.
- Ground units must not enter the ocean. Preserve current unit footprints, slope restrictions and legal crossings.
- The ocean surface must be level. Ordinary elevation, hills and ruggedness must never raise or lower ocean water tiles.
- Forests, rocks, terrain layers and decorative scenery must be generated only on appropriate land, not scattered into water.
- Maintain the project's mass-army performance priorities. No new per-unit coastal simulation.

## 2. Tentative generator UI

A collapsible Coastal Geography section in Liquids, independent of the layout selector. Default landlocked; disabling it preserves existing generation.

| Proposed control | Purpose |
| --- | --- |
| North / East / South / West | Select which map edges meet open sea; 0–4 sides. |
| Coastal depth | How far sea extends into the map, relative to map width (not vertical depth). |
| Shoreline irregularity | Broad, organic coastline variation. |
| Bays and headlands | Control larger inlets and projections of land. |
| Beach width / blending | Reuse appropriate natural shore appearance controls. |
| Coastal slope width | Land-side height transition towards sea level; independent of beach appearance. |

Consider seeded random side selection and True Random integration, but preserve explicit author choices by default. Show actual land/ocean/inland water shares, budget usage and any shape simplification. Exact ranges/defaults are undecided.

## 3. Shared land/water foundation

Propose a reusable, deterministic generation-time land-availability mask. Establish coastal geography before any dependent feature. Keep a distinction between pre-inland-water land area, final dry land, and feature-specific eligible land. Do not duplicate water/land logic in every new generator.

Proposed generation order:
1. Select map layout and coastline mask; reserve valid deployment/fortress land and required approaches.
2. Resolve inland rivers, lakes and explicit cliff placements against coastal geography. Allow river mouths where appropriate; keep all masks consistent.
3. Generate land elevation, flatness, ruggedness and plateaus, and shape coastal transitions. Existing inland-water behavior remains separate unless explicitly revised.
4. Place rocks, forests, habitat-dependent scenery, visual terrain layers and future landmarks within their eligible masks.
5. Finalize terrain and compile/validate movement blockers, bridge openings and land slope restrictions. Preview and saved map must agree with the final accepted masks.

Ocean water uses one horizontal sea level (provisional zero baseline); a flat recessed seabed or equivalent inexpensive representation prevents underlying terrain from protruding. Blend dry land toward sea level at the shoreline. Handle negative land relief and shared heightfield triangles so no unintentional flooded dry tiles or visible dry holes occur. Exclude redundant underwater slope blockers while preserving real land-edge slopes and footprint clearance. Exact sea-level and seam implementation require later design.

### Coverage and exclusions

On coastal maps, propose land-relative rather than whole-square coverage targets: flatness and inland liquid targets reference the appropriate available land before their own pass; forest coverage references remaining dry land, with dense forest still a share of woodland. Retain the existing density semantics of decorative props, rock formation counts, woodland clearings and scattered trees; scale or constrain their eligibility by land, not budget alone. Document denominators clearly and report achieved coverage when competing features reduce it.

All regular/dense woodland, forest floor, trees, grass, ferns, shrubs, fallen logs, small stones, rock cores/fringe/isolated rocks, composition overlays, snow, and habitat sampling must respect ocean exclusion. Future marsh, roads, ruins, resources, vents and landmarks should use the same eligibility contract. Beach-specific vegetation/rocks are optional later additions, not required. No change to landlocked slider semantics.

## 4. Performance and navigation guardrails

- Initial candidate approach: reuse authoritative water occupancy and existing exact obstacle compiler. Generate coherent bounded coastline profiles with adaptive simplification when budgets are threatened. Never silently drop collision cells; accepted geometry and movement must correspond. Reserve capacity for inland water, rocks and bridges.
- Large water areas can be expensive even if merged into a few rectangles. Current shared rock/water cell capacity and exact rectangle limits must be re-audited before implementation, especially for island maps; do not assume a cap increase is safe or required. Report infeasible requests instead of silently accepting them.
- Current `PaintedWaterMesh.Build` subdivides every painted cell into eight triangles, making it a poor default for very large oceans. Use inexpensive large flat mesh sections for the ocean interior, finer geometry/shore-distance information only near accepted coastlines, and existing GPU water/lighting materials. Keep optional sea beyond map bounds visual-only and distinguish map edge from navigable land.
- Build masks and geometry during generation/load, cache shared data where justified, and reuse existing runtime obstacle fields. No per-unit coastline checks, individual nodes, fluid physics or unnecessary per-frame rebuilding.
- Preserve exact ground collision, slope profiles, projectile/aircraft behavior, building and deployment restrictions, and existing shared route scheduling. Validate legal route connectivity for intended scenarios rather than requiring every unit tier to reach every location.
- Avoid detailed terrain/scenery below the ocean; do not create needless new slope rectangles on already blocked sea interior. Preserve shared grounding and rendering contracts near the shoreline.
- Future BAR-inspired terrain grid/hierarchical navigation may improve scalability. This concept may be viable before that refactor if existing budgets suffice; re-evaluate at approval time. Do not implement navigation refactors as part of this draft.

## 5. Tentative milestones (all deferred)

| Milestone | Scope | Status |
| --- | --- | --- |
| COASTLINE1A — Geography and land-mask foundation | Seeded 0–4 coastal edges, controls, mask/coverage contracts, protected land, budget-aware exact water collision and land-only elevation integration. Validate candidate masks before allowing coastal play. | Deferred |
| COASTLINE1B — Flat sea and optimized rendering | Shared level ocean, coastal transitions, efficient interior mesh, detailed shoreline and existing lighting/shaders; optional visual extension. Optimize before enabling large coastal maps. | Deferred |
| COASTLINE1C — Generator and authoring integration | Complete river/lake, cliff, forest, rock, scenery, habitat, deployment, preview/review, save/load and navigation integration; expose measured diagnostics. | Deferred |

The land mask/exclusions and legal terrain/collision are foundational invariants, not cosmetic tasks to postpone until 1C. Phase boundaries are provisional; keep any incomplete feature gated off until safe, playable and compatible. Each milestone requires separate owner authorization. No implementation order or delivery date is committed.

## 6. Future decisions and acceptance

Open questions for later iterations: coastal depth range, minimum usable land/corridor width, island shapes and detached islets, beach versus cliff transitions, handling river mouths and negative relief, water/rock allocation, mesh chunk size, ocean extension, coastal habitat types, coverage denominators and whether the future navigation backend should come first. No boats, amphibious units, tides, naval warfare or fluid physics in initial scope.

Before implementation, read AGENTS.md and mandatory root docs in full, terrain/scenery/lighting authoring standards and the latest relevant source. Starting anchors:
- `UI/Editor/LevelEditor.Procedural.cs`, `WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs`
- `WORLD/WORLD_PAINT/WorldPaint.cs`, `WorldPaintData.cs`, `PaintedWaterMesh.cs` (same folder)
- `WORLD/TERRAIN/AUTHORING/CommandTerrain.cs`, `NaturalLakeBasins.cs`
- `WORLD/OBSTACLES/ObstacleCellCompiler.cs`, `WORLD/TERRAIN/SHARED/NaturalSlopeOccupancy.cs`, `NaturalSlopeMovement.cs` (same folder)
- [Terrain/liquid roadmap](TERRAIN-CATALOG-AND-LIQUID-ROADMAP.md), [Navigation/natural terrain roadmap](../Navigation/NAV-AND-NATURAL-TERRAIN-ROADMAP.md), [NAV-TERRAIN1](../Navigation/NAV-TERRAIN1.md) and [NAV-RESPONSIVENESS1](../Navigation/NAV-RESPONSIVENESS1.md).

Recheck actual source and current roadmap statuses when resuming. Suggested owner acceptance: deterministic 256/512/1024 maps with each edge configuration, low/high relief and irregularity, river mouths, inland lakes, forests/scenery, legal deployment, narrow/wide corridors and mixed ground units. Confirm water remains horizontal, no land scenery underwater, no ground units enter ocean, bridges remain correct, landlocked generation and old saves remain unchanged, Preview/Back/Finalize and save/reopen match. Measure water triangle count, compile/load time, obstacle counts, memory and FPS against comparable baselines. Follow minimal validation policy and report actual results only.

**This file is a proposal, not a task to execute.**
