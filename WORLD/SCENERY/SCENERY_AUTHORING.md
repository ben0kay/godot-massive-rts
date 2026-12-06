# Scenery authoring standard

For any new or materially changed battlefield material, follow the [Lighting and Material Authoring Standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md). Reuse its existing finish, shared math and provider/cache path; preserve colour/data lanes, emission and LOD behavior. Do not introduce asset-specific nighttime brightness compensation.

Read the closest live provider before adding or materially changing scenery. Pine is
the legacy woodland reference. Oak (`OakTreeMesh`) is the registered crown and
seasonal-palette reference.

## Register scenery

Add a unique stable string ID, name, description, category and compatible placement
to `SceneryCatalog`. Keep existing IDs and legacy tree indices stable. Set
`Climates` to the supported climate tags, or use `Unrestricted` when compatibility
is intentionally broad. Manual paint tools work independently of climate.

| Placement | Editor and gameplay | Mesh tiers |
| --- | --- | --- |
| ForestCell | A brush label enables ordinary and dense painting. Forest cells participate in existing woodland mechanics. | Full, simplified, distant, overhead |
| RockCell | Existing obstacle paint and outcrop provider. | Full, simplified, distant |
| UndergrowthCell | Decorative paint with an existing preset value. | Full preview |
| DecorativeCell | Individual decorative ground vegetation. | Full mesh near and mid, hidden far and in strategic view |

New rock shapes or ground layers need compatible placement support before they
can become functional brushes. The existing providers own their battlefield
geometry. Do not use a forest cell for purely decorative vegetation.

## Level Editor palette

In the bottom placement palette, open **Scenery**. A supported `ForestCell`
or `RockCell` entry with a `Brush` label gets a card automatically. The label
names the card, and the thumbnail uses the registered full-detail meshes.
Tree cards use the shared trunk, crown, proportions and foliage palette,
so a new tree needs no separate icon asset or palette code.

**Dense Forest**, **Undergrowth** and **Destroyed Building** have their own
tool cards. Choose a dense forest species or an undergrowth preset in the
left **Tool settings** panel, alongside the existing brush settings.

## Author trees

- Provide a crown mesh for each of the four tiers using `MeshProvider`. Keep the
  crown-local origin and recognisable proportions across tiers. Tree origins are
  anchored to terrain by the forest renderer.
- Configure `TreeAppearance` for seeded height and width, crown radius, vertical
  scale and position, and trunk dimensions and position. The default trunk is
  the shared six-sided mesh. Supply `TrunkProvider` for separate geometry and
  material by tier. Return null to hide the trunk at a lower tier. Lower tiers
  can also bake their trunk into the crown. Set `BoundsRadius` to cover the
  largest geometry, shadow, sway and falling envelope at every tier.
- Reuse `ForestCover.TreeMaterial` or a compatible shared material. Instance RGB
  carries foliage tint, alpha carries visibility, and crown custom data carries
  sway. Keep materials on mesh surfaces and reuse them across compatible tiers.
  Wood can use its own surface material. The shared finish API accepts
  `SurfaceFinish.MatteFoliage` for crowns and `SurfaceFinish.WoodBark` for
  wood. Oak and birch use these finishes. Pine crowns, the shared default
  trunk and snowy variants retain Legacy for visual compatibility.
- Configure `FoliagePalette` with base and secondary colours and brightness
  limits. Optional named seasonal stops run in increasing order from 0 to 1.
  Runtime, previews and swatches use the shared seeded sampler. A species with
  snow support can link a registered snow appearance through `SnowVariant`;
  link back through `UnsnowedId` for Entity Editor inspection. Preserve the
  parent species ID in generated map data. Classify dead trees and snow
  appearances separately from living selectable species.
- Choose `TreeAppearance.ShadowShape` for the live ground projection. Pine
  and snowy pine share the tiered outline. Oak, birch and acacia have
  distinct canopy shapes, and dead and snowy dead trees use bare branches.
  `GroundShadowMeshes.Tree` caches one feathered mesh per shape and shares
  the material. The existing variant batches reuse that mesh for woodland
  and scattered trees. Outline X runs along the cast from the trunk, and
  Z sets width. Keep new outlines within the authored bounds and check the
  shadow at full scenery detail before and after changing batch strategy.
- Entity Editor uses the same tier meshes and proportions. Check all four
  tiers, including fall and lean around the ground pivot. The forest renderer
  owns batching, shadow placement, sway, fading, destruction and crushing.
  Avoid per-instance nodes, shader materials or per-frame species lookups.

