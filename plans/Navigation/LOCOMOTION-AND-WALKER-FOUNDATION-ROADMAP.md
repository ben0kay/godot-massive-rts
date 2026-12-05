# Locomotion and Walker Foundation — Revision 6 (Test Clash)

**Date:** 2026-12-05 · **Status:** LOCOMOTION1 and CLEARANCE3A source implemented · **Repository:** ben0kay/godot-massive-rts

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

LOCOMOTION1 and CLEARANCE3A are **Source Implemented**. CLEARANCE2 is awaiting owner validation with an authored walker. Retain existing identifiers to avoid confusing historical conversations.

### LOCOMOTION1 — Minimal pass-over authoring foundation

Implemented in the Godot Inspector under Movement and compiled into a dormant runtime catalogue lookup. Invalid caps fail solid on both sides. The catalogue keeps the lookup unallocated when no pairs qualify.

Add optional PassOverMaximumTier or equivalent in the existing ground definition/compiled catalogue. Validate caps and domain; preserve default zero and existing authored units/maps. Expose in existing Entity Editor/Inspector paths as appropriate, with clear wording such as "Ignore crowd separation with ordinary ground units up to Tier X (mutual; combat unaffected)." Show effective cap/type-pair result in authoring tools only if cheap. Prepare the symmetric table/helper once, using synthetic examples; no active gameplay change or new production unit. No new locomotion profile resource, physical-height override, dynamic clearance state or terrain system.

Acceptance: old data behaves identically; type table handles disabled, fractional threshold, invalid values, lower/higher/equal tiers, pair order and two enabled types. No per-tick work from dormant authoring. Keep stable IDs, runtime indices, save compatibility and definition scale unchanged.

### CLEARANCE1A and CLEARANCE1B — Retired

Walker pass-over is tested directly in Test Clash on authored maps. The Movement Lab experiment was reverted.

### CLEARANCE2 — Test Clash gameplay and performance acceptance

After CLEARANCE3A and authoring the first real walker, compare the same map, starting army, settings and camera with the toggle off and on. Start with a small army, allied and hostile infantry, a solid tank near a dense group, and two opted-in walkers. Try slopes, bridges and obstacles, same-XZ combat, charge/trample, and both Original and Parallel A.3. Repeat with a representative 5,000-unit battle and compare Shift+F6 separation costs, budget hits and SIM60. Keep candidate budgets unchanged unless these runs expose a problem.

### Per-unit uphill penalty multiplier

Source implemented. The Movement setting `UphillPenaltyPercent` scales the normal tier-based uphill speed loss. The default is 100% and the Strider uses 50%, reducing its maximum uphill loss from 50% to 25%. A setting of zero removes uphill slowdown. Flat speed, downhill bonus and climb-angle limits use their existing rules.

### Per-unit terrain tilt multiplier (independent)

Source implemented. `TerrainTiltPercent` is an optional per-unit Movement property, default 100%; Strider uses 25%. Scale the original capped terrain rotation in ArmyRenderer's shared helper, including attached Dreadnaught weapon visuals. Zero skips gradient sampling; 100% preserves legacy math; only partial percentages interpolate. No tag dependency, new terrain queries, leg IK or gameplay change. Whole mesh remains rigid apart from the existing gait; imperfect foot contact and nominal weapon origins are accepted cosmetic limitations. Owner visual verification pending.

### WALKER1 — Shared cosmetic gait foundation (independent)

**Strider gait source implemented; awaiting owner visual/performance validation.** The first real four-legged Strider uses the existing ArmyRenderer movement-distance phase/weight and shared UnitSurface vertex shader. UV2 marks diagonal groups and upper/lower links, knee joints, foot plates and minimal straight links, leaving the original UV armor masks intact. Opposite diagonal pairs alternate swing and planted stance; the body gently bobs and the pose blends back to rest when stationary. LOD0/1 animate both links; LOD2 animates its simpler straight link. Static previews and wrecks stay at rest. Toggle `AnimateStriderWalk` in `GAMEPLAY/UNITS/UnitVisualConfig.tres` (default true, reload/restart battle). This is a first four-legged cosmetic gait, not a completed general 2/4/6-leg authoring framework. No leg nodes, terrain sampling, collision, IK, new batch or gameplay changes. The remaining generic authoring/gait variants are deferred until needed. Inspect walk, stopping, turning, slope tilt, LOD transitions, night glint, wrecks, strategic view and FPS in Test Clash.

### WALKER2A — Combat and contact audit

Source review for CLEARANCE3A found that melee reach, targeting, projectile logic and explicit trample have independent checks. The crowd rule applies to pair correction, strong enemy contact, allied yielding and crowd-only sidestep clearance. Intentional charge damage and shove retain existing behavior. Validate same-XZ melee and ranged outcomes and charge interactions with the first authored walker in Test Clash.

