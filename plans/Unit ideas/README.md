# Unit ideas — future roster additions

**Date:** 2026-12-03 · **Status:** Brainstorming / proposals only. No implementation, balancing, new mechanics or unlocks authorized by this document.

**Design principle:** Tier describes physical scale and weight, not an automatic technology or power ladder. Create distinct roles and counters; small units should remain worthwhile against costly heavy units. Prefer reusable catalogue, combat and visual systems. See the [Unit Creation Standard](../../GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md), [unit guide](../../GAMEPLAY/UNITS/README.md), [end goal](../../endgoal.md) and [navigation roadmap](../Navigation/NAV-AND-NATURAL-TERRAIN-ROADMAP.md).


**Walker foundation update (2026-12-03):** See the [revised locomotion and walker roadmap](../Navigation/LOCOMOTION-AND-WALKER-FOUNDATION-ROADMAP.md). Elevated walkers may author a static pass-over tier cap; eligible smaller units and the walker mutually ignore crowd separation without dynamic height or slope checks. Existing terrain access and combat remain independent. This is a proposal, not unit implementation authorization.

## Walkers and heavy machines

### 1. Strider — Mountain Assault Walker (Tier 5)

- Tall, narrow four-legged mechanical walker with articulated legs and an elevated cannon; roughly three times the height of the standard Tank as an initial visual concept.
- Medium-long range, high HP but relatively light armor. Designed to excel on mountainous terrain while remaining vulnerable to conventional tanks on open plains.
- Proposed maximum slope: 45°, compared with Tank 30° and Tank Destroyer 25°. Use the existing slope profiles; retain footprint-aware cliff, bridge and obstacle restrictions. A higher slope limit is not permission to traverse impassable cliffs.
- First version: shared, inexpensive procedural leg animation rather than per-unit inverse kinematics; evaluate the tall hitbox, muzzle position, separation and slope visual grounding. No dedicated pathfinder.
- Estimated implementation complexity: medium. Owner's steep-terrain walker idea is a priority candidate.

### 2. Behemoth — Heavy Siege Walker (Tier 6)

Gigantic six-legged machine, heavy central cannon and two smaller defensive guns. Slow siege platform capable of traversing rougher terrain than heavy tanks. Distinguish its silhouette from Strider. Reuse independent mounts where supported; inspect actual multi-weapon scheduler before promising secondary guns. Complexity depends on mount/animation integration.

### 3. Mantis — Light Combat Walker (Tier 3)

Fast two-legged machine with reverse-jointed legs and twin autocannons. Alternative to Light Tank: lighter armor, stronger terrain mobility and slope traversal. Reuse alternating or independent weapons where applicable; shared leg animation. Estimated complexity: medium.

### 4. Titan — Heavy Melee Walker (Tier 6)

Enormous upright mechanical soldier with hydraulic fists, crushing melee and powerful area strikes. Vulnerable to concentrated ranged fire while closing. Reuse cleave or existing periodic shockwave mechanics; no automatic new ground deformation or physics. Estimated complexity: medium.

## Lower-tier specialist infantry

### 5. Lancer — Anti-Tank Infantry (Tier 1)

Cheap, weak and fragile infantry with a disproportionately large anti-armor weapon, fairly short range and low base damage. Poor against ordinary infantry, but dangerous to tanks in large numbers, especially when screened by other infantry or positioned in woodland. Reuse the shared target-tag bonus from Tank Destroyer and Jackal; the bonus requires the Tank tag, not every vehicle. A tag bonus alone does not impose a target restriction or priority.

Provisional starting stats from the discussion:

| Attribute | Proposed value |
| --- | ---: |
| Tier | 1 |
| Health | 30 |
| Speed | 3.5 |
| Range | 9 |
| Damage | 10 |
| Attack interval | 2.5 seconds |
| Damage type | Kinetic |
| Bonus against tanks | +200% (3× total) |
| Maximum slope | 50° |
| Credit price | 15 |

Ordinary hit: 10 damage / 4 DPS; Tank hit: 30 damage / 12 DPS, before mitigation or situational modifiers. Exact weapon appearance, projectile, target categories, Battle Rating, price and balance remain open. Estimated complexity: low. Priority candidate.

### 6. Guardian — Defensive Infantry (Tier 1)

High health for its tier, slow movement and very low damage. Cheap frontline screen protecting Lancers and ranged specialists. Visually readable shield-bearing robot. Prefer existing defense/health paths; shield artwork need not grant a new shield mechanic. Estimated complexity: low.

### 7. Venom — Corrosive Infantry (Tier 1.5)

Fragile, relatively slow infantry with a short-range corrosive weapon. Intended to be effective against heavily armored opponents; tune against the live damage/resistance matrix. Visually distinctive canisters and compact weapon; reuse existing projectile/impact providers. Estimated complexity: low if existing damage mechanics suffice.

### 8. Grenadier (Tier 1.5)

