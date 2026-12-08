# Development Log — Godot Massive RTS

Concise, chronological record of completed implementation tasks. **Append new entries at the bottom**; oldest first. This is a history of source changes, not proof of in-game acceptance. See `NOTES/CodePreferences.md` for the logging rule.

## Entries

- **2026-11-10 | BENCH0 | Source implemented; awaiting owner validation.** Added standalone 3D isometric benchmark arena, batched geometric armies (up to 100k selectable), movement, benchmark melee/ranged workloads, projectiles, deployment presets, camera and performance overlay. No Godot/.NET runtime validation in Codex environment. Commit: `834a383a`.

- **2026-11-10 | BENCH0 optimization | Source implemented.** Added bulk soldier buffer uploads for dense updates, simplified straight lane movement, and exposed simulation cost per tick and ticks per frame. Owner performance testing pending.

- **2026-11-10 | BENCH0 targeting and projectiles | Source implemented.** Skip target searches beyond opposing faction bounds, report grid rebuild and targeting separately, and remove projectiles on their first enemy hit. Owner testing pending.


- **2026-11-10 | VIS1 (faceted units) | Source implemented; awaiting owner validation.** Added reusable low-poly prism/box/hex meshes with lighter top faces and darker fixed-direction sides via vertex colours, preserving MultiMesh batching, faction tints and white damage flashes; no dynamic lights or shadows. Owner visual/FPS testing pending.

- **2026-11-10 | Grid and painted deployment | Source implemented.** Added direct combat cell indexing with overflow handling, a paint/erase deployment editor with local save and load, and a 1920×1080 default window. Owner testing pending.

- **2026-11-11 | BENCH0 survivor pursuit | Source implemented.** Combat soldiers that finish marching without a local target pursue a living opposing soldier using one shared reference per faction. Owner testing pending.

- **2026-11-11 | BENCH0 nearest-enemy pursuit | Source implemented.** Combat soldiers pursue live targets from deployment and use staggered nearest-enemy searches across occupied cells beyond local range. Owner testing pending.

- **2026-11-11 | UNIT0 | Source implemented.** Added five editable soldier definitions with distinct faceted shapes and combat stats, updated seeded benchmark rosters and painted deployments, and migrated legacy saves. Awaiting owner validation.

- **2026-11-11 | Pursuit continuity | Source implemented.** Prepare combat targets before the first movement tick, prioritize bounded replacement searches after target deaths, and keep movement pointed at the last known position between searches. Owner testing pending.

- **2026-11-11 | UNIT0 balance/height adjustment | Source implemented; awaiting owner validation.** Reduced all five soldier mesh heights by 25% (width/footprint unchanged); set Circle damage to 3, Square HP to 45 and Triangle HP to 15. Updated authored roster; no simulation or renderer code changes.

- **2026-11-11 | Basic arrow projectiles | Source implemented.** Moved pooled projectile code into PROJECTILES/Shared, added a reusable Basic Arrow type, and aligned its short mesh to an editable shallow flight arc. Owner testing pending.

- **2026-11-11 | SEP1 soldier separation | Source implemented.** Added bounded footprint pushes for both factions, live Off/Normal/Strong modes, separation diagnostics, and projectile padding that accounts for the tick-wide push cap. Owner testing pending.

- **2026-11-11 | SEP1 performance and stability | Source implemented.** Cached a half-neighbour stencil per occupied cell, damped packed corrections, and made engaged melee hold inside attack reach. Added separation cost per tick. Owner testing pending.

- **2026-11-11 | SEP1 benchmark baseline | Source implemented.** Added worst simulation tick, render sync per tick, MultiMesh upload timing and counts, and viewport CPU/GPU timings. Owner measurement pending.

- **2026-11-11 | SEP1 dense grid | Source implemented.** Replaced linked neighbour traversal with contiguous cell ranges, bounded sparse-map grid scanning, and sampled penetration/candidate counters. Owner performance and jitter measurements pending.

- **2026-11-11 | UNIT0 shorter soldier silhouettes | Source implemented; awaiting owner visual validation.** Halved the existing mesh heights of all five soldiers again without changing width, footprint or combat balance; updated the roster.

- **2026-11-11 | SEP2 allied archer yielding | Source implemented.** Added role-based allied clearance and small capped pushes, a soft return to full spacing, and a live SEP1 comparison toggle. Owner testing pending.

- **2026-11-11 | FB0 soldier hit feedback | Source implemented.** Centralized the 0.12-second white flash and added a grounded 6% visual pulse over 0.18 seconds in both MultiMesh upload paths. Awaiting owner visual and performance validation.

- **2026-11-11 | Combat movement acceleration | Source implemented.** Added short role-based acceleration ramps and braking near attack position, with a gentler default for ranged units. Owner visual validation pending.

- **2026-11-11 | Area damage and Pentagon cleave | Source implemented.** Added a configurable three-target cleave and reusable radial falloff with shared grid queries. Owner testing pending.

- **2026-11-11 | Ranged firing-line movement | Source implemented.** Stationary ranged units hold for any target already in range, settle slightly inside range after advancing, and ease in over 0.32 seconds. Owner visual validation pending.

- **2026-11-11 | Three-team painted battles | Source implemented.** Added Green, removed paint-side restrictions, and updated targeting, projectiles, area damage and ally yielding for all opposing teams. Owner testing pending.

- **2026-11-11 | VIS2 refined soldier silhouettes | Source implemented; awaiting owner visual/FPS validation.** Changed cavalry from a square-like diamond to a ~1.9:1 long rhombus within its original footprint, increased Circle to 16 sides, and added top-edge bevels/intermediate baked shading to all shared soldier meshes. Preserved MultiMesh batches and game balance.

- **2026-11-11 | Cavalry trample | Source implemented.** Added a shared, configurable melee charge with real run-up, swept contacts, momentum resistance, bounded shove, and normal melee recovery. Owner testing pending.

- **2026-11-11 | Soldier movement facing | Source implemented.** Soldiers turn toward intentional travel and cavalry charges. Both MultiMesh upload paths preserve grounded hit pulses. Owner visual testing pending.

- **2026-11-11 | Smooth soldier motion | Source implemented.** Slowed visual turns and added optional between-tick interpolation for soldier positions and headings. Owner visual and performance testing pending.

- **2026-11-11 | Cavalry acceleration tuning | Source implemented.** Doubled the Diamond acceleration time while retaining its top speed and trample requirements.

- **2026-11-11 | Cavalry acceleration | Source implemented.** Set Diamond acceleration to 2 seconds at the existing 9-unit-per-second top speed.

- **2026-11-11 | Circle Infantry facing bypass | Source implemented; awaiting owner visual/performance validation.** Skipped voluntary-turn calculations and render-facing interpolation/rotation for circles, preserving position smoothing, MultiMesh transforms and hit-feedback scaling. Other soldier types still turn normally.

- **2026-11-11 | UNIT1 | Source implemented. Awaiting owner validation.** Compiled shared mesh dimensions, footprint and melee reach from the per-type Size Multiplier. Diamond Cavalry defaults to 1.25×.

- **2026-11-11 | Cavalry balance pass | Source values updated; awaiting owner in-game validation.** Reduced Diamond HP 95→65 and standard melee damage 25→14, set an explicit trample damage multiplier of 1.0× (was implicit 1.35×), and increased acceleration to full unchanged 9.0 speed from 2.0 to 3.0 seconds. Preserved 1.25× size, charge/trample mechanics, reach and other unit definitions.

- **2026-11-11 | OBST1 | Source implemented. Awaiting owner validation.** Added beveled rectangle painting and version 2 saves, shared footprint-aware routes, solid wall collision, direct-fire cover and benchmark counters.

- **2026-11-11 | Movement baseline | Source implemented.** Added a shared 0.8× movement speed multiplier for soldiers, cavalry charges and projectiles. Attack settings retain their authored values.

- **2026-11-11 | Footprint separation and obstacle pursuit | Source implemented.** Weighted ordinary contact by effective footprint radius and reduced detour pauses by allowing a safe approach while routes queue and carrying speed through waypoints. Awaiting owner validation.

- **2026-11-11 | Hexagon Siege Infantry | Source implemented.** Added a double-size melee unit with cleave and a reusable radial stomp/ring. Removed the preset troop-count cap from painting and saved deployments. Awaiting Godot validation.

- **2026-11-11 | Hexagon stomp balance | Source updated; awaiting owner validation.** Changed the Hexagon's shockwave to trigger every fifth eligible melee attack (previously tenth), with damage falling from 25 at the centre to 10 at the edge (was 50 to 25). Radius and ordinary melee attacks are unchanged.

- **2026-11-11 | Contact melee | Source implemented.** Normal melee closes to footprint contact, turns to face the target, and applies cleave only to forward contacts. Hexagon stomp keeps radial damage. Awaiting Godot validation.

- **2026-11-11 | Mesh footprints | Source implemented.** Compiled circular collision radii from the same outlines used to render soldiers, removing oversized default clearance. Awaiting Godot validation.

- **2026-11-11 | Hexagon stomp edge damage | Source tuned; awaiting owner validation.** Increased outer shockwave damage from 10 to 15 via edge multiplier 0.4→0.6; preserved 25 centre damage, every-fifth attack cadence, radius and regular melee cleave.

- **2026-11-11 | UNIT2 and UNIT3 | Source implemented.** Added per-unit melee tuning and a full-screen Unit Editor for existing resources, with isolated drafts, previews and guarded saves. Default combat tuning is preserved. Awaiting editor validation.

- **2026-11-11 | Live melee experiments | Source implemented.** Added live controls for stalled-melee sidesteps, contact hold and equal-versus-footprint separation. Awaiting mirrored-deployment testing in Godot.

- **2026-11-11 | Unit Editor ability panel visibility | Source implemented; awaiting owner editor validation.** Collapsed inactive Cleave, Shockwave and Trample sections to their enable checkboxes; enabled abilities expand immediately and preserve other authored settings. Hid the Ranged panel for melee units. No runtime combat changes.

- **2026-11-11 | Cleave target cap | Source updated; awaiting owner validation.** Raised configurable maximum additional cleave targets from 4 to 8 so the Unit Editor and Godot Inspector accept 6 (up to 7 total targets per swing). Existing defaults and attack behavior are unchanged; the existing allocation-free, bounded cleave selection uses the shared cap.

- **2026-11-11 | Cleave target cap | Source updated; awaiting owner validation.** Increased per-unit maximum additional cleave targets from 8 to 50 (up to 51 total including the primary). The Unit Editor uses the shared cap; kept the existing default of 2. Cleave's temporary stack buffers now size to each unit's configured limit rather than always allocating the maximum, to avoid unnecessary work for normal two-extra-target units.

- **2026-11-11 | TERR1-A | Source implemented.** Added the test plateau preset, static chunk meshes and shared height sampling after ground displacement. Awaiting Godot validation.

- **2026-11-11 | Ranged targeting and benchmark panel | Source implemented.** Added optional seeded ranged target variety and scrollable, collapsible benchmark controls. Awaiting Godot validation.

- **2026-11-11 | Obstacle profiling and debug overlay | Source implemented.** Narrowed and right-aligned the scrollable overlay, added optional obstacle query sampling, and removed per-soldier navigation timers. Awaiting Godot validation.

- **2026-11-12 | Obstacle corridor reuse | Source implemented.** Added conservative direct-approach memoization and a live benchmark comparison toggle. Awaiting Godot profiling.

- **2026-11-12 | Wall sliding | Source implemented.** Clipped movement and separation now preserve a safe wall-parallel remainder. Awaiting funnel gameplay validation.

- **2026-11-12 | Wall corner routing | Source implemented.** Reverted wall sliding and applied wider corner clearance, bounded look-ahead, and previous-corner recovery. Awaiting funnel testing.

- **2026-11-12 | Visual ranged recoil | Source implemented; awaiting owner validation.** Triangle Archers kick back 0.12 world units and recover over 0.18 seconds on successful ranged shots. Added compact optional recoil fields in the full-screen Unit Editor, shared per-type settings and active-only feedback updates; no gameplay displacement or extra soldier nodes.

- 2026-11-12 — BENCH0: Added live targeting timings for local enemy searches, long-range pursuit queries and lazy pursuit tree builds. Awaiting owner profiling in Godot.

- 2026-11-12 — BENCH0: Added a live toggle to halve scheduled long-range refresh frequency for living targets while preserving local search and lost-target replacement cadence. Awaiting owner profiling.

- **2026-11-12 | Benchmark camera yaw control | Source implemented; awaiting owner visual validation.** Added a live 0–360° rotation slider and 45° reset in the left Camera section. 0° aligns the view with battlefield axes, 45° matches the previous diagonal, and WASD/arrow pan axes follow the chosen angle without changing pitch/zoom or simulating new work.

- **2026-11-12 | BENCH tactical formations | Source implemented; awaiting owner testing.** Added five seeded layouts (layered ranks, cavalry pincer, wedge vs shield wall, encirclement, and Blue/Red/Green clash), using all six unit types including Hexagon for mixed modes. Ranged archers occupy rear ranks and Melee stays melee-only. Unit footprints set safe spacing; kept original three presets for historical benchmarks and adjusted camera framing for larger formations.

- 2026-11-12 — FRONT0: Added the local profile picker, campaign progress, display options, and blank Level001. The benchmark remains available directly via F6. Source implemented, awaiting owner validation.

- 2026-11-12 — Unit Editor: Clean roster selections open directly, and switching with an unsaved draft now prompts to save, discard, or cancel. Source implemented, awaiting editor validation.

- 2026-11-12 — FRONT0: Fixed the Options menu build errors by initializing both buttons before wiring their callbacks. Updated the Unit Editor split setting to the Godot 4.7 API.

- 2026-11-12 — ART1: Registered Heavy Artillery with a shared chevron-and-barrel mesh, height-aware indirect shells, shockwave radial damage and rings, and visual recoil. Source checks passed, awaiting owner playtest.

- **2026-11-12 | Open RTS theme / FRONT1 campaign hierarchy | Design documented only.** Updated `endgoal.md` to a futuristic geometric machine-swarm theme with Carbon as the proposed first resource, and reserved a hand-authored Open RTS Level 001 separate from Preset Battles Level 001. Added `UI/CAMPAIGN_MODE_STRUCTURE_PLAN.md` with a Codex-ready menu/catalogue implementation plan. No gameplay/menu code or scenes changed.

- 2026-11-12 — FRONT1: Added catalogue-driven Open RTS and Preset Battles campaign menus and a blank Open RTS Level 001. Preset Battles retains its existing scene and progress IDs.

- 2026-11-12 — FRONT1: Fixed the C# array conversion for the campaign level return shortcut.

- 2026-11-12 — Pursuit: Added conservative occupied-cell pruning and a live benchmark comparison toggle. Documented follow-up diagnostics and conditional shared replacements.

- 2026-11-12 — DEF1: Added catalogued static laser defenses to the Benchmark Army Painter, including saved placements, shared obstacle indexing, hitscan targeting and batched visuals. Awaiting owner validation.

- 2026-11-12 — SIM60: Defaulted the core simulation to 60 Hz with bounded five-step catch-up. Preserved 30 Hz acquisition and rendered-frame route budgets, scaled separation corrections, and added achieved tick rate to the HUD.

- 2026-11-12 — Entity Editor: Renamed the editor tab and added catalogue-driven Units and Defenses categories with shared draft controls and editable laser tower stats.

- 2026-11-12 — Benchmark: Split pursuit diagnostics by search reason and added F1 side-panel visibility while keeping the compact battle summary on screen.

- 2026-11-12 — DEF1-A: Extended the Laser Tower's shared barrel past its square base, aligned beam emission with the new tip and added a pooled, fading cyan/white muzzle starburst per shot. Rendering only; gameplay and collision footprints unchanged. Awaiting owner visual validation.
- 2026-11-12 — BENCH0 pursuit profiling: Split scheduled searches by target history, unit type, and distance at query time. Report extra replacement budget pressure and nearby global results. Awaiting owner benchmark validation.

- 2026-11-12 — SHADOW1: Added batched soldier ground shadows and static battle obstacle shadows with a live benchmark toggle. Awaiting owner visual and performance validation.

- 2026-11-12 — BENCH visual: Lightened the flat benchmark map and plateau ground to a neutral cool grey. No changes to terrain geometry, obstacles, collision or simulation. Awaiting owner visual validation.

- 2026-11-12 — BENCH0 pursuit experiments: Added independent live toggles for a distant melee retarget delay and a shared long-range search cap, with HUD deferral counts. Awaiting owner benchmark validation.

- 2026-11-13 — BENCH0 movement profiling: Added a CPU overlay toggle for sampled melee sidestep and contact-hold costs, direct cavalry run-up timing, and estimated remaining movement. Awaiting owner validation.

- 2026-11-13 — BENCH0: Added painted battle orders for all-auto combat or one holding faction, with local-only acquisition and no voluntary movement for holders. Awaiting owner validation.

- 2026-11-13 — BENCH0: Added configurable painted guard areas with stay, return to post, and one-way counterattack orders. Awaiting owner validation.

- 2026-11-13 — BENCH0: Split guard detection and retention ranges. Melee detects at half the guard radius and ranged at half its weapon range.

- 2026-11-13 — BENCH0: Added independent orders for Blue, Red, and Green in painted battles. Counterattack promotes only its own faction.

- **2026-11-13 | UI Army balance bar | Source implemented; awaiting owner visual validation.** Added a shared, top-centered gameplay HUD under UI/GameplayHUD. Blue/Red surviving-count proportions animate after casualties; an optional Green middle segment supports three-faction matches. The arena supplies existing constant-time FactionAlive counters every 0.3 seconds. Hidden during incremental spawn and deployment editing; no simulation scans, collision or target changes.

- **2026-11-13 | Painted soldier brush sizes | Source implemented; owner validation pending.** Added a soldier-only dropdown for 1×1, 3×3 (default), 5×5 and 10×10 cell stamps. Left-click/drag paints and right-click/drag erases using the selected brush; obstacle rectangles, defense footprints and deployment save format remain unchanged.

- 2026-11-13 — DEF1-B: Replaced flat laser tower parts with shared beveled layered chassis, a larger faceted triangular head and thicker beveled barrel with muzzle sleeve. Preserved MultiMesh batching, beam/flash endpoints and gameplay; owner visual validation pending.

- 2026-11-13 — BENCH0: Melee guards now detect enemies at the full configured guard radius.

- **2026-11-14 | Deployment placement grid | Source implemented; awaiting owner Godot validation.** Added a toggleable, semitransparent 2.1-unit world-space grid to the painted benchmark editor. One unshaded shader plane avoids per-cell meshes and draws only while editing; the grid follows obstacle, defense and soldier snapping, stays aligned through camera movement, and fades when zoomed out. Preserved simulation and deployment save format.

- **2026-11-14 | BENCH left controls readability | Source implemented; awaiting owner visual validation.** Widened the left benchmark panel from ~310 to ~440 px, switched editable fields to compact label/control rows (including per-team orders and camera yaw), added contrasting category headers/inset section bodies and distinct muted help text. Added F2 to independently toggle only the left panel; F1 still toggles both and F4 controls only expanded right-hand diagnostics. No combat, simulation or deployment data changes.

- 2026-11-14 — BENCH0: Added opt-in reuse of verified route waypoints and a benchmark reuse counter.

- 2026-11-14 — BENCH0: Added opt-in preventive crowd separation for voluntary movement in Normal mode.

- 2026-11-14 — UNIT balance: Set Circle to 50 HP/5 damage, Square to 85/12, Triangle to 25/9, Diamond to 105/14, Pentagon to 285/22 (0.9× size), and Hexagon to 600/36. Other stats and Chevron Artillery unchanged; updated roster documentation. Awaiting owner gameplay validation.

- 2026-11-14 — BENCH0: Reduced preventive crowd separation broad-phase scans with a finer grid and tighter swept-step bounds.

- 2026-11-14 — BENCH0: Removed preventive crowd stacking and streamlined separation candidate scans while preserving candidate order and correction rules.

- 2026-11-14 — BENCH Paint UI: Replaced the Paint tool dropdown with mutually exclusive radio-style buttons, moved Paint faction above Soldier type and removed the redundant soldier drag/erase help line. Painting behavior and deployment saves unchanged; awaiting owner UI check.

- 2026-11-14 — DEATH1: Added bounded soldier shrink and puff feedback with a live toggle, plus footprint-aware painted soldier spacing and compatible deployment loading.

- 2026-11-14 — BENCH0: Added a filled soldier rectangle tool using the obstacle drag interaction and footprint-aware paint density.

- 2026-11-14 — SHADOW1-B: Doubled fake ground-shadow opacity, reduced soldier shadow sizes (especially Pentagon/Hexagon), and shifted them to a slight right/down cast; compacted and aligned static obstacle/tower shadows. Existing batching and gameplay preserved; awaiting owner visual validation.

- 2026-11-14 — DEATH1-B: Increased dark-red death blobs from 3 to 4 per soldier and enlarged their shared geometry scale for readability, retaining the 0.28-second lifetime and pooled MultiMesh rendering. Source implemented; awaiting owner visual validation.

- 2026-11-14 — BENCH0: Added named local presets for replaying painted battles with their original placements, orders, guard radius, and seed.

- 2026-11-14 — BENCH0: Added live width and length arrows to painted rectangle previews.

- 2026-11-14 — BENCH0: New deployments use 2-world-unit cells. Version 5 saves retain each layout’s grid size and legacy battles keep their original geometry.

- **2026-11-14 | Fortress Defense Command Sandbox | Source implemented.** Added a standalone 20-soldier squad with box selection, right-click movement, and a measured right-drag formation preview. Awaiting Godot .NET playtesting.

- **2026-11-14 | Shared benchmark HUD | Source implemented.** Shared the compact FPS panel between both benchmarks and added the army balance and selection health bars to the Command Sandbox. Awaiting Godot visual validation.

- **2026-11-14 | Project layout.** Grouped features under GAMEPLAY, WORLD and VISUALS. Kept LEVELS at the root and grouped maps by campaign mode while preserving campaign and level IDs. Updated Godot resource references.

- **2026-11-14 | FAB1.** Added Carbon, a prebuilt Citadel, Fabricator placement and construction, editable batch production with blocked-exit retries, and rally orders in the Command Sandbox. Dynamic soldiers share simulation state and grow their renderer batches on demand. Awaiting Godot playtesting.

- **2026-11-14 | FAB1 exit tuning | Source implemented; awaiting owner validation.** Halved the Fabricator release interval to 0.075 seconds, applied a 1.5× move-speed boost only along the gate-to-exit leg, and allowed follow-on releases once the hatch itself is clear. Kept blocked-spawn retries and normal movement speed after exit.

- **2026-11-14 | Fortress Defense waves.** Added three editable waves, Citadel-priority combat, countdown and end states, and a world-space Fabricator production bar in the Command Sandbox. Awaiting Godot playtesting.

- **2026-11-14 | Fortress Defense melee interception.** Idle Blue melee soldiers now detect and close on Red attackers before contact. Player movement and Fabricator exit orders retain priority.

- **2026-11-14 | Fortress Defense.** Moved the Red spawn marker from Z=24 to Z=120 for a longer opening approach.

- **2026-11-14 | Command Sandbox.** Added one-pass Normal separation with toggle and timing stats, plus K + left-click attack-move with destination resumption.

- 2026-11-14 — DMG1: Added the configurable damage matrix, H Breacher, and footprint-based Citadel and Fabricator combat in the Command Sandbox. Benchmark towers use typed outgoing damage. Source implemented, awaiting owner gameplay and performance validation.

