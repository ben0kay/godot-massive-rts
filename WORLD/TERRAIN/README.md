# TERRAIN — Unified Painted and Procedural Terrain

**TERR1-A is source implemented. Awaiting owner validation in Godot.**

Choose **Preset terrain → Test plateau**, then **Spawn / Reset selected**. The default plateau rises 4 world units and has a 20-unit smooth shoulder. Red starts on or near the raised area in Opposing Lines. Use Movement mode to watch the ranks climb and descend. Rise and shoulder are editable in BenchmarkConfig. The shoulder is kept at least three times as wide as the rise.

The arena builds static 32×32-cell chunks at 2.1-unit sample spacing. The mesh and grounding use the same triangle interpolation. Each displaced soldier is grounded once after movement, trample, and separation. The overlay reports chunk count, setup times, grounding samples and grounding time. Flat presets and painted deployments still use the flat arena. The optional preset wall moves onto the plain in Plateau mode.

The visual stomp ring remains level at its source, so part of it can intersect a slope. Future slope routing should build on the existing OBST1 system.

See the [TERR1 implementation plan](TERR1_IMPLEMENTATION_PLAN.md).

## Command-level authoring

Command levels compile only the chunks around authored hills. The shared surface drives the visible terrain, pointer projection, troop grounding and building placement. [Level setup instructions](../../LEVELS/README.md) cover hill and unit placement scenes. Hills use radius and rise controls in this first pass. The command map still uses XZ obstacle routing on slopes.

## Procedural level authoring

`PROCEDURAL/ProceduralBattlefield.cs` generates seeded elevation samples and `WorldPaintData` for the Level Editor. River Divide keeps the banks level for crossings placed manually with Draw bridge. Units find routes through the generated terrain during play. The editor checks the candidate against the existing world-paint compiler before applying it. Generated maps save the editable output and use the existing terrain rendering and navigation systems in play.

**FOREST-CORE1:** The Forests tab adds core shape following, boundary irregularity and patch allocation controls. The dense share remains a fraction of the existing woodland mask, with deterministic edge-distance ranking, seeded noise and the existing dense obstacle budget. Compact legacy growth is preserved at zero shape/irregularity with Largest woodland first. Editor defaults are 85% shape, 25% irregularity and Proportional allocation; direct generator callers retain legacy optional defaults. Dense forest zero bypasses the selection pass. Saved maps retain normal regular/dense paint cells; no runtime or tree-spacing changes.

## Tiered elevation

The Tiered Elevation tool writes absolute plateau heights with blended edges to the same samples as Organic Elevation. The default levels are 0, 3, 6, 9, 12, 15 and 18 world units. Edit `CommandTerrain.ElevationTierHeights` to customize the brush targets. Saved terrain and gameplay use the sampled surface.

## Elevation combat