Cheap miniature indirect-fire infantry with small splash damage, effective against tightly packed formations. Reuse existing indirect projectile and area damage rules with a compact launcher. Vulnerable to close-range rushes. Estimated complexity: low.

## Unconventional vehicles and heavy units

### 9. Mirage — Hover Assault Vehicle (Tier 3.5)

Fast angular hovering energy-cannon vehicle. Eventual role: crossing marshland and shallow water without normal ground movement penalties. The initial visual hover can be cosmetic; actual water/marsh traversal requires separately approved movement/occupancy changes. Do not bypass navigation through mesh appearance. Estimated complexity: high for full concept.

### 10. Earthshaker — Super-heavy Artillery (Tier 6)

Huge mobile long-range artillery platform, lengthy reload and devastating splash, almost defenseless at close range. Reuse indirect fire, minimum range and area damage where possible. Distinct massive cannon silhouette. Estimated complexity: low for initial shared-system implementation.

### 11. Tempest — Electrical Assault Vehicle (Tier 4)

Short-range armored vehicle with twin electrical coils, specialized against mechanical enemies. First version uses existing Electrical damage and supported tags/resistances. Chain damage is a possible later mechanic, not a currently guaranteed feature or approved implementation.

### 12. Hydra — Rocket Barrage Carrier (Tier 4)

Six-wheeled missile platform firing a rapid series of rockets followed by a prolonged reload. Strong opening barrage with vulnerability during reload. Use shared magazine/burst infrastructure if present and supported at implementation time; otherwise separate approval for missing mechanics. Reuse rockets and shared VFX.

### 13. Aegis — Heavy Shield Platform (Tier 5)

Large slow armored support vehicle with a powerful shield generator protecting armored columns. Not primarily a damage dealer. Reuse Mobile Generator shield infrastructure, bounded recipient queries and shared shell visuals; tune coverage, capacity and regeneration separately. Estimated complexity: low for existing shield behavior.

## Aircraft

Aircraft tiers are intentionally open until physical scale and balance are established. Preserve separate ground and air simulation paths.

### 14. Hornet — Attack Gunship

Slow twin-fan or VTOL-style aircraft specializing in sustained ground fire against infantry. Hover and continuous fire may require separate flight/attack changes; reuse existing aircraft systems wherever possible.

### 15. Talon — Anti-Armor Strike Fighter

Fast angular ground-attack aircraft performing attack runs with high-damage anti-armor weapons and a tank damage bonus, less effective against infantry. Verify that the live air-to-ground damage path supports the intended tag bonus; do not assume ground-unit authoring automatically applies to aircraft.

### 16. Wasp — Swarm Drone

Extremely small, cheap and fragile flying combat drone. Individually insignificant but intended to be useful in swarms of hundreds. Keep flight, projectiles and visuals batched and bounded; no per-drone processing nodes or lights. Choose actual target eligibility before implementation.

### 17. Overlord — Aerial Battleship

Enormous slow-moving flying fortress with multiple independently targeting weapons; aerial equivalent of Dreadnaught. Separate future architecture review for multi-weapon aircraft, targeting, hitbox, crash and LOD. Estimated complexity: high.

## Suggested implementation order (not authorized)

| Candidate | Tier | Estimated complexity |
| --- | ---: | --- |
| Lancer | 1 | Low |
| Guardian | 1 | Low |
| Grenadier | 1.5 | Low |
| Venom | 1.5 | Low |
| Earthshaker | 6 | Low |
| Aegis | 5 | Low |
| Strider | 5 | Medium |
| Mantis | 3 | Medium |
| Titan | 6 | Medium |
| Mirage | 3.5 | High |
| Overlord | TBD, heavy air | High |

Remaining candidates (Behemoth, Tempest, Hydra, Hornet, Talon and Wasp) need additional scoping; no fixed complexity estimates were agreed. Prioritize Lancer for a small, reusable combat addition and Strider for the distinctive mountain-warfare role. A mountain army combining Striders, Mantises, Lancers and ordinary infantry should offer a different tactical option from tank-heavy open-plains armies. Test equivalent investment, terrain access and unit counters rather than duel parity alone.

## Shared implementation guardrails

- New units need explicit tags, stable IDs, authored physical tier and footprint, ground slope limit where applicable, target eligibility, rating and positive Credit price, according to the Unit Creation Standard.
- Reuse shared mesh/material paths, LOD0/1/2, strategic symbols, preview/placement, accepted attack feedback and cosmetic budgets. Avoid per-unit nodes, timers, lights, pathfinding, expensive leg IK and new unbounded scans.
- Preserve the current movement optimization work; treat advanced walking, hovering, chaining, unsupported weapon behaviors and flight changes as separately scoped proposals.
- No changes to existing roster balance, economy, recruitment or production availability without owner approval. All suggested numbers and difficulty estimates are provisional; confirm with current source and owner tests.
