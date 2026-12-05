# UNITS — Soldier Catalogue

For new units and material unit changes, follow the mandatory [Unit Creation Standard](UNIT_IMPLEMENTATION_STANDARD.md). Its numbered quick reference is the required entry point for unit creation. Standard Tank (`tank`) is the adaptive ground-visual reference for canonical mesh, registered LOD1/LOD2, strategic artwork and casing effect LOD; other unit archetypes remain the gameplay references. For unit appearance and shared faction coloring, read [Faction Visual Authoring Guide](../../VISUALS/authoring.md) before modifying meshes or materials.

**Status:** UNIT0–UNIT3 source implemented. Awaiting owner validation.

This **UPPERCASE major folder** owns the roster, unit definitions and catalogue lookup. `GAMEPLAY/SIMULATION/` owns compact runtime soldier arrays; `GAMEPLAY/COMBAT/` owns generic attacks and damage; `VISUALS/RENDERING/` owns faceted meshes and shared MultiMesh batches; `GAMEPLAY/DEPLOYMENT/` owns painting and saved placements; `BENCHMARK/` owns test scenarios and controls.

- **[UNIT0 implementation plan](UNIT0_IMPLEMENTATION_PLAN.md)** — direct Codex instructions, architecture, migration, checks and performance requirements.
- **[UNIT1 size scaling plan](UNIT1_SIZE_SCALING_PLAN.md)** — per-type size tuning and owner checks.
- **[AIR1 aircraft and anti-air plan](AIR1_IMPLEMENTATION_PLAN.md)** — planned flight, dogfights, bombing runs, AA defenses and campaign rollout.
- **[SKIRM1 Skirmisher implementation plan](SKIRM1_IMPLEMENTATION_PLAN.md)** — **planned only**: closest-enemy ranged targeting, bounded all-direction retreat AI, and shared benchmark/Command Sandbox integration.
- **[ROCKET1 Wide Deep-Fork Twin-Rocket Launcher plan](ROCKET1_IMPLEMENTATION_PLAN.md)** — **source implemented**: wide fork silhouette, two prong-mounted launchers firing alternating arcing rockets, small splash via existing artillery code.
- **[DREAD1 Dreadnaught implementation plan](DREAD1_IMPLEMENTATION_PLAN.md)** — **planned only**: Tier 5 super-heavy hull with 4 independent miniguns, nearest-target pursuit and front-only crush damage; includes large-footprint separation safeguards.
- **[DREAD1 Dreadnaught implementation plan](DREAD1_IMPLEMENTATION_PLAN.md)** — **planned only**: Tier 5 pointed super-heavy hull, four independent nearest-target miniguns with individual min/max ranges, and front-only crush damage.
- **[Visual ideas backlog](../../VISUALS/FEEDBACK/UNIT_VISUAL_IDEAS_REVIEW.md)** — Codex review only: optional future unit and battlefield feedback effects; nothing implemented from this plan.
- **[Starting roster and stats](DEFINITIONS/STARTING_ROSTER.md)** — the initial circle, square, triangle, diamond and pentagon with roles and tuning values.

## Visual terrain tilt

In Entity Editor → General → Movement, set **Terrain Tilt Percent** for an individual ground unit. The Godot resource Inspector and unit editor also expose it. 100% (default) preserves the existing visual tilt; 25% reduces its capped angle by 75%; 0% keeps the chassis upright and skips terrain-gradient sampling for this effect. Strider uses 25% (vehicle cap reduced from 35° to 8.75°). This is independent of tags, maximum slope and uphill penalty. It affects the entire rendered unit; no separate leg grounding/IK, hitbox or combat-origin changes. Feet may float or clip on steep slopes. Existing heavy-impact tilt still applies. Reload the battle after editing compiled unit properties.

## Sustained beam weapons

A ground unit opts into **Sustained Beam** in its Combat fields or Godot resource Inspector. This is a shared primary weapon, not tied to Strider's ID. Set Style = Ranged, Damage = active damage per second, DamageType, Reach and MinimumFireRange as usual; Interval is recharge after each discharge. The separate duration, initial charge, damage tick interval, damage radius, piercing/max targets, tracking, movement permission and local muzzle offset are authored on the definition. Optional SustainedBeamStyle references a reusable visual resource; its width, tint, intensity and impact flare never affect damage. Use `GAMEPLAY/PROJECTILES/Shared/Styles/SustainedLaser.tres` or author another preset.

The initial supported domain is ground-unit targets only, no aircraft, structures, bombardment, independent/alternating projectile mounts or simultaneous Prism. The compiler rejects conflicting primary choices; structure eligibility is masked to Units like Prism. Damage and secondary amounts scale by simulated firing seconds, and existing hit effects roll per admitted damage sample. Existing target validity, cover, trench and terrain checks remain. Single-target beams stop at the nearest hostile body; piercing uses the bounded nearest-hit list. Friendly units do not occlude. Tracking follows the current valid selected target, including a replacement target selected by the existing acquisition system. Once ignited, tracking beams continue while the hull turns at its authored speed; a lagging ray follows current hull facing rather than snapping to the enemy or aborting on small yaw error. Fixed-direction beams preserve initial direction and stop on target changes. Lost/invalid targets, weapon suppression, out-of-range targets, trench obstruction or disallowed movement interrupt the beam; firing consumes one magazine shot when completed/interrupted and starts ordinary recharge or magazine reload. The final uninterrupted partial sample is paid; an interrupted pending subinterval is discarded. Existing fire-rate modifiers scale recovery/reload, not DPS or beam duration. Damage intersections run on authored simulation-time intervals, not every rendering frame, with a shared spatial segment query and at most 64 retained hits. Visual geometry follows the current muzzle and aim, with the most recent sampled clipped endpoint fraction; exact per-frame clipping and full-army trace budgets remain future measured refinements.

Master **SustainedBeamsEnabled** in [DefaultUnitCatalog.tres](CATALOG/DefaultUnitCatalog.tres) defaults true; disabling leaves opted-in beam weapons inactive, not converted to projectile or melee attacks. Reload battle to apply. `MaxSustainedBeamEffects` in UnitVisualConfig.tres defaults 128 (0 disables presentation only); impact flares are suppressed at Minimal effect LOD, main beams retained. One pooled batch reuses RailgunBeam shader; no effect node per beam. Style assignment supported in runtime Entity Editor by resource path and Godot Inspector; the separate Effects preview does not yet simulate sustained beam weapons. Editor and static mesh previews show the emitter at rest.

Strider is the first reference: Tier 5, Energy, 35 DPS for 3 s, 2 s recharge, range 2–30, tracking on, no piercing, stationary fire, .15 s damage tick, elevated fixed muzzle. Base uninterrupted output is 105 damage per discharge / 21 DPS across the five-second cycle before matchup and targeting modifiers. Speed 4.8, HP 650, price 430, BR 3400, slope and pass-over unchanged. The existing Battle Rating estimator accounts for duration/charge/recharge; the authored rating remains unchanged pending owner balance testing.

### Synchronized twin sustained beams

For a twin-beam unit, set `SustainedBeamMuzzleOffset` and `SustainedBeamSecondMuzzleOffset` to distinct local muzzle positions, then enable `SustainedBeamSecondEmitterEnabled`. Both offsets use the same size and hull-facing transform. Place the primary on the left and the second on the right when using `SustainedBeamAimSpread`. At 0 both rays aim for the target center. At 1 each aims one target footprint radius to its respective side. Author the visible barrels to match the offsets in each mesh LOD.

Both rays share target selection, discharge timing, damage sample ticks, magazine use and recharge. Damage is active DPS per ray. Each ray clips and resolves damage and impact splash independently, and both can damage the same enemy. One clear ray can start a discharge. Both rays use the existing visual pool, whose capacity affects presentation only. Entity Editor Combat and the Godot resource Inspector expose the muzzle settings.

`SustainedBeamSecondEmittersEnabled` in [DefaultUnitCatalog.tres](CATALOG/DefaultUnitCatalog.tres) defaults to true. Disable it and restart the battle to use only the authored primary muzzle with centered aim. Existing units default to a single muzzle.

## UNIT-MONOLITH1 — Super-heavy twin-beam walker

Monolith (stable ID `monolith`, appended ground index 25) is a Tier 6 vehicle/walker/fighter/ranged ground-unit specialist. 5.5 width × 6.5 height, 1600 HP, 2.8 speed, 55°/s hull turn, range 5–38; 60 Energy DPS **per beam** for 3 seconds, 4-second recharge, .15-second sampling, nonpiercing, tracking and stationary fire. Two separate local muzzle offsets, aim spread .65 and optional BEAM-AOE1 splash enabled: 2-unit radius, 25% center splash, 50% of splash retained at edge, up to six secondary enemies per ray. Both rays may damage the same victim. 360 direct damage per full twin discharge and 51.43 direct cycle DPS before modifiers. Existing master beam, twin-emitter and splash switches apply.

