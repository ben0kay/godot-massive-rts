# Locomotion and Walker Foundation — Revision 4 (static separation exemptions)

**Date:** 2026-12-03 · **Status:** LOCOMOTION1 and CLEARANCE1A source implemented · **Repository:** ben0kay/godot-massive-rts

This revision supersedes the dynamic height-aware clearance design in revisions 1–2. It follows the owner's clarification: only the tall unit should author the pass-over behavior, but the smaller unit must also ignore the tall unit for physical crowd movement. The interaction is mutual; its authoring is one-sided. Prefer the cheapest sufficient abstraction for a massive RTS, even if legs occasionally visually intersect infantry or the body clips smaller units on uneven terrain.

This roadmap is not authorization to implement a milestone, change existing unit balance or create a production Strider. Historical revision 2 remains available in Git history (commit `3ade8cf681e1a6e0285a9a6864044b6c5096c1ed`).

## 1. Owner direction and scope

Tall, spindly-legged walkers can share XZ space with much smaller ground units. Their main bodies are elevated and legs are cosmetic. A small walker behaves like an ordinary unit unless explicitly authored otherwise. Both friendly and hostile smaller ground units can pass through the tall unit's horizontal footprint without either participant pushing, yielding to, or steering around the other solely because of crowd occupancy. This does not change their ability to fight one another, follow orders, occupy legal terrain, or interact with other units.

Give walkers better terrain traversal through existing per-type MaximumSlopeDegrees and a possible independent uphill slowdown override. Do not tie slope mobility to pass-over capability. A large footprint still matters for navigation, bridge width, cliffs and solid obstacles. No extra terrain clearance mechanism is required to let infantry pass underneath on hills: accept occasional visual intersections as a deliberate abstraction.

### Removed from the core design

- Dynamic body height and undercarriage height comparisons, terrain-Y/support envelopes, clearance margins and terrain-dependent eligibility.
- Per-unit physical-height overrides or new mandatory data on infantry.
- CLEARANCE1B's uneven-terrain fit/transition algorithm, its associated sampling and any overlap recovery triggered by changing ground height.
- Individual foot collision, per-leg navigation, IK and new physics bodies.
- A new universal collision mask or separate targeting/navigation grid.

Existing authored Height and SizeMultiplier continue to serve their current purposes. No new height property is required for static exemptions. Optional future authoring tools may help visually estimate appropriate clearance, but do not automatically infer a runtime rule from mesh height or LOD.

## 2. Preparation and live source context

Before each authorized implementation read [AGENTS.md](../../AGENTS.md) and its mandatory root documents in full, [lessons learned](../../lessons-learned.md), [Unit Creation Standard](../../GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md), [simulation guide](../../GAMEPLAY/SIMULATION/README.md), [navigation guide](../../GAMEPLAY/NAVIGATION/README.md), [visual authoring guide](../../VISUALS/authoring.md) and relevant combat/terrain guides. Related plans: [Movement Lab](MOVEMENT-LAB-ROADMAP.md), [lab separation roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md), [production movement optimization](MOVEMENT-OPTIMIZATION-ROADMAP.md), [natural terrain](NAV-AND-NATURAL-TERRAIN-ROADMAP.md), [navigation responsiveness](NAV-RESPONSIVENESS1.md), [unit concepts](../Unit%20ideas/README.md). Recheck the latest main and any intervening movement work; coordinate changes without absorbing or disrupting other experiments.

Focused source inspection at main `da0560c6169e02514c0154b86059a0b7bb3dc91a` confirms:

