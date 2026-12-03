# Locomotion and Walker Foundation — First-pass Roadmap

**Draft:** 2026-12-03 · **Status:** Proposed / awaiting owner review · **Repository:** ben0kay/godot-massive-rts

This is a first-pass mechanics design, not authorization to implement any milestone. Refine the scope and order with the owner before a Codex implementation handoff. Do not create a production Strider or modify existing unit balance from this document alone.

## 1. Vision and scope

Introduce reusable physical mobility characteristics that allow unusually tall, spindly-legged ground units to be genuinely different from conventional tanks. The main body sits above long legs; sufficiently short units can pass beneath it without crowd separation. Legs visually move between infantry but are not independently simulated collision bodies.

The two primary benefits are steep-terrain mobility and reduced mutual obstruction in mixed-height armies. Small walkers still separate normally; sufficiently tall walkers may pass over friendly and enemy infantry, eventually even over small vehicles if explicitly authored to fit. Tall walkers still collide with each other and with units too tall to pass underneath. Passing beneath a walker is not automatic damage or a stomp.

Make this a general ground-unit foundation rather than Strider-specific code. Future bipedal, quadrupedal, hexapodal, hover and unconventional units should reuse appropriate parts without a parallel simulation. Physical tier remains weight/scale and retains existing shove, trample, forest, marsh and other tier-dependent rules unless separately approved.

## 2. Preparation and live context

Before each implementation milestone read [AGENTS.md](../../AGENTS.md), [README.md](../../README.md), [CodePreferences.md](../../CodePreferences.md), [endgoal.md](../../endgoal.md), relevant [lessons learned](../../lessons-learned.md), [Unit Creation Standard](../../GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md), [simulation guide](../../GAMEPLAY/SIMULATION/README.md), [navigation guide](../../GAMEPLAY/NAVIGATION/README.md), [visual authoring guide](../../VISUALS/authoring.md) and the relevant terrain and combat documentation. Related plans: [Movement Lab](MOVEMENT-LAB-ROADMAP.md), [lab separation roadmap](../../LABS/MOVEMENT_LAB/SEPARATION/ROADMAP.md), [natural terrain](NAV-AND-NATURAL-TERRAIN-ROADMAP.md), [navigation responsiveness](NAV-RESPONSIVENESS1.md), [unit concepts](../Unit%20ideas/README.md).

First-pass source inspection at main `d96ef882946ea494b726f84c76e47c15217f2694` confirmed the following integration points; recheck current source before implementing:

- `GAMEPLAY/UNITS/DEFINITIONS/UnitDefinition.cs` already exposes Width, Height, SizeMultiplier, FootprintRadius, SizeTier and MaximumSlopeDegrees. Extend existing data/compilation paths rather than duplicate them. Trace RuntimeUnitCatalog, runtime stat/shape compilation, ground UnitState, save/load and Entity Editor.
- `GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs` exposes Original and ParallelA3 backends, weighted contact, yielding, trample and regular separation controls. `SeparationSystem.Parallel.cs` and `HardSeparation.cs` require separate inspection. SEP-PRODUCTION1 is source implemented, Original remains default; owner validation remains distinct. Do not change backend defaults, workers, budgets, grid or reduction math for this feature.
- `WORLD/TERRAIN/SHARED/NaturalSlopeMovement.cs` compiles angle-specific movement fields from catalogue MaximumSlopeDegrees. Reuse the existing slope profile; avoid a new navigation field for cosmetic height or clearance.
- `LABS/MOVEMENT_LAB/LabOptimizedSeparation.cs` contains the existing selectable A-series algorithms. Keep all stable IDs, startup defaults and worker controls. Movement Lab should validate the new physical rule independently of algorithm changes.

These observations are not a complete call-site audit, performance result or finalized API contract. Every phase begins with focused live-source inspection.

## 3. Proposed physical data contract

Names below are illustrative; use the existing resource and compiled catalogue naming conventions. Avoid redundant fields when existing authored height/footprint already have the correct semantics.

