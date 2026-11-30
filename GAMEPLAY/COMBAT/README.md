# COMBAT

Benchmark-only rules, not final combat gameplay. `CombatSystem.cs` acquires local targets on staggered ticks and performs cooldown attacks. Damage mutates SIMULATION state. Ranged attacks launch pooled shots through [PROJECTILES](../PROJECTILES/README.md).

UNIT0 reads damage, armour, attack cadence and range from the compiled unit catalogue. Projectiles carry their shooter’s damage and use defender footprint in collision checks.

Normal melee approaches to body contact. A swing requires both footprints plus the active separation gap and a 0.08-unit tolerance. Directional units turn toward the target before committing a forward attack. The Pentagon and Hexagon default to a 100° cleave centred on their current heading. The primary takes full damage and up to two other enemies in contact within the cone take 65% by default, with ties broken by soldier ID. A coincident primary receives the primary hit alone.

`AreaDamage` also provides a reusable XZ impact circle with linear falloff to a configurable edge multiplier. Both attacks query the existing enemy grid and apply damage through UnitState. Because that grid is built before movement, callers include maximum ordinary movement plus the separation push cap in the candidate search. Range and angle are checked against current positions. The caller supplies the radial impact radius and can pass an obstacle field to block hits across walls. Hexagon Siege Infantry reuses the Pentagon cleave and replaces every fifth eligible attack with an 8-unit stomp. Damage falls linearly from 25 at the centre to 15 at the edge (0.6 edge multiplier). The stomp counts completed attacks and uses normal melee cooldown and target validation. The unit definition exposes cadence, base radius, centre and outer damage, and cover; UNIT1 multiplies the base radius by body size. The expanding ring is independent of damage.

[Trample](TRAMPLE/README.md) is an opt-in charge ability. It runs after ordinary movement and before separation. Only successfully penetrated enemy pairs bypass separation for the charge tick. The later area and projectile queries pad for the maximum trample shove as well as normal separation.

UNIT2 exposes the ordinary melee facing angle, cleave secondary target cap (0–50), and direct shockwave outer damage in the unit definition. Older resources using a shockwave edge fraction still load.

## DMG2 weapon classification

Weapon definitions compile to Melee, Kinetic, Energy, Electrical, Thermal, or Corrosive. Unarmed entities use None. The archived DMG1 matrix is no longer loaded by the combat catalogue. Armour-class labels remain in older resources for compatibility. Shields, elevation, category damage, named matchup bonuses and hit effects use the existing paths. A target-category override of −1 uses full base damage. Tank cannon remains 180 base Kinetic damage and loses the former Fortified multiplier.

Railgun Tower's Energy beam applies one Thermal burn when it damages health. Burning defaults to 2 DPS, a 0.5-second tick and a 3-second duration. Eligible beam contact refreshes the duration without restarting the tick interval. The defense system tracks active affected soldiers and uses the regular damage path and tower kill count. The editor exposes the burn values and application chance.

Structure targeting is a separate setting. In the command sandbox, eligible attackers refresh structure candidates on the staggered acquisition phase and route to a clear footprint edge through the command mover. A reachable soldier in melee contact can interrupt the approach to a preferred structure. Move orders allow swings within reach and attack-move can pursue. The legacy wave Citadel assault remains a scenario rule for the original roster. In painted benchmark battles, auto-attacking units with structure targeting can also engage enemy towers. Benchmark Auto Attack compares the distance to the live soldier selected by the shared targeting pass with the distance to the nearest attackable tower edge. The closer target wins, with soldiers winning ties. Destroyed towers stop firing and release their footprints.


## PRISM1 piercing discharge

Prism Lance shares segment-versus-footprint and terrain math with the Railgun Tower. Prism only scans the full segment once per shot. Its spatial query uses the existing enemy grid and movement padding. It keeps the nearest hits in a bounded stack buffer, using soldier ID to resolve equal entry distances. A 32-discharge limit per simulation tick spreads simultaneous salvos over several ticks. Fully charged units revalidate their target before using a later slot. The firing flash and charge lens use separate bounded MultiMesh batches. `UnitVisualConfig.MaxPrismBeamEffects` controls the flash cap independently of damage.

## First hit per enemy

Set **First hit per enemy** above 1× in the Entity Editor to boost a unit's first single-target melee strike against each enemy soldier. An attacker keeps its own record, so returning to a previous enemy uses regular damage. The ordinary attack interval still applies. The bonus is applied before armour and shields. Only attackers with the bonus allocate a hit record, which is discarded when the attacker dies or the battle resets.

