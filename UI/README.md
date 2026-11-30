# UI — Front End

**FRONT0 and FRONT1 source implemented. Awaiting owner validation.**

F5 opens the profile picker. Choose or create a commander to reach the main menu, then open Campaign or Options. Escape returns from a level to its mode’s level list, from a level list to the Campaign mode picker, from Campaign or Options to Main, and from Main to the profile picker. Display mode and VSync are global and saved when changed.

`Menus/FrontMenu.cs` owns screen actions, `Menus/MenuNavigation.cs` owns scene changes, and `Shared/` owns button styling and layout. Edit `DefaultUIConfig.tres` in the Inspector to tune the palette, spacing, and typography.

See [LEVELS](../LEVELS/README.md) for campaign authoring and [SYSTEMS](../SYSTEMS/README.md) for local saves. Open `BENCHMARK/BenchmarkArena.tscn` and use F6 for the standalone benchmark.

## Reusable sci-fi menu cosmetics

The [Sci-fi UI guide](SciFi/README.md) covers the opt-in frames, glowing buttons, illuminated sliders, and standalone showcase.

## FRONT1 — Campaign game modes

Campaign shows **Open RTS** and **AutoBattler**, each with its own **Level 001**. Mode buttons follow the order in `LEVELS/Catalog/DefaultCampaignCatalog.tres`. A launched level returns to the level list for its own mode. See the [FRONT1 plan](CAMPAIGN_MODE_STRUCTURE_PLAN.md) for the compatibility mapping and owner checks.

## Conquest strategic map

Campaign → Conquest opens the selected profile’s strategic map. `Conquest/` owns commander and territory inspection, camera input and turn controls. See the [Conquest guide](../GAMEPLAY/CONQUEST/README.md) for the controls and pending encounter rules.

## Gameplay HUD

[UI/GameplayHUD](GameplayHUD/README.md) owns the new **army balance bar** used by BENCHMARK. Unlike the development diagnostics panels, the bar is reusable presentation UI: Blue on the left, Red on the right, optional Green in the middle, smoothly tracking surviving unit shares from cached faction totals. It stays hidden during deployment editing and generation. The tactical battle HUD separately displays a compact animated BattleRating strength strip above fixed-width centered team panels, cumulative deployed-army HP integrity, and muted forest tint baked into the cached minimap.

## CAMPAIGN1-A — AutoBattler Headquarters

F5 → choose a profile → Campaign → AutoBattler opens Headquarters. The **Campaign Levels** page displays registered levels and opens their existing briefings. **Recruitment** shows remaining Credits, permanent ownership, and estimated army strength. Choose a quantity and recruit from the available units. Purchases save immediately. You can also open Recruitment from a AutoBattler briefing.

The two pages live in `Menus/AutoBattler/` and share button styling through `Shared/UIButtonFactory.cs`. The economy and save format are documented [with the recruitment configuration](../LEVELS/AutoBattler/PROGRESSION/README.md).

## Skirmishes — tactical briefing

`Menus/LevelBriefing.cs` presents the authored map before deployment. Skirmishes use a dark navy/cyan command-screen treatment with chamfered panels, a square top-down live map preview rendered once, a compact map legend, faction-tinted enemy and preset army totals, wrapping icon/count chips with hover names, and support ability previews for Editor Test Clash. The Back and Deploy buttons retain their existing navigation and keyboard focus behavior. The Skirmishes briefing opts into [UI-FX1](SciFi/README.md) shared glowing frames, buttons and native slider grabbers. Faction rosters keep their own tinted fills and accents, including Red, Blue and additional enemy factions. Header and map preview use the animated frame presets; dense roster and purchase rows use restrained in-bounds static frames. Campaign Headquarters and Army/Recruitment now explicitly opt into the same helpers; other callers retain their original styling. Reopen the briefing after changing `UI/SciFi/DefaultSciFiUIConfig.tres`; the master effects toggle restores the previous local style. No gameplay or support ability availability changes.

Budget Skirmishes include a scrollable **Build Blue Army** column on the briefing screen. The map and enemy roster stay visible while per-type sliders update Credits and unit totals. Deploy unlocks after selecting a valid army. A matching **Blue Starting Forces** panel below the enemy roster updates its total and icon/count chips from the live, clamped budget selection. Releasing a quantity slider sends one to five small faction icons from the builder to the roster for additions, or back for refunds; zero-count chips disappear. The animations are cosmetic, bounded, and do not intercept input or change purchasing/deployment.

The budget briefing compares the purchased Blue army’s Battle Rating with Red starting and reinforcement strength. Defenses are separate. The strength bar is informational and the authored Credits still govern purchases.


**Campaign HQ and Army UI:** Headquarters, mission selection, command briefing and its map preview, navigation tabs, owned Blue roster, recruitment cards and quantity sliders, and purchase/navigation buttons opt into the shared [UI-FX1](SciFi/README.md) cosmetics. Locked missions retain selectable inspection and existing availability rules; the Research tab remains disabled. The existing owned-roster wrapping and recruitment scroll layout are preserved. Shared configuration changes apply on reopening Headquarters; disabling the master effects switch retains the prior appearance. No campaign save, recruitment, unlock or mission-launch logic changes.

**Campaign Missions tab:** Drag the hex graph to pan and scroll to zoom. Hover or click a mission to inspect its objective, intel and access requirements. Deploy opens the existing briefing. The first enabled mission is available initially. Completing each enabled mission unlocks its successor in catalog order, and completed missions remain replayable. The shared `UI/Shared/ProgressionGraph.cs` takes node positions, colors and links from its host and reports selection by stable ID.