- **2026-11-14 | BENCH0 default toggles.** Enabled **Delay distant melee retargeting**, **Cap long-range searches (512/step)**, and **Reuse route waypoints** by default in the benchmark controls. All three remain independently toggleable; their algorithms, caps, and saved benchmark workloads were not changed. Source-only review; awaiting owner Godot validation.

- 2026-11-14 — DMG1 balance: Set percentage armour to 0% across the shipped roster and kept the damage-type matchup classes.

- 2026-11-14 — DEATH1-C: Recolored soldier death puffs to the defeated faction and added small, pooled/batched ground splats fading after 3 seconds, with an independent 1,024-mark cap. Combat, damage and lifetimes of existing puffs unchanged; awaiting owner visual validation.

- 2026-11-14 — DMG1 balance: H Breacher deals 20 damage to structures and 50% to units through editable category modifiers. Citadels, Fabricators and benchmark towers default to 1,000 HP and are removed on destruction.

- 2026-11-14 — DEATH1-D: Lengthened faction-colored death-blob lifetime from 0.28s to 0.42s, slowing the existing outward motion and fade; increased travel distance about 14%. Four-blob batching and 3s residual ground splats unchanged; awaiting owner visual validation.

- 2026-11-14 — Fixed painted benchmark Auto Attack pursuit so structure-capable units can reach hostile towers outside local detection range when their soldier target is gone.

- 2026-11-14 — Benchmark Auto Attack now compares nearest enemy soldiers and attackable tower edges by distance for structure-capable units.

- 2026-11-15 — Benchmark tower comparisons reuse the shared soldier acquisition result and its search budget.

- 2026-11-15 — VIS2-B: Darkened soldier side faces by 25% and bevels by 12.5%, retaining bright tops, faction colors and batching. Shared building bevels are unchanged. Source reviewed; awaiting owner visual validation.

- 2026-11-15 — PROJ-LASER1: Replaced Triangle Archer's arrow visual with a thin, short pale-cyan unshaded/emissive laser-bolt BoxMesh via its dedicated projectile resource. Preserved projectile damage, speed, shallow arc, collision and MultiMesh batching; retained BasicArrow for other use. Source reviewed; awaiting owner visual validation.

- 2026-11-15 — PROJ-LASER2: Made Triangle laser bolts subtly follow the firing faction colour (blue/red/green) via opt-in per-projectile MultiMesh instance tint and one shared unshaded shader. Existing bolt dimensions, damage, speed, arc and collision unchanged; other projectile types remain untinted. Source reviewed; awaiting owner Godot visual validation.

- 2026-11-15 — Command Sandbox: Added a visible border at the command bounds and editor-authored box walls that participate in routing and placement.

- **2026-11-15 | RTS freeform formation line.** Added Right Shift + right-mouse drag to sketch curved formation lines; previews and commits cached destinations placed along arc length, with extra ranks behind local tangents. The measurement is still straight from start to finish. Reuses ordinary move-order goal validity and keeps right-drag, K attack-move, rally and command simulation intact. 512 bounded stroke samples; owner Godot visual validation pending.

- 2026-11-15 — Command maps can author the opening camera, troop spawn markers and a placeable Citadel scene in the 3D editor.

- **2026-11-15 | RTS attack-move formation drag.** K + left-click retains the centered attack-move order but now issues on mouse release, allowing K + left-drag to preview and commit the existing straight formation geometry (columns, ghost footprints and distance measurement) with attack-move enabled. Normal left selection, right move drag, Right Shift freeform move and K one-shot arming remain unchanged. Source-only review; awaiting owner Godot validation.

- 2026-11-15 — Saved the Citadel model and flat command ground as scene meshes visible in the 3D editor.

- 2026-11-15 — Fortress waves enter from one configurable map edge. Added an optional Wave Editor panel for level wave composition, delay and edge.

- 2026-11-15 — Added the missing span namespace to squad input and migrated Wave Editor to the current editor dock API.

- 2026-11-15 — Command Wall prefab grounds its base on the flat terrain when placed or moved in the 3D editor.

- 2026-11-15 — Added authored command hills and starting unit placements, sharing terrain height across preview, commands, troop movement and structure placement.

- 2026-11-15 — UNIT4 / PROJ-LASER3: Reduced Triangle laser-bolt dimensions by 25% and added Long Triangle Marksman (2× length isosceles silhouette, 65 HP/3.2 speed/13 damage/1.7s rate/48 range) with longer faction-tinted bolt, stable catalogue entry and Fabricator recipe. Existing unit indices, gameplay systems and benchmark preset rosters preserved. Source reviewed; awaiting owner Godot validation.

- 2026-11-15 — Entity Editor now edits shared projectile flight and explosion settings, with a shortcut from ranged units.

- 2026-11-15 — Fixed Godot C# AddChild calls for internal terrain and unit previews.

- 2026-11-15 — Command selection now treats starting and produced troops individually, regardless of spawn order.

- 2026-11-15 — Level 001 now uses a 256-unit square, with matching runtime border, wave entry, command and placement bounds.

- 2026-11-15 — Restored Level 001 to full map size and added Home for a centered command-map overview.

- 2026-11-15 — Set Fortress Defense Level 001 to 1,000 × 1,000 and added editor warnings for reduced map bounds.

- 2026-11-15 — Applied editable per-unit turn rates to movement and combat across both modes, with shared tick coefficients and a Circle fast path.

- 2026-11-15 — Added editable Scatter and Rows wave entry patterns and enabled Scatter for Level 001.

- 2026-11-15 — Matched the embedded window override to 1920 × 820 and replaced the Fabricator dropdown with a scrollable two-column unit list.

- 2026-11-15 — Removed the campaign gameplay overlay and kept campaign exit available through Escape.

- 2026-11-15 — Allocated wave IDs separately from starting and produced troops, removed the raised Level 001 ground override, and enabled shared soldier shadows in command levels.

- 2026-11-15 — CARBON1 / WORKER1 / HUD1: Added authored Carbon deposits and a paid Citadel Worker queue, and unified command selection and build controls in one bottom HUD.

- 2026-11-15 — WAVE spawn rate: Added editable 1–60 units/sec Stream/Scatter spawn frequency to CommandSandbox and Wave Editor (default 6.25/s matching previous 0.16s interval). Retained fractional tick timing for high rates, capped to one attempt/tick, kept Rows/row delay unchanged; source checked, awaiting Godot owner validation.

- 2026-11-16 — WORKER1: Shared Fabricator rally controls with the Citadel and gave the Worker a beveled rectangular chassis with a pointed front drill. Source checked, awaiting Godot owner validation.

- 2026-11-16 — Fortress Defense: Moved map size into the per-level resource and enlarged the Worker chassis by 50% with twice the drill projection. Source checked, awaiting Godot owner validation.

- 2026-11-16 — Entity Editor: Bound roster and category selection to named Godot methods and surfaced skipped entries and unrecognized unit shapes. Catalogue checked from source, awaiting editor validation.

- 2026-11-16 — Wall authoring: Made each placed or duplicated CommandWall box mesh independently resizable while sharing the material and retaining terrain snap. Verified mesh isolation in a headless Godot editor check.

- 2026-11-16 — Fortress Defense: Added Laser Tower 001 to the Ctrl build menu, using shared tower rendering and combat, terrain-aware placement, and normal structure health and obstacle cleanup. Source checked, awaiting Godot playtest.

- 2026-11-16 — Wall authoring: Persisted per-wall red-handle dimensions in level scenes and verified separate sizes survive an editor save and runtime reload.

- 2026-11-16 — Wall authoring: Exposed per-wall dimensions as Wall Size in the Inspector. Verified both Inspector and mesh edits save and reload independently.

- 2026-11-16 — Fortress Defense: Restored Level 001 map settings at 256 × 256 and added a matching-resource fallback when a level scene loses its settings assignment. Source checked, awaiting Godot playtest.

- 2026-11-16 — CARBON2: Added worker right-click construction orders on Carbon deposits, 4-second repairable/resumable extractor builds, automatic 5 Carbon/s from finite deposits to the existing wallet, and H-targetable destructible extractor structures. Shared bottom HUD reports deposit/extractor status. No hauling or worker mining AI. Source implementation pending Godot gameplay validation.

- 2026-11-16 — CARBON2 review: Fixed unfinished extractor retargeting, released workers when rigs are destroyed, and kept extractor footprints and Fabricator limits independent. Increased Worker size 2.5× with speed and health unchanged. Source reviewed, awaiting Godot playtest.

- 2026-11-16 — Fortress Defense: Wired in shared hit and death feedback and used exact authored wall mesh bounds for gameplay obstacles. Source reviewed, awaiting Godot playtest.

- 2026-11-16 — CARBON2: Moved Extractors into the Ctrl build tray. Placement targets eligible Carbon Deposits and dispatches a Worker; ordinary right-click movement no longer begins construction.

- 2026-11-17 — WORLDPAINT1: Added the Godot 3D World Painter to Fortress Defense Level 001. Painted rock blocks movement and supplies cover, while water blocks movement and building placement and permits fire across it. Source reviewed with a bounded geometry check, awaiting Godot .NET playtest.

- 2026-11-17 — Pikeman: Added a spear-tipped T-shaped Strong Infantry counterpart to the roster and Fabricator. Its charge resistance stops stock cavalry tramples in the benchmark, and its regular melee strike gains a bonus against the Diamond unit ID. Source checked, awaiting Godot playtest.

- 2026-11-17 — PROJ-LASER4: Increased only the Long Triangle Marksman's dedicated laser projectile authored speed from 45 to 67.5 (+50%), preserving regular Triangle lasers, damage, range, firing interval, visuals and arc. Source reviewed; Godot playtest pending.

- 2026-11-17 — Widened Siege Infantry cleave from 100° to 150° and Elite Infantry cleave from 70° to 85°.

- **2026-11-17 | SKIRM1 planning only.** Added `GAMEPLAY/UNITS/SKIRM1_IMPLEMENTATION_PLAN.md`: fragile mobile ranged Skirmisher, closest-valid-enemy shooting (ignoring ranged variety), staggered/bounded 360-degree threat checks, retreat hysteresis, normal separation/obstacle rules, and future benchmark plus Fortress Defense integrations. **No implementation performed**; Codex should review/adapt before separately authorized coding.

- 2026-11-18 — Added a benchmark attack range overlay for hovered units, including cleave geometry and shockwave radius.

- 2026-11-18 — Moved cleave into Primary attack as an area hit pattern and added configurable extra cleave reach. Combat, movement, and both previews use the new setting.

- 2026-11-18 — Fixed Entity Editor selection and reload dispatch, refreshed linked resources from disk, and enabled catalogue refresh while retaining unsaved drafts.

- 2026-11-18 — Labelled melee range input Base detection range under Targeting and ranged input Firing range under Primary attack in Entity Editor.

- 2026-11-18 — Fixed World Painter activation by registering and opening its right-side dock after editor setup and balancing the paint resource subscriptions.

- 2026-11-18 — World Painter selects its paint node when armed and shows viewport feedback for valid cells, map bounds and camera angle.

- 2026-11-18 — Moved Wave Editor into the right-side dock beside World Painter and stacked its controls to fit.

- 2026-11-18 — Fortress Defense waves now sample cached clear openings along a configurable spawn width. Nearby-unit checks reuse the battle grid.

- 2026-11-18 — Allowed overlapping Fabricator launches and shared rally destinations so troop congestion no longer holds the release queue.

- 2026-11-18 — WATER2 adds animated painted-water shading and terrain-following banks inside the existing blocked water cells.

- 2026-11-18 — Fixed Fabricator rally handoff under separation, distributed rally arrivals, and added clear enemy approach alternatives and tight routing corners.

- 2026-11-18 — BENCH-POWER1 adds unit Battle Ratings and a painted-deployment strength bar with incremental faction totals.

- 2026-11-18 — Added Yellow and a shared faction catalogue for painted battles, unit colours and both army bars. Older deployments keep their faction IDs and battle orders.

- 2026-11-18 — UNIT-TIER1 adds editable physical Size Tier metadata to unit definitions, the Entity Editor and the compiled unit catalogue.

- **2026-11-19 | LEVEL-EDITOR1 | Source implemented.** Added an F6 campaign level editor with shared map authoring, Preset Battles deployment rules, Fortress testing and staged campaign saves with overwrite recovery. Awaiting Godot .NET validation.

- **2026-11-19 | Level editor deployment tools | Source implemented.** Reserved arrow keys for camera panning and added a reversible Preset Battles deployment split, benchmark-style rectangle fills, live soldier strength, and authored laser towers. Awaiting Godot .NET validation.

- **2026-11-19 | Level editor visible grid | Source implemented.** Added a default-on, zoom-aware placement grid with an independent visibility toggle.

- **2026-11-19 | Level editor placement controls | Source implemented.** Split unit and defense placement into sidebar sections, populated defenses from the building catalogue, and surfaced map size at the top of its settings dialog.

- **2026-11-19 | Numbered campaign saves | Source implemented.** Save As offers 100 numbered slots per campaign, and campaign menus and unlocks follow numeric level order.

- **2026-11-19 | Campaign briefing | Source implemented.** Added debug-profile level access and pre-deployment briefings with authored map previews, troop counts, and a future recruitment entry.

- **2026-11-19 | Level editor placement fix.** Read authored wall footprints without grounding walls or accessing the battle simulation during placement. Placement errors now include a stack trace in Godot's output.

- **2026-11-19 | DREAD1 plan only.** Added `GAMEPLAY/UNITS/DREAD1_IMPLEMENTATION_PLAN.md` for a Tier 5 Dreadnaught: one slow auto-pursuing pointed rectangular hull, four independent miniguns with per-turret nearest-target queries and minimum/maximum ranges, tiny fast pooled projectiles, and **moving front-only crushing**. Covers large-hull collision/separation, rarity, editor/level/production integration, performance budgets and validation. No gameplay code was added; implementation requires separate owner approval.

- **2026-11-19 | DREAD1 planning only.** Added `GAMEPLAY/UNITS/DREAD1_IMPLEMENTATION_PLAN.md`: rare Tier 5 Dreadnaught with a wedge-front rectangular hull, independent turret-local nearest/min-max-range rapid-fire guns, slow hull pursuit, front-only contact damage, and explicit large-footprint/20k separation concerns. Indexed in unit README. No feature code implemented; future Codex review/adaptation and owner authorization required.

- **2026-11-19 | DREAD1 first pass | Source implemented.** Added the Tier 5 Dreadnaught to the benchmark painter with a slow-turning wedge hull, four independently aimed pooled-projectile miniguns, and a damaging prow. Benchmark playtest and performance measurements are pending.

- **2026-11-19 | Dreadnaught visual refinement | Source implemented; awaiting owner validation.** Applied 0.9 SizeMultiplier to the Tier 5 Dreadnaught so its hull, collision outline, turret mounts and height shrink together by 10% without changing authored combat stats or SizeTier. Added baked faceted deck armor, prow keel, shallow deck rails/vents and side armor details to the shared hull mesh. Four independent minigun visuals now use a layered mount and twin small barrels; muzzle origin scales with the visual turret. Combat targeting, turret ranges, movement, contact damage and the batched infantry renderer remain unchanged. Godot appearance/build validation pending.

- **2026-11-19 | Game Editor first pass | Source implemented.** Added an F6 authoring hub, unit draft inspector and orbit preview, benchmark tests with unsaved stats, and reviewed saves to the original unit resources.

- **2026-11-19 | Forest visual jitter | Source implemented.** ForestTree instances now use stable per-cell X/Z offsets up to ±0.3 world units while preserving the paint grid, forest gameplay boundaries, trunk/crown alignment and terrain grounding. No additional instances, collisions or simulation loops. Godot visual validation pending.

- **2026-11-20 | Forest visibility | Source implemented.** Fade only trees with live units beneath their individual canopies and blend opacity without dithering. Godot visual validation pending.

- **2026-11-20 | Game Editor | Source implemented.** Added Benchmark to the F6 Game Editor launcher.

- **2026-11-20 | Unit visuals | Source implemented.** Added the pre-launch enhanced mesh switch and a recessed, rimmed Circle Infantry mesh on the shared renderer.

- **2026-11-20 | ROCKET1 | Planned only.** Added `GAMEPLAY/UNITS/ROCKET1_IMPLEMENTATION_PLAN.md` as a Codex handoff for a wider, abstract deep-fork rocket launcher with one tube per prong, alternating shared-target rocket shots, smaller arcing `AreaDamage.Radial` explosions than Chevron Artillery, performance and editor/game-mode integration notes. No gameplay implementation authorized or changed.

- **2026-11-20 | ROCKET1 | Source implemented.** Added the Twin Rocket Launcher, alternating pooled rockets, and editable splash settings. Registered it for painting and Fortress production. Godot gameplay and visual validation pending.

- **2026-11-20 | ROCKET1 tuning | Source implemented.** Halved firing cadence, increased launcher and rocket mesh linear scale, and added optional batched rocket and artillery trails and flashes.

- **2026-11-20 | Dreadnaught minigun cadence | Source implemented.** Set the shared per-gun `TurretShotInterval` override to 0.1128 s (from 0.15 s), increasing each of the four miniguns' nominal firing rate by ~33%; left hull contact interval, projectile velocity, damage and targeting untouched. Godot playtest pending.

- **2026-11-20 | DREAD1 deck cannon | Source implemented.** Added an optional center-mounted rocket cannon with its own target and cadence in the existing Benchmark Dreadnaught system.

- **2026-11-20 | Rocket mounts | Source implemented.** Migrated Twin Rocket Launcher and Dreadnaught cannon to configurable mounts with projectile scale and splash overrides.

- **2026-11-20 | Benchmark terrain | Source implemented.** Added a world-space steel slate material with subtle stone relief and sheen to the flat Benchmark ground.

- **2026-11-20 | Muzzle smoke | Source implemented.** Added batched, lingering artillery and rocket muzzle smoke with eastward default drift and a per-level wind setting.

- **2026-11-20 | Rocket mounts | Build fix.** Corrected the unit catalogue to populate its indexed definition lookup rather than indexing the constructor input.

- **2026-11-20 | Benchmark and DREAD1 | Source implemented.** Added opt-in hard footprint separation and migrated the Dreadnaught corner miniguns to configurable weapon mounts.

- **2026-11-20 | Explosive impacts | Source implemented.** Added batched flash and sparks sized by the resolved projectile splash radius.

- **2026-11-20 | Benchmark hard separation | Source implemented.** Added bounded sideways yielding for allied ranged units and local sidesteps under hard footprint checks.

- **2026-11-20 | FX2 | Source implemented.** Added progressive cracks using the existing instance stride, terrain-grounded pooled fragments with per-tick and active caps, and an FX2 toggle in UnitVisualConfig. Awaiting owner visual and FPS validation.

- **2026-11-20 | VIS-IDEAS1 | Planning only.** Added a Codex review backlog for eight optional unit and battlefield visual polish ideas under `VISUALS/FEEDBACK/`, indexed in visual-feedback and unit READMEs. Existing FX2 remains source-implemented; no visual or gameplay code changed.

- **2026-11-20 | FX2 tuning | Source implemented.** Thickened and darkened cracks, and tuned crumble deaths to emit six smaller pieces with slightly wider spread under the existing caps.

- **2026-11-20 | Bridges | Source implemented.** Added saved grid-aligned bridge drawing to the Level Editor and cached footprint-aware crossings for Fortress Defense and Preset Battle playtests. Awaiting owner gameplay validation.

- **2026-11-20 | Painted rock formations | Source implemented.** Replaced the flat rock mesh with deterministic, faceted columns on a shared rubble shelf. Kept painted-cell blocking and updated the height bounds used for airborne impacts.

- **2026-11-20 | Elevation brush | Source implemented.** Replaced Place hill with signed elevation strokes, preserving legacy hills and sharing the ground shader between sculpted terrain and flat areas. Added save and undo support.

- **2026-11-20 | Strong separation | Source implemented.** Added a live 0–10% overlap slider that relaxes Strong pair clearance while retaining its original behavior at 0%.

- **2026-11-20 | Preset playtest UI | Source implemented.** Shortened the bottom placement panel and arranged compact silhouette cards in two rows.

- **2026-11-20 | Hard separation | Source implemented.** Moved the live 0–10% allowance to Hard pair validation and restored Strong clearance. Tightening the allowance repacks transactionally.

- **2026-11-20 | ROCKET-TOWER1 | Source implemented; awaiting owner testing.** Added heavy 3×3 Rocket Tower with stepped beveled base, rotating two-barrel launcher and alternating pooled arcing rockets. Reused TwinRocket at 1.8× visual scale and 2× splash radius (2.5→5.0) through existing AreaDamage/trajectory/impact systems. Added benchmark/editor and Fortress Defense placement, Ctrl build menu at 1450 Carbon, and rocket stepping in melee-only benchmark compositions. Laser Tower remains unchanged. Source-only validation; owner to check visuals/FPS in Godot.

- **2026-11-20 | Projectile visuals | Source implemented.** Used faction-catalogue colours to tint projectile trails and explosive impacts through the existing shared batches.

- **2026-11-20 | Railgun Tower | Source implemented.** Converted the legacy laser tower to a three-second sweeping, piercing beam and added weapon-specific recoil for the rail barrel and individual rocket tubes. Preserved the tower resource path and save ID.

- **2026-11-20 | Defense catalogue compile fix.** Passed the draft projectile catalogue when restoring Entity Editor test layouts and reused the compiled building catalogue on startup.

- **2026-11-20 | Chevron Heavy Artillery Tier 3 | Source implemented, owner testing pending.** Increased size multiplier to 1.25×, changed physical SizeTier 2 → 3, reduced authored speed 1.5 → 1.2, raised HP 350 → 500. Added editable Chevron-only artillery barrel length multiplier set to 2.0×, compiled into shared UnitOutline so the beveled barrel, real projectile muzzle, editor preview and circular clearance all follow the same extended tip. Other artillery targeting, shell splash, recoil, damage and cadence unchanged. Updated Entity Editor and unit/rendering docs; no Godot runtime or FPS testing performed.

- **2026-11-20 | Slope movement | Source implemented.** Added directional grade speed scaling, Size Tier uphill caps and a 10% downhill cap across ordinary movement, guards, commands and charges.

- **2026-11-20 | Default level terrain.** Shared the sculptable ground resource across Preset Battles, Fortress Defense and the Level Editor template, and initialized the empty Preset Battle Level 001 with that terrain.

- **2026-11-20 | PRISM1 | Source implemented.** Added the Tier 2 Prism Lance, batched charge and discharge visuals, a nearest-first piercing shot with a per-tick budget, and Fabricator production. Awaiting owner gameplay and FPS validation.

- **2026-11-20 | Hexagon armour mesh | Source implemented, owner visual/FPS validation pending.** Added optional six-panel raised armour and a dark central inset to the shared Hexagon mesh, independent of Circle's enhancement toggle. Preserved MultiMesh rendering, previews, FX2 cracks, unit stats and collision footprint; no runtime Godot or FPS tests performed.

- **2026-11-20 | Battlefield weather | Source implemented.** Added live mist density, drift speed and haze controls to Benchmark and Preset Battle playtests. The weather uses one optional depth-aware camera pass.

- **2026-11-21 | Battlefield weather | Source implemented.** Blended drifting cloud layers and added feathered river mist from the compiled water footprint within the existing camera pass.