Twin Rocket Launcher and Light Artillery can target both soldiers and structures through the shared structure combat system. Their structure detection matches their weapon range (35 and 70 world units respectively). They prefer structures where the mode honors target preference and retain the painted benchmark's nearest-target rule. Shots use the existing projectile flight, minimum range, and structure damage rules.

Tower-capable soldiers check reachability when a static tower requires an approach. A valid shot from the current position skips routing, and a clear corridor to a valid attack position needs no route request. Blocked approaches use exact attack-position probes in the existing budgeted navigation queue. A queued or deferred probe leaves the soldier free to select another target. If all sampled positions fail, the soldier skips that tower for 120 simulation ticks or until it moves away from the failed origin. A replacement movement field invalidates remembered approaches.

## Independent primary turrets

`TurretAiming` shares wrapped yaw and hull-relative mount transforms with
Dreadnaught weapons. Independent primary turrets use the existing unit and
structure targets, one unit cooldown and sparse per-unit yaw state. Tracking
runs on the fixed step, including reload. Movement still chooses hull facing.
Dreadnaught secondary weapons retain their existing target searches and cooldowns.
Reinforcement arrival appends new Dreadnaught weapon state to the existing system.

## Elevation combat

**TERRAIN-COMBAT1 is source implemented.** Eligible ground attacks use the difference between actual terrain heights. Damage ramps from neutral at 0.5 world units of difference to a 10% uphill penalty or 5% downhill bonus at 6 units. Ordinary melee, cleave, trample, Dreadnaught hull contact and Prism Lance apply the outgoing multiplier per victim. Structures use the terrain height at the center of their footprint. Direct projectiles capture the modifier at launch. The normal damage, armour, shield and attribution paths handle the adjusted amount.

Indirect fire, radial abilities such as the Hexagon stomp, aircraft, anti-air, environmental damage and static towers retain their existing damage. The shared rules run in Benchmark and tactical battles through BenchmarkArena and in Fortress Defense through its ground combat systems.

## Tactical support flyovers and repair drones

BattleSupport runs the Blue-only Level Editor Clash sandbox airstrike and repair pod calls, with at most 12 active missions. Both use the same dedicated gunmetal support airframe with faction accents, flight speed 92.4 world units/s (12% below 105), fixed height 49 and original drop calculations. A single shared line mesh draws 14 fading segments per wingtip over up to 18 world units; a flat aircraft silhouette shadow samples terrain at the existing aircraft sun offset. The three repair drones use shared faceted gunmetal bodies and shader-spun twin rotors. Their faction accents come from the current Blue support caller's palette. The initial visual pass retained damage, repair rate, radii, drop duration, drone movement and untargetability; the subsequent support pass below supersedes its damage/radius/speed values. Slower travel increases call-to-drop/exit time. Visual effects are cosmetic, with no extra target searches or lights; validation in Godot pending.

### Darkness and detection

**Darkness Affects Detection** is off by default. If enabled, NIGHT1 scales ordinary ground-unit automatic acquisition radii by up to 20% at dusk and 40% at deep night, with a floor for close melee contact. The existing long-range pursuit tree uses an 80-world-unit reference radius scaled by the same curve for positive darkness, with at least the scheduled local acquisition radius. Daylight pursuit keeps its original unbounded search. These values can be tuned in `VISUALS/RENDERING/DefaultBattlefieldNight.tres`. Queries keep their existing eligibility and target-retention rules. Explicit Focus Target, weapon reach, projectiles, aircraft, independent weapons and defense tower targeting keep their current behavior.


## DMG3 foundation

Ground receivers absorb shields first, then apply the remaining damage against typed resistance. Aircraft and structures apply their typed resistance on receipt. Seven signed percentage values follow the canonical weapon damage type order (Melee through Corrosive), with neutral defaults and an authored range of −100% to +200%. General Armour and ArmourClass remain loadable as deprecated fields with no combat effect. Existing category, matchup and first-hit modifiers compile into one conditional rules value with their existing scope. Existing Railgun Burning ticks resolve as Thermal damage.

### Support payloads and ground targeting