Maximum slope 50° (both natural-slope gates required), 50% of normal uphill penalty, 10% visual tilt (3.5° vehicle cap), pass-over cap Tier 3 (requires existing Test Clash Normal separation opt-in; other opted-in walkers remain solid). No elevated obstacle bypass or per-leg IK. Existing shared four-legged Strider gait applies via AnimateStriderWalk; tall faceted diamond-shaped gunmetal hull, swept articulated spider-like legs, two weapon ports, matched authored muzzle offsets at rest in all three LODs, shared material and heavy strategic symbol. Legs, gait and weapon origin retain existing cosmetic limitations.

Credit price 850, provisional Battle Rating 6100 from source-derived estimator (no measured balancing). See [first-pass assessment](MONOLITH1-ASSESSMENT.md). Catalogue and ordinary deployment/editor workflows only; no recruitment recipes, mission unlocks or preset army changes. Godot build, preview, gameplay and performance validation pending.

## BEAM-AOE1 — Optional beam impact splash

Ground sustained and Prism beams share the bounded `AreaDamage.BeamImpact` radial attack path. Entity Editor → Combat → Special abilities exposes Beam Impact Splash Enabled (default false), Radius (1.5), Damage Percent (20%), Edge Percent (50% of center splash), Max Targets (6). Zero radius/damage/targets disables the effect. Catalogue master BeamImpactSplashEnabled defaults true; individual definitions opt in; Monolith uses it, Strider remains disabled. Strider retains its three-second firing duration; enable splash later when balancing.

One splash query per actual damage sample or Prism discharge, at the nearest direct body contact or terrain/cover contact if no body is struck. No free-air blast, no proximity damage along the beam, and no direct-hit double damage (all direct recipients excluded). Select up to 16 nearest eligible hostile ground victims with stable ID tie-breaks, center-XZ plus vertical body interval distance, cover/trench/terrain checks, and linear falloff. Use existing damage type, target bonuses, elevation and mitigation; do not repeat the primary status/secondary payload on splash victims. Sustained splash scales with sampled firing seconds, Prism with damage per discharge. No additional VFX; existing impact flare remains visual-only. The rating estimate includes provisional splash coverage. Railgun Tower retains existing behavior and can adopt the shared design in a separate building integration; BEAM-AOE2 proximity damage remains deferred. Reload battle for authored changes. Source implementation awaits gameplay/build/performance validation.

## Weapon magazines

In Entity Editor → Combat → Primary attack & targeting, set **Magazine Size** (1–255 shots) and **Magazine Reload Seconds** on a supported unit. A zero value in either field disables the magazine. The primary weapon's effective attack interval, including an authored mount override, controls the time between shots. The reload starts on the last accepted shot and replaces that shot's normal interval. Each unit starts with a full magazine, keeps its remaining shots when it loses or switches targets, and can finish reloading without a target.

For example, 5 shots with a 0.20 s interval and a 2.5 s reload fire at 0.00, 0.20, 0.40, 0.60 and 0.80 s, with the next magazine ready at 3.30 s. Sustained shots per second before target, aim and flight constraints are `MagazineSize / ((MagazineSize - 1) × Interval + MagazineReloadSeconds)`. Battle Rating estimates use this cadence when enabled. Existing fire-rate modifiers that already apply to primary cooldowns also scale the corresponding reloads.

Supported weapons include ground projectile primaries (fixed, alternating, and independently aimed replacement primaries) and fighter guns. Ground primaries share one magazine across unit, structure and bombard targets. Fighter guns keep their existing pass and turn-away behavior during reload. Independent secondary mounts, specialty anti-air missiles, bombing runs, beams, melee and Dreadnaught weapons have their own cadence systems.

The master switch is **Weapon Magazines Enabled** in [DefaultUnitCatalog.tres](CATALOG/DefaultUnitCatalog.tres). It defaults to enabled and is applied when a battle compiles its catalogue. Restart the battle after changing it. Unit definitions opt in individually.

## Folder structure

```text
UNITS/
  README.md
  UNIT0_IMPLEMENTATION_PLAN.md
  DEFINITIONS/
    STARTING_ROSTER.md
    UnitDefinition.cs
    CircleInfantry.tres
    SquareInfantry.tres
    Pikeman.tres
    TriangleArcher.tres
    LongTriangleMarksman.tres
    DiamondCavalry.tres
    PentagonElite.tres
    HexagonSiege.tres
    ChevronArtillery.tres
    HBreacher.tres
  CATALOG/
    UnitCatalog.cs
    DefaultUnitCatalog.tres
```

The arena loads the catalogue once and builds a shared stat lookup and mesh set. Runtime byte indices are explicitly Circle 0, Square 1, Triangle 2, Diamond 3, Pentagon 4, Hexagon 5, Chevron 6, H Breacher 7 Long Triangle Marksman 8, Worker 9, and Pikeman 10. Deployment saves use version 1 and stable textual IDs. Legacy arrays map kind 0 to Circle and kind 1 to Triangle.

Register each deployable once in `DefaultUnitCatalog.tres` under `Definitions`. Set `Domain = Air` on aircraft resources. Ground is the default. Read via `ReadRoster()` for the normalized `All`, `Ground` and `Air` views. Legacy split catalogues can still load their `Aircraft` entries without an authored domain. Duplicate IDs and conflicting domains are rejected. Domain is independent of combat tags, and registration leaves mode eligibility to the existing mode rules.

Use `RuntimeUnitCatalog.TryGetUnit` for common compiled metadata and `All`, `Ground` or `Air` for enumeration. `Count`, `TryResolve` and the indexer retain their ground-only contract. The tag index extends the ground index range for aircraft and is independent of fighter instance IDs. Flight stats and VFX parameters compile per type. Bomb projectiles still register when an actual flight spawns.

Open a definition resource to tune its silhouette, dimensions, speed, health, armour, reach, damage or attack interval. The arena reads changes on restart. Both factions use the same definitions. Normal melee attacks require body contact based on both footprints. Authored melee reach still feeds acquisition and trample launch distance. Armour multiplies damage by the fraction left after reduction for both melee and projectiles.

**Size Multiplier** in each definition scales width, length, height, footprint radius and melee reach. At 1.25, each linear dimension is 25% larger. Current examples: Diamond Cavalry 1.485, Tank 0.8928, Twin Rocket Launcher 1.0125, Pentagon Elite 0.9 and Hexagon Siege Infantry 1.638. Other units have their own authored values; consult the definition resources. Positive values are clamped to 0.5–3.0. Zero, negative and nonfinite values fall back to 1.0. Restart the arena after changing a definition so the catalogue and meshes rebuild together.

The catalogue fits each circular collision footprint around the scaled mesh outline. Polygon faces may sit inside that circle. The legacy Diamond `FootprintRadius` property only controls the length of its silhouette. The painter checks the resulting circular clearance against neighbours and battlefield edges. SEP1/SEP2 use the same compiled footprints. Saved layouts still use stable type IDs and the existing format. Loading a layout after increasing a type’s size can reject placements that no longer fit.

## Enhanced unit meshes

Open [UnitVisualConfig.tres](UnitVisualConfig.tres) in the Godot Inspector, set **Use Enhanced Meshes**, and save before running a scene. The switch ships enabled for the Circle Infantry trial. Circle keeps its footprint and height and gets a bright faction-coloured rim around a shallow recessed cap. The shared renderer uses the setting for battles and placement previews. Turn it off and relaunch to compare against the original meshes.

## Circle Infantry robot mesh trial

Enable **Use Circle Robot Mesh** in [UnitVisualConfig.tres](UnitVisualConfig.tres) (on by default), save and relaunch. It replaces Circle Infantry's visual with a compact static low-poly robot: round faction-painted helmet and torso, emissive visor, shoulder plates, boots and short energy blade. All geometry is baked once into the existing shared unit mesh and uses the two-tone unit armor shader. The original radius, height, grounded origin, combat stats and rotationally symmetric simulation are unchanged. The renderer derives a cosmetic heading from existing motion or an acquired target; no skeleton. With **Animate Circle Sword** enabled, the right forearm and blade swing around the shoulder in a 0.32-second visual slash (half the original speed), synchronized to actual attack feedback. The existing 0.16-second attack pulse is unchanged. Disable this separate option for a stationary sword arm. Existing whole-body pulses, flash and fracture paths remain in use.

