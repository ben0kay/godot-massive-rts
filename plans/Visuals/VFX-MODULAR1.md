# VFX-MODULAR1 — Shared Parameterized Visual Effects

**Status:** Completed (original VFX-MODULAR1 shockwave, preview and authoring scope source implemented) — owner validation pending. Later provider migrations have independent scope; see live VFX authoring guide.
**Repository:** ben0kay/godot-massive-rts | **Branch:** main | **Engine:** Godot 4 .NET / C#
**Review baseline:** 863b140 (Codex review); recheck current main before implementation.

## Objective

Make existing visual effects reusable with caller-specific cosmetic parameters. Units, buildings, projectiles and scenery should reuse shared providers rather than duplicate rendering logic. Neutral white/grayscale geometry and per-instance tint are preferred where appropriate. Preserve natural colours for smoke, fire, brass and debris. Keep specialized providers, existing pools and efficient runtime execution. This plan supersedes the earlier broad VFX proposal: implement only the first shockwave migration now when authorized; subsequent providers and broader features are separate follow-ups.

## 1. Mandatory reading and audit (VFX-AUDIT1)

**Status:** Completed (source implemented) — awaiting owner validation.

Read AGENTS.md and all required root documents in full, VISUALS/authoring.md, VISUALS/FEEDBACK/README.md, GAMEPLAY/PROJECTILES/README.md, relevant building and Entity Editor documentation, and UI/SciFi/README.md. Inspect actual source and resource references on current main.

Audit ShockwaveRenderer.cs, ExplosionBurst.gdshader, ProjectileDefinition, ProjectileCatalog, ProjectileSystem, BroadsideWarhead.tres and the Broadside Artillery Tower definition. Trace all relevant impact paths and existing ring, burst, chip and rally behavior. Codex's review found no separate Precision Artillery definition; use Broadside Artillery as the production example, not Precision Artillery.

Also inventory ShellCasingEffects, ShieldRicochetEffects, ScorchMarks, MeleeEffects, CavalryDust, TreadMarks, BattlefieldFireEffects, DeathEffectRenderer, ProjectileLaunchEffects, ProjectileSmokeWake, MuzzleSmoke, PrismBeamEffects, BeamGroundGlow, UnitEffectLod and relevant shaders. Record existing callers, parameters, hard-coded appearance, ownership, pooling, tint channels, quality policy and potential duplication. Audit these now but do not migrate them in this milestone. WeaponEffectDefinition describes gameplay effects, not cosmetic VFX.

## 2. VFX-SHOCKWAVE1 — First production migration

**Status:** Completed (source implemented) — awaiting owner validation.

### Authoring and runtime data

Add an optional typed shockwave ring override to ProjectileDefinition, compile it through ProjectileCatalog into compact runtime data and propagate it through relevant ProjectileSystem impact paths. Use BroadsideWarhead.tres as the production example. Preserve existing projectile variants, radius scaling and catalog identity semantics; verify the override survives registration/compilation. Null/unset overrides must preserve legacy behavior, including existing faction tint and radius derivation. Do not require a separate preset resource for each entity.

First-pass ring parameters only:

- Initial radius.
- Final radius.
- Tint (neutral white supported).
- Faction blend.
- Opacity.
- Duration.

Define units, defaults, valid ranges and override precedence; validate finite values at compilation. Use explicit optional semantics so zero values are not mistaken for missing values. Keep current expansion/fade behavior. Defer thickness and custom curves until a concrete effect needs them.

### Separate ring from burst

ShockwaveRenderer.Emit currently drives ring, flash and optional structure chips from one event. Give the ring independent cosmetic settings and lifetime/progress while retaining the existing burst/chip radius, timing, positions, faction and rally behavior. Preserve existing event admission and pool lifecycle; ensure independent lifetimes cannot prematurely remove another component or leave stale instances. Retain compatible calls for existing users. Do not change explosion shader in this pass: its instance colour alpha already selects a faction-tinted palette. Do not pass ring opacity into burst palette data.

### Rendering and performance