| Characteristic | Proposed meaning / default |
| --- | --- |
| SizeTier | Existing mass/weight classification, unchanged. |
| Horizontal footprint | Existing ground occupancy and navigation dimensions; do not shrink merely because a body is elevated. |
| Physical height | Stable authoritative ground-to-top occupied height, based on existing compiled height where suitable; explicit override only if needed. Never derive from selected LOD, animation or camera. |
| Undercarriage clearance | Ground-to-lowest solid body height, measured in the same units as physical height; zero disables pass-under behavior. |
| Clearance safety margin | Conservative small gap for fit; initially shared tuning rather than per-unit complexity. |
| Locomotion profile | Optional reusable defaults (legacy, infantry, wheeled, tracked, walker, hover). Existing fields and explicitly authored overrides take precedence. Introduce only when useful; no mandatory migration. |
| MaximumSlopeDegrees | Existing slope access rule; preserve value and semantics. |
| Slope slowdown override | Optional per-type maximum fractional speed loss; absent retains existing curve and tier cap. |
| Step-over capability | Reserved future concept, not a functioning export until a later approved milestone. |
| Terrain mobility modifiers | Reserved future profile data, not a reason to change current terrain rules now. |

Use the same scale convention as existing height/footprint data. Proposed unscaled authoring values are multiplied exactly once at catalogue compilation; never rescale an already compiled height. Validate finite values, positive occupied height and clearance in [0, height), valid margin, and meaningful defaults. Missing/invalid optional clearance should fail conservatively (solid unit), with authoring diagnostics rather than NaNs. Air domain excluded. No separate per-soldier resource, component node or dynamic profile allocation.

### 3.1 Core pass-under rule

Treat elevated-body overlap as a deliberate gameplay abstraction, not exact 3D physics. On level ground a pair is exempt from mutual unit-to-unit separation if either explicitly clearance-enabled unit has enough clearance for the other's full physical height plus safety margin. A tall/short pair must resolve symmetrically: no correction to either unit, no yielding or shove due to that pair. Identical-height walkers and ordinary pairs remain solid. Compare real compiled heights rather than tier, tags, mesh scale or faction. No special cases for named units.

Compile a compact immutable type-pair compatibility lookup when the catalogue/battle is prepared, plus a global any-clearance flag. Candidate filtering should be early in the existing narrow-phase, not a separate all-pairs scan. Flat-ground proof can use precompiled compatibility. For sloped or uneven ground, the approved initial policy should account conservatively for actual authoritative vertical offsets and available clearance; if fit cannot be proven, use ordinary separation. One possible check is short-unit ground Y + occupied height + margin <= walker ground Y + clearance, with conservative bounds for the supported footprint and terrain tilt. Do not introduce per-pair terrain raycasts, foot IK or repeated expensive height queries. Prefer existing cached terrain samples or a bounded prepass only for relevant units. If cheap reliable uneven-ground proof is unavailable, limit the initial feature to supported same-surface/near-level cases until extended.

The body interval and ground support/bridge/trench context must agree; do not treat arbitrary vertically separated ground layers or cliff edges as passable. For the initial milestone, normal world occupancy stays authoritative. The symmetry check is about separation only, not target eligibility, contact damage, LOS, bridges or obstacles.

### 3.2 Interaction contract

| Interaction | Proposed rule |
| --- | --- |
| Tall walker / sufficiently short infantry (either faction) | No mutual separation if fit proven. |
| Tall walker / short vehicle | Same physical rule; no special vehicle exemption. |
| Short walker / infantry | Normal unless actual authored clearance fits. |
| Tall walker / tall walker or large tank | Normal separation unless independently proven compatible. |
| Infantry / infantry | Unchanged. |
| Trample, charge, melee, contact damage | Preserve existing explicit combat rules; no implicit damage or immunity. Audit collision-event dependencies and resolve them explicitly before enabling clearance in production. |
| Obstacles, terrain, bridge width, forest, slope, wrecks, boundaries | Existing footprint and movement checks unchanged. |
| Targeting, projectile hits, AoE, support, selection | Remain in spatial indexes and eligible by existing rules. Clearance is not invisibility or an aircraft conversion. |
| Spawn/deployment and hard separation | Inspect for pair occupancy assumptions; preserve valid placement rules and prevent hard repacking from ejecting otherwise compatible pairs once supported. |

A walker still occupies the normal navigation footprint and uses its existing terrain legality; overlapping another ground unit does not imply the walker can traverse a wall. Keep live ground support and rendering height distinct from authoring height. Do not make every high-tier unit a walker by default.

## 4. Staged roadmap

Every milestone below is **Planned / not authorized**. Complete only individually approved stages. Document actual names/paths and validation after implementation.

### LOCOMOTION1 — Shared physical definition and compile foundation

**Scope:** Extend ground definitions/compiled stats with the minimum physical height and clearance contract, validated defaults, and shared fit helper/table preparation. Review whether the optional locomotion profile belongs here or can wait until LOCOMOTION3; prefer the smallest useful schema. Preserve stable IDs, catalogue indices, save formats, size scaling and all existing definitions. Expose authoring controls through existing Inspector/Entity Editor paths as appropriate, with clear units and a preview/reference height; no simulation behavior change yet.