**TERRAIN-COMBAT1 is source implemented.** Eligible ground attacks deal up to 10% less damage uphill and 5% more downhill. The modifier ramps from zero at 0.5 world units of height difference to full at 6 units. At the default 3-unit tier spacing, an attack one tier uphill deals about 4.55% less damage, and an attack one tier downhill deals about 2.27% more. Organic terrain and ramps use the same sampled heights. See [attack eligibility](../../GAMEPLAY/COMBAT/README.md#elevation-combat).

## Geothermal vents

Vents are neutral terrain objects. Their default cycle is 8 seconds dormant, 2 seconds warning, and 1 second erupting. The eruption launches nearby ground units below Tier 4 once. Launched units temporarily suspend their ground movement and attacks while retaining their orders. Landing uses the shared terrain and movement blockers. Damage defaults to zero. Vents use the soldier spatial grid and track only active launches, with up to 32 vents per map.

**GEOTHERMAL2A — Source implemented / awaiting owner validation.** The vent is a dry pressure geyser, with a dark central mouth, asymmetric fractured stone, seeded rock variants (0–2) and a feathered ochre/chalk mineral stain sampled on the terrain. No lava or emissive core. Shared NaturalStone lighting, three cached rock tiers using existing scenery zoom/rock override, and shared baked ground exposure. Visual scale is sqrt(effective radius / 7); the stain is additionally bounded relative to the hazard radius. The editor's pick radius, steam billboard dimensions and radius ring follow changes immediately, including undo/redo. Existing saves default to variant 0; newly painted vents select a deterministic position-based variant, editable when selected. The stain is sampled on a small radial mesh; steep or sharply stepped terrain may require visual follow-up. The existing single-billboard steam shader retains its cycle and animation, with neutral dust/steam tint and size only changed. No additional collision, navigation rebuild, damage, launch, cycle, radius cap or procedural field changes. GEOTHERMAL2C (mechanics) remains separate.

**GEOTHERMAL2B — Source implemented / awaiting owner validation.** One GPU billboard per vent now depicts a rising narrow air/steam jet, turbulent expanding plume, dusty foot and shader-only angular grit (full LOD eruption only), scaled by radius and launch strength. Uses existing battlefield exposure; no emission, lava, lights, particle nodes or gameplay changes. At flat/strategic LOD hide idle/warning plume and retain reduced eruption feedback; simplified tier omits fine turbulence/grit. On the existing launch event emit one neutral 0.48-second pressure ring to the actual hazard radius through the battle-local ShockwaveRenderer (ring only; shared 256-impact cap; ring may clip steep terrain). Both tactical and Fortress paths wired. Selected vent can preview warning + eruption or eruption only, using authored durations and the same shader/ring provider; stop/deselect/removal clears preview. No saved preview state. EnableGeothermalEffects in WORLD/WORLD_PAINT/SceneryLodSettings.tres defaults true; false disables only cosmetic plume and ring, not the established hazard or 2A static formation. Reopen map/battle to apply. No new battle per-frame CPU loop; shader TIME retains existing independent animation. Owner check day/night, radius/strength extremes, LOD, preview cancellation, battle launch and FPS. GEOTHERMAL2C and procedural fields not implemented.

## Defensive trenches

Trenches cut the compiled heightfield without baking over authored elevation samples. A trench has a floor and two ramps. Movement-only side blockers direct infantry to the ramps. Tier 1 units can use the interior while larger units route around it. Trench membership is spatially indexed, and direct projectile sweeps near the excavation check the sampled terrain. Tier 1 concealment ends on ramps and is suppressed for two seconds after firing. Ground enemies in the trench can detect its occupants. Overhead attacks still use their normal damage rules. Up to 16 trenches may be authored per map.

## Natural Earth base terrain

**EARTH1 — Source implemented / Awaiting owner validation.** Choose Natural Earth in the Level Editor's new-level selector (initial selection) or Map Settings. It is a visual-only preset alongside Industrial and Steel Slate; old serialized enum values remain unchanged. The same world-XZ material covers the flat ground and sculpted terrain chunks, so editor, map briefings and tactical battles use the saved choice. The forest floor and existing scenery overlays remain separate.

[Material](RENDERING/NaturalEarth.tres) exposes cool soil palette, broad patch scale/contrast, fine soil detail and gravel scale/coverage. The legacy mottled soil and gravel detail is now disabled by default across the shared natural ground shader (`surface_noise_enabled = false`). Plain natural profiles use their midpoint pigment, with optional organic terrain layer masks and existing slope shading. The old detailed surface remains an authoring-only material opt-in; winter still samples its existing broad snow coverage mask. No extra geometry, lights, per-unit work or texture updates during play. The editor grid and boundary remain available. The dedicated Benchmark's slate lighting comparison is unchanged.

Owner checks: compare flat and elevated maps at normal zoom and close-up; confirm no visible slab/grid pattern with Show grid off, forest/road/trench overlays remain intact, save/reopen and actual battles match, and compare GPU frame time at identical zoom/settings against Industrial.

The procedural rock controls preserve the original large stepped outcrops and optionally add compact scattered deposits and separated fringe satellites. All placements use the same seeded world-paint grid, protected deployment/fortress rules, water/cliff exclusion and existing rectangle/cell budgets. The extra controls do not change runtime obstacle compilation or saved map formats.

**Procedural liquid bodies:** Optional coverage, size and elongation controls add separated ponds and narrow channels on all presets. The preset river and cliffs are resolved first; water is reserved before rock and forest placement. Seeded stepped shorelines preserve the existing shared rock/water rectangle and cell limits, with preview feedback for unmet coverage. Generated bodies use normal water paint, including its slope-following surface, ground movement/building restriction and clear projectile sight. Coverage zero bypasses additional generation.

**RIVER-SHAPE1 / LAKE-SHAPE1:** Liquids adds meander frequency (30%), width variation (40%) and bank irregularity (20%) for River Divide, and body irregularity (25%) and branching (15%) for extra lakes/channels. The new river path samples a continuous seeded curve into connected cell columns, reduces profile resolution when needed to fit the existing obstacle budget and flattens bridge landings using the accepted bounds. The preview reports simplification. Lake shapes use asymmetric connected cross-sections with tapered lateral fingers; rejected shapes retry within the original cell/rectangle and attempt limits. Zero all new river sliders or both lake sliders for their respective legacy algorithms. Direct generator callers default to legacy. Both bank styles work unchanged; no runtime geometry or saved format changes.

**Procedural flatness coverage:** Elevation remains the vertical relief strength (0–24). The independent whole-map flatness target (0–100%, editor default 65%) counts mandatory flat areas first, then selects broad coherent patches using a seeded low-frequency mask and blends slopes at their boundaries. The mask does not redistribute or amplify height; the remaining elevated patches keep the original relief formula. Zero adds no flat patches, 100% clears base relief, and separately authored cliffs remain independent. The preview reports the approximate zero-height sample share, not a guaranteed surface-area measurement. No runtime work or saved-map format changes.

**WINTER1:** Rocky Snow and Snowfield append stable terrain style IDs 3 and 4. The existing scene-local Natural Earth material reuses its static soil/gravel noise with a snow mask, preserving grid, slope shading, map boundaries and battlefield lighting. SnowCoverage is exported on CommandSandbox (default .85). Existing style IDs and saved maps remain compatible. Procedural settings select climate and style; generated maps persist style and coverage on the existing scene root. See editor guide for controls.

## Battlefield lighting

Earth, trench and terrain paint overlays use the existing baked exposure
`battlefield_surface_light`. Keep their authored pigment, grid and alpha
logic in the owning shaders. Slate and industrial terrain use the normalized
world-space direction from `BattlefieldLighting` for both directional sheen
terms. Rotating the light now rotates those terms. The night sheen uses the
same elevation as the directional light, replacing the previous fixed,
shallower moon vector. The daytime default axis is the same. Keep procedural
pattern axes independent of the light. The Benchmark shadow receivers retain
their separate comparison path and original gains.

Cliff rock keeps its clamped directional gain, baked floor and compatibility
moonlight while natural finish visuals are being reviewed. Painted water
shares the half-vector lobe with slate but retains its own facing weight,
ripple normals, sky/shore exposure and darkness-scaled highlight.

**Procedural tree spacing:** Preview reports regular and dense area from the
forest cell sets and visual tree counts separately by woodland family.
Species-aware placement runs after woodland assignment, and Generate, Test
Clash and save/reopen use the same stored trunk positions. See the
[scenery authoring guide](../SCENERY/SCENERY_AUTHORING.md#species-specific-procedural-tree-spacing)
for defaults, compatibility and the generation toggle.

## TERRAIN-CATALOG1 — Shared terrain profiles

See the [Terrain authoring standard](TERRAIN_AUTHORING.md) for stable IDs, descriptions, compatibility slots, climate filtering and legacy-save requirements. The five existing styles now resolve through TerrainCatalog for editor choices and material binding. No visual changes, new profiles, layers or navigation changes are included. Source implemented; awaiting owner validation.

## TERRAIN-LAYERS1 — Organic terrain composition

Source implemented, awaiting owner validation. The procedural Terrain tab has two optional compatible natural terrain layers, with coverage, patch size, edge blending, opacity and opacity variation. Three lightweight Grass Terrain/Dry Grass/Rich Grass profiles share the Natural Earth shader. A deterministic 256² map-local mask blends pigments in the existing opaque material; no additional meshes or simulation work. Saved scene roots retain layer IDs/parameters/seed, not a generated texture. See [Terrain authoring](TERRAIN_AUTHORING.md). Legacy maps and specialized slate/snow ground remain unchanged. Future scenery integration is separate.

**TERRAIN-SURFACE2:** Natural grass profiles use one subtle fine-grain pigment sample at .14 world-space scale with catalogue-specific strength (.10–.13); legacy mottling remains off. Grain blends with terrain layers and fades through texture mipmaps at distance. Non-grass profiles retain their clean finish. Source implemented; awaiting owner visual validation.

## TERRAIN-SLOPE1A.1 — Natural slope analysis foundation

Source implemented; awaiting owner validation. `TerrainHeightField.SlopeDegreesAt` reports the inclination of the grounding triangle. `BuildNaturalSlopeMask(bounds, maximumSlopeDegrees)` is an on-demand pure analysis of already compiled natural samples, using both actual triangle gradients and the 2.1-unit sample spacing, clipped to positive-area intersections with playable bounds. Sparse global native cell keys carry separate Near/Far bits for slopes strictly above the threshold; these are not world-paint cells or movement blockers. Flat base terrain returns an empty mask. Call only on finalized heightfields after flatness and other height shaping. SLOPE1A.2 now invokes analysis for enabled procedural candidates only; no runtime caller, per-frame work, new saved data or movement restrictions. A.3 displays the preview. Authored plateau, trench and bridge rules, conversion to exact movement occupancy and invalidation are subsequent integration work. Existing grounding, combat, habitat, terrain geometry and authored maps are unchanged by this foundation.

## TERRAIN-SLOPE1A.2 — Procedural controls

Source implemented; awaiting owner validation. Terrain → Natural cliffs provides Automatic natural cliffs (on for new generator dialogs) and Max. slope (15–75 degrees, 5-degree steps, default 40). The slider is disabled when analysis is off; True Random rolls its angle but preserves the toggle. Changes invalidate the existing preview candidate. After final natural samples are compiled, Generate computes the sparse native-triangle mask only when enabled and retains it on Candidate.NaturalSlopeMask (null = disabled, empty = analyzed with no steep triangles), with MaximumSlopeDegrees. Direct Settings callers default to disabled. Existing preview colors, authored cliff geometry, paint, saves and live movement remain unchanged. Analysis is generation-only, not an actual obstacle field. Returning from generated review retains the dialog settings. A.3 will display proposed traversability; authored overrides and runtime enforcement remain later passes.

**FOREST-PRESETS1:** Four optional new forest distribution patterns share the existing ranked forest-cell coverage, blockers, dense cores and scenery systems; no battle processing or save changes. See [Scenery authoring](../SCENERY/SCENERY_AUTHORING.md#forest-layout-presets-forest-presets1). Original patterns remain unchanged. Source implemented; awaiting owner validation.

## ROCK-PRESETS1 / ROCK-SHAPES1 — Rock pockets

Rocks tab: Natural Pockets (default), Clustered Pockets, Mixed Pockets, Rocky Trails and Peripheral Pockets. Outcrop density controls count (20% default, up to 18 or 24 in Mountain Pass), not map coverage. Pocket size 30%, Size variation 50%, Pocket separation 65%, Ridge tendency 20%, Irregularity 40% control compact connected shapes; the maximum main footprint is bounded at 30×18 paint cells (actual occupied cells fewer). Pockets reject clipping/overlap and preserve a gap of 1–6 cells. Ridge tendency stretches individual pockets while keeping them separated. Rocky Trails distributes disconnected pockets along a winding path rather than drawing continuous walls.

Outcrop fringe (0% default) scales detached detail counts with the main formation area. Fringe spread (50% default) controls distance from the actual exposed perimeter, not its bounding box. Near groups contain 2–4 connected cells, farther groups taper to singles. At least one empty cell separates detail from all rocks. Isolated rocks replaces Small rock noise in the generator; 0–5%, 0.1% steps, default 0, at most 4–12 independent groups depending on map size, usually one cell, occasionally 2–3. Percentage is a density control, not map area. Isolated groups avoid the main pockets and each other. All are real rock obstacle cells, not decorative stone props. Existing cell and exact rectangle caps (including River Divide allocation) remain; preview reports accepted/requested counts and shortfalls. Legacy direct Settings callers without RockPockets retain the old algorithm. Saved maps unchanged; new generator defaults intentionally change rock generation. All work is generation-only. No elevation bias, new gameplay systems, shaders or LOD changes. Owner checks: several seeds/sizes, high ridge, fringe at low/high spread, isolated-only, crowded water and fortress maps, verify navigable gaps and saved map reload. Source implemented; Godot acceptance pending.

**WOODLAND-CLEARINGS1:** Generation-only interior woodland openings with actual connectivity and two-cell collar checks. See [Scenery authoring](../SCENERY/SCENERY_AUTHORING.md#woodland-clearings1--interior-openings). No save or navigation changes beyond normal forest paint membership. Source implemented; awaiting owner validation.

### TERRAIN-SLOPE1A.3 — Proposed traversability preview

Source implemented. In the procedural preview selector, choose **Natural cliffs / traversability** and refresh Preview. Yellow starts at 75% of the selected maximum angle; red marks pixels whose centres fall on a native triangle above that maximum. Water, rocks and authored cliffs have separate colours. The count is of native cells containing steep triangle area. The percentage uses horizontal triangle area clipped to playable bounds, including triangles that fall between preview pixels. Disabling analysis clears proposed restrictions and shows neutral ground. This preview describes potential slope restrictions only. Ground movement and saved levels retain their current rules.

### TERRAIN-SLOPE1B.1 — Natural slope occupancy compiler

Source implemented and dormant. The compiler consumes a finalized heightfield and reuses the native Near/Far slope analysis. It rasterizes all positive-area overlaps into one-world-unit tiles, clips the result to playable bounds and merges with the shared obstacle cell compiler. Boundary tiles can conservatively extend the blocked area by less than one tile along each axis. Fully contained authored plateau tiles and explicitly supplied crossing footprints take precedence. Partial tiles remain conservative. Existing cliff rims, trench obstacles and water/rock masks stay separate.

The compiler returns movement-only rectangles with `NaturalSlope` provenance, native cell and triangle counts, occupancy and rectangle counts, and compile time. It refuses the entire result above 65,536 occupied cells or 4,096 exact rectangles per slope profile. On overflow the exceeded count is a lower bound and the error suggests how to revise the map. The limits are independent of rock/water paint and route candidates. No live callers or save changes are present in this phase. Integration requires owner validation of the preview and representative bounded routes.

### TERRAIN-SLOPE1B.2 — Per-unit movement integration

Source implemented and dormant. Ground unit resources expose **Maximum Slope Degrees**. The compatibility default is 90°, which adds no slope restrictions. The generator's **Preview angle** helps inspect finalized slopes and has no effect on heights or unit traversal. C owns the unit-based preview, map opt-in, placement lifecycle and safe activation.

The shared loader can compile one movement mask per distinct ground-unit angle and reuse it through existing obstacle refreshes. Bridge decks and authored trench floor/ramp corridors take precedence within their footprints, while their original terrain obstacles retain their own rules. A slope field forces bounded routing and is filtered by angle and size tier for movement. Cover and projectile fields do not receive slope rectangles. The existing per-mask limits remain in force, with an aggregate ceiling of 16,384 slope rectangles (four times the per-profile budget). Overflow rejects the compile. **Enable Natural Slope Movement** defaults off in `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`. C adds the map and placement contract described below.

### TERRAIN-SLOPE1C — Map opt-in and placement validation

Source implemented, awaiting in-game acceptance. Generated maps carry the **Natural cliffs and unit slope limits** choice into Review, Finalize and saved level metadata. New blank levels default on; existing saved levels retain their setting (legacy metadata without an explicit value remains off). Toggle it under **Map Settings → Map → Use unit slope limits on this map**. The generator can preview the custom angle or a selected ground unit's **Maximum Slope Degrees**. A 90° unit has no slope restriction. Preview colours show raw slope potential before exact occupancy, footprint clearance and authored crossing rules.

**Enable Natural Slope Movement** in `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` is currently enabled; the C# fallback remains off. To validate on an opted-in map, configure ground units with distinct limits and reopen the editor or battle after changing the shared setting or unit definitions. The angle is unit-owned and no preview threshold is saved. Slope occupancy is derived from the final terrain revision, map bounds and compiled bridge openings. Editor height strokes validate at commit. Undo/redo, bridge edits, trench/cliff changes and map resizes refresh derived validation without a per-frame slope scan.

Active slope fields participate in placement, combat movement, reinforcement entry and fabrication clearance. Invalid authored positions and overflow produce actionable editor, save or battle-entry errors. Authored placements stay where they were saved. Construction rejects footprints overlapping a restricted slope. Use the same opted-in map to compare a tank and infantry at the same hillside, cross a fitted bridge, check Red entry, and verify save/reopen and undo/redo before changing the global default.

### Uphill movement speed

Ground movement uses the incline in the direction of travel on the current terrain triangle. The uphill penalty ramps from the existing 2% grade dead zone to its cap at a 20° incline. Tier 1 caps at 20% slowdown, tiers 2 and 3 at 30% and 40%, and tier 4 and above at 50%. Fractional tiers interpolate. This affects speed wherever a unit can walk and operates independently of the optional Maximum Slope Degrees traversal restriction. The existing downhill bonus is retained.

### TERRAIN-RUGGED1 — Terrain ruggedness

The procedural **Terrain ruggedness** slider blends the existing foothill detail toward sharper, seeded ridges. New generator dialogs start at 30%, and True Random varies the slider. At 0%, the same seed and settings reproduce the original height formula. Elevation still sets relief strength. Flatness and river/fortress protections still fade the full height result, and elevation zero or 100% flatness keeps the base flat. Final height samples drive the slope preview and movement compiler. Existing saved maps keep their authored height samples.

### TERRAIN-SLOPE2A — Exposed slope material

The shared `WORLD/TERRAIN/RENDERING/NaturalEarth.tres` material exposes **Slope Material Enabled**, the gravel and rock start angles, the full rock angle, strength and exposed rock colour in Shader Parameters. Defaults are on, 18° for initial gravel, 34° for initial rock, 58° for full rock blend and 85% strength. Changes apply on map or material reload. The angles use world-space face inclination independently of unit traversal.

The opaque Natural Earth shader blends the already-composed terrain palettes into gravel and exposed rock, with one mipmapped detail sample on affected surfaces. It layers snow over the finish and retains existing baked face shading, shared battlefield exposure and weather compositing. Mask composition, terrain geometry, foliage and movement are unaffected. Turning the material setting off restores the existing finish.

### Procedural elevation shape and shelves

**Elevation shape** defaults to **Hills and ridges**. **Gentle rolling** uses the same Elevation control with broader seeded contours, reduced relief and softer fades at reserved flat areas. Ruggedness is available in Hills and ridges mode. **Elevated plateaus** defaults to 0% and widens flat shelves at higher elevations as it increases. Its percentage controls shelf width within elevation bands. Flatness coverage still reserves flat base ground. Generated shelves use the terrain heightfield, so their sides and access depend on the final profile and unit slope settings.

Existing seeds retain the earlier height formula with Hills and ridges and zero elevated plateaus. Water and fortress protection envelopes still apply. Both shaping controls run before sampling and natural slope analysis. If Finalize cannot open the generated map, the review stays open and displays the error alongside Back.

**World-scale terrain** is an opt-in checkbox next to Elevation shape. It uses a fixed 1024-unit sampling width for the hill, ridge, rolling and flatness patterns. A smaller battlefield samples a smaller window at the same scale. Flatness still targets a percentage of the selected map, Mountain Pass still places its corridor relative to the map, and river/fortress protection still uses the chosen layout. Smaller maps may show part of one large feature and can differ from a literal crop when those local rules apply. The checkbox is off by default and True Random leaves it as selected. The generator saves the resulting terrain height samples.

### TERRAIN-ROLLING2 — Elevation spread and smoothness

**Elevation spread** and **Terrain smoothness** both default to 0%. That
combination keeps the previous height formula. True Random rolls both
sliders, and Back from review keeps their values. Existing maps store sampled
heights and open as authored.

Spread divides both normalized elevation coordinates by `4.5^s`, where
`s` is the slider fraction. Broad hills, foothills, ridges, and the flatness
mask are sampled at the wider scale. The multiplier is 1× at 0%, about
1.46× at 25%, 2.12× at 50%, 3.09× at 75%, and 4.5× at 100%.
World-scale terrain still chooses the 1024-unit starting scale. Spread does
not change the vertical multiplier. A different sampled region can still
contain different local peaks, and extreme width can show only part of a hill.
The existing World-scale influence on Gentle rolling relief on smaller maps
is retained for compatibility.

At smoothness fraction `t`, the broad noise sample has weight `1 − 0.5t`
and its four axial neighbours, each .075 normalized coordinates away, have
weight `0.125t` each. Hills and ridges also scales its detail by `1 − 0.75t`.
The flatness mask keeps its area cutoff and widens the transition by up to
75% where the sampled range has room. Fortress areas and river approaches
retain their existing geometry rules. Flatness at 100% still yields a flat
base. Elevated shelves and Mountain Pass retain their authored shaping and
may still introduce steeper contours.

For broad rolls, start with a 384 × 384 Open Plains map, Gentle rolling,
Elevation 10, spread 65%, smoothness 80%, flatness 0%, shelves 0%, and
World-scale off. Compare the same seed at higher Elevation to increase
relief. Check 256, 384, 512 and 1024 maps and inspect the final slope preview.

### Dense forest growth

For the same seed and other forest settings, the dense slider grows a stable core order. Proportional mode uses each woodland's full size, and Every Woodland seeds sizable patches before expanding them. Beyond the guaranteed one-rectangle-per-cell budget, the generator commits only fixed, verified growth steps and stops at the first step that exceeds the exact dense-forest obstacle budget. This can cause the slider to plateau on fragmented maps. It preserves the previous accepted cores and keeps the total forest coverage independent.


**2026-12-04 capacity update:** Natural slope rectangle ceiling is 4,096 per distinct angle and 16,384 combined; occupied-cell ceiling remains 65,536 per angle. Route candidate and rock/water/forest limits unchanged. Procedural Preview's right-hand information panel shows rock/water rectangles before bridges, dense forest rectangles, and bounded per-catalogue-angle natural slope rectangle/cell estimates and aggregate usage when slope analysis is requested. The preview compiles generated height samples without final review crossing/plateau overrides, so these are estimates of final geometry; overflow is shown as a lower bound or unavailable, not a truncated valid field. Final review still authoritatively validates. Owner validation pending.


### TERRAIN-SAND1 — Textured sand

Golden, Pale, Red, Rocky and White Sand are available as base terrain. The
temperate generator can layer sand profiles using the existing seeded region
controls. See the [sand authoring standard](TERRAIN_AUTHORING.md#textured-sand-terrain-sand1)
for material settings, texture provenance and owner validation.
