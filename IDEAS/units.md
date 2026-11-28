# Units

Infantry, vehicles, aircraft, roles and balance proposals. See [structures and defenses](structures-and-defenses.md) for stationary buildings.

## Ground units

### Flame Trooper

- **Proposal** — A fragile short-range anti-infantry unit (suggested Tier 2) that projects a continuous fan/cone of fire toward enemies. Damages several hostile units inside the cone at bounded intervals rather than firing individual bullets. Deliberately **low health for its tier** to compensate for strong crowd damage; vulnerable to focused ranged fire and heavy units before getting into range.
- **Goal** — Provide an infantry-clearing weapon that rewards positioning and protects the balance between massed infantry and specialist counters.
- **Notes** — Proposed visual: compact faction-painted infantry hull, dark short flamethrower nozzle and rear fuel/energy pack; a readable short-lived fire cone. Reuse existing cone/cleave spatial queries and damage pipeline, configurable angle/range/damage/tick interval/victim cap, and a bounded batched visual effect. Do not spawn a projectile, particle node or physics query per flame or target per frame. Start with direct cone damage, no persistent burning-ground or damage-over-time system. Exact HP/damage are provisional and must be tuned against live infantry definitions; low HP is a requirement.

### Disruptor

- **Proposal** — A specialist anti-shield ranged ground unit (suggested Tier 3). Fires an EMP-like bolt that is particularly effective against shields and temporarily suppresses shield regeneration on the struck enemy. Has modest ordinary HP damage so it is not a universal upgrade over conventional ranged units.
- **Goal** — Counter shield-generator-heavy formations and make combined arms more useful.
- **Notes** — Proposed visual: faction-painted angular hull, paired capacitor banks and a distinctive compact emitter. Reuse the existing projectile, damage and shield systems; apply a configurable bonus to shield damage only and a short non-stacking regeneration suppression status on confirmed hits. Clarify shield overflow and application to already-unshielded targets when implementing. Share status logic with the proposed Disruption Tower where practical. Use existing target eligibility and cadence; no additional global shield scans or per-unit timers.

### Tank — Tier 4

**Status:** Source implemented (Tank definition and shell present); retain original design intent below for reference. Check live turret, weapons and balance before proposing changes.

- **Proposal** — A heavy tracked assault vehicle with a rotating single main cannon, substantial health and slow movement/turning. Fires powerful, deliberate single shells with a modest splash radius; useful against medium/heavy troops and, where eligible, structures. Intended as a conventional frontline combat vehicle between existing smaller siege units and the multi-weapon Dreadnaught, not a replacement for dedicated artillery.
- **Goal** — Add a recognizable heavy direct-fire vehicle with high staying power and a clear weakness to flanking, swarms and dedicated anti-heavy weapons.
- **Notes** — Proposed visual: broad rectangular faction-painted armored hull, dark tracks, layered glacis, rotating gunmetal turret, long cannon and recoil. Reuse existing unit catalogue, compiled Tier 4 footprint, shared movement/separation, turret/muzzle conventions, projectile pool and optional radial damage. Use direct-fire cover/LOS checks rather than artillery arcs. Keep one weapon and avoid per-unit scene nodes, physical tracks, separate physics bodies or unbounded AoE work. Author editable HP, range, shell damage, splash, reload and movement/turn rates; exact balance and structure eligibility remain open.

### Sniper — Tier 2

- **Proposal** — A lightweight long-range marksman with an exceptionally precise, high-damage single-target shot, slow fire rate and low health. Strong at picking off individual high-value units from behind a frontline; inefficient against massed cheap infantry. No splash, piercing beam or multi-target attack by default.
- **Goal** — Add a distinct precision specialist at Tier 2 rather than a large elite railgun vehicle; distinguish it from the existing Long Triangle Marksman by much slower cadence and greater damage per shot, not simply superior overall DPS.
- **Notes** — Proposed visual: narrow faction-painted infantry silhouette, slim long-barreled precision rifle and small scope/emissive sight. Reuse existing ranged acquisition, direct-fire LOS/obstacle checks, pooled projectile and hit/recoil feedback; no new targeting engine. Prefer a normal valid target or bounded high-value preference within the existing query budget, never a full enemy-army scan per shot. Keep range, HP, damage and attack interval editable and compare with live Archer/Marksman/Prism stats before choosing final numbers.