**Acceptance:** Old authored units and maps load with equivalent dimensions, slope permissions and stats; ordinary units compile as non-clearance-capable. Synthetic tall/short definitions demonstrate correct boundary, equality/margin, invalid-data and size-scale cases. No per-tick work when feature unused. Record the exact field names, ownership, compatibility and authoring path. No live roster additions.

### CLEARANCE1 — Shared pair compatibility and Movement Lab pilot

**Depends on:** LOCOMOTION1.

**Scope:** Create the independently selectable lab feature, off by default, using synthetic/test-only short infantry, short walker and tall walker definitions (simple proxy shapes are sufficient). Keep existing solver choices intact; start with SEP-A.3 and its Original comparison as supported by the actual lab. Apply one consistent symmetric rule; no separate walker algorithm. Use immutable catalogue/slot inputs in parallel worker scans, and perform no scene or resource operations on worker threads. Leave position acceptance and terrain clipping unchanged. Make metrics distinguish permitted overlap from illegal physical penetration. Preserve candidate ordering and existing budget accounting initially; any change to budget charging is a separate measured experiment. A skipped pair must not accidentally consume correction/contact counts or trigger yielding.

**Acceptance:** Tall walker passes through a dense mixed infantry formation in both directions, stationary or moving, both factions, no forced displacement from compatible pairs. Short walkers and tall/tall contacts remain solid. Same inputs and feature off reproduce the original path; ordinary-only enabled run behaves identically. No special case for named types.

### CLEARANCE2 — Lab validation and performance gate

**Depends on:** CLEARANCE1.

**Scope:** Extend only the approved pilot as required by evidence. Compare identical fixed-tick snapshots with clearance off/on using the same backend, worker count, seed, initial positions, profiling, terrain, gap, passes and budgets. Include level and sloping ground, a short-unit/long-unit height threshold, identical tall units, stationary blockers, mixed factions, narrow bridges, walls, cliffs, terrain-clipped correction, death/slot reuse and reset. Use continuous movement/combat-off as a sustained workload, and mixed combat to check interactions. Include 100-unit correctness cases, 1k/2.5k scale and 5k mixed ground units; 10k is optional stress testing, not a new target.

**Metrics:** Total sim ms/tick, separation scan/clear/reduction and total elapsed, candidate counts, compatible skips, true contacts, illegal overlap/penetration sample, crowd stalls, progress, budget hits, achieved SIM60 and rendered FPS. Update independent overlap sampler to report permitted overlap separately; never disguise actual collisions by redefining the metric. Avoid a global diagnostic scan in normal play. Measure both infantry-only overhead and mixed-army benefit. Retain disabled behavior and existing settings. No guaranteed speedup; fewer corrections can still leave grid/candidate cost unchanged.

**Gate:** Owner accepts the behavior and overhead before production adoption. Follow minimal validation policy; Codex performs focused source checks and one practical build, owner runs the larger comparisons unless specifically requested.

### LOCOMOTION2 — Optional per-unit slope slowdown

**Depends on:** LOCOMOTION1; can be developed independently of clearance after separate approval.

**Scope:** Retain existing per-type slope passability and tier-based slowdown as the inherited default. Add an explicit maximum speed-loss override where the existing curve consumes it; avoid a new slope algorithm. For a future Strider, steepness might cause less loss than a conventional tank of the same tier. Proposed illustration: 45° maximum and 25% maximum slowdown vs existing legacy heavy-vehicle profile. Actual slope and penalty numbers remain unapproved. Preserve all master slope gates, route-field compatibility and existing downhill/uphill behavior; audit where penalties influence speed, path cost and preview.

**Acceptance:** No override matches existing behavior; zero loss does not permit otherwise blocked slopes. At maximum legal slope the loss respects the configured cap. Test flat, threshold, steep, uphill/downhill and combined terrain penalties; no accidental compounding or double scaling. No generator max-slope changes or cliff conversion changes.

### WALKER1 — Reusable cosmetic leg animation foundation

**Depends on:** LOCOMOTION1; can be developed independently of clearance if separately approved.

**Scope:** Build reusable authoring for 2/4/6 legs, joint pivots, gait phase offsets, stride length, step lift, body sway and idle posture. First approved reference should be a single lab proxy or walker visual test asset, not the whole roster. Use the existing batched rendering pipeline, shared meshes/materials and instance data; prefer inexpensive movement-driven procedural/shader animation after inspecting the live mesh/animation contracts. No per-unit nodes, physics feet, per-leg pathfinding, collision, expensive IK or simulation-driven limb health. Feet are visual only, occasional overlap with infantry acceptable. At idle freeze gait appropriately; avoid moonwalking when blocked. Keep feet plausibly grounded; conservative slope tilt and limited visual body motion only. LOD0 full gait, reduced simplified gait where justified, minimal static/simple silhouette, strategic icon unchanged in principle. Correct faction color, lighting, selection, canonical preview and death visuals. Keep authoritative dimensions fixed across animation and LOD.

