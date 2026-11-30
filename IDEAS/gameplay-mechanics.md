# Gameplay mechanics

Combat rules, movement, terrain interactions, and new ways to play.

## Ice terrain

- **Proposal** — Frozen lakes and icy ground can be traversable, but reduce ground-unit traction: slower acceleration/braking and less effective turning, especially for heavy vehicles. Solid ice is a distinct surface from ordinary impassable water.
- **Goal** — Give frozen battlefields meaningful maneuvering challenges rather than a purely cosmetic snow biome.
- **Notes** — Author a surface mask through existing terrain/paint tooling and sample the compiled surface type during movement. Apply configurable movement modifiers without changing base stats or duplicating navigation. Keep air units unaffected. Thin ice breaking, sliding damage and different weight limits are separate future possibilities, not required. Use restrained blue-gray/white surface shading; no per-unit physics bodies or continuous ice simulation.

## Volcanic terrain and lava damage

- **Proposal** — Volcanic wastelands feature dark basalt, lava flows and hazardous hot ground. Units on passable lava or designated hot-ground tiles take periodic damage while exposed; leaving the hazard stops damage. Deep lava rivers may instead be impassable, with bridges or safe crossings.
- **Goal** — Create hostile landscapes and force meaningful route choices without making every volcanic map inaccessible.
- **Notes** — Distinguish impassable lava from traversable damage zones in authored surface data; do not silently turn ordinary water into a damage source. Use a configurable hazard damage rate and bounded fixed-step damage cadence, shared damage/death feedback and compact terrain lookup. Aircraft at normal flight altitude are unaffected. Decide shield interaction, structure placement, damage rates and path cost/avoidance during implementation. Visual lava glow/flow can use shared materials and restrained emissive effects; no per-tile nodes, real lights or per-frame hazard scans.

## Marshland

**Status:** Source implemented; current editor documentation specifies 15% slowdown for Tier 1, 25% Tier 2 and 40% Tier 3+, with stronger-of-forest/marsh overlap and no aircraft penalty. Original proposal below is retained for context; do not reimplement.

- **Proposal** — Shallow marshes, bogs and muddy ground remain passable but reduce ground movement speed, with stronger penalties for heavier tiers. Light infantry retains a relative mobility advantage. Deep water remains blocked under the existing water rules.
- **Goal** — Make terrain influence army composition and approach routes, especially for large siege vehicles.
- **Notes** — Use a paintable/generated marsh surface mask, configurable speed multipliers by mass/tier, and the existing movement pipeline (combine carefully with slope/forest modifiers). If routing supports weighted terrain, penalize marsh traversal without treating every marsh as a wall. No airborne movement penalty, per-soldier physics queries or new pathfinding engine. Visuals: muddy, subdued wet ground with scattered pools and optional reeds; cosmetic plants should be batched. Exact tuning and stacking rules remain open.