Reuse the existing 256-entry shockwave pool, its drop-new-on-full policy, neutral white ring mesh/material and per-instance colours. Neutral white, legacy Broadside and blue energy must share the same ring material and batch. Preserve actual Broadside default appearance including faction blend. Keep existing quality controls and UnitEffectLod shell-casing policy. No new per-effect nodes, materials per tint, global event bus, reflection, repeated string lookups or unbounded allocations. Keep existing reset/clear and scene ownership. Reuse existing master toggles; document any necessary new substantial optional feature toggle according to CodePreferences.md.

### Gameplay isolation

ProjectileSystem already separates damage resolution from the visual call per Codex review. Apply ring overrides only to the cosmetic request after authoritative resolution. Do not modify damage, splash radius, collision, terrain interception, targeting, firing cadence, knockback or status effects. Visual radius may default to gameplay radius but must never feed back into it. Check all relevant impact paths for consistent behavior without duplicate emissions.

## 3. ENTITY-VFX1 — Small Effects tab

**Status:** Completed (source implemented) — awaiting owner validation.

Reuse the existing Entity Editor viewport, camera and shared sci-fi UI. Add exactly three initial entries: Neutral White, Broadside (actual production configuration), Blue Energy (preview only). Provide Play, Loop and controls for initial/final radius, tint, faction blend, opacity and duration. Use actual production ShockwaveRenderer with isolated preview pool/state, not a duplicate shader or renderer. Preview edits are temporary unless explicitly saved through an existing authoring workflow; do not mutate live resources or battle settings. Stop looping and clear preview effects on tab exit/reset. No new EMP weapon.

Defer the full browser, preset library, attached unit/building previews, and additional effect providers until a second provider needs the same workflow.

## 4. VFX-AUTHORING1 — Documentation

**Status:** Completed (source implemented) — awaiting owner validation.

Create VISUALS/VFX_AUTHORING.md and link from the relevant visual authoring guide. Document exact projectile resource fields, defaults, units, override precedence, catalog compilation, supported impact paths and a working Broadside example. Show how another projectile can request a larger or differently tinted ring without changing renderer code, damage, burst or chips. Explain neutral materials, per-instance colour, pool ownership and capacity, preview usage and when a new provider is genuinely required. Record audit findings and deferred items. Update relevant feature README and append devlog.md in the implementation commit.

## 5. Acceptance and minimal validation

- Existing unset/default resources preserve legacy ring, flash, chips and rally appearance/timing.
- BroadsideWarhead resource can configure a different ring colour, radius or duration without altering damage, collision, flash or debris.
- Neutral, Broadside and blue rings share material/batch; no explosion shader changes.
- Ring lifetime can differ from burst/chip lifetime without premature cleanup or stale instances.
- Existing pool cap of 256 and drop-new policy remain intact; clear/reset works.
- Effects tab uses production provider with isolated state and supported controls.
- Future compatible projectile shockwave changes require resource configuration only, not renderer changes.
- Review diff, run one basic dotnet build if practical and one focused smoke check covering compiled overrides, independent lifetimes and gameplay separation. Report actual checks and limitations. Leave live appearance and FPS comparisons to owner Godot playtesting; no extended benchmark or regression suite.
- Commit and push to main following repository instructions when implementation is authorized.

## 6. Deferred follow-up milestones (not authorized by this first pass)

**Status:** Later source work implemented typed explosion burst, muzzle flash, trail, smoke and contact styles. See [live VFX authoring guide](../../VISUALS/VFX_AUTHORING.md) for actual supported consumers; do not infer every deferred feature or emitter is complete.

Migrate other providers individually after audit, only where a concrete content-authoring need exists: muzzle flashes, explosion bursts, smoke/trails, sparks, ground glows, scorch marks, casings, debris, beams, melee and scenery feedback. Use typed provider-specific parameters and compatibility defaults. Prefer existing shared materials and instance tint. Keep projectile-owned impact settings on projectile definitions; use unit/building overrides only where logically appropriate. Consider lightweight battle-local shared access or optional presets only if repeated integrations justify them.

Defer ring thickness/custom curves, full effect browser, preset library, entity-attached previews, distance culling, priority, strategic suppression and animation cadence changes until concrete need. Preserve existing quality policies first. No universal VFX engine, new gameplay mechanics, broad folder moves or wholesale provider migration.

The first milestone is complete at source implementation plus focused validation; owner visual/performance acceptance remains separate.
