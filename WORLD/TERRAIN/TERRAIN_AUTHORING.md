# Terrain authoring standard

**TERRAIN-CATALOG1 — Source implemented / Awaiting owner validation.**

The shared [TerrainCatalog.cs](TerrainCatalog.cs) owns stable terrain IDs, display names, descriptions, climate eligibility, material family and supported composition slots. New Level, Map Settings and the procedural generator use the same definitions. The existing material application also resolves the registered definition. This pass does not change the terrain art or introduce layer blending.

## Registered profiles

| Stable ID | Name | Existing serialized enum | Climate tags | Supported authoring slots |
| --- | --- | --- | --- | --- |
| industrial | Industrial | Industrial (0) | Temperate | Base |
| steel-slate | Steel Slate | SteelSlate (1) | Temperate | Base |
| natural-earth | Natural Earth | NaturalEarth (2) | Temperate | Base, Layer1, Layer2 |
| rocky-snow | Rocky Snow | RockySnow (3) | Snowy / Arctic | Base |
| snowfield | Snowfield | Snowfield (4) | Snowy / Arctic | Base |

The slot flags describe compatibility for future composition; only Base is selectable now. Natural Earth is the existing soil/shale/gravel appearance, not a newly created green grass asset. Industrial and Steel Slate share the slate shader with their existing parameter values. Natural Earth and both snow styles share the natural material; snow retains its existing mask and soft-snow setting.

## Adding a terrain

1. Read AGENTS.md and the mandatory root documents, [terrain guide](README.md), [lighting and material standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md), and [climate guide](../CLIMATE/README.md). Inspect the closest existing profile and material resource.
2. Register a unique stable lowercase ID and descriptive name, description, climate tags, shader family and compatible layer slots in TerrainCatalog. Do not rename existing IDs. The current base selection/save adapter requires a unique explicit BaseTerrainStyle numeric value for every new base profile. Append a new value; never renumber or reuse the five existing values. Keep stable IDs independent of display order. The future composition pass may add stable-ID persistence; this pass does not change the save format.
3. Reuse the existing scene-local material setup and shared textures. Keep profile-specific authored parameters with the definition/material; extend the existing provider if needed, not a parallel ground renderer. New material families need explicit runtime and preview support before registration. A flag alone does not make an incompatible shader blendable. Do not use Snowy or SoftSnow to simulate grass colour; they describe existing winter behavior.
4. Climate presets choose a default legacy style and derive their other eligible profiles from the catalogue. Keep each default compatible. Unrestricted editor selectors list all base-compatible profiles. Generator climate eligibility and existing snow/seasonal behavior remain unchanged. Descriptions appear in terrain dropdown item tooltips.
5. Ensure the generator preview and any terrain-dependent gameplay/preview classifications understand the new profile where relevant. Do not infer movement cost, slope blocking, cover, or forest density from a pigment. Existing overlays and authoritative terrain remain separate.
6. Validate the same saved map in editor/review/battle and after reopening. Check material family switching, grid, snow coverage, day/night, mist, flat/heightfield seams and unchanged navigation. Follow minimal validation policy; owner handles visual/performance acceptance.

## Performance and layering contract

Ground is still one existing material across flat and sculpted ground, with existing terrain chunk geometry, shared static noise, mipmaps and baked battlefield exposure. No extra nodes, mesh layers, texture samples, passes, per-frame lookups or simulation work are introduced by catalogue selection. Cached scene-local material instances are retained when switching profiles within a family.

Future TERRAIN-LAYERS1 may blend compatible Base / Layer1 / Layer2 profiles in one shared shader using a deterministic, map-local mask. The mask should be reusable by future scenery placement during generation; never sample it per soldier or use colour to infer collision. Save/restore actual composition selections and masks/settings consistently. Preserve existing appearance with layers disabled. New grass/dry grass/rich grass/rock profiles and terrain-specific scenery weighting are separate future tasks. Do not implement them from this guide alone.

## Legacy compatibility

Existing scenes and levels still serialize the exact original BaseTerrain enum values. Unknown enum values retain the previous non-industrial slate rendering fallback; catalogue lookup by unknown string ID returns null so future consumers can choose an explicit compatibility policy. No authored scene conversion is required. Existing climate defaults/order and numeric picker IDs remain unchanged.
