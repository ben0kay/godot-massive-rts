# Gameplay HUD

A small, presentation-only HUD area independent of benchmark tooling and menu screens.

## Tactical battle HUD

**HUD1 — Source implemented / Awaiting owner validation.** Skirmishes and Missions use
`TacticalBattleHud` after deployment. `TacticalHudStyle` supplies the shared frames
and typography. The benchmark and command sandbox continue to use
`ArmyBalanceHud.tscn` for ratio diagnostics.

The shared arena supplies the level title and objective, the actual Citadel health
reference, reinforcement status, and executed fixed-step time. The speed control
cycles 0.5×, 1×, 2× and 4× on the same fixed-step scheduler. F1 toggles the tactical
HUD during battle. The Battle Overview remembers its collapsed state for the
session. Larger faction rosters are paged four at a time.

Ground and air statistics are updated at existing spawn, damage and death
boundaries. Strength sums the existing active BattleRating totals. A slim
faction-colored strength strip above the centered team panels and timer
shows all factions' shares, including factions on other pages. Team panels
have fixed inner widths and centered readouts. The strip interpolates only
while its target shares change and stops processing when hidden or settled.

Army health is current remaining unit HP divided by the cumulative maximum
HP of all units deployed so far, including arrived reinforcements. Deaths
and completed retreats remove current HP but no longer shrink the denominator.
Healing and reinforcement arrivals can raise the percentage legitimately.
Shields and structures are separate; casualty counts remain independent.
The HUD reads the cached totals at its existing roughly 0.3-second cadence,
without scanning units.

`TacticalMinimap` caches a low-resolution terrain texture from the authored
heightfield, compiled regular and dense forest cells, cover, water and bridges.
Forests tint the static texture a muted green (slightly stronger for dense
forest); the dynamic density overlay and update cadence are unchanged.
At up to 4 Hz it bins living ground units
into a 48×48 density texture, and draws aircraft and structures separately.
Enemy units in dense forest are hidden from the minimap. Retreating units are excluded from enemy detection. The camera outline follows the current view and left
click or drag pans the existing camera. The HUD creates no second 3D view.

The compact Camera panel above the minimap exposes live yaw (0–360°) and
isometric tilt (15–85°), using the same camera methods as Benchmark. TOP switches
to a true overhead view; ISO restores the previous angled tilt. Yaw stays
available in either view. The controls sync to the actual opening camera when
the battle begins and do not take keyboard focus. Hold Shift with arrows/WASD
for 3× faster panning in the shared camera (also applies outside tactical battles).
Camera changes are presentation-only, independent of battle speed and pause.

Owner checks include the three objectives, reinforcement and casualty totals,
pause/speed, retry, minimap clicks and drag, 1080p and 1440p layout, and large-army
frame timing with the HUD shown and hidden.

## Selection bar

**RANGE1 — Source implemented:** Exactly one selected living ground unit draws a faint faction-tinted attack-radius disc with a clearer rim in the tactical and command overlays. The radius follows the unit, uses the current forest and attack-range modifiers, and shows the longest mounted weapon reach where applicable. Dense forest disables ranged coverage; melee uses contact reach against the current target or a standard Circle. The disc represents nominal horizontal reach at the unit's ground elevation, not LOS, firing arcs, minimum-range dead zones or slope-conforming coverage. Multiple selections, deselection and death remove the disc. No per-unit render nodes or simulation queries.

The tactical Skirmish/Mission selection dock retains its single-unit portrait, HP and kills. Multi-selection shows the combined kills of the currently selected living units and a compact two-column unit silhouette/count grid (hover for names). Counts and kill totals refresh on selection changes and the existing 24-frame UI cadence, with reused rows. The live command overlay draws one faint travelling chevron per existing shared order line towards its destination or target; stationary orders without a destination do not add an arrow. Existing line and selection caps are unchanged.