Disable **Use Circle Robot Mesh** to restore the previous Circle appearance: recessed-rim Circle when **Use Enhanced Meshes** is enabled, plain Circle otherwise. The new switch is independent of artillery, rocket and Hexagon visuals. Sword animation reuses the existing attack timer and instance color alpha: low nibble fracture, high nibble swing phase for opted-in infantry attack materials only. **Animate Circle Walk** independently enables alternating forward/back boot steps, a small alternating foot lift and a subtle upper-body bounce. Gait advances with actual rendered XZ distance and has a stable per-ID phase offset; it eases to rest when movement stops. Tiny jitter and teleports do not drive steps. Only opted-in infantry walking batches (and Hexagon attack animation batches) add a four-float custom-data channel; other batches keep their original stride. No extra mesh batch, skeleton, new simulation work or per-soldier nodes. Owner visual/FPS comparison is pending.

## Square Infantry heavy robot trial

In [UnitVisualConfig.tres](UnitVisualConfig.tres), **Use Square Heavy Mesh**, **Animate Square Attack**, and **Animate Square Walk** ship enabled independently. Save and relaunch after changing them. Disabling the mesh restores the original beveled square regardless of the animation settings.

The model has a square faction-painted helmet and chest, broad armor shoulders, heavy boots, a left shield, and a right-hand short impact hammer. The shield and hammer are cosmetic: no shield points, blocking, knockback, damage, reach, size or collision changes. All parts share the existing masked mesh surface; no individual skeleton, nodes or extra draw calls. The resting geometry preserves the original square outline and height.

A 0.40-second hammer swing uses the same attack-feedback phase and shader as Circle, with a longer wind-up and quick inward impact. The standard 0.16-second whole-body pulse and actual attack cooldown are unchanged. Walking uses the shared distance-driven, ID-staggered gait with a longer stride cycle, smaller foot lift and a peak torso rise of 2.5% of height (Circle 4.5%). The old Circle appearance and animation tuning are unchanged. Lit/unlit battle materials share the settings; placement previews remain static. Owner visual, shader compilation and FPS validation pending.

## Triangle Archer robot trial

**Use Triangle Archer Mesh**, **Animate Triangle Fire**, and **Animate Triangle Walk** ship enabled in [UnitVisualConfig.tres](UnitVisualConfig.tres). Disabling the mesh restores the original beveled triangle; animation toggles apply only to the new model. The long Triangle Marksman has its own independent mesh and animation toggles (see below).

A light triangular faction shell, pointed helmet, compact power pack, thin mechanical boots and centerline laser carbine preserve the original triangular silhouette and collision size. The barrel and breech slide back on the existing successful-shot feedback event, then recover over 0.24 seconds. The existing 0.16-second attack pulse and whole-body recoil remain; the muzzle is visually aligned with the original center-height projectile axis, but actual projectiles still launch from their original position (inside the hull). No change to bolt, launch effects, aim spread, forest deflection, damage, reach, cooldown or stats.

The shared distance-driven gait has a shorter cycle, staggered per-unit phase, 9.5% peak foot lift and 3% peak torso bounce. Rest geometry is baked once, using one masked surface; the existing infantry shader, packed attack phase and optional walking custom data are reused. No extra draw calls, timers or per-unit nodes. Check in-game firing, visible bolt exit, gait and old mesh fallback, plus lit/unlit and FPS.

## Diamond Cavalry mechanical lancer trial

**Use Diamond Cavalry Mesh**, **Animate Diamond Attack**, and **Animate Diamond Gallop** ship enabled in [UnitVisualConfig.tres](UnitVisualConfig.tres). Disable the mesh to restore the original elongated diamond; the animation toggles apply only to the new model.

The low four-legged mechanical mount retains Diamond's long +X forward axis, with a faction-painted rhombus hull, pointed rider pod, four piston legs, rear propulsion pack and central energy lance. Tagged lance geometry thrusts forward briefly on the existing successful trample-contact or ordinary melee attack feedback event, then retracts (0.22s total). The standard 0.16s body pulse remains unchanged. No change to charge entry, acceleration, momentum, penetration, resistance, separation, damage, dust or contact effects.

The shared distance-driven, ID-staggered gait drives four offset legs along local +X with 14% peak foot lift and 4.5% peak body bounce. This is a visual gallop at all movement speeds, not an independent charge-state timer. It settles to rest without wall-clock animation. Reuses existing packed attack alpha, optional walking data and masked surface; no extra nodes, draw calls or effects. Owner validation: charge contacts, facing, gait at high and low speed, legacy fallback and FPS.

## Pentagon Elite robot trial

**Use Pentagon Elite Mesh**, **Animate Pentagon Attack**, and **Animate Pentagon Walk** ship enabled in [UnitVisualConfig.tres](UnitVisualConfig.tres). Disable the mesh to restore the original beveled pentagon; the animation toggles apply only to the new robot.

The tier-2 elite assault robot has a layered five-sided faction-painted cuirass, pointed helmet, glowing visor, angular shoulder armor, mechanical boots and a compact energy axe. The weapon arm, haft and head share one shoulder pivot. The attack-feedback phase drives an approximately 85-degree sweeping axe strike in the initial 0.17-second contact-effect window, followed by recovery (0.46 seconds total). The existing cleave crescent, 85-degree damage cone, damage timing, 0.16-second body pulse and all gameplay stats are unchanged. No new effect emitters.

The distance-driven, ID-staggered gait has a restrained 2.2% peak torso bounce and 6.5% peak foot lift, between Square and Hexagon. Reuses the single shared armor surface, existing infantry shader, attack alpha encoding and optional walking data; no new per-unit nodes, timers or draw calls. Owner validation: mesh silhouette, swing/cleave visual alignment, grounded stance, legacy fallback, cracks, lit/unlit, shield shells and FPS.

## Enhanced Hexagon Siege mesh

**Use Enhanced Hexagon Mesh** in [UnitVisualConfig.tres](UnitVisualConfig.tres) is a separate, default-on toggle from Circle's **Use Enhanced Meshes**. It adds six raised faction-coloured armour wedges, narrow dark radial seams and a recessed central hexagon to the Hexagon Siege Infantry. The details are built into one shared MultiMesh-compatible mesh, including deployment and Entity Editor previews. No combat size, circular clearance, balance or AI parameters change; FX2 cracks and white hit flashes still work. Turn the toggle off and relaunch the battle/editor preview for the original beveled hexagon. The additional triangles warrant a like-for-like high-count FPS comparison.

## Hexagon Siege robot trial

**Use Hexagon Siege Robot Mesh**, **Animate Hexagon Attack**, and **Animate Hexagon Walk** ship enabled in UnitVisualConfig.tres. Disable the new mesh to return to the prior enhanced six-plate Hexagon; turn off Use Enhanced Hexagon Mesh as well for the original prism. Animation toggles apply only to the new robot.

The tier-3 siege robot uses a broad hexagonal faction-painted torso, piston boots, low armored head, power pack, and large centrally mounted rotary energy blade. The existing one-surface armor mask and infantry animation shader are reused. Cleaves sweep through roughly 149 degrees during the initial 0.17s contact effect window, then recover (0.58s total). The actual 180-degree cleave damage cone and original capped contact crescent are unchanged. Each actual radial stomp attack sends the existing attack feedback a cosmetic stomp flag, so the blade stays at rest and the torso braces downward instead; the existing radial ring and damage remain unchanged. The stance has a slower distance-driven staggered gait, 5.5% peak boot lift and 1.8% peak torso bounce. No new per-soldier nodes, draw calls or timers; the existing optional instance data stores gait phase/weight and, on Hexagon only, stomp mode. The 0.16s attack pulse, stats, footprint and cooldown are unchanged. Owner checks: both attack types, legacy toggle, lit/unlit visuals, damage/cracks/shield shells and FPS.

## H Breacher demolition walker trial

**Use H Breacher Mesh**, **Animate H Breacher Attack**, and **Animate H Breacher Walk** ship enabled in [UnitVisualConfig.tres](UnitVisualConfig.tres). Disable the new mesh to restore the original H-frame. Save and relaunch to change settings.

The twin-ram siege walker uses two faction-painted armored side housings, a low crossbeam and central command housing, rear power cells, hydraulic casings and four ground pads. Both ends of the H remain open. Tagged shafts and ram faces extend together along local -Z on the existing attack feedback event (both unit melee and StructureCombat attacks), followed by slow retraction over 0.48 seconds. This is one existing damage event, not two attacks. The existing 0.16s attack pulse and authored whole-body lunge are retained. No change to targeting, structure preference, damage multipliers, reach, cooldown, navigation or collision.

Distance-driven staggered diagonal pad pairs provide a heavy gait with 4.5% peak foot lift and 1.2% peak hull bounce. Reuses the one-surface armor mask, shared infantry shader, packed attack phase and optional walking custom data. No extra per-unit nodes, timers, effects or draw calls. Owner validation: both target kinds (including shelters), ram alignment, H silhouette, grounded motion, lit/unlit, legacy fallback and FPS.

