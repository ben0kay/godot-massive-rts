# Conquest — Customizable Territorial Warfare Roadmap

**Repository:** ben0kay/godot-massive-rts · **Branch:** main  
**Design date:** 2026-11-29  
**Status:** CONQUEST1, CONQUEST2 and CONQUEST2.5 source implemented, awaiting owner validation. See the [strategy map guide](GAMEPLAY/CONQUEST/README.md) for controls, save behavior and current scope. The remaining milestones are planned.

## 1. Vision and mode boundaries

Conquest is a separate, player-configurable strategic sandbox accessed directly from the profile Main menu, not a subsection of the fixed Campaign. The player commands armies on a large territorial map, recruits new strategic commanders, develops territory infrastructure, produces units, expands against AI opponents and resolves encounters either by auto-resolve or by fighting a real-time battle.

The strategic layer is intended to be turn-based; tactical battles remain real-time, using the existing autonomous unit combat simulation. Initially, units produced during a battle can simply join the fighting automatically. Complex economy management, worker micromanagement, diplomacy and sophisticated AI are later possibilities, not prerequisites.

Campaign contains the fixed authored Missions with their own currency/upgrade rules; Skirmishes remain standalone Clash, Offense and Defense encounters with base stats and no persistent upgrades; Fortress Defense remains the longer wave-based base-building mode. Conquest reuses relevant systems without changing those modes' rules or save data.

### New Conquest setup (planned)

Profile → Conquest → Continue existing conquest or New Conquest → configure supported parameters → strategic map. The current first visit creates the default Vesper game automatically; preserve that existing save and continue behavior during the menu-only change. A subsequent setup milestone should allow a player to choose difficulty, map/preset or seed when supported, and starting resource/army parameters where implemented. Possible later settings include map size, AI faction count, initial territory ownership, income/AI aggressiveness and victory conditions. Do not expose options with no implemented effect. Exact defaults and difficulty values remain open; existing Vesper rules are the compatibility baseline.

Persist chosen settings with that run; Continue must not reroll terrain, change AI rules or reset armies. Require explicit confirmation before replacing any existing save, or implement multiple run slots in a separate approved milestone. Keep profile-local Conquest state isolated from Campaign progression and Skirmish setup. Difficulty is chosen for the sandbox, not an authored mission sequence.

## 2. World map and territories

Long-term: a large organic continent with irregular, readable territory boundaries and regional environments. The northern portion could be volcanic, with basalt, lava flows and ash; other regions could feature forests, plains, mountains, wetlands and industrial terrain. Adjacent territories should look geographically coherent, rather than random unrelated biomes. Blue/red faction ownership is an overlay, not a replacement for terrain colors.

Start with a small handcrafted graph (suggested 12 territories), a player faction, one enemy AI faction and neutral regions. A few visual biome colors are enough initially. Expand map size and procedural generation later. Pan, zoom and click territories; highlight valid adjacent destinations and distinguish commanders, settlements and contested territories. A territory panel shows its owner, biome, stationed troops, building inventory, income and available actions as those systems become available.

Each territory has:
- Stable ID, display name, outline/center and explicit neighbor IDs; adjacency is authoritative, not inferred from graphical proximity at runtime.
- Biome, battlefield template or seed, terrain revision and optional economic/strategic attributes.
- Current owner, stationed garrison, armies present, military building inventory and persistent base layout.
- Construction/recruitment/production records when those features are implemented.

Keep the same tactical geography when revisiting a territory. Save an authored/generated terrain snapshot or stable versioned template reference and seed; a later generator algorithm must not silently change an established base's terrain. Do not reroll the landscape on each encounter. Use the existing terrain, world paint, bridge and obstacle data; new biome-specific mechanics such as lava damage or ice traction need their own approved implementations.

### Procedural territory battlefields — owner requirement

The long-term Conquest map should support a distinct procedurally generated tactical battlefield for each territory, rather than requiring the owner to hand-author every battlefield. The strategic territory outlines themselves may initially remain handcrafted; strategic continent generation is a separate optional feature.

