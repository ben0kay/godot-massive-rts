# Standalone Campaign Level Editor

Open `UI/Editor/LevelEditor.tscn` in Godot .NET and press **F6**. Choose **Skirmishes**, **Campaign**, or **Fortress Defense** first. Skirmishes offers **Clash**, **Offense**, and **Defense**. Campaign shows all registered story levels together in Campaign order. Existing Campaign levels save back to their original catalogs, and new Campaign levels use the default Campaign catalog. Each available level appears as its own button in a wrapping grid; click a level to open it directly, or click **+ New Level** and choose **Blank** or **Procedural**. The picker does not use a level dropdown or scroll container. Hover a numbered level to see its custom name, if one is set. **Game Editor** returns to the hub, and **Return to current level** resumes the active map. The editor saves source assets when running from the editor build.

- Select a saved level to see its tactical preview and **Map Intelligence** beside the level list. Select **Load** to edit it. The preview is rebuilt from saved map data, including on older levels. **Army Intelligence** shows painted starting formations by faction and unit type.
- **Blank maps:** Newly created blank levels enable unit slope limits by default. Change this under **Map Settings → Map → Use unit slope limits on this map**; the shared simulation master must also be enabled. Existing saved levels retain their setting, and procedural maps retain the generator's own choice.
- **RIVER-SHAPE1 / LAKE-SHAPE1:** Liquids → River settings adds Meander frequency (30%), Width variation (40%) and Bank irregularity (20%) for River Divide. Liquid settings adds Body irregularity (25%) and Branching (15%) for additional bodies. All new controls are included in True Random. River profiles remain connected and flatten actual bridge landings; complex profiles may be simplified for the existing obstacle budget, and extra lake coverage can fall short. Zero the respective new sliders to restore legacy shapes. Both bank styles are supported.
- **WATER-SHORE1:** Liquids → Shoreline appearance offers Industrial walls and Natural sandy (default for new procedural maps). Shoreline width 0–100% maps to 0–6 world units (default 50% = 3 units); blending defaults to 65%. Both rivers and lakes share the saved appearance; the natural bank is a cosmetic terrain overlay and does not alter water cells, bridges or movement. Existing maps retain industrial walls. Preview approximates the bank; Generate opens the actual 3D view.
- The procedural setup uses six tabs (Terrain, Liquids, Forests, Rocks, Scenery, Habitat). Switching tabs keeps all settings and the current preview candidate; the master seed and map size controls, True Random, map preview, Map Intelligence and Preview/Generate/Cancel stay visible. True Random rolls the seed, all generation sliders and numeric tuning fields across tabs (including inactive ones), and habitat enable, keeping map size, climate, layout and other author-selected dropdown choices. It refreshes the preview once and uses the usual validation. The preview occupies the larger share of the window, with wheel zoom, left/middle drag panning, +/- and Fit (100–800% of fitted size). Map Intelligence sits beside it on wide displays and below it on narrower ones. Decorative layers open directly on Scenery, habitat controls on Habitat, and preset-specific river/cliff settings on Liquids/Terrain respectively. Back from generated-map review restores the same dialog and selected tab.
- **Procedural** starts a new Temperate map with **Open Plains**, **River Divide**, **Mountain Pass**, or **Cliffs**. Set a seed and map size (192–1024), tune elevation and scenery, and select **Preview** to inspect the candidate. Elevation (0–24) has a compact editable number field with a live, approximate description for every integer, from Completely flat to Maximum relief. Descriptions also update with True Random and are not a guarantee of actual terrain shape or traversability. Elevation sets vertical strength independently of **Flatness coverage** (0–100%, default 65%). Flatness reserves broad seeded patches of zero-height base terrain, counting existing mandatory flat fortress space and river landings first, then gently blends the remaining hills into those plains. Zero flatness adds no extra flat patches; 100% flattens the base heightfield. Explicit Cliff preset structures are independent. The preview estimates flat base terrain from the share of zero-height samples; mandatory flat areas and subtle heights can make this exceed the requested percentage. Terrain and eligible scenery can extend to all map edges; no fixed flat deployment bands are reserved. Existing saved maps are unchanged, but regenerated seeds may differ from older versions. Choose **Scattered Groves** for smaller patches or **Large Forest** for a sweeping woodland with a broken fringe. FOREST-PRESETS1 adds **Mixed Woodland** (one dominant forest plus smaller groves), **Twin Woodlands** (two broad regions), **Forest Belt** (winding band), and **Peripheral Woodland** (edge-focused woodland and open middle). The Forest coverage slider targets a percentage of the whole map, with space left around any starting fortress. The Dense forest slider selects 0–100% of that generated woodland (default 0%), without adding forest area. **Core shape following** (default 85%) blends compact pockets with the deepest woodland cells, following elongated and irregular interiors at 100%. **Core irregularity** (default 25%) adds seeded, spatially coherent boundary variation. **Core distribution** defaults to Proportional (by woodland area); Largest woodland first fills the largest patches first, and Every woodland reserves a small core in patches of at least nine cells when budget permits, then allocates the remainder proportionally. Narrow bottlenecks can separate interior cores; no dense cells cross a forest boundary. Select Largest woodland first with both new sliders at 0% to reproduce the original connected pocket algorithm. The controls are inactive when Dense forest is zero; all six forest patterns support them. Darker green marks dense forest in the preview, which reports total forest coverage, the dense share and regular/dense map coverage. Existing paint and dense obstacle budgets can limit the achieved coverage or share, with an explicit warning. The collapsible **Rock settings** section uses the ROCK-PRESETS1 / ROCK-SHAPES1 pocket controls documented below. The generator reserves part of the existing obstacle budget for requested detail, so high detail may reduce the number of large outcrops that fit. The preview reports actual/requested formation counts and any shortfall. **Map & terrain**, **Forest settings**, and preset-specific river/cliff controls are also collapsible. The enlarged dialog scales to the viewport; the preview uses up to 512 pixels per side so individual cells remain visible on large maps. The separate collapsible **Liquid settings** section works on every preset: Liquid coverage targets 0–25% additional map area (default 0%, disabled), Liquid body size controls typical pool size (default 40%), and Liquid elongation interpolates from round ponds (0%) to long narrow meandering bodies (100%). Additional water is placed after the preset river and cliffs, before rocks and forest; it avoids the fortress area, cliffs and existing water. Actual extra coverage and body count are shown in the preview, with shortfalls reported when land, shape or shared obstacle limits intervene. It uses the existing editable water paint and slope-following liquid appearance. River Divide retains its independent width and meander controls and level banks for adding your own crossings with Draw bridge. **Cliffs** generates closed Cliff Painter outlines with raised tops and rock faces. Use Cliff density to choose how many to attempt. The preview reports the number that fit. **Generate** opens a read-only 3D review of the previewed map. Use the Camera panel for yaw, tilt and top-down view, WASD or arrows to pan, and the mouse wheel to zoom. **Back** restores the same generator window and settings. **Finalize** opens the candidate for editing, with the usual unsaved-changes confirmation if it replaces an existing session. Terrain, forests, rocks, water and bridges remain editable. Undo removes the generated terrain and paint as one edit. Use the usual save controls when ready.
- Use **Map Settings** for the title, map size, opening camera and mode rules. Fortress Defense uses the existing wave definitions and spawn settings. Enter one wave per line as comma-separated `unit_id=count` pairs.
- Drag rock, water, forest and deployment brushes across the map. Right-drag to erase the selected paint type. Use the placement tools for hills, walls, soldier formations and Fortress structures. Select an object to move, delete or edit its available fields. Use the Undo and Redo buttons beside Save As, or Ctrl+Z and Ctrl+Shift+Z. The buttons dim when their history is empty and during playtests. A new edit clears Redo, and opening another level starts a fresh history.
- Use **Preview Layout** to check the opening view and authored formations. **Test Fortress** runs a temporary copy of the current map with the normal Fortress gameplay systems. Return from Test restores the editing session.
- **Test Clash** on a Skirmish opens the normal tactical deployment and battle HUD on a copy of the current map, skipping the briefing and purchases. Paint any ground unit or aircraft up to the usual simulation limits, then select **Fight**. Expand the upper-right **DEBUG** panel to adjust lighting, fog and haze live, including while paused. The panel and its sections collapse independently, and the body scrolls on shorter viewports. **Time of Day** blends daylight and moonlight, with independently adjustable day and night ambient fill. The playtest starts with the map’s authored darkness. Use **Return from Test** to resume editing.
- Other **Test AutoBattler** modes open an AutoBattler playtest on a copy of the current map. Paint Blue troops inside the authored deployment area with no unit-count allowance, then select **Start painted battle**. The Red army and defenses come from the map. **Edit Blue deployment** resets the fight, and **Return from Test** goes back to the original map without saving test placements.
- **Save As** offers Level001 through Level100 for the current campaign. It creates the level folder, scene and metadata resource. Existing slots require overwrite confirmation. The campaign lists saved numbered levels in numeric order, skipping empty slots. For testing, a profile named `debug` can access every enabled level. Other profiles can access Level001 only. Selecting a level opens its briefing before Deploy loads the scene.
- Overwrites keep recovery copies and a target-path manifest under `.godot/level-editor/`. If an interruption leaves a new level unregistered, inspect that folder before retrying. Keep a copy of recovery files elsewhere before clearing Godot's project cache.

