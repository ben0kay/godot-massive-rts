# End Goal — Godot Massive RTS

**Design direction updated 2026-11-29.** Campaign, Conquest and Skirmishes are the three primary player-facing modes. CAMPAIGN-MENU1 implements the new menu hierarchy.

## Vision

Build a 3D isometric Godot .NET strategy game where players compose and paint large armies, issue opening orders, and watch thousands of autonomous units fight. Readable silhouettes, clear faction colors, and smooth battles at scale are central to the experience. Variety of military scale should become a defining feature: enormous infantry battles, dedicated armored warfare, combined-arms encounters and rare super-heavy or experimental machines can all coexist without every battle needing the entire roster.

## Play modes

| Menu path | Core loop | Army and progression |
| --- | --- | --- |
| **Profile → Conquest** | Move army stacks on a territory map, capture regions, build fortresses, and resolve encounters. | Persistent armies and garrisons, recruitment, Credits, and research. |
| **Profile → Campaign** | Progress through authored Clash, Offense, and Defense battles. | Permanent owned army, banked Credits and persistent research across the full mission sequence; authored deployment allowances per mission. |
| **Profile → Skirmishes** | Jump into a standalone Clash, Offense, or Defense battle. Use **Instant Action** as the subtitle. | Level-authored baseline Credits with player-selected difficulty/budget, base stats, composition, deployment and opening orders. Fixed rosters are available for authored challenges. |
| **Profile → Fortress Defense** | Build and hold a base through progressive enemy waves. | In-match production and a Carbon economy. |

After profile selection, the main menu should show **Campaign**, **Conquest**, **Skirmishes**, then Options, Switch Profile, About and Exit. Campaign opens its Headquarters directly; there is no intermediate Campaign/Missions/Conquest selector. Fortress Defense remains playable and separate from short Defense. Its proposed secondary home is a clearly labelled entry within Skirmishes; confirm its final placement before removing the existing access. Preserve all existing saves and level identifiers.

## Long-term mode identity

- **Campaign (authored missions) — structured progression:** A curated sequence of increasingly difficult authored battles, with a permanent owned army, bankable Credits, and a persistent research tree for unit unlocks, stat improvements and abilities. Introduce new unit classes and more demanding opponents gradually. Give infantry, tanks, siege and aircraft their own moments to shine, rather than making each mission simply replace the previous tier.
- **Skirmishes / Instant Action — standalone warfare:** Preset scenarios or level-authored budgets, base unit stats and no persistent research/upgrades. Players can immediately choose the style and scale of battle they enjoy, without needing to unlock it through Missions.
- **Conquest — customizable strategic sandbox:** The complete strategic sandbox where the shared roster, territory control, recruitment, resource management, production, fortresses, research, logistics and real-time tactical warfare come together. The long-term ambition is the broadest and deepest experience, with strategic constraints making even unlocked high-tier units valuable rather than universally available. Strategic-map time model and exact scope remain open; do not assume a new continuous simulation of every territory is already approved.
- **Fortress Defense:** Retain the existing dedicated progressive-wave base-defense experience and in-match economy, distinct from short Defense encounters.

## Conquest

See [CONQUEST.md](CONQUEST.md) for the dedicated turn-based strategic campaign roadmap, persistent territory base placement, destruction and tactical production design. The owner intends turn-based strategic movement with real-time battles; detailed turn rules remain open. Players should configure a new conquest (difficulty, map/seed and other supported parameters) rather than follow a fixed mission sequence. Continue existing runs with their saved rules; do not silently regenerate or rebalance them. See CONQUEST.md for the setup contract.

1. Move army stacks between connected territories. Territories track ownership and fortress state. A fortress can hold a garrison.
2. Opposing forces meeting on a territory create a battle. The territory and who controls its fortress determine the objective from the player's perspective.
3. Choose **Auto-resolve** for a quick result or **Fight Battle** to deploy the army and watch the tactical simulation.
4. Return the result to the strategic map. Apply territory control, surviving forces and changes to the fortress once, then continue the campaign.

| Battle type | Encounter | Player objective |
| --- | --- | --- |
| **Clash** | Opposing armies meet on open territory. | Defeat the opposing field army. |
| **Offense** | The player's army attacks an enemy fortress. | Advance on and destroy the enemy Citadel, engaging defenders along the way. |
| **Defense** | An enemy army attacks the player's fortress. | Hold the player's Citadel against the assault in a short battle. |