**Acceptance:** Natural-looking gait at varying speed, turn, idle and slope; no visual effect changes physical clearance or firing origin implicitly. Inspect close/medium/far and editor preview. No requirement for exact per-foot ground contact in the first pass.

### CLEARANCE3 — Production integration

**Depends on:** CLEARANCE2 owner acceptance. Keep WALKER1 independent; proxy sufficient for mechanic validation.

**Scope:** Introduce a clearly labelled ground clearance master toggle in the existing owning config, default OFF, restart-applied initially, with discoverable debug status/control in the existing right-side debug menu if suitable. Keep separation backend selection and worker controls independent. Reuse one fit contract for Original and ParallelA3; do not invent another production solver or replace the preferred backend. Audit normal pair contact, hard separation/repack, allied yielding chains, local avoidance/blocking, voluntary movement, placement/formation occupancy and contact/trample callbacks. For every path either support the same rule safely or explicitly gate unsupported configurations back to normal separation; no silent inconsistent behavior. Do not bypass a world obstacle check or discard spatial membership. Normal/hard modes need explicit support or documented conservative fallback. If clearance is disabled, no extra scan/worker dispatch or allocations in the hot path; existing default remains unchanged. Avoid global live toggles while incompatible overlaps exist; restart prevents reactivation push spikes.

**Acceptance:** Repeat lab scenarios in actual Test Clash, including infantry advancing beneath a stationary walker and tall walker advancing through packed allies/enemies, normal/parallel backends, bridge and slope limits, trample/charge, ranged/melee behavior, death, save/load, editor preview/reset and unsupported mode fallback. Match baseline with feature off, and inspect overhead in a 5k ordinary army. Test equivalent mixed-army workload on owner hardware. No production default-on without owner approval; no unrelated balancing or recruitment changes.

### WALKER2 — Elevated combat origins and physical interaction review

**Depends on:** LOCOMOTION1; coordinate with WALKER1/CLEARANCE3. No automatic changes to every existing unit.

**Scope:** Audit muzzle/aim origin, target center and height, range metric, projectile collision, LOS, melee reach, splash, shield geometry, selection and death/debris. Tall walkers must be targetable even while overlapping infantry; infantry can abstractly attack legs with ordinary melee damage, no limb-health system. Ensure explicit target selection, not accidental proximity immunity or invulnerability. Preserve existing LOS/terrain rules initially; a higher muzzle may naturally change line geometry only if the current gameplay path supports it. Any true over-wall firing, minimum range, downward firing angle/dead zone or elevated hit-volume changes require explicit scoped approval. No blanket ability to fire through forests/structures or above all friendly troops. Keep visual gun positions and authoritative launch origins coherent across LODs.

**Acceptance:** Confirm a short unit can shoot/strike a tall unit and vice versa according to existing eligibility; direct hits/area damage select appropriate victims; stacked ground positions do not create missed hits, duplicate damage or selection failures. Verify tall unit cannot bypass existing combat blockers merely via clearance. Record any existing 2D/XZ hit assumptions and proposed fixes for separate approval.

### LOCOMOTION3 — Reusable terrain mobility profiles (later)

Introduce optional shared locomotion defaults and per-unit overrides for movement penalties/resistance on road, marsh, rubble, forest and related terrains only after live owner audit. Legacy profile must reproduce current tier behavior, including sinking and road bonus; explicit existing authored values win. Distinguish speed modifiers from actual traversal permissions. Never infer water access from a marsh speed multiplier. Keep existing terrain queries, avoid extra field scans, clamp/define combination order with slope effects. Navigation costs/cache keys must incorporate permissions only where relevant; avoid per-unit profile explosion. Wheeled, tracked, walker and hover are authoring categories, not automatic bonuses. Exact profile values are open.

### STEP-OVER1 — Low obstacle traversal (later, conditional)

