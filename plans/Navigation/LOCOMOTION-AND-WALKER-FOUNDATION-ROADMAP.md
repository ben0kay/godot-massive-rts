# Locomotion and Walker Foundation — Refined Roadmap (second pass)

**Draft revision 2:** 2026-12-03 · **Status:** Proposed / awaiting owner review · **Repository:** ben0kay/godot-massive-rts

This is a second-pass mechanics design, not authorization to implement any milestone. Refine the scope and order with the owner before a Codex implementation handoff. Do not create a production Strider or modify existing unit balance from this document alone.

## Revision 2 — review summary

This review narrows the initial contract and closes implementation hazards identified in the live source. The intended mechanic is unchanged: tall, open-legged ground units may share horizontal space with shorter soldiers; higher slope access is separate. Proposed refinements, pending owner approval:

- Keep the first schema minimal. No profile framework, obstacle-height system, additional ground index, or full 3D collision model up front. Use existing compiled size, footprint and tier; add only required optional height/clearance data.
- Distinguish a **permitted pair** from a **permitted world position** and from **combat contact**. Clearance must beat both normal and strong enemy separation, but does not grant terrain access or combat immunity.
- Stage flat-ground correctness first, then uneven-ground fit and transition safety, then production. Support conservative fallbacks explicitly rather than promising all slopes on day one.
- Retain the fast path for ordinary armies. Treat candidate-budget starvation as an explicit test and possible later measured optimization, not a reason to rewrite the solver.
- Preserve the live slope curve (20° uphill saturation, downhill bonus) when adding a cap override; maximum traversable angle is not the slowdown saturation angle.
- Add a dedicated pre-production combat/contact audit, hard-mode gating, reinforcement and reset coverage, independent diagnostics, and explicit owner acceptance gates. Do not defer critical targeting or contact correctness until after a walker becomes playable.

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

Second-pass inspection of main `b9cd8bf6708b4498e75b422454ecdaf1b7d4cb4d` adds concrete findings:

- Production `SeparationSystem.Scan` selects its bounded candidate window before `ScanRange` and `Resolve`. `Resolve` currently checks strong enemy contact before ordinary trample/yield rules. A clearance check placed only inside the ordinary branch would miss strong enemy pairs. Both Original and ParallelA3 call the common scan; the parallel failure path discards partial results and falls back to Original. Keep the fit decision side-effect-free in workers.
- `HardSeparation.Fits` currently receives point/radius, not the mover identity; it checks accepted positions. Initial repacking, fallback stepping and recursive allied yielding all use this occupancy path. Do not add a second inconsistent fit rule. Hard-mode support requires mover identity/type and proposed-position/support context, or explicit battle-wide clearance fallback.
- `TrampleSystem.FindContact` / charge movement independently query swept XZ contacts, apply damage and queue shoves; `IgnoreSeparation` is not its damage gate. Skipping regular correction alone does not remove charge impacts. Inspect all charge/hit paths before enabling the mechanic.
- `UnitState.IsAirborne` includes geothermal launches of ground units. `UnitState.OnTerrain` sets Y from terrain; inspect actual bridge, trench, marsh, airborne and visual grounding semantics before treating Position.Y as the foot/support elevation. Never use cosmetic sinking/tilt or mesh center Y as ground clearance.
- `UnitState.SlopeSpeedFactor` uses directional grade, a 0.02 grade dead zone, 20° uphill saturation, a tier-derived 20–50% maximum loss, and up to 10% downhill bonus. `MovementSystem.Step` multiplies travel by this factor and `TravelSpeed` combines surface effects. No new slope curve is needed for a per-unit cap.
- Lab `LabUnitDefinition` currently contains 2D size, radius and MaxSlope, not an authoritative physical height. `LabOptimizedSeparation` has uniform and mixed pair-math paths and a separate parallel scan; the uniform decision currently compares radius and mobility. Clearance-enabled types with equal radius/mobility must not be treated as identical. `ILabTerrain.Height` exists for sampling; `LabUnits` fingerprints selected definition values. Extend the lab's snapshot/edit/restore/fingerprint contract only as needed.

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