## Super-heavy ground units and titans

All entries in this section are **unimplemented proposals**. Suggested tiers and mechanics are starting points for owner review, not finalized balance or permission to implement. The current Tier 5 Dreadnaught is a useful scale and weapon-mount reference; distinguish new super-heavy units by battlefield role rather than simply increasing health and damage. The existing Obliterator and Siege Ram already cover heavy assault and dedicated structure siege roles.

### Atlas Siege Walker — suggested Tier 6

- **Proposal** — A massive four-legged mobile weapons platform carrying two heavy direct-fire railguns and smaller independently aimed defensive guns. Very slow acceleration and rotation, high durability and a conspicuous silhouette. After remaining stationary long enough, it can optionally anchor its legs for increased firing range; movement cancels the anchored state.
- **Goal** — Introduce a towering mechanical centerpiece that trades mobility for sustained firepower and rewards protecting its flanks.
- **Notes** — Broad armored body, four articulated mechanical legs, heavy dorsal weapon mounts and visible stabilizers. Reuse the Dreadnaught's shared weapon mount/fire-control conventions and existing beam/projectile code; direct weapons must respect cover. Prefer cached meshes and simple shared gait/leg animation, not physical feet, individual leg navigation or per-unit skeletal scene trees. Validate large-footprint movement, bridge clearance, turning and muzzle alignment before adding anchoring.

### Bastion Crawler — suggested Tier 6

- **Proposal** — A huge, slow-moving hexagonal armored fortress with a prominent energy core and modest defensive weapons. Projects an allied shield field while advancing; an optional stationary mode extends its shield coverage. Distinguish it from the smaller Mobile Shield Generator through a much larger footprint, defensive resilience and strategic positioning, not unrestricted shield stacking.
- **Goal** — Provide a mobile defensive anchor for a mass army and a valuable target for anti-shield specialists.
- **Notes** — Reuse the existing shield emitter, shield hit feedback, batched bubble visuals and modular weapon mounts. Use existing shield energy, recharge, absorption and stacking rules; any larger capacity/radius or stationary bonus requires explicit tuning. No additional per-tick army-wide shield scan. Keep the offensive weapons secondary to the support role.

### Missile Cathedral — suggested Tier 5–6

- **Proposal** — A heavy rectangular missile carrier with a grid of nine visible vertical launch tubes. Fires a staggered salvo of high-arcing explosive rockets into a hostile formation, followed by a long reload. Each rocket selects a bounded aim point within the target area, rather than all nine automatically striking the same unit.
- **Goal** — Add a visually distinctive area-bombardment specialist for breaking dense formations, different from conventional Light Artillery or the Dreadnaught's deck rocket.
- **Notes** — Reuse shared indirect-fire projectile flight, height-aware obstacle collision, radial splash falloff, muzzle smoke and pooled trails. Let rockets clear cover only when their actual arcs do. Cap concurrent salvos, target sampling and launches per simulation tick; avoid a separate target search for every tube. Author tube count, salvo spacing, spread, reload and splash independently. Readable launcher flashes and a long reload provide clear counterplay.

### Hive Carrier — suggested Tier 6