- 2026-11-21 — SHIELD1 — Implemented shared ally shields, the buildable Shield Generator and trainable Mobile Generator, batched shield-hit shells, and playtest controls. Catalogue references checked; Godot gameplay and performance await owner validation.

- 2026-11-21 — SHIELD1 — Enabled standard melee targeting and light attacks for the Mobile Generator, and reduced its base movement speed from 2.4 to 1.8. Source reviewed.

- 2026-11-21 — SHIELD1 — Enlarged shield shells slightly and increased cyan opacity at low charge so shields read at battlefield zoom. Source reviewed.

- 2026-11-21 — SHIELD1 — Tinted shield shells and impact flashes from the faction palette and brightened the shell edges. Source reviewed.

- 2026-11-21 — SHIELD1 — Replaced faceted shells with fitted round plasma bubbles in one shared MultiMesh. Added drifting faction-tinted rims. Source reviewed.

- 2026-11-21 — LEVEL-EDITOR — Added absolute Set Height painting with adaptive curved transitions, finer manual strength steps, and per-click undo. Source and falloff reviewed.

- 2026-11-21 — BENCH0 — Added playtest orthographic tilt and perspective free roam with right-drag look and keyboard flight. Source reviewed.

- 2026-11-21 — NAV — Use movement obstacles for melee contact across painted water so units can pursue a route around the bank. Projectile sight retains its existing rules. Source reviewed.

- 2026-11-21 — NAV — Fall back to a budgeted individual route when both shared route resolutions are unusable, avoiding permanent shared-cache stalls at obstacle corners. Source reviewed.

- 2026-11-21 — Terrain — Apply the Benchmark steel-slate material to campaign ground and painted elevation, with the map outline and editor grid. Source reviewed.

- 2026-11-21 — NAV — Hold for a verified detour instead of advancing into a blocked corridor. Added playtest counters for route waits and cached stalls, plus individual route failure details. Source reviewed.

- 2026-11-21 — NAV — Sample eight alternate attack bearings on failed combat route builds and report the number of valid attack points on individual failures. Revalidate cached attack endpoints against the current attack distance.

- 2026-11-21 — TOWER-STD2 — Shared tower initialization and explicit weapon dispatch. Authored walls now pass their world-space vertical bounds to existing airborne collision. Updated the tower standard with audit findings and runtime checks.

- 2026-11-21 — NAV — Allow outward movement from initial obstacle-clearance overlap and probe short, full-footprint escape moves after failed individual routes. Existing route budget retained.

- 2026-11-21 — NAV — Handle near-tangent obstacle contact in route recovery and report whether an exit was found. Normal corridor clearance is unchanged.

- 2026-11-21 — EDITOR-LEVEL-PICKER — Replaced campaign and level dropdowns with two mode tabs and a non-scrollable responsive grid of direct-open level buttons. Preserved new-level, current-map return and unsaved-session confirmation. Source reviewed; awaiting owner validation.

- 2026-11-22 — UNIT-BALANCE — Doubled Prism Lance visual/collision scale (1.0→2.0), advanced physical Size Tier (2→3), and doubled its pooled beam flash (0.18→0.36 s) without changing one-tick damage. Renamed Chevron Heavy Artillery to Light Artillery, preserving stable ID and all other stats, and halved its Artillery Shell blast radius (7→3.5) while retaining the 31.25% edge-damage fraction. Updated relevant current documentation; owner Godot validation pending.
- 2026-11-22 · Broadside Artillery Tower — Renamed the Rocket Tower, set its targeting range to 18–72 units, increased its projectile arc by 50%, and pitched both barrels up 15° with matching muzzle and recoil transforms. Source implemented, awaiting Godot playtest.

- 2026-11-22 · CAMPAIGN1-A — Added Preset Battles Headquarters, profile-specific 500-Credit saves, permanent roster recruitment and legacy completion migration. Source implemented, awaiting owner validation.

- 2026-11-22 · CAMPAIGN1-B — Connected owned-roster Blue deployment to authored Red forces and the shared battle simulation, with results and retry. Source implemented, awaiting owner validation.

- 2026-11-22 · CAMPAIGN1 — Fixed the deployment toggle signal binding and qualified the save-lock file access type to resolve C# build errors.

- 2026-11-22 · AutoBattler — Renamed the campaign, updated scene and editor references, and corrected the duplicate level order that blocked the Campaign menu.

- 2026-11-22 · AutoBattler — Replaced recruitment rows with compact responsive cards and fixed quantity toolbar wrapping.

- 2026-11-23 · AutoBattler — Improved recruitment readability with available and locked sections, aligned price and ownership, and compact recruit actions.

- 2026-11-24 · AutoBattler — Reset authored maps to blank editable scenes with centered deployment dividers. Original maps are backed up on `backup/autobattler-maps-2026-11-24`.

- 2026-11-24 — Obliterator. Added a Tier 2 single-target melee unit and a reusable first-hit multiplier per attacker and defender. Source implemented, awaiting owner validation.

- 2026-11-24 — Enabled structure targeting for Twin Rocket Launcher and Light Artillery at their existing weapon ranges. Reuses shared structure acquisition and projectile damage. Source implemented, awaiting owner validation.

- **2026-11-24 | Artillery tuning | Source implemented.** Reduced only Broadside Artillery Tower's projectile arc multiplier from 1.5 to 1.1 (18 → 13.2 maximum arc rise). Light Artillery's existing Chevron barrel now elevates 30° via an editable unit property, with matching shared mesh, projected preview and actual raised launch origin. Preserved full-length separation clearance, projectile definitions, targeting, attack stats and other units. Godot visual/runtime validation pending.

- 2026-11-24 — Added budgeted static-tower approach checks and temporary per-soldier tower skips. Moved Benchmark faction selection and defense brushes into the placement bar and added a Game Editor return button. Source implemented, awaiting owner validation.

- 2026-11-24 — Added Benchmark faction color buttons, tinted silhouettes, and compact placement cards with base HP and damage. Source implemented, awaiting owner validation.

- 2026-11-24 — Added the AutoBattler Level Editor placement palette with Units, Defenses, Terrain, and Setup tabs. Shares Benchmark placement card styling and preserves authored Red placement. Source implemented, awaiting owner validation.

- 2026-11-24 — Added optional independent AutoBattler Blue reserves and Red authored reinforcements, with battle-clock arrivals and edge placement validation. Source implemented, awaiting owner validation.

- 2026-11-24 — Added Red reinforcement staging-grid painting, validated battlefield entry previews, and ordered off-map marches with footprint-based combat handoff. Source implemented, awaiting owner validation.

- 2026-11-24 — Batched Level Editor paint previews to reduce Godot render-resource churn during drag strokes, skipped no-op brush updates, and flushed pending paint before recording undo. Crash mitigation, awaiting owner validation.

- 2026-11-24 — Kept forest preview nodes, meshes and materials alive across brush updates to address repeated Godot .NET disposal crashes. Windows verification pending.

- 2026-11-24 — Added a top-right elapsed simulation clock to AutoBattler campaign battles and Level Editor playtests. Source implemented, awaiting owner validation.

- 2026-11-24 — Moved AutoBattler reinforcement settings and authoring actions into the bottom Simulation tab.

- 2026-11-24 — Sized ranged recoil for all battle slots including reserves, and clipped Red ingress meshes at the battlefield edge. Runtime validation pending.

- 2026-11-24 — Slowed painted reinforcements to formation pace and gave all ranks a common combat handoff line to reduce bunching. Runtime validation pending.

- 2026-11-24 — Moved deployment brush controls beside unit selection and reused Fortress Defense footprint outlines for brush and rectangle previews. Runtime validation pending.

- 2026-11-24 — Reused Level Editor unit and tower preview batches across placement edits and skipped unrelated scenery rebuilds on ordinary placement. Windows crash validation pending.

- 2026-11-24 — Added opt-in Benchmark directional lighting and real-shadow comparisons with adjustable shadow distance, shared unit materials, and shadow-receiving ground. GPU performance and visual validation pending.

- 2026-11-24 — Added per-level base terrain, industrial walls with solid closed-loop fill, and updated water, boulder and pine visuals. Runtime validation pending.

- 2026-11-24 — Enabled Light Artillery-style visual firing recoil on Twin Rocket Launcher (0.35-unit kick, 0.4-second recovery). Uses existing shared recoil system; combat stats and simulation positions unchanged. Runtime validation pending.

- 2026-11-24 — Moved Industrial Walls to Terrain with single-cell, line, and rectangle brushes. Removed the rubble shelf, varied the boulder meshes, and added batched directional scenery contact shadows. Godot .NET runtime validation pending.

- 2026-11-24 — Removed automatic Industrial Wall loop fill from editor previews and battles. Rectangle Fill still paints solid blocks. Godot .NET runtime validation pending.

- 2026-11-24 — Added shaded steel panel bevels and amber wall lights, plus beveled basin rims, cyan retaining-wall lights, and water caustics. Godot .NET visual validation pending.

- 2026-11-24 — Broadside visual pass: added shared chamfered charcoal armor, faction-colored plating and trim, reinforced rotating head and twin barrels using existing MultiMesh batches. Preserved gameplay, footprint, muzzle alignment and independent recoil; Godot visual validation pending.

- 2026-11-24 — Made amber wall lights sparse and deterministic, deepened industrial ground shading, and added baked ground shadows along exposed wall edges. Godot .NET visual validation pending.

- 2026-11-24 — Broadside visual pass 2: strengthened corner armor, turret silhouette and barrel housings; added faction-emissive power rails and status strips using the same shared batches. No weapon, footprint or global glow changes; Godot visual validation pending.

- 2026-11-24 — Applied the shared directional sun and lit unit materials in AutoBattler and Fortress Defense, keeping fake ground shadows. Added Offense as an empty campaign menu entry. Godot .NET runtime validation pending.

- 2026-11-24 — Added directional shading to shared defense tower armor, including Broadside, while retaining emissive trim and fake ground shadows. Godot .NET visual validation pending.

- 2026-11-24 — Reduced Obliterator size multiplier from 1.0 to 0.9 and Prism Lance from 2.0 to 1.6 (10% and 20% smaller, respectively). Existing size tiers and authored combat stats unchanged. Configuration-only source review; in-game validation pending.

- 2026-11-24 — Added battlefield sun shading to painted rocks, trees, and industrial walls. Preserved fake shadows, canopy fading, and wall lamps. Godot .NET visual validation pending.

- 2026-11-24 — Added live sun strength, direction and material ambient fill controls to AutoBattler playtests. Fake shadows remain enabled. Godot .NET runtime validation pending.

- 2026-11-24 — Lifted shaded forest foliage and Broadside neutral steel at reduced ambient fill. Godot .NET visual validation pending.

- 2026-11-24 — Tuned pine crowns for greener sun-facing facets while restoring the previous shade fill. Godot .NET visual validation pending.

- 2026-11-24 — Shaped fake scenery shadows using a shared pine silhouette and terrain-following projected boulder outlines. Godot .NET visual validation pending.

- 2026-11-24 — Railgun visual pass: added a two-tone compact armored chassis, vented rotating carriage and emissive split-rail accelerator using the existing batches and muzzle/recoil transforms. Shared Broadside geometry helpers/material and added WORLD/BUILDINGS/authoring.md; Godot visual validation pending.

- 2026-11-25 — Added batched warm flight glare and lightly faction-tinted additive trails to rockets and artillery shells.

- 2026-11-25 — Strengthened team color on rocket and shell trails. Gave Broadside a dedicated faceted warhead and short batched flight smoke, retaining its flight and impact settings.

- 2026-11-25 — Light Artillery visual experiment: layered neutral-metal chevron hull, faction armor and emissive barrel accents behind the existing enhanced-mesh option. Shared UV mask preserves instance color/fracture buffers, lighting and reinforcement clip; gameplay and muzzle unchanged. Godot validation pending.

- 2026-11-25 — Added a pulsing faction hologram over painted deployment zones, softened the placement grid, and animated freshly painted units from small to a 110% overshoot before settling.

- 2026-11-25 — Shield Generator visual pass: shared two-tone radial reactor model and faint faction-colored coverage dome using compiled radius, a lazy compact batch, existing tower lifecycle and independent Benchmark visibility control. No shield mechanic or balance changes; Godot visual/GPU validation pending.

- 2026-11-25 — Light Artillery color refinement: faction-painted main chevron hull and barrel receiver with neutral-metal mechanical details retained. No geometry, material pipeline, other unit or gameplay changes; owner visual validation pending.

- 2026-11-25 — Reused explosion and shockwave effects for explosive structure hits, added batched armor chips and progressive defense cracks using the unit crack mask, and increased Broadside minimum range from 18 to 27. Light Artillery now uses a smaller version of the same warhead mesh with its own flight and damage settings. Godot .NET visual validation pending.

- 2026-11-25 — Made freshly painted unit previews pop faster with a 122% overshoot and a small rebound. Godot .NET visual validation pending.

- 2026-11-25 — Moved faction visual authoring to VISUALS/authoring.md and expanded it with faction-dominant mobile unit rules, separate unit/tower material and damage-feedback contracts, and mass-army performance guidance. Updated live documentation links; documentation only.

- 2026-11-25 — Staggered rectangle placement previews outward from the drag origin and reduced placement bounce speed to 75%. Godot .NET visual validation pending.

- 2026-11-25 — Set battlefield lighting defaults and AutoBattler lighting reset to 350% sun and 40% ambient fill.

- 2026-11-25 — Twin Rocket Launcher enhanced visual pass: layered faction-painted deep fork, gunmetal underframe, stepped rear deck and recessed twin launcher collars. Reuses the unit UV armor pipeline, authored mount poses and existing shared batches; gameplay unchanged. Owner validation pending.

- 2026-11-25 — Rebuilt bridges with terrain-following steel decks, beveled rails and amber markers. Replaced endpoint and width selection with a single rectangle drag. Bridge footprints still save as rectangles. Godot .NET visual validation pending.

- 2026-11-25 — Added terrain-following dirt and grass beneath painted trees, with continuous adjoining cells and irregular feathered forest edges. Godot .NET visual validation pending.

- 2026-11-25 — Enabled right-click bridge removal in Draw Bridge mode, with undo and redo and right-click cancellation during a placement drag.

- 2026-11-25 — Blended melee hit flashes 60% toward white to preserve faction readability. Godot .NET visual validation pending.

- 2026-11-25 — Added grounded attack scale pulses, a 35% melee hit tint, and a capped shared batch for clash sparks, directional cleave slashes, and cavalry charge dust. Godot .NET visual and performance validation pending.

- 2026-11-25 — Increased unit attack pulses to 15% and Diamond Cavalry top speed from 9.0 to 10.8. Cavalry moving in or out of combat now leaves batched dust that grows with actual speed.

- 2026-11-25 — Grouped lighting and fog controls in the left Rendering panel and revised painted water with moving ripple normals, viewing-angle reflections and directional glints. Godot .NET visual validation pending.

- 2026-11-25 — Railgun directed-energy visual refinement: tapered pedestal, narrow cradle, aft capacitor bank, four emissive induction coils and recessed focusing muzzle. Preserved shared armor material, footprint, exact beam origin and recoil transforms; no gameplay or extra batches. Owner visual validation pending.

- 2026-11-25 — Refined the enhanced Twin Rocket Launcher silhouette with tapered fork tips, swept shoulders and prong armor, a deeper visual notch, compact rear deck and tapered muzzle collars. Retained both authored mount poses, original collision outline, material colors, triangle topology and all gameplay. Owner visual validation pending.

- 2026-11-25 — Added a white-hot Railgun beam with faction glow, sustained muzzle glare and flickering impact sparks at observed contacts. Effects use capped shared batches. Godot .NET visual validation pending.

- 2026-11-25 — VIS-CIRCLE — Added an independent, default-on static Circle robot mesh trial with faction paint, visor, compact limbs and energy blade; visual-only heading uses existing movement/target data. Previous Circle mesh remains selectable; stats, footprint and other units unchanged. Source review only; owner visual/FPS validation pending.

- 2026-11-25 — VIS-CIRCLE-SWING — Optional 0.16-second procedural sword/forearm swing for the Circle robot, driven by existing attack feedback and tagged mesh vertices in shared lit/unlit shaders. Preserves fracture data and instance stride; no skeletal animation or combat changes. Awaiting owner visual/FPS validation.

- 2026-11-25 — Used each selected unit’s hull outline for deployment ghosts and halved both Twin Rocket Launcher mounts’ flight arcs. Godot .NET visual validation pending.

- 2026-11-25 — VIS-CIRCLE-WALK — Circle robot sword swing slowed to half speed (0.32s, original attack pulse unchanged); independent distance-driven alternating boot gait and restrained torso bounce with stable per-unit phase offsets and settling. Extra custom data is limited to opted-in Circle batches; shield shell indexing follows each batch stride. No combat or footprint changes. Source review only; owner visual/FPS validation pending.

- 2026-11-25 — Circle Infantry's robot mesh now uses turn-limited combat facing at 240°/s. It faces its target before swinging and follows deliberate movement while marching. Separation nudges no longer directly steer the renderer. Godot .NET visual validation pending.

- 2026-11-25 — Restored the Circle gait update omitted during the facing refactor.

- 2026-11-25 — Added a mipmapped forest-floor detail texture, continuous industrial wall tops, occasional loose stones in rock patches and batched amber wall-lamp ground spill. Godot .NET visual validation pending.

- 2026-11-25 — Replaced Strong with a live enemy separation toggle using the same pair scan. Allied contacts keep Normal separation and cavalry stops at surviving enemies after any resistance-based shove while the toggle is on. Godot .NET validation pending.

- 2026-11-25 — Removed the stray enemy correction from the allied yield helper to restore compilation.

- 2026-11-25 — Added AutoBattler deployment selection, editable attack-move routes, timed holds, and a local detection preview in the runtime Entity Editor. Godot .NET validation pending.

- 2026-11-25 — Preserved deployment formation offsets along opening routes, moved orders to a selection popup, added direct paint mode buttons, shortened Marksman, and added ranged attack rings to the Entity Editor. Godot .NET validation pending.

- 2026-11-25 — Opening attack-move curves now use pass-through waypoints and preserve marching speed between samples. Final arrival allows a small margin so rounding cannot prevent an order from completing. Godot .NET validation pending.

- 2026-11-25 — Added a live animated/classic Circle Infantry mesh switch to AutoBattler and the Benchmark. The switch refreshes the army renderer and materials while preserving the running simulation. Godot .NET validation pending.

- 2026-11-25 — Renamed the AutoBattler campaign display to Clash. The Level Editor can box-select starting Red soldiers and save opening Move and Hold orders that run in campaign battles and editor tests.

- 2026-11-25 — VIS-SQUARE — Added independently toggleable heavy Square infantry mesh (faction armor, shield and hammer), 0.40s procedural strike and distance-driven staggered heavy gait with smaller bounce. Shared Circle shader, attack feedback and per-batch gait data extended to Square; legacy mesh, Circle tuning and gameplay stats retained. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — VIS-HEXAGON — Added independent tier-3 siege robot mesh and walking/attack toggles. Central rotary blade sweeps alongside existing cleave contact effect; real radial stomp event drives separate bracing pose. Shared infantry animation data/armor pipeline reused; both older Hexagon meshes, damage cone, shockwave, cooldown, stats and footprint retained. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — VIS-TRIANGLE — Added independently toggleable light Triangle Archer robot mesh, 0.24s linear carbine recoil and distance-driven staggered gait; reused shared infantry animation/armor pipeline. Legacy mesh, long Triangle, projectile launch, aim spread, forest deflection, stats and gameplay retained. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — VIS-PENTAGON — Added independently toggleable tier-2 Pentagon Elite robot mesh, 0.46s shoulder-pivot energy axe cleave motion and distance-driven staggered heavy gait. Reuses shared infantry animation/armor pipeline; original mesh, existing cleave effect, damage cone, timing and gameplay stats retained. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — Redesigned Prefab Shelters into three compact 2×2 habitation variants with taller walls, airlocks, windows and distinct roofs. Stable grid-based variant selection, lazy per-design batches and preserved damage/erase lifecycle. Existing placements use the smaller footprint; no save schema or combat changes. Owner validation pending.

- 2026-11-25 — VIS-DIAMOND — Added independently toggleable Diamond Cavalry mechanical lancer mesh, +X four-leg distance-driven staggered gallop and 0.22s lance thrust on existing melee/trample feedback. Shared infantry animation/armor pipeline reused; original diamond, charge, separation, dust, contact effects and gameplay stats unchanged. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — Added a polygon Cliff Painter to the Level Editor. Closed outlines create a flat raised rock cap, rounded cliff corners, and height-aware projectile cover along the blocked rim. Undo and right-click removal restore the underlying terrain.

- 2026-11-25 — VIS-H-BREACHER — Added independently toggleable H-frame demolition walker mesh with twin synchronized 0.48s hydraulic ram animation on existing unit/structure attacks and distance-driven staggered four-pad gait. Reused shared armor and animation pipeline. Legacy mesh, body lunge, structure targeting, damage and gameplay footprint unchanged. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — VIS-MARKSMAN-PIKE — Added independently toggleable Long Triangle precision rifle robot and T-shaped Pikeman spear robot, 0.34s firing recoil and 0.30s melee thrust/bracing animation, with individual distance-driven staggered gaits. Shared infantry armor/animation pipeline reused; legacy meshes, original shot origin, recoil, anti-cavalry multiplier, stats and gameplay footprints retained. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — VIS-OBLITERATOR-PRISM — Added independently toggleable Obliterator shock infantry and Prism beam walker models, 0.36s powered blade thrust and 0.42s rail recoil, actual Prism charge-driven rail convergence, shared staggered gait. Preserved original meshes, size, first-hit/lunge, beam origin, charge, flash, damage and gameplay. Siege Ram untouched. Source review only; owner shader/visual/FPS validation pending.

- 2026-11-25 — Entity Editor: narrowed the unit picker and added temporary mesh previews on hover or keyboard focus. Source implemented, awaiting Godot .NET validation.

- 2026-11-26 — OFFENSE-HUD — Added a separate enemy Citadel HP strip beneath the army balance HUD, bound to actual objective health and refreshed at result. Resolve Offense victory/defeat at the tick boundary before destruction cleanup/navigation rebuild, stop remaining frame ticks and block accidental resume of a finished battle; reset on retry. Guard objective slot bounds. Screenshot showed repeated ArgumentOutOfRangeException without expanded stack; exact exception source not confirmed. Source review only; owner reproduction pending.

- 2026-11-26 — VIS-OBLITERATOR-RAM — Refined optional Obliterator assault mesh into a narrower upright biped (18% torso width reduction, shallower chest, slimmer shoulders, single spine pack, narrow pointed dagger), tighter gait and shorter cosmetic thrust; same height, attack timing and legacy toggle. Extended Siege Ram chassis/tracks 12% toward the rear, preserving front contact and piston motion. No stats, collision or catalogue changes; source review only, owner visual/clearance validation pending.

- 2026-11-26 — VIS-TRIANGLE-BOLT — Reduced basic Triangle Archer LaserBolt visual mesh from 0.0675 × 0.0675 × 0.51 to 0.045 × 0.045 × 0.44 units (one-third thinner, approximately 14% shorter). Long Marksman bolt, faction tint, flight, hit detection and damage unchanged. Resource/source review only; owner visual check pending.

- 2026-11-26 — AIR1-A: added authored Clash V-wing flights, separate air grid and fixed-step dogfights, variable altitude, and batched wingtip wisps. Source implemented, awaiting Godot playtest.

