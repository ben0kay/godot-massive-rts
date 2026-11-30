# Conquest strategic campaign

CONQUEST1, CONQUEST2 and CONQUEST2.5 are source implemented and awaiting owner validation. Currently open **Campaign → Conquest** after selecting a profile; the first visit creates a conquest and later visits resume it. The planned CAMPAIGN-MENU1 route is directly **Main → Conquest**, returning to Main. A later New Conquest setup is described in [CONQUEST.md](../../CONQUEST.md); it is not implemented yet.

## Map and orders

- Click a territory to inspect ownership, biome, income, Fabricator, production queue and garrison. Click a commander marker or name to inspect its roster. Teal outlines mark valid destinations. Each commander can move one adjacent territory per round. A territory can hold one commander and a separate garrison.
- Scroll to zoom. Drag with the right or middle button, or use WASD or the arrow keys to pan. Q/E rotates the orthographic view. **Reset View** restores the north-up overview.
- The top bar shows Credits, income, commander count and turns. The bottom dock shows the selected territory, active commander and available actions. Production, construction, recruitment and transfers open contextual dialogs.
- Entering an undefended territory claims it. Attempting to enter a defended territory saves a pending encounter. Blue can withdraw its own attack before resolving it. A Red attack pauses the round until resolved.
- **End Turn** gives Red one logistics action and up to one adjacent move. Red seeks expansion, reinforces or rebuilds when practical, and attacks defended targets with a strength advantage. Once Red finishes, both factions receive income, paid orders complete, and movement resets.

## Credits and recruitment

Each faction starts with 2,000 Credits and a Fabricator in its capital. Westhaven and Iron Gate each pay 200 Credits per round to their current owner. Each other holding pays 100. Credits belong to the Conquest save.

| Order | Credits | Result |
| --- | ---: | --- |
| Build Fabricator | 750 | Completes at the next round boundary |
| Basic Infantry | 125 | 25 units added to the garrison |
| Archers | 240 | 20 units added to the garrison |
| Strong Infantry | 150 | 10 units added to the garrison |
| Tank | 1,000 | 1 unit added to the garrison |
| Recruit Commander | 500 | Forms an army from the garrison and moves starting next round |

Unit production is priced at the authored per-unit Credit price × batch size. Existing orders have already been paid. Orders are paid up front, with one queued construction or production order per territory. Production requires a completed Fabricator. Recruit at a completed Fabricator with a nonempty garrison and a vacant commander slot. Use the transfer controls to move units between a stationed army and its garrison. Each transfer conserves unit counts and leaves at least one unit in the army.

## Auto-resolve and saving

Auto-resolve sums authored unit Battle Ratings for the attacker and defender, including the defending garrison. A defending Fabricator adds 5,000 strength. The higher score wins, with ties going to the defender. The winner loses roughly 10–55% of each troop type, rounded down, based on the strength ratio. The losing troops are eliminated. An attacking victory captures the territory and removes its Fabricator and queued order. A faction wins when its opponent has no territory left. Live battle sessions and tactical layouts are later milestones.

The resolution receipt, losses, ownership, and any resumed round transition save together. A resolved encounter ID cannot resolve again. Profile saves use the shared atomic writer and validation. Version 1 saves keep their map, rosters, turn, movement and pending encounter. They receive the new starting Credits and a Fabricator for each capital still held by its original faction. The next successful action writes version 2.

## Code ownership

- `WORLD/CONQUEST/ConquestWorld.cs` defines Vesper and its stable biome and battlefield seed references. `ConquestGeography.cs` and `ConquestLandscape.cs` build the visual relief, matched border ribbons, one batched forest and render-mesh picking surfaces once on entry.
- `LEVELS/Conquest/Conquest.tscn` exposes a `ConquestPresentation` resource for terrain subdivision, vegetation density, ownership opacity, border width, camera pitch, close zoom and smoothing.
- `UI/Conquest/ConquestMap.cs` projects cached labels and keeps army and Fabricator landmarks in sync with campaign snapshots. Army movement tweens affect presentation only. The strategic map uses its own camera.
- `ConquestCampaign.cs` validates saved state and movement. `ConquestEconomy.cs`, `ConquestOpponent.cs` and `ConquestBattle.cs` own economic actions, Red’s turn and auto-resolve respectively.
- `SYSTEMS/Profiles/ConquestStore.cs` reads, validates and writes the profile save. `UI/Conquest/` presents the current state and publishes changes after saving. Strategic actions are event-driven.

See the [Conquest roadmap](../../CONQUEST.md) for later phases.