- `GAMEPLAY/UNITS/DEFINITIONS/UnitDefinition.cs` already has SizeTier (fractional values supported), Height, SizeMultiplier, FootprintRadius and MaximumSlopeDegrees. Extend the shared definition/compiled catalogue once, preserving stable IDs, indices and saves.
- `GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs` has Original and ParallelA3 backends, bounded Scan/ScanRange and Resolve. Resolve checks strong enemy contact before the ordinary trample/yield branch. A skip only in the normal branch would fail for enemies. Both backends must use the same policy; parallel workers only read immutable compiled data and use their existing accumulators. Preserve fallback after worker failure.
- `HardSeparation.cs` uses Fits/FitsStep, accepted positions, repacking and recursive yielding. Fits presently receives a point and radius, not mover identity. Hard-mode support needs consistent pair eligibility throughout these paths, not a single isolated change.
- `LABS/MOVEMENT_LAB/LabOptimizedSeparation.cs` has uniform and mixed pair-math fast paths; its uniform check compares radius and mobility, which would miss two types with different exemptions. Preserve solver IDs and worker controls; qualify uniform dispatch correctly.
- Previous revision's source inspection found `TrampleSystem.FindContact` / charge movement independently query swept XZ contacts and can damage/shove; IgnoreSeparation is not its damage gate. `UnitState.IsAirborne` includes temporary geothermal launches. Inspect actual current handling before implementation.
- Previous revision's source inspection found `UnitState.SlopeSpeedFactor` uses directional grade, a 0.02 grade dead zone, a 20° uphill saturation angle, tier-derived 20–50% cap and up to 10% downhill bonus. Reuse the live curve, not a new slope model.
- MOVE-PROD has independent selectable production experiments including traversability caching, redundant obstacle queries and separation terrain acceptance. Static unit compatibility must not be confused with obstacle clearance or change these experiments' defaults or results.

These are targeted source observations, not a complete call-site audit or implementation result.

## 3. Minimal authoring and compiled rule

### 3.1 Single optional property

Proposed name (adapt to repository conventions): `PassOverMaximumTier`, fractional tier value, default 0 (disabled). Only the elevated unit needs to set it. Ordinary units receive the inherited disabled default and do not need their resources rewritten. Preserve the live tier field and all existing footprint, height, slope, mass, shove and trample semantics.

Example: a Tier 5 Strider may set PassOverMaximumTier = 2.0, allowing basic and specialist infantry of tier 2 or below to share its footprint. A later Tier 7 machine might allow up to Tier 3. These are illustrative, not approved unit settings. A short Tier 3 Mantis can leave the field disabled.

Validate finite nonnegative values, support existing half tiers, and require a positive cap to be strictly below the owner's own SizeTier. Invalid values emit an authoring diagnostic and make the type ineligible on both sides of an exempt pair. An invalid cap must never turn an opted-in type into an ordinary pass-under partner. Do not add tag masks, arbitrary exception lists or multiple collision layers in the first pass. Consider those only if actual future units demonstrate the need.

### 3.2 Mutual pair eligibility, one-sided authoring

Proposed first rule, evaluated at catalogue compilation (not in a per-pair terrain query):

```text
CanPassOver(a, b) =
    a and b are ground types
    AND both types have valid cap authoring
    AND a.PassOverMaximumTier > 0
    AND b.PassOverMaximumTier == 0
    AND b.SizeTier <= a.PassOverMaximumTier
    AND b.SizeTier < a.SizeTier

IgnoreCrowdPair(a, b) = CanPassOver(a, b) OR CanPassOver(b, a)
```

The conservative first design keeps all opted-in elevated types solid against each other, even if they have different tiers. An elevated unit passing over another elevated unit is a possible later design, not an implicit consequence of high tier. The rule is symmetric, independent of pair order, faction, target, position, movement direction, height, slope, LOD and animation. It applies at all individually legal terrain positions, including slopes. No terrain-dependent pair-state changes or clearance transition handling.

| Pair (illustrative) | Result |
| --- | --- |
| Tier 1 infantry / Tier 1 infantry | Normal |
| Tier 5 Strider cap 2 / Tier 1 infantry | No mutual crowd separation |
| Tier 2 infantry / same Strider (reversed order) | No mutual crowd separation |
| Same Strider / Tier 2.5 Jackal | Normal |
| Same Strider / Tier 4 Tank | Normal |
| Two elevated opted-in units | Normal |
| Ordinary short walker / infantry | Normal unless one explicitly meets the exemption rule |
| Air unit / ground unit | Existing domain rules, unchanged |

Authoring cap is intentional abstraction, not geometric proof. Owners should set it to match the visual design and test size-tier edge cases. A low-tier but unusually tall unit could visually clip; do not fix this by secretly adding runtime height checks. If that becomes a real roster problem, consider author-time validation or an explicit type/category exclusion in a later approved milestone.

### 3.3 Cheap runtime implementation

Compile a small symmetric type-pair table or equivalent immutable per-type bitmask at catalogue/battle initialization. Reuse existing type indices and pair-math paths where suitable; choose the simplest measured representation, not a new system. Table is O(type count squared), never O(unit count squared). Do not allocate per-soldier lists, per-pair state or query heights. A direct compact lookup is sufficient. Compile only if useful; retain a disabled/no-exempt-pairs fast path. Avoid adding a per-candidate check to ordinary-only battles where practical; if the catalogue includes walkers but none are deployed, prefer existing deployment/type bookkeeping, not a new per-tick population scan. Any active-type optimization must handle reinforcements/death/reset correctly; a simpler battle-lifetime conservative flag is acceptable if measured overhead is negligible.