- 2026-11-26 — AIR1-A authoring: moved V-wing placement into the Clash Units roster, with faction selection, painted and erasable starting positions, preview, and undo/redo. Old flight counts remain readable. Awaiting Godot playtest.

- 2026-11-26 — Clash Units roster: added distinct Blue and Red V-wing cards with faction-tinted aircraft icons.

- 2026-11-26 — AIR1: shared unit definitions now drive aircraft cards, typed map starts and air combat stats. Added Blue aircraft painting to Test Clash deployment with faction colors and test-only placement.

- 2026-11-26 — Added capped, terrain-following ground glow to Triangle Archer laser bolts. Awaiting in-game visual validation.

- 2026-11-26 — Benchmark now defaults to a tier-weighted mixed roster with a single Dreadnaught and a small aircraft flight per side.

- 2026-11-26 — Added the per-unit Pulse on attack option with Dreadnaught disabled, plus the Clash Heavy Bomber, ground-only auto-fight, and editable opening bombing runs.

- 2026-11-26 — Heavy Bomber commits to a ground position before each pass, uses wider turns, and exposes a Bomb order in Clash authoring and test deployment.

- 2026-11-26 — Clash Level Editor authors Red aircraft only. Blue aircraft placement stays in Test Clash deployment.

- 2026-11-26 — AIR-VIS1 — Added independently toggleable faceted V-wing interceptor and Heavy Bomber airframes with shared faction armor material, cockpit/gun/exhaust detailing and bomber engine nacelles/payload-bay inset. Cached meshes shared by editor/deployment and battle; original wingtip/tracer anchors, flight and combat untouched. Legacy/custom meshes retained. Source review only; owner shader/visual validation pending.

- 2026-11-26 — Offense Blue attackers now use local defender acquisition so the default movement goal remains the Red Citadel between fights. Opening orders retain priority.

- 2026-11-26 — Added standalone Skirmishes menus and authoring destinations, preset rosters, and short Defense encounters with a Blue Citadel. Campaign retains recruitment and Fortress Defense has its own menu.

- 2026-11-26 — Level Editor now opens to Skirmishes and offers Fortress Defense as its other authoring mode.

- 2026-11-26 — SIEGE-RAM-SIZE — Owner-requested Tier-3 Ram enlargement: SizeMultiplier 1.5 and SiegeRam outline length proportion ×17/15, yielding +50% width/height and +70% total length versus the previous model, including existing rear extension. Compiled circular footprint radius 1.68 → 2.856. No change to tier, health, damage, raw reach, speed or attack timing; footprint-aware reach and navigation now follow the larger outline. Source review only; owner placement/bridge/structure-contact validation pending.

- 2026-11-26 — Army balance HUD now includes living aircraft in faction counts and bar shares, including air-only battles.

- 2026-11-26 — Aircraft cast offset ground silhouettes whose separation grows with flight height.

- 2026-11-26 — AIR-VIS2 — Upgraded default Heavy Bomber payload to a dark faceted finned model; added independently toggleable twin emissive flames and capped 1024-puff world-space dark smoke batches aligned with the existing nacelles. Preserved latest aircraft shadows, original payload, flight, targeting and blast settings. Source review only; owner Godot visual/shader/FPS validation pending.

- 2026-11-26 — Added Twin Minigun Tower: compact two-tone twin rotary clusters, shared direct-fire targeting and pooled alternating minigun rounds, source-footprint exclusion and terrain clipping, catalogue/editor/Fortress Defense registration. Provisional balance; owner Godot validation pending.

- 2026-11-26 — Added one short V-Wing engine flame to the shared aircraft exhaust batch. Both aircraft types now have hot cores and faction-tinted outer plumes. Engine emission ends on death and existing neutral bomber smoke fades in place.

- 2026-11-26 — Restored Red aircraft cards and placement previews in the Skirmish Level Editor by recognizing the tactical campaign IDs used by Skirmishes.

- 2026-11-26 — Added Tier 2 Interceptor Infantry with Strong Infantry melee, a rear AA launcher, and pooled guided missiles with faction-tinted exhaust and a six-second airburst fuse.

- 2026-11-26 — Added subtle faction tint and existing travelling ground glow to shared minigun rounds, enlarged Railgun/Twin Minigun flashes, and added a larger Broadside muzzle starburst plus capped faction-colored ground halo on successful launch. Visual-only; owner Godot validation pending.

- 2026-11-26 — Strengthened Railgun beam faction tint and added a terrain-sampled additive ground streak along the live clipped beam, sharing the existing dense beam lifecycle with a bounded lazy batch. No combat changes; owner Godot validation pending.

- 2026-11-26 — Integrated aircraft crashes with the shared lethal-hit path for dogfights and Interceptor missiles. V-Wings and Heavy Bombers fall with fire and smoke, burst on impact, and deal enemy ground splash damage before battle results resolve.

- 2026-11-26 — Shortened normal Heavy Bomber exhaust to a compact, translucent haze near the engine flames. Crash smoke remains separate.

- 2026-11-26 — Added click-to-inspect towers in tactical editor tests. Selection shows a footprint highlight, health bar, kills, and a lightly filled range circle. Kill credit follows tower beams and pooled projectiles, including splash.

- 2026-11-26 — Increased Twin Minigun Tower maximum range from 26 to 39 (1.5×) and Railgun Tower maximum range from 36 to 50.4 (1.4×). Minimum ranges and all other authored stats unchanged. Configuration-only source review; gameplay validation pending.

- 2026-11-26 — Softened the Railgun ground illumination with a rounded capsule falloff at both ends, retaining central brightness, width, faction tint, terrain fade and existing batch layout. Shader-only visual change; owner validation pending.

- 2026-11-26 — Added per-unit blocking wrecks for Tier 3 and above, enabled on Hexagon Siege. The dark, tilted hull settles into the terrain and joins the ground navigation field. Wreck rendering and route updates are batched and capped for initial testing.

- 2026-11-26 — Added temporary ground scorch marks for explosive projectile impacts and aircraft crashes, using a capped MultiMesh with slow fade updates and terrain sampling at impact.

- 2026-11-26 — Added Missile Barrage Tower (34 range, 12-round magazine, 6 shots/s, 8 s reload) and Long-Range AA Tower (95 range, heavy 2.2× missile, 6 s interval), sharing existing guided Interceptor missile pool and air grid. Added faction-armored vertical launch meshes, catalog/placement/inspection/Entity Editor and Fortress build registration. Aircraft combat runs in existing AirSquadron-enabled battles; Fortress air waves not implemented. Godot validation pending.

- 2026-11-26 — Shared the Railgun ground glow with Prism Lance and softened both beam tips. Reduced the Prism firing cycle from 9 to 6 seconds by shortening recovery. Increased Siege Ram speed from 1.4 to 1.54.

- 2026-11-26 — Ground units now route through strictly lower-tier wrecks and remove them on physical contact. Same-tier and heavier wrecks still block movement.

- 2026-11-26 — Explicitly classified V-Wing as Size Tier 1 and Heavy Bomber as Size Tier 2.

- 2026-11-26 — Anti-air towers now emit artillery-style smoke from the launch socket on successful guided missile launches. Barrage puffs use 0.55× scale and the long-range plume uses 1.60×, sharing the existing muzzle-smoke batch.

- 2026-11-27 — Added Conquest and Missions under Campaign on the profile menu. Conquest has a placeholder page, Missions opens the existing campaign entries, and Skirmishes remains directly accessible.

- 2026-11-27 — Added Skirmishes and Missions selectors above the Clash, Offense, and Defense tabs in the Level Editor. Both use their existing separate save destinations. Fortress Defense retains its own level list.

- 2026-11-27 — Added the Tier 2 Rally Commander with a tall pennant and an area pulse that temporarily boosts nearby allied ground troops. The pulse shares the soldier grid and shockwave batch.

- 2026-11-27 — Added live Barrage magazine indicators, white Railgun cooldown charging, faint faction shield waves, low-health dark building smoke, sparks and tower base light flicker, pooled visual-only building destruction bursts/chips/scorch/smoke, and optional Siege Ram tread marks (Entity Editor flag). Existing gameplay and tower batches preserved; owner visual/FPS validation pending.

- 2026-11-27 — Rally Commander tuning: size multiplier 0.9 → 1.08 (+20% linear scale and footprint), rally radius 18 → 14.4 (−20%), successful pulse cooldown 12 → 8 seconds (+50% frequency). Shared pulse ring follows the new radius. Five-second non-stacking buff, 15% boost, initial delay, empty-target retry and other stats unchanged. Source review only; owner Godot validation pending.

- 2026-11-27 — MAPGEN1-A/B: Added Blank and Procedural new-level choices, seeded map previews, editable elevation/scenery, and footprint-checked River Divide bridges. Generation uses the normal editor history and save flow. Owner Godot validation pending.

- 2026-11-27 — MAPGEN1 scenery: Added whole-map forest targets, Scattered Groves and Large Forest patterns, more varied rock outcrops and rolling terrain, and actual coverage in the preview. Owner Godot validation pending.

- 2026-11-27 — MAPGEN1: Allowed Large Forest to grow through the passable center lane on dry maps, removing the straight clearing. Bridge approaches and the rock clearance checks remain in place.

- 2026-11-27 — Changed the forest maximum range penalty for ranged ground units from 50% to 20% and applied it to Dreadnaught turrets. The shared range checks use the attacker's current forest cell.

- 2026-11-27 — Increased the forest maximum attack range penalty for ranged ground units from 20% to 35%.

- 2026-11-27 — Added direct projectile body-impact sparks and cosmetic shield ricochets for Triangle Archer bolts/minigun rounds. Reuses swept contacts and actual health/shield outcomes, shared contact spark pool and one bounded reflected-tracer batch. Resource opt-in, no combat or collision changes; owner validation pending.

- 2026-11-27 — MAPGEN1: Removed the full-length rock clearance exclusion from both forest patterns on all layouts. Trees still respect water, bridges and protected areas.

- 2026-11-27 — MAPGEN1: Removed map-spanning scenery clearance strips and straight-route validation from procedural layouts. Kept local clearance for bridge decks and the starting fortress.

- 2026-11-27 — Enabled cosmetic shield ricochets for the Marksman's LongLaserBolt via the existing projectile opt-in. No gameplay or rendering-system changes; owner validation pending.

- 2026-11-27 — MAPGEN1: Smoothed River Divide’s banks along the meander and removed auto-generated bridges. Crossings can be drawn manually in the editor.

- 2026-11-27 — Added a paintable marsh surface with brush and rectangle editing, undo and saves, batched terrain mesh rendering, and tier-based ground movement penalties in Skirmish and Fortress Defense playtests. Owner Godot validation pending.

- 2026-11-27 — Added opt-in shell casing ejection and size to unit/defense definitions and Entity Editor, enabled only on Broadside Artillery. Shared lazy 256-case visual pool with brass mesh, tumble, terrain bounce and fade; successful ground projectile/Dreadnaught minigun hooks. No gameplay changes; owner validation pending.

- 2026-11-27 — Upgraded Commander rally markers to pulsing overhead faction chevrons tied to buff expiry; added 30-second burnt building husks to the existing capped wreck field, with tier-4 movement collision, higher-tier crush and placement protection. Shared rubble mesh, existing destruction effects retained; owner validation pending.

- 2026-11-27 — Restored the LINQ import required by the procedural level picker’s `Single` call.

- 2026-11-27 — Tuned procedural elevation levels below 9 for gentler relief and reduced small-scale variation. Level 0 is flat and level 1 uses one ninth of its previous relief amplitude.

- 2026-11-27 — MAPGEN1: Added a Cliffs layout with a density slider, native closed Cliff Painter outlines, preview and undo. Open Plains starts with flat ground and lets authors add elevation and scenery independently.

- 2026-11-27 — Wreck obstacle refreshes now defer costly unit-type route graphs until requested and build at most one per route update. Collision uses the refreshed obstacle field immediately. Owner performance validation pending.

- 2026-11-27 — Marsh paint now lowers the shared terrain surface by up to 0.32 world units with feathered edges, and renders with streaked muddy water and subtle ripples.

- 2026-11-27 — Shield Generator buildings now charge a shared interception dome in place of unit shield coverage. Projectile definitions select Light, Standard or Heavy contact behavior, with friendly pass-through and localized shield ripples. Source review only; Godot validation pending.

- 2026-11-27 — Increased the Shield Generator dome radius from 21 to 24.15 world units and made the dome active whenever it has positive energy.

- 2026-11-27 — RUBBLE1 / ELEV2: Added three neutral rubble paint variants with batched husks, ground slowdown and structural cover. Added configurable seven-level elevation painting on the shared heightfield, with brush, rectangle and undo. Godot owner validation pending.

- 2026-11-27 — BARRICADE1: Added faction-painted Light Barricades with fixed-step traversal damage, heavy crush, height-aware projectile interception and static batching. Navigation and targeting sight use their existing fields. Owner tuning and validation pending.

- 2026-11-27 — ROAD1: Added saved road paint with brush and rectangle editing, terrain-following industrial pavement, and a configurable 20% ground movement bonus. Pathfinding remains unchanged. Owner Godot validation pending.

- 2026-11-27 — GEO1: Added neutral, placeable geothermal vents with configurable cycles, pooled steam visuals and tier-scaled ground-unit launches. Flight uses shared terrain and obstacle checks. Owner Godot validation pending.

- 2026-11-27 — TRENCH1: Added two-click trench authoring, heightfield excavation and end ramps, movement-only tier restrictions, and ground targeting concealment with a firing reveal. Source review only; owner Godot validation pending.

- 2026-11-27 — HUD1 — Added the tactical combat HUD for Skirmishes and Missions, including fixed-step time and speed controls, Citadel health, cached faction statistics and an interactive terrain/density minimap. Source implemented pending Godot visual and large-battle validation.

- 2026-11-27 — TRENCH1 — Fixed a compile error by passing the concealment flag through recursive pursuit searches.

- 2026-11-27 — Fixed trench placement on mouse release and added a Scenery palette for persistent, crushable destroyed buildings using the shared wreck mesh and navigation system.

- 2026-11-27 — CLIFF2: Increased deterministic cliff-face relief and broad irregular buttresses; added varied stone strata and plateau surface detail. Authored rim, plateau height and navigation unchanged. Source review only; owner visual validation pending.

- 2026-11-27 — CLIFF2 — Prevented painted ground-cover triangles from bridging cliff tops and lower terrain.

- 2026-11-27 — Narrowed and lined trenches with steel and asphalt, moved their entries to opposite sides, and added a Tier 4 direct-fire tank with a tracked chassis and firing recoil.

- 2026-11-27 — Fixed editor ground material updates overwriting steel and asphalt trench lining, and narrowed the side ramp openings.

- 2026-11-27 — Gave the tank a recoiling barrel, hull pitch, track smoke and a 3-unit shell blast, and disabled its firing size pulse.

- 2026-11-27 — Enforced a two-tier shove limit in crowd separation, allied yielding and cavalry charges.

- 2026-11-27 — TANK-VIS1 — Added optional sleek faceted Tier 4 tank hull/turret, layered track skirts, rear vents and segmented recoiling gun with original muzzle/footprint. Enabled shared shell casing ejection at 0.8× from hull-facing turret port on successful shots. Original model selectable; recoil, chassis pitch, smoke, tread marks and combat unchanged. Source review only; owner Godot visual and casing alignment checks pending.

- 2026-11-27 — TURRET1 — Added independent primary turret aiming, authored Tank mount and batched turret visuals, Entity Editor mount controls, and append-only Dreadnaught reinforcement state. Awaiting Godot validation.

- 2026-11-28 — Increased stationary Shield Generator radius by 20% (24.15 to 28.98 world units), keeping dome visuals and gameplay coverage/interception aligned. Mobile Generator and other shield stats unchanged.

- 2026-11-28 — TREE visual polish: Added deterministic taller pines, varied crown proportions and yaw, and irregular staggered branch tiers using the existing batches. Preserved forest gameplay, canopy fade and world-direction sway. Source review only; owner visual validation pending.

- 2026-11-28 — Reduced Tank size multiplier by 10% (1.55 to 1.395) and shifted enhanced hull, turret housing and track skirts to gunmetal with retained faction glacis, roof and central skirt accents. Existing turret scaling, Tier 4, combat stats and other units unchanged. Source review only; owner validation pending.

- 2026-11-28 — Added an independently aimed short-range roof minigun to the Tank, with a separate cooldown and shared projectile and rendering systems.

- 2026-11-28 — Added unlimited airstrike and repair pod calls to the Level Editor Clash sandbox. Support craft and drones are untargetable visual objects.

- 2026-11-28 — UNDERGROWTH1 — Added Grassland, Rocky and Marsh paint presets with chunked decorative meshes, terrain and building masking, save data and editor stroke history.

- 2026-11-28 — EDITOR-UNDO1 — Added compact toolbar history buttons with shortcut tooltips and live enabled states using the existing editor history.

- 2026-11-28 — Added UNIT-STD1, a mandatory unit creation standard grounded in the current ground/air roster, compiled catalogue, combat/mount paths, visual opt-ins, editor and mode integration. Linked from root guidance, unit README and visual authoring guide. Documentation only; no runtime or balance changes.

- 2026-11-28 — Added provisional Tank Fabricator recipe (1 / 220 Carbon / 22s) and allowed intentionally absent recipes to remain unavailable instead of preventing catalogue compilation. Upgraded Mobile Generator to two-tone radial reactor carrier, sharing animated faceted energy core with stationary Shield Generator through existing mesh/material batches. No shield/combat changes; owner validation pending.

- 2026-11-28 — IMPACT1 — Added configurable directional Heavy-projectile rocking for surviving, unshielded Tier 2+ units using the existing damage and render passes.

- 2026-11-28 — Fixed direct explosive hits on large units whose centers fall outside the blast radius. Raised Tank cannon damage to 180 and shell splash radius to 3.45.

- 2026-11-28 — Added compact size tier labels to unit cards in the editor, benchmark and battle deployment bars.

- 2026-11-28 — Made Tier 6 and larger units immune to cosmetic Heavy projectile wobble.

- 2026-11-28 — Moved unit size tiers into the top-right corner of placement cards as numbers only.

- 2026-11-28 — Reduced the default ground-unit damage pulse from 6% to 3%.

- 2026-11-28 — Tapered ground-unit hit size pulses by tier, with no hit size expansion at Tier 4 or higher.

- 2026-11-28 — Added opt-in fake faction-tinted ground aura for Mobile Generator (1.4× footprint radius, 0.16 intensity), Entity Editor controls and one lazy 256-slot ArmyRenderer batch. Gentle shader pulse matches the shield reactor; no real lights or gameplay changes. Source review only; owner validation pending.

- 2026-11-28 — BENCH0: Defaulted the standalone benchmark to 2,000 mixed-roster units and widened the ranks with a smaller opening gap. Source implemented, awaiting owner validation in Godot.

- 2026-11-28 — Refined enhanced V-wing and Heavy Bomber with gunmetal-dominant hull/wings, faction inset armor, thicker wing sections, raised cockpits, layered nacelles and stronger baked directional bevels. V-wing central nozzle matches existing single flame; original wingspans, weapons, flight, exhaust and custom/legacy selection unchanged. Source-only review; owner validation pending.

- 2026-11-28 — Front menus: Size programmatically created menu roots to the viewport so Skirmishes and other mode screens display their contents. Confirmed the authored Clash Level001 is registered.

- 2026-11-28 — Skirmishes briefing: Added a tactical map and objective layout with compact icon-and-count rosters, hover names, and a preview of the Editor Test Clash support abilities. Source reviewed, awaiting Godot visual validation.

- 2026-11-28 — Deployment HUD: Replaced the player-facing deployment sidebar with a compact placement dock, icon-and-count roster, strength strip, and collapsible reserve controls. Layout primitives checked in Godot, awaiting in-game validation.

- 2026-11-28 — Deployment preview: Rectangle previews budget available units and simulation slots in placement order and draw red X markers on eligible slots beyond those limits.

- 2026-11-28 — Skirmishes briefing: Refined the pre-deployment screen with a dark navy/cyan tactical frame, chamfered faction roster panels and compact wrapping icon/count chips, square one-shot map preview and legend, and stronger Back/Deploy styling. Preserved navigation, authored roster calculations and support availability. Source reviewed; Godot visual validation pending.

- 2026-11-28 — Commander morale and veterancy: Added live-strength and size-tier routing odds, sparse obstacle-aware retreat movement, and kill-based ranks with overhead chevrons and stars. Increased Rally Commander size by 15%. Source reviewed, awaiting in-game validation.

- 2026-11-28 — SKIRMISH-BUDGET1: Added same-screen Blue army sliders, Fabricator-based credit pricing, session-only deployment rosters and undoable army-mode authoring. Assigned 1,000 Credits to the existing Clash and Offense maps and preserved their presets.

- 2026-11-28 — Dense Forest and veterancy: Added a two-tree brush layer with concealment, ranged fire restrictions, and Tier 4+ movement blocking. Stacked veteran chevrons and scaled promotion thresholds by size tier.

- 2026-11-28 — Skirmish briefing: Compacted army builder rows and kept slider tracks stable while enforcing the shared budget on the edited unit.

- 2026-11-28 — BATTLE-RATING2: Rebalanced the 22-unit catalogue using compiled weapon behavior and added explicit rating calculation and application in the Entity Editor. Documented the audit and assumptions.

- 2026-11-28 — SKIRMISH-BALANCE1: Added authoring-only budget recommendations with Red reserve and aircraft strength, Fabricator-equivalent pricing, eligibility warnings and difficulty multipliers. Added a live Blue/Red strength comparison to the briefing.

- 2026-11-28 — BATTLE-RATING2 fix: Corrected the H Breacher catalogue constant in the rating calculator.

- 2026-11-28 — Dense Forest now renders four tightly clustered trees per cell. Renamed Map Size to Map Settings to make the Skirmish budget controls easier to find.

- 2026-11-28 — Level Editor: Clarified the Map Settings toolbar control and separated map, camera and mode settings into scrollable tabs. Highlighted the budget recommendation and kept Apply Settings in the dialog footer.

- 2026-11-28 — TERRAIN-COMBAT1 source implemented. Eligible ground attacks use shared elevation damage, with per-hit melee and beam scaling, launch-time direct-fire scaling and a live Benchmark toggle. Awaiting owner gameplay validation.

- 2026-11-28 — BRIEFING-BLUE1 — Added live Blue Starting Forces roster chips and total to budget Skirmish briefings, with bounded, bidirectional unit-icon transfers on slider release. Budget/deployment logic unchanged; source review only, owner Godot layout and animation validation pending.

- 2026-11-28 — Aligned pre-deployment unit sliders by sharing price, quantity and cost widths across purchasable unit rows.

- 2026-11-28 — Prevented the isometric camera from zooming when wheel events pass through hovered UI, including the Level Editor palette and scroll limits.

- 2026-11-28 — Ground-unit direct-fire projectiles now check terrain line of sight from the muzzle before launch. Fortress wave shots at the Citadel use a terrain-relative aim height.

- 2026-11-28 — Shared unit pricing: Tank 1,000, Twin Rocket Launcher 100, Light Artillery 200 and Rally Commander 500 Credits per unit; added provisional Siege Ram price of 250. Preserved existing batch sizes and times; new Commander and Ram recipes produce one unit in 25s and 20s respectively. Shared Fabricator/Skirmish pricing updated; owner gameplay validation pending.

