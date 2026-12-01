# Visual effect authoring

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