Map saves retain a default forest family and sparse per-cell IDs, with separate
ordinary and dense cell sets. Existing Oak-prefixed resource fields still store
the seasonal controls for compatibility. Cosmetic changes must leave those
cell footprints and their navigation, concealment and density rules intact.

### Acacia and optional forest-floor appearance (DESERT-SCENERY1B)

`desert-acacia` is an Arid tree with a flattened umbrella crown, branching wood,
four crown LODs and three trunk LODs (no trunk overhead). It uses shared finishes
and ordinary woodland mechanics. `TreeAppearance.PaintForestFloor = false`
filters the visual floor mask by authored species (manual > generated > default),
independent of dead/snow variants, including chunked and crushing refreshes.
Existing species default to true. Gameplay forest cells, cover, density and
movement rules are unchanged. Normal shadows remain. Scattered trees already
produce no floor. The illustrative 2D map preview may still mark woodland cells.
Owner checks: acacia on sand, mixed pine/acacia boundaries, dense forest,
undo/save/reopen, all LODs, day/night and crushing either species.
Dedicated desert procedural climate remains planned.

## Procedural eligibility

The [climate catalogue](../CLIMATE/README.md) uses compatibility tags and the
living tree classification to populate Forest species. Register a crown
provider and ForestCell placement for a new living species to become eligible.
The climate default remains independent of the eligible list. Snow appearances
are selected by the seeded snow fraction through the living species' linked
variant. Only presets with seasonal support expose seasonal controls for
species with a palette. This selection affects procedural generation only.


## Regional woodlands

The generator uses the same registered living species for the regional pool
and the single-species picker. Regional assignments use stable IDs in
`GeneratedForestFamilies` for cells that differ from `DefaultForestFamily`.
The most common generated family becomes the map default. Both generated
sources use the usual seeded dead and snow variation. `ForestFamilies` holds
explicit brush overrides, which take precedence and retain manual dead-tree
behavior.

Density-only conversions preserve the family's origin. Explicit painting
replaces a cell's generated assignment. Erasing forest or replacing it with
water or rock clears both assignments. Undo restores the original data.
Resizing retains out-of-bounds paint and its assignments, consistent with
existing map resize behavior. Reopening a map uses the stored assignments.


## Individual ground vegetation

Register a stable ID in `SceneryCatalog` with `GroundVegetation` category,
`DecorativeCell` placement, a `Brush` label for the Scenery card, climate
tags, a shared mesh provider, and `DecorativeAppearance` metadata. Grass
Tuft reuses the existing grass mesh. Woodland Fern uses broad faceted
fronds on the shared undergrowth material. All shared undergrowth meshes use
`BattlefieldLighting.CreateDecorativeSurface(finish)` (opaque, double-sided,
directional and ambient fill matching trees, shared moonlight). Author explicit
flat face normals and baked tonal vertex colours multiplied by instance tint.
Do not use the unlit vertex surface for ordinary vegetation. Avoid separate
materials per leaf or per instance; no real shadows, sway, transparency or snow
appearance are added by this provider. Set the radius for the whole
scaled silhouette and keep it at or below 0.95 world units. The mesh origin
sits on the ground. Use tint and the scale range for seeded visual variation.