- 2026-11-28 — Direct-fire ground units continue pursuing in-range enemies when terrain blocks their shot, within existing order and guard constraints.

- 2026-11-28 — SKIRMISH-BALANCE1 correction: Base suggestions on Red equivalent Fabricator cost, not forced parity of a hypothetical Blue mix. Retain advisory strength and capacity checks and flag overly strong single-type purchases. Set Clash Level003 to 3,500 Credits; other saved budgets unchanged. Source reviewed, owner gameplay validation pending.

- 2026-11-28 — HUD-CAMERA1 — Added tactical minimap camera yaw/tilt sliders and top-down/isometric toggle using the existing camera, plus 3× Shift pan speed for orthographic views. Source review only; owner Godot layout/input validation pending.

- 2026-11-28 — Tier 2+ ground unit meshes now pitch and roll with terrain in the existing batched renderer. Dreadnaught mount visuals follow the hull tilt. Awaiting Godot visual validation.

- 2026-11-28 — Steel Slate and Industrial ground materials now shade terrain slopes using the battlefield sun direction, with flat-ground brightness preserved. Awaiting Godot visual validation.

- 2026-11-28 — MAPGEN1 dense forest: Added a seeded dense share slider within total forest coverage, distinct preview color and actual regular/dense coverage reporting. Reuses the existing dense forest paint and obstacle budget, with a reported shortfall if necessary. Source reviewed; owner Godot validation pending.

- 2026-11-28 — Tactical HUD polish: Restored a smoothly animated BattleRating balance strip above fixed-width centered faction panels and timer. Army health now retains cumulative deployed maximum HP after deaths/retreats; actual healing and arriving reinforcements can restore it. Baked regular/dense forest tint into the static minimap texture. No extra per-unit scans or minimap refresh cadence changes; source reviewed, owner Godot validation pending.

- 2026-11-28 — ROCK-VIS: Broke up painted rock alignment with seeded irregular broad-boulder anchors, off-center terrain-seated rocks, rotated asymmetric facets and scattered chips. Preserved painted obstacle footprints, height bounds and existing mesh batches; owner visual validation pending.

- 2026-11-28 — Increased directional slope contrast on Steel Slate and Industrial ground for readability at battle zoom. Awaiting Godot visual validation.

- 2026-11-28 — EARTH1 — Added Natural Earth base terrain with seamless world-space soil/gravel, mipmapped detail and slope shading, selected initially for new editor levels. Existing map styles, terrain geometry and painted overlays unchanged. Source review only; owner Godot shader/visual/GPU validation pending.

- 2026-11-28 — CONQUEST1 — Replaced the Campaign placeholder with a 12-territory strategic map, commander rosters, adjacent movement, captures, turns, cancellable hostile encounters and atomic profile saves. Source checks passed. Godot .NET gameplay validation pending.

- 2026-11-28 — CONQUEST2 — Added Conquest Credits, territory income, Fabricator queues, commander recruitment and garrison transfers, bounded Red turns, atomic auto-resolve and version 1 save migration. Source reviewed. Godot .NET validation pending.

- 2026-11-28 — CONQUEST — Fixed starter rosters and production recipes to reference the stable IDs on RuntimeUnitCatalog. Source references checked. Godot .NET build pending.

- 2026-11-28 — PROC-FOREST2 — Dense forest now grows compact connected pockets from the interior of the largest woodland components rather than selecting scattered canopy noise peaks; total forest coverage and obstacle budgets retained. Forest coverage and rock density now use percentage sliders. Source reviewed; owner preview and map validation pending.

- 2026-11-28 — Refined ability airstrike/repair transports with thick gunmetal/faction airframe, 12% slower flight (105 to 92.4), white fading wingtip wisps and offset terrain-sampled fake shadows. Repair drones now have metallic faceted armor, faction accents and shader-spun twin rotors. Preserved damage/healing/drop/flight path rules; travel timing increases with lower speed. Source review only; owner validation pending.

- 2026-11-28 — PROC-FOREST2 — Fixed C# definite-assignment errors by wiring percentage slider preview invalidation after the preview label and Generate button are initialized. Forest generation and slider behavior unchanged; source reviewed, owner build pending.

- 2026-11-28 — CONQUEST2.5 — Added Vesper’s 3D strategic terrain, orthographic camera, shared faction borders and terrain picking, projected labels, strategic landmarks, and a contextual command HUD. Verified border geometry in a bounded check. Godot .NET gameplay and visual validation pending.

- 2026-11-28 — Reduced Tank SizeMultiplier by 20% (1.395 → 1.116), Twin Rocket Launcher by 10% (1.25 → 1.125), and increased Diamond Cavalry by 10% (1.35 → 1.485). Shared mesh, footprint and mount scaling retained; tiers and authored combat stats unchanged. Resource review only; owner placement and visual checks pending.

- 2026-11-28 — Reduced Triangle Archer range by 10% (25.6 → 23.04) and Marksman range by 15% (48 → 40.8). Other authored stats, Battle Rating and prices unchanged. Resource review only.

- 2026-11-28 — MISSIONS1 — Unified registered Clash, Offense and Defense missions under one ordered Headquarters and shared permanent roster. Retained legacy profile identities and debug access. Source checked. Godot .NET gameplay validation pending.

- 2026-11-29 — TACTICAL-COMMANDS1 — Added live Blue ground selection, movement and guard orders, Flank, Pincer, Focus Target, and capped route and order feedback in short tactical campaigns and Skirmishes. Source reviewed. Godot .NET gameplay validation pending.

- 2026-11-29 — TACTICAL-COMMANDS2 — Added contextual right-click, radial hold, shared formation drag, natural group arrival, terrain bombardment, and grouped command feedback. Source checked. Godot .NET gameplay validation pending.

- 2026-11-29 — Added Ctrl-drag for evenly spaced unit rectangles in the Level Editor and battle deployment. Shared slot generation uses grid and footprint spacing. Source checked. Godot .NET validation pending.

- 2026-11-29 — Added directional Heavy projectile death splats and crumble using existing effect pools, and a stationary right-drag menu for issuing orders to the drawn formation. Source checked. Godot .NET validation pending.

- 2026-11-29 — Kept unit fracture masks during hit flashes, capped white tint at 30%, and halved opted-in ranged ground attack size pulses (+15% to +7.5%). Existing melee attack/received-hit pulses, recoil and combat unchanged; shared settings expose both visual adjustments. Source reviewed; owner visual/build checks pending.

- 2026-11-29 — Ctrl-drag battle deployment now distributes the remaining roster across the rectangle before preview and placement. Verified slot math. Godot .NET validation pending.

- 2026-11-29 — Doubled the full-strength Heavy projectile death splat length and directional fragment throw. Source checked. Godot visual validation pending.

- 2026-11-29 — Added tactical selection counts, single-unit portraits with HP and kills, and double-click selection of matching friendly units on screen. Source checked. Godot .NET validation pending.

- 2026-11-29 — Tactical selection dock now shows combined kills and per-type icon/count tiles for multiple selected units. Existing shared command lines carry a faint travelling directional chevron, with unchanged line caps and simulation. Source reviewed; owner layout/build checks pending.

- 2026-11-29 — Added colored tactical order lines, shared Shift-right-click waypoint queues (12-point cap), multi-selection strength/health/veteran totals and type filtering, and an upper-right Battlefield Events placeholder. Removed standalone Flank, retained Pincer and Shift-drag formations; documented future Missions intelligence upgrades and report ideas. Source reviewed; owner build/gameplay validation pending.

- 2026-11-29 — Battlefield events and mission results. Added a bounded promotion feed, doubled veterancy kill thresholds, and added Mission reports with battle totals and top Blue performers. Source implemented, awaiting owner validation.

- 2026-11-29 — Battlefield promotion follow-up. Limited feed entries to Blue promotions and increased veterancy kill thresholds progressively above Tier 1. Source implemented, awaiting owner validation.

- 2026-11-29 — DMG2 work in progress. Migrated primary weapon classifications and removed armour-class effectiveness, added Railgun Burning and first-pass editor and HUD labels. Generic secondary damage, burn visuals and in-game validation remain open.

- 2026-11-29 — TARGET-PRIORITY1 and REPORT-HEATMAP1. Added deployment and live ground-unit priority, bounded tier-aware local acquisition, and faction-filtered Battlefield casualty reports for Missions and optional Skirmishes. Source implemented, awaiting owner validation.

- **2026-11-29 | NIGHT1 | Source implemented.** Added shared daylight-to-night lighting controls for tactical battles and the Benchmark, authored map darkness with live editor preview, and optional ground-unit detection limits using existing spatial queries. Owner visual, gameplay and performance validation pending.

- 2026-11-29 — DMG3 foundation. Retired general Armour at runtime, added neutral-by-default typed resistance and shield-first ground damage, and consolidated legacy conditional multipliers in compiled data. Generalized weapons, modifier sources and full editor authoring remain open.

- **2026-11-29 | Compiler fixes.** Qualified the Benchmark darkness slider focus enum, updated the battle rating estimate to read the compiled conditional melee bonus, and resolved a local variable name collision in the tactical selection dock.

- 2026-11-29 — REPORT-HEATMAP1 follow-up: Enabled detailed battlefield casualty reports by default for Skirmishes, matching Missions. Existing mode-specific configuration toggle remains available. Source reviewed; owner gameplay validation pending.

- 2026-11-29 — Replaced the Tank cannon's orange box projectile with the shared faceted artillery warhead mesh at 0.50× visual scale. Existing direct flight, splash, shield weight, launch effects, glow and roof minigun unchanged. Resource-only visual change; owner validation pending.

- **2026-11-29 | NIGHT1 contrast pass.** Fixed darkness on standard slate ground and map edges, deepened night exposure and the backdrop, and lifted cool unit rims, faction accents, laser streaks, and shield edges using shared shaders and existing effect batches.

- 2026-11-29 — Compact AutoBattler deployment dock: two-row unit grid, 82×32 minimum tiles, smaller typography/padding, left-aligned inline mode/brush/density controls and responsive footer width. Reserve/Clear/Fight retain their behavior; narrow windows retain scrolling fallback. UI-only; owner validation pending.

- **2026-11-29 | NIGHT1 moonlight and Hexagon headlights.** Strengthened directional blue highlights and fake ground shadows, added a night-only batched faction-tinted Hexagon headlight, and raised projectile glow onto painted water surfaces.

- 2026-11-29 — Moved Battlefield Events from the top right to the bottom left, directly above Battle Overview; existing responsive dock sizing and event behavior retained. UI-only, source reviewed; owner visual validation pending.

- 2026-11-29 — Enabled Hexagon Siege Infantry targeting of units and structures, retaining unit preference, 12-unit structure detection range and 100% base structure damage. Resource-only change; existing cleave and stomp behavior unchanged. Source reviewed; owner gameplay validation pending.

- **2026-11-29 | ECONOMY1 — Source Implemented / Awaiting Owner Validation.** Authored Credit prices for ground units and aircraft, separated purchase eligibility, migrated Missions, Skirmish and Conquest quotes, and added Red valuation breakdowns for aircraft, reserves and defenses. Fortress Defense Carbon recipes and existing save formats stay intact.

- 2026-11-29 — Reduced Hexagon Siege Infantry size multiplier by 9% (2.0 to 1.82), including shared size-derived geometry and footprint. Other authored stats and targeting unchanged. Resource-only change; owner visual/gameplay validation pending.

- **2026-11-29 | Night glints and tactical Clash test.** Added a neutral moonlight glint to lit unit armor. Skirmish Test Clash now enters tactical deployment with the full test roster and a live DEBUG lighting panel.

- **2026-11-29 | Softer shared moonlight.** Replaced the strong unit glint and fixed-direction rim with a restrained cool tint on light-facing facets. Trees, rocks, cliffs, walls, bridges and tower armor use the same directional tint.

- 2026-11-29 — Support pass: confirmed ground reticles with animated course arrows, airstrike radius 14→21 and damage 180→450, larger detailed nose-down bomb and secondary blast visual, armored repair pod, 50% slower drones and shared faction-tinted cones on actual healing. Existing repair rate/duration and plane speed unchanged. Source review only; owner validation pending.

- 2026-11-29 — AUDIO1 source implemented. Added shared audio buses, bounded playback and voice scheduling, mission transmission triggers, narration settings and asset-free diagnostics. Godot .NET playback and HUD validation pending.

- 2026-11-29 — FIRE1 / FIRE2 source implemented. Hexagon wreck fires and Broadside impact fires share bounded flame, glow and smoke batches. Broadside fires at 0.60 shots/s and its ground impacts add cosmetic craters. Source checks passed. In-engine presentation validation pending.

- 2026-11-29 — Added a live Blue Army Cost Credits estimate to unlimited Level Editor Test Clash deployment, including painted troops, aircraft and reserves; unpriced units flagged. Cached counts and shared entity prices, no budget enforcement or combat changes. Source review only; owner validation pending.

- 2026-11-29 — DEATHFX1 / WRECK2 source implemented. Added live splat lifetime and fade controls with oldest-first recycling, and enabled bounded, pass-through wreckage on Square Infantry. In-engine visual and gameplay validation pending.

- 2026-11-29 — Enabled blocking, burning Tank wrecks using the shared wreck system. In-engine visual validation pending.

- 2026-11-29 — Added partial DMG2-FINAL groundwork for compiled optional weapon damage, typed soldier effects, and several ground delivery paths. Full receiver coverage, HUD/editor work and runtime validation remain pending.

- 2026-11-29 — Expanded DMG2-FINAL weapon payloads across ground, aerial, tower and support delivery, with shared typed timed effects, bounded living burn visuals and editor/HUD wiring. Shipped roster resources remain untouched. Build, roundtrip and SIM60 benchmark validation pending.

- 2026-11-29 — DMG4 source integration. Retired Explosive classification with legacy ID compatibility, added live incoming effectiveness toggle, and separated projectile radial delivery, visuals, and explicit contact effects. Authored migration checks passed. Godot .NET validation pending.

- 2026-11-29 — Fixed two unresolved Mathf calls in the damage-over-time scheduler using System.MathF.

- **2026-11-29 | WRECK3 | Source implemented.** Square Infantry and destroyed defenses share a charcoal finish that preserves baked armor shading and disables active trim. Hexagon/Tank wrecks and navigation are unchanged. Shader resource smoke check passed in standard Godot headless mode. .NET build and in-game day/night comparison pending.

- **2026-11-29 | Test Clash time of day | Source implemented.** Added a live DEBUG day-to-night slider with independent light strengths and ambient fill (30% day and 6% night by default). Moved the compact panel above the camera controls. In-game layout and lighting validation pending.

- 2026-11-29 — Increased Square Infantry cosmetic wreck lifetime from 30 to 90 seconds. Shared 1,024-wreck cap, oldest-first recycling, settlement, burial and sinking unchanged. Resource-only change; owner visual validation pending.

- 2026-11-29 — Added a live Smooth Motion toggle to the Test Clash DEBUG panel, reusing the existing Benchmark interpolation setting and pose-history transition. Default remains enabled; ordinary battles and SIM60 unchanged. Source reviewed; owner runtime validation pending.

- **2026-11-29 | PERF1 / PERF2 | Source implemented.** Staggered Auto Attack searches at 0.3/0.5 simulation seconds and cached blocked ground-unit obstacle sight for 0.2 seconds. Added live Benchmark controls and counters and an FPS readout to the tactical battle HUD. Build and in-game performance validation pending.

- **2026-11-29 | Cosmetic wreck shading | Source implemented.** Added sun- and moon-facing facet shading and deeper steel recesses for cosmetic unit wrecks using the shared baked material. Documented the approach in the visual authoring guide. In-game visual validation pending.

- 2026-11-29 — PROJ-SMOKE1: Extended shared grey ballistic smoke wakes for Twin Rocket, Light Artillery and Broadside, with projectile-size-dependent width and a bounded fading wake after removal; existing coloured tracers retained. Source implemented; awaiting owner visual/FPS validation.

- **2026-11-29 | Bomber target tracking | Source implemented.** Automatic bombers refresh their nearest ground target on approach and lead sampled target movement at release. Manual bomb orders retain their map point and drop pattern. Long-map playtest pending.

- 2026-11-29 — Added cursor-anchored smooth orthographic wheel zoom in the shared IsometricCamera. Preserves XZ focus height, camera pan/rotation, zoom limits, UI scroll handling and perspective free-roam behavior. Source reviewed; owner in-game validation pending.

- 2026-11-29 — Expanded shared deployment rectangle ghosts from a first-256 strip to up to 2,048 distributed slots, and added a centered live prospective unit count (approximate for sampled large rectangles). Placement rules and commit limits unchanged. Source reviewed; owner visual validation pending.

- 2026-11-29 — PROJ-SMOKE2: Replaced the projectile-attached grey ribbon with independently drifting, expanding world-space smoke billows in one capped GPU-aged batch; retained faction light trails and projectile-size scaling. Source implemented; owner visual/FPS validation pending.

- **2026-11-29 | Shared unit wreck finish | Source implemented.** Cosmetic and blocking ground-unit wrecks use the original unit armor shader and Hexagon charcoal tint, with powered surfaces disabled. Updated the visual authoring guide. In-game visual validation pending.

- 2026-11-29 — Added a subtle faction-tinted hex lattice to stationary Shield Generator domes using their existing shader and MultiMesh. Pattern fades at distant zoom; individual shells, shield mechanics and geometry unchanged. Source reviewed; owner shader/visual/FPS validation pending.

- **2026-11-29 | Tier 1 projectile deaths | Source implemented.** Standard and Heavy projectile impacts skip Tier 1 cosmetic wrecks and use existing crumble and splat effects, including for splash kills. In-game validation pending.

- **2026-11-29 | Shared tower wreck finish | Source implemented.** Destroyed defenses and Prefab Shelters use the same original armor shader and Hexagon charcoal tint as ground-unit wrecks, with their baked vertex-color masks. In-game visual validation pending.

- **2026-11-29 | FOREST1 | Source implemented.** Reused compiled dense forest rectangles for direct ranged sight, beams and projectiles while keeping existing movement tiers, melee cover and indirect flight. Runtime validation pending.
- **2026-11-29 | ARTILLERY2 | Source implemented.** Added deterministic per-shot impact dispersion for Light Artillery (0.5) and Broadside Artillery Tower (0.75). No separate Precision Artillery Tower definition found. Runtime validation pending.

- 2026-11-29 — FOREST-VIS1 — Increased regular/dense pine horizontal visual scale by 11% and baseline height by 50%, tightened height variation, added stable subtle green tints, and updated canopy fade/overhang handling and shadow scale. Paint, navigation and combat rules unchanged; source review only, owner Godot visual/FPS validation pending.

- **2026-11-29 | Compile fixes | Source implemented.** Corrected Tier 1 wreck flag forwarding, Fortress Waves sight scope and the obstacle-field constructor overload. Build validation pending.

- **2026-11-29 | Pine height tuning | Source implemented.** Shortened regular and dense pines by a stable 10–20% per tree relative to FOREST-VIS1, including their canopy placement and shadows. In-game visual validation pending.

- **2026-11-29 | Unit shader fix | Source implemented.** Replaced the early fragment return in the tower wreck branch with a mutually exclusive branch so living faction armor and tower wreck masks share a valid fragment processor. In-game visual validation pending.

- **2026-11-29 | Tactical enemy factions | Source implemented.** Added ground-unit faction painting, per-faction briefing rosters, and multi-faction deployment and battle accounting for Skirmishes and Missions. Budget estimates still use Red. Build and in-game validation pending.

- 2026-11-29 — LIGHT-TANK1: Added Tier 3.5 Light Tank at 83% standard Tank scale with distinct swept faction armor, single independently aimed recoiling cannon, smaller shell, 800 HP/135 damage/2.25 authored speed, 3600 rating and 650 Credit Skirmish offer. Existing Tank and mode-specific unlock/production rosters unchanged; source reviewed, owner Godot checks pending.

- 2026-11-29 — MINE1 — Added authored concealed faction proximity mines to Defenses, with fixed-step single-use delayed radial damage, batched dirt markers, existing impact/scorch effects, and exclusion from navigation, targeting, minimap and victory requirements. Reused existing defense caps; detector/clearance and in-battle construction deferred. Source review only; Godot build and owner gameplay/visual validation pending.

- **2026-11-29 | Briefing compile fix.** Typed the mission briefing details as a container for faction roster cards.

- **2026-11-29 | Multi-faction deployment zones | Source implemented.** Added faction-selectable zone painting and a map toggle that suspends the split and requires painted ground deployment zones. Preserved legacy map defaults. Build and in-game validation pending.

- **2026-11-29 | Deployment zones compile fix.** Store faction zones as typed Godot arrays to satisfy Variant serialization.

- **2026-11-29 | Deployment zone painter.** Moved faction, split toggle and brush controls to the bottom Setup palette. Added rectangle paint and erase using the existing preview and undo pipeline.

- 2026-11-29 — RANGE1 — Added single-selected ground-unit weapon radius fill/rim to the existing live tactical and Fortress Defense selection overlays, using current range modifiers and mounted weapon reach; no combat changes. Source review only; owner visual validation pending.

- **2026-11-29 | CAMPAIGN-MENU1 | Source implemented.** Main opens Campaign Headquarters, Conquest and Skirmishes directly. Headquarters uses the ordered mission list and a selected-mission preview with existing recruitment and availability rules. Fortress Defense retains direct secondary Main access. Build and in-game navigation validation pending.

- **2026-11-29 | CAMPAIGN-HQ1 | Source implemented.** Refined the existing Headquarters with a persistent army summary, read-only owned roster, Recruitment and disabled Research tabs, and a command briefing with authored enemy counts. Existing mission routing and progression rules are preserved. Build and visual validation pending.

- **2026-11-30 | Unit thumbnail fixes.** Restored ground meshes in briefing and selection cards, sized deployment icons explicitly, and refreshed one-shot previews when cards become visible. In-game visual validation pending.

- 2026-11-30 — LIGHT-TANK2: Converted Light Tank to a slim rotating autocannon firing compact tinted ballistic rounds at 50 damage/1s (unchanged 50 base DPS), speed 120, 1.6 splash and smaller tracer/flash/recoil/casing. Standard Tank and other projectile defaults unchanged; source reviewed, owner Godot validation pending.

- 2026-11-30 — Level Editor: Replaced the Missions picker with one ordered Campaign level list. Existing maps retain their original save destinations. Source review complete, Godot validation pending.

- 2026-11-30 — WEATHER1: Expanded tactical Test DEBUG into a scrollable panel with collapsible sections and shared fog, haze and river mist controls. Godot layout and interaction validation pending.

- 2026-11-30 — WEATHER2: Added opt-in world-space cloud shadows to Benchmark and tactical Test, with live cloud tuning and day/night attenuation. Visual and FPS validation pending.

- 2026-11-30 — Halved blocking unit wreck collision width and depth to leave more room on bridges and other chokepoints. Source reviewed. In-game validation pending.

- 2026-11-30 — Dense forest: Lowered the inclusive ground movement blocking threshold from Tier 4 to Tier 2; Tier 1 and 1.5 retain access. Ordinary forest and existing sight rules unchanged. Source reviewed; owner Godot validation pending.

- 2026-11-30 — Reduced the rendered size of blocking unit wrecks by 10%, preserving their relative burial and collision dimensions. Source review only.

