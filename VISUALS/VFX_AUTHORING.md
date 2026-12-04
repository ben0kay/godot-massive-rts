# Visual effect authoring

## Mandatory reuse-first workflow

Read this guide when creating or materially changing a [unit](../GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md) or [building](../WORLD/BUILDINGS/BUILDING_AUTHORING.md) that uses visual effects. The shared providers below are the default. For a different appearance (including color, size, intensity and timing), select or author a typed style, not another effect implementation. Save reusable presets as resources and unique looks as embedded subresources; do not mutate shared projectile or style assets unless the change is intended for every consumer. Preserve legacy defaults when optional styles are unset. Compile once, emit at the existing accepted gameplay event, keep gameplay data independent, and respect caps, switches and applicable quality policies.

The current six typed families are ShockwaveStyle, ExplosionBurstStyle, MuzzleFlashStyle, TrailStyle, SmokeStyle and ContactEffectStyle. The owner-specific assignment fields are listed below. Some consumers share a style type but have different actual geometry, default palette, flags or supported parameters. Inspect the live emitter before assuming support. Do not add new VFX infrastructure just to recolor or resize an existing effect.

A projectile impact ring is assigned through ProjectileDefinition.ImpactShockwave; direct unit or building ability pulses do not currently have a universal exported ShockwaveStyle field. For a requested non-projectile effect at an existing event, reuse the battle-local ShockwaveRenderer and its compiled style API. If a typed authoring field is needed, connect it to the appropriate existing owner and compile path within approved scope; do not add a fake projectile or change gameplay radii. Inspect which EmitImpact overload is appropriate, since it admits effects into the shared ring/burst/chip pool. Do not assume an impact is a ring-only event.

For example, a 2.5-unit emitted reference radius with a blue ShockwaveStyle (FactionBlend 0, FinalRadiusScale 1.5, Duration 0.65, Opacity 0.85) displays a ring reaching 3.75 units without changing the actual damage or shield radius. This is a parameter example, not a new asset or a new ability.

For handoff, report the existing provider, assigned resource/field, tuned values, trigger, applicable master switches and LOD behavior, and any unsupported path. Use Entity Editor → Effects for supported previews; not every style has an isolated preview. Reload the battle after changing compiled styles. Do not claim runtime acceptance unless tested.

VFX-MODULAR1 starts with the shared shockwave ring. Use the projectile's
`ImpactShockwave` resource for an impact look. Broadside Artillery uses
`BroadsideWarhead.tres` as a working example. Projectile catalog compilation
takes a snapshot of the style. Reload the battle after changing the resource.

| Field | Default | Meaning |
| --- | --- | --- |
| InitialRadiusScale | 0.08 | Starting ring radius relative to the emitted radius |
| FinalRadiusScale | 1 | Ending ring radius relative to the emitted radius |
| Tint | White | Base ring colour. Use Opacity to author transparency. |
| FactionBlend | 0.22 | Share of source faction colour when one is supplied |
| Opacity | 1 | Starting opacity. Use zero to hide the ring. |
| Duration | 0.35 seconds | Ring lifetime. Expansion is linear and opacity fades as 1 − progress². |

A projectile without a style uses legacy defaults. The emitted reference radius
for damaging projectile impacts comes from the projectile's blast radius.
Adjust the style multipliers for visual tuning. The burst and chips keep their
original size, timing, palette and shader. Rally continues to use its own colour
rule. The legacy `ShowExplosionVisuals` switch still controls projectile impact
ring and flash emission. Fire, craters and scorch keep their existing controls.

## Working example

From code that already holds the battle-local `ShockwaveRenderer` instance:

```csharp
rings.EmitImpact(position, 2.5f, ShockwaveVisual.Neutral);
rings.EmitImpact(position + Vector3.Right * 6f, 2.5f, ShockwaveVisual.BlueEnergy);
```

These two rings use the same geometry, material and instance buffer. Colour is
per instance. For a reusable authored preset, save a `ShockwaveStyle` as a
`.tres` and assign it to one or more projectile definitions. For an individual
projectile, use an embedded subresource. An existing effect provider and shader
require no edits when changing this style. Preview the examples using
**Entity Editor → Effects**. Play / restart applies the current controls.
Broadside reads the same resource as the battle. Preview changes are transient.

## Existing providers

| Family | Current owner and authoring path |
| --- | --- |
| Ring, burst, structure chips | `ShockwaveRenderer` uses one bounded impact pool, with separate ring, burst and chip batches. Projectiles, rally, melee and structures use the existing battle-local renderer. |
| Launch flash, glow, trails and flight smoke | `ProjectileLaunchEffects` and `ProjectileSmokeWake` use the projectile render path. Set `UseLaunchEffects`, `LaunchEffectScale`, `UseGroundGlow` and `UseFlightSmoke` on compatible projectile definitions. |
| Persistent smoke | `MuzzleSmoke` owns an existing bounded provider used by damaged structures and other callers. Preserve each caller's emission cadence. |
| Fire, scorch and craters | `BattlefieldFireEffects` and `ScorchMarks` use the battle ground-effects path. Projectile definitions already expose fire and crater controls. |
| Melee, bullets and shield contacts | `MeleeEffects` and `ShieldRicochetEffects` retain their specialized pooled geometry, palettes and contact placement. |
| Casings, tracks and dust | `ShellCasingEffects`, `TreadMarks` and `CavalryDust` consume firing or movement data. `UnitEffectLod` already handles eligible casing suppression. |
| Sustained mobile beams | `SustainedBeamStyle` (optional typed resource), `SustainedBeamEffects` pooled persistent presentation via the existing ProjectileRenderer; shared RailgunBeam shader, style width/tint/intensity/impact flare; gameplay radius and damage cadence separate. Main beam remains readable at Minimal LOD; impact flare suppressed. Effects preview integration deferred. |
| Death fragments and beams | `DeathEffectRenderer`, `PrismBeamEffects` and `BeamGroundGlow` retain their specialized draw and timing paths. |

