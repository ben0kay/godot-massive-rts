# Procedural climates

`ClimateCatalog` owns the Level Editor's generation presets. A definition
provides a stable ID, display metadata, scenery compatibility tags, terrain
default terrain, and snow and seasonal capabilities. Terrain options are derived
from the [shared terrain catalogue](../TERRAIN/TERRAIN_AUTHORING.md) by compatible
climate tags, with the climate default first. Use existing snowy terrain styles
for snow presets so generated previews and the runtime terrain use the same appearance.

| Climate | Default living tree | Terrain options |
| --- | --- | --- |
| Temperate / Coniferous | Pine | Natural Earth, Industrial, Steel Slate |
| Temperate / Deciduous | Oak | Natural Earth, Industrial, Steel Slate |
| Snowy / Arctic | Pine with seeded snow appearance | Rocky Snow, Snowfield |

Eligibility requires a supported placement provider and at least one matching
climate tag. Definitions marked `Unrestricted` are eligible across climates
if their placement is supported. The living forest selector excludes dead
trees and snow appearances. Dead-tree percentage and seasonal and snow
settings are separate. **Single species** uses one living family. **Regional
woodlands** uses the same eligibility filter for its species pool. Switching
climate preserves exclusions for still-eligible species and enables newly
eligible species. An empty regional selection requires selecting a species
before generation.

Unknown climate IDs use legacy terrain and forest-family inference. Unknown
or incompatible species fall back to the climate default, then the first
eligible living species if its default is invalid. If a climate ships without
eligible trees, pine is the last-resort legacy fallback. Existing maps keep
their terrain, family and per-cell overrides and load directly. The generator
uses the climate ID in its input settings. Authored maps continue to save the
resolved terrain, forest family and appearance controls, so they require no
climate field or conversion. Manual brushes remain available across climates.


The procedural **Decorative Scenery** section also filters its ground
vegetation asset picker by climate. Automatic scatter uses the compatible
pool. A climate without eligible plants reports an empty layer. Manual
plant cards remain available in all climates.