- 2026-11-30 — WEATHER4: Added live rain, depth-based wet surfaces and weather presets to tactical Test and Benchmark. Weather remains temporary and visual. Source reviewed. In-game appearance and FPS validation pending.

- 2026-11-30 — LIGHT-TANK2 visual tuning: reduced Light Tank firing-induced hull pitch by 80% through its shared material; barrel recoil, terrain tilt, hit reactions and standard Tank unchanged. Source reviewed; owner visual validation pending.

- 2026-11-30 — Expanded Campaign/Skirmish results to a viewport-relative frame, added casualty metrics and a per-type ground force breakdown in the existing final scan, and enlarged the Battlefield heatmap with a legend and faction totals. No medals or battle-rule changes. Source reviewed; owner layout/runtime validation pending.

- 2026-11-30 — Armored/ranged tuning: Broadside dedicated warhead speed +25% (38 to 47.5); Light Tank fire rate +15% (1.15 shots/s, 50 damage); Twin Rocket receives two larger 35-degree raised fixed launch tubes with shared visual/launch transforms. Existing projectile arcs, other weapons, prices and Tank Destroyer/tag plans unchanged. Source reviewed; owner Godot validation pending.

- 2026-11-30 — MEDALS1: Added six universal battle-local medals, shared rules and artwork, accepted-order tracking, and results Overview slots for Campaign, Skirmishes and Test Clash. Runtime validation pending.

- 2026-11-30 — TANK-DESTROYER1: Added Tier 5 low casemate Tank Destroyer with 30° total frontal gun traverse, stopped hull alignment, dedicated direct shell, 1,450 HP/300 damage/3.6s, 7,400 rating and 1,400 Credit budget offer. Shared rendering and projectile systems; anti-tank tag bonus deferred. Source reviewed; owner Godot validation pending.

- 2026-11-30 — Unit wreck collision: Added global WreckConfig switches, defaulting movement collision off and higher-tier crushing on. Heavy wreck visuals/fire and building obstacles retained; cosmetic-only unit wreck creation/crushing no longer invalidates navigation. Source reviewed; Godot validation pending.

- 2026-11-30 — TANK-DESTROYER1 visual tuning: extended cannon muzzle from -2.8 to -3.35 and added a center-reaching recoiling tube/receiver sleeve behind the existing pivot. Preserved traverse, hull, combat stats and aligned launch origin. Source reviewed; owner visual validation pending.

- 2026-11-30 — Fixed CS0136 in FacetedSoldierMeshes by renaming the inner yaw-rotated vertex local; mesh math unchanged. Source reviewed; build not run.

- 2026-11-30 — UNIT-TAGS1. Added persistent ground and aircraft unit tags, colour-coded Entity Editor previews, and live tag preferences and exclusions for selected ground units. Seeded Light Tank only. Source implemented, awaiting owner validation.

- 2026-11-30 — Tank Destroyer deals 70% bonus weapon damage to ground units tagged Tank. Shared tagged-target modifiers apply per victim on direct and splash hits. Source implemented, awaiting owner validation.

- 2026-11-30 — Set shared cloud and fog defaults to owner screenshot values; both master effects remain disabled, river mist remains enabled, and Clear/Reset Environment restores the new tuning. Rain unchanged. Source reviewed; runtime validation pending.

- 2026-11-30 — FOREST-CRUSH1 and FOREST-CRUSH2. Added bounded forest clearing from ground movement, tree falls, and batched terrain updates. Dense crushing defaults off with a separate Tier 7 threshold and preserves Tier 2+ blocking while disabled. Source implemented, awaiting owner validation.

- 2026-11-30 — UNIT-TAGS2. Added multi-tag Prioritize and Only Target modes, a wider live selection panel with mixed tag states, and accepted-action tracking for changes. Source implemented, awaiting owner validation.

- 2026-11-30 — UNIT-TAGS-ROSTER1. Added Anti-Air as a stable utility tag, exposed it through shared Entity Editor and tactical targeting presentation, and classified all 24 stock units (Light Tank unchanged). Ground Interceptor is the initial Anti-Air specialist. Updated the unit authoring standard. Source reviewed; Godot build and gameplay validation pending.

- 2026-11-30 — Added opt-out single-selected-unit primary combat target feedback to the tactical overlay, using existing ground/structure target state and red arrow styling. No targeting or combat behavior changes. Source reviewed; owner visual validation pending.

- 2026-11-30 — CAMPAIGN-HQ2: Combined owned roster and recruitment into Army, sharing Skirmish briefing roster chips and quantity slider rows. Compact wrapping cards, live shared Credit quote and atomic batch purchase; preserved locked offers, Disruptor inventory and save format. Source reviewed; owner Godot validation pending.

- 2026-11-30 — PROJ-COLLISION1. Added configurable height-aware ground projectile sweeps with legacy sphere comparison. Source implemented, awaiting owner validation.

- 2026-11-30 — DMG-NUM1: Added bounded close-zoom projectile health damage indicators with live Benchmark/Test debug toggle, explicit direct and splash reporting, and no melee/DOT reporting. Source reviewed; Godot build and owner visual/FPS checks pending.

- 2026-11-30 — Prism Lance: reduced SizeMultiplier from 1.6 to 1.36 (15% linear reduction), scaling shared mesh and collision footprint. Tier, range, damage, rating and other authored stats unchanged. Source reviewed; owner visual/gameplay validation pending.

- 2026-11-30 — Reused the tactical selection dock for pre-battle tier and multi-tag targeting in Campaign/Skirmish/Test Clash. Kept opening orders separate; placement settings survive reposition/retry and transfer before initial acquisition without medal command credit. Source reviewed; owner Godot layout and combat validation pending.

- 2026-11-30 — DMG-NUM1 tuning: Damage numbers now require the camera's actual maximum zoom-in and zoom target, clearing on zoom-out. Source reviewed; owner visual validation pending.

- 2026-11-30 — VISUALPASS1 — Tank Destroyer only: six-finish shared armor palette with fractional UV variants, wider/flatter casemate, preserved weapon anchors and gameplay footprint; added UNIT_VISUAL.md with future visual ideas deferred. Source review only; Godot build, visual and FPS validation pending.

- 2026-11-30 — VISUALPASS1 vehicle color balance — Reassigned selected Light Tank and Tank Destroyer hull/skirt surfaces to gunmetal, retaining faction accents and existing geometry; documented metal-leaning armored vehicle art direction in unit/visual guides. Source review only; owner visual validation pending.

- 2026-11-30 — VISUALPASS1 Tank Destroyer color redistribution — Neutral metal dominates the casemate, broad deck and gun housing, with localized primary and secondary faction accents; updated armored-vehicle art guidance. No geometry or gameplay changes; source review only, owner visual validation pending.

- 2026-11-30 — Procedural rocks: Added seeded small-rock noise and gapped large-outcrop fringe controls within existing paint/navigation limits, grouped generator controls into collapsible sections, and enlarged the responsive dialog and preview. Source reviewed; Godot UI and generation validation pending.

- 2026-11-30 — WEATHER6 — Added optional world-space lightning bolts, localized additive illumination and distant flash, shared debug controls and manual strikes; no gameplay changes or dependency on other weather milestones. Source review only; Godot build/shader and owner visual/FPS validation pending.

- 2026-11-30 — SCENERY-BATCH1: Added automatic forest MultiMesh chunking, live render-only debug overrides and forest stats in performance captures. Godot visual and FPS validation pending.

- 2026-11-30 — Procedural liquids: Added independent liquid coverage, size and elongation controls on all layouts; generate separated ponds/channels before rocks and forest, respecting protected land and the shared navigation budget. Preview reports achieved coverage; existing water appearance and save format retained. Source reviewed; Godot generation/UI validation pending.

- 2026-11-30 — Procedural elevation: Split vertical relief from whole-map flatness coverage (editor default 65%), reserving seeded flat plains after mandatory flat zones and blending remaining hills into them. Added preview estimate; existing saved terrain unaffected. Source reviewed; Godot validation pending.

- 2026-11-30 — WINTER1: Added saved winter terrain styles, procedural climate and snow coverage controls, shared snow ground/crown/floor shading, winter preview palette and existing-map selection. Visual-only; source reviewed, Godot compile and owner visual checks pending.

- 2026-11-30 — Procedural dialog layout: Removed conflicting minimum heights, pinned the action footer, enabled an always-visible settings scrollbar and independently scrolling statistics, and collapsed secondary sections initially. Source reviewed; owner window/scroll validation pending.

- 2026-11-30 — Compact tactical selection dock: inline priority/mode controls, single-row tag categories, tighter buttons and portrait; shared live and deployment UI, targeting rules unchanged. Source reviewed; owner visual validation pending.

- 2026-11-30 — SCENERY-BATCH2 and SCENERY-LOD1: Added independent rock chunking and camera-scale scenery LOD, including snowy pine variants and debug comparisons. Owner visual and FPS validation pending.

- 2026-11-30 — Compact selection dock refinement: single-row portrait/name/HP/kills with thin separators, tighter text-width tag controls, smaller local panel margins and inline exclusion toggle. Shared live/deployment behavior unchanged. Source reviewed; owner visual validation pending.

- 2026-11-30 — Reduced Twin Rocket Launcher, Prism Lance and Hexagon size multipliers by 10%, and Light Tank, Tank, Tank Destroyer, Siege Ram and Light Artillery by 20%. Existing mesh, footprint, size-derived combat dimensions and wreck scaling retained; projectile radius floor and vertical tolerance unchanged. Source/config reviewed; owner visual validation pending.

- 2026-11-30 — SCENERY-LOD1: Fixed the invalid Camera3D enum reference in orthographic scenery scale calculation.

- 2026-11-30 — Applied further relative unit size reductions (seven −10%, Hexagon −3%, Dreadnaught −35%); added optional default-on Dreadnaught armored tracked fortress mesh with shared faction palette, four distinct independently aimed minigun turrets and extended deck cannon aligned to its launch origin. Existing weapons, raw stats and special hull contact retained. Source reviewed; Godot build and visual validation pending.

- 2026-11-30 — Procedural editor UI: Restyled the dialog with a local navy/cyan briefing palette, compact inline fields and readouts, two settings columns at desktop widths, scalable preview and pinned action footer. Generation logic unchanged; source reviewed, Godot visual/layout validation pending.

- 2026-11-30 — MELEE-SWIPE1 — Added per-attack randomized 35° whole-body visual yaw sweeps for enhanced Circle and Square using existing attack feedback and MultiMesh transforms; preserved arm animations and combat state. Source review only; owner visual/FPS validation pending.

- 2026-11-30 — UNIT-LOD1: Added type-wide adaptive unit mesh LOD and standard Tank reference meshes. Owner visual and FPS validation pending.

- 2026-11-30 — UNIT-LOD2: Added independent adaptive cosmetic quality and opted Standard Tank casing emission into Reduced/Minimal suppression. Owner validation pending.

- 2026-11-30 — STRATEGIC-VIEW1/2: Added reversible automatic overhead tilt and batched strategic battlefield symbols. Owner visual and performance validation pending.

- 2026-11-30 — UI-FX1: Added opt-in sci-fi frames, native button and slider styling, an Inspector config and a standalone showcase. Source reviewed; Godot .NET build and owner visual validation pending.

- 2026-11-30 — PROC-UI2: Integrated the shared UI-FX1 glowing window, panel/preview frames, button states and slider grabbers into the procedural editor. Preserved generator logic, responsive layout and static fallback. Source reviewed; Godot visual/build validation pending.

- 2026-11-30 — MELEE-SWIPE1 tuning: increased Circle/Square whole-body swipe from 35° to 45° total (±22.5°); timing, random direction, weapon animation and gameplay unchanged. Source review only.

- 2026-11-30 — Raised the Dreadnaught's authored body height 50%, rebuilt the tracked hull into three stepped armor tiers, strengthened turret housings, aligned weapon heights, and fixed deployment to use its full static five-weapon mesh. Width/length, size multiplier and raw combat stats unchanged; height collision follows the taller body. Source reviewed; Godot visual/build validation pending.

- 2026-11-30 — Fixed ground splats and crumble fragments ignoring night exposure; both now use the shared battlefield surface lighting multiplier, with the splat shader extracted to GroundSplat.gdshader. Existing fades, batches and budgets unchanged. Source reviewed; owner Godot visual validation pending.

- 2026-11-30 — Skirmish briefing UI: Opted the existing pre-deployment panels, faction rosters, purchase rows/sliders and Back/Deploy buttons into UI-FX1. Preserved faction tints, layout, budget/transfer logic and other menus' default styles. Source reviewed; Godot build/visual validation pending.

- 2026-11-30 — Campaign HQ/Army UI: Applied shared UI-FX1 frames, navigation/mission buttons, faction-blue owned roster cards and recruitment row/slider cosmetics. Preserved selection, purchases, unlocks and save behavior; source reviewed, Godot build/visual validation pending.

- 2026-11-30 — STRATEGIC-VIEW3: Added outlined, screen-space tactical icons, stable-ID artwork registration and live sizing controls for strategic view. Owner visual and performance validation pending.

- 2026-11-30 — Strategic view: Sample ground and air icon transforms at up to 20 Hz and spread overhead tilt across a wider zoom band.

- 2026-11-30 — Forest fall visuals: Added deterministic per-tree fall-direction variation of ±5 degrees, preserving fall timing, mesh alignment and crush behavior. Source reviewed; visual validation pending.

- 2026-11-30 — MISSIONS-TREE1: Added a reusable pannable hex graph, a dedicated Missions tab with intel and briefing access, and persistent victory-based prerequisite unlocks. Owner validation pending.

- 2026-11-30 — MISSIONS-TREE1 fix: Save completion in the victory result handler, where the result and report text are in scope.

- 2026-11-30 — CAMPAIGN-HQ: Replaced empty home page with shared sci-fi dashboard, profile metrics, catalog progression, decorative theatre display and honest future-system placeholders. Source implemented; awaiting owner validation.

- 2026-11-30 — UI: Opted profile selection and main menu into shared sci-fi frames, theme and native button cosmetics; existing navigation retained. Source implemented; awaiting owner validation.

- 2026-11-30 — Forest visuals: Added deterministic 0–3 degree whole-tree lean around the ground pivot, preserving collision and existing fall transforms. Awaiting owner validation.

- 2026-11-30 — FOREST: Added seeded bare/snowy tree variants, saved procedural proportions, variant-aware batching and configurable global lean. Source implemented; awaiting owner validation.

- 2026-11-30 — SCENERY-CATALOG1 through ENTITY-SCENERY1. Registered shared scenery definitions, saved forest families and autumn foliage, added batched oak geometry across LOD tiers, integrated climate-driven generation and species painting, and added Entity Editor scenery inspection. Godot .NET build and focused headless checks passed.

- 2026-11-30 — BUILDING-MODULAR1 first migration: Twin Minigun now uses a definition-owned visual provider, compiled direct-fire attachments, automatic Fortress construction registration and a shared Entity Editor preview. Pending owner Godot validation.

- 2026-11-30 — BUILDING-MODULAR1: migrated Prefab Shelter, Broadside Artillery, Railgun, Shield Generator and both AA towers to definition-owned visual providers and the shared batched renderer. Fortress Defense tower purchases now read catalog order and prices. Godot gameplay and visual validation pending.
- 2026-11-30 — WALL-VIS1: Refined painted faction defense wall armor with tower gunmetal, recessed panel bevels, localized faction paint and shared satin lighting; existing wall geometry, lamps, batching and gameplay unchanged. Source reviewed; Godot visual validation pending.

- 2026-11-30 — VFX-MODULAR1. Added compiled cosmetic shockwave styles, migrated Broadside projectile impacts to the shared ring configuration, and added isolated Entity Editor previews and authoring guidance.

- 2026-11-30 — STRUCTURE-LOD1: added shared projected structure quality, wall and strategic rendering tiers, cosmetic pose sampling, debug controls and Entity Editor inspection. Twin Minigun supplies the reference geometry tiers. Godot .NET gameplay and visual acceptance pending.

- 2026-11-30 — Migrated projectile muzzle flashes, directional tower flashes and projectile explosion bursts to optional compiled styles. Added production projectile flash and burst previews to the Entity Editor.
- 2026-11-30 — AA-LOD1: Added Reduced and Minimal geometry for Missile Barrage and Long-Range AA through their existing shared visual provider. Canonical launch positions and gameplay unchanged; Godot build/visual checks pending.

- 2026-11-30 — Migrated projectile, aircraft and interceptor trails plus projectile, aircraft, weapon and damage smoke to reusable compiled visual styles. Added Broadside and damaged-building previews.
- 2026-11-30 — ARTILLERY-LOD1: Authored Reduced and Minimal meshes for Broadside and Railgun using shared building LOD providers; retained independent recoil, pitching cradle and muzzle endpoints. Godot validation pending.
- 2026-11-30 — SUPPORT-LOD1: Added Reduced and Minimal meshes for Shield Generator and all three Prefab Shelter variants. Full meshes, shield simulation and placement variants unchanged. Godot validation pending.
- 2026-11-30 — STRUCTURE-LOD-REFINE1: refined distant tower and shelter geometry, faction accents, static shield reactor and shared Reduced rail charge/barrage ammo shading; established indexed Building Creation Standard. Canonical meshes, weapon attachment points and gameplay unchanged. Godot build/visual acceptance pending.
- 2026-11-30 — STRUCTURE-LOD-REFINE1 follow-up: removed a coplanar distant minigun muzzle face and tied its endpoint to the canonical barrel length. Visual validation pending.

- 2026-11-30 — Added reusable projectile contact styles for impact sparks and shield ricochets. Styles compile into the existing bounded renderers and retain legacy defaults.

- 2026-11-30 — SCENERY-TREES2. Refined full-detail oak crowns with irregular flat-shaded foliage hulls and baked tonal variation, and added a subtle seeded brightness shift for ordinary pines. Existing lower oak LODs, seasonal palette, batching and forest gameplay retained; awaiting owner visual validation.
- 2026-11-30 — UNIT-PALETTE1: Shifted Twin Rocket Launcher and Prism Lance upper hulls and selected weapon armor to existing gunmetal masks while retaining faction accents, geometry and animation tags. Source reviewed; owner visual validation pending.
- 2026-11-30 — Fixed the shared unit Battle Rating recommendation row: non-wrapping caption, compact multiplier and full-width estimate in both entity authoring interfaces. Visual validation pending.
- 2026-11-30 — Fixed runtime Entity Editor unit field sizing, damage resistance icon/label rows, and vector controls; applied shared sci-fi theme, inspector frames, section headers and action/selection buttons. Preserved existing draft bindings and native controls; owner visual validation pending.

- 2026-11-30 — SCENERY-STANDARD1: Registered shared tree proportions, trunk and crown providers, seasonal palettes, climate tags and canonical editor previews. Source implemented pending owner visual validation.

- 2026-11-30 — CLIMATE1: Centralized procedural climate and terrain presets, added eligible living tree selection, and shared resolved appearance settings between preview and generation. Source implemented pending owner visual validation.

- 2026-11-30 — BIRCH1. Authored silver birch with four crown tiers, tiered white-bark trunk meshes, seeded proportions and a green-to-gold seasonal palette; registered Temperate/Boreal eligibility through the shared scenery catalog. No shared renderer or editor changes; awaiting owner Godot validation.
- 2026-11-30 — ENTITY-UI2: halved shared menu typography defaults (22→11, 34→17); reorganized runtime unit inspector into General, Combat, Visuals and Advanced tabs, consolidated pickers, compacted rating controls, added draft-stat summary and supported faction/mesh LOD previews. Owner build and visual validation pending.

- 2026-11-30 — SCENERY-PREVIEW: Explicitly initialize Entity Editor scenery instance tint to opaque white and sway data to zero, matching battlefield batches and preventing uninitialized trunk opacity. Source implemented; awaiting owner preview validation.

- 2026-11-30 — Level Editor: Moved scenery tools into the Scenery tab and added mesh thumbnails using the shared placement cards.

- 2026-11-30 — SCENERY-REGIONS1: Added deterministic regional woodland composition with climate-filtered species, boundary blending, preview counts and saved assignments that preserve dead-tree variation and manual brush history.
- 2026-11-30 — Increased shared UI text/heading defaults to 12/18 px and added a toggleable fixed-size production pine reference to unit previews, including paired camera framing and isolated lighting. Editor-only; owner visual validation pending.

- 2026-11-30 — SCENERY-LAYERS1A: Added individual Grass Tuft and Woodland Fern props, climate-filtered procedural scatter, and shared chunked rendering with vegetation limits and distant hiding.

- 2026-11-30 — SCENERY-LAYERS1B: Added individual Low Scrub Bush and Small Stone Cluster props, independently saved and generated decorative layers, and shared chunked rendering with simplified shrub meshes.

- 2026-11-30 — SCENERY-HABITAT1A: Added generation-only overlapping habitat analysis, catalogue preference metadata and diagnostic habitat/slope/elevation previews. Normal generation and decorative placement remain unchanged; owner build and preview validation pending.

- 2026-11-30 — SCENERY-VISUALS1. Added a shared opaque lit decorative surface with tree-style directional/ambient/moonlight response, flat face normals, folded grass and fern geometry, and irregular shrub/stone hulls. Existing batching, LOD, habitat and saved placements retained; no snow variants. Source reviewed; awaiting owner visual and performance validation.

- 2026-11-30 — SCENERY-HABITAT1B: Added opt-in habitat-weighted decorative asset selection and placement priority, hard tag constraints and influence control. Legacy scatter path, saved stamps, clearance and caps preserved; owner build and visual validation pending.

- 2026-11-30 — UNIT-LOD-INFANTRY1: Registered reduced and minimal enhanced Circle, Square and Triangle Archer meshes with recognizable round/square/triangular bodies, shared faction masks and walking/weapon tags. Canonical geometry, gameplay, strategic symbols and legacy primitive visuals unchanged. Source review only; owner visual/FPS validation pending.

- 2026-12-01 — UNIT-LOD-INFANTRY2: Added Pentagon Elite and Hexagon Siege enhanced mesh LOD1/2; shared unit wreck batches now swap registered geometry with canonical burnt materials and crumble batches use 8/6/4-triangle variants under the same camera policy. Gameplay, lifetimes and collision unchanged; source review only, owner validation pending.

- 2026-12-01 — SCENERY-HABITAT1C: Added adjustable/resettable habitat distances, individual habitat diagnostic previews and read-only suitability/constraint details in Entity Editor. Existing defaults and disabled placement preserved; owner build and visual validation pending.

- 2026-12-01 — Added reusable style controls for travelling projectile ground glows and tower launch halos, preserving legacy defaults.

- 2026-12-01 — SCENERY-LAYERS1C: Added batched fallen logs with full-footprint clearance, stable saved placement, mid-distance meshes and optional habitat-aware scatter.

- 2026-12-01 — UNIT-LOD-INFANTRY3: Registered reduced/minimal Marksman, Pikeman and H Breacher meshes, preserving rifle recoil, pike thrust, open H chassis, twin ram motion and tagged feet. Existing adaptive retained wrecks inherit compatible geometry; no gameplay or preview changes. Source review only; owner visual and FPS validation pending.
- 2026-12-01 — LIGHTING-CORE1: Extracted the existing unit satin and scenery diffuse/ambient shader math into shared helpers. Shader resources loaded in a headless import check. Forward+ compilation and visual parity await owner validation.
- 2026-12-01 — LIGHTING-MATERIALS1: Named the compatible satin response and added opt-in foliage, bark and stone finishes. Existing scenery retains Legacy. Six shader resources loaded headlessly. Forward+ and the owner baseline comparison remain pending.