Confirmed airstrike/repair clicks display a terrain-sampled radial reticle with the actual west-to-east approach/exit ribbon and moving directional chevrons until payload impact. The airstrike now has 21-unit radius (was 14) and 450 center damage (was 180), with original edge fraction and damage type; the existing blast renderer receives the larger radius and a secondary cosmetic inner burst. The bomb reuses the cached bomber payload at 3.2× scale, oriented nose-down. Repair pods use a dedicated faceted armored mesh, landing skids, faction plates and luminous lid. Drone movement is 7.5 units/s (was 15), return/descent speed 2 (was 4); repair rate and duration unchanged. A capped 36-instance cone batch shows faint faction-tinted beams only on ticks that restore HP. Marker meshes are baked once per confirmed call and released at landing; no additional damage or targeting queries. Terrain samples approximate steep slopes. Owner validation pending.

### DMG2-FINAL weapon payloads

Primary amount and type use the existing weapon fields. The optional `WeaponDamageExtras` resource adds an immediate secondary component and an ordered list of effects. The soldier hit path absorbs the total against its shield and splits the remaining amount proportionally before each type's health modifier. Structure and aircraft receivers resolve each type using their existing resistance rules. Optional ground projectile payloads are snapshotted at launch and use existing splash falloff. No shipped roster opts into additional damage or effects.

Burning and Corrosion use the same active-target simulation scheduler and deal Thermal and Corrosive damage respectively. They are non-stacking per effect kind and target. Refresh retains tick phase. Effects require actual health damage to a surviving eligible target. Knockback uses the existing soldier heavy-impact reaction, with shield and tier eligibility. Aircraft and structures support timed effects without soldier knockback. The Railgun keeps its authored burn values and separate deterministic chance stream. Living ground burns sample up to 32 flames using the shared battlefield fire renderer.

In Entity Editor, select or create the secondary damage and effects resource and edit its typed fields in Inspector. Mounts use their own resource; the airstrike uses `AirstrikeDamageExtras` on BenchmarkConfig. The tactical ground-unit detail displays secondary damage and effects alongside the existing damage display.

Validation still needed in Godot .NET includes compile, neutral parity (including Railgun timing), mixed-hit shields, save/reload, concurrent Burning and Corrosion, and a 20k simulation comparison. Barricades retain their old durability path, airborne burns are simulated without living flame visuals, and detailed kill credit is limited to the existing receiver/source counters. Some specialized moves share their base weapon payload (stomp, trample and hull contact), and crashes remain legacy environmental damage.


### DMG4 weapon classification and delivery

Damage types describe incoming effectiveness. Delivery controls who a hit reaches. Conventional bullets, shells, rockets, aircraft ordnance and damaging crashes now use Kinetic. Railgun damage remains Energy with Thermal Burning. Legacy damage type ID 3 and the name Explosive still load as Kinetic. Resistance arrays retain seven positions for serialization, with the retired third entry ignored during combat and preserved when other entries are edited.

**Options → Combat settings → Damage classification system** saves the preference. Benchmark **Display and controls** and tactical playtest **DEBUG** set the same live switch without writing preferences. When off, damage still uses existing base values, bonuses, delivery falloff, shields and effect timing. Incoming typed effectiveness is neutral, including on already-launched shots and later Burning or Corrosion ticks.

The projectile editor shows **Radial delivery on impact**. Legacy projectile property names are retained on disk. The compiled geometry still uses a single radius and edge fraction. Disable **Show explosion visuals** for a projectile without the conventional burst and scorch. Impact fire and crater options are independent.

Use primary **None** and an optional secondary damage entry or an explicitly contact-triggered effect. Radial damage shares a single candidate query and applies falloff to both damage components. Contact effects keep their authored duration and chance and respect active personal shields. Dome interception keeps its existing projectile rules. Existing health-damage effects still require health loss on a surviving target. Soldier knockback retains its current scope.

### UNIT-TAGS1 automatic targeting

Live Blue ground units store an optional preferred tag and exclusion mask in battle-local `UnitState` data. Ground acquisition ranks eligible candidates by tag match, then SizeTier priority, then distance. Exclusions reject a candidate before ranking. This applies to the existing bounded local searches, guard and opening orders, and the long-range pursuit tree. Filtered pursuit checks up to 128 candidates per scheduled tree query across enemy factions. The existing unfiltered pursuit path still uses its nearest-target rules.

Independent roof and hull weapons apply the same filters on their existing refresh schedules. The Interceptor ranks aircraft using the existing air grid and weapon constraints. Aircraft definitions use the same tag metadata, and aircraft continue to fly and acquire autonomously through their existing systems. Manual Focus bypasses the automatic tag rules for the chosen target. A tag change can immediately clear an excluded automatic target. Acquisition and independent weapon reevaluation continue on their existing schedules. Structure acquisition, projectile flight and incidental hit resolution follow their existing paths.