**Minimum first schema:** optional authored undercarriage clearance (zero = disabled), plus a physical-height override only if inspection proves existing Height cannot safely describe the occupied top. Explicit clearance is the opt-in; do not add a redundant walker boolean or force locomotion profiles yet. If an existing mesh is taller than compiled Height (turret, weapons, antenna), choose/document a stable conservative occupied-height convention; do not use a visual bounding box evaluated every frame. The physical top should include solid protrusions that matter for pass-under, not particles or temporary cosmetic effects. A single shared conservative fit margin is sufficient for the initial pilot. Choose its numeric value after reviewing the actual world-unit scale; no balance tuning of existing units.

Use the same scale convention as existing height/footprint data. Proposed unscaled authoring values are multiplied exactly once at catalogue compilation; never rescale an already compiled height. Validate finite values, positive occupied height and clearance in [0, height), valid margin, and meaningful defaults. Missing/invalid optional clearance should fail conservatively (solid unit), with authoring diagnostics rather than NaNs. Air domain excluded. Ground units temporarily airborne are not normal grounded pass-under candidates; retain existing airborne handling rather than inventing a new collision policy. Explicitly authored height/clearance must be part of the compiled type snapshot, lab fingerprints and any relevant editor preview cache key. Runtime profile changes are restart-applied; no mutable per-soldier resource, component node or dynamic profile allocation.

### 3.1 Core pass-under rule

Treat elevated-body overlap as a deliberate gameplay abstraction, not exact 3D physics. On level ground a pair is exempt from mutual unit-to-unit separation if either explicitly clearance-enabled unit has enough clearance for the other's full physical height plus safety margin. A tall/short pair must resolve symmetrically: no correction to either unit, no yielding or shove due to that pair. Identical-height walkers and ordinary pairs remain solid. Compare real compiled heights rather than tier, tags, mesh scale or faction. No special cases for named units.

Compile a compact immutable type-pair compatibility lookup when the catalogue/battle is prepared, plus a global any-clearance flag. Use directional candidate eligibility (which body can contain which short unit) internally, but return a symmetric final pair decision. For a future uneven-ground proof, equal-ground fit alone is not a necessary condition for all vertical offsets; intentionally limit eligibility to types that already fit on flat ground. Do not allow a too-tall tank to become eligible merely by standing downhill. Ordinary pairs never require a terrain check. If there are no living opted-in types, prefer the exact existing dispatch path with no new per-candidate work; determine when the active-type flag updates using existing spawn/death bookkeeping, without introducing a full roster scan each tick. Never disable ordinary contact between two walkers merely because both have clearance. On flat ground reuse a compact table or pair-math flag, not a per-pair allocation or hash. Candidate filtering should be early in the existing narrow-phase, not a separate all-pairs scan. Flat-ground proof can use precompiled compatibility. For sloped or uneven ground, the approved initial policy should account conservatively for actual authoritative vertical offsets and available clearance; if fit cannot be proven, use ordinary separation. One possible check is short-unit ground Y + occupied height + margin <= walker ground Y + clearance, with conservative bounds for the supported footprint and terrain tilt. Do not introduce per-pair terrain raycasts, foot IK or repeated expensive height queries. Prefer existing cached terrain samples or a bounded prepass only for relevant units. If cheap reliable uneven-ground proof is unavailable, limit the initial feature to supported same-surface/near-level cases until extended.

The body interval and ground support/bridge/trench context must agree; do not treat arbitrary vertically separated ground layers or cliff edges as passable. For the initial milestone, normal world occupancy stays authoritative. The symmetry check is about separation only, not target eligibility, contact damage, LOS, bridges or obstacles.

### 3.2 Uneven ground and transitions — proposed conservative contract

Distinguish occupied top, clear underside and the authoritative support plane. Flat/same-support eligibility is the first pilot; sloping-ground support is a separate subpass. Slope permission is always checked through existing navigation even when clearance is unavailable.