The scene stores shared map nodes and the existing world paint, terrain, placement and wave resources. A AutoBattler additionally stores `AutoBattlerRules`, which defines the Blue deployment cells, count cap and eligible units. An empty allowed-unit list permits all registered units. The AutoBattler scene provides an opening layout preview ahead of CAMPAIGN1. Player deployments, combat progression and rewards belong to later gameplay work.

Fortress Defense uses the existing command scene structure and the shared movement and combat simulation. Loading an older authored scene creates an in-memory editing session. Changes reach the project only through Save. Terrain and paint outside reduced map bounds are retained.

### Deployment layout

- Arrow keys pan the map while the editing canvas is active. **Map Settings…** opens the width and depth setting at the top of the dialog. Select **Apply settings** to resize the map.
- In AutoBattler, choose **Set deployment line**, select X or Z and click the map to place the split. **Flip Blue** reverses which side Blue can use. New maps start with a centered Z split. Existing maps without a saved line retain their painted zones until a split is enabled. Painted Blue zones can further narrow the legal Blue side.
- Under **Unit placement**, click **Place units** and choose **Rectangle fill**. Drag to fill and right-drag to erase. Hold Ctrl through release to evenly distribute the slots using grid and unit footprint spacing. A lower density scale packs soldiers closer, with minimum spacing set by the unit footprint. Each fill is one undoable edit. The top bar shows authored soldier totals and their estimated strength using Battle Rating. Preset Blue strength depends on the army the player eventually deploys.
- Choose a building from the **Defenses** dropdown, then click the map to place it. Options come from the building catalogue. Fortress Defense starts with the selected faction's towers in combat. AutoBattler saves and previews Red towers for the future campaign battle loop.