Candidate budget/order and solver math stay unchanged initially. Skip exempt pairs before push/contact/yield calculations in both pair directions. Count candidate enumeration as before; the skipped pair may still consume a budget slot. A dense ring of exempt infantry must not prevent necessary collisions with nearby solid units beyond the solver's existing quality limits. Test explicitly. If this creates starvation, first measure, then optionally approve bounded budget-aware filtering; do not scan indefinitely to fill a contact quota. No grid rewrite or split crowd index in the core plan.

Feature off, unsupported mode and absent exemption data must preserve baseline behavior, worker selection, geometry and correction math. If the authoring/master config changes, rebuild on restart or another already-supported safe battle preparation boundary. No live enabling/disabling while exempt footprints are overlapping. Never mutate the compiled table during a parallel scan.

## 4. Behavioral boundary — crowd occupancy, not combat or terrain

| System | Contract |
| --- | --- |
| Normal / strong enemy separation | Ignore mutual correction for exempt pairs; no penetration push, contact-count weight or allied yield due to the exempt pair. |
| Local crowd avoidance / yielding / physical movement blockers | Same symmetric policy where those paths exist. Infantry do not have to know about walkers through their own authored fields or special-case AI. Inspect all actual call sites; do not invent a new avoidance system. |
| Other pair contacts | Preserve ordinary separation, displacement resistance, tier and collision quality. |
| Hard separation | Same exemption throughout Fits/FitsStep/repack/yield only in separately accepted hard-mode integration; otherwise disable the feature for that mode with a clear reason. |
| World obstacles and support | No changes to slope limits, forest crush, marsh, roads, wrecks, cliff/water/wall/bridge access, terrain clipping or map boundaries. Use ordinary movement fields and footprint checks. |
| Targeting, melee, ranged, projectiles, splash, shields, selection | Keep both units in existing spatial indexes. Do not use crowd exemption as a targeting/attack mask or globally drop one type from the grid. Both may fight as usual, including same-XZ cases. |
| Charge/trample | No automatic damage or shove from pass-under. Preserve intentionally authored existing combat actions unless separately approved; audit independently of separation. First walker reference is non-trampling. |
| Spawn/deployment | Existing strict placement may remain a documented conservative authoring restriction. No need for overlapping starting placements to prove movement. Reinforcements must use the compiled rule. |
| Air / temporarily airborne ground units | Existing domain and geothermal airborne gates remain authoritative; no new treatment as flying units. |
| Visuals | Feet and occasional overlap/clipping are an intentional cosmetic approximation. Do not alter authoritative position/terrain support for this illusion. |

Distinguish an actual attack, attack pursuit and mere physical avoidance: units may still stop to attack an enemy under/above them. Clearance does not mean they ignore their enemy as a target. If a melee or charge code path relies on XZ contact for damage, report and resolve any critical conflict before production activation. No accidental invulnerability, same-center normalization errors, duplicate hits, or automatic stomp. No new minimum range or elevated hit-volume system required for the initial rule unless the compatibility audit discovers a genuine blocker.

## 5. Staged roadmap

LOCOMOTION1 and CLEARANCE1A are **Source Implemented**. Later milestones are **Planned** and CLEARANCE1B is retired. Retain existing identifiers to avoid confusing historical conversations.

### LOCOMOTION1 — Minimal pass-over authoring foundation

Implemented in the Godot Inspector under Movement and compiled into a dormant runtime catalogue lookup. Invalid caps fail solid on both sides. The catalogue keeps the lookup unallocated when no pairs qualify.

Add optional PassOverMaximumTier or equivalent in the existing ground definition/compiled catalogue. Validate caps and domain; preserve default zero and existing authored units/maps. Expose in existing Entity Editor/Inspector paths as appropriate, with clear wording such as "Ignore crowd separation with ordinary ground units up to Tier X (mutual; combat unaffected)." Show effective cap/type-pair result in authoring tools only if cheap. Prepare the symmetric table/helper once, using synthetic examples; no active gameplay change or new production unit. No new locomotion profile resource, physical-height override, dynamic clearance state or terrain system.