- CLEARANCE1A uses known flat/same-support test surfaces only. It is not production-ready and cannot be presented as working on arbitrary maps.
- CLEARANCE1B extends this to supported uneven terrain only after the flat rule passes. Establish the shortest conservative proof using the existing authoritative support height/terrain field. A viable bound compares the highest plausible short-unit top across the overlapping footprint with the lowest plausible walker underside, including margin and any authored pose/ground variation allowance. Center Y alone is insufficient at a ledge or bank. Prove safe support continuity; treat uncertain bridges, trench interiors, airborne transitions and cliff boundaries as unsupported until inspected.
- Snapshot any necessary Y/support metadata before scan on the simulation thread, reuse existing packed slots, and rebuild when the current position snapshot changes between passes. Never call scene APIs or terrain height queries for every candidate. A simple conservative near-level envelope is acceptable if a robust steep-slope proof is too costly, provided the limits are documented and visibly diagnosable.
- When a permitted pair becomes incompatible (e.g. short unit ascends into the underside while already overlapping), do not teleport, add uncapped corrections or globally repack. Return to ordinary bounded separation and test recovery under load; if this leads to repeated deep penetration, jams or oscillations, use an earlier conservative admission margin / movement boundary or defer uneven-ground support. No persistent per-pair history, hysteresis tables or overlap debt by default; evaluate only if a measured defect requires them.
- Clearance is not a claim of exact physical geometry. Full horizontal footprint remains conservative for obstacles, and feet are cosmetic. Do not advertise pass-under on a slope/bridge/trench unless it actually passed the relevant acceptance case.

### 3.3 Interaction contract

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

**Combat/contact policy recommendation for the first production trial:** no damage, shove or attack interruption is created merely by passing underneath. Use clearance only to suppress physical crowd separation and associated contact/yielding response. Keep intentionally authored trample/charge attacks independent, with the first trial reference walker having trample disabled. Existing charge damage and shove semantics remain unchanged unless the owner approves a dedicated compatible-pair exception; test charge against a compatible walker/infantry pair and report the outcome before production activation. Do not silently turn off the existing trample mechanic for unrelated units. Melee must remain able to damage its selected target at the same XZ, including zero-distance direction fallbacks; no divide-by-zero, repeated hit or unreachable-target state. This is not an automatic minimum range or leg hitbox implementation.

A walker still occupies the normal navigation footprint and uses its existing terrain legality; overlapping another ground unit does not imply the walker can traverse a wall. Keep live ground support and rendering height distinct from authoring height. Do not make every high-tier unit a walker by default.

## 4. Staged roadmap

Every milestone below is **Planned / not authorized**. Complete only individually approved stages. Document actual names/paths and validation after implementation.

### LOCOMOTION1 — Shared physical definition and compile foundation

**Scope:** Extend ground definitions/compiled stats with the minimum physical height and clearance contract, validated defaults, and shared fit helper/table preparation. Review whether the optional locomotion profile belongs here or can wait until LOCOMOTION3; prefer the smallest useful schema. Preserve stable IDs, catalogue indices, save formats, size scaling and all existing definitions. Expose authoring controls through existing Inspector/Entity Editor paths as appropriate, with clear units and a preview/reference height; no simulation behavior change yet.

**Acceptance:** Old authored units and maps load with equivalent dimensions, slope permissions and stats; ordinary units compile as non-clearance-capable. Synthetic tall/short definitions demonstrate correct boundary, equality/margin, invalid-data and size-scale cases. No per-tick work when feature unused. Record the exact field names, ownership, compatibility and authoring path. No live roster additions.

### CLEARANCE1 — Shared pair compatibility and Movement Lab pilot (1A / 1B)

**Depends on:** LOCOMOTION1.

**Scope:** Create the independently selectable lab feature, off by default, using synthetic/test-only short infantry, short walker and tall walker definitions (simple proxy shapes are sufficient). Keep existing solver choices intact; start with SEP-A.3 and its Original comparison as supported by the actual lab. Apply one consistent symmetric rule; no separate walker algorithm. Use immutable catalogue/slot inputs in parallel worker scans, and perform no scene or resource operations on worker threads. Leave position acceptance and terrain clipping unchanged. Make metrics distinguish permitted overlap from illegal physical penetration. Preserve candidate ordering and existing budget accounting initially; any change to budget charging is a separate measured experiment. A skipped pair must not accidentally consume correction/contact counts or trigger yielding. It may still consume an existing candidate-budget slot in this baseline. Stress a tall walker surrounded by many compatible infantry and a few incompatible tall blockers; test the reverse (short infantry crowded by walkers and other infantry). If incompatible contacts are starved by compatible candidates, first document the failure. Optional budget-aware skipping or conservative type-cell filtering is a separately approved experiment with a hard bound on scanned work; never allow unlimited scanning to fill a contact budget. Preserve deterministic ordering and correction weighting for retained pairs.

**1A — flat pilot:** prove fit/scale/margin, symmetric no-push on known flat support and unchanged ordinary behavior. Existing lab snapshots must load with absent clearance treated as zero. Include authored occupied height, underside, margin and on/off state in reproduction/fingerprint as applicable, and make the feature orthogonal to solver ID/worker selection. Explicitly guard uniform pair math: either include clearance semantics in uniform qualification or select an existing mixed path only when needed. Do not pessimize ordinary runs.