Use the [shared finish API](../../VISUALS/RENDERING/README.md#surface-finishes)
when authoring compatible new decorative materials. Select Matte Foliage for
plants, Natural Stone for stones and Wood/Bark for logs and twigs. Keep
palette RGB, vertex grades and instance opacity in their existing channels.

One prop occupies the centre of a two-unit paint cell. The saved
`GroundVegetationCells` dictionary stores the chosen asset ID. Position,
rotation, scale and tint are resolved from the cell and current terrain.
Unknown IDs are kept in the save and skipped by the renderer. Ground
vegetation has separate data from the legacy undergrowth brush, and neither
layer overwrites the other. No gameplay collision or cover is created.

The existing 16-cell undergrowth chunks batch individual props by asset.
`SceneryLodSettings` exposes `EnableGroundVegetation`,
`GroundVegetationInstanceLimit` (default 2,048, maximum 4,096) and
`GroundVegetationReferenceSize` (default 0.7). Reopen or rebuild the map
after editing the render toggle or cap. The visual layer follows the
existing rock debug tier override and hides at flat or strategic zoom.

### Shrubs and small stones

Choose the corresponding category and `DecorativeLayer`. The renderer shares
the ground vegetation chunk and batch paths. Shrubs provide a full and a
simplified mesh. Small stones share the ground vegetation visibility policy.
Both hide at strategic zoom. Use a conservative radius for the fully scaled
asset. Placement checks the footprint against solids and samples terrain at
its corners. Low Scrub Bush uses a new faceted mesh at full detail and the
two-cluster silhouette at mid zoom. Low Scrub Bush and Small Stone Cluster
use irregular closed faceted hulls with broad shoulders and offset caps.

`ShrubCells` and `SmallStoneCells` store separate stable-ID stamps, so placing
or erasing one layer leaves the others intact. Bounds, blockers and budgets
still apply. The caps in `SceneryLodSettings` default to 768 shrubs and 1,024
small stones, with a maximum of 2,048 each. Separate render toggles default on.
Procedural coverage defaults to zero and uses a separate seed stream per
layer. The combined ceiling is the sum of the per-layer caps.

### Desert saguaro (DESERT-SCENERY1A)

`desert-saguaro` is an Arid-only procedural shrub asset and a manual brush in
all climates. The cached full and simplified meshes in UndergrowthMeshes use
closed faceted tubes, asymmetric arms and the existing MatteFoliage material.
The mesh is 1.55 world units tall (about half an ordinary pine); the seeded
.90–1.10 scale range gives approximately 1.40–1.71 units and the conservative
.62 horizontal radius includes maximum scale. The two tiers retain the same
silhouette. Existing shrub placement, clearance, LOD, cap, tint and
`ShrubCells` persistence apply. No forest, cover, collision or movement
mechanics are introduced. The dedicated Arid climate preset is planned
separately; until then use the manual Scenery brush. Owner visual validation
of scale, palette, both tiers, day/night, paint/erase and save/reopen is pending.

## Habitat preferences (HABITAT1A/B/C)

DecorativeAppearance accepts optional HabitatPreferences for opt-in procedural scatter. Register relative weights (0–1) for open ground, woodland edge/interior, water edge, rocky ground and marshland. RequiredAny requires at least one matching tag; Excluded rejects any matching tag while habitat influence is positive. Null preferences are neutral. The generator averages overlapping specialised habitats, falls back to open ground, then blends from neutral by the user-controlled influence. Preferences affect seeded asset selection and placement priority, not a guaranteed spawn percentage. At full influence a resolved soft weight of zero rejects that asset. Climate and existing physical clearance remain independent requirements. Habitat placement does not affect manual painting, rendering, saved placements or gameplay. See the [habitat guide](../HABITAT/README.md) for controls, diagnostics and acceptance checks.

Entity Editor > Scenery shows registered suitability weights and hard tag constraints for individual decorative assets as read-only metadata. Procedural habitat distance sliders tune the shared analysis rather than changing asset definitions. Diagnostic views isolate individual overlapping tags; see the habitat guide for defaults and units.

### Procedural scenery amount

The Scenery tab uses Amount for ground vegetation, shrubs, small stones and fallen wood. Placement targets scale with the number of eligible cells. The low end is tuned for sparse scatter, and at 100% the target densities are 50%, 20%, 16% and 3.5% of eligible cells respectively. Clustering controls grouping, with broader shrub patches and smaller stone clusters. Map Intelligence shows placed and requested prop counts. Placement rules and configured instance budgets still apply.

### Fallen wood

Register elongated props in the FallenWood layer. Fallen Log uses a faceted
trunk with branch stubs and a simplified mid-distance mesh. Its stable cell
pose sets the heading and scale. Set HalfLength and Radius to cover the mesh
in local space. The rotated footprint's enclosing rectangle is used for
clearance, and the shared terrain checks reject steep ground and cliff
intersections. Keep the scaled footprint within the shared 1.7-unit margin.

FallenWoodCells stores stable IDs separately from the other decorative layers.
The default cap is 384 logs, with a maximum of 1,024. EnableFallenWood defaults
on and affects rendering. The generator defaults to zero coverage, and its
optional habitat weighting favours woodland interiors and edges. Logs are
decorative props independent of live tree destruction.

## Species-specific procedural tree spacing

Set the optional `TreeAppearance.Distribution` in the species entry in
`SceneryCatalog`. The typed `TreeDistribution` profile has an enable flag,
regular and dense density multipliers, minimum trunk distances in world
units, and a position variation factor from 0 (cell centre) to 1 (nearly
the entire cell). Species without an enabled profile, old maps and manually
painted cells use the legacy deterministic one-tree regular and four-tree
dense layouts.

Density sets a target per connected patch of the same species and forest
class, relative to the respective legacy population. A nonzero target keeps
at least one candidate for a small patch. Trunk clearance and seeded bounded
sampling can reduce the realized count. Legacy trunks stay fixed at mixed
woodland boundaries. Dense patches sample first and neighboring custom trees
respect the larger of their two spacing distances. Oak starts at 50% regular
and 40% dense density, with distances of 2.55 and 1.45 world units. These are
initial visual settings based on the existing oak crown width.

`EnableProceduralTreeDistribution` in
`WORLD/WORLD_PAINT/ForestBatchSettings.tres` defaults on and applies to new
generation after reopening the project. The generator saves accepted local
trunk positions and appearance seeds in `WorldPaintData.GeneratedForestTrees`.
An empty entry represents a custom cell with zero visual trees. Missing entries
use the legacy layout. Saved positions stay fixed across review, editor and
battle reloads and when generation defaults change. Painting, conversion or
erasure clears a touched cell's generated layout. Undo restores that layout.

Runtime forest presence, class, movement, targeting, sight, clearing,
forest floor, habitat and minimap all follow the forest cell sets. A cell
with zero trunks can still be cleared and refresh the forest floor and dense
obstacles. Any actual trunks in that cell use the existing forest batches,
LOD and fall handling.

## Organic woodland floor boundaries (FOREST-FLOOR1)

ForestFloor builds the existing terrain-following eight-triangle cell mesh with an opt-in forest boundary bitmask in UV.y and local boundary position in UV2. Both ordinary and dense forest count as occupied, including visually empty cells. The four exposed sides and missing diagonal corners are classified only on rebuild. Interior cells use full coverage and skip the new distance calculation; boundary fragments round convex corners, feather concave corners and vary the fade width using the existing continuous floor noise. The fade stays within the painted footprint, so no extra geometry, mesh overlap, texture samples or draw calls are added. Shared cell edges keep their exact position/height samples across chunks. Forest crushing invalidates neighboring chunks including diagonals; painting/reload use the same builder. Roads retain the old mesh/UV path and shader appearance. MARSH-VISUAL1 reuses the organic boundary path with an independent marsh material. Gameplay forest coverage and lighting are unchanged.

Tune `forest_edge_width` (.30 cell, about .6 world units), `forest_corner_rounding` (.30 cell) and `forest_edge_irregularity` (.45) in ForestFloor.gdshader or its shared material. These are initial visual values. Owner checks: isolated and connected cells, ordinary/dense joins, diagonal holes, chunk boundaries, slopes/cliffs, erasing/crushing and day/night; shader/visual acceptance remains outstanding.

## Scattered trees (SCATTERED-TREES1)

The procedural Forests tab has a Scattered trees density slider (default 0). A separate seeded fringe pass chooses isolated trees and loose small groups near existing woodland; nearby woodland species are reused. Saved `ScatteredTreeCells` maps cell to stable species ID. These trees join the existing tree mesh/LOD/shadow batches but have their own lookup, never forest coverage, floor, visibility/sway occupancy scans, movement/attack penalties, sight or obstacles. They sit on the base terrain. Water, rocks, protected areas and unsuitable slopes/cliffs are excluded at generation; runtime skips overlapping forest, water, rock, walls, road, invalid heights and out-of-map stamps after edits. No manual scatter brush in this pass; regenerate to change distribution. Hidden conflicting stamps are retained in the save.

`ForestBatchSettings.tres`: EnableScatteredTrees defaults true; MaximumScatteredTrees defaults to 4,096 (hard cap 4,096). Reopen/rebuild to apply. Density zero or the master switch skips generation; a disabled master also skips saved scatter rendering. Existing voluntary heavy-unit sweep/queue uses MinimumForestCrushTier and the master EnableForestCrushing setting; a .25-world-unit trunk contact radius, no extra unit scan. Scattered fall events reuse the normal bounded falling-tree visuals but never dirty forest floor/minimap/navigation or modify saved cells. Test low/high density, zero, snow, mixed species, save/reopen, regular and heavy units, and ensure no forest floor under isolated trees. Source implemented, owner validation pending.


### SCATTERED-TREES2 — Independent placement and clustering

In **Forests → Scattered Trees**, set **Scattered tree amount** above zero
to reveal the other controls. **Depend on forest coverage** defaults to
**Yes**, which uses woodland edges and inherits the nearest woodland species.
The default **Cluster size** of 25% keeps the original seeded edge pattern.
Set dependency to **No** to scatter across open ground with any catalogue
living tree, including Acacia on sand. This explicit species selection is
available across climates. The existing map-wide dead and snow appearance
settings still apply where supported.

At 0%, the new placement pass spaces individual trees apart. Higher values
prefer irregular groups up to eight trees, subject to terrain and canopy
clearance. Cluster size redistributes the population target. On open terrain
the target scales with map area, up to one tree per 250 paint cells at 100%
before the master cap. Constrained terrain can yield fewer trees or smaller
groups, and the preview shows the actual count. True Random rolls amount and
cluster size and keeps the selected dependency and species. Back from 3D
review retains all generator controls.

Placed trees still save as species IDs in `ScatteredTreeCells` and share the
existing LOD and heavy-unit crushing paths. They add no forest floor,
woodland gameplay or navigation occupancy. Check Acacia on sand with zero
forest in both dependency modes, 0% and high clustering, repeatable previews
and save/reopen in the editor. Source implemented, owner visual validation pending.

## Forest layout presets (FOREST-PRESETS1)

The procedural Forests tab retains the original Scattered Groves and Large Forest patterns and adds Mixed Woodland, Twin Woodlands, Forest Belt and Peripheral Woodland. The new patterns rank eligible cells using a seeded, smoothly warped normalized map field; the existing whole-map coverage target and obstacle filtering still determine which cells are selected. Mixed uses a dominant region and five smaller satellite peaks, Twin uses two separated peaks, Belt follows a sinuous crossing, and Peripheral favours the map boundary with varying depth. High coverage or terrain restrictions can join/split regions; these are distribution preferences, not guaranteed component counts. All woodland membership, dense-core selection, regional species, visual spacing and decorative scattered trees use the unchanged downstream providers. Legacy patterns preserve their score and RNG sequence. No per-frame work or saved-resource changes. Source implemented; owner visual acceptance pending.

## Author rock formations

Register a stable `RockCell` entry in `SceneryCatalog` with a brush label and a
`RockAppearance`. The provider appends geometry to the chunk's shared stone and
contact-shadow surfaces. Each stamp supplies the cell, terrain, footprint mode
(single cell or broad 2×2), height, tint and LOD. The mesh supplies its own
culling bounds from its generated vertices. Keep geometry grounded and inside
the stamp's footprint at every tier. Full detail may add contact shadows,
Simplified retains a raised silhouette, and Distant sits close to the terrain.
Use the shared natural-stone finish. Use the same provider through the
catalogue's contiguous rock preview for the Entity Editor and paint cards.

The profile can supply tint, height and width response, seeded height variation,
and a relative mixed-generation weight. The two shipped providers share the
seeded boulder geometry helpers. A distinct provider can author its own
silhouette and variants. Register compatible climate tags for generation.
Manually painted assets remain available across climates.

`WorldPaintData.DefaultRockType` falls back to the original outcrop.
`RockTypes` is a sparse dictionary of stable IDs for cells that differ from the
default. Generated assignments are saved in the same dictionary that painting
edits. Erase and water paint remove the override, and undo restores it. Unknown
IDs render using the original outcrop and are kept in the save. Rock occupancy
remains in `RockCells`. A broad boulder only uses a 2×2 footprint whose cells
resolve to the same appearance. Different appearances can share one chunk
mesh and lighting material.

The procedural Rocks tab offers the original outcrop, a compatible single
type, or mixed formations when the climate has multiple eligible types.
Mixed generation chooses one appearance per four-connected formation with an
independent seeded stream after rock placement. Preview and finalization use the
stored assignment. Verify paint, save/reload, all three preview LODs, and
day/night appearance before accepting a new asset.

## Rock pocket generation (ROCK-PRESETS1 / ROCK-SHAPES1)

See [terrain README](../TERRAIN/README.md#rock-presets1--rock-shapes1--rock-pockets) for the procedural distribution, shape, isolated and fringe controls. All generated pockets and their detached rocks are authoritative rock paint cells, using existing obstacle and rock render providers. Decorative small stones remain independent and non-blocking. No scenery mesh or material changes.

## WOODLAND-CLEARINGS1 — Interior openings

Forests → Clearing frequency (0% default), Clearing size (40%), Clearing irregularity (60%). All forest patterns supported; a woodland means a four-neighbour connected group of at least 150 original forest paint cells (600 square world units at 2-unit cells). A candidate opening must fit completely inside the current component with a two-cell (4-unit) surrounding collar, including corners, and leave the component connected. Narrow or fragmented woodlands may receive none. Frequency probabilistically selects a bounded number of openings by component size (up to eight per component, 24 per map); size prefers a 2–9-cell radius, with smaller retries where needed. At most 15% of each eligible component is removed, no refilling elsewhere. The preview reports actual clearing count and cells opened; final forest coverage can therefore be below the requested pre-clearing coverage. Dense share is calculated after carving. Species assignment, visual tree distribution, floor and gameplay use the remaining cells; decorative scattered-tree stamps cannot occupy cleared cells. Other decorative vegetation remains eligible under its existing rules. Zero frequency skips the pass, preserving legacy generation. True Random rolls all three sliders; returning from review retains them. No new saved fields or battle processing. Source implemented; owner visual and gameplay validation pending.

## Broadleaf palette tuning (BROADLEAF-PALETTE1)

Oak and birch use muted, darker green and autumn canopy pigments authored in `FoliagePalette.Oak` (`TreeAppearance.cs`) and `BirchTreeMesh.Palette`. Their maximum seeded brightness factors are now 1.06 and 1.02 respectively. Seasonal stop names, positions, coverage, progression and sampling are unchanged. Pine, snow variants, dead trees, bark, geometry, LOD, batching and shared lighting remain unchanged. Rebuild/reopen existing maps to resolve the new tints through the shared sampler. Initial palette tuning; owner visual acceptance under the same day/night controls pending.

### BROADLEAF-PALETTE2 — Neutral crown material

After the owner's day/night comparison, retain the PALETTE1 seasonal pigments but replace the pure white crown material with neutral `#b0b0b0` for oak and `#a8a8a8` for birch. The existing source-color material multiplies the same instance tint in all seasons and LODs. Birch's baked silver bark is now `#b5b1a4` (dark markings unchanged), and branch material `#aaa597`. No time-of-day multiplier, shared shader/finish changes, pine changes, geometry or simulation changes. These are provisional visual values; compare on the same map and lighting settings after reopening. Source implemented; owner visual acceptance pending.

### BROADLEAF-PALETTE3 — Restore seasonal colour richness

Owner preferred the darker crown materials from PALETTE2 but requested the original green and autumn RGB palette values. Restore those values for oak and birch while retaining PALETTE1's reduced maximum brightness factors (1.06 and 1.02), PALETTE2's neutral crown materials and softer birch bark/branches. Pine, shared lighting, sampling, geometry and gameplay remain unchanged. Rebuild/reopen for visual review. This supersedes PALETTE1's muted pigments only.

### BROADLEAF-PALETTE4 — Deep, rich leaf pigments

Replace only the six oak and six birch foliage pigments with deeper earthy greens and autumn colours. Retain neutral crowns (oak `#b0b0b0`, birch `#a8a8a8`), birch bark `#b5b1a4` and branches `#aaa597`, brightness ranges 0.89–1.06 and 0.94–1.02, seasonal interpolation, seeded variation and LOD. Pine, lighting, geometry, batching and gameplay are unchanged. Reopen/rebuild for owner day/night visual acceptance; any colour-space investigation is separate.

## Scenery fields

Register a stable ID in `SceneryCatalog` with the `Fields` category, `FieldCell`
placement, climate tags and optional field metadata. The catalogue entry
owns the name and description. Supply generation and visual profiles under
`Field`. Habitat preferences are optional. Use `Decorative` for visual fields
and `ReservedForGameplay` to record future intent.

`SceneryFieldGenerator.Populate` accepts one registered ID, a map seed, the
resolved paint and terrain, and a read-only footprint-clearance query for
cliffs, buildings and protected areas. Pass the shared habitat analysis for
a type with habitat preferences. The generation profile caps coverage per
type as a fraction of all paint cells, including previously occupied cells
of that type. Patch count is the requested number of new patches per call,
subject to a hard patch limit and attempt budget. Optional width scaling
adjusts the count against a 256-unit reference map. The four shape weights
are ordered square, rectangle, irregular rectangle and composite rectangle.
Weights are in 0–1, and an all-zero vector gives equal weights. Dimensions
and gap use paint cells. Squares have a fixed aspect of 1, while the other
shapes draw integer dimensions within the authored aspect range. Each type
has its own seeded stream. When spacing makes two types compete for a site,
the caller's placement order determines which one gets it.

The exported `SceneryFieldCells` dictionary saves occupied cells and IDs
independently of ordinary vegetation. One field type occupies a cell.
Appearance is reconstructed from the ID and cell coordinates. Unknown IDs
are retained in saves and ignored by the renderer. Each visual profile
supplies a cached mesh by LOD and variant. Prefer one ground-pivoted
cluster of several complete plants per cell for flowers. Bake selective
palette changes such as petal colour into vertex-colour variants and use
the shared `BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.MatteFoliage)`
material. Field batches use white instance colour to preserve those pigments.
The clearance radius includes the scaled geometry footprint.

The existing plant chunks batch the clusters, apply the ground-vegetation
LOD thresholds, and hide fields in distant and strategic views.
`WORLD/WORLD_PAINT/SceneryLodSettings.tres` exposes `EnableSceneryFields`
(default true) and `SceneryFieldInstanceLimit` (default 8,192). Reopen the
map or restart battle after changing the settings. Each type also has its
own instance cap. See the [scenery fields roadmap](../../plans/Scenery/SCENERY-FIELDS-ROADMAP.md)
for the asset and tool milestones.

### SCENERY-FIELDS1B — Wildflower Bed

The stable field ID `field-wildflowers` uses `WildflowerMesh.Get(lod, variant)`
for eight cached variants across two mesh tiers. Each ground-pivoted cluster
contains two or three individual tapered stems, folded leaves, muted petal
heads and golden centres. Full detail uses six folded petals; simplified uses
five flatter petals and one leaf while preserving the stem, bloom positions
and palette. A single shared matte foliage surface carries baked selective
pigments; white instance tint preserves green stems. The field profile uses
one cluster per cell, bounded seeded jitter/scale and a 2,048-instance type
cap, with the existing independent scenery-field master toggle and global cap.
The initial generation profile is sparse and temperate/boreal; production
placement is opt-in through the 1C controls.

Entity Editor > Scenery > Fields > Wildflower Bed exposes the actual production
cluster variants and both mesh tiers, including rotation, scale and habitat
inspection. Variants are selected per cell by 1A; whole-field dominant palette
selection is not yet implemented. No painting, generation UI, collision,
cover, navigation or global lighting changes. Owner visual acceptance pending.

### SCENERY-FIELDS1C — Field placement

Procedural Scenery exposes Amount (0% default/off) and Patch size (50% authored
size) per registered field asset. Amount scales patch count and coverage limits;
size independently scales patch dimensions. Climate-ineligible types and disabled
field rendering are not generated. The pass uses shared habitat analysis and
its independent seed after other scenery, excludes existing forest, scattered
trees and solid terrain, respects protected areas and cliffs, and reports
actual patch/cell counts in Map Intelligence. Normal preview marks occupied
field cells; review and Finalize reuse the same stored WorldPaintData. True
Random rolls field sliders; Back retains the settings. No changes to other
procedural random streams or movement/obstacle data.

Level Editor > Scenery > Wildflower Bed stamps a square brush with an adjustable
cell radius. Right-click erases only field stamps; each click is one undo/redo
entry. Existing field IDs are retained until erased; grass and other decorative
layers remain independent. Manual placement uses the shared clearance checks
and ignores climate as with other authoring tools. The field master toggle and
instance limits apply to new placement and rendering. Saved stamps remain
independent. Owner runtime checks: generation with zero/nonzero amount, snow,
preview/review/Back/Finalize, brush erase/undo/redo, save/reopen, day/night and
LOD. Field-wide dominant palette selection is not included.

### SCENERY-FIELDS1C.1 — Organic wildflower meadows

Wildflower controls appear first in Scenery and their status wraps rather than
forcing the settings pane wider. Amount and Patch size are joined by Edge
irregularity (65% default); all participate in True Random and retain state
on Back. The optional OrganicPatches generation profile uses a low-frequency
rounded contour, clips incompatible terrain, and retains the largest connected
component only when at least 60% of the proposed shape survives. Other field
profiles retain their original shapes. Wildflowers now request fewer, larger
patches (8–20 paint-cell dimensions at 50% size, 2 base patches at 256 units,
2.5% authored coverage before Amount scaling). Existing limits still apply.
The mesh now contains 10–12 complete flowers spread across each occupied cell,
with slightly larger heads and a conservative .95 clearance radius. One
cached cluster per cell, two LODs, existing type/global caps, shader and
saved IDs are unchanged. Existing stamps adopt denser visuals; regenerate
for new footprints. Owner visual/compile/performance acceptance pending.

### SCENERY-FIELDS1C.2 — Wildflower readability and LOD

Wildflowers retain 10–12 blooms in full detail and the existing field
coverage, saved cells and instance budgets. Twenty-four cached variants
use seeded irregular square-filling layouts with bounded minimum stem
spacing, loose group and side biases, independent height and yaw, and
quarter-turn cell transforms. The .90 clearance and .09 jitter preserve
the former .99 generation clearance. Both tiers share root positions;
simplified selects four spatially separated blooms, each with a three-sided
stem and a four-triangle hexagonal head (40 triangles per cluster, versus
230–276 in the prior simplified meshes). No leaves or separate centre in
simplified detail. Shared matte foliage, vertex pigments and strategic
culling are unchanged. A separate field tier retains the original full
thresholds but uses FieldFlatEnterPixels = 2.25 and FieldFlatExitPixels = 2.8
in SceneryLodSettings, leaving grass, shrubs and rocks unchanged. The Entity
Editor exposes all variants. More variants may increase chunk draw calls;
owner visual, compilation and GPU validation pending.

### SCENERY-FIELDS1D — Field density and growth

Procedural Scenery lists appearance controls from each asset's
`FieldVisualProfile.Growth`. Amount still controls placement and zero
Amount disables that field. The footprint stays fixed across changes
to plant density, height, edge falloff and density variation for the same
placement seed and settings. The overhead preview maps the footprint.
Inspect visual changes in 3D review. True Random also rolls the appearance
sliders and Back retains their values.

`WorldPaintData.SceneryFieldAppearance` saves sparse overrides keyed by
cell, alongside the existing field ID. The vector stores base density,
height multiplier, edge falloff and variation in that order. Missing
overrides use catalogue defaults. The renderer resolves the two outer
rings of same-type cells, adds smooth seeded variation on a four-cell
lattice, clamps density, and selects the nearest tier. Adjacent cells of
the same type share an edge even when their settings differ. The result
is cached with the paint snapshot and reused when battle blockers change.
The Level Editor brush sets density and height for new cells and repaints
those values on existing cells of the selected type, preserving any
procedural edge and variation settings on those cells. Erase and undo/redo
update the saved IDs and overrides together.

Wildflower Bed uses 2–3, 6–7, 10–12, 14–15 and 18–20 full-detail blooms at
0%, 25%, 50%, 75% and 100%. Default density is 50%, height is 100% (range
50–150%), and both distribution controls start at zero. Each full mesh
is capped at 920 triangles. Simplified meshes cap blooms at four and
triangles at 40 per cluster. The default tier retains all 24 variants for
Entity Editor inspection. Battle batches use up to eight default-tier
variants and four per other tier, for a maximum of 24 batches per field
type per chunk. Both LOD meshes are resolved at chunk build time.

To register a future long grass asset, provide the ordinary default
`ClusterProvider`, then add a `FieldGrowthProfile` with a cached
`DensityProvider(lod, variant, tier)`, up to five tiers, and its own
`MinimumDensity`, `MaximumDensity` and `DefaultDensity`. The mesh author
defines the actual blade count at each tier, including a sparse lowest
tier, and keeps a separate upper geometry limit for both mesh LODs.
Enable `SupportsHeight` and set `MinimumHeight`, `MaximumHeight` and
`DefaultHeight` for the authored proportions. Opt into `SupportsEdgeFalloff`
and `SupportsVariation` as appropriate. Use the existing matte foliage
material, instance budgets and terrain clearance. Each LOD should preserve
the cluster's root positions and fit the horizontal footprint at any
supported density. Height multiplies only the seeded vertical scale.

### ROCKS-SNOW1 — Climate rock snow

Opt in through `RockAppearance.Snow` (`RockSnowProfile.Natural` for the shared snow pigment). The profile specifies pigment, minimum vertical normal component and seeded coverage variation. Providers use `WorldPaintMeshBuilder.SnowFace` for exposed crowns/bevels; preserve bare walls and existing geometry. The coarse tiers retain snow pigment in their existing faces. Both stock rock types opt in and are snowy-climate eligible. No new surfaces, triangles, lighting shaders or collision rules.

Procedural Rocks → Rock snow coverage defaults to 85% in snowy climates; 0% is bare rock. `WorldPaintData.RockSnowCoverage` persists the amount, with -1 following the climate default (85% snowy, 0% otherwise). Temperate maps always render bare. Existing snowy maps without a value acquire the default on rebuild. Entity Editor → Rocks has a preview-only 0–100% slider, using production geometry at every tier. `SceneryLodSettings.tres` → EnableRockSnow defaults true; disable and reopen/rebuild to bypass all snow colouring without removing saved settings. The overhead preview is illustrative; inspect the 3D review for actual caps. Owner visual/compile/performance acceptance pending.