**Auto-resolve** should compare the participating forces using unit strengths and relevant modifiers, such as research and a fortress advantage. A bounded amount of variation can keep results from feeling mechanical. Showing the likely outcome and casualty range before committing is a proposed UI.

**Fight Battle** uses the actual participating armies, with legal deployment areas and optional opening orders. An encounter can be as uneven as 20 Circle Infantry against 5,000 Square Infantry. Show the odds and let the player choose between fighting and quickly resolving the encounter. An overwhelming defeat can be resolved without loading the tactical map or running live combat. Campaign research modifies the faction's eligible units across Clash, Offense, and Defense. Both resolution paths should produce the same result format so the map can handle them consistently.

Recruitment adds units to the faction's forces for assignment to armies or garrisons. The campaign tracks ownership, locations, and research using stable unit IDs from the shared catalogue. Carrying casualties forward into the army stack is proposed. The final casualty, replenishment, and retreat rules remain open.

### Long-term strategic diversity

Territory geography and infrastructure could influence which armies are practical to field. For example, industrial regions could support vehicle production, dense woodland could favor infantry defense, mountain regions could offer natural defensive advantages, Carbon-rich plains could support resource income, airbases could enable aircraft production, research complexes could improve technology, and heavy manufacturing regions could enable super-heavy production. These are potential strategic territory roles, not finalized economy rules.

Unlocking an advanced unit should not automatically make it cheap or easy to mass-produce. Recruitment cost, production capacity/time, available infrastructure, terrain access and potentially logistics can all influence army composition. Cheap infantry should remain useful for garrisons, screening, occupation, confined terrain and support; expensive heavy vehicles should feel like valuable assets. Exact supply, manufacturing and economic requirements remain design decisions.

## Campaign — authored missions

See [MISSIONS.md](MISSIONS.md) for the authoritative persistent army campaign design and staged implementation roadmap. A single fixed, story-driven progression mixes authored Clash, Offense, Defense and mission-specific objectives/events. The author controls map, enemies, objectives and difficulty; no global player-selectable purchase budget or automatic scaling in Campaign. Owning troops and deploying them are separate: many missions have authored deployment rules appropriate to the enemy faction, composition and objective. Planned modes are unrestricted owned army, limited troop count, limited Battle Rating and specific roster; independent unit ID, tag and tier exclusions can be combined with them. Unrestricted large battles remain available. See the Campaign deployment contract in MISSIONS.md.

1. Start at Headquarters with the profile's permanent roster, banked Credits and purchased research. The existing 500-Credit/no-soldier start remains the baseline pending a tutorial decision.
2. Spend the same Credits on permanently owned recruits, research that unlocks new units, upgrades to existing units, or ability unlocks/improvements. Save unused Credits for later.
3. Preview the authored terrain, enemy forces and objective, then choose and deploy eligible owned troops within the mission's authored allowance and legal Blue areas. Uncommitted troops remain owned; deployment does not spend Credits. Mission-provided scenario assets are distinct from the permanent army.
4. Fight through the shared tactical simulation. Restore all purchased troops after any result; no permanent casualties or replenishment tax.
5. Earn first-clear victory Credits (with optional incremental best-survival rewards), unlock the next mission and return to Headquarters. Keep Credits, recruitment and research across all missions.

Grow the permanent army across the Campaign while varying deployed scale: small curated operations, capped battles and unrestricted mass offensives can coexist. Use terrain, objectives, counters and new technologies as well as army size. Campaign is the mode; missions are its individual operations. Keep authored Red formations and story under owner control. Research definitions may be shared with Conquest later; balances, ownership and purchased IDs remain independent. Skirmishes never inherit this persistent progression.

## Standalone Skirmishes

Skirmishes reuse the short battle types and battlefield tools. Each authored scenario supplies a baseline Credit budget, terrain, defenses, legal deployment area and objective. Planned player-facing difficulty choices adjust only the temporary Blue budget initially (see [SKIRMISHES.md](SKIRMISHES.md)); fixed-roster maps retain their current behavior. Players can replay it with a different army composition, formation or opening order. Skirmish purchases use authored unit Credit prices and expire when leaving the battle. Fixed-roster authoring currently exists; the owner is considering moving fixed-roster scenarios to a separate Daily Challenge mode. This is an open future choice, not authorization to remove existing functionality. Start with about **30 Clash skirmishes** of increasing difficulty. Persistent purchases and upgrades belong to Campaign.

### Warfare categories and map selection