**1B — supported uneven ground and transitions:** after 1A approval, implement only the conservative support policy in section 3.2, with counters/reasons for unsupported surfaces if profiling is enabled. If proof is not available at reasonable cost, keep 1A working and document the blocked extension. No production transfer from the flat-only pilot unless the owner approves that restriction and its safe activation gate.

**Acceptance:** Tall walker passes through a dense mixed infantry formation in both directions, stationary or moving, both factions, no forced displacement from compatible pairs. Short walkers and tall/tall contacts remain solid. Same inputs and feature off reproduce the original path; ordinary-only enabled run behaves identically. No special case for named types.

### CLEARANCE2 — Lab validation and performance gate

**Depends on:** CLEARANCE1.

**Scope:** Extend only the approved pilot as required by evidence. Compare identical fixed-tick snapshots with clearance off/on using the same backend, worker count, seed, initial positions, profiling, terrain, gap, passes and budgets. Include level and sloping ground, a short-unit/long-unit height threshold, identical tall units, stationary blockers, mixed factions, narrow bridges, walls, cliffs, terrain-clipped correction, death/slot reuse and reset. Use continuous movement/combat-off as a sustained workload, and mixed combat to check interactions. Include 100-unit correctness cases, 1k/2.5k scale and 5k mixed ground units; 10k is optional stress testing, not a new target.

**Additional acceptance matrix:** equal-height boundary and margin, same radius/mobility but different clearance, mismatched SizeMultiplier, coincident centers, enemy strong contact, both directions of traversal, 0/1/many opted-in units, a mixed catalogue with no opted-in units deployed, sparse reinforcement arrival and death of the last opted-in unit, support-height transitions at a crest/bank, and blocked slopes/walls. For benchmark comparisons separate physics-off baseline, physics-on with ordinary-only roster, and clearance-off/on with the exact same mixed roster. Label starting vs sustained live counts; no inferred speedups from different casualty trajectories. Test one and multiple workers; same backend/settings/worker count for each pair of measurements.

**Metrics:** Total sim ms/tick, separation scan/clear/reduction and total elapsed, candidate counts, compatible skips, true contacts, illegal overlap/penetration sample, crowd stalls, progress, budget hits, achieved SIM60 and rendered FPS. Update independent overlap sampler to report permitted overlap separately; never disguise actual collisions by redefining the metric. Avoid a global diagnostic scan in normal play. Measure both infantry-only overhead and mixed-army benefit. Retain disabled behavior and existing settings. No guaranteed speedup; fewer corrections can still leave grid/candidate cost unchanged.

**Gate:** Owner accepts the behavior and overhead before production adoption. Follow minimal validation policy; Codex performs focused source checks and one practical build, owner runs the larger comparisons unless specifically requested.

### LOCOMOTION2 — Optional per-unit slope slowdown

**Depends on:** LOCOMOTION1; can be developed independently of clearance after separate approval.

**Scope:** Retain existing per-type slope passability and tier-based slowdown as the inherited default. Add an explicit maximum speed-loss override where the existing curve consumes it; avoid a new slope algorithm. Use an unambiguous optional/inherit sentinel (e.g. -1, or existing optional resource pattern); explicit zero means no uphill speed loss. Validate a safe fractional range that cannot cause negative speed or unintended division by zero. Preserve the current directional-grade curve, 20° saturation, dead zone and downhill bonus. At a 45° traversal limit, a 25% override already saturates at 20° uphill, not at 45°. Do not rescale the curve to maximum traversable slope; a distinct curve override is a future design decision, not part of LOCOMOTION2. For a future Strider, steepness might cause less loss than a conventional tank of the same tier. Proposed illustration: 45° maximum and 25% maximum slowdown vs existing legacy heavy-vehicle profile. Actual slope and penalty numbers remain unapproved. Preserve all master slope gates, route-field compatibility and existing downhill/uphill behavior; audit where penalties influence speed, path cost and preview.

**Acceptance:** No override matches existing behavior; zero loss does not permit otherwise blocked slopes. At the existing 20° uphill saturation angle (when legal), the configured cap applies; a lower legal maximum need not reach that cap. Contouring and downhill travel remain unchanged. Test flat, threshold, steep, uphill/downhill and combined terrain penalties; no accidental compounding or double scaling. No generator max-slope changes or cliff conversion changes.