### CLEARANCE3A — Test Clash integration

Source implemented. In Level Editor **Test Clash → Debug → Simulation & Combat → Physical Separation**, set **Walker pass-over** and start a new battle. The default is off. The battle snapshots the toggle at initialization and reports the requested and effective state in debug and Shift+F6. Normal separation supports Original, Parallel A.3 and its Original fallback. Hard and Off do not apply exemptions. Authored caps apply symmetrically in both factions; tanks above the cap and opted-in walkers remain solid. Terrain, placement and intentional attacks use their existing rules. The first authored Strider is now available for the Test Clash trial.

### CLEARANCE3B — Hard separation / conditional compatibility extension

Only if owner wants hard mode support. Update HardSeparation's Fits/FitsStep, repacking, accepted-position checks and recursive yield to receive mover type/identity and consistently consult the same static symmetric exemption before rejecting a crowd blocker. No extra terrain fit checks for pass-over. Preserve world position legality, rollback, deterministic bounded yield chain, correction rules and non-exempt packing. Audit all paths including spawn, movement, fallback steps and recovery. Test stationary blockers, overlapping exempt pairs, solid blockers, both directions and rollback; no mode-specific exemption semantics. If not approved, remain explicitly disabled in hard mode. Any additional candidate-budget optimization is separately measured and authorized, not a mandatory part of this phase.

### WALKER2B — Elevated weapons and hit geometry (later)

After relevant foundation acceptance. Separately consider high muzzle positions, line of sight over low obstacles, downward firing limits/minimum range, hit-volume refinements, targeting and visual alignment. Preserve existing combat blockers by default; no blanket over-wall/forest shooting, limb HP or new 3D combat. Infantry can abstractly attack legs using ordinary melee. Only implement explicitly approved capabilities, after checking actual projectile and LOS APIs. Keep VFX shared, batched and LOD-consistent.

### LOCOMOTION3 — Terrain traversal and mobility profiles (planned; owner direction 2026-12-05)

**Owner's next desired capability:** Monolith should be able to walk through/over dense forest without needing to crush or remove it, and climb steep terrain well. Keep its existing 50° MaximumSlopeDegrees (same as Basic Infantry) and 50% UphillPenaltyPercent initially. The latter is separately tunable; this milestone does not change slope limits or uphill speed by itself. No implementation authorized yet.

The current crowd pass-over rule only exempts other units, not world obstacles. Introduce explicitly authored per-unit terrain permissions using shared compiled movement profiles, independent of Walker tags, tier, mesh height, crowd clearance and visual tilt. Defaults must preserve every existing unit and map. Monolith is the proposed first opt-in, not a special case in navigation code.

#### LOCOMOTION3A — Dense forest traversal (first practical slice)

- Add a narrowly scoped authored permission (for example `TraverseDenseForest`, default false), or an equivalent small compiled terrain-class permission field if the existing movement profile can accommodate it. Expose it in the shared UnitDefinition, compiled catalogue and Entity Editor/Inspector. Reuse existing obstacle-source classification; do not create a duplicate terrain grid or a new profile resource framework solely for this boolean.
- Provide an obvious default-off master experimental toggle in the existing simulation/terrain configuration and Test Clash debug UI. Snapshot it at battle preparation; report requested/effective state and participating profiles. No live toggling that can strand units inside newly solid obstacles. Monolith may opt in after the foundation is explicitly approved; other units inherit false.
- Dense forest is traversable for opted-in types only, without crushing trees, removing dense forest coverage, changing concealment for other units, or globally removing obstacle rectangles. Ordinary forest retains its current legal movement/slowdown. Preserve footprint-aware boundaries, water, bridge width/support, natural slope limit, cliffs, walls, structures, rocks and wrecks. Overlapping blocker sources must still block whenever any remaining source applies.
- Audit exact movement permission filtering, field/BVH assembly, terrain placement/preview, local correction/separation acceptance, route planner and refinement, graph/profile registration, route sharing and cache keys, optional clearance certificates (MOVE-PROD1/4 and LOAD2), NAV-REGIONS1 and obstacle/forest refresh. Check live APIs and any newer navigation work before implementation. The same effective traversal profile must be used by planning and runtime movement; a route cached for a forest-capable type is not proof of traversability for an ordinary type. Share data for equivalent profiles, not one field/graph per individual soldier. Unsupported paths fail conservatively or remain explicitly gated.
- Separate moving through forest from firing through forest. Keep existing cover, concealment and weapon eligibility by default; audit in-forest firing/detection and elevated muzzle sight for Monolith's intended use. Report whether it can fire while standing in dense forest under current rules. Do not silently grant forest-wide shooting or alter ordinary unit LOS; any elevated firing exemption is a separately authored, approved WALKER2B capability.
- Do not change terrain visuals, tree collision for ordinary units, authoritative ground height, mesh dimensions, per-leg gait, combat damage or crowd rules. No per-tree collision bodies, new runtime height sampling, per-unit nav caches or additional worker pools.