- Assign each territory a stable battlefield seed, regional biome and generator settings. Derive these deterministically from a campaign/world seed and stable territory ID, with local geography influencing forest and dense-forest coverage, rock/cliff density, elevation, rivers and layout. Neighboring territories should share a coherent regional character while remaining individually distinct.
- Reuse the existing `WORLD/TERRAIN/PROCEDURAL/ProceduralBattlefield.cs` and its editable terrain/world-paint outputs, separating any necessary editor UI dependencies instead of building a second generator. Current presets are Temperate Open Plains, River Divide, Mountain Pass and Cliffs; additional biome surfaces and automatic bridge placement are later extensions, not current capabilities.
- Generate on demand when a territory first needs a tactical battlefield (suggested default), or earlier if the player inspects/builds its base. Save the validated terrain, settings, generator version and canonical coordinate frame as a campaign-instance snapshot before any persistent structure placement. Do not regenerate on every attack, ownership change, reload or generator update.
- Clash, Offense and Defense in the same territory use that same terrain and persistent layout. Vary deployment zones and approach directions where feasible, without mirroring or moving already placed buildings. Reserve legal settlement areas and entry corridors, ensure relevant unit footprints can reach objectives, and validate river/bridge connectivity and structure placement. A territory with a river must not become an impossible battle because automatic crossings are unavailable; use a valid supported layout or explicit crossings.
- Store compact terrain/paint data and lazy-load only the active battlefield; avoid retaining runtime meshes, navigation graphs or individual units for every territory. Allow an optional authored-map override for capitals or special locations. Keep save compatibility and stable terrain/structure coordinates paramount.
- Expose a map preview, biome and strategic terrain description on the territory panel when appropriate. Biome effects (e.g. volcanic lava damage) require their own approved terrain mechanics; visual biome support can precede gameplay effects.

This is a long-term requirement, not a prerequisite for CONQUEST1. Establish the terrain-reference/seed contract early, but deliver actual procedural territory generation in CONQUEST6 or an explicitly approved earlier milestone.

## 3. Commanders, armies and turns

Strategic commanders represent movable army stacks, separate from the Rally Commander combat unit. Each has an ID, faction, territory, name, movement allowance and roster of stable unit IDs/counts. Recruitment and garrison transfers must conserve the same units rather than clone them.

Proposed initial rules:
- Recruit commanders at friendly Citadels once recruitment is introduced. A commander can move one connected territory per turn; no long-distance path planning is needed initially.
- Selecting an army shows its composition and remaining movement. An empty or undefended region can be captured without running combat.
- Moving into opposition creates an encounter record; do not transfer ownership until the encounter is resolved. Lock affected armies/territory from conflicting actions.
- Player takes actions, resolves pending encounters and ends the turn. AI factions then act in deterministic order, pausing for any player-involved battle. Apply income/production exactly once at a documented round boundary and reset movement for the next turn. The current turn, active faction and pending encounters must survive save/reload.
- Later, support multiple commanders, splits/merges, recruitment, strategic production, longer journeys and army reinforcement. Keep rules shared between player and AI.

The initial strategic economy can use one Conquest-only resource ledger with simple per-turn income and costs. Exact currency names, conversion to tactical Carbon, building limits, recruitment prices and construction durations are open. Do not touch Mission Credits or standalone Fortress Defense balances.

## 4. Encounter classification

Battle type is from the player's perspective; use attacker/defender faction and the territory's actual military infrastructure, not simply the color of the tile.

| Situation | Result |
| --- | --- |
| Enter empty neutral or undefended hostile territory with no military infrastructure | Capture without battle |
| Opposing field armies meet in open/unfortified territory | Clash |
| Player attacks enemy territory containing military structures, including Fabricators | Offense |
| Enemy attacks a player territory containing military structures, including Fabricators | Defense |
| Enemy enters player-held open territory defended only by a field army | Clash |

An occupied settlement is a defended encounter even if its garrison is empty. Purchased but not yet deployed military structures count as intended infrastructure once construction has completed. Pending/unpaid construction does not count by default. For the first implementation, require a Citadel for a military settlement or establish one explicitly when it is founded, so existing Offense/Defense objectives have a valid target. This Citadel rule is a proposed default, not a finalized owner decision; if standalone Fabricators without a Citadel are allowed later, define a proper alternate victory objective before enabling them.

Resolve the actual attacking stack(s), defending stack(s), garrison and eligible structure inventory. Reuse the existing Clash/Offense/Defense objectives and deployment constraints; short Defense is not the wave-based Fortress Defense mode. Enemy-versus-enemy encounters may use auto-resolve later. Avoid duplicating the tactical battle engine.

## 5. Persistent territory bases — explicit owner requirement

### Strategic purchase versus tactical placement

The player builds/purchases structures from the Conquest territory screen. This creates a persistent, paid structure inventory for that territory; the strategic map need not show the exact building coordinates. The exact base layout is designed on the actual tactical map during deployment.

