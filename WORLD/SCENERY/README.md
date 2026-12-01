# Scenery catalog

The shared catalog maps stable string IDs to display metadata, placement
handlers and production mesh providers. Level Editor lists paintable forest
definitions by their brush label. The Entity Editor lists definitions by
category when a preview provider is available.

## Add a forest species

1. Supply a shared crown mesh provider with full, simplified, distant and
   overhead variants at indices 0–3. Keep the origin and footprint consistent
   across tiers. The existing forest renderer provides the trunk, terrain
   anchoring, shadows, sway, fading and destruction.
2. Register a unique ID, name, placement of `ForestCell`, brush label and
   provider in `SceneryCatalog`. Set the crown radius in mesh-local units to
   match its horizontal coverage. For the shared tree shader, retain instance
   alpha for canopy opacity and custom data for sway. The optional seasonal
   foliage flag enables oak-palette instance tint.
3. Use the stable ID as the procedural map's default family when the generator
   should select that species. The palette, dense species picker and Entity
   Editor discover compatible registrations automatically.

Pine and dead-tree registrations reuse the previous variant builders. Rocks and
undergrowth use their category's existing geometry providers and painting
semantics. The rock inspector uses a small contiguous outcrop sample. Compatible rock
entries can use the existing rock brush. Undergrowth presets supply a preview
mesh and their existing paint stamp value for the shared preset picker.

Forest species are stored as a map default and sparse per-cell overrides.
Density continues to live in the ordinary and dense forest cell lists. Snow
remains an appearance property of pine and dead trees. Existing maps load as
pine with the same seeded dead and snow variation.

## Autumn and validation

Autumn coverage selects living oak instances eligible for autumn colours.
Progression selects the palette centre. Variation widens the palette without
affecting coverage. A stable per-tree seed drives each choice. The procedural
swatch strip and map preview sample the same palette logic as the battlefield.
Dense cells show their first tree in the lightweight map preview.

Full-detail oak crowns use six irregular flat-shaded foliage hulls with
baked tonal variation by face, cluster and canopy height. Their shared mesh
keeps the seasonal instance tint and opacity contract. Lower LOD meshes retain
their existing geometry. Living non-snowy pines retain their existing mesh and
add a seeded ±4% brightness variation to the existing cool/warm tint.

For a cross-feature check, generate a deciduous map with both regular and dense
forest, inspect all three visible tiers, paint pine and dead trees into the
woodland, then check undo, redo and save/reopen. Compare a coniferous and snowy
map against existing scenes. Force the scenery tiers from the rendering debug
panel and check tree crushing and canopy fading in a tactical playtest.
