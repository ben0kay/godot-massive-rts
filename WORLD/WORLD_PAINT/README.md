# WORLDPAINT1

Open `UI/Editor/GameEditor.tscn` in Godot .NET and press F6. Choose **Level Editor**, open a map, then select **Paint rocks**, **Paint water**, or **Paint forest**. Use **Erase** or Ctrl+Z to remove paint and save the map to keep your changes. The `WorldPaint` node’s **Data** resource remains available in the Inspector for appearance settings.

Each cell is 2 × 2 world units and aligns to the build grid. Preview and gameplay meshes sample terrain separately. Rock prevents movement and construction and provides solid cover. Water prevents movement and construction and leaves shots and sight clear. Water follows terrain slopes. The painted cell footprint defines the shoreline.

The level owns a paint resource containing its cells and appearance. Meshes are generated on load and in the editor. For another command level, add a level-owned Node3D named `WorldPaint` with the `WorldPaint.cs` script. The first stroke creates its embedded data. Manual Command Walls remain under `Obstacles`.

The painter accepts up to 16,384 in-bounds rock and water cells combined. The shared exact rectangle authoring limit defaults to 192 and applies before and after bridge openings. Tune **Terrain Navigation → Exact Terrain Rectangle Limit** (128–256) in `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`. Painting, generation and save validation share this limit. A stroke that exceeds it is reverted. Out-of-bounds cells after a map resize are retained in the scene and skipped until they fit again.