**Show grid** displays the same 2-unit cells used by grid snapping and painting, with a heavier line every eight cells. It defaults to on and can be toggled independently of snapping. Layout previews hide the grid.


## Paint marsh

Select **Terrain → Marsh** or **Paint marsh** in the tool picker. Drag to paint, right-drag to erase, or enable **Rectangle fill**. Marsh is passable. It slows Tier 1 ground units by 15%, Tier 2 by 25%, and Tier 3 and higher by 40%, with gradual steps between those tiers. Forest overlap uses the stronger speed penalty. Aircraft fly over it normally. Save the level or start an editor playtest to try it.

## Draw bridge

Pick **Draw bridge**, then drag a rectangle and release to place it. The longer side sets the direction of the deck and its rail lights. You can paint the rectangle anywhere within the map. Right-click a bridge while using **Draw bridge** to remove it, or right-click during a drag to cancel. **Erase** also removes a bridge with a left-click. Placement and removal support undo and redo and save with the map.

The deck follows the terrain and opens only the painted water beneath it. Walls, rocks and structures remain solid. Fortress Defense and the Level Editor's AutoBattler test cache crossing approaches per unit footprint when their navigation graphs are built. A bridge's clear width must exceed the unit's footprint diameter. Oversized units need a wider route or a way around the water.


## Paint elevation