Acceptance: old data behaves identically; type table handles disabled, fractional threshold, invalid values, lower/higher/equal tiers, pair order and two enabled types. No per-tick work from dormant authoring. Keep stable IDs, runtime indices, save compatibility and definition scale unchanged.

### CLEARANCE1A — Static mutual exemption in Movement Lab

Source implemented. Select **Walker passage and solid blockers**, then change **Mutual walker pass-over** between matched fixed-tick captures. Original, A.1, A.3 and A.3.1 use the immutable deployed type-pair lookup. Final overlap samples report solid and permitted overlaps separately. Owner gameplay and timing validation pending.

Depends on LOCOMOTION1. Add an independent clearance toggle, default off, to the lab, with test-only ordinary short units, a short walker proxy and a tall walker proxy. Extend only the necessary lab definition/editor/snapshot/fingerprint fields. No real walker or production behavior. Test Original and A.3 with the same rule and existing solver choices, including the uniform path when radii/mobility match but exemptions differ; don't invalidate ordinary uniform fast paths. One shared pair decision, no new solver. Keep existing worker counts and deterministic bounded candidate windows.

Prove mutual passage on flat ground first, then repeat on existing slope/uneven/obstacle test cases **without adding a different algorithm**. Both factions, stationary and advancing, either scan order, coincident centers, solid blockers nearby and ordinary/ordinary contacts. In this first lab pass, place a solid tank beside a tall walker surrounded by exempt infantry and confirm the existing candidate window still catches the tank contact. Measure any starvation before proposing a budget change. Maintain independent overlap diagnostics, counting permitted overlap separately from actual penetration.

### CLEARANCE1B — Retired: dynamic uneven-terrain clearance

Removed from the implementation sequence. The owner prefers static crowd compatibility; no vertical measurements or special transition system on slopes. Sloped terrain remains an acceptance scenario for CLEARANCE1A/2 and CLEARANCE3A, not a second mechanic. Do not implement previous revision's terrain support/height envelope logic under this milestone.

### CLEARANCE2 — Correctness and performance acceptance

Depends on CLEARANCE1A. Use identical fixed-tick snapshots, backend/worker count, seed, catalogue, terrain, count, separation settings, capture duration and profiling. Compare disabled vs enabled with the exact mixed roster; ordinary-only enabled vs baseline; also mixed catalogue with no deployed opted-in types, a few tall units among thousands, and dense walker/infantry crowd with nearby solid tanks/walkers. Include 100-unit correctness, 1k/2.5k and 5k mixed sustained movement/combat-off, plus mixed combat as needed; 10k optional stress, not a new production target.

Test slope/bridge/world restrictions, same-XZ combat, strong enemy mode, candidate-budget starvation, death/reset, reinforcement, last capable unit gone, one worker/multiple workers and solver fallback where relevant. No visual foot accuracy requirement. Metrics: total simulation and separation ms/tick, scan/clear/reduction, candidate checks, exempt skips (only profiling if needed), actual contacts, budget hits, illegal penetration, separate permitted-overlap counts, progress, stalls, achieved SIM60 and rendered FPS. Compare matched workloads; label initial vs sustained alive counts; no inferred speedup from differing casualties. Require ordinary-unit behavior and acceptable overhead; savings in mixed armies are a goal, not guaranteed because scanning/grid cost remains.

Owner runs larger benchmarks under minimal validation policy. Document results before production activation.

### LOCOMOTION2 — Optional per-unit uphill slowdown (independent)

Independent milestone with separate approval. Preserve existing slope permissions and existing directional-grade curve. Add optional per-type maximum uphill speed-loss override (inherit sentinel, explicit zero = no uphill loss). Use existing UnitState.SlopeSpeedFactor and validated bounded fractional values; retain the 20° saturation, dead zone, downhill bonus and legacy tier-derived cap unless explicitly changed. At a 45° traversability limit a proposed 25% slowdown cap already saturates at 20° uphill; no new dynamic clearance, no new route field solely for speed cap. Preserve normal surface penalty combinations, navigation permissions, generator and cliff conversion. Test flat, up/down, contour, maximum legal slope and legacy defaults.

### WALKER1 — Shared cosmetic gait foundation (independent)

