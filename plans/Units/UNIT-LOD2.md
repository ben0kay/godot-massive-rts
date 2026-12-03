# UNIT-LOD2 — Shared adaptive cosmetic effect policy

**Status:** Completed (source implemented) — awaiting owner visual and performance validation.
**Scope:** Shared zoom-dependent effect policy and ONE reference integration: standard Tank (`tank`) cosmetic shell casing emission. Codex does not redesign the full suite of effects. Regular ChatGPT will opt other effects and types in one at a time. UNIT-LOD1 is recommended first for the shared camera scale; effect policy remains independent of mesh asset availability and mesh debug override.

## 1. Read and inspect
Read AGENTS.md and mandatory root documents, unit implementation standard, VISUALS/authoring.md and feedback docs, plans/Units/UNIT-LOD1.md, plans/Scenery/SCENERY-LOD1.md, strategic plan sections. Inspect ArmyRenderer, UnitVisualConfig, HitFeedbackSystem, current Tank weapon launch and casing pool, relevant projectile launch paths, existing effect caps/toggles, camera/battle initialization and debug/performance paths. Trace accepted shots to casing allocation and pool update/upload. Determine which feedback fields are purely visual before gating them.

## 2. Shared policy
Use cached shared orthographic projected scale and per-type reference size where appropriate, actual smoothed zoom, configurable thresholds and hysteresis consistent with UNIT-LOD1. No per-event projection or extra per-unit scans. Derive requested quality independently of resolved mesh tier so a unit without LOD meshes can later opt into effects.
| Quality | Long-term intention |
| --- | --- |
| Full | Existing configured effects and caps |
| Reduced | Registered subpixel effects simplified or suppressed |
| Minimal | More registered cosmetic details suppressed |
| Strategic | Future strategic-view policy; separate milestone |

Use a small reusable cached query/registration contract for effect kind and optional stable unit type/context, consistent with existing config. Unregistered effects are unchanged. Adaptive quality can reduce work but never force an authored/master-disabled effect on. Unsupported cameras use Full. Do not introduce a global event bus or modify every effect caller.
Future optional integrations include muzzle smoke, tracks, footsteps, gait, decorative recoil/rocking, fake unit shadows, cracks, engine trails, particles and cosmetic fragments. This list is NOT implementation authorization. Keep readable hit/selection/order feedback and actual projectiles.

## 3. Reference Tank casing gate only
Wire standard Tank shell casing emission into the shared policy. Full matches existing configured behavior; Reduced and Minimal stop NEW Tank casing emissions. Other units and structures using the same pool remain unchanged; no global pool disable. Gate before allocation, cosmetic randomization and upload work where safe. Preserve existing launch success, cannon/minigun timing, projectile, damage, gameplay RNG, authored casing toggle/port/scale, independent aim and recoil. Existing casings expire under their current bounded lifecycle; no stale backfill when zooming in. Do not redesign the shared pool solely to clear existing Tank entries. Keep other emitters functional; when a shared pool is empty it should idle under existing lifecycle.

## 4. Gameplay and lifecycle guardrails
Never skip authoritative hit/launch/death events, targeting, movement, navigation, LOS, collision, actual projectile simulation, weapon aim, shield mechanics, wreck/blocker lifetimes or selection. No change to simulation RNG or tick rate. Do not disable feedback state needed for combat or later visual restoration. Stop unnecessary cosmetic event collection, updates and uploads as early as safe. Hidden is not necessarily dormant; avoid extra work for disabled opt-ins without dropping other consumers' data. Preserve caps, expiry, pause/reset/retry, scene cleanup and actual visibility/concealment. Each later effect integration must define safe transition semantics: stop spawning, expire/clear, or restore from current state. No per-entity nodes or per-frame roster scan.

## 5. Debug and handoff
Add EnableAdaptiveUnitEffects master in appropriate feature resource and independent session Automatic / Force Full / Force Reduced / Force Minimal. Default automatic enabled only for registered effect rules. Master-off or Force Full restores existing configured effects, not disabled effects. Define precedence and thresholds. Existing mesh controls remain independent. Use existing debug panel; cheap effective quality, opted-in rules, suppressed emission counter and existing active pool stats, SHIFT+F4 where practical. No new full-scene telemetry.
Document exact config/API/files and Tank casing example so future regular ChatGPT can add a single requested effect/type without editing shared policy. Explicitly list all other effects as not migrated. No broad shader/pool/animation rewrite.

## 6. Acceptance and delivery
Full/disabled matches legacy Tank casing behavior; Reduced/Minimal suppress only standard Tank emissions, including with mixed-roster/tower pools. Verify reversible zoom, existing disable toggles, actual shots and damage, pause/retry/cleanup. Owner compares Full vs Reduced at identical camera/seed/settings in Tank firing benchmarks; report actual measurements only. One pilot is not a claim of full-roster improvement. Minimal source review, one practical basic build if available; update docs/devlog/status, commit/push main. No unrelated effects or meshes.
