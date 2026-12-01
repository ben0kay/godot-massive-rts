# Scenery authoring standard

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
  Wood can use its own surface material. The existing shader's oak setting
  selects neutral lighting, which other species can also use.
- Configure `FoliagePalette` with base and secondary colours and brightness
  limits. Optional named seasonal stops run in increasing order from 0 to 1.
  Runtime, previews and swatches use the shared seeded sampler. A species with
  snow support can link a registered snow appearance through `SnowVariant`;
  link back through `UnsnowedId` for Entity Editor inspection. Preserve the
  parent species ID in generated map data. Classify dead trees and snow
  appearances separately from living selectable species.
- Entity Editor uses the same tier meshes and proportions. Check all four
  tiers, including fall and lean around the ground pivot. The forest renderer
  owns batching, shadow placement, sway, fading, destruction and crushing.
  Avoid per-instance nodes, shader materials or per-frame species lookups.

Map saves retain a default forest family and sparse per-cell IDs, with separate
ordinary and dense cell sets. Existing Oak-prefixed resource fields still store
the seasonal controls for compatibility. Cosmetic changes must leave those
cell footprints and their navigation, concealment and density rules intact.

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