## Long Triangle Marksman precision robot trial

**Use Long Marksman Mesh**, **Animate Long Marksman Fire**, and **Animate Long Marksman Walk** ship enabled in [UnitVisualConfig.tres](UnitVisualConfig.tres). Disable the mesh to restore the original elongated triangle. Save and relaunch after changing settings.

Rear-weighted wedge armor, an optical sight, twin cooling strips, thin mechanical legs and an elongated laser rifle distinguish this unit from the basic carbine Archer. The accepted-shot feedback drives sliding barrel recoil over 0.34 seconds; the original whole-body recoil and 0.16-second pulse remain. The barrel follows the original center-height shot axis; the real bolt still starts at the original center of the unit, not its new visual muzzle. Existing LongLaserBolt resource, targeting, damage, reach, cadence and collision are untouched. Shared ID-staggered walking uses 7% foot lift and 2% peak body bounce.

## Pikeman anti-cavalry robot trial

**Use Pikeman Mesh**, **Animate Pikeman Attack**, and **Animate Pikeman Walk** ship enabled in UnitVisualConfig.tres. Disable the mesh to restore the original T-shaped pike.

Broad rear armor, reinforced shoulders and boots, a compact helmet and an energized central spear preserve the T-shaped silhouette. The tagged spear extends along local -Z on the existing single-target melee event and recovers over 0.30 seconds. A small 3.5% torso dip gives the impact a braced appearance; there is no independent brace mechanic. The standard 0.16-second attack pulse, anti-Diamond 1.5x damage multiplier, charge resistance, targeting, reach and all stats are unchanged. The shared distance-driven, ID-staggered gait uses 8% foot lift and 2.4% peak body bounce.

Both models use one baked masked mesh, the shared infantry shader, packed attack phase and existing optional walking data. No extra nodes, draw calls, timers or emitters. Owner checks: old meshes, firing/bolt exit, spear thrust, cavalry interaction, lit/unlit, shield/crack feedback and FPS.

## Unit fracture

In [UnitVisualConfig.tres](UnitVisualConfig.tres), **Use Unit Fracture** enables health-dependent cracks and crumbling deaths. Save and relaunch the scene after changing it. [Visual feedback](../../VISUALS/FEEDBACK/README.md) describes the crack thresholds and fragment budgets.

## Tuning units

Edit the existing definition in the Inspector or enable the [full-screen Entity Editor](../../addons/unit_editor/README.md). UNIT2 exposes the cleave target cap, ordinary melee facing angle and shockwave outer damage. The editor writes the selected unit resource and keeps its stable ID read-only.

Light Artillery remains **Size Tier 3** (formerly 2). Its authored 1.92-unit width and 0.99-unit height are compiled with a **1.0× Size Multiplier**, giving a 1.92-unit-wide, 0.99-unit-tall body. It has **500 HP** (was 350) and authored **speed 1.2** (was 1.5). **Artillery Barrel Length Multiplier = 2.0** doubles the barrel length relative to its scaled base geometry; its shared mesh, projectile muzzle and circular separation footprint all follow the extended barrel tip (compiled clearance radius ~1.866 units). Recoil, 12-unit minimum range, 70-unit maximum range, 80 centre damage and fire interval are unchanged. The Artillery Shell blast radius is now **3.5 world units** (was 7), with unchanged linear splash falloff to **31.25%** at the edge. The barrel is elevated **30°** above horizontal, with its actual muzzle raised to the visible tip. Elevation is adjustable in the unit Inspector or Entity Editor; the full-length clearance remains unchanged. Tune barrel length separately. Existing benchmark preset compositions remain unchanged; save layouts may need more space for the larger footprint.

DMG1 adds `h_breacher`, a slow 110-HP melee unit with Medium armour class and a twin-ram lunge. It deals 20 per strike to structures and 10 to units with the shipped zero percentage armour. The target percentages are editable under Primary attack in Entity Editor. It prefers hostile structures within 12 units while retaining soldier combat. Paint it through the benchmark unit picker, or select it in a Fabricator. The stock benchmark preset compositions retain their existing rosters.

## UNIT4 — Long Triangle Marksman

The new `long_triangle_marksman` (`LongTriangleMarksman.tres`) uses the same 0.8-unit rear-edge width as the basic Triangle, but a new, *twice as long* isosceles triangular outline pointing forward. Its circular clearance footprint follows the longer nose, while the soldier rendering and dynamic picker/Entity Editor use the existing catalogue pipeline. Stats: **65 HP, speed 3.2, 13 damage, 1.7s interval, 40.8-unit reach**, versus basic Triangle's 25 HP, 4.5 speed, 9 damage, 1.25s interval and 23.04-unit reach. It shoots its own longer faction-tinted laser bolt and has a Fabricator recipe of 8 for 210 Carbon in 14 seconds. Existing benchmark preset troop compositions were deliberately left unchanged; paint it or produce it from the Fabricator.

**Turn rate** in Entity Editor → Movement controls how quickly a directional unit rotates on the ground and aims in combat. It applies in both the benchmark and Fortress Defense. Circles skip heading updates. Older resources with a zero turn rate use 300°/s for directional shapes.

Worker (`worker`, index 9) is a compact rectangular utility unit with a front drill produced by the Citadel. Its allowed targets are **None**, so it can move and take damage without initiating combat. Its first milestone covers production and movement.

## Pikeman

The Pikeman (`pikeman`, index 10) uses Strong Infantry's base stats and a T silhouette with the spear tip pointing forward. Its regular melee strike deals 1.5× damage against the `diamond_cavalry` unit ID. The target ID and multiplier are authored in the Pikeman resource and resolved when the catalogue loads. Charge resistance is 1.10 versus Strong Infantry's 0.45. In the benchmark, that stops a stock cavalry charge with starting momentum 1.0 and reduces the contact damage. Fortress Defense currently uses ordinary cavalry melee. Select Pikemen in the deployment painter or produce a batch of 10 for 150 Carbon in 10 seconds at a Fabricator.

## UNIT-TIER1 — Size tier

Edit **Size tier** under **Appearance and size** in Entity Editor or the unit resource Inspector. It is an authored physical size class, starting at 1 in half-tier increments and allowing values beyond 5. The catalogue exposes it as `UnitStats.SizeTier` for each unit type. Older resources default to Tier 1.

Size multiplier still controls visual and collision scaling. Size tier currently has no gameplay effects. The Worker starts at Tier 3 because its enlarged drill gives it a 2.205-unit collision radius, compared with 1.6 units for Hexagon Siege. The Worker's Battle Rating remains zero.

## ROCKET1 — Twin Rocket Launcher

Select **Twin Rocket Launcher** in the Benchmark painter or Level Editor, or queue four at the Fortress Defense Fabricator for 400 Carbon and 15 seconds (100 Credits per unit in budget Skirmishes). The Tier 2 fork has two visible launchers and fires one rocket every 1.5 seconds, alternating sides on successful shots with the normal ranged target and cooldown. The 5–35 unit weapon reaches over obstacles using standard artillery flight and deals 12 damage at the center of a 2.5-unit splash. Edit `DEFINITIONS/TwinRocketLauncher.tres` for unit stats and `../PROJECTILES/Types/TwinRocket/TwinRocket.tres` for flight and blast settings. Preset army compositions retain their existing rosters. The fork's circular clearance encloses the whole hull, including the open notch. Each successful rocket shot also triggers the same visual hull recoil as Light Artillery (0.35-unit kick, 0.4-second recovery), without displacing the simulation footprint.

In `UnitVisualConfig.tres`, set **Use Projectile Launch Effects** before launching a scene. This enables thin golden trails and brief muzzle flashes for Twin Rocket Launcher and Light Artillery. The rocket mesh and Twin Rocket Launcher linear dimensions are 25% larger than in the initial ROCKET1 release.

## Dreadnaught turret cadence

The Dreadnaught's four independent miniguns use `TurretShotInterval` from `DEFINITIONS/Dreadnaught.tres`, currently **0.1128 s** per gun (formerly the `UnitDefinition` default of 0.15 s). This is approximately **33% more shots per second** per gun. Its ordinary `Interval` controls hull contact damage and remains unchanged; bullet speed, damage, range, and targeting are unchanged. This interval is shared by all four guns, each with its own targeting and cooldown.

The optional enhanced Twin Rocket Launcher model (`UseEnhancedMeshes`) retains the wide, open fork with subtly tapered tips, swept shoulders and a deeper visual notch. It has a dark underframe, faction-painted hull, swept prong armor, compact stepped rear deck and two segmented launcher assemblies with tapered recessed muzzle collars. The visual outline is separate from the original compiled collision outline. It uses the shared two-tone unit armor mask in all existing preview/battle paths. Fixed launchers are built from each authored mount pose; both now use 35-degree upward pitch, larger visible tubes and raised muzzle origins shared by the enhanced and plain meshes and actual projectile launches. No stats, footprint, cooldown, projectile definition or recoil changes. Owner visual/performance checks pending.