- 2026-12-01 — UNIT-LOD-INFANTRY4: Registered reduced/minimal Diamond Cavalry, Rally Commander and Interceptor meshes, preserving the +X lance and four galloping feet, tall pennant, and elevated AA launcher pose/mouth. Shared adaptive wrecks inherit compatible geometry; canonical visuals and gameplay unchanged. Source review only; owner visual/FPS validation pending.

- 2026-12-01 — UNIT-LOD-VEHICLES1: Registered Light Tank, Tank Destroyer and Light Artillery reduced/minimal meshes with definition-aware mount alignment in live, editor-preview and wreck batches. Canonical visuals, lighting, combat and effects unchanged; unsupported custom mounts retain full detail. Source review only; owner validation pending.
- 2026-12-01 — Removed five higher-numbered Campaign Clash maps and four higher-numbered Clash skirmishes. Kept Level001 and its existing identity in each populated catalog.

- 2026-12-01 — UNIT-LOD-VEHICLES2: Registered reduced/minimal Dreadnaught, Siege Ram and Twin Rocket Launcher meshes, including cached separate Dreadnaught weapon tiers and complete static preview/wreck geometry. Preserved piston tags, open fork, mount poses, gameplay and canonical models. Source review only; owner visual/build/FPS checks pending.
- 2026-12-01 — Added a roamable procedural map review with Back to the existing generator settings and Finalize to enter normal editing.

- 2026-12-01 — UNIT-LOD-SPECIALISTS1: Registered Prism Lance, Obliterator and Mobile Generator reduced/minimal meshes; retained rail/dagger and walking tags, fixed beam muzzle and animated reactor UVs with fewer radial facets. Worker intentionally unchanged pending redesign. Existing gameplay, shaders, canonical meshes and stationary reactor defaults unchanged. Source review only; owner build/visual/FPS checks pending.

- 2026-12-01 — HUD triangle counter: Added the viewport visible-pass primitive count beneath FPS in the tactical battle HUD, using the existing refresh cycle. Source reviewed; Godot owner validation pending.

- 2026-12-01 — Compact Test Clash deployment: moved aircraft paint buttons into the two-row unit roster with shared selection styling and width calculations; retained aircraft painting and bombing behavior. Source reviewed; Godot visual validation pending.
- 2026-12-01 — LIGHTING-SCENERY1: Bound broadleaf and decorative scenery to shared natural finishes. Preserved pine and snow compatibility, palettes and instance packing.
- 2026-12-01 — LIGHTING-STRUCTURES1: Reused shared diffuse, ambient and satin calculations for tower and wall armor, preserving the existing coefficients, emission and LOD paths.
- 2026-12-01 — LIGHTING-TERRAIN1: Slate follows the existing world-space light direction. Water and slate share the highlight lobe while preserving their finishes. Kept baked overlays and hybrid cliff compatibility.
- 2026-12-01 — Fixed the rock material compile error by keeping its ShaderMaterial type at the Natural Stone finish binding.
- 2026-12-01 — EDITOR-VISUAL-PARITY1: Shared Test Clash lighting defaults with the Level Editor and procedural review, added review-only camera and environment controls, and reused FPS and viewport triangle telemetry. Awaiting owner validation in Godot.

- 2026-12-01 — MAPGEN-UI2: Reorganized procedural setup into Terrain, Liquids, Forests, Rocks, Scenery and Habitat tabs, retaining existing controls, preview and review settings. No generation changes; source reviewed, owner Godot layout validation pending.
- 2026-12-01 — Sorted forest floor, marsh and road overlays before tactical weather so mist and rain can composite over them.

- 2026-12-01 — FOREST-CORE1: Added shape-following dense woodland cores, seeded boundary irregularity and largest/proportional/every-woodland allocation in the Forests tab. Legacy compact mode and obstacle budget retained; source reviewed, Godot validation pending.
- 2026-12-01 — SCENERY-SPACING1: Added persisted species-aware tree placement for new procedural woods, enabled oak spacing, and made forest cells authoritative through clearing and rendering. Awaiting owner validation in Godot.
- 2026-12-01 — Removed procedural Flat ends and associated elevation, forest, rock, liquid, decorative scenery and cliff deployment-band exclusions. Preserved flatness coverage, fortress/river protections and map bounds; source reviewed, Godot validation pending.
- 2026-12-01 — MAPGEN-UI3: Added persistent master seed/map size and True Random across procedural tabs, viewport-sized setup, larger clipped preview with wheel zoom, drag pan, Fit and adaptive intelligence panel. Source reviewed; Godot UI validation pending.

- 2026-12-01 — WATER-SHORE1: Added saved industrial/natural sandy bank choice, width and blending controls, shared terrain-following sand surface and natural shallow-water tint. Existing water masks, bridges and legacy appearance retained. Source reviewed; Godot build/shader/visual validation pending.
- 2026-12-01 — DEPLOY-FACING1: Shared Blue tactical deployment preview and starting simulation facing towards the opposing half of the deployment line, with centre fallback for freeform zones. Preserved authored enemy headings, opening orders and benchmark defaults; source reviewed, Godot validation pending.

- 2026-12-01 — RIVER-SHAPE1 / LAKE-SHAPE1: Added seeded river frequency, width and independent bank variation with adaptive budgeted profiles, plus irregular and branched extra lake outlines. Preserved legacy zero controls, paint limits, actual river landing flattening and both bank styles; source reviewed, Godot validation pending.

- 2026-12-01 — NAV-TERRAIN1A: Separated legacy paint, exact rectangle and route budget ownership, added runtime blocker provenance and Shift+F4 diagnostics, and reserved a default-off bounded navigation setting. Source implemented, awaiting owner validation.

- 2026-12-01 — UNIT-CATALOG1: unified deployable definitions with explicit movement domains, legacy split-catalogue normalization and domain-filtered readers. Existing ground indices and mode eligibility are preserved.

- 2026-12-01 — UNIT-CATALOG2: added shared runtime metadata and per-type aircraft stats while preserving ground and aircraft state arrays, tag indices and projectile registration order. C# build passed.

- 2026-12-01 — NAV-TERRAIN1B: Enabled opt-in bounded shared graphs with exact bridge and corridor checks, sliced refinement, retry handling and navigation diagnostics. Source implemented, awaiting owner validation.


- 2026-12-01 — UNIT-CATALOG3: routed placement and thumbnails through shared unit identity, migrated roster lookups and retained existing deployment eligibility and saved placement formats. C# build passed.

- 2026-12-01 — BATTLE-LOAD0: Shared modal Fight loading overlay, real unit/target/legacy graph counts, frame-driven startup and cleanup; bounded routing remains lazy. Source reviewed, Godot build/visual validation pending. Expensive individual preparation operations still synchronous.

- 2026-12-01 — AIR-LOD1: Integrated aircraft type batches and explicit Entity Editor previews with shared unit mesh LOD policy, asset fallback/cache, strategic restoration and existing diagnostics. No aircraft lower meshes authored yet (AIR-LOD2); flight, effects and ground providers unchanged. Source review only; owner build/runtime validation pending.

- 2026-12-01 — NAV-TERRAIN1C: Added configurable exact rock/water authoring capacity, finer procedural banks, actionable validation, and automatic bounded routing for expanded saved maps. Source implemented, awaiting owner validation.

- 2026-12-01 — TERRAIN-CATALOG1: Centralized five existing terrain identities, descriptions, climate compatibility, future layer slots and material binding; shared editor selectors retain legacy enum/save values and existing appearance. Source reviewed; Godot build/visual validation pending. No blending or new terrain assets.

- 2026-12-01 — TERRAIN-LAYERS1: Added compatible natural pigment profiles, two optional organic terrain layers with coverage/size/blending/opacity/opacity variation, deterministic shared mask, generator preview and persisted composition. No added geometry or simulation work; source reviewed, Godot build/shader/visual validation pending.

- 2026-12-01 — AIR-LOD2: Registered enhanced V-wing and Heavy Bomber reduced/minimal geometry using original airframe builder and shared cached bounds/triangle validation. Preserved canonical geometry, flight, wingtip/engine anchors and support actors; Entity Editor shares live aircraft material. Source review only; owner build/visual/FPS checks pending.

- 2026-12-01 — TERRAIN-SURFACE1: Disabled inherited mottled soil/fine grain/gravel noise by default across the shared natural ground material, retaining organic composition masks, winter coverage, slope shading and an authoring-only legacy detail opt-in. Source reviewed; owner shader/visual validation pending.

- 2026-12-01 — TERRAIN-SURFACE2: Added low-contrast, fine-scale grass pigment grain to the three grass profiles, blending its strength through existing composition masks. Legacy mottling remains disabled; reuses one existing mipmapped texture sample. Source reviewed; shader/visual validation pending.
- 2026-12-01 — TERRAIN-SLOPE1A.1: Added dormant finalized heightfield slope-angle and per-triangle mask analysis, split terrain roadmap into independent passes, and enabled bounded navigation in the shared default resource at owner request. No slope movement changes; source review only, awaiting owner validation.

- 2026-12-01 — FOREST-FLOOR1: Added boundary-only organic rounding and feathering to batched forest floors using preclassified side/diagonal masks and existing shader noise. Interior cells, road/marsh visuals and forest gameplay unchanged; crushing refreshes diagonal-neighbor chunks. Source reviewed; Godot shader/visual validation pending.
- 2026-12-01 — TERRAIN-SLOPE1A.2: Added procedural Natural cliffs toggle and 15–75° maximum slope slider, True Random angle integration and final-height candidate slope analysis; no preview colors, blockers or save changes. Source review only; awaiting owner validation.

- 2026-12-01 — AIRFRAME-VISUALS1 / AIR-LOD2B: Refreshed V-wing and Heavy Bomber armor using the existing six-channel Tank Destroyer palette; authored aggressively simplified lower tiers with a 50% maximum per successive tier and canonical bounds validation. Preserved original full geometry, anchors, effects and gameplay. Source review only; owner runtime checks pending.

- 2026-12-01 — SCATTERED-TREES1: Added optional seeded woodland-fringe tree stamps, capped and saved separately from forest coverage; reuse tree batches/LOD and heavy-unit fall queue without forest floors or gameplay penalties. Source reviewed; Godot compile/visual validation pending.

- 2026-12-01 — FOREST-PRESETS1: Added Mixed Woodland, Twin Woodlands, Forest Belt and Peripheral Woodland to procedural forest patterns, with seeded warped shape ranking and unchanged coverage/eligibility/downstream forest systems. Legacy patterns preserved; source reviewed, Godot validation pending.

- 2026-12-01 — ROCK-PRESETS1 / ROCK-SHAPES1: Added five connected pocket distributions, bounded size/separation/ridge/irregularity controls, sparse 0–5% isolated obstacles and distance-tapered detached fringe from actual rock edges. Preserved exact terrain budgets and legacy direct settings; source reviewed, Godot validation pending.

- 2026-12-01 — WOODLAND-CLEARINGS1: Added optional connected woodland interior clearings, frequency/size/irregularity controls, minimum 150-cell eligibility, two-cell collar and remaining-component connectivity checks; carve before dense/species/scatter, report preview counts. Source reviewed; Godot validation pending.

- 2026-12-01 — TERRAIN-SLOPE1A.3: Added the proposed traversability preview, native steep cell counts and clipped horizontal area diagnostics. Source implemented, awaiting owner validation.

- 2026-12-01 — TERRAIN-SLOPE1B.1: Added dormant exact slope occupancy compilation, authored overrides, independent safety limits and overflow diagnostics. Source implemented, awaiting owner validation.
- 2026-12-01 — TERRAIN-CATALOG2A: Registered marsh, road, forest floor and water with typed functional metadata and shared discovery while retaining base selectors and saved paint. Source reviewed; owner validation pending.
- 2026-12-01 — TERRAIN-CATALOG2B: Bound marsh and road to independent typed appearance and mechanics profiles, preserving their material setup, movement rules, marsh height sampling and road map overrides. Source reviewed; owner validation pending.

- 2026-12-01 — MARSH-VISUAL1: Dedicated marsh material with stationary irregular puddles, damp soil/moss, subtle shared-light wet glints and organic boundaries; preserved paint, mechanics, mesh budget and weather order. Source reviewed; shader import/owner visual validation pending.

- 2026-12-01 — TERRAIN-SLOPE1B.2: Revised the roadmap to make climb limits unit-owned and wired dormant shared slope profiles into movement and bounded navigation. Source implemented, awaiting owner validation and C activation.
- 2026-12-01 — LIQUID-BASIN1A: Added backward-compatible opt-in natural lake settings and documented deterministic body derivation and legacy fallback. Source implemented; owner validation pending.
- 2026-12-01 — LIQUID-BASIN1B: Compiled opt-in natural lake beds and level water meshes from existing paint, with legacy fallback and Water tool controls. Source implemented; owner validation pending.

- 2026-12-01 — TERRAIN-SLOPE1C: Persisted map opt-in, added unit slope previews and shared terrain-revision placement checks. Global movement remains default-off pending owner validation.

- 2026-12-01 — UNIT-PALETTE1: Added shared presentation-only category filtering to Level Editor, Benchmark placement and deployment/Test Clash HUD; reuses existing cards, thumbnails, selection dispatch and mode restrictions. Existing brush and reserve controls unchanged; aircraft use the shared compact thumbnail tile when eligible. Source review only; owner build/UI and placement acceptance pending.

- 2026-12-01 — Uphill movement: Scaled speed loss by travel angle with caps from 20% for Tier 1 to 50% for Tier 4 and above. Existing downhill bonus retained.

- 2026-12-01 — TERRAIN-RUGGED1: Added seeded ruggedness control and True Random support, with original height output at zero and existing terrain protections. Source implemented, awaiting owner validation.

- 2026-12-01 — UNIT-PALETTE1 compile fixes: Initialize deployment roster list/grid before capturing the layout callback, preserving filter strip order; qualify Control.SizeFlags in Level Editor. Source review only; owner build pending.

- 2026-12-01 — TERRAIN-SLOPE2A: Added shared Natural Earth gravel and exposed-rock slope blending with independent visual settings and existing snow and battlefield exposure. Source implemented, awaiting owner visual validation.

- 2026-12-01 — Procedural elevation: Added Gentle rolling and elevated shelves with legacy defaults, and kept generated review open with an actionable error if Finalize fails. Source implemented, awaiting owner validation.

- 2026-12-02 — Level Editor startup: Deferred mode-dependent palette filtering and page selection until a map assigns its editor mode, fixing existing level open and procedural Finalize initialization. Source reviewed; editor validation pending.

- 2026-12-02 — Procedural elevation: Added opt-in World-scale terrain using a fixed 1024-unit reference for hill widths while retaining local layout and flatness rules. Source reviewed, awaiting editor validation.

- 2026-12-02 — Scenery budgets: Exposed larger evaluation limits for forest cells, scattered trees and four decorative layers. Preserved current defaults, kept dense obstacle limits independent and added the effective forest coverage readout.
- 2026-12-02 — Narrowed the sandy band in recessed lake mode and rejected candidate basins that would leave broad dry lobes or disconnected pools inside the painted footprint. Source reviewed; Godot validation pending.

- 2026-12-02 — Navigation diagnostics: Added a selected-unit readout for target, order, actual displacement, and the router decision, with a Shift+F5 toggle. Source reviewed; in-game validation pending.

- 2026-12-02 — Dense forest generation: Stabilized core growth across slider values and stopped at a verified prefix when the existing obstacle budget is exhausted. Source reviewed; editor validation pending.

- 2026-12-02 — Unit slope limits: Authored owner-approved maximum natural slope angles for all 22 ground units using six shared profiles (25°, 30°, 35°, 40°, 45°, 50°); aircraft, existing uphill speed penalties and the global default-off activation gate remain unchanged. Resource diff checked; owner gameplay and navigation performance validation pending.

- **2026-12-02 | Procedural scenery density | Source implemented.** Tuned density and clustering by decorative layer and relabeled the Scenery sliders as Amount. Targets scale with eligible area and leave more room for sparse placements. Owner visual validation pending.

- 2026-12-02 — BROADLEAF-PALETTE1: Muted and darkened oak and birch green/autumn canopy palettes and reduced their maximum seeded brightness factors. Pine, bark, shared lighting and gameplay unchanged; source reviewed, owner visual validation pending.

- **2026-12-02 | Unit terrain lean | Source implemented.** Ground vehicles follow slopes up to 35 degrees visually, larger infantry use a gentler lean, and tier 1 stays upright. Reuses the existing gradient sample and skips hull tilt in strategic view. Owner visual validation pending.

- **2026-12-02 | Dense forest compile fix | Source implemented.** Imported LINQ for the two ordered dense-core candidate selections. Placement behavior is preserved.

- 2026-12-02 — BROADLEAF-PALETTE2: Darkened oak and birch crown base materials and softened birch silver bark/branches, preserving seasonal palettes, pine, shared lighting and gameplay. Source reviewed; owner visual validation pending.
- 2026-12-02 — Made recessed lake colour respond to sampled bed depth and exposed basin fallback in the Water tool. Source reviewed; owner visual validation pending.

- 2026-12-02 — NAV-RESPONSIVENESS1A: Added selected-unit route age and stage diagnostics and queue, graph, refinement and refresh telemetry to debug captures. Owner river-battle baseline pending.

- 2026-12-02 — NAV-RESPONSIVENESS1B: Split bounded route graph and refinement scheduling under one admission cap and shared update allowance. Added a shared comparison toggle. River-battle and performance validation pending.

- 2026-12-02 — BROADLEAF-PALETTE3: Restored original oak/birch seasonal RGB pigments while retaining darker neutral crown materials, reduced brightness caps and softened birch bark. Pine and lighting unchanged; owner visual review pending.

- 2026-12-02 — NAV-RESPONSIVENESS1 follow-up: Restore the original route scheduler default after a reported river-battle regression. Independent scheduling remains available for comparison.

- 2026-12-02 — Raised the natural slope occupancy limit from 512 to 1,024 exact rectangles per profile after a 256×256 generated map exceeded it. The shared rectangle cap and route graph budgets still apply.

- 2026-12-02 — NAV-RESPONSIVENESS1D: Added bounded same-type reuse of solved route suffixes and expiry of unused movement route requests. Existing scheduler and target/order behavior remain the default. River and hillside acceptance pending.

- 2026-12-02 — Added sampled red blocked-cell shading for a single selected ground unit in Test Clash, controlled by the same debug switch as the route box.

- 2026-12-02 — Only Target filters now return to default targeting when the last eligible enemy is gone. Shared living tag counts preserve multi-tag and exclusion rules without scanning armies.

- 2026-12-02 — Reduced navigation steering work by reusing exact route-end checks, using already computed sector keys and avoiding debug strings on unobserved cache hits. FPS impact awaits a user-side comparison.

- 2026-12-02 — NAV-ENGAGEMENT1A/1B: Added structured steering outcomes and opt-in engagement traces. Ranged standoff points now have an opt-in weapon check separate from movement clearance and use existing point routing. Source implemented, awaiting owner gameplay validation.

- 2026-12-02 — BROADLEAF-PALETTE4: Deepened six oak and six birch foliage pigments; retained neutral crowns, bark, brightness ranges, sampling and all other systems. Source implemented; owner visual acceptance pending.

- 2026-12-02 — NAV-ENGAGEMENT1B.1: Added opt-in budgeted engagement decisions and firing-position reuse across tactical, guard and Fortress movement. Corrected Fortress CommandMovement diagnostics constructor wiring. Awaiting owner validation.

- 2026-12-02 — NAV-ENGAGEMENT1B.2: Added opt-in clear-shot holds, exact sight reuse and flat-arc planning shortcuts. Extended the engagement capture with terrain checks and fast-path hits. Awaiting owner validation.

- 2026-12-02 — Added compact procedural elevation input and live per-value descriptions for 0–24; generation, preview invalidation and randomization remain unchanged. Source reviewed; owner UI validation pending.

- 2026-12-02 — TERRAIN-BUDGET-SCALING1: Scaled the shared rock/water paint capacity by map area up to 131,072 cells, including validation and natural lake basin handling; preview reports combined usage. Density controls and exact rectangle limits unchanged. Awaiting owner validation.

- 2026-12-02 — NAV-ENGAGEMENT1B.3/1B.4: Preserved ranged standoff on rejected proposals, typed endpoint and route outcomes, and gated speculative planning behind shared admissions and independent prediction switches. Awaiting owner gameplay and performance validation.

- 2026-12-02 — Fixed engagement build errors in the tactical toggle delegate and Fortress wave approach variable. Verified Fortress goal calls supply both arguments.

- 2026-12-02 — NAV-ENGAGEMENT1B.5 / PERF-CAPTURE1: Decoupled planning cadence from army capacity, bounded predictive work, added Legacy and Optimized 2 Hz debug presets and added Shift+F6 tactical interval capture. Awaiting owner gameplay and performance validation.

- 2026-12-02 — Fixed the engagement debug menu definite-assignment error by creating the frequency picker before registering callbacks.

- 2026-12-02 — NAV-ENGAGEMENT1C: Added opt-in incremental firing-position alternatives on existing engagement budgets and point routing, with retained intentions and capture diagnostics. Awaiting owner gameplay and performance validation.

- 2026-12-02 — GEOTHERMAL2A: Replaced the fixed square vent with cached asymmetric natural-stone formations and terrain-sampled mineral staining; radius scales rock, plume and editor picking, with shared scenery LOD and unchanged launch mechanics. Source implemented; owner visual/build validation pending.

- 2026-12-02 — NAV-ENGAGEMENT1D: Added opt-in partial progress from failed firing-position refinement with bounded predecessor reconstruction, separate route semantics and capture diagnostics. Awaiting owner validation.

- 2026-12-02 — SLOPE-DEFAULT: New blank levels opt into existing unit-specific natural slope restrictions by default; existing saved map settings and procedural generator choices remain unchanged. Updated authoring documentation; owner runtime validation pending.
- 2026-12-02 — GEOTHERMAL2B: Upward turbulent dry steam/dust jet with shader-only grit, strength/radius scaling, scenery LOD, shared ring-only eruption cue and selected-vent preview. Hazard gameplay unchanged; source implemented, owner visual/build validation pending.
- 2026-12-02 — PERF-CAPTURE2: Extended Shift+F6 with existing benchmark profilers, reset-safe interval aggregation, live router and obstacle refresh timings, and sampled engine statistics. Awaiting owner runtime validation.

- 2026-12-02 — NAV-PERF-REFINEMENT1A: Added recording-only refinement attribution and bounded exact-repeat observations without changing search or cache behavior. Awaiting owner captures.

- 2026-12-02 — NAV-PERF-REFINEMENT1B: Added opt-in exact node clearance reuse within a single refinement and actual hit/evaluation counters. Awaiting owner A/B.

- 2026-12-02 — NAV-PERF-REFINEMENT1B default: Enabled exact node clearance reuse in DefaultSimulationSettings.tres at owner request. Baseline toggle retained; owner A/B pending.

- 2026-12-02 · MOVEMENT-LAB1A — Added the standalone SIM60 Movement Lab and an editor launch/return path that retains the live map and undo history. Source implemented, awaiting owner gameplay and performance validation.

- 2026-12-02 · MOVEMENT-LAB1B — Extracted the 1A pursuit baseline into selectable batch movement and added a preferred-range strategy with a firing hold. Source implemented, awaiting owner gameplay and performance validation.