Explore authored low obstacle height and traversable width/landing constraints for rocks, low barricades, rubble and shallow trenches. This is a separate navigation capability, not unit clearance. Default zero/blocked; require explicit obstacle class eligibility and positive proof that terrain/support and footprint permit the full crossing. Distinguish step-over from crushing/destroying; preserve low obstacles for conventional units. Large rocks, industrial walls, cliffs, deep rivers, unsupported bridges and structures stay blocked by default. Audit authored and compiled obstacle metadata, exact route/movement agreement, shared cache keys, editor preview, deployment and path costs. Reuse bounded navigation fields instead of per-leg collision or one bespoke field per unit. No implementation until current navigation work is stable and owner approves the exact obstacle policy.

### HOVER1 — Hover locomotion (future, conditional)

Explore separate authored hover support height and shallow-water/marsh/rubble permissions. Cosmetic hovering alone changes no terrain legality. Remain ground domain unless separately designed; do not reuse aircraft flight as a shortcut. Water depth, banks, bridge transitions, cliffs, obstacle collision and sinking/grounding need explicit rules. Exact access, profiles and visual altitude deferred.

## 5. Reference unit concepts (not production definitions)

| Concept | Physical tier | Proposed direction |
| --- | --- | --- |
| Small spider/biped | 2–3 | Short legs; ordinary separation; improved slope access may be authored. |
| Mantis | 3 | Light biped, mostly normal separation; faster rugged-ground mobility. |
| Strider | 5 | Spindly four-legged raised body; infantry pass beneath; slope around 45° and modest slowdown illustrative. |
| Behemoth | 6 | Six-legged heavy siege walker; potentially greater clearance, but large footprint and slow turn. |
| Colossal future walker | 6–7+ | Potentially infantry and some light vehicles fit, based only on authored clearance. |

Tiers, geometry, health, weapons, price, Battle Rating and availability are provisional and deliberately excluded from foundation implementation. Existing tank slope values and other current balance remain unchanged. See the unit ideas backlog for roles.

## 6. Owner review decisions before Codex handoff

1. Should the first implemented scope be data + pass-under lab only (recommended), with slope override and visuals approved separately?
2. How much undercarriage safety margin and visual leg overlap are acceptable? Require actual scaled height, not tier-only matching. Should partial fit near steep edges be conservatively blocked initially?
3. Both factions pass underneath by default (recommended). Is any allied-only variant needed later? Should trample-enabled walkers ever damage pass-under units, or require a separately authored stomp? Decide before production.
4. Do we keep spawn/formation placement strict initially, and require hard-mode parity before production activation, or gate unsupported modes? Recommended: conservative placement and explicit hard-mode fallback until validated.
5. Should high-body melee attack remain abstract leg attacks? Recommended yes; no independent leg HP or hitboxes. What later muzzle/LOS/minimum-range behavior is desired?
6. Do we need a reusable locomotion-profile resource immediately, or just the minimal optional overrides? Recommended defer profiles until real terrain variants need them.
7. Which first reference mesh and leg gait is approved? Recommended proxy for lab; real Strider as separate authored unit after foundation acceptance.
8. Should the future step-over and hover concepts remain deferred? Recommended yes, to avoid destabilizing current navigation optimization.

## 7. Hard performance and scope boundaries

- SIM60, data-oriented state, shared broad phase and batched rendering remain the architecture. No independent foot physics, per-unit processing nodes, extra navigation agents, O(N²) unit checks, per-pair raycasts, duplicate spatial grids or unbounded worker jobs.
- Catalogue compatibility storage scales with unit types, not soldiers. Cache type indices/height samples only when necessary and reuse existing snapshots/buffers. Avoid per-pair allocations, locks, virtual calls and terrain queries. Any optimized filter must preserve the intended candidate budget semantics and parallel safety.
- Feature-off and ordinary-only workloads must remain baseline-equivalent in behavior; performance cost requires measured owner acceptance. Keep current SEP-A.3 rollout and other navigation roadmaps independent. No performance guarantees until measured on owner hardware.
- Authoritative tier, footprint, terrain permissions, movement, combat and cosmetic presentation remain distinct. Do not turn clearance into a universal collision/targeting mask. Preserve existing unit IDs, saves, catalogue ordering, deployment and mode eligibility.
- Follow CodePreferences: one focused commit per approved milestone, minimal validation, concise devlog entry for source implementation, separate source status and owner acceptance. Report limitations and changed files/settings. No implementation from this draft alone.

## 8. Suggested sequencing

LOCOMOTION1 → CLEARANCE1 → CLEARANCE2 → owner acceptance → CLEARANCE3. LOCOMOTION2 and WALKER1 can be separate approved tracks after LOCOMOTION1; WALKER2 follows the relevant visual and clearance work. LOCOMOTION3, STEP-OVER1 and HOVER1 are deferred options. This order is a proposal for the next review, not a locked plan or a request to begin implementation.
