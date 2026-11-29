# Conquest strategic campaign

CONQUEST1 is source implemented and awaiting owner validation. Open **Campaign → Conquest** after selecting a profile. The first visit creates the campaign and later visits resume it automatically.

- Click a territory to inspect its owner, biome and stationed commanders. Click a commander marker or name to inspect its roster. Blue can move to one adjacent territory per turn. The map outlines available destinations in teal.
- Scroll to zoom at the pointer. Drag with the right or middle button to pan a zoomed map. **Reset View** fits the continent again.
- Moving into an empty territory claims it, even if Red owned it. Entering a territory with an opposing army instead registers a pending encounter. The attacking commander stays at the origin with its movement available. **Cancel Encounter** withdraws the order and lifts the campaign-wide pause without changing ownership, rosters or movement.
- **End Turn** advances the round and refreshes movement. Blue remains active and Red holds its starting position in this phase. Back or Escape returns to Campaign. Orders, cancellations and turns save immediately.

## Ownership and data flow

- `WORLD/CONQUEST/ConquestWorld.cs` defines Vesper’s 12 territories with stable IDs, outlines, explicit bidirectional adjacency, initial ownership, regional biomes and unique battlefield seeds. World revision 1 pins this definition. Later tactical generation can use the seed and biome with a separately versioned terrain snapshot.
- `ConquestCampaign.cs` holds campaign state and validates moves and saves. Commanders reference shared unit catalogue IDs and store counts. One pending encounter slot holds a unique encounter ID, participant IDs, origin, destination and turn. Army rosters stay in strategic state during this phase.
- `SYSTEMS/Profiles/ConquestStore.cs` saves versioned campaign JSON under the active profile with the existing atomic writer and backup. UI state changes only after a successful write.
- `LEVELS/Conquest/Conquest.tscn` opens `UI/Conquest/`. The map draws on input, state change or resize. The strategic map has no simulation tick. Tactical sessions are reserved for later milestones.

See the [Conquest roadmap](../../CONQUEST.md) for AI, tactical sessions, construction, destruction and terrain snapshot phases.