- 2026-12-02 · MOVEMENT-LAB1C — Added the optional weighted overlap solver, a dense mixed preset and Shift+F6 clipboard captures for lab comparisons. Source implemented, awaiting owner validation.

- 2026-12-02 · MOVEMENT-LAB-REFINEMENT1 — Added lab-only batch algorithm contracts, configurable scenarios and terrain legality, diagnostics and fixed-tick A/B runs. Source implemented, awaiting owner build and performance validation.

- 2026-12-03 · LAB-SEP-A — Added lab-only contiguous physical separation, preserved the targeting index and aligned capture timing scopes. Source and stencil checks passed. Godot .NET runtime comparison pending.

- 2026-12-03 — SCENERY-FIELDS1A: Added catalogue profiles, independent saved cells, bounded deterministic patch generation and shared plant-chunk rendering with field-specific budgets. Source implemented, awaiting Godot validation with the first field asset.

- 2026-12-03 · LAB-BENCHMARK-DEFAULTS — Start the Movement Lab with the owner's repeatable Dense melee configuration, including combat and the selected targeting, engagement and movement algorithms. Separation remains Off by default; source reviewed, editor validation pending.

- 2026-12-03 — **SCENERY-FIELDS1B:** Registered decorative Wildflower Bed with cached two/three-stem cluster meshes, eight muted variants, full/simplified tiers, shared MatteFoliage and Entity Editor inspection. No generator or gameplay integration; owner visual acceptance pending.
- 2026-12-03 — Moved the Geothermal Vent card from Terrain to Scenery in the Level Editor, reusing its cached formation mesh for the thumbnail. Existing tool, legacy Fortress picker, save and hazard behavior and deferred palette initialization unchanged. Source reviewed; editor acceptance pending.

- 2026-12-03 · Scenery preview — Deferred the field variant signal hookup until the geometry refresh controls are initialized, resolving the definite-assignment errors.

- 2026-12-03 · Scenery fields — Qualified the ruin type in procedural placement so ruin cells remain excluded and the generator resolves the nested enum.

- 2026-12-03 — **SCENERY-FIELDS1C:** Wired registered scenery fields into seeded procedural generation, climate-aware amount/size controls, preview and Map Intelligence, and an independent reversible Level Editor square stamp brush. Existing save data, shared batching and non-blocking behavior retained; runtime acceptance pending.

- 2026-12-03 · LAB-SEP-B — Added isolated swept directional occupancy, movement reservations, weighted contact relief and optional shared overlap diagnostics. Recorded the owner’s SEP-A benchmark; matched SEP-B Godot runs remain pending.

- 2026-12-03 · LAB-SEP-C — Added isolated snapshot-based soft repulsion, independent tuning, lightweight contact relief and crowd-stall capture metrics. Recorded the owner’s SEP-B dense-melee rejection; matched Godot comparisons remain pending.

- 2026-12-03 — **SCENERY-FIELDS1C.1:** Moved/wrapped wildflower controls, added shared edge irregularity and optional organic connected terrain-clipped patches, tuned fewer larger fields and 10–12-flower cached clusters. Navigation/gameplay and lighting unchanged; owner validation pending.

- 2026-12-03 · LAB-SEP-D — Added staggered relative-motion avoidance with unchanged SEP-A physical correction, independent settings and capture metrics. Recorded the owner’s SEP-B and SEP-C dense-melee findings. Matched Godot runtime comparisons remain pending.

- 2026-12-03 — LAB-SEP-A.1. Made Original the Movement Lab default, added selectable uniform/mixed cached collision mathematics and matched scan timing, and retired the earlier research choices from the menu. Source implemented and awaiting Godot runtime benchmarks.

- 2026-12-03 — **SCENERY-FIELDS1C.2:** Replaced spiral flower clusters with 24 seeded irregular layouts, retained 10–12 full blooms and reduced simplified clusters to four 10-triangle flowers. Added independent field culling hysteresis; field coverage, lighting and gameplay unchanged. Owner build/visual/performance validation pending.

- 2026-12-03 — **JACKAL1:** Added Tier 2.5 Jackal Combat Buggy, independent kinetic machine gun with 75% bonus against Infantry + Melee, catalogue/vehicle category, authored three-tier meshes, strategic symbol and shared casing LOD. No movement/optimization or mode availability changes; source review only, Godot validation pending.

- 2026-12-03 — Optional weapon magazines: added per-unit shot counts and reload timing for ground projectile primaries and fighter guns, with editor authoring and cadence-aware Battle Rating estimates. Source implemented, awaiting Godot validation.

- 2026-12-03 — LAB-SEP-A.2. Added Original-based conservative cell group rejection with unchanged candidate budgets and dedicated capture counters and timings. Source implemented and awaiting owner runtime validation.

- 2026-12-03 — LAB-SEP-A.3. Added Original-based parallel pair scanning, bounded worker-local correction buffers, worker selection and elapsed profiling in the Movement Lab. Source implemented and awaiting Godot runtime validation.

- 2026-12-03 — LAB-SEP-A.3 build fix. Qualified both CPU count reads to resolve the Godot and .NET Environment type ambiguity.

- 2026-12-03 — SCENERY-FIELDS1D: Added shared field density, height, edge falloff and variation with saved visual overrides, procedural controls, field-brush undo/redo and cached wildflower density tiers. Source implemented, awaiting Godot validation.

- 2026-12-03 — SCENERY-FIELDS1D: Moved density and height preview subscriptions after scenery preview state initialization to fix C# definite-assignment errors.

- 2026-12-03 — LAB-SEP-A.3.1. Added selectable slot-major correction reduction with A.3 worker controls and summation order. Runtime performance validation is pending.

- 2026-12-03 — SEP-PRODUCTION1. Added an optional A.3 worker backend for the shared production pair solver, live debug controls and capture diagnostics. Original remains the default. Owner gameplay and performance validation is pending.

- 2026-12-03 — SEP-PRODUCTION1 UI fix. Exposed the existing backend and worker controls in Test Clash's Debug → Simulation & Combat → Physical Separation, synchronized with BenchmarkPanel and existing status/capture state. Original remains the default; solver unchanged. Awaiting Godot UI validation.

- 2026-12-03 — LOCOMOTION1. Added optional Inspector pass-over tier authoring and a dormant symmetric catalogue lookup. Invalid caps fail solid. Source implemented.

- 2026-12-03 — CLEARANCE1A. Added optional mutual pass-over in Movement Lab, walker proxies, a solid-blocker preset, matched captures, and separate final overlap counts. Owner gameplay and timing validation pending.

- 2026-12-04 — CLEARANCE3A. Restored Movement Lab to its pre-pass-over state and integrated the default-off walker pass-over experiment into Test Clash. Source implemented; owner validation awaits an authored walker.

- 2026-12-04 — Strider. Authored a 3.55-unit tall Tier 5 melee walker with a Tier 2 pass-over cap and 45° slope limit. Registered the canonical preview mesh, two lower mesh LODs, strategic symbol and vehicle placement card. Owner Test Clash and visual validation pending.

- 2026-12-04 — Strider walking animation (WALKER1 first reference). Reused the existing batched movement-distance gait and shared unit shader; added alternating diagonal articulated leg motion, subtle hull bob, idle settling and animation tags across all three mesh LODs. Added AnimateStriderWalk (default on, battle reload); static previews/wrecks and gameplay untouched. Source reviewed; Godot visual/FPS validation pending.

- 2026-12-04 — Strider hull and mobility. Increased authored base speed from 3.2 to 4.8 (+50%). Replaced the uniform raised body with a tapered layered gunmetal assault chassis, faction crown/shoulder plates, armored sensor brow, exposed hip covers and rear housing; authored simplified matching hulls for both lower LODs. Preserved leg geometry, gait tags, height/footprint, attack, slope and pass-over settings, shared materials and strategic symbol. Source review only; owner visual, gait and FPS validation pending.

- 2026-12-04 — SUSTAINED-BEAM1 / Strider. Added data-driven ground primary sustained beams with shared DPS/range/recharge/magazine/weapon-hit paths, authored timing, tracking, piercing and mount offset; reused beam terrain/intersection and shader helpers with a bounded persistent visual batch and typed style. Added catalogue switch, effect cap/LOD, editor fields and rating estimate. Strider now uses 35 Energy DPS for 3 s with 2 s recharge, range 2–30 and nonpiercing elevated emitter at every mesh LOD. Existing nonbeam, Prism and tower logic preserved. Ground-unit targets only; no turret/piercing-mode migration, no dedicated Effects preview, source review only and owner build/gameplay/performance validation pending.

- 2026-12-04 — Added a per-unit uphill penalty multiplier. The default is 100% of the usual tier-based loss; Strider uses 50%. Slope permissions and downhill behavior are unchanged.

- 2026-12-04 · MOVE-PROD0 · Preserved Shift+F6 PERF-CAPTURE2 and added Shift+F7 PERF-MOVEMENT-DEEP1 plus Test Clash Experimental Movement controls, with scoped movement, routing, separation and sampled BVH attribution. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 · MOVE-PROD1 · Added opt-in Test Clash voluntary open-space clearance with bounded field proofs, exact fallback, verification and capture counters. Reorganized the live Debug panel into collapsible groups. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 — Added Walker classification at stable tag bit 9 (512), registered in shared Unit Class presentation and assigned to Strider (98 → 610). Existing tag targeting and damage-bonus logic reused; no other unit tags, mechanics or tilt settings changed. Source reviewed; editor/runtime validation pending.

- 2026-12-04 · MOVE-PROD4 · Added default-off shared open-space clearance for Normal separation corrections with Original and SEP-A.3. Verification and capture stats are independent per caller, with shared proof preparation and fail-closed invalidation. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 — Per-unit cosmetic terrain tilt multiplier. Added TerrainTiltPercent (100% default) to unit definitions, compiled catalogue and both unit editors; Strider uses 25% of the original capped tilt. Shared hull/Dreadnaught mount visual path preserves legacy rotation at 100%, skips gradient sampling at zero and interpolates only partial values. No tags, movement, combat or leg-grounding changes. Source reviewed; Godot build and owner visual validation pending.

- 2026-12-04 · BATTLE-LOAD1 · Added retained painted-battle startup timing, phase and allocation summaries, and existing graph costs by deployed, reserve-only and unused unit type. Shift+F4 and Test Clash Diagnostics & Profiling expose the snapshot. Source Implemented — Awaiting Owner Validation.
- 2026-12-04 — DEBUG-CAPTURE-UI1: Pinned standard/deep recording and loading/navigation clipboard controls above the scrolling Test Clash Debug sections, with synchronized Stop & Copy labels, elapsed status and copy feedback. Existing shortcuts and capture pipelines retained; source implemented, awaiting owner visual/runtime validation.

- **2026-12-04 | UNIT-ANTI-TANK1 | Source implemented; awaiting owner validation.** Added Tier 1 anti-tank infantry with 5.76 reach, fixed shoulder rocket, Tank-tag ×2 bonus, independent miniature smoke-wake projectile, tapered two-foot faction armor, three mesh LODs, strategic icon and shared catalogue/deployment integration. Provisional rating/price; no recruitment unlocks or changes to other units. Godot build/visual/combat/FPS validation pending.
- 2026-12-04 — Natural slope capacity/preview: raised exact slope rectangle cap to 4,096 per angle and aggregate to 16,384; retained cell and router candidate limits. Added generator right-panel rectangle counts and bounded per-angle estimates with overflow feedback; refined existing LOAD2 plan from owner reports. Source implemented, awaiting owner validation.

- 2026-12-04 · BATTLE-LOAD2 · Added optional Test Clash prewarm of existing PROD1/PROD4 clearance certificates for participating profiles, with bounded loading slices and retained diagnostics. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 · NAV-CACHE1 / NAV-QT1 · Added optional bounded Test Clash preparation of exact tiled ground-profile nodes and directed links, capture-only refinement shadow comparisons, and corrected LOAD2 certificate timing. Source Implemented — Awaiting Owner Validation.
- 2026-12-04 — Debug dock layout: kept compact capture buttons visible when settings collapse, added a draggable header handle and viewport-clamped responsive layout with scrolling fallback for narrow windows. Existing capture handlers and simulation unchanged; source implemented, awaiting owner UI validation.

- 2026-12-04 · NAV-QT1-REMOVE · Removed the rejected tiled traversability builder, shadow capture and controls. Retained LOAD2 certificate prewarming and timing, exact navigation and the compact Debug dock. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 — BEAM-AOE1 / sustained tracking. Added optional compiled beam impact splash fields and master switch for ground sustained and Prism weapons, using bounded shared AreaDamage radius selection, falloff, cover/terrain and exclusion of all direct hits; default off on all units. Added editor authoring and provisional rating estimate. Sustained tracking rays now continue during bounded hull turns and follow valid replacement targets instead of aborting on slight yaw/target changes; fixed-direction rules retained. Strider duration 3 → 5 seconds, 35 DPS and 2 s recharge unchanged. Tower integration and proximity damage deferred. Source reviewed; build, visual/gameplay and performance verification pending.

- 2026-12-04 — Restored Strider sustained beam duration to 3 seconds at owner's request. Improved tracking, impact-splash foundation (disabled on Strider), DPS and recharge unchanged. Resource/source review only.

- 2026-12-04 · NAV-REGIONS1 · Added optional battle-load rasterized optimistic connectivity with bounded ordinary ranged pursuit admission and target replacement, exact fallback, and retained diagnostics. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 | Synchronized sustained beams | Added optional twin muzzles with shared timing, per-ray damage and cover, and authoring controls. Source implemented pending owner gameplay and visual validation.

- 2026-12-04 — UNIT-MONOLITH1: added Tier 6 super-heavy walker with 1600 HP, 5.5×6.5 dimensions, two synchronized 30 DPS lasers, 3s active/4s recharge, impact splash, shared four-leg gait, distinctive two-tone armored body, all three mesh LODs, heavy strategic symbol and catalogue/editor placement registration. Provisional 850 Credits / BR 3700; reused slope/tilt/pass-over and beam toggles. Existing units unchanged; no production unlocks. Source implemented, build/gameplay/visual/FPS validation pending.

- 2026-12-04 — ROCKS-STANDARD1: catalogued rock providers, persistent appearance painting, climate-compatible mixed formations and a Layered Rock Outcrop reference. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 · NAV-REGIONS1A · Added compact component-presence blocks and padded disk queries in existing connectivity preparation, with split budget and refinement admission diagnostics. Source Implemented — Awaiting Owner Validation.

- 2026-12-04 — MONOLITH1B: refined Monolith into a taller diamond-shaped chassis with swept tapered segmented spider legs and sharper feet across all mesh LODs. Preserved overall authored size, shared gait joint heights/UV2, rest muzzle positions, Strider geometry and all movement/beam timing settings. Doubled damage 30 → 60 DPS per ray; estimated BR 3700 → 6100, price unchanged. Source review only; build and visual validation pending.
- 2026-12-04 · BATTLE-PRESET1 — Added persistent editor Test Clash presets for authored battlefields, Blue deployments and pre-fight settings, with a Game Editor browser. Source implemented and awaiting Godot round-trip validation.

- 2026-12-05 — ROCKS-SNOW1: Added reusable baked rock snow profiles, climate-aware coverage and saved generator/Entity Editor controls for both rock formations; existing mesh topology, batches, shaders and navigation unchanged. Source implemented; owner visual/compile validation pending.

- 2026-12-05 · BATTLE-PRESET1 — Fixed the blank Preset Maps browser by sizing its runtime root to the viewport.

- 2026-12-05 · MOVE-PROD2A/B · Added optional shared conservative EDT clearance fields and full direct-pursuit corridor certificates with variable-margin reuse, exact verification and retained preparation diagnostics. Source Implemented — Awaiting Owner Validation.
- 2026-12-05 · Level Editor — Added saved-level tactical previews and Map Intelligence before Load, reusing the procedural preview renderer.

- 2026-12-05 — RANGE-VISUAL1: Made the single selected ground unit's nominal range overlay terrain-aware using bounded cached 3D-distance boundary samples; preserved flat-map rendering and combat rules. Source implemented; owner visual validation pending.

- 2026-12-05 · Fixed the saved-map picker backdrop covering procedural map review. Review now hides the whole picker and Back restores it. Source reviewed; Godot UI validation pending.

- 2026-12-05 — MOVE-CRUISE1: Added a default-off, fixed-tick direct steering bypass for distant Basic Infantry in Test Clash using the existing positive corridor memo. Added F6/F7 bypass metrics. Source implemented; owner gameplay and performance comparison pending.

- 2026-12-05 · Level Editor — Added Army Intelligence to the saved-level picker, with per-faction starting totals and unit composition.

- 2026-12-05 — MOVE-CRUISE2: Added the Test Clash scheduled decision backend for certified direct and waypoint infantry movement, with shared SIM60 execution, bounded prepared movement inputs and capture attribution. Source implemented; owner A/B and gameplay validation pending.

- 2026-12-05 · Unit Mesh LOD — Added an opt-in lowest-mesh tier for fully off-screen ground batches with padded frustum hysteresis and diagnostics.

- 2026-12-05 — MOVE-HORIZON0: Added capture-only CRUISE2 exit, lifetime, geometry and tick attribution, and audited safe-window dependencies. Awaiting owner F6/F7 captures before HORIZON1.

- 2026-12-06 — MOVE-HORIZON1: Added the optional anchored safe-window backend with wider direct clearance proofs, retained recovery guidance, sampled voluntary sweep verification and exact fallback. Owner gameplay and performance comparisons pending.

- **2026-12-06 | TERRAIN-SAND1A–1D | Source implemented; awaiting owner validation.** Added five textured sand profiles, slope-aware world projection, temperate generator selection and seeded sand-to-sand composition through the existing ground material and save format.
- 2026-12-06 — DESERT-SCENERY1A: Added the Arid Saguaro Cactus as a cosmetic shrub with a 1.55-unit asymmetric ribbed mesh, two cached LOD tiers, seeded appearance and habitat metadata. Source implemented; owner visual and gameplay validation pending.

- **2026-12-06 | Compact deployment palette | Source implemented.** Reduced deployment card height and row spacing, moved Blue Army Cost alongside the painting controls and added colour-coded punched tags to the deployment filters.

- **2026-12-06 | Slope shadow artifacts | Source implemented.** Excluded natural-slope movement rectangles from projected obstacle shadows while retaining them in the movement field.
- 2026-12-06 — MOVE-MARCH1: Added an optional Test Clash backend for fixed-leg Circle Infantry marching at SIM60, with existing collision and recovery, capture coverage and bounded sweep verification. Owner performance and gameplay validation pending.
- 2026-12-06 — DESERT-SCENERY1B: Added Arid acacia, branching umbrella canopy and four crown LODs; species-level visual forest-floor opt-out covers chunked/crushing refreshes without changing woodland gameplay. Source implemented; owner validation pending.

- **2026-12-06 | SCATTERED-TREES2 | Source implemented.** Added independent species selection and seeded grouping for decorative scattered trees, retaining default woodland-edge generation and existing tree stamps.

- **2026-12-06 | Tree shadow silhouettes | Source implemented.** Added cached oak, birch, acacia and bare-branch shadow shapes to the existing tree batches, alongside the original pine outline.

- **2026-12-06 | Natural ground shader regression | Source implemented.** Restored the pre-sand Natural Earth shader for grass, earth and snow. Sand retains its dedicated shader.
- 2026-12-06 — MOVE-MARCH1: Corrected map-wide terrain exclusions with local terrain checks and HORIZON1 fallback, preserving exact slope, swept collision and grounding on mixed maps. Owner capture validation pending.

- 2026-12-06 — Test Clash defaults: start with HORIZON1, PROD1/4 on, PROD2/verification off, SEP-A.3 / four workers and walker pass-over on; reuse existing session preferences across regular Test Clash and saved-preset launches. Other modes unchanged; source implemented, owner runtime check pending.

- **2026-12-06 | Preset Map viewer | Source implemented.** Moved saved descriptions beside the preset details and displayed combined Blue and Red starting counts.
- 2026-12-06 — MOVE-BRAIN1: Added an optional Test Clash SIM60 backend that shares a staggered 2 Hz decision cadence between distant Circle Infantry guidance and acquisition, retains verified detours, and rejects distant melee before attack checks. Owner gameplay and performance validation pending.

- **2026-12-06 | Camera zoom readout | Source implemented.** Added live orthographic zoom to the Camera panel, using the same precision as performance captures.
- 2026-12-06 — MOVE-BRAIN2: Added an optional shared 2 Hz autonomous decision phase for ground and aircraft in Test Clash, with per-type coverage and existing SIM60 execution. Source implemented; owner validation pending.

- **2026-12-06 | TERRAIN-ROLLING2A–2C | Source implemented.** Added zero-default elevation spread and terrain smoothness to the generator, with broader flatness regions and pre-sampling contour rounding.
- 2026-12-06 — MOVE-BRAIN2.1: Shared conservative, staggered nearby scans between Circle march enrollment and execution, with SIM60 contact fallback and capture attribution. Owner validation pending.
- 2026-12-06 — TEST-ROBOTS1: Added independent temporary robot deployment and SIM60 melee benchmarking in Level Editor/Test Clash, with isolated terrain, combat, rendering and captures. Owner validation pending.
- 2026-12-06 — TEST-ROBOTS1.1: Defaulted editor robot paint to Red and Test Clash robot paint to Blue while preserving transferred placements and simulation settings.
- 2026-12-06 — TEST-ROBOTS2: Added an optional robot-only shared flow field, footprint-checked terrain grid, staggered sliced refreshes, and batched diagnostics. Direct remains the default. Owner validation pending.
- 2026-12-06 — TEST-ROBOTS-REMOVE: Rejected and removed the Debug Robots experiment, restoring the pre-experiment editor and Test Clash.
- 2026-12-06 — MOVE-BRAIN2.1-REMOVE: Rejected the staggered nearby checks after two owner captures estimated negative CPU savings. Restored the original BRAIN2 nearby checks.
- 2026-12-06 — TERRAIN-TRENCH-REMOVE: Removed trench authoring, excavation, navigation and combat integration. Older text maps load without obsolete trench markers while retaining their authored terrain and deployment.

- 2026-12-07 — MOVE-CORE1 added an opt-in SIM60 Test Clash backend for Circle Infantry with staggered 2 Hz decisions, retained production routes and last-known pursuit. Shared terrain, movement, combat and separation still resolve each tick. Capture diagnostics are available and owner gameplay and performance validation is pending.

- 2026-12-07 — Fixed escaped line breaks in the CORE1 capture report so the C# source parses correctly.

- 2026-12-07 — MOVE-CORE1.1 retains detour waypoints while the incumbent moves, uses a 2-unit direct drift threshold, and adds route-cause and pending reuse metrics to captures. Matched owner performance and gameplay checks are pending.

- 2026-12-07 — MOVE-CORE2 added default-off Triangle Archer enrollment to CORE with retained reachable firing positions, bounded alternatives, and archer capture counters. Owner gameplay and performance validation is pending.

- 2026-12-07 — MOVE-CORE2 reverted after owner testing found stationary clusters, circling and excessive navigation workload. Restored original Triangle Archer behavior and preserved CORE1.1.

- 2026-12-08 — SIM30-PILOT added a restart-only 30 Hz option for Benchmark and Test Clash, kept SIM60 as default, and preserved CORE1.1 decision cadence. Captures now report CPU per simulated second. Owner gameplay and performance validation is pending.