See [procedural map generation](level-editor.md#procedural-map-generator) for biome integration. Unimplemented terrain mechanics are independent proposals, not prerequisites for the generator.


## Additional terrain and combat mechanics

### Fragile ice
- **Proposal** — Light infantry cross intact thin ice; heavy units gradually fracture it. Decide whether failure slows, damages or blocks movement and how stranded units escape. Treat as a later extension of ice traction; avoid global route invalidation and dynamic physics.
- **Goal** — Make troop weight matter at crossings.

### Shallow water and fords
- **Proposal** — Paint or place traversable shallow water with a movement penalty, distinct from existing impassable water. Aircraft unaffected. Preserve bridge width rules and use existing terrain masks. Visual bank options belong in [visual updates](visual-updates.md).
- **Goal** — Add more flexible river crossings without requiring a bridge everywhere.

### Deep sand and corrosive ground
- **Proposal** — Deep sand slows heavy ground units more than light infantry. Chemical spill terrain damages exposed ground units using the same bounded hazard mechanism proposed for lava. Keep these separate surface types; no new per-unit physics.
- **Goal** — Differentiate desert and industrial battlefields.

### High-ground advantage
- **Source implemented, awaiting owner validation** — Eligible ground attacks ramp to 10% less damage uphill and 5% more downhill. Tiered and organic terrain use sampled heights. A separate elevation-based range advantage remains a proposal.

### Destructible crossings and dams
- **Proposal** — Destroyable bridges can cut a route; a dam may release water into a predefined area. Start with bounded local navigation invalidation and safe handling of units already on affected ground; no fluid simulation. Defer until reliable rerouting/stranding behavior is proven.
- **Goal** — Allow changing battlefield geography and secondary objectives.

### Disruption and supply effects
- **Proposal** — Author or emit timed fields that suppress shield regeneration or selected special abilities; supply depots could reduce friendly attack cooldowns. Define stacking and eligibility; use compact status state and existing bounded spatial queries. See [Disruption Tower](structures-and-defenses.md#disruption-tower).
- **Goal** — Encourage combined arms and tactical support positioning.

### Environmental bombardment
- **Proposal** — Mark an area that receives periodic telegraphed explosions or other hazards during a battle. Use existing projectile/splash/effect budgets and deterministic scenario timings.
- **Goal** — Make dangerous approaches and timed events possible without scripted per-unit work.
- **Mission priority (proposal):** Paint or select a zone with authored start/end times, strike cadence, optional warning and intensity. Use a bounded seeded sequence of off-map artillery impacts, independent of living artillery units; neutral damage to either faction is a proposed default. Reuse existing artillery flight/impact, damage and effect pools. No per-unit scripting.

### Passive environmental hazards and modifiers
- **Proposal** — Toxic gas pockets gradually damage exposed infantry (heavy armor may have reduced vulnerability); battlefield fires damage units crossing burning areas. Reuse shared timed area damage and damage-type resistance rules.
- **Proposal** — Heavy fog reduces detection range; heavy rain slows ground movement; electrical storms produce occasional localized electric damage; wind adds slight artillery dispersion; sandstorms reduce ranged effectiveness; electromagnetic interference weakens shields; rolling smoke clouds temporarily obstruct direct LOS. Keep these optional level settings with bounded updates and no new player controls.
- **Notes** — Keep modifiers data-driven, define overlap/stacking rules before coding, and retain unchanged defaults for existing maps. Concealed faction-owned mines belong in [structures and defenses](structures-and-defenses.md#concealed-proximity-mines-mine1).

### Future geothermal and trench refinements
- **Status** — GEO1 and TRENCH1 are source implemented. Keep neutral tier-scaled launch, bounded eruption updates, terrain-based trench access and concealment as existing foundations. Further balance or access changes require owner approval; inspect live behavior before editing.

## Commander death morale and routing

- **Status — Source implemented in tactical battles and combat Benchmark.** A commander death triggers a single seeded check of allied ground units within 14.4 world units. Compare live ground and air BattleRating against the strongest opposing faction after the death. Enemy strength excludes fleeing troops.
- Initial chances for Tier 1 / Tier 4 are 1% / 0.25% when ahead, 3% / 1% when tied, and 5% / 2% when behind. Intermediate tiers interpolate. Higher tiers use the Tier 4 rate.
- Routed units stop fighting and are removed from targeting and crowd separation. They run at base maximum speed toward their side's map edge, respecting the deployment axis and flipped sides. They use the existing route budget and retry alternate exits when blocked. After exhausting the alternates they withdraw without counting as casualties.
- A small amber exclamation mark identifies fleeing units. Resolve morale only on deaths and update retreat movement only for routed units.

## Kill-based unit veterancy

- **Status — Source implemented for ground units in tactical battles and combat Benchmark.** Tier 1 ranks 1–10 require 5, 25, 35, 45, 55, 65, 75, 85, 95, and 100 confirmed enemy ground-unit kills. Each size tier above Tier 1 adds 50% to the base threshold, rounded up. Each rank adds 3% damage, capped at 30%. Rank is battle-local.
- Credit kills through the shared damage path, including delayed ground projectiles and splash. Ranks 1–5 show stacked chevrons, and ranks 6–10 show one to five stars. Promotions briefly glow. The overlay uses one draw node and caps screen markers.

## Dense forest concealment and melee-only combat

- **Status — Source implemented.** Dense Forest uses four clustered trees per paint cell. Outside units cannot acquire concealed ground occupants. Melee works inside and ranged weapons cannot fire from inside. Existing projectile impacts and area damage can still hit occupants.
- Dense forest is an impassable navigation and deployment obstacle for Tier 4+ ground units. Lighter units retain ordinary forest movement penalties. Blue occupants use 70% dithered coverage and other factions use 20%. Aircraft keep their existing flight clearance.

## Opt-in directional damage for heavy units

- **Proposal** — Selected Tier 4+ units can have a vulnerable rear, taking increased damage from rear impacts. This is a per-unit opt-in definition setting, disabled by default; a Tank may opt in while another Tier 4 unit remains unaffected. No blanket tier-based armor change.
- Expose editable rear angle and damage multiplier; front and side retain ordinary damage unless separately approved. Classify impact relative to hull facing, not independent turret rotation, using a horizontal dot product and actual incoming direction/source. Integrate into shared damage resolution, preserving existing shield behavior and damage matrix; define splash/beam/unknown-direction handling before implementation. Avoid extra physics queries. Exact tuning remains open.

## Army doctrines

- **Status — Proposal.** Let the player configure how the army fights before starting, with optional per-group or per-unit-type assignments. Unordered troops remain autonomous; doctrines complement, rather than replace, existing opening orders and targeting priorities.
- Example controls: Defensive / Balanced / Aggressive stance; Nearest / Weakest / Strongest or heavy targets / Structures preference; a cohesion slider from independent movement to staying together; optional low-health retreat and protection of nearby support units.
- **Goal** — Design the army's behavior as well as its composition, without having to micro individual units.
- **Notes** — Honor target eligibility, existing morale/retreat mechanics and mode restrictions. Reuse shared group orders and acquisition scheduling; avoid constant expensive formation rebuilding or additional unbounded searches. Exact behavior, thresholds and doctrine precedence remain open.

## Player-authored conditional battle orders

- **Status — Proposal.** Extend the existing opening-order and scenario-event concepts with player-defined conditions and automatic group responses, rather than duplicating authored scenario events. See [scenario events and objectives](maps-and-modes.md#scenario-events-and-objectives) for existing related proposals.

| Example trigger | Automatic response |
| --- | --- |
| Enemy approaches within 30 world units | Advance infantry. |
| 30 simulation seconds elapse | Release cavalry. |
| Enemy shield dome collapses | Launch offensive. |
| Army health drops below 25% | Retreat. |
| Enemy artillery is destroyed | Advance main army. |
| Friendly Citadel comes under attack | Return to defend. |
| Enemy frontline breaks | Release reserves. |

- Example plan: hold cavalry behind infantry until the armies engage, then automatically order a flank.
- **Notes** — Prefer bounded group/army-level conditions, staggered checks and one-shot triggers; reuse existing order and reinforcement systems. Clarify repeat behavior, priority, group membership and definitions of events such as a broken frontline before implementation. Example numbers are provisional.

## Limited commander abilities

- **Status — Proposal for player-facing battles.** Existing Rally Commander pulses and editor-only test support abilities are foundations, not evidence that these player-facing abilities are implemented.
- **Goal** — Keep the commander engaged through occasional meaningful intervention while troops fight autonomously.

| Ability | Suggested effect | Illustrative availability |
| --- | --- | --- |
| Rally | Temporarily boost nearby allies. | 60s cooldown |
| Full Offensive | Temporarily increase army aggression. | 90s cooldown |
| Emergency Protection | Temporarily strengthen allied shields. | 120s cooldown |
| Release Reserves | Deploy the previously assigned reserve force. | Single use |

- Reuse existing buff, shield, reinforcement and command systems. Define mode availability, targeting, duration, stacking, ability unlocks and medal eligibility separately. Cooldowns are examples, not approved balance changes.

## Autonomous combined-arms synergies

- **Status — Proposal.** Prefer complementary unit behavior and natural counters over artificial bonuses merely for mixing unit types.

| Combination | Example synergy |
| --- | --- |
| Square + Triangle | Strong infantry screens ranged infantry. |
| Pikeman + Marksman | Anti-cavalry screen protects long-range shooters. |
| Hexagon + Shield Generator | Protected heavy assault force. |
| Cavalry + Rally Commander | Supported offensive charge. |
| Light Tank + Tank | Mobile screening and heavy fire support. |
| Infantry + Artillery | Infantry delays enemies within bombardment range. |

- Some combinations already benefit from existing combat, shield and rally mechanics; proposed refinements are smarter autonomous positioning, protection and cooperation where needed. Do not rebalance stats, guarantee a synergy bonus or add continuous per-unit ally searches without separate approval.