When another effect needs configurable appearance, add a typed style to its
existing provider and resolve it during catalog compilation. Extend the editor
with the provider's supported controls and an isolated preview pool. Audit
instance channel assignments before changing a shader. Share materials across
tints and preserve shader-driven animation. Keep provider-specific limits and
quality rules, with battle reset clearing active instances.

Rings, bursts and chips still share the existing 256-entry impact admission
limit and drop new effects when full. Longer rings can hold a slot longer.
The flash and chips stop at their original lifetime even in that case. Tuning
the ring changes no damage, collision, firing timing or status effect.

## Muzzle flash and explosion burst

- Set `ProjectileDefinition.LaunchMuzzleFlash` for the brief camera-facing
  projectile launch flash. `UseLaunchEffects` enables the existing launch path.
  The style scale multiplies `LaunchEffectScale` for the flash only. The flash
  remains tied to the live projectile, so an early impact ends it. Defaults are
  scale 1, duration 0.10 seconds, intensity 1 and amber tint.
- Set `BuildingDefinition.WeaponMuzzleFlash` for the separate directional
  flash drawn by a tower's weapon renderer. It uses the same style resource
  and multiplies the existing weapon-specific size. An unset style preserves
  the tower's white/cyan palette and 0.16-second duration. An explicit tint
  modulates that palette. Ground illumination retains its own settings.
- Set `ProjectileDefinition.ImpactBurst` for the camera-facing impact burst.
  Defaults are scale 1, duration 0.35 seconds, intensity 1 and the legacy warm
  or faction palette. Enable `OverrideTint` to select a specific colour.
  Burst scale is relative to the original visual extent. The burst has its
  own clock alongside the ring and structure chips.

Styles compile at catalog creation. Zero scale or intensity suppresses the
corresponding visual. Style fields do not change collision or damage. Broadside
shows the projectile configuration using legacy-equivalent values. Entity
Editor → Effects previews the projectile muzzle flash and the impact burst
through the production paths. The directional tower flash has separate geometry.

## Trails and smoke

Existing emitters use legacy-equivalent compiled styles when their optional
resources are empty. Broadside Warhead contains embedded examples. Compatible
units and buildings pick up the shared paths without duplicate resources.

| Authoring field | Visual path |
| --- | --- |
| Projectile `LaunchTrail` | Launch ribbon. Use `UseLaunchEffects` as before. Style controls width, intensity, length and optional tint. |
| Projectile `FlightSmokeStyle` | Distance-spaced flight wake. Keep `UseFlightSmoke` and `UseLaunchEffects` enabled. |
| Projectile `LaunchSmokeStyle` | Smoke at the successful projectile launch point. |
| Unit `WeaponSmoke` | Extra firing smoke already emitted by tanks and roof weapons. |
| Unit `AircraftTrail`, `AircraftExhaustSmoke`, `AircraftCrashSmoke` | Wingtip lines, existing bomber exhaust and crash puffs. |
| Unit or building `InterceptorTrail` | Guided missile ribbon lines on the existing AA launch paths. |
| Building `WeaponSmoke` | Existing AA launch puffs. |
| Building `DamageSmoke` | Critical-damage and destruction puffs on the existing structure feedback path. |

Smoke tint modulates the legacy palette. Opacity, size, lifetime, spread and
rise are multipliers. EmissionRate applies to distance-spaced projectile wakes
and aircraft crash smoke. Other smoke emitters retain their existing cadence,
including the sampled damaged-building budget. Use zero opacity or size to
suppress smoke. Wingtip and guided missile trails use line meshes with a fixed
line width. Their style controls tint, intensity and length.

The Effects preview uses the production Broadside ribbon and flight smoke and
includes a dark building-smoke preview. The existing pools, shader animation,
terrain and hit checks remain in the same paths. Wreck/fire smoke that shares
the puff renderer inherits its legacy style.

## Impact sparks and shield ricochets

Assign a reusable `ContactEffectStyle` to a projectile's `ImpactSparks`
or `ShieldRicochet` field. Tint modulates the existing spark or tracer palette,
including the ricochet's faction tint. Scale, opacity and lifetime are
multipliers. All values default to one with white tint. Zero opacity or scale
hides the effect. For example, a new projectile can use a cyan-tinted spark
style with scale 1.2 and lifetime scale 1.5.

The spark style is used on the existing direct-hit contact path. The
projectile needs `ShieldRicochetEnabled` and a non-explosive flight for unit
shield tracers. Light projectile hits on structure domes use their existing
tracer path and read the same style. These settings change presentation only.
Existing cooldowns and batch limits still apply.

## Ground glows

Use a reusable `GroundGlowStyle` for an existing projectile ground streak or a
tower launch halo. Enable `UseGroundGlow` and set `GroundGlow` on the projectile.
The streak follows the projectile near the ground, using the existing terrain
and water checks. Set `LaunchGroundGlow` on a projectile tower to style its
stationary launch halo. The existing indirect-fire halo uses the legacy style
when the field is empty. Direct-projectile towers opt in by assigning a style.

Scale and intensity multiply the existing defaults. Enable `OverrideTint` to
use the authored RGB instead of faction colour. Zero scale or intensity
suppresses the effect. `DurationScale` applies to the tower's 0.32-second halo.
Travelling glows follow projectile lifetime and have no separate timer. Both
use the existing bounded batches and shared additive shader.