### WALKER1 — Reusable cosmetic leg animation foundation

**Depends on:** LOCOMOTION1; can be developed independently of clearance if separately approved.

**Scope:** Build reusable authoring for 2/4/6 legs, joint pivots, gait phase offsets, stride length, step lift, body sway and idle posture. First approved reference should be a single lab proxy or walker visual test asset, not the whole roster. Use the existing batched rendering pipeline, shared meshes/materials and instance data; prefer inexpensive movement-driven procedural/shader animation after inspecting the live mesh/animation contracts. No per-unit nodes, physics feet, per-leg pathfinding, collision, expensive IK or simulation-driven limb health. Feet are visual only, occasional overlap with infantry acceptable. At idle freeze gait appropriately; avoid moonwalking when blocked. Keep feet plausibly grounded; conservative slope tilt and limited visual body motion only. LOD0 full gait, reduced simplified gait where justified, minimal static/simple silhouette, strategic icon unchanged in principle. Correct faction color, lighting, selection, canonical preview and death visuals. Keep authoritative dimensions fixed across animation and LOD.

**Acceptance:** Natural-looking gait at varying speed, turn, idle and slope; no visual effect changes physical clearance or firing origin implicitly. Inspect close/medium/far and editor preview. No requirement for exact per-foot ground contact in the first pass.

### CLEARANCE3 — Production integration (3A / 3B)

**Depends on:** CLEARANCE2 owner acceptance. Keep WALKER1 independent; proxy sufficient for mechanic validation.

**3A — production contract audit and guarded integration:** before enabling anything, identify all callers that treat XZ overlap as contact/blocking (including targeting/engagement and projectile selection, not just the solver). Complete the critical portion of WALKER2 as a pre-enable audit; leave new elevated-combat features deferred. Implement the fit filter in the shared production pair resolution before the strong enemy branch and normal yielding/weighting/contact accounting. Keep the existing distance/budget/parallel math; do not move or mutate combat state inside workers. Confirm fallback after worker failure uses the same immutable compatibility contract. For initial production support, restrict to normal separation (Original / ParallelA3) unless hard-mode parity is implemented and accepted; Hard, Off and any other unsupported mode must have explicit requested/effective state. Off continues its existing behavior. Do not attempt a hot mode switch while permitted overlaps exist. Strict deployment placement can remain an independent authoring restriction; document it rather than promise overlapping placement.

**3B — expand supported configurations only as approved:** hard-mode support needs mover identity/type and safe support/proposed position in every Fits/FitsStep/repack/yield query, including spawn and recovery. Test recursive yield rollback and moving blockers. If hard mode stays unsupported, disable clearance for the entire battle when that mode is selected, explain the reason in debug, and require restart for changing the effective mode. Do not toggle clearance on/off mid-tick or silently fall back pair-by-pair between incompatible occupancy policies.

**Scope:** Introduce a clearly labelled ground clearance master toggle in the existing owning config, default OFF, restart-applied initially, with discoverable debug status/control in the existing right-side debug menu if suitable. Keep separation backend selection and worker controls independent. Display requested vs effective clearance, reason for fallback, active capable types/count (if available cheaply), and optional profiling-only skip counts/terrain rejection reasons. Debug overlay, if approved, shows the occupied top/clear underside for a selected unit only; no per-unit drawing or expensive full-map scan. Changes to authored clearance, physical height, scale, support policy or master setting are restart-applied and saved only through existing configuration paths. Reset/level unload/worker fallback must not retain stale type tables or buffers. Reinforcement types must already be included in the compiled catalogue or trigger a safe rebuild at an existing lifecycle boundary, never resize shared state inside scans. Reuse one fit contract for Original and ParallelA3; do not invent another production solver or replace the preferred backend. Audit normal pair contact, hard separation/repack, allied yielding chains, local avoidance/blocking, voluntary movement, placement/formation occupancy and contact/trample callbacks. For every path either support the same rule safely or explicitly gate unsupported configurations back to normal separation; no silent inconsistent behavior. Do not bypass a world obstacle check or discard spatial membership. Normal/hard modes need explicit support or documented conservative fallback. If clearance is disabled, no extra scan/worker dispatch or allocations in the hot path; existing default remains unchanged. Avoid global live toggles while incompatible overlaps exist; restart prevents reactivation push spikes.