**Acceptance:** Test a dense forest barrier separating two armies, an isolated patch, overlapping forest/rock/water/cliff, a narrow bridge, a 50° or gentler incline and steeper blocked terrain. Compare ordinary infantry/armor, Strider and Monolith on the same map with feature off/on. Verify route acquisition and movement agree, no illegal traversals or vegetation deletion, ordinary units still obey their existing restrictions, forest speed and firing rules are explicit, shared route/certificate/region reuse remains safe and reset/reinforcements preserve profiles. Capture Shift+F6/Shift+F7, load timings and route diagnostics for representative 5,000-soldier battles with and without opted-in walkers. No claimed FPS improvement without measurements.

#### LOCOMOTION3B — Optional terrain speed/resistance profiles (later)

Optional shared legacy/infantry/wheeled/tracked/walker/hover defaults and per-unit overrides for road, forest, marsh, rubble and terrain resistance. Reuse existing surface query/penalty composition, keep inherited behavior and sinking visuals, define combination with slope slowdown. Separate speed modifiers from traversal permission; marsh resistance doesn't imply water access. Avoid profile explosion. Only create a resource framework when a real need arises. No blanket retuning of existing units.

#### LOCOMOTION3C — Additional traversal permissions (deferred; separately approved)

Evaluate explicitly classified small rocks, rubble, low barricades and shallow trenches through STEP-OVER1, and shallow water/support through HOVER1 if useful. Do not treat dense forest access as a universal obstacle bypass or infer clearance from cosmetic height. Large rocks, deep water, cliffs above the authored slope limit, walls and structures remain blocked by default.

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

All geometry, tiers, caps, health, slope, damage, prices, rating and availability remain provisional. See [unit ideas](../Unit%20ideas/README.md). The first Strider uses a 3.55-unit height, Tier 5, a Tier 2 pass-over cap and a 45° slope limit. Its shared faceted LOD meshes and strategic symbol are registered. The first model now has a movement-driven cosmetic gait (WALKER1 Strider pass, source implemented; owner validation pending).

## 7. Performance and implementation guardrails

- SIM60 and existing data-oriented architecture; no per-unit nodes, foot collision, raycasts, added height sampling, per-pair allocations/locks, new crowd grid, O(N²) soldier scans, dynamic pair history or new worker pools.
- Static rule scales by catalogue type count, not unit count. Keep disabled/no-capable-unit fast path where practical; profile on a large ordinary-only battle. Compatible skips save contact-response work, not necessarily candidate enumeration. Never promise FPS gains without owner measurements.
- Existing tier/footprint, terrain legality, movement, targeting and damage contracts stay separate. Do not remove walkers from shared targeting spatial indexes. No new nav cache key or traversal field merely for crowd exemption.
- No silent partial integration (one unit pushing while the other ignores); pair policy must be mutual in all supported physical crowd paths. Unsupported modes are clearly gated. Preserve other optimization controls; no force-on, no live toggles producing overlapping solid units.
- Reuse existing authoring/config/diagnostic owners; no unrelated rebalance, new unit unlocks or save migration. Keep one focused commit per authorized milestone and concise devlog for implementation; no game build required for documentation-only revision. Follow minimal validation policy and distinguish source implementation from owner acceptance.

## 8. Recommended order and open decisions

**Current status:** Test Clash integration is source implemented. The first Strider is source implemented. Run CLEARANCE2 in Test Clash.

**Core:** LOCOMOTION1 → CLEARANCE3A in Test Clash → CLEARANCE2 with an authored walker. CLEARANCE3B is conditional.

**Independent:** The uphill penalty multiplier and WALKER1 have no pass-over prerequisite. LOCOMOTION3A is the next requested terrain capability (dense forest traversal for Monolith), pending implementation approval. WALKER2B, LOCOMOTION3B/C, STEP-OVER1 and HOVER1 remain separate later options, not prerequisites to the static exemption.

Owner's confirmed direction: only tall units author the rule, both participants ignore crowd occupancy, and no dynamic height-aware calculation is needed for the initial design. Proposed details still open for review: tier cap versus future explicit type/category exceptions; cap default/validation convention; keeping all opted-in walkers solid against one another; applying to both factions; preserving explicit charge attacks; first normal-mode-only activation and whether hard-mode support is required later. Numeric values and measured overhead not yet established. No implementation authorized by this revision.