### Rocket mounts

Open a unit definition in the Godot Inspector and expand **Rocket Mounts**. Each entry has a hull-local position (relative to the mesh center), yaw, barrel dimensions, damage and projectile. Local forward is −Z. The unit's Size Multiplier also scales the mount. **Projectile Scale** only scales the projectile model. Use the splash radius and edge fraction overrides to tune one mount without editing the shared projectile. Negative override values inherit defaults.

Fixed mounts on a ranged unit fire in array order using one primary target and cooldown. They default to the unit's range, interval, damage and projectile. The first fixed mount can override the group's range and interval. Use the same obstacle-fire mode for all mounts in a fixed group. Independent mounts acquire their own targets and use their own range and interval in the Benchmark. The Dreadnaught's center-deck cannon is an independent mount and uses Twin Rocket flight, splash and launch effects. Remove that entry from Rocket Mounts to remove the cannon.

In `Dreadnaught.tres`, the **Weapon Mounts** group contains four independent twin minigun mounts and the center rocket cannon. Each minigun can change position, model scale, range, projectile, damage and interval. Its default damage, interval and projectile come from the Dreadnaught's shared minigun settings. Enable **Use Legacy Miniguns** only for definitions that still use the original fixed four mounts.


## PRISM1 — Prism Lance

Prism Lance is a Tier 3 ranged unit with a narrow six-sided hull, twin rails and a cyan charging lens. Its Size Multiplier is now **1.224×** (10% smaller than the preceding 1.36× size), including its mesh dimensions and collision footprint. It charges for 3 seconds, deals 65 damage to up to 24 hostile soldiers in a straight line, then recovers for 3 seconds. Its starting range is 8–58 units. It uses the existing nearest-target search and fires through its target until it meets cover, terrain or the range limit. Damage and recovery use the unit's ordinary Damage and Interval fields. The **visible beam flash** lasts **0.36 seconds** (was 0.18 seconds); piercing damage still resolves on the firing tick. Its beam has soft tips and a fading ground glow shared with the Railgun Tower. The **Prism Beam** section in Entity Editor exposes the remaining weapon settings.

Paint it in the Benchmark or Level Editor. In Fortress Defense the Fabricator produces two for 240 Carbon in 18 seconds. A plain move order interrupts a charge. Attack-move can hold to fire and resumes the order when no target remains.

## Obliterator

The Obliterator is a Tier 2 melee assault unit with a tapered hull and a raised center ridge. Its Size Multiplier is **0.9×**, reducing its mesh dimensions and collision footprint by 10%. It uses Elite Infantry's 285 HP and 22 base damage with a higher base speed of 3.5. Its single-target opener deals 33 raw damage per new enemy, then 22 on repeat hits. It is available in the unit catalogue, AutoBattler recruitment for 55 Credits, and the Fabricator in batches of four for 220 Carbon.

## Obliterator and Prism Lance visual trials

**Use Obliterator Assault Mesh**, **Animate Obliterator Attack**, **Animate Obliterator Walk**, **Use Prism Lance Mesh**, **Animate Prism Weapon**, and **Animate Prism Walk** ship enabled in UnitVisualConfig.tres. Disable each mesh independently to restore its old model. Save and relaunch after changing settings.

Obliterator is the fast tier-2 single-target assault unit, not the separate Siege Ram. Its narrower upright five-sided chest, compact waist, close shoulders, visible biped legs, vertical spine pack and narrow pointed dagger distinguish it from the low four-legged Diamond Cavalry and Pentagon cleaver. The torso visual width is reduced by 18%, with a shallower chest and taller torso within the original height. The blade thrusts on actual melee feedback and recovers over 0.36 seconds. The authored body lunge, 1.5x first-hit bonus per new target, normal attack pulse, 0.9x size multiplier and gameplay stats remain unchanged. No new cleave or demolition mechanics. Shared staggered gait: 8.5% peak foot lift, tighter stride travel and 2.6% peak body bounce. The 0.36s attack timing is unchanged; the blade travel is slightly shorter.

Prism Lance is a low six-sided four-pad beam walker with twin accelerator rails, rear power housing and a fixed central emitter. The lens centerline is aligned to the existing nominal beam muzzle (-0.92 radiusZ, ground height 0.85 height); the existing charge orb is unchanged. Tagged rails converge laterally as actual charge progresses, reset on interruption and recoil on the existing discharge event over 0.42 seconds. Body recoil and 0.16s attack pulse remain; the fixed lens is fixed relative to the hull, so the original world-space beam may momentarily diverge during whole-body recoil. No changes to beam origin, damage, range, charge duration, firing budget, flash duration, size multiplier or hit limits. Shared staggered diagonal pad gait: 4% peak foot lift and 0.8% hull bounce.

Both use one shared masked surface per type, existing packed attack phase and optional gait data. Prism weapon animation reuses custom Z for normalized real charge (Hexagon uses the same channel in its own batches for stomp). No extra per-unit nodes, timers, lights, draw calls or emitters. The separate Tier-3 Siege Ram retains the 12% rearward chassis/track refinement. Its authored SizeMultiplier is now 1.5 and its longitudinal outline proportion is multiplied by 17/15: relative to the preceding model, width and height grow 50% and length grows 70% total (not compounded to 155%). The same compiled outline increases the circular gameplay footprint radius from 1.68 to 2.856 units. Placement, separation and navigation use that larger clearance; structure melee reach continues to use the existing footprint-aware rule. The piston geometry and motion scale with the outline, while attack timing, raw reach, damage, health, speed and Tier 3 remain unchanged. Existing authored dense placements and narrow bridge routes may need extra space; owner check after relaunch. Owner validation: weapon/beam alignment during recoil, charge interruption, first and repeat melee contacts, gait, legacy toggles, cracks, shield shells, lit/unlit and FPS.

## Light Artillery visual experiment

With `UseEnhancedMeshes` enabled in `UnitVisualConfig.tres`, Light Artillery (`chevron_artillery`) uses a low layered faction-painted chevron hull, colored shoulder plates and barrel receiver, dark gunmetal mechanical housings and barrel, and restrained emissive strips. Mobile units intentionally use more visible faction paint than neutral-metal buildings. Disabling the existing option restores the plain model. The existing instance color/alpha buffer remains unchanged: enhanced mesh UVs encode steel/paint/trim and baked brightness, while instance RGB/alpha retain faction color, hit flash and fracture state. Lit and unlit battle rendering, 3D previews and reinforcement entry clipping share the mask logic. No new batches or per-unit nodes. Gameplay dimensions, muzzle, elevation, recoil, stats and all other unit meshes are unchanged. Owner visual and performance validation pending.

## Aircraft visual makeover (AIR-VIS1)

**Use Enhanced V Wing Mesh** and **Use Enhanced Bomber Mesh** in [UnitVisualConfig.tres](UnitVisualConfig.tres) are independent and enabled by default. Save and relaunch to compare against the legacy thin wing meshes. Explicit custom AircraftMesh resources override these experiments.

- V-wing: thicker swept gunmetal V, raised faction spine and wing panels, higher faceted cockpit, paired gun housings at existing tracer origins and one central nozzle aligned with the existing single flame. Main wing thickness grows from 0.103 to 0.20 units. Original 1.72-unit half-span and +Z nose retained.
- Heavy Bomber: broad gunmetal flying wing, raised faction panels, thicker wing roots, layered central armor, taller twin engine nacelles, cooling vents and deeper dark underside bay. Main wing thickness grows from 0.177 to 0.32 units. Original 3.1-unit half-span, +Z nose and twin flame anchors retained. Bay is visual only, with no independent door motion.

The aircraft models use a single cached faceted surface per type, with the shared unit armor UV palette and one unshaded aircraft material. Battle and AircraftPaint (editor/deployment) share mesh/material selection. Existing banking, pitch, shadows, trails, tracers and bomb runs remain untouched; no extra per-aircraft nodes, particles, lights, instance fields or draw calls. Check both mesh toggles, faction colors, tracers and wingtip wisps in motion, underside silhouette and bombing runs in Godot.

### Heavy Bomber payload and exhaust (AIR-VIS2)

