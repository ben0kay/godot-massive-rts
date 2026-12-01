# Scenery catalog

The shared catalog maps stable string IDs to display metadata, placement
handlers and production mesh providers. Level Editor lists paintable forest
definitions by their brush label. The Entity Editor lists definitions by
category when a preview provider is available.

See the [Scenery Authoring Standard](SCENERY_AUTHORING.md) for registration, shared
tree geometry and palettes, previews and save compatibility.

Pine and dead-tree registrations reuse the previous variant builders. Rocks and
undergrowth use their category's existing geometry providers and painting
semantics. The rock inspector uses a small contiguous outcrop sample. Compatible rock
entries can use the existing rock brush. Undergrowth presets supply a preview
mesh and their existing paint stamp value for the shared preset picker.

Forest species are stored as a map default and separate sparse generated and
manual overrides. Regional composition assigns species only during generation.
Density continues to live in the ordinary and dense forest cell lists. Snow
remains an appearance property of pine and dead trees. Existing maps load as
pine with the same seeded dead and snow variation.

## Autumn and validation

Autumn coverage selects living trees with seasonal palettes eligible for autumn colours.
Progression selects the palette centre. Variation widens the palette without
affecting coverage. A stable per-tree seed drives each choice. The procedural
swatch strip and map preview sample the same palette logic as the battlefield.
Dense cells show their first tree in the lightweight map preview.

Full-detail oak crowns use six irregular flat-shaded foliage hulls with
baked tonal variation by face, cluster and canopy height. Their shared mesh
keeps the seasonal instance tint and opacity contract. Lower LOD meshes retain
their existing geometry. Living non-snowy pines retain their existing mesh and
add a seeded ±4% brightness variation to the existing cool/warm tint.

## Birch

Birch (`birch`) is a living Temperate/Boreal forest species using the shared
authoring contract. `BirchTreeMesh` supplies narrow faceted foliage, tapered
white bark with baked dark markings, and separate crown/trunk LOD meshes.
Full and simplified crowns include branch geometry, distant crowns use a
single elongated hull and a plain simplified trunk, and overhead uses a
flattened crown with no trunk. Its own green-to-gold seasonal palette is used
by runtime and preview sampling. The existing two Temperate climate presets
offer Birch as an explicit species; seasonal controls are available in the
Deciduous preset. No snow appearance is registered. Manual painting and dense
forest use the ordinary woodland gameplay contract. Temperate regional
woodlands can draw Birch from the eligible living species pool.

For a cross-feature check, generate a deciduous map with both regular and dense
forest, inspect all three visible tiers, paint pine and dead trees into the
woodland, then check undo, redo and save/reopen. Compare a coniferous and snowy
map against existing scenes. Force the scenery tiers from the rendering debug
panel and check tree crushing and canopy fading in a tactical playtest.


## Individual ground vegetation

Grass Tuft and Woodland Fern are saved as individual props and use the
shared undergrowth batches. The procedural generator can scatter the same
props. See the [authoring standard](SCENERY_AUTHORING.md#individual-ground-vegetation)
for registration, placement and visibility settings.

## Decorative surface lighting

Shared undergrowth meshes (individual props and legacy brush shapes) use
`BattlefieldDecorativeSurface.gdshader`, with flat normals, baked vertex tones,
instance tint, actual directional light, battlefield ambient fill and the
shared moonlight include. Grass blades and woodland fern leaflets are folded;
low shrubs and small stones use irregular faceted hulls. Existing meshes remain
cached, each has one material surface, and existing layer budgets and LOD
visibility are unchanged. No snow variants or gameplay changes are included.

## Procedural tree distribution

Oak uses the optional [species spacing profile](SCENERY_AUTHORING.md#species-specific-procedural-tree-spacing).
Generated maps save the visual trunk layout per cell. Forest coverage,
including dense cells, continues to control gameplay and the forest floor.