The Command Sandbox uses this army balance bar and adds `SelectionHud.cs` along the bottom. The left side lists the number of selected living units and a count per unit type. Health divides the sum of their current HP by the sum of their maximum HP, so each unit contributes according to its HP pool. The HUD receives the selected unit IDs and supports mixed types. The sandbox currently selects one squad of 20 Circles.

## FAB1 controls

`FabricationHud.cs` adds Carbon at the top left, a Ctrl-toggled build menu, and a bottom panel for selected structures. Fabricator controls show the next recipe, current batch progress, automatic production and rally status. The existing unit selection panel returns when selecting soldiers.

**CommandBottomHud** owns one viewport-anchored bottom frame for army selection, structures and Carbon deposits. Ctrl toggles the build tray beside the active context. The Fabricator roster scrolls within its fixed list area. The Citadel context shows the Worker queue, progress and any block reason. Select either the Citadel or a completed friendly Fabricator and right-click clear terrain to set its rally point. Use **Clear rally** to send future units to the default exit area.

In Fortress Defense, tap Ctrl and choose **Railgun Tower** to place one for 750 Carbon. Left-click a clear, level site on the build grid, or right-click to cancel. The tower activates on placement and uses the same stats and line-of-sight rules as Railgun Tower in the benchmark. Select it to see its health.

## CARBON2 selection

The shared bottom HUD now describes Carbon Deposits as untapped, assigned, under construction, active (Carbon/s), or depleted. The **Carbon Extractor** entry in the Ctrl build tray lets you choose a deposit or unfinished rig. Placement assigns the nearest available Worker. Selected Extractors display building HP and active income or construction progress in the same existing bottom HUD frame; no second panel was added.

### Citadel objectives

Offense shows the Red Citadel and Defense shows the Blue Citadel. Clash omits the
objective panel. The level editor's benchmark playtest retains its existing
objective strip.

## Blue deployment

The player-facing Skirmishes and Missions deployment HUD uses a floating
placement dock with tool and brush settings above a scrollable unit roster.
Tiles show available counts, with unit names and the deployed/reserve breakdown
on hover. The bottom-right Reserves control opens the per-unit reserve and arrival
settings. Fight remains disabled until the existing deployment checks pass.
The map's placement ghost continues to show valid brush positions.

The tactical multi-selection dock also shows summed live BattleRating, HP-weighted health of currently selected survivors, and the number with veteran rank above zero. Click a type tile to filter the current selection to that type. The upper-right Battlefield Events dock shows the four most recent veterancy promotions for the player’s Blue units. Entries show battle time and fade after eight seconds of simulation time. The feed updates from existing promotion events and does not scan soldiers. Veterancy retains doubled kill thresholds, with an additional increase that grows with unit tier above Tier 1.


## Mission results

Campaign Missions and Skirmishes share an enlarged results report, including when casualty recording is disabled. The viewport-relative frame occupies 80% of the width and 89% of the height, with fixed header and action buttons and a scrollable Overview. The summary shows elapsed simulation time, Blue/enemy casualties, casualty exchange (enemy casualties per Blue casualty), opening survivors, remaining enemies/defenses, and applicable reserve/aircraft details. Top five Blue ground performers and a per-type breakdown of deployed units, units still on field and credited kills are gathered in one final pass; fallen units remain eligible for kill credit. Completed retreats are not on-field units, and unarrived reserves are not deployed. Aircraft and structures have separate tracking and are not included in the ground ranking. Retry and mode-specific return buttons retain their original actions. Medal logic is not implemented.


### Target priority and Battlefield results

Live Blue ground selections show SizeTier priority and a wider **Tag Targeting** panel with clickable category-coloured tags. **Prioritize** prefers any selected tag and falls back to other eligible units. **Only Target** restricts automatic acquisition to units with any selected tag. With no selected tags, automatic acquisition uses the normal SizeTier or nearest rules. **Clear** removes selected tags while keeping exclusions. Expand **Exclude Tags** to toggle exclusions or clear them all. An exclusion takes precedence over a match.