**Use Enhanced Bomber Bomb Visuals**, **Use Bomber Engine Flames**, and **Use Bomber Smoke Trails** are independent enabled-by-default switches in UnitVisualConfig.tres; relaunch after editing. The new finned dark-metal payload replaces the orange box only at mesh selection. Twin short flickering yellow-orange emissive flames attach to the modeled nacelle ends (approximate anchors for legacy wings); explicit custom aircraft meshes are not assigned guessed ports. Dark expanding smoke puffs remain in world space as the bomber turns. Existing wingtip wisps and offset ground shadows remain. The flame batch is shared and the smoke pool is capped at 1024 puffs, sampled every 0.085 simulation seconds, with nominal 1.45-second lifetime (oldest overwritten at capacity). No exhaust allocation without supported bombers. No per-aircraft particle nodes, flight or combat changes. Owner checks: bomb orientation, engine alignment during banks, smoke fading, toggles and dense air flights.


### Blocking wrecks

In Entity Editor, open **Appearance and size** and use **Leaves blocking wreck**
on units of Size Tier 3 or higher. Hexagon Siege has the setting enabled by
default. An opted-in casualty settles into the ground with a tilted, darkened
hull. Its footprint blocks ground units of the same or a lower size tier.
Higher-tier units route through it and crush it when their footprint touches it,
clearing the route for either faction.
Ranged line of sight and projectile collision still use the existing cover rules.

The first pass retains up to 32 wrecks per battle and batches updates to the
ground routing field. Later casualties use ordinary death effects. Wrecks
clear with the battle.

### Rally Commander

The Rally Commander is a Tier 2 melee support unit with a Pentagon-style
outline and a tall faction pennant. Its SizeMultiplier is 1.08 (20% larger than
its previous 0.9 scale, including collision clearance). Its secondary ability
pulses over a 14.4-unit radius and buffs allied ground units for 5 seconds.
The pulse has an 8-second cooldown after a successful rally (50% more frequent
than the former 12-second cadence). It grants 15% maximum health and
damage, and 15% range to ranged weapons. Health percentage is preserved.
Overlapping pulses refresh duration. A faction-colored ring marks the cast and
a capped batch of ground ticks marks active recipients.

### Tier 4 Tank visual refinement

**Use Enhanced Tank Mesh** in UnitVisualConfig.tres is enabled by default; disable and relaunch to restore the previous blockier tank model. The same masked mesh builder supplies previews and combat: swept gunmetal cut-corner hull, faction-painted front glacis, angular gunmetal turret with faction roof, three-piece steel track skirts with central faction panels, rear cooling grilles, segmented recoiling cannon and dark receiver port. Original outline, tracks, muzzle (-1.16 × half length), attack phase, barrel recoil, chassis pitch, track smoke, tread marks and gameplay stats are preserved. Tank opts into the existing shared shell casing pool at 0.8× size; one cosmetic case ejects from its hull-relative right-side turret receiver after each accepted ground projectile launch, including structure attacks. The port remains approximate on the legacy mesh and during shader-driven chassis pitch. Toggle/size are editable in Entity Editor. No new per-unit nodes or separate draw calls. Owner checks: muzzle/recoil alignment, lit/unlit previews, turret-side casing bounce and dense tank formations.

## TURRET1 — Independent primary weapons

The Tank uses a `RocketMount` with Independent Aim and Replace Primary Weapon
enabled. The Entity Editor's Weapon Mounts section edits the mount and its weapon
overrides. Negative damage, range and interval overrides inherit the parent unit's
settings. The Integrated model uses the Tank's own geometry. Compact Cannon is a
reusable procedural model for other vehicles. Projectile paths accept a
`ProjectileDefinition` resource, or an empty field to inherit the unit projectile.
A unit can author one primary replacement alongside legacy secondary mounts.

Tank size/material adjustment: `SizeMultiplier` is 1.395 (10% below 1.55), using the existing shared scaling for body dimensions, collision outline and authored turret mount offsets. The enhanced mesh now favors neutral gunmetal with faction accents on the front glacis, turret roof, central skirt panels and existing trim. Geometry proportions, Tier 4 classification, weapon stats, animations and legacy mesh remain unchanged; owner visual and muzzle alignment checks pending.

The Tank also has a 12-unit roof minigun with separate targeting, aim and cooldown. Its mount uses Attach To Primary Turret, and its visual shares the Tank MultiMesh batch.

### Mobile Shield Generator visual refinement

The Tier 2 Mobile Generator uses a modern two-tone hexagonal armored carrier with four drive pods, vents and radial emitter pylons. Its central faceted reactor shares geometry and a shader animation with the stationary generator: two circulating helical energy bands, a rising wave and a gentle faction-tinted pulse. All geometry is baked into the existing shared unit mesh; no extra batch, lights, particles or per-unit state. Original dimensions, footprint, movement, melee attack and shield values remain unchanged. The core is a continuous cosmetic animation, not an indication of actual shield charge. Owner visual validation pending.

Surviving Tier 2+ ground units can visibly rock on Heavy projectile damage
when personal shields are down. Higher size tiers use smaller angles.
This visual leaves movement, facing, weapons and collision intact.

### Optional ground aura

`UseGroundAura`, `GroundAuraScale` and `GroundAuraOpacity` are editable in Entity Editor → Appearance and size. Mobile Generator alone enables this by default: radius 1.4× its compiled footprint, peak intensity 0.16, gentle reactor-matched pulse. The shared ArmyRenderer aura batch follows live interpolated ground positions and removes dead units automatically; maximum 256 glows, lazy allocation. No shield coverage, lighting or combat changes. The small flat plane can intersect steep terrain, like blob shadows; no extra terrain queries. Reserve marching previews omit it until units enter the main battle.

Aircraft refinement: enhanced default meshes use more neutral gunmetal and a stronger baked directional bevel contrast, with faction colors reserved for inset plates and restrained trim. Only cached mesh geometry and baked tones change; flight, hit/weapon anchors, exhaust, authored stats and legacy/custom mesh selection are unchanged. Owner visual validation pending.

See [Battle Rating](BATTLE_RATING.md) for the per-unit audit and the authoring calculator.

Each catalogue entry, including aircraft, has an authored individual Credit price. Edit it in the Entity Editor, Godot Inspector or unit-editor addon. Fortress Defense Fabricator recipes use Carbon.

### ECONOMY1 initial prices

The migration uses rounded former Fabricator cost per unit where available. Aircraft, Interceptor and Worker use provisional values. Dreadnaught retains its prior Missions valuation.

| Unit | Credits per unit | Previous Missions price |
| --- | ---: | ---: |
| Light Artillery | 200 | 120 |
| Basic Infantry | 5 | 5 |
| Cavalry | 25 | 22 |
| Dreadnaught | 500 | 500 |
| H Breacher | 28 | 25 |
| Heavy Bomber | 500 | — |
| Siege Infantry | 125 | 100 |
| Interceptor | 30 | — |
| Marksman | 26 | 24 |
| Mobile Generator | 180 | — |
| Obliterator | 55 | 40 |
| Elite Infantry | 55 | 40 |
| Pikeman | 15 | 14 |
| Prism Lance | 120 | 85 |
| Rally Commander | 500 | 100 |
| Siege Ram | 250 | 100 |
| Strong Infantry | 15 | 12 |
| Tank | 1,000 | — |
| Archer | 12 | 10 |
| Twin Rocket Launcher | 100 | 45 |
| V-wing | 150 | — |
| Worker | 30 | — |

### Light Tank — Tier 3.5