Select **Paint elevation** and choose a brush radius.

- **Raise / Lower** uses left-click or drag to raise the surface and right-click or drag to lower it. Strength can be as small as 0.1.
- **Set Height** accepts an absolute height from −80 to 80 in 0.1-unit steps. Zero is the flat map baseline. Left-click to level the brush interior to that height. The surrounding terrain blends back into the existing surface, using a wider transition for larger height differences. The transition stops at the map edge and is capped at 128 world units.

Each stroke or Set Height click can be undone or redone as one edit and saves with the map. The brush works on the combined terrain surface, including authored hills.

The ground grid and map edge follow the sculpted terrain. Both playtest modes use the saved height surface for grounding.

AutoBattler authoring uses the bottom placement bar. **Units** and **Defenses** show the authored Red roster and tower choices with base HP and damage. **Terrain** contains Rocks, Forest, Water, Elevation, Bridge, and Industrial Walls. Paint Industrial Walls one grid cell at a time, drag a straight Line, or drag a Rectangle Fill. Right-drag to erase painted wall cells. Closed loops stay hollow. Use Rectangle Fill to paint a solid block. **Setup** contains Blue Deployment Zone, Deployment Line, and Opening Camera. Select, Move, and Erase stay available on every tab. Settings for the active tool appear on the left.

Use **Red staging** in the AutoBattler palette to paint a reserve formation on a separate 256-unit grid. Paint or erase with the standard unit tools. The highlighted south edge is the front of the wave. **Back to battlefield** returns to the map. Use **Red entry preview** and click near an edge to position the entry. Cyan lanes are clear, red lanes overlap a blocker or leave the legal entry area, and the pale line shows the largest unit's handoff depth. The timer is under **Simulation → Reinforcement settings**.

Choose **Base Terrain** beside **+ New Level**. **Natural Earth** is initially selected for new blank and procedural levels: cool grey-brown dirt, subtle tonal variation and fine gravel without slab seams. Industrial and Steel Slate remain available. Existing saved maps retain their chosen style. To switch an existing level, open **Map Settings… → Map → Base Terrain**, choose a style, apply and save. Turn off **Show grid** or use Preview Layout to see the ground without editor alignment lines.

During a tactical test battle, click a tower to show its health, kills, and range. Click empty ground to clear the selection.

## Scenery — Destroyed Building

Choose **Scenery → Destroyed Building** and click to place a neutral building husk. Use the normal Select, Move, Erase, Undo and Redo controls. In battle it remains until a unit above Tier 4 crushes it. Authored ruins share the runtime wreck budget. Existing painted rubble remains compatible with saved levels and can be removed with Erase.

## Tiered Elevation

Open **Terrain → Tiered Elevation** and pick Level 1–7. Left-drag with the brush or enable **Rectangle fill**. The cursor previews the footprint and the readout shows the target and sampled heights. Set the brush radius and minimum slope width. Larger height differences can widen the transition. **Organic Elevation** still offers Raise / Lower and Set Height.

## Light Barricade

Select **Defenses → Light Barricade** or use the tool picker. Choose a faction and paint with Brush, Line, or Rectangle Fill. Right-drag to erase that faction’s segments. The editor saves the paint and supports undo and redo. A map supports up to 2,048 segments.

## Road

Select **Terrain → Road**. Drag to paint or enable **Rectangle fill**. Right-drag or use **Erase** to remove road paint. Road coverage saves with the level and supports undo and redo. It follows the existing surface and skips rock and water.

## Geothermal Vent

Choose **Scenery → Geothermal Vent** in the bottom placement palette (legacy Fortress editor: Geothermal Vent in Map tools). The placement disc shows the eruption radius. Click to place a vent, or use **Select** to inspect its radius and tune the cycle, strength, offset and damage. Move and erase use the standard object tools. Vents save with the map and support undo and redo. Select a vent and use **Preview warning + eruption**, **Preview eruption**, or **Stop / dormant** to inspect its effects without starting a battle. Preview uses current settings and automatically returns to dormant; deselecting stops it. Cosmetic effects can be disabled with EnableGeothermalEffects in WORLD/WORLD_PAINT/SceneryLodSettings.tres (reopen map).

