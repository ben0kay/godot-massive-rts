# UI and controls

HUD, menus, deployment controls, editor tools, and accessibility.


Editor-specific UI and tools are tracked in [level editor](level-editor.md).

## Battle interface refinements

- **Status:** HUD1 is source implemented, including faction-tinted panels, battle clock, Citadel health, combat statistics and an interactive minimap. Do not reimplement the base HUD.
- **Expandable live roster breakdown:** Show remaining units by type and faction, with compact icons and optional casualties; derive from cached counts or a bounded refresh, not a full army scan each rendered frame.
- **Optional HUD display preferences:** Consider compact/expanded battle overview, visibility toggles and minimap detail settings after reviewing what HUD1 already provides. Preserve existing input shortcuts and deployment transitions.
- **Scenario event notices:** Compact, nonblocking alerts for reinforcements, objectives and environmental events; suppress duplicates and respect simulation pause/speed.

## Missions upgrade — tactical intelligence overlays

- **Status — Planned only.** The owner may unlock these as player upgrades in the Missions campaign rather than granting all overlays by default. No overlay or upgrade mechanic is authorized yet.
- Weapon coverage: show selected ranged units' firing coverage; use representative or merged areas for large selections.
- Danger zones: highlight known enemy artillery and defensive coverage, respecting visibility and concealment.
- Support coverage: show commander rally and shield generator coverage.
- Damage overview: show damaged units with compact health indicators, with bounded on-screen rendering.
- Keep overlays independently toggleable, default off, and dormant when hidden. Reuse existing range, shield, rally and visibility data; do not introduce full-army per-frame scans or gameplay changes. Mission unlock costs and availability remain undecided.

## Future mission report

- **Status — Planned.** Include a post-battle top performers section using existing unit kill statistics (including fallen units where tracked); consider veterancy, damage and survivors later. No report implementation in this task.
- Battlefield Events placeholder dock is source implemented; actual event publishing, timestamps, fading, deduplication and camera jump are future work.

## Battle control presets

- **Status — Proposal.** Consider a pre-battle selector for how much live control is available. Reuse existing mode-specific command settings rather than building separate battle engines.

| Preset | Player control |
| --- | --- |
| Pure Auto-Battle | Composition, deployment and opening orders; no live unit commands. |
| Commander | Army-wide orders, limited commander abilities and reserve releases. |
| Tactical Control | Existing live selection, movement, formations and focus targeting. |

- Suggested default: Pure Auto-Battle for Skirmishes; Commander or Tactical Control for selected Campaign missions and sandbox play. Conquest control policy and whether presets are selectable or scenario-locked remain open.
- Clearly communicate the selected rules before battle and in results. Keep inspection and camera controls available independently of command permissions. Disabled command paths must not remain accessible through shortcuts; preserve autonomous combat. Consider separate medal eligibility for each preset (see [battle medals](maps-and-modes.md#battle-medals-and-replay-challenges)).
- No change to current mode defaults is authorized by this entry.