- **Proposal** — A large armored mobile carrier with side deployment bays that periodically produces small combat drones or light robotic infantry. The carrier follows the army and contributes modest defensive fire. It may replace lost spawned units within a strict per-carrier and battle-wide population allowance.
- **Goal** — Create a sustained reinforcement/support unit whose strength is maintaining a small escort rather than delivering large direct attacks.
- **Notes** — Start with one existing lightweight unit archetype as the payload; a new drone model is optional later. Reuse the production/spawn pipeline, stable unit IDs, faction assignment, shared simulation and batched rendering. Validate exit clearance, blocked spawn retries, ownership and pool capacity. Stop spawning on carrier destruction; decide whether existing escorts survive, despawn or have limited lifetimes before implementation. Define campaign accounting and auto-resolve treatment so generated units cannot create permanent recruits unintentionally.

### Gravity Engine — suggested Tier 7

- **Proposal** — A colossal slow support machine with a suspended luminous core. A periodically charged gravitational pulse pulls nearby eligible enemies inward, bunching them together for allied artillery or a subsequent shockwave. Heavy units resist or ignore the displacement; exact tier thresholds are open.
- **Goal** — Add a rare crowd-control superweapon that changes local formation geometry and creates combined-arms opportunities.
- **Notes** — Treat as a higher-risk future mechanic, not an extension of cosmetic hit wobble. Begin with a telegraphed, short, capped pulse using existing faction spatial queries and authoritative movement/obstacle constraints; never pull units through walls, cliffs, water or invalid footprints. Integrate with separation and navigation budgets and define shield interaction. Avoid persistent all-to-all forces, physics bodies or unbounded repeated searches. Keep the visual gravity distortion optional and batched. Consider a temporary slow/attack interruption instead if real displacement is too costly.

### Monolith Titan — suggested Tier 8

- **Proposal** — A rare towering hovering obelisk with a massive glowing energy core, intended as a late-campaign superweapon or scenario boss. Charges a large, visibly telegraphed local radial energy blast with a lengthy cooldown. Keep the impact area finite and avoid literal map-wide damage by default. Its slow movement and conspicuous charge give opposing armies an opportunity to counter or escape.
- **Goal** — Provide an unmistakable sense of scale: a unit that visually dwarfs the existing Tier 5 Dreadnaught and can serve as an encounter's centerpiece.
- **Notes** — Start as a ground-navigation unit with a cosmetic hover offset; actual flight and special obstacle traversal are separate design decisions. Reuse shared shockwave/radial falloff, damage, shield interaction, charge feedback and pooled effects. Bound area queries and victim processing while retaining consistent damage semantics; avoid per-target physics and global scans. Test large footprint navigation, deployment, debris and wreck handling, selection, camera readability and battle limits. Define whether this is scenario-only or recruitable before implementation.

For all proposed Tier 6+ units, confirm actual supported size-tier ranges and their interactions with separation, bridge clearance, terrain, heavy projectile visual impacts and destruction before authoring. Avoid automatically scaling every existing ability with hull size. Keep suggested roles, rarity, weapon balance and unlocks provisional.

## Shared implementation guidance

These entries preserve design proposals, not implementation authorization. Entries marked source implemented are retained for context, not tasks to repeat. Before implementing an approved idea, read root README, CodePreferences, endgoal, VISUALS/authoring.md, the relevant unit/building documentation and live code; for structures also read WORLD/BUILDINGS/TOWER_IMPLEMENTATION_STANDARD.md. Reuse stable catalog IDs, typed definitions, fixed-step simulation, spatial indexes, existing damage/status and pooled/batched visual paths; preserve existing content and unrelated stats. Integrate with applicable editor placement, previews, save/load, lifecycle and battle modes. Do not introduce per-soldier scene nodes, unbounded scans or duplicate combat engines. All suggested mechanics and unspecified balance values are subject to owner review and measured gameplay testing.

## Optional heavy-unit directional damage

- Selected Tier 4+ definitions may opt into rear vulnerability; Tank is the initial candidate, not an automatic change to all heavy units. Expose per-definition enable flag, rear angle and multiplier in applicable authoring tooling. See [directional damage rules](gameplay-mechanics.md#opt-in-directional-damage-for-heavy-units). This is a future proposal, not authorization to change current Tank stats.