## Trench

Choose **Terrain → Trench**, set floor width, depth and ramp length, then click the start and end or drag and release. The line snaps to the nearest map axis. The preview shows the narrow floor and two side ramps, one near each end on opposite sides. Steel panels line the trench and asphalt marks the ramps. Right-click cancels the draft or removes a trench under the cursor. Save, undo and redo use the normal object workflow.

### Debug Robots

Use **Debug Robots** in the editor sidebar to paint temporary Red or Blue
robots with **Alt + left click or drag**. In Test Clash, use **DEBUG → Debug
Robots → Fight / Reset robots** to start the isolated SIM60 test. See the
[robot guide](../../DEBUG/TEST_ROBOTS/README.md) for presets and captures.

### Save a Test Clash preset

During Test Clash deployment, paint Blue and open **DEBUG → Preset Maps → Save Preset Map**. Enter a unique name and an optional description. This works with unsaved and procedural maps. The preset browser shows the saved description beside the preset details and the total of its Blue and Red starting counts. Starting counts include ground units and aircraft already deployed. Reserves are saved separately.

Open **Game Editor → Preset Maps** to reopen the battlefield and both armies, rename a preset, or delete it. The preset opens in editable deployment. Use **Return from Test** to return to the browser. To save after a fight, first return to deployment. See the [Test Clash preset roadmap](../../plans/Battle/BATTLE-PRESET-ROADMAP.md).

### Clash support sandbox

Open **Test Clash**, deploy Blue troops and start the painted battle. The bottom
support bar lets you arm **Airstrike** or **Repair pod**, then click the map to
call it in. Right-click or Esc cancels targeting. Calls have unlimited uses.
The flyover, payload and repair drones are visual objects outside the combat
roster. The airstrike damages enemy ground troops in its blast radius. The pod
deploys three drones for 12 seconds to restore nearby living Blue units.

### Undergrowth

Choose **Terrain → Undergrowth**, then Grassland, Rocky, or Marsh. Set the
brush radius, density (default 50%), and scale, then paint freehand or use
**Rectangle fill**. Right-drag or use Erase to remove paint. Undo, redo, and save
work like the other terrain layers. A new stroke replaces the settings of each
covered cell. Density 0% leaves existing paint alone.

### Skirmish army settings

Set **Credit Budget** or **Fixed Roster** in Map Settings. Budget mode uses Starting Credits, the Blue unit limit and the optional unit whitelist. Fixed mode uses the authored preset quantities. Both configurations are retained when switching modes. Map Settings changes participate in undo and redo.

#### Skirmish Budget Estimator

In **Map Settings → Skirmish Army**, select **Credit Budget**, then refresh the estimate after authoring Red
forces. Starting units and reserves use saved Battle Ratings. Painted Red
reserves replace fallback reserves. Aircraft count toward starting strength and
defenses are counted separately.

The Red value breakdown shows ground starters, aircraft, reserves and combat
defenses. Units use quantity × Credit Price and towers use their authored
Credit valuation. Citadels and noncombat scenery are excluded. Missing unit
prices use a comparable Battle Rating when available. Estimates and exclusions
are listed, and a partial recommendation can use the known subtotal.

The budget reference is Red's equivalent purchase cost only. The illustrative
Blue sample picks a middle-efficiency eligible unit per role and divides credits
and ground slots evenly; its strength is advisory and never increases the
recommended allowance. It can leave some credits and slots unused. The estimator
also warns if an affordable single-type purchase exceeds Red rating by more
than 25%; this is a heuristic, not a cap or the maximum strength of all mixed
armies. Terrain, fortifications and matchups can change outcomes.

Difficulty presets and the custom slider scale the Red equivalent cost. Use
the map adjustment to account for scenario conditions. Estimates round upward
to the next 50 Credits below 5,000 or 100 Credits at larger values. **Apply
Suggested Budget** fills the editable Starting Credits field. **Apply
settings** commits it as an undoable change, and saving the map persists it.

### Battlefield environment