**Acceptance:** Repeat lab scenarios in actual Test Clash, including infantry advancing beneath a stationary walker and tall walker advancing through packed allies/enemies, normal/parallel backends, bridge and slope limits, trample/charge, ranged/melee behavior, death, save/load, editor preview/reset and unsupported mode fallback. Match baseline with feature off, and inspect overhead in a 5k ordinary army. Test equivalent mixed-army workload on owner hardware. No production default-on without owner approval; no unrelated balancing or recruitment changes.

### WALKER2 — Elevated combat origins and physical interaction review

**Depends on:** LOCOMOTION1; coordinate with WALKER1/CLEARANCE3. Split into WALKER2A (read-only compatibility audit before CLEARANCE3 can become playable) and WALKER2B (separately approved elevated weapon/hit-volume changes after relevant foundation acceptance). Critical correctness fixes exposed by the audit must be explicitly scoped before enabling the production pilot. No automatic changes to every existing unit.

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
6. Do we need a reusable locomotion-profile resource immediately, or just the minimal optional overrides? Recommended defer profiles until real terrain variants need them. The first schema should be clearance plus an occupied-height override only if needed; leave profile resources, step-over and terrain resistances out of the initial patch.
7. Which first reference mesh and leg gait is approved? Recommended proxy for lab; real Strider as separate authored unit after foundation acceptance.
8. Should the future step-over and hover concepts remain deferred? Recommended yes, to avoid destabilizing current navigation optimization.
9. Does the owner accept a flat lab proof followed by a separate slope/transition extension, rather than requiring arbitrary uneven-terrain clearance in the first patch? Recommend that split, with no hidden production restrictions.
10. Should production phase one support only normal separation (both existing backends), with hard-mode clearance deferred unless explicitly approved? Recommend this for a contained rollout.
11. Are deliberately authored charge/trample attacks allowed against compatible pairs? Recommend preserving existing explicit attacks and testing them, with the first walker not a trampler. Pass-under by itself never inflicts damage.

## 7. Hard performance and scope boundaries

- SIM60, data-oriented state, shared broad phase and batched rendering remain the architecture. No independent foot physics, per-unit processing nodes, extra navigation agents, O(N²) unit checks, per-pair raycasts, duplicate spatial grids or unbounded worker jobs.
- Catalogue compatibility storage scales with unit types, not soldiers. Cache type indices/height samples only when necessary and reuse existing snapshots/buffers. Avoid per-pair allocations, locks, virtual calls and terrain queries. Any optimized filter must preserve the intended candidate budget semantics and parallel safety.
- Feature-off and ordinary-only workloads must remain baseline-equivalent in behavior; performance cost requires measured owner acceptance. Keep current SEP-A.3 rollout and other navigation roadmaps independent. No performance guarantees until measured on owner hardware.
- Authoritative tier, footprint, terrain permissions, movement, combat and cosmetic presentation remain distinct. Do not turn clearance into a universal collision/targeting mask. Preserve existing unit IDs, saves, catalogue ordering, deployment and mode eligibility.
- Follow CodePreferences: one focused commit per approved milestone, minimal validation, concise devlog entry for source implementation, separate source status and owner acceptance. Report limitations and changed files/settings. No implementation from this draft alone.

## 8. Suggested sequencing

**Recommended first authorized job:** LOCOMOTION1 only. No separation changes, no real unit and no speculative locomotion framework.

**Core path:** LOCOMOTION1 → CLEARANCE1A (flat lab) → owner review → CLEARANCE1B (supported uneven terrain) → CLEARANCE2 (matched validation) + WALKER2A (contact/combat audit) → owner acceptance → CLEARANCE3A (guarded production normal-mode pilot). CLEARANCE3B (hard mode / other extensions) follows only if needed.

**Independent paths:** LOCOMOTION2 (slope cap override) and WALKER1 (cosmetic gait) can each follow LOCOMOTION1 with separate approval. WALKER2B (new elevated combat behavior) follows relevant accepted foundation work. Real Strider creation is its own later unit-standard task; it needs the applicable gameplay and visual foundations but is not part of this roadmap implementation.

**Deferred:** LOCOMOTION3, STEP-OVER1 and HOVER1, exact foot contact, limb collision/health, stomp and automatic over-wall fire. This sequencing is a recommendation for review, not a locked plan or permission to start implementation.