`light_tank` (index 20) is a separate direct-fire armored unit: 0.741024 size multiplier (83% of Tank's 0.8928), 800 HP, 50 damage per 0.8695652s (1.15 shots/s), 38 reach, authored speed 2.25, 100°/s hull turn, 135°/s turret turn, BattleRating 3600 and 650 Credits. Uses the shared tracked outline, single independently aimed slim recoiling autocannon and dedicated bullet-style projectile (existing LightTankShell resource path, 0.25 visual scale, 1.6 splash radius, speed 120, Standard dome weight and 0.40 launch-effect scale). Distinct low swept faction-painted hull and arrowhead turret share the masked mesh and preview pipeline, with no roof minigun. Existing casing, tread and burning wreck systems opted in. Available to catalogue-driven authoring and unrestricted budget Skirmishes; fixed mission rosters, recruitment unlocks, Conquest recipes and Fortress Carbon recipes unchanged. Owner build, muzzle alignment and visual checks pending.

### Tank Destroyer — Tier 5

`tank_destroyer` (index 21): fixed low angular casemate, tracks, long forward recoiling cannon and small moving mantlet, no roof gun. Hull scale 1.20 versus Tank 1.116; authored height 1.0 versus 1.40. 1,450 HP, 300 kinetic damage per 3.6s, 52 range, 1.45 speed, 60°/s hull turn, 90°/s gun traverse, 7,400 BattleRating and 1,400 Credits. The gun has 30° total arc (±15°); the stationary hull turns toward targets outside that arc, and firing waits for alignment and a stop. Existing full-turn turrets are unchanged. Dedicated direct shell speed 105, splash 2.2, visual scale 0.55. Uses shared tread marks, casing, wreck and hit systems. No tank-specific bonus or swarm vulnerability; future tag-based bonus deferred. Available in catalogue authoring and unrestricted budget Skirmishes; other mode unlocks/recipes unchanged. Owner build and visual validation pending.

Tank Destroyer barrel tuning: the cannon reaches forward to local muzzle Z = -3.35 (previously -2.8), with a recoiling tube and raised receiver sleeve extending 0.65 authored units behind the existing pivot toward the hull center. The same muzzle is used for projectile launches. Traverse, recoil, hull footprint and combat stats are unchanged; owner visual checks pending.

### VISUALPASS1 — Tank Destroyer palette and silhouette

See [Unit Visual](UNIT_VISUAL.md). The Tank Destroyer alone uses the expanded six-finish armor palette and a wider, flatter fixed casemate. Existing muzzle, mount, gameplay dimensions and combat behavior remain unchanged. Existing integer armor masks on other units are preserved. Owner visual and FPS validation pending.

Vehicle color balance refinement: Light Tank main hull and long track skirts, and Tank Destroyer lower armor hull, now use neutral gunmetal instead of faction paint. Existing faction accents and the Tank Destroyer's six finishes remain; geometry, gameplay and other units are unchanged. See [Unit Visual](UNIT_VISUAL.md).

Tank Destroyer color redistribution: main casemate, broad roof deck, gun housing and rear skirt plates now use gunmetal. The smaller top plate and forward skirt plates retain primary faction paint; middle skirts retain darker secondary paint. Six finishes and all geometry are preserved. The regular Tank is the visual distribution reference; owner visual validation pending.

### 2026-11-30 — Shared unit size reduction

Relative to the immediately preceding authored sizes: Twin Rocket Launcher 1.125 → 1.0125 (−10%), Prism Lance 1.36 → 1.224 (−10%), Light Tank 0.92628 → 0.741024, Tank 1.116 → 0.8928, Tank Destroyer 1.2 → 0.96, Siege Ram 1.5 → 1.2, Light Artillery 1.25 → 1.0 (all −20%), and Hexagon Siege Infantry 1.82 → 1.638 (−10%). Dreadnaught is unchanged. Existing size-derived mesh, footprint, mount and wreck scaling applies; projectile collision retains its minimum horizontal radius and fixed vertical tolerance. Size-derived melee reach, cleave and shockwave dimensions also follow existing compilation rules; authored damage, health, speed, tier, price and ranged reach are unchanged. Existing wreck-specific scale factors remain unchanged. Earlier size values in historical notes are superseded by these resources.

### 2026-11-30 — Further unit downsizing and Dreadnaught fortress

Additional relative reductions: Twin Rocket Launcher 1.0125 → 0.91125, Prism Lance 1.224 → 1.1016, Light Artillery 1.0 → 0.9, Light Tank 0.741024 → 0.6669216, Tank 0.8928 → 0.80352, Tank Destroyer 0.96 → 0.864, Siege Ram 1.2 → 1.08 (all −10%); Hexagon Siege Infantry 1.638 → 1.58886 (−3%); Dreadnaught 0.9 → 0.585 (−35%). Existing shared size scaling remains in place. Dreadnaught retains its special polygon hull contact and fixed 1-unit generic footprint; its outline, height and mounted weapon sizes scale, but that fixed footprint does not. No changes to raw stats, prices, tags, weapon cadence or weapon eligibility. The Dreadnaught's optional enhanced fortress model (`UseEnhancedDreadnaughtMesh`, enabled in UnitVisualConfig.tres, reload required) adds broad armored tracks, a layered neutral-metal hull with localized faction accents, four separate twin-minigun turrets and a longer central cannon. Live and static mounted weapon geometry share a builder and the authored mount poses; cannon ModelScale.Z is 6.4 (previously 2.05) so its projectile starts at the new barrel tip. It remains a rocket weapon, not a new tank shell. The old hull/mount rendering is available via the visual toggle; authored size and cannon length remain updated in either variant. No new weapon schedulers or additional per-hull nodes. Owner visual and muzzle checks pending.

### MELEE-SWIPE1 — Circle and Square whole-body swipe

Enhanced Circle and Square attack animation switches now also enable a randomized left/right 45-degree visual body sweep (22.5° each side) over the existing attack phase. The original arm animation, movement, damage, targeting and collision remain unchanged. Uses existing MultiMesh transforms and attack feedback; owner visual/FPS validation pending.

### 2026-11-30 — Dreadnaught fortress verticality and deployment preview

The enhanced tracked fortress now has a narrower chassis between taller exposed track belts, layered glacis and side skirts, four raised corner turret stations, and a tall central armored citadel with a heavier cannon housing and separate rear engine deck. Authored Height is 3.3 (was 2.2), yielding a compiled body height of 1.9305 world units at the unchanged 0.585 SizeMultiplier. Width and length, contact outline and generic radius remain unchanged. The height-aware projectile hitbox follows the new body height. The four minigun mount Y offsets are 1.35 and the deck cannon Y offset is 2.5 in authored local coordinates, so the live weapons and their launch positions move with the new decks. Damage, cadence, range, movement, Tier and price remain unchanged. Deployment now uses a complete static rest-pose mesh including all five weapons rather than the live hull-only mesh. The existing enhanced visual toggle and live weapon cache remain. Owner layout/visual and muzzle checks pending.

## UNIT-LOD-INFANTRY1 — Circle, Square and Triangle Archer

The enhanced infantry models now have registered live LOD1 and LOD2 meshes via `UnitLodMeshes` and `FacetedSoldierMeshes.CreateInfantryLod`. LOD0 and canonical static assets are unchanged.

- Circle: rounded chest/helmet and sword; reduced shoulder detail, minimal faceted round shell.
- Square: squared heavy armor, left shield and right hammer; minimal broad body instead of separate shoulder plates.
- Triangle Archer: triangular shell and centered carbine; minimal wedge/helmet, boots and recoiling barrel.

Both lower tiers keep faction mask, body origin, ground contact and tagged boots/weapon motion. LOD1 uses the existing bevel helper; LOD2 uses closed flat convex prisms with baked side shades. Source-derived triangle counts for the stock enhanced body geometry (excluding any separately authored mounts): Circle 396 / 240 / 84; Square 456 / 216 / 72; Archer 318 / 198 / 52. These are geometry calculations, not measured FPS or GPU counters. Legacy primitive toggles retain their inexpensive canonical meshes. No changes to stats, hitboxes, effects, strategic icons, previews or LOD thresholds. Owner: force Full/Reduced/Minimal in **Unit Mesh LOD**, check both factions and attack/walk feedback, then check automatic transitions and Shift+F4 counts in a dense battle.

## UNIT-LOD-INFANTRY2 — Pentagon Elite, Hexagon Siege and death meshes

Pentagon and Hexagon now use registered enhanced infantry LOD1/LOD2 meshes: five-/six-sided armor and helmet, separate boots, tagged cleaving weapon, reduced shoulders and flat minimal prisms. Canonical previews and gameplay unchanged. Source-derived body triangle counts: Pentagon 510 / 222 / 84; Hexagon 612 / 252 / 96 (excluding separate mounts). Both cosmetic and heavy unit wrecks reuse registered mesh LODs with their own static charcoal material; the existing fragment batches now use 8/6/4-triangle variants. See [death effects](../../VISUALS/FEEDBACK/UNIT_DEATHS/README.md). Owner validation pending.

## UNIT-LOD-INFANTRY3 — Marksman, Pikeman and H Breacher

Registered reduced and minimal enhanced meshes in the shared infantry builder. Marksman retains the elongated triangular rear-weighted shell, long centerline rifle and recoil tags; Pikeman retains the rear crossbar and separate thrust-tagged shaft/diamond tip; H Breacher retains the open H silhouette, twin ram heads and four diagonal-pair walking pads. LOD0, gameplay, static previews, legacy primitive variants and strategic symbols remain unchanged. Existing adaptive wreck batches inherit these registered meshes with their static charcoal material wherever the unit already opts into retained wreckage. Source-derived stock body triangle counts (excluding separately authored mounts): Marksman 462 / 222 / 64; Pikeman 384 / 216 / 84; H Breacher 720 / 384 / 144. Owner: force all tiers, check faction identity, weapon motion, ground contact and open H ends, then compare automatic camera transitions and existing wrecks. No measured FPS claim.

## UNIT-LOD-INFANTRY4 — Diamond Cavalry, Rally Commander and Interceptor

Registered reduced and minimal meshes in the shared infantry builder. Diamond Cavalry keeps its +X-facing elongated diamond shell, four separately tagged galloping feet and sliding lance. Rally Commander keeps the pentagonal support body and tall faction pennant/mast at both tiers. Interceptor keeps the Square-derived body and elevated AA launcher at the original LocalPose/muzzle endpoint, simplifying radial facets and retaining a recessed mouth. Existing animation eligibility, combat, rally, missile, strategic icon, canonical preview and wreck behavior remain unchanged; retained wrecks automatically inherit compatible registered tiers with their charcoal material. Source-derived submitted stock mesh triangle counts (including launcher, excluding any separately authored mounts): Cavalry 528 / 336 / 108; Commander 522 / 264 / 92; Interceptor 568 / 258 / 92. Owner: force all tiers, check cavalry facing/gallop and thrust, pennant attachment/height, launcher alignment and both factions in daylight/moonlight; then compare automatic transitions and Shift+F4 diagnostics. Counts are source estimates, not measured FPS.

## UNIT-LOD-VEHICLES1 — Light Tank, Tank Destroyer and Light Artillery

Registered reduced/minimal vehicle meshes in `CreateArmoredVehicleLod`. Light Tank retains swept hull, tracks and slim rotating autocannon; Tank Destroyer retains low casemate, track material variant, limited-traverse mantlet and long sleeved recoil barrel; Light Artillery retains the chevron hull and authored elevated barrel. The shared LOD registry now passes the current authored UnitDefinition through live rendering, Entity Editor draft preview and both wreck paths, so mount edits and size multipliers determine the same pivots/muzzle endpoints as LOD0. Existing compatible canonical meshes/materials and unit stats remain unchanged. Custom additional/compact mounts and unmasked legacy artillery fall back to LOD0; no new effect suppression. Source-derived lower-tier body counts: Light Tank 264 / 156; Tank Destroyer 288 / 240; Light Artillery 156 / 84 submitted triangles. Owner: force tiers, check turret/recoil and muzzle alignment with authored settings, faction panels, ground contact, wrecks and editor draft previews; use Shift+F4 to confirm actual counts. No measured FPS claim.

## UNIT-LOD-VEHICLES2 — Dreadnaught, Siege Ram and Twin Rocket Launcher

Registered reduced/minimal heavy vehicle meshes. Dreadnaught retains pointed prow, tracks, central citadel and four weapon stations; its separate live guns cache and swap reduced/minimal geometry using the same hull projected-size policy. Static LOD previews and wrecks include the authored rest-pose guns, unlike the live hull. Siege Ram retains rear-extended chassis and tagged moving piston/contact head. Twin Rocket retains its open concave fork and fixed launch tubes at the authored pitch/scale/position, simplifying tube details. Canonical full meshes, combat, effects, collisions and strategic symbols unchanged. Legacy unmasked variants and unsupported custom mount combinations retain full hull detail; legacy gun models are unchanged. Owner: force tiers in the Entity Editor and live battle, check Dreadnaught separate aiming weapons, Ram piston, Twin Rocket muzzle alignment, lighting and wrecks. Source review only; no measured FPS claim.

## UNIT-LOD-SPECIALISTS1 — Prism Lance, Obliterator and Mobile Generator

Registered enhanced reduced/minimal meshes in `CreateInfantryLod`. Prism Lance retains metal-dominant elongated six-sided armor, both moving luminous rails, four tagged feet and exact fixed emitter muzzle. Obliterator retains its narrowed pentagonal biped silhouette, spine pack, tagged boots and thrusting dagger. Mobile Generator retains its hexagonal carrier, four drive pods, four emitter pylons and animated central reactor; shared reactor geometry uses 12/8/6 radial facets for Full/Reduced/Minimal without changing the UV animation contract, shader or shield mechanics. Existing stationary generators retain their default 12 radial facets. Existing retained wrecks inherit the lower-tier geometry. Worker is deliberately not registered pending its redesign; all other 21 ground types have authored registry entries, with existing compatibility fallbacks. Owner: force tiers in Entity Editor and live battle, compare rail charge/recoil and muzzle, dagger thrust, reactor animation and shield appearance, faction colors, ground contact and wrecks; compare Shift+F4 actual mesh counts. Source review only, no measured FPS claim.

## AIR-LOD1 — Aircraft adaptive quality foundation

V-wing and Heavy Bomber now share ground unit quality policy and controls through per-type AirSquadronVisuals batches, actual airframe XZ reference size, the shared UnitLodMeshes.Assets contract and a dedicated stable-ID aircraft provider. Strategic mode restores active 3D quality on exit. Entity Editor offers Full/Reduced/Minimal with honest fallback; diagnostics include aircraft mesh counts and requested/effective tiers. AIR-LOD1 initially used canonical fallback; AIR-LOD2 now registers both enhanced aircraft. Custom/legacy meshes remain Full. Flight/combat/appearance and ground providers unchanged. Owner build/runtime validation pending.

## AIR-LOD2 — V-wing and Heavy Bomber

Authored two lower tiers for both enhanced airframes in AirframeMeshes.CreateLod and registered both stable IDs. Initial AIR-LOD2 source counts (superseded below): V-wing 570/438/268; Heavy Bomber 834/618/380. Original nose, wingtip/engine/muzzle positions, complete bounds, faction/trim masks and canonical LOD0 remain unchanged. LOD1 removes small details; Minimal uses flat convex plates. One-time actual bounds and triangle-count validation rejects incompatible tiers. Entity Editor previews apply the existing aircraft material override consistently; support actors and legacy/custom aircraft geometry remain unchanged. All deployable ground types except the deferred Worker and both enhanced aircraft now have authored tiers. Source validation only; owner compile, appearance and FPS validation pending.

### AIRFRAME-VISUALS1 / AIR-LOD2B — Six-channel palette and stricter aircraft LOD budgets

AIRFRAME-VISUALS1 / AIR-LOD2B: Enhanced deployable aircraft now reuse Tank Destroyer's six shared UV armor channels (steel, charcoal, exposed steel, primary paint, secondary paint, emissive trim). LOD0 geometry and gameplay attachment locations are unchanged; lower tiers are independently composed from the original outlines, merged parts and single-ring convex plates with 4*n-4 triangles. Source-derived triangles Full/Reduced/Minimal: V-wing 570/220/96; Heavy Bomber 834/216/108. The aircraft cache rejects tiers above half the preceding tier or with mismatched canonical AABB. Custom/legacy meshes, support actors, ground units, effects and simulation remain unchanged. Owner build, actual mesh diagnostics, visual and FPS checks pending.

## UNIT-PALETTE1 — Unit presentation categories

UNIT-PALETTE1: shared UnitPaletteFilter in UnitPlacementBar provides All, Infantry, Cavalry, Vehicles, Tanks, Siege / Artillery, Aircraft, Support and Other (only nonempty groups shown). Current ground IDs have a single explicit presentation group, air domain groups automatically, new ground entries fall back to tank/support/vehicle/infantry tags or Other. The Level Editor, Benchmark placement bar and player deployment/Test Clash HUD keep their existing card layouts and selection dispatch, including existing eligibility, aircraft paint restrictions, faction colors, counts, brush/reserve and undo paths. Filters only hide/show existing cards and reflow the two-row grids, never invoke a selection or recreate thumbnails. If a selected card is outside the filter, its existing brush remains active. Empty filters revert to All when eligibility changes. Existing tabs remain intact. Source review only; owner build, viewport layout, mouse input and mixed deployment checks pending.

## JACKAL1 — Jackal Combat Buggy (Tier 2.5)

Source implemented. Stable ID `jackal`, appended ground index 22; Vehicle/Ranged/Fighter tags. 180 HP, light armor, 5.8 authored speed, 180°/s hull turn, 40° existing natural-slope profile, 0.45 s acceleration override. Independent compact rotating machine gun, 6 kinetic damage every 0.25 s, range 18, ground units only. Bonus mask 17 (Infantry + Melee) uses the shared all-tags check in UnitState; 1.75× before mitigation, including dual-role infantry carrying both tags, but not cavalry, tanks or purely ranged infantry. No forced target priority, splash, trample or special movement. Price 140 Credits, rating 800 provisional (see BATTLE_RATING.md). Paintable in catalogue-driven editor and benchmark workflows; no purchase roster, recipe, starting army or mode unlock changes. Four-wheel faceted hull with shared faction armor, compact primary turret, LOD0/1/2, dedicated vehicle icon and shared thumbnail path. Static wheels, no new track/exhaust/hover systems. Reuses MinigunRound tracers, bounded glow, sparks and shield ricochets; casing scale 0.25 uses shared mounted casing emitter and suppresses new casings at Reduced/Minimal. No persistent or navigation-blocking wreck. General death feedback, slope/tilt, spawn/reinforcement and cleanup reuse existing ground paths. Source review only; Godot compilation, muzzle/ground alignment, actual LOD triangle counts, preview/deployment/save/reload and combat/performance acceptance remain owner checks.