Under **Map Settings → Environment**, set the map's **Darkness (%)** and optionally enable **Darkness Affects Detection**. The darkness field previews lighting as you adjust it. **Apply Settings** records both settings as one undoable edit, and saving the map persists them. Older maps default to daylight with detection changes disabled. Tactical battle and Benchmark overrides leave the map settings intact. Retry Deployment restores the tactical map's authored darkness.


The Level Editor and generated map review use the Test Clash daylight and moonlight settings, including directional sunlight at 0% darkness. The editor previews the authored darkness. During generated map review, open **DEBUG** to adjust time of day, day and night ambient fill, sun and moon strength and direction, clouds, fog, rain and lightning. **Reset Environment** restores the starting lighting and clear weather. Both editor views show FPS and the viewport's visible primitive count (Tris). Back and Finalize discard review lighting and weather overrides. The map stays read-only throughout review.

In the Entity Editor, select a ground unit or aircraft to edit **Credit Price (per unit)** and save with **Save to Project**. Tower **Credit valuation** is editable in the Godot Inspector and unit-editor addon.

### Enemy ground factions

In a Skirmish or Mission, open **Units** and use the faction dropdown beside the palette tabs before painting an enemy ground formation. Each faction with painted troops gets a roster card in the briefing. Factions fight each other and Blue. Blue is deployed by the player. Aircraft, defenses, Red staging and Red opening orders use their existing controls. The recommended credit budget still uses Red strength. The total troop capacity includes every painted faction.

In **Setup → Deployment Zones**, enable **Multi-faction deployment** to hide and suspend the default Blue/Red split. Select a faction and paint its zone. Ground formations must fit entirely within their faction’s painted area, and Blue uses its painted zone during deployment. Turn the toggle off to restore the previous split without clearing any painted zones.


### WINTER1 — Climate and environment

The procedural dialog has a Climate & environment section: Temperate (Natural Earth, Industrial, Steel Slate) or Snowy / Arctic (Rocky Snow or Snowfield). Snow coverage defaults to 85% and controls the approximate ground mask, not an exact map area. Both winter styles automatically give regular/dense pines snowy branch caps and winter forest floors. New blank maps and existing maps can select the same winter styles in Base Terrain; Map Settings exposes snow coverage and supports undo/redo. Climate is derived from the saved terrain style, so no separate climate value can drift out of sync. Preview colours are illustrative. Existing maps remain unchanged, and no weather, water, rock, movement or combat rules change.

The Procedural Level window uses a local navy/cyan command-screen theme matching the Skirmish briefing. The master bar and tabs sit above the independently scrollable settings and larger tactical preview. Map Intelligence has its own scroll area and sits beside the preview at dialog widths of 1450 or more, or below it on narrower displays. Preview, Generate and Cancel remain in a fixed footer. The window targets the current viewport with a small margin for the native title bar. Generator algorithms, preset conditions and candidate validation are unchanged.


**PROC-UI2 — Shared sci-fi cosmetics:** The procedural generator uses [UI-FX1](../SciFi/README.md) for its glowing window, section and preview frames, collapsible headers, dropdowns, action buttons and all slider grabbers. The outer window and map preview use the animated presets; section frames remain static. The existing compact responsive layout, native controls, fixed action footer and seed/preview/generate logic remain unchanged. Tune the shared effects in `UI/SciFi/DefaultSciFiUIConfig.tres` and reopen the generator. Disable shader glow for static styling, animated highlights for static glow, or the master effects toggle to restore the prior local navy/cyan appearance.

### Forest species and seasons

The procedural Climate menu offers Temperate / Coniferous, Temperate /
Deciduous and Snowy / Arctic. In **Forest settings**, keep **Climate default**
for the original pine, oak and snowy pine presets, or select a compatible
living species. Dead-tree percentage is independent. Snow and autumn controls
appear when the climate and selection support them. The map preview samples
the same seeded foliage palette as the runtime. See the
[climate catalogue](../../WORLD/CLIMATE/README.md) for eligibility and defaults.

In **Forest settings → Species distribution**, **Single species** is the
default. Choose **Regional woodlands** to assign different species to connected
groves and to regions within large woods. Select the eligible species to use.
**Species diversity** limits how many may appear. **Region size** sets anchor
spacing from roughly 24 to 112 world units. **Species blending** affects only
the one-cell boundary between different families. The preview legend counts
forest cells per living family, including dense cells. Dead and snow appearance
still vary by tree. Manual painting, save/reopen and undo/redo use the resulting
assignments.

