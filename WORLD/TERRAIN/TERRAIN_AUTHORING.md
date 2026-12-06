# Terrain authoring standard

**TERRAIN-CATALOG1 / TERRAIN-LAYERS1 — Source implemented / Awaiting owner validation.**

The shared [TerrainCatalog.cs](TerrainCatalog.cs) owns stable terrain IDs, display names, descriptions, climate eligibility, material family and supported composition slots. New Level, Map Settings and the procedural generator use the same definitions. The existing material application also resolves the registered definition. Existing profile IDs and material families are retained; the shared natural surface now defaults to clean pigments rather than legacy soil mottling. Optional composition uses compatible natural pigments and one static mask.

## Registered profiles

| Stable ID | Name | Existing serialized enum | Climate tags | Supported authoring slots |
| --- | --- | --- | --- | --- |
| industrial | Industrial | Industrial (0) | Temperate | Base |
| steel-slate | Steel Slate | SteelSlate (1) | Temperate | Base |
| natural-earth | Natural Earth | NaturalEarth (2) | Temperate | Base, Layer1, Layer2 |
| rocky-snow | Rocky Snow | RockySnow (3) | Snowy / Arctic | Base |
| snowfield | Snowfield | Snowfield (4) | Snowy / Arctic | Base |
| grass | Grass Terrain | Grass (5) | Temperate | Base, Layer1, Layer2 |
| dry-grass | Dry Grass | DryGrass (6) | Temperate | Base, Layer1, Layer2 |
| rich-grass | Rich Grass | RichGrass (7) | Temperate | Base, Layer1, Layer2 |
| golden-sand | Golden Sand | GoldenSand (8) | Temperate | Base, Layer1, Layer2 |
| pale-sand | Pale Sand | PaleSand (9) | Temperate | Base, Layer1, Layer2 |
| red-sand | Red Sand | RedSand (10) | Temperate | Base, Layer1, Layer2 |
| rocky-sand | Rocky Sand | RockySand (11) | Temperate | Base, Layer1, Layer2 |
| white-sand | White Sand | WhiteSand (12) | Temperate | Base, Layer1, Layer2 |

The slot flags enforce composition compatibility. Natural Earth, Grass Terrain, Dry Grass and Rich Grass can occupy all three slots in a compatible non-snow natural map; specialized slate and snow styles remain base-only. Natural Earth uses its existing neutral soil palette, not a green grass asset. Legacy soil/shale/gravel detail is disabled by default. Industrial and Steel Slate share the slate shader with their existing parameter values. Natural Earth and both snow styles share the natural material; snow retains its existing mask and soft-snow setting.

## Adding a terrain

1. Read AGENTS.md and the mandatory root documents, [terrain guide](README.md), [lighting and material standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md), and [climate guide](../CLIMATE/README.md). Inspect the closest existing profile and material resource.
2. Register a unique stable lowercase ID and descriptive name, description, climate tags, shader family and compatible layer slots in TerrainCatalog. Do not rename existing IDs. The current base selection/save adapter requires a unique explicit BaseTerrainStyle numeric value for every new base profile. Append a new value; never renumber or reuse an existing value. Keep stable IDs independent of display order. Base retains the legacy enum adapter; layer asset selections persist stable IDs on the optional TerrainCompositionSettings resource.
3. Reuse the existing scene-local material setup and shared textures. Keep profile-specific authored parameters with the definition/material; extend the existing provider if needed, not a parallel ground renderer. New material families need explicit runtime and preview support before registration. A flag alone does not make an incompatible shader blendable. Do not use Snowy or SoftSnow to simulate grass colour; they describe existing winter behavior.
4. Climate presets choose a default legacy style and derive their other eligible profiles from the catalogue. Keep each default compatible. Unrestricted editor selectors list all base-compatible profiles. Generator climate eligibility and existing snow/seasonal behavior remain unchanged. Descriptions appear in terrain dropdown item tooltips.
5. Ensure the generator preview and any terrain-dependent gameplay/preview classifications understand the new profile where relevant. Do not infer movement cost, slope blocking, cover, or forest density from a pigment. Existing overlays and authoritative terrain remain separate.
6. Validate the same saved map in editor/review/battle and after reopening. Check material family switching, grid, snow coverage, day/night, mist, flat/heightfield seams and unchanged navigation. Follow minimal validation policy; owner handles visual/performance acceptance.

## Performance and layering contract

Ground is still one existing material across flat and sculpted ground, with existing terrain chunk geometry, shared static noise, mipmaps and baked battlefield exposure. No extra nodes, mesh layers, passes, per-frame CPU lookups or simulation work are introduced. Enabled composition adds one mask texture sample in the existing ground shader; disabled composition skips the sample. Cached scene-local material instances are retained when switching profiles within a family.

