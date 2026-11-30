# Maps and modes

Skirmish scenarios, scenario authoring, Fortress Defense waves, campaign and progression. Current design hierarchy is authoritative in [endgoal.md](../endgoal.md).

Procedural terrain generation and authoring tools now live in [level editor](level-editor.md#procedural-map-generator).

## Battle medals and replay challenges

- **Status — MEDALS1 source implemented.** Six battle-local medals appear in the tactical results Overview. See [MEDALS](../MEDALS/README.md) for their active requirements. Persistent collections remain a proposal.
- **Design direction.** Reward army design, efficient deployment and autonomous victory rather than rapid clicking. Display earned medals in the existing post-battle report and consider persistent best results per Skirmish, with medal previews in the level selector.
- **Illustrative medal criteria** (thresholds and names are provisional):

| Medal | Example requirement |
| --- | --- |
| Perfect Strategy | Win without issuing any live unit commands. |
| Economical Victory | Win using less than 70% of the available Credit budget. |
| Overwhelming Victory | Win with more than 80% of the committed army alive. |
| Underdog | Defeat a significantly stronger enemy army, measured using starting BattleRating. |
| Combined Arms | Win with multiple distinct unit categories meaningfully represented. |
| Speed Victory | Win within an authored target simulation time. |

- Define eligibility per mode and scenario: budget medals apply to budget-based battles, while survival/time objectives may need different criteria. Clarify whether commander abilities, reserve releases, live targeting changes and reinforcements count against Perfect Strategy or survival calculations; avoid misleading comparisons between control presets, difficulties or starting forces.
- Reuse the existing battle report, casualty counts, army strength and simulation clock. Track command usage and any missing medal facts as compact battle-local counters; do not scan every soldier every frame. Award on a valid victory, not on retry, defeat or an unresolved battle. Persistence, reward currency (if any) and exact thresholds remain open decisions; medals need not grant gameplay power.
- **Goal** — Give each authored Skirmish multiple reasons to replay with different compositions, budgets and formations, without requiring live intervention.

## Preserve the auto-battler identity by mode

- **Status — Design proposal.** Keep autonomous combat as the main experience: compose, deploy, prepare orders, watch, assess and retry. Direct control is optional rather than a prerequisite for victory.
- **Skirmishes:** Pure auto-battle by default, with opening orders and temporary budget; consider disabling live unit commands. **Campaign:** Autonomous tactical missions with optional live group commands and authored objectives. **Conquest:** Army-level strategy and autonomous tactical encounters as the default direction; exact tactical control policy remains open. **Fortress Defense:** Retain the more hands-on RTS-style production, construction and control experience.
- The existing mode-specific command settings are a foundation, not an instruction to change their defaults now. See [battle control presets](ui-and-controls.md#battle-control-presets), [doctrines and conditional orders](gameplay-mechanics.md#army-doctrines) and the authoritative [end goal](../endgoal.md).

## Scenario events and objectives

- **Conditional reinforcements:** Reuse existing timed reserves, adding optional triggers such as Citadel health below 50%, structure destruction, objective capture or a defined elapsed time. Support bounded one-shot events, clear staging locations, preview and reset/retry.
- **Dormant armies and ambush zones:** Groups remain inactive or hold their positions until enemies enter a defined zone; activate once, with existing orders and spatial queries.
- **Guard zones and patrols:** Authored group guard areas and waypoint routes; distinguish from existing hold-ground modes, avoid per-unit path searches.
- **Starting conditions:** Allow authored starting structure damage and shield charge; validate against current max values.
- **Restricted deployment:** Optional zones limited to specified units or tiers; maintain valid roster allocation and placement rules.
- **Time limits and survival:** Optional scenario time limit, defend until reinforcements arrive, or win with a specified surviving share. Keep default Clash/Offense/Defense conditions unchanged unless explicitly configured.
- **Secondary objectives:** Capture a neutral outpost, destroy a power/communications station, eliminate artillery or secure a bridge. Define objective priority and victory evaluation before coding.
- **Moving capture zones:** Later optional objective requiring armies to advance toward changing positions. Avoid automatic hard-coded mode changes.
- **Scripted hazards:** Author bombardment locations and event timing via the editor; see [gameplay mechanics](gameplay-mechanics.md#environmental-bombardment).

### Additional mission objectives and evolving battlefields

- **Proposals** — Autonomous convoy escort; breakthrough (a specified share of troops reaches an exit); relief of an isolated garrison; evacuation cover; timed demolition/sabotage of an experimental weapon or several generators; multi-front arrivals; and automatic capture zones based on friendly presence. Reuse existing survival, reinforcement, and objective systems where possible; preserve standard battle victory rules unless explicitly authored otherwise.
- **Proposals** — Timed fortress gate opening, reserves emerging from bunkers, reactor destruction/explosion, generator-linked shield failure, night-to-dawn lighting transition, scheduled artillery bombardment and industrial structures leaving battlefield wreckage. Use bounded one-shot time or event triggers and existing effects; avoid a separate scripting engine initially.
- **Priority for future discussion:** concealed defense minefields and mission-authored [artillery bombardment zones](gameplay-mechanics.md#environmental-bombardment). Both should enhance autonomous mass warfare, not require extra micromanagement.

## Example skirmishes

| Scenario | Mode | Concept |
| --- | --- | --- |
| First Encounter | Clash | Open plains with basic infantry. |
| Frozen Crossing | Clash | Fight across icy ground with vulnerable heavy routes. |
| Death Valley | Clash | Narrow canyon funnels opposing armies. |
| Broken City | Clash | Industrial ruins and fragmented lines of sight. |
| Last Bridge | Defense | Hold a river crossing against waves or timed reserves. |
| Iron Fortress | Offense | Assault elevated defenses and layered barricades. |
| Behind Enemy Lines | Offense | Destroy support buildings before the Citadel. |
| Last Stand | Defense | Survive until friendly reinforcements arrive. |
| Volcanic Divide | Clash | Hazardous lava and geothermal vents divide the front. |
| Great Siege | Offense | Large combined-arms assault including aircraft. |

Start with roughly 30 varied Clash skirmishes using the standalone budget model and optional fixed-roster challenges. Player-selected difficulty should adjust the temporary allowance against authored opposition; see [SKIRMISHES.md](../SKIRMISHES.md). Introduce mechanics gradually, reserve larger and more complex combinations for later maps, and use authored Offense/Defense objectives as appropriate. These examples are not approved level assets.

## Progression and later modes

Preserve the intended separation: Campaign is a fixed authored sequence of missions with a permanent growing roster, banked Credits and research. Authored mission deployment caps allow curated detachments alongside unrestricted mass battles; Conquest is configurable territorial warfare with independent persistent state; Skirmishes are standalone adjustable-budget battles with optional fixed-roster challenges. Fortress Defense remains a separate longer wave experience with proposed secondary access from Skirmishes. See endgoal.md for details. Do not introduce new modes or alter progression as part of individual terrain tasks.

For Conquest's strategic map, persistent territory base layouts, destruction and phased implementation, see the dedicated [Conquest design](../CONQUEST.md).