Retain **Clash, Offense and Defense** as the battle objective types. Add an optional second dimension for the style of warfare: scenario tags, filters or curated collections within the Skirmish selection screen. For example, an Armored Clash and an Armored Offense can both exist without adding new battle engines. Similar tags may help organize Missions. The author can define an allowed roster, tier range and/or fixed armies independently of the descriptive tag. Tier ranges below are illustrative, not global restrictions.

| Warfare style | Suggested roster | Suitable geography and experience |
| --- | --- | --- |
| Infantry Warfare | Tiers 1–2 | Dense forests, trenches, marshes, narrow bridges and smaller clearings; hundreds or thousands of infantry with limited heavy access. |
| Armored / Tank Warfare | Tiers 3–6 | Broad open plains, gentle slopes, wide valleys and crossings sized for vehicle footprints; large-scale tank battles with optional artillery/support. |
| Siege Warfare | Tiers 3–6 plus defenses | Fortresses, shield generators, artillery, siege rams, defended chokepoints and wide assault approaches. |
| Air Warfare | Aircraft and optional AA/support | Spacious air combat areas, bomber objectives and air-defense coverage. |
| Combined Arms | All appropriate tiers | Varied open ground, wooded flanks, elevated firing positions and multiple routes; infantry, armor, aircraft and support working together. |
| Experimental Warfare | Tiers 5–8 (future) | Large open maps with broad turning/approach space for rare colossal vehicles, walkers or capital aircraft. |

Examples: Armored Plains (Clash), Iron Fortress (Offense) or a narrow woodland infantry Defense. A later generator extension could offer warfare-oriented layouts and scenery presets, retaining fully editable maps and the existing terrain/obstacle pipeline. Do not force every map to be traversable by every tier: authored scenarios should have routes appropriate to their eligible rosters and objectives. Preserve independent placement, preview, save/load and existing level IDs.

## Unit tier philosophy — scale, specialization and balance

Tier should primarily describe **physical scale and weight class**, not a linear technology ladder where a higher-tier unit automatically replaces every lower-tier unit. Current units and their authored tiers remain authoritative; the table expresses a long-term direction for new roster additions, not a rebalance of existing units.

| Tier | Illustrative class |
| --- | --- |
| 1 | Basic infantry |
| 2 | Specialist infantry |
| 3 | Light vehicles and light tanks |
| 4 | Medium / semi-light tanks and vehicles (current Tank is Tier 4) |
| 5 | Standard main battle tanks and heavy vehicles |
| 6 | Super-heavy assault tanks |
| 7 | Experimental war machines |
| 8 | Colossal experimental units |

The owner envisions two or more smaller Tier 3 tank designs, the existing Tier 4 tank as a medium stepping stone, a Tier 5 main battle tank as the conventional standard, and larger Tier 6 assault designs. Future tank variants should have distinctly recognizable top-down silhouettes, hull profiles, tracks/wheel configurations and weapon layouts, not merely scaled copies of the same model. Maintain the shared faction visual language and readable low-poly style.

### Keep smaller units meaningful

- Higher tiers can have much higher per-unit health and damage, but should also have proportionately higher cost and production requirements, reduced mobility/turning, and narrower terrain access. Balance for equivalent army investment and mission goals, not individual duel parity.
- Small cheap units can fill space, screen expensive units, occupy/defend territory, flank, and use dense forest, narrow crossings and marshy approaches that restrict heavy vehicles. Reuse existing footprint-aware navigation and terrain rules rather than inventing special paths for every unit.
- Dedicated lower-tier specialists (e.g. anti-armor infantry) could threaten expensive armor when used correctly. Strong heavy shells may be inefficient against scattered low-health targets; avoid making every high-tier weapon equally good at every role. Specific damage modifiers, prices, HP, range, splash and production times remain to be tested.
- Not every unit must be viable in every scenario. Dedicated tank battles may exclude basic infantry, while infantry-focused scenarios may exclude tanks entirely. Conquest should reward combined arms and strategic economy rather than universally maximizing tier.
- Keep the spectacle: a battle of 20,000 small infantry, one of 300 tanks, or two massive experimental machines supported by thousands of smaller units are illustrative experiences, not promised performance targets.

All of the above is long-term design direction. Do not implement new modes, balance changes, technology tiers or terrain mechanics from this document alone. Use separate approved milestones, the shared catalogue and combat simulation, and measured owner validation.

## Fortress Defense

Fortress Defense is the longer progressive-wave mode. The player defends a Citadel, builds defenses and production, and manages the in-match economy as waves escalate. The map can be hand authored with terrain, Carbon deposits, enemy approaches and starting structures. Short **Defense** battles share combat systems with Fortress Defense and use their own short encounter rules.