TERRAIN-LAYERS1 blends Base / Layer1 / Layer2 in one opaque shader. TerrainCompositionSettings persists seed, stable layer IDs and independent coverage, size, edge blending, opacity and opacity variation. TerrainLayerMask builds one bounded 256 × 256 RGBA8 map-local texture from seeded domain-warped multi-octave noise. Patch size is relative to map width; coverage is an approximate pre-blend/pre-overlap quantile, 0 disables, 100 covers the map. Layer2 blends over Layer1. Opacity variation is a smooth independent regional field, not separate translucent meshes. RG store final colour weights; BA retain raw region membership before opacity for future generation-time habitat sampling. Mipmaps smooth distant views; the same normalized map coordinates are used in preview and runtime. The generator preview is illustrative, not an exact shader render. Saved maps rebuild deterministic derived masks on load; cache the texture for unchanged composition during editor grid/terrain refreshes. Never sample this mask per soldier or infer collision from colour. Legacy maps with no composition retain their saved terrain choice but use the new clean natural pigment default. No terrain-specific scenery weighting or additional rocky/earth assets in this pass.

## Legacy compatibility

Existing scenes and levels still serialize the exact original BaseTerrain enum values. Unknown enum values retain the previous non-industrial slate rendering fallback; catalogue lookup by unknown string ID returns null so future consumers can choose an explicit compatibility policy. No authored scene conversion is required. Existing climate defaults/order and numeric picker IDs remain unchanged.

## Clean natural surfaces

The shared NaturalEarth material defaults to `surface_noise_enabled = false` for all natural earth, grass and snow profiles. It skips the legacy soil tone/contrast, fine grain and gravel relief samples on plain non-snow ground. Pigments use the midpoint of the authored earth/shale colours; map-local layer masks, opacity, slope/height shading, grid and exposure are unchanged. Snow keeps its existing broad coverage noise, but its internal pigment variation is disabled too. To deliberately restore the old detailed finish, enable the material's authoring-only flag. Do not conflate this with the independent composition mask or change specialized slate/industrial panels.

### Subtle grass grain (TERRAIN-SURFACE2)

Grass Terrain, Dry Grass and Rich Grass author a separate low-contrast GrassGrain strength in NaturalTerrainPalette (.12, .13 and .10). The existing mipmapped soil texture is sampled once at a finer world-space scale (.14) for this pigment-only finish. Layer weights blend grain strength with the palette; non-grass profiles default to zero. This does not re-enable the old broad mottling, fine/gravel detail or change layer regions. The strength is a multiplier, not an opacity percentage; at .12 the theoretical brightness range is ±6%. Mip filtering softens the grain in distant views. No new texture, mesh or simulation work. Legacy detailed finish and winter paths remain separate. Owner visual tuning pending.

## Textured sand (TERRAIN-SAND1)

**Status** — Source implemented. Owner visual and GPU acceptance pending.

Select any sand style in **New Level** or **Map Settings → Base Terrain**.
In the procedural generator, use either temperate climate and select a sand base
to enable sand choices in **Terrain Composition**. The two temperate climates
keep their default terrain, forest species and vegetation rules. Snowy / Arctic
keeps its winter terrain list. The manual selectors expose all five sand styles.

Sand profiles use [SandSurface.tres](RENDERING/SandSurface.tres) and its dedicated
opaque shader through the existing scene-local material provider. Flat ground
and sculpted chunks use continuous world coordinates at the same scale.
Gentle ground uses the top projection. Steeper faces blend in side projections.
The material uses the existing natural ground slope shade, height tint, grid,
map boundary, shared battlefield exposure and weather rendering. Its finish is
fully matte, with profile-specific pigment relief and no specular response.

The [catalogue](TerrainCatalog.cs) owns the palette and preview colours and
the [profile](RENDERING/SandSurfaceProfile.cs) binds texture path, texture scale,
grain strength, ripple scale and strength, colour variation, surface relief,
anti-tiling strength and pebble density. Scale is in repeats per world unit.
Relief and pebble density affect the surface texture only. The defaults share
one cached packed tile. **SandSurfaceTile.png** is an original 1024 × 1024 asset
procedurally authored for this milestone with seed 44137, using periodic
multiscale grain, warped harmonic crests and wrapped irregular pebble stamps.
It contains no third-party imagery. The linear data channels are R grain,
G ripple signal, B regional tone and A pebble mask. Use seamless channels,
lossless import, mipmaps, repeat sampling and disabled alpha processing.
Treat the alpha channel as pebble data.

The existing seeded layer mask supplies coverage, patch size, edge blending,
opacity and opacity variation. A sand base accepts sand in either overlay slot.
Natural Earth and grass retain their existing composition group. Snow and slate
are base-only. The shader crossfades complete sand finishes at their authored
world scales, and Layer 2 blends over Layer 1. The 2D preview shows indicative
palette blends. Generator 3D review, editor and battle use the shared shader.
Existing saves use the base enum and stable layer IDs. For a plain comparison,
disable both generator layers. Select a different base to compare ground
families.