1. The player owns a territory and buys, for example, a Citadel, two Fabricators and three defense towers. Completed purchases become available to deploy; they are not an unlimited build budget.
2. An enemy attacks the territory. Conquest creates a Defense encounter and loads that territory's stable battlefield.
3. During the first deployment, show a structure roster with available counts, placement previews and the existing building definitions. The player places the purchased structures on their legal defending side/base area, arranging the base as desired. Use the current editor/deployment grid and footprint rules, not a separate base editor.
4. Confirm the deployment before starting combat. Save the layout as persistent territory state: stable instance ID, building definition ID, faction/owner, grid position (or canonical world XZ placement), supported orientation, and relevant persistent state. The Citadel and every purchased structure placed are tracked individually.
5. The real-time battle uses those exact structures. Surviving structures remain in their saved locations when the player returns to Conquest.
6. If a structure is destroyed in combat, mark that particular instance destroyed and remove it from the live territory inventory/layout on the strategic map. It must not reappear in the next battle for free. The player must buy/rebuild it again through Conquest if they want a replacement.
7. The next Defense at that territory loads the surviving layout automatically. Newly purchased/rebuilt structures can be positioned during deployment, using available counts. The original base does not need to be designed from scratch again.

Example: two Fabricators and three towers were placed. One Fabricator and two towers were destroyed. After the battle, the territory has one surviving Fabricator and one surviving tower in their original positions (plus the surviving Citadel if applicable). Buying a replacement tower grants a new instance, which may be placed in a legal location in the next deployment.

The same persistent layout is used when attacking an enemy settlement. AI-owned territories will need legal base layouts generated once or chosen from authored templates, saved with the same instance records, and reconciled through the same rules. Do not regenerate an enemy base or replace its losses for free on every attack.

### Deployment and placement rules

- Reuse building catalogue IDs, previews, grid snapping, footprint clearance, terrain relief, obstacle, water and structure overlap checks. Ensure Fabricators have usable exits and legal access; account for cliffs and heavy-unit clearance.
- The first deployment should allow positioning all unplaced paid structures. Show remaining counts per type; placing consumes one unplaced instance, and removing/repositioning an uncommitted placement returns that same instance.
- Existing survivors automatically appear in their saved positions. Proposed default: existing placed structures are locked during later deployment; do not allow free relocation, demolition refunds or repeated buying/placing of the same instance. Moving or selling established buildings is a separate future policy.
- A valid Citadel/objective is required before a fortified encounter starts. Decide whether other purchased structures may remain unplaced in reserve; proposed default is that they remain inventory but do not fire, produce or count as live structures until placed.
- Allow editing the layout before confirmation. Do not mutate the authored .tscn/.tres map asset; write campaign-instance layout data to the profile save. A deployment cancel before confirmation must not spend again or lose buildings.
- Save confirmed layouts once, with a clear pending encounter state. After combat starts, battle results rather than deployment editing govern losses. No unrestricted benchmark placement tools or free units/structures in Conquest.
- On reload, validate saved positions against the pinned terrain revision. Report invalid placements instead of silently moving or deleting paid structures. Exact persistent HP, repairs, husk persistence, capture of intact enemy buildings and relocation rules are open. For the first persistent layout pass, tracking destruction and location is mandatory; surviving HP may reset between encounters if explicitly chosen and documented.

## 6. Real-time territorial production

A defending territory with operational Fabricators can produce units during the battle. They must be the actual paid surviving structures, not extra spawned buildings. Initially, let the player choose a recipe and allow units to exit and automatically attack or use existing basic rally behavior. No complex worker economy or expanded manual tactical controls required initially.

Reuse FabricatorRecipes.tres, existing paid batch logic, release/clearance checks, the shared unit catalogue and combat simulation. A destroyed Fabricator stops production and its destruction persists. Existing short battle modes do not necessarily support this command production path today; inspect and integrate only what is needed for Conquest, rather than switching Defense to indefinite enemy waves.

Allocate a finite battle production budget from the Conquest resource ledger. Track spending, refunds if allowed, released units and survivors explicitly. Units produced and alive at battle end may return to the defending garrison under the proposed initial rule; units killed are lost. Unreleased/unfinished batches and unspent resource refunds require an explicit policy. Avoid strategic turn production and real-time production crediting the same batch twice.

## 7. Encounter and result persistence

Use one versioned encounter contract for both live combat and auto-resolve. Suggested data:
- Encounter ID, territory ID, attacker/defender faction and participating army/garrison IDs, roster snapshots, terrain/base revision, objective and allocated resources.
- Stable structure instance IDs passed into runtime structure health records, including preplaced defenses and Fabricators.
- Result: encounter ID, winner/objective outcome, surviving counts per original roster owner and produced-unit source, destroyed structure IDs, surviving building states, resource deltas and any retreat destination.