## Fortress Defense group orders

These tactical controls apply to Fortress Defense. Campaign map movement operates on whole army stacks.

### Example: select 3,000 soldiers

1. The player **click-drags a selection rectangle** around 3,000 troops.
2. On release, the selection is known and displayed (for example, a selected-unit count).
3. The player **right-clicks a destination**.
4. The order is **acknowledged immediately**, but individual soldiers **do not all need to calculate or adopt their new movement behavior in that same frame**.
5. A bounded amount of necessary per-soldier work is processed across subsequent simulation ticks/frames; troops begin responding progressively.
6. They move using the existing shared movement/separation systems and **fight enemies they encounter**.
7. After local combat, they can continue toward the ordered destination, subject to whatever simple Move/Attack Move semantics are chosen later.

### The owner's explicit preference

**Smooth performance is more important than instant group response.** For a 3,000-unit command, it is acceptable if fully distributing/processing the command takes **roughly several seconds (three seconds was given as an acceptable example)**.

The owner's illustration was **10 soldiers processed in one frame, then 10 more the next**, and so forth. This is a concept for staggering work, **not a required batch size**. For perspective, at 60 rendered FPS, 10 per frame takes five seconds for 3,000 soldiers; at a 30 Hz simulation rate, 10 per simulation tick takes ten seconds. A measured configurable work/time budget is more useful than hard-coding either rule or guaranteeing a particular completion time.

**Important distinction:** accepting a command, assigning a shared group destination, performing costly per-unit routing/formation work, and executing normal movement are different operations. A single shared order can be cheap to record immediately. Only work that genuinely costs time needs spreading out. Soldiers still require their normal ongoing movement/combat simulation; staggering a command is **not** permission to freeze ordinary correctness-critical simulation for most of the army.

### Proposed technical guardrails

- Represent orders with **compact shared/group data** where feasible: destination, order/version, selected IDs or membership, optional formation offsets.
- Prefer **one shared destination/path/waypoint field** where appropriate over 3,000 independent pathfinding requests. Do not assume each soldier needs a separate new target calculation.
- Use a **bounded queue or scheduler** for expensive order expansion, navigation refreshes and formation placement. Make budgets configurable and measure actual cost.
- An individual soldier can temporarily continue its previous valid behavior until the newer order reaches it.
- **New commands supersede stale queued work**. Reset, death, despawn, mode changes and canceled orders must invalidate relevant work safely.
- Keep a distinct **strategic movement goal/order** and **transient combat target**. Enemy pursuit must not permanently erase the destination. Reacquisition and resumption should be predictable.
- Start with basic **Move** behavior that permits automatic combat along the way. Separate **Attack Move**, stance or pursuit rules are possible later, not settled requirements.
- Selection rectangle checks can be throttled during dragging; avoid wasteful every-frame UI scans. Final selection must be accurate enough for the chosen visual behavior.
- No individual `Node3D`, `NavigationAgent3D`, physics body, `Timer`, script tick or independent A* search per soldier.
- Keep the simple 3D `XZ` movement plane and camera/world-selection mapping coherent; preserve room for future terrain height.

**User experience target:** thousands of soldiers feel collectively responsive without a single giant CPU spike when the player issues an order. Not every soldier needs to turn on exactly the same frame.

## Shared simulation and performance

- Share the unit catalogue, fixed-step battle simulation, damage rules, projectiles, terrain and obstacle queries, placement UI and batched rendering across applicable modes. Keep the strategic map, skirmish setup, and progressive wave systems scoped to their own modes.
- Represent soldiers and aircraft with compact data and batched visuals. Use separate air and ground spatial indexes and explicit target eligibility.
- Budget targeting, pathfinding, and separation. Route around obstacles with shared or staggered work where practical. Keep terrain height authoritative for movement and combat.
- Maintain Benchmark as an independent stress-test harness. Measure like-for-like battles with consistent counts, rosters, seeds, and camera settings before making performance claims.
- Preserve authored levels and stable save IDs when evolving the menu and campaign structure.

## Suggested first Conquest prototype

Use a small connected territory map with a player army, an opposing army, and one fortress. Prove that the player can enter an open-territory Clash, assault the fortress, and later defend it in a short Defense battle. Verify that both Auto-resolve and Fight Battle update the map correctly. Expand recruitment, research, map size, and AI as the loop earns them.

Open decisions include turn-based versus timed map movement, casualty persistence and replenishment, fortress construction costs, and the amount of variation in auto-resolve. See [CodePreferences.md](CodePreferences.md) for implementation and validation conventions.