Independent milestone with separate approval. Reusable authoring for 2/4/6 legs, joint pivots, phase offsets, stride length, lift, body sway and idle posture; single lab proxy/reference asset first. Use existing MultiMesh/material/instance data and movement-driven cheap procedural animation. Avoid individual leg nodes, collision, IK, per-leg pathfinding, per-unit lights or expensive terrain sampling. Use actual movement to avoid moonwalking; plausible feet, not exact foot placement. Simplify gait in reduced LOD and static/simple far LOD; strategic representation and canonical editor preview. Shared faction palette, lighting, damage/death visuals. Physical tier, footprint, exemption and weapon origins never change from animation or LOD. No real roster asset unless separately authorized.

### WALKER2A — Pre-production combat/contact audit

After LOCOMOTION1; must complete before enabling CLEARANCE3A. Review same-XZ melee reach, target choice, projectile origin/hit selection, AoE, shields, charge/trample, attack pursuit/avoidance and selection. Explicit combat remains independent. First pilot walker trample disabled; test existing charging attackers and record whether intentional charge damage or shove is acceptable for an exempt pair. No automatic contact damage. Identify genuine blockers and separately scope minimal fixes; do not invent full 3D combat or apply unrelated balance changes. Preserve existing hit assumptions wherever safe. Critical issues must be closed or feature remain off before playable production trial.

### CLEARANCE3A — Guarded production integration (normal separation)

Depends on owner-accepted CLEARANCE2 and WALKER2A. Add one master switch in existing simulation config, default OFF, restart-applied. Make requested/effective setting and unsupported-mode reason discoverable in existing debug path. Do not change Original/ParallelA3 selection, worker defaults, separation budgets or movement experiment controls. Existing Original and ParallelA3 should use same compiled immutable exemption rule before both strong enemy and ordinary contact response. Keep normal pair math, trample gates and parallel fallback semantics. Audit movement-side crowd blockers, yielding, avoidance, spawn/reinforcement and all occupancy paths; apply the same policy to relevant crowd-only checks, not obstacle validation or target eligibility. No extra per-pair height/terrain/physics query. No special-case logic in individual infantry.

For first production rollout support normal separation with both backends; Hard is explicitly unsupported until CLEARANCE3B, with feature effectively off for that battle and reason shown; Off keeps its existing behavior. Restart when changing effective policy or hard-mode applicability, rather than switching overlapping units into collision mid-battle. Confirm state/worker/reset lifecycle, safe compiled data for reinforcement and saved defaults. No global live reconfiguration or replacing a solver. If some independent live switching already exists, gate the incompatible combination or document the restriction; preserve unrelated movement hot switches.

Acceptance: owner Test Clash on flat and rugged maps, walker proxy through both factions with ordinary separation elsewhere, solid blockers and narrow terrain/bridges, melee/ranged selection/damage, charge interaction, geothermally airborne units, reset/reopen, backend failure/fallback, no extra runtime overhead of dynamic height sampling. Include 5k ordinary-only/mixed comparisons. No default-on without separate approval. Do not add production Strider as part of infrastructure trial without authorization.

### CLEARANCE3B — Hard separation / conditional compatibility extension

Only if owner wants hard mode support. Update HardSeparation's Fits/FitsStep, repacking, accepted-position checks and recursive yield to receive mover type/identity and consistently consult the same static symmetric exemption before rejecting a crowd blocker. No extra terrain fit checks for pass-over. Preserve world position legality, rollback, deterministic bounded yield chain, correction rules and non-exempt packing. Audit all paths including spawn, movement, fallback steps and recovery. Test stationary blockers, overlapping exempt pairs, solid blockers, both directions and rollback; no mode-specific exemption semantics. If not approved, remain explicitly disabled in hard mode. Any additional candidate-budget optimization is separately measured and authorized, not a mandatory part of this phase.

### WALKER2B — Elevated weapons and hit geometry (later)

After relevant foundation acceptance. Separately consider high muzzle positions, line of sight over low obstacles, downward firing limits/minimum range, hit-volume refinements, targeting and visual alignment. Preserve existing combat blockers by default; no blanket over-wall/forest shooting, limb HP or new 3D combat. Infantry can abstractly attack legs using ordinary melee. Only implement explicitly approved capabilities, after checking actual projectile and LOS APIs. Keep VFX shared, batched and LOD-consistent.

### LOCOMOTION3 — Terrain mobility profiles (later)