Use Pine Forest, Oak Forest or Dead Forest in the Scenery palette. Scenery cards show mesh thumbnails and group trees, dense forest, rocks, undergrowth and destroyed buildings. Brush settings are in the left sidebar. Painting
existing forest with these brushes sets its species and preserves density.
Choose Dense Forest to thicken woodland, with an optional explicit species.
Enable Convert to regular forest in the Forest brush controls to thin it.
The Forest tool's sidebar offers the same species and rectangle choices.
Right-drag erases and Undo/Redo restores both density and species.


### Individual ground vegetation

In **Scenery**, select **Grass Tuft** or **Woodland Fern** and click a cell to
place one plant. Clicking an occupied cell with another plant replaces it.
Right-click with a plant selected to erase the individual prop. Undo and redo
also work on generated plants. The legacy Undergrowth brush is available
separately.

In the procedural dialog, open **Decorative Scenery** to set ground
vegetation coverage, clustering and an automatic or explicit plant species.
Coverage starts at zero. The preview tints planted cells and reports placed
and requested plant counts. Each planted cell holds one decorative plant.
Plants have no effect on movement, sight or projectiles.

**Low Scrub Bush** and **Small Stone Cluster** are also individual Scenery
cards. Right-click with a card selected to erase from that card's layer.
Each layer has its own procedural coverage, clustering and asset picker
under **Decorative Scenery**, and starts at zero coverage.

Choose **Fallen Log** in Scenery to place one log on clear, nearly level
ground. Right-click the placed cell with the log selected to erase it.
**Decorative Scenery → Fallen wood** offers optional procedural coverage and
clustering, with the same placement checks and a preview count.

### Terrain composition (TERRAIN-LAYERS1)

In the procedural **Terrain** tab, expand **Terrain composition**. Select Grass Terrain, Dry Grass, Rich Grass or Natural Earth as the base, and choose up to two optional compatible overlays. Each layer has coverage, patch size, edge blending, opacity and opacity variation. Patches are seeded irregular noise regions, not circles. Layer2 blends over Layer1; 0 opacity hides colour without changing the raw mask. Layer coverage is approximate before blending/overlap. True Random rolls layer sliders but keeps terrain selections. The 2D preview illustrates region distribution; the 3D review uses the actual shader. Returning from review preserves the controls. Generated maps save the composition settings on the scene root. Slate/snow bases disable incompatible overlays. No collision or scenery changes. Source implemented, awaiting owner validation.

**TERRAIN-SLOPE1A.2:** In Procedural Level → Terrain → Natural cliffs, Automatic natural cliffs is initially on and Max. slope defaults to 40° (15–75°, step 5°). The toggle disables slope analysis and the slider; True Random rolls the angle without changing the toggle. Click Preview after editing settings. The candidate analyzes final natural elevation after flatness and protected landings. The controls are labeled analysis-only: no preview coloring yet, no movement restrictions or saved map settings until later passes. Back from review retains the same settings. Source implemented, awaiting owner validation.

**FOREST-PRESETS1:** Forests → Forest pattern adds Mixed Woodland, Twin Woodlands, Forest Belt and Peripheral Woodland. All use the existing forest coverage target, blockers, dense-core controls, species regions and optional decorative scattered trees. Coverage, seed and obstacles influence the resulting shapes; at high coverage separate regions may join. True Random preserves the selected dropdown as before. No new saved data or runtime processing. Source implemented; awaiting owner validation.

## ROCK-PRESETS1 / ROCK-SHAPES1 — Rock pockets

Rocks tab: Natural Pockets (default), Clustered Pockets, Mixed Pockets, Rocky Trails and Peripheral Pockets. Outcrop density controls count (20% default, up to 18 or 24 in Mountain Pass), not map coverage. Pocket size 30%, Size variation 50%, Pocket separation 65%, Ridge tendency 20%, Irregularity 40% control compact connected shapes; the maximum main footprint is bounded at 30×18 paint cells (actual occupied cells fewer). Pockets reject clipping/overlap and preserve a gap of 1–6 cells. Ridge tendency stretches individual pockets while keeping them separated. Rocky Trails distributes disconnected pockets along a winding path rather than drawing continuous walls.