Mixed modes and tags are marked in the panel. Clicking a mixed tag applies it to all selected units and preserves their other tags. Manual **Focus Target** bypasses these automatic filters, and **Auto Attack** resumes them. Structures use their existing targeting rules. Changing a live setting counts as one accepted tactical action for Perfect Strategy. Settings last for the current battle and use the existing Mission and Skirmish live Target Priority flags.

The Battlefield tab overlays casualty density on the cached tactical terrain. A battle-local 96 × 96 grid per faction records each authoritative ground or aircraft death once. Retreat and structure removal do not add casualties. The results snapshot contains exact integer counts, faction totals, XZ bounds, elapsed simulation time and the cached static terrain texture. Only the report view smooths the overlay. Collection can be switched on separately for Missions and Skirmishes (both enabled by default). The Battlefield tab shares the expanded frame and displays an aspect-preserving map fitted to available space, with faction totals and a relative-density legend alongside it.

## Compact deployment dock

AutoBattlerHud (Skirmishes, Missions and applicable editor playtests) uses a two-row grid of compact icon/count cards instead of the single eight-visible-card strip. Brush, Rectangle and Select sit left of brush sizes and density in one wrapping tool line. Dock-local buttons use 14px type/32px minimum height and roster counts 12px; menu typography is unchanged. The dock takes the available footer width, with the existing reserve/clear/fight strip to its right on wide displays and below on narrow displays. Horizontal scroll is retained only when the two-row grid cannot fit at its minimum card width. Unit selection, availability tooltips, reserve and deployment logic are unchanged. Owner viewport/layout validation pending.

The Battlefield Events feed sits at the bottom left, 8 pixels above Battle Overview. Existing minimum-size layout updates keep it stacked as event rows appear or expire and the overview expands or collapses. Event lifetime, filtering and update cadence are unchanged.

Level Editor Test Clash shows a compact gold Blue Army Cost estimate at the top of the deployment dock. It sums authored CreditPrice values for painted Blue ground units, reserved reinforcements and actual Blue aircraft flights using cached counts; unconfigured prices are excluded and reported as unpriced units. It refreshes through the existing deployment status path, does not spend Credits or restrict the unlimited test roster, and is not shown in regular Skirmishes or Missions.

Test Clash aircraft paint buttons sit at the end of the existing two-row deployment roster. Ground and aircraft paint modes share selection highlighting; the conditional Bomb order control remains in the tool strip. Aircraft are not added to the ground reserve roster.

### Attempt medals

Campaign, Skirmishes and Test Clash show universal medal slots before the Overview battle metrics. Hover a slot for its name, status and requirement. Slots wrap in the existing Overview scroll area. See the [medal catalog guide](../../MEDALS/README.md).

### Selected combat target

Selecting exactly one living controllable ground unit in a tactical battle displays a dashed red line, direction arrow and target ring to its currently acquired primary unit or structure target. It follows the existing target state even when pursuing a target outside firing range; it does not promise line of sight, alignment or a ready weapon. Dead/retreated targets, silent movement orders and bombardment positions do not display this indicator. An existing Focus line is reused when it points to the same target. Independent secondary mounts and aircraft targets are not shown. Multiple selection and deselection remove the indicator. Disable with `ShowSelectedCombatTarget` under Live tactical commands in `BENCHMARK/CONFIG/DefaultBenchmark.tres` (default true). No new acquisition queries or simulation processing.

Deployment selection now reuses the live selection dock for ground-unit details, tier priority, tag modes, tag buttons and exclusions. It is anchored near the lower right above the deployment footer; the opening-order popup no longer contains the priority picker. Preparation is not a live command for Perfect Strategy. See [deployment](../../GAMEPLAY/DEPLOYMENT/README.md).

The shared tactical selection dock uses compact 19px text-width targeting buttons, an inline tier picker and mode row, one horizontal row per tag category, and a shared summary/exclusion row. The single-unit header includes a 30px portrait, name, HP and kills separated by thin vertical dividers. Multi-selection and expanded exclusions remain supported. Live and deployment targeting semantics are unchanged.