To add a sand variation, append an explicit base enum value and register one
stable lowercase ID with its sand profile, preview colour, description, climate
eligibility and slots in the catalogue. Use the shared packed tile or supply a
compatible texture path. Avoid special cases in the generator or renderer.

Each contributing profile uses up to three texture reads per active projection,
plus one shared mask read when composition is enabled. The highest sampling
cost occurs where both layers overlap on steep faces at close zoom. Fine detail
fades by screen footprint, and faceted slopes can show projection changes along
triangle edges. Check flat and sculpted maps at several sizes and zooms, including
chunk joins and Golden / Pale / Rocky blends. Compare day, night and mist,
grid and painted overlays, then save and reopen and playtest the same map.
Measure GPU frame time with the same map, camera and armies for a plain sand
base, layered sand and an existing terrain family.

## Functional and specialized terrain (TERRAIN-CATALOG2A)

`TerrainCatalog.Entries` lists all discoverable terrain. `Functional` and `FindFunctional(id)` expose typed functional definitions. Base and composition callers continue to use `All`, `Find`, `ForStyle` and `Eligible`.

| ID | Authoring use | Mechanics |
| --- | --- | --- |
| `marsh` | Existing Marsh paint | Tier-based ground slowdown and sampled terrain depression |
| `road` | Existing Road paint | Map-authored ground speed bonus |
| `forest-floor` | Overlay derived from woodland paint | Appearance only. Woodland membership owns forest rules. |
| `water` | Existing water paint with Industrial or Natural Sandy banks | Existing water blockers and crossing rules |

Rubble retains its own paint and placement pipeline. Natural shoreline is a water bank variant. Cliffs, trenches, bridges and hazards retain their dedicated authoring and runtime paths. Functional IDs are metadata and do not replace the saved paint masks or serialized base styles.

## Marsh and road profiles (TERRAIN-CATALOG2B)

`PaintedTerrainProfiles` owns the immutable marsh and road appearance and gameplay values. The catalogue exposes each overlay appearance to the existing paint rebuild. It specifies the shared floor material, shader mode, boundary treatment, mesh offset and render priority offset. At 2B both profiles retained legacy boundaries; MARSH-VISUAL1 switches marsh only to its dedicated organic finish. Edit the corresponding appearance profile for finish changes and keep the existing painted mask authoritative.

Ground movement uses the marsh tier curve (85%, 75%, 60% at tiers 1, 2 and 3+, interpolated between tiers). The height compiler subtracts 0.08 world units per covered sample, up to 0.32. The road profile preserves the 20% default and clamps finite map overrides to 0–50%. The existing movement path takes the strongest slowdown before multiplying by the road bonus. No new saved settings or per-unit catalogue lookups are needed.

## Planned functional terrain and liquids

See [Functional Terrain, Marsh and Liquids roadmap](../../plans/Terrain/TERRAIN-CATALOG-AND-LIQUID-ROADMAP.md) for the marsh redesign and opt-in recessed natural lake geometry. These are planned milestones, not currently available terrain features. Existing base and composition contracts remain authoritative until the relevant implementation is approved.

## MARSH-VISUAL1 — Saturated ground

The registered `marsh` overlay now resolves `WORLD/WORLD_PAINT/MarshSurface.tres` through PaintedTerrainProfiles.MarshAppearance. The dedicated shader uses two isotropic world-space noise scales for stationary irregular puddles, muted mud/moss/shallow/deep pigments, the existing shared mipmapped ground_detail texture (bound at material creation), and small directional wet glints via the shared battlefield highlight helper. Baked battlefield exposure is applied once; no screen/depth texture or reflection camera. Tune the material resource's mud/moss/pool colours, pool_scale (.22), pool_threshold (.54; higher = less water), moss_strength (.55), edge_width (.43 cell), corner_rounding (.37), edge_irregularity (.55), ripple_strength (.018), ripple_speed (.20), wet_glint (.055; zero disables glint). Puddles are shading, not separate liquid geometry. Reopen/rebuild maps to pick up authoring changes. The shared organic floor mesh uses the existing eight triangles per cell and UV boundary mask, with no perimeter distance calculation in surrounded cells. Forest uses the same extracted boundary helper with unchanged parameters; road remains legacy. Marsh retains height offset .028 and effective render priority -12 (before weather/mist), no new mesh views or gameplay work. Existing MarshCells, speed curve, depression, saves and navigation unchanged. Existing maps intentionally receive the new appearance. Owner checks: grass/earth, near/far, day/night, fog, sloped edges, adjacency to road/forest/water and save/reopen. Source implemented; shader import and visual acceptance pending.


## TERRAIN-ROLLING2 — Procedural height controls

Elevation spread changes the scale of seeded terrain features and flatness
regions. Terrain smoothness rounds the continuous broad height function
before sampling. Both are generator-only controls for every terrain material.
Use the [terrain guide](README.md#terrain-rolling2--elevation-spread-and-smoothness)
for the mappings and suggested settings. Final sampled heights continue to
drive terrain meshes, slope previews, and movement classification.