Optional shared legacy/infantry/wheeled/tracked/walker/hover defaults and per-unit overrides for road, forest, marsh, rubble and terrain resistance. Reuse existing surface query/penalty composition, keep inherited behavior and sinking visuals, define combination with slope slowdown. Separate speed modifiers from traversal permission; marsh resistance doesn't imply water access. Avoid per-unit path caches or profile explosion. Only create a resource framework when a real need arises. No blanket retuning of existing units.

### STEP-OVER1 — Low obstacle traversal (deferred)

Separate future navigation capability for explicitly eligible small rocks, low barricades, rubble and shallow trenches. Need authored obstacle class/height/width, landing support and full footprint checks, route/runtime agreement, cache key compatibility, deployment and preview. Leave obstacles intact for ordinary units. Existing cliffs, large rocks, walls, structures, deep rivers and unsuitable bridges blocked by default. Do not confuse static unit exemption with permission to pass through map obstacles. No per-leg physics or one navigation field per unit. Only after current navigation work stabilizes and separate owner approval.

### HOVER1 — Hover locomotion (future)

Separate optional support height and permissions for selected shallow water, marsh and rubble. Cosmetic hover alone has no terrain effect. Ground domain remains separate from aircraft; review depth/banks/cliffs/bridges/grounding and obstacle clearance before allowing traversal. No automatic water access or implementation in this roadmap's core.

## 6. Illustrative unit concepts (not production definitions)

| Concept | Tier | Suggested identity |
| --- | --- | --- |
| Small spider/biped | 2–3 | Ordinary separation, potentially higher slope angle. |
| Mantis | 3 | Light biped; default pass-over disabled. |
| Strider | 5 | Spindly raised body, cap 2 example, 45° slope limit and 25% uphill slowdown cap illustrative. |
| Behemoth | 6 | Six-legged siege walker; potential higher cap subject to visual design. |
| Colossal walker | 6–7+ | Could exempt smaller vehicles as well as infantry via authored cap; still separates from other opted-in walkers initially. |

All geometry, tiers, caps, health, slope, damage, prices, rating and availability remain provisional. See [unit ideas](../Unit%20ideas/README.md). Actual Strider creation is separately approved under the Unit Creation Standard.

## 7. Performance and implementation guardrails

- SIM60 and existing data-oriented architecture; no per-unit nodes, foot collision, raycasts, added height sampling, per-pair allocations/locks, new crowd grid, O(N²) soldier scans, dynamic pair history or new worker pools.
- Static rule scales by catalogue type count, not unit count. Keep disabled/no-capable-unit fast path where practical; profile on a large ordinary-only battle. Compatible skips save contact-response work, not necessarily candidate enumeration. Never promise FPS gains without owner measurements.
- Existing tier/footprint, terrain legality, movement, targeting and damage contracts stay separate. Do not remove walkers from shared targeting spatial indexes. No new nav cache key or traversal field merely for crowd exemption.
- No silent partial integration (one unit pushing while the other ignores); pair policy must be mutual in all supported physical crowd paths. Unsupported modes are clearly gated. Preserve other optimization controls; no force-on, no live toggles producing overlapping solid units.
- Reuse existing authoring/config/diagnostic owners; no unrelated rebalance, new unit unlocks or save migration. Keep one focused commit per authorized milestone and concise devlog for implementation; no game build required for documentation-only revision. Follow minimal validation policy and distinguish source implementation from owner acceptance.

## 8. Recommended order and open decisions

**Current status:** LOCOMOTION1 and CLEARANCE1A are source implemented. CLEARANCE2 is the next validation milestone.

**Core:** LOCOMOTION1 → CLEARANCE1A (static lab, including slope scenarios) → CLEARANCE2 (validation) + WALKER2A (contact/combat audit) → owner approval → CLEARANCE3A (guarded normal-mode production). CLEARANCE3B is conditional. **CLEARANCE1B retired.**

**Independent:** LOCOMOTION2 and WALKER1 have no pass-over prerequisite. WALKER2B, LOCOMOTION3, STEP-OVER1, HOVER1 remain later options, not prerequisites to the static exemption.

Owner's confirmed direction: only tall units author the rule, both participants ignore crowd occupancy, and no dynamic height-aware calculation is needed for the initial design. Proposed details still open for review: tier cap versus future explicit type/category exceptions; cap default/validation convention; keeping all opted-in walkers solid against one another; applying to both factions; preserving explicit charge attacks; first normal-mode-only activation and whether hard-mode support is required later. Numeric values and measured overhead not yet established. No implementation authorized by this revision.