Outcrop fringe (0% default) scales detached detail counts with the main formation area. Fringe spread (50% default) controls distance from the actual exposed perimeter, not its bounding box. Near groups contain 2–4 connected cells, farther groups taper to singles. At least one empty cell separates detail from all rocks. Isolated rocks replaces Small rock noise in the generator; 0–5%, 0.1% steps, default 0, at most 4–12 independent groups depending on map size, usually one cell, occasionally 2–3. Percentage is a density control, not map area. Isolated groups avoid the main pockets and each other. All are real rock obstacle cells, not decorative stone props. Existing cell and exact rectangle caps (including River Divide allocation) remain; preview reports accepted/requested counts and shortfalls. Legacy direct Settings callers without RockPockets retain the old algorithm. Saved maps unchanged; new generator defaults intentionally change rock generation. All work is generation-only. No elevation bias, new gameplay systems, shaders or LOD changes. Owner checks: several seeds/sizes, high ridge, fringe at low/high spread, isolated-only, crowded water and fortress maps, verify navigable gaps and saved map reload. Source implemented; Godot acceptance pending.

## WOODLAND-CLEARINGS1 — Interior openings

Forests → Clearing frequency (0% default), Clearing size (40%), Clearing irregularity (60%). All forest patterns supported; a woodland means a four-neighbour connected group of at least 150 original forest paint cells (600 square world units at 2-unit cells). A candidate opening must fit completely inside the current component with a two-cell (4-unit) surrounding collar, including corners, and leave the component connected. Narrow or fragmented woodlands may receive none. Frequency probabilistically selects a bounded number of openings by component size (up to eight per component, 24 per map); size prefers a 2–9-cell radius, with smaller retries where needed. At most 15% of each eligible component is removed, no refilling elsewhere. The preview reports actual clearing count and cells opened; final forest coverage can therefore be below the requested pre-clearing coverage. Dense share is calculated after carving. Species assignment, visual tree distribution, floor and gameplay use the remaining cells; decorative scattered-tree stamps cannot occupy cleared cells. Other decorative vegetation remains eligible under its existing rules. Zero frequency skips the pass, preserving legacy generation. True Random rolls all three sliders; returning from review retains them. No new saved fields or battle processing. Source implemented; owner visual and gameplay validation pending.

## UNIT-PALETTE1 — Categorized unit painting

UNIT-PALETTE1: shared UnitPaletteFilter in UnitPlacementBar provides All, Infantry, Cavalry, Vehicles, Tanks, Siege / Artillery, Aircraft, Support and Other (only nonempty groups shown). Current ground IDs have a single explicit presentation group, air domain groups automatically, new ground entries fall back to tank/support/vehicle/infantry tags or Other. The Level Editor, Benchmark placement bar and player deployment/Test Clash HUD keep their existing card layouts and selection dispatch, including existing eligibility, aircraft paint restrictions, faction colors, counts, brush/reserve and undo paths. Filters only hide/show existing cards and reflow the two-row grids, never invoke a selection or recreate thumbnails. If a selected card is outside the filter, its existing brush remains active. Empty filters revert to All when eligibility changes. Existing tabs remain intact. Source review only; owner build, viewport layout, mouse input and mixed deployment checks pending.

## TERRAIN-BUDGET-SCALING1 — Rock and water paint capacity

Rock and water share a map-size-aware cell budget: the greater of the original 16,384 cells and half the map's 2-unit paint cells, capped at 131,072. This gives 16,384 / 32,768 / 131,072 cells at map sizes 256 / 512 / 1024. The generator, river profiles, rock pockets, manual paint validation, load and natural lake basins use the same budget. Preview reports combined usage. Liquid coverage remains 0–25% additional area; rock pocket count, size, isolated and fringe settings are unchanged. Exact terrain rectangle budgets, bridge deck, roads, marsh, walls and other paint limits are unchanged. Coverage can still fall short due to shape, body count, available land and rectangle limits. Source implemented; owner visual, save/reload and performance checks pending.