Saved layouts load with exact collision up to the 256-rectangle hard ceiling, even if the authoring setting has since been lowered. Maps that exceed 128 rectangles before or after opening the bridges automatically use bounded routing. The [navigation guide](../../GAMEPLAY/NAVIGATION/README.md#nav-terrain1c) describes the diagnostics.

`CommandBuildings` composes painted footprints with existing obstacles and updates the movement and cover fields when structure footprints change. The two fields share one instance on maps without painted water. Painted rock tops set terrain-relative shell impact bounds per footprint. On steep terrain those bounds conservatively enclose the rock mesh.

## Rock formations

**Paint rocks** builds irregular faceted boulder clusters with chipped caps. A seeded selection of non-overlapping 2×2 painted patches places large off-center boulders at irregular anchors rather than an even grid; other cells contain varied individual rocks or smaller satellite fragments. Rotated elongated footprints, asymmetric shoulders and offset crowns vary the silhouette, with small scattered rubble around the bases. Geometry stays within its painted cell or occupied 2×2 patch and resamples terrain at its actual position. Reopening unchanged paint reproduces the same formation; adding or removing nearby paint can reselect broad boulder anchors. The existing combined meshes and projected contact shadows are retained.

The full painted footprint remains impassable. Existing rock paint automatically uses the new mesh, and **WorldPaint → Data → Rock Height / Rock Color** still control the formation's scale and palette.

## WATER2 appearance

Select **WorldPaint → Data → Water appearance**. Adjust the surface, deep-water and shoreline colours, the width and height of the visible bank, and the ripple strength and speed. Setting ripple strength to zero gives still water. Paint strokes and Undo/Redo retain the appearance settings.

The opaque water surface follows the terrain below a raised steel rim. Exposed edges have beveled caps and inward-facing retaining walls with cyan emissive strips. The shader adds animated caustics and a soft cyan reflection near the rim. The shoreline stays inside the painted footprint used for movement and construction.

**WATER-SHORE1:** WorldPaintData.BankStyle defaults to Industrial (legacy maps unchanged). NaturalSandy omits the retaining rim and cyan rim reflection and uses one terrain-following sand surface with shared soil detail and baked battlefield exposure. NaturalShoreWidth (0–6 units, default 3) controls the land-side band; NaturalShoreBlend (0–1, default .65) controls the outward fade. Generated maps choose Natural Sandy by default; select Industrial walls to restore the original appearance. Both rivers and lakes use the saved map-wide style. The sand is visual-only, clipped to map land and rock exclusions, and uses the original water footprint before bridge openings. No terrain excavation or water navigation changes. The generator preview approximates the sand band; review shows the actual material.

## Forest

Choose **Paint forest** in the in-game Level Editor. Forests share the paint grid with rock and water and are stored as level-local cells. Adjacent cells share an outline with no internal seams. Trees have a deterministic mix of heights and widths, individually rotated and slightly elliptical crowns, varied crown heights, and irregular staggered branch tiers. Regular and dense pines use an 11% larger horizontal visual scale and a 50% taller baseline, with restrained deterministic height and cool/warm green variation. The shared low-poly mesh and instance batches are retained; heavy-unit sway is converted to the rotated crown's local axes. Canopy fading preserves the per-tree green tint and includes nearby overhanging crowns without changing forest paint membership. Each tree's visual centre is also offset up to 0.3 world units on X and Z from its painted cell centre, using a stable per-cell hash; this makes groves less grid-aligned without changing painted forest boundaries or gameplay effects. Trunks and crowns share the same offset and resample the terrain at their actual visual positions. They are instanced scenery with no physics colliders.

Ranged ground units standing in forest have 65% of their usual maximum attack range, including Dreadnaught turrets. Forest movement penalties apply separately. Forest does not block movement, line of sight or projectiles. A tree becomes translucent while a live unit's ground position is inside its canopy footprint. The check follows the individual tree’s offset and size.

## Ruins and rubble

`WorldPaintData.RubbleCells` stores neutral small rubble, heavy rubble and structural ruins. Heavy rubble defaults to 75% ground speed. The strongest applicable forest, marsh or rubble slowdown is used. Structural ruins are static movement and sight blockers with configurable footprint width and height. The shared wreck mesh is instanced as a static batch, with stable rotation and scale variation. The editor supports up to 48 structural ruins per map.

## Roads

Road cells share the world-paint grid and reuse the terrain-following floor batch with a dark pavement material. Set `WorldPaintData.RoadSpeedBonus` to tune the default 20% speed bonus. Both factions benefit. The road multiplier applies after terrain slowdowns, and repeated paint does not accumulate. Navigation and aircraft use their existing behavior.

### Decorative undergrowth

`UndergrowthCells` stores one compact preset, density and scale stamp per cell.
The layer uses deterministic clustered placement and shared, opaque low-poly
meshes. Each 16×16-cell chunk batches its shapes into MultiMeshes with shadows
off. Brush previews regenerate affected batches and reuse unchanged chunks.
Terrain surface changes reseat the plants, while cliff edges, incompatible
paint and building footprints suppress them. Shrinking a map hides out-of-bounds
cells while retaining their paint data. An absent layer loads empty. The layer
has no collision or combat effects.

## Dense Forest

Choose **Dense Forest** in the Terrain palette. Paint with the brush or rectangle fill. Each dense cell stores one flag and renders four tightly spaced, deterministic trees in the existing batches. The dense layer uses separate, merged Tier 2+ movement blockers and keeps light-unit concealment and melee rules separate from ordinary forest.

### FOREST1 — Dense forest sight

Dense forest cells reuse the merged forest rectangles in the ranged sight field. Ground-level direct shots and beams are blocked through or into dense forest for every tier. Tier 2+ movement remains blocked, while lighter units retain their existing traversal and speed rules. Ranged weapons cannot fire from inside dense forest. Melee and indirect flight retain their own cover rules, and indirect acquisition still respects concealment.

### FOREST-CRUSH1 and FOREST-CRUSH2

Configure **Forest Destruction** in `GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`. Settings take effect when a battle initializes.

| Setting | Default | Behavior |
| --- | --- | --- |
| `EnableForestCrushing` | On | Master switch for both forest types. |
| `MinimumForestCrushTier` | 4.0 | Minimum tier to crush regular forest. |
| `EnableDenseForestCrushing` | Off | Tier 2 and above still collide with dense forest while off. Dense contact checks and blocker refreshes are bypassed. |
| `MinimumDenseForestCrushTier` | 7.0 | With both switches on, this tier and above can enter and crush dense forest. Tiers from 2 up to the threshold remain blocked. Units below Tier 2 retain their usual movement. |

Actual ground movement sweeps the unit footprint across local cells. Crush contacts are deduplicated and processed in order, at two cells per simulation tick by default. Trunks and crowns fall together approximately in the direction of travel, with a stable per-tree heading variation of up to ±5 degrees and faster units producing shorter falls. The heading variation is visual only and does not change clearing or navigation. Fallen trees are temporary scenery. Visual capacity has no effect on gameplay clearing.

Cleared cells lose their forest penalties and concealment. Floor chunks and minimap pixels refresh in batches. Dense changes also refresh exit data and regenerate the exact remaining dense movement and sight rectangles. Route graphs are deferred to existing route requests. When remaining dense collision becomes highly fragmented, the graph samples a bounded subset of dense obstacle corners while collision and sight keep the exact coverage. Existing terrain and other obstacles retain their own rules.

The shared code runs in tactical battles, editor battle playtests and Fortress Defense. A fresh battle restores authored forest. Benchmark CPU diagnostics show pending and cleared cells, current falling and fallen trees, and refresh counts.

### Adaptive forest batching (SCENERY-BATCH1)

The shared forest renderer counts generated trees, including four per dense cell, on forest rebuild. Automatic uses one map-wide group through 1,000 trees, 128-unit chunks through 5,000, 64-unit chunks through 15,000 and 32-unit chunks above that. Only populated groups allocate trunk, crown and shadow MultiMeshes. A forest contained in one chunk uses one map-wide group. Godot culls groups using bounds that include elevation, sway, falling trees and ground shadows.

Tune the thresholds and the default-on `EnableAdaptiveForestBatching` switch in `ForestBatchSettings.tres` before loading the map. Automatic with the switch off uses map-wide tree batches. The **Forest Rendering** debug selector provides a session-only override and remaps the current render instances once, retaining crushed trees, falling poses and canopy effects. Large forests reuse the existing floor chunks, which sample the whole forest for matching edges. Debug tree comparisons leave the floor layout fixed.

**WINTER1 forest appearance:** The map's saved winter terrain style selects snow caps on each existing pine whorl through mesh UVs and a shared crown shader, and winter forest-floor shading through a scene-local material shared by floor chunks. Existing instance data, batching, sway, opacity, crushing, cell layout and navigation are unchanged. No additional mesh surfaces or tree instances. Snow coverage affects ground/floor; snowy crowns remain climate-selected. Rocks, water, marsh and roads retain their existing appearance.

### Rock batching and scenery LOD

`RockBatchSettings.tres` controls automatic rock batching. The default selects one mesh group through 500 eligible cells, then 128-unit chunks through 2,000, 64-unit chunks through 6,000, and 32-unit chunks above that. Broad boulders stay with their anchor group and still use the complete map layout. Rock batching overrides rebuild only rock visuals.

`SceneryLodSettings.tres` enables adaptive LOD by default and sets the representative sizes and hysteresis thresholds. The active orthographic camera selects the tree and rock tiers independently. Trees share the same crown instance buffers across all tiers. Simplified crowns and flat crossed silhouettes use the same climate material and snow-cap UVs as full-detail trees. Near overhead, trees use simplified 3D in place of the flat tier. Rock groups lazily build and retain the tiers visited until the next rebuild. Flat rocks follow the terrain, and the forest floor continues to use its own terrain-following mesh.

Use **Rock Rendering** and **Scenery LOD** under Benchmark **Rendering** or Test Clash **DEBUG → Rendering & Effects**. The LOD switch controls Automatic for both features, and the force options are independent. **Shift+F4** captures the effective tiers, projected sizes, mesh allocation and transition times alongside the existing performance counters.

### Tree appearance variants

Procedural Forest settings include dead-tree and snow-covered-tree percentages. Fractions are saved in WorldPaintData; old maps retain climate-selected snow and no dead trees. Two bare silhouettes and two snowy pine silhouettes share variant-specific meshes, with populated spatial batches only. Dead trees retain forest gameplay, fading and crushing but omit leaf bursts and foliage sway. Set `MaxTreeLeanDegrees` (default 3, range 0–3) in `ForestBatchSettings.tres` before loading a map. Lean is seeded about the ground pivot and is purely visual. Bare branches use simplified geometry at distant tiers.

### Forest families and oak foliage

`DefaultForestFamily` selects the default species and `ForestFamilies` stores
explicit cell overrides. Forest density remains in the existing regular and
dense cell arrays. Procedural dead-tree selection applies only to unmarked
cells. Oak crown colours use `OakAutumnCoverage`, `OakAutumnProgression` and
`OakColourVariation` as normalized values. Crown and branch materials are
shared across foliage colours. Full-detail oak foliage has irregular faceted
clusters with baked tonal variation multiplied by the existing seasonal tint;
other oak tiers retain their original geometry. Ordinary living pines add a
small deterministic ±4% brightness shift without changing their crown mesh. See the [scenery catalog](../SCENERY/README.md)
for registration and render integration.

### Terrain paint lighting

Forest litter, road and marsh overlays use baked battlefield exposure with
their existing overlay masks and depth behavior. Painted water uses the
shared half-vector lobe with its exponent of 48 and light-facing weight.
The 0.16–1.35 glint gain still tracks darkness. Keep the reflected sky and
shore color on their existing single exposure path.

### Terrain navigation diagnostics

Procedural preview shows generated rock, water and dense forest cells. In a running Test Clash or level battle, press **Shift+F4** and paste the report to compare authored cells, exact rock/water rectangles before and after bridge openings, and the live movement field. See the [navigation audit](../../GAMEPLAY/NAVIGATION/README.md#nav-terrain1a) for limits and graph measurements.

## SCATTERED-TREES1

Optional procedural scattered trees are separate saved `WorldPaintData.ScatteredTreeCells` stamps, sharing tree batches/LODs and heavy-unit crushing but not forest floor, gameplay membership, or canopy occupancy scans. Decorative falls share the existing crushing budget but do not request terrain, floor or navigation refreshes. See [Scenery authoring](../SCENERY/SCENERY_AUTHORING.md#scattered-trees-scattered-trees1) for settings and validation. Source implemented; awaiting owner validation.

## MARSH-VISUAL1 — Saturated ground

The registered `marsh` overlay now resolves `WORLD/WORLD_PAINT/MarshSurface.tres` through PaintedTerrainProfiles.MarshAppearance. The dedicated shader uses two isotropic world-space noise scales for stationary irregular puddles, muted mud/moss/shallow/deep pigments, the existing shared mipmapped ground_detail texture (bound at material creation), and small directional wet glints via the shared battlefield highlight helper. Baked battlefield exposure is applied once; no screen/depth texture or reflection camera. Tune the material resource's mud/moss/pool colours, pool_scale (.22), pool_threshold (.54; higher = less water), moss_strength (.55), edge_width (.43 cell), corner_rounding (.37), edge_irregularity (.55), ripple_strength (.018), ripple_speed (.20), wet_glint (.055; zero disables glint). Puddles are shading, not separate liquid geometry. Reopen/rebuild maps to pick up authoring changes. The shared organic floor mesh uses the existing eight triangles per cell and UV boundary mask, with no perimeter distance calculation in surrounded cells. Forest uses the same extracted boundary helper with unchanged parameters; road remains legacy. Marsh retains height offset .028 and effective render priority -12 (before weather/mist), no new mesh views or gameplay work. Existing MarshCells, speed curve, depression, saves and navigation unchanged. Existing maps intentionally receive the new appearance. Owner checks: grass/earth, near/far, day/night, fog, sloped edges, adjacency to road/forest/water and save/reopen. Source implemented; shader import and visual acceptance pending.

## Recessed natural lakes (LIQUID-BASIN1A/B)

In the Level Editor, select the Water tool, choose Natural Sandy bank, then enable **Recess natural lakes** and set **Lake depth** (0.5–4 world units, default 1.5). The setting is saved with world paint and defaults off. Broad connected bodies with a native-grid interior and at most three world units of existing relief derive a level 0.15 units below their lowest affected original terrain sample. The bed is shallower beside the unmodified banks. Bodies touching bridges, cliffs, trenches, authored deployment cells or protected fortress locations keep the terrain-following water path. Narrow bodies also keep that path. The existing paint mask remains the movement blocker.

The 3D editor, saved map and tactical battle rebuild the same basin from the authored heightfield and paint. The procedural generator continues to produce terrain-following water by default. Existing shore-distance shading is used for both modes. Owner checks include an opt-in broad pond, narrow channels, a bridge, undo and reopen, and movement around the shoreline with slope navigation enabled.

### Scenery budget evaluation

The resources default to the evaluation ceilings below. Adjust individual limits in the Inspector or the corresponding resource, then reopen the editor or battle so the shared settings are loaded again.

| Resource | Setting | Default | Maximum |
| --- | --- | ---: | ---: |
| `ForestBatchSettings.tres` | Maximum Forest Cells (regular and dense combined) | 262,144 | 262,144 |
| `ForestBatchSettings.tres` | Maximum Scattered Trees | 4,096 | 4,096 |
| `SceneryLodSettings.tres` | Ground Vegetation Instance Limit | 32,768 | 32,768 |
| `SceneryLodSettings.tres` | Shrub Instance Limit | 16,384 | 16,384 |
| `SceneryLodSettings.tres` | Small Stone Instance Limit | 16,384 | 16,384 |
| `SceneryLodSettings.tres` | Fallen Wood Instance Limit | 4,096 | 4,096 |

The Forests tab shows the maximum coverage allowed by the configured cell budget and selected map size. Eligible land and clearing rules can reduce the realized coverage. A 1024 map at 38% coverage needs approximately 99,615 cells. The forest authoring limit does not discard saved coverage when lowered. Scattered tree and decorative instance limits still control both placement and visibility. Dense forest retains its independent exact obstacle limit. The maxima are available for evaluation, with no measured performance target at those counts.

With **Recess natural lakes** active, the sandy band is capped at one world unit. A candidate with disconnected submerged centers or an exposed lobe beyond the first bank ring keeps terrain-following water across its full painted footprint.

Recessed water colour uses vertical distance between its surface and the compiled bed. Terrain-following water keeps shore-distance colouring. The Water tool reports both body counts when recessing is enabled. Lake depth applies to accepted recessed bodies.