Apply the result atomically and exactly once to the strategic campaign. Remove destroyed structures, reconcile casualties, survivors and production, apply ownership/retreat rules, mark encounter resolved and resume the correct turn. Both resolution methods must respect the same inventory and ownership rules. Auto-resolve should eventually calculate structural losses as well as unit losses, never claim an entire intact fortress survived merely because no tactical scene was loaded.

Do not allow entering/leaving, reloading, retrying or replaying a result to duplicate money, units or buildings. Persist an unresolved encounter before launch; reserve inputs and keep an applied-result ID or equivalent transaction guard. Proposed early approach: if a live battle is interrupted, restore the same committed encounter snapshot on resume (no repeated payments or free redeployment). Decide later whether mid-battle saves or ironman rules are needed. No mid-battle save implementation in the first milestone.

A captured territory must not retain two conflicting owners. For now define and test a simple post-victory rule before enabling capture of occupied settlements: surviving infrastructure may be captured or removed according to a documented policy; surviving defenders may retreat or be eliminated. These policies remain open, but structure destruction never resurrects a paid instance.

## 8. Strategic AI

Start with a small deterministic, weighted rule set, not a learning model or a parallel per-unit simulation. AI reads territory adjacency/ownership, army ratings, resources and construction/production capacity and uses exactly the same validated strategic actions as the player.

- Expand into empty neutral territories; reinforce weak armies; attack weaker neighboring opposition if an estimate favors it.
- Recruit a commander when needed; produce units at owned Fabricators; build basic defenses at vulnerable borders.
- Avoid obviously unfavorable attacks or retreat when legal. Use stable tie breaks and a bounded number of actions per faction turn.
- For settlements, use a simple valid authored layout or deterministic template with legal placement, once per new structure; persist it.
- Tactical movement/targeting remains the existing autonomous simulation. More elaborate objectives, diplomacy, fog of war, scouting, supply lines and AI personality are later work.

## 9. Architecture and repository integration

Before any implementation, read root README.md, CodePreferences.md, endgoal.md, this document and applicable AGENTS.md. Inspect the live menu/navigation, profile persistence, tactical launch/result paths, deployment restrictions, building catalogue/health/destruction, terrain and Fabricator production code. Relevant documentation includes LEVELS/README.md, GAMEPLAY/DEPLOYMENT/README.md, GAMEPLAY/PRODUCTION/README.md, WORLD/BUILDINGS/README.md, WORLD/BUILDINGS/TOWER_IMPLEMENTATION_STANDARD.md, and UI/Editor/LevelEditor.md. Existing systems are authoritative; old notes may be stale.

Keep three independent layers:
- **World definition:** immutable terrain/template references, polygon shapes, adjacency and initial scenario settings.
- **Campaign state:** mutable ownership, turn/faction state, economy, armies, garrisons, persistent structure instances/layouts, pending encounter/result IDs. Save per profile using versioned data and the existing safe persistence conventions.
- **Tactical session:** temporary battle scene initialized from an encounter snapshot and returning a common result; no ownership mutation from render callbacks.

Suggested ownership (create only when implementing): strategic game rules under GAMEPLAY/CONQUEST/, profile persistence under SYSTEMS/, map/menu UI under UI/, and playable Conquest scenes under LEVELS/Conquest/. Keep the strategic state independent of the UI and Godot node lifetime. Use compact army counts, not one strategic node per soldier; only instantiate active tactical armies. No running tactical simulations across all territories, no parallel combat engine, no unnecessary autoloads.

## 10. Implementation milestones

| Phase | Scope |
| --- | --- |
| CONQUEST1 — Strategic foundation | Replace placeholder with a small interactive territory map, stable world definition, per-profile campaign state, ownership, commander selection, adjacent moves, captures, turn flow and pending encounter detection. |
| CONQUEST2 — Basic campaign rules and AI | Simple income, recruitment, garrison transfers, strategic production/construction data and bounded AI actions; basic auto-resolve with exactly-once results. |
| CONQUEST2.5 — Strategic world presentation | Full-screen 3D Vesper, orthographic camera, terrain-conforming ownership, strategic landmarks and contextual command HUD. |
| CONQUEST3 — Live Clash | Feed actual army rosters into the existing tactical battle, return survivors and resume the same campaign turn. |
| CONQUEST4 — Persistent settlement bases | Paid structure inventory, first Defense deployment placement, saved positions and stable instance IDs, replay layout, Offense/Defense integration and destroyed-structure reconciliation. |
| CONQUEST5 — Live Fabricator production | Real-time paid production from surviving territorial Fabricators, automatic combat/rally behavior and survivor/resource reconciliation. |
| CONQUEST6 — World expansion | Larger continental map, regional biomes, unique seeded procedural territory battlefields with persistent snapshots, territory specializations and optional authored overrides. |
| CONQUEST7 — Advanced strategy | Research, logistics, multiple AI factions, diplomacy and deeper strategic AI as approved. |

These phases are independently reviewable. Do not implement later phases without owner authorization. In particular, persistent base layout and live production are core long-term requirements but are not necessary to prove the initial strategic map.

## 11. CONQUEST1 — First Codex implementation brief

The foundation uses automatic New/Continue per profile and a cancellable pending encounter. Canceling withdraws the order before movement or ownership changes.

- Historical CONQUEST1 scope: replace the former Campaign → Conquest placeholder with an interactive strategic map using existing menu conventions. Updated destination is Profile → Conquest; return to Main. New/Continue and player setup are planned follow-ups to the existing automatic create/resume behavior.
- Create a small deterministic handcrafted prototype with about 12 connected irregular territories, a Blue player army, Red opposing army and neutral regions; include simple illustrative biome metadata and ownership colors.
- Add territory inspection, commander selection and roster summary, one-adjacent-territory movement per turn, clear movement feedback, capture of empty territory and End Turn.
- Add minimal phase state, save/reload and validation of IDs, adjacency, ownership, roster counts, legal moves and encounter uniqueness.
- Hostile movement creates a persistent pending encounter without premature ownership changes or casualties. Phase 1 does not pretend to have a complete battle resolver; visibly flag pending battles and provide a safe prototype reset/cancel-before-commit or documented stop point until CONQUEST2. No fake victories, lost troops or forced irreversible dead ends.
- Preserve the other game modes, level assets and profile data. Do not add strategic AI, tactical launch, building purchasing UI, base deployment, live production, procedural continents or research in phase 1.
- Keep future settlement/structure and terrain reference contracts in mind; do not create speculative empty systems.

Owner acceptance: enter Conquest from a selected profile, pan/zoom and select territories/army, capture an empty neighbor, reject non-adjacent or spent movement, end turn and restore movement, detect hostility without overwriting ownership, leave/reopen and recover state, and verify other modes are unchanged. For later persistent-base acceptance, place a paid base, destroy selected structures, return to the map, revisit the same terrain and confirm only surviving structures reappear at their original positions; rebuild a destroyed one only through an explicit new purchase. Repeat via auto-resolve and save/reload once those paths exist.

Follow CodePreferences: one focused commit, minimal source/diff review and one practical C# build if available, owner handles extended Godot/gameplay/FPS testing. Add the required devlog entry for actual implementation and report unverified checks.

## 12. CONQUEST2 — Initial strategic rules

Both factions start with 2,000 Credits and one Fabricator at their capital. The round boundary pays 200 Credits per capital and 100 per other owned territory, completes paid site orders and restores army movement. The same transition runs after Red's move or after resolving a Red attack. See the [strategy map guide](GAMEPLAY/CONQUEST/README.md) for production prices and the current casualty and capture rules.

Fabricators, garrisons and queued orders are territory-level campaign data. Tactical layouts, individual structure IDs and live battle sessions come in later phases. Conquest 1 saves carry forward existing map control, armies, turn and pending attacks.

## 13. CONQUEST2.5 — Strategic world presentation

Vesper now uses a deterministic miniature 3D landscape built from the existing territory outlines. Cached terrain surfaces drive both the rendered relief and picking. The HUD presents income, tactical options available at each selection, and the same campaign actions through contextual controls. The strategic camera is independent of battle cameras. World revision, gameplay data and save formats carry forward from CONQUEST2.

## 14. Open decisions for owner review

Initial map size, exact movement allowance, faction turn order details, strategic currency/Carbon conversion, construction timing, Citadel prerequisite, structure slot limits, relocation/selling, persistent HP/repairs, captured base ownership, retreat/casualty policies, battle interruption and unfinished production rules. The owner's persistent layout and permanent destroyed-structure losses are settled design requirements; the suggested defaults around them can be adjusted before implementation.

Strategic unit batches use the shared authored unit Credit price × existing batch size. Already paid orders retain their original payment.
