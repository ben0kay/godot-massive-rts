# BATTLE-LOAD ROADMAP — Responsive Fight startup and scalable battlefield activity

> **Master performance sequencing:** [claude-optimize.md](../../claude-optimize.md#master-performance-roadmap--2026-12-02) governs current priorities. Its static-preflight extension belongs to NAV-CACHE1 and BATTLE-LOAD1/2 below; NAV-PERF2A/B remains the live dynamic-overlay scope. Do not implement a separate NAV-PREFLIGHT or REFINE2 cache.

**Repository:** ben0kay/godot-massive-rts, main  
**Engine:** Godot 4 .NET / C#  
**Status:** BATTLE-LOAD0 and NAV-TERRAIN1B/1C completed (source implemented); owner validation pending. BATTLE-LOAD1 is Source Implemented — Awaiting Owner Validation. BATTLE-LOAD2 is Source Implemented — Awaiting Owner Validation. The NAV-QT1 tiled pilot is Rejected — Removed. Revised NAV-REGIONS1 is Source Implemented — Awaiting Owner Validation. WORLD-ACTIVITY1 remains conditional.
**Source baseline:** f6ed592 (NAV-TERRAIN1A source implemented; owner validation pending).

**Current sequencing (2026-12-06):** Follow the [unified master performance roadmap](../../claude-optimize.md#ordered-implementation-and-ownership). LOAD0/1/2, REGIONS1/1A and current movement baselines retained; HORIZON1 has preliminary owner evidence. Next [MOVE-MARCH1](../Navigation/MOVEMENT-OPTIMIZATION-ROADMAP.md#move-march1--replace-distant-infantry-execution-next), replacing ordinary distant execution. MARCH2 conditional; HORIZON2 and CRUISE3/PROD5 deferred. No new loading stage by default.

**Horizon preparation:** use existing bounded loading and effective-field ownership to evaluate stronger conservative clearance horizons and packed terrain facts. HORIZON0 audits current EDT/prefix/legacy proof costs and identities; HORIZON1 uses the existing prepared terrain inputs and shared short-envelope prefix where ready, with exact padded corridor fallback. It needs no additional clearance map or loading stage. Do not create a duplicate clearance field or remove PROD1/4 by assumption. Owner accepts up to ~10 seconds useful preparation; no artificial delay. See [HORIZON0/1 contract](../Navigation/MOVEMENT-OPTIMIZATION-ROADMAP.md#move-horizon0--exit-attribution-and-proof-readiness-audit). No loading implementation authorized by this documentation change.

**March preparation policy:** Reuse existing terrain/LOAD2 owners for shared direct-indexed static surface and exact triangle/height facts only where they demonstrably remove runtime work. Preserve live feature revisions, existing positive clearance sources and exact fallback; no duplicate map/cache or speculative full-map flow field. Owner accepts ~5–10 seconds useful prep, not mandatory delay. Track elapsed/slices/peak/retained memory. Persistent profile-aware route preparation for navigation responsiveness is a separate possible approved milestone, not part of MARCH1. Less movement CPU does not itself raise route budgets.

## Objective

Owner reports approximately 60 seconds between pressing Fight and battle start on a 768 × 768 map with 1,000 soldiers per faction; 256 × 256 is much faster. No timing capture yet. First expose honest loading progress, then diagnose and eliminate unnecessary startup work, preserve simulation correctness, and improve scaling to 1024 maps and approximately 5,000 active soldiers (larger counts optional stress only). Do not confuse loading latency with live FPS.

## Local milestone index (master roadmap governs execution)

| Order | Milestone | Scope |
| --- | --- | --- |
| 0 | BATTLE-LOAD0 | Source implemented / awaiting owner validation: shared loading screen and staged progress |
| 1 | BATTLE-LOAD1 | Startup timing, reuse NAV-TERRAIN1A diagnostics |
| 2 | BATTLE-LOAD2 | Optional bounded pre-Fight preparation foundation |
| 3 | NAV-CACHE1 | Reuse immutable map navigation data, revision-aware invalidation |
| 4 | NAV-TERRAIN1B / 1C | Completed (source implemented; `6e2a9c46`, `96b34733`); owner validation pending. See NAV-TERRAIN1.md. |
| 5 | NAV-REGIONS1 | Source Implemented — positive routing evidence; correctness pending; NAV-REGIONS1A source implemented |
| 6 | WORLD-ACTIVITY1 | Conditional distance-based environmental processing |

NAV-TERRAIN1A is already source implemented; do not repeat it. BATTLE-LOAD1 extends startup timing, not its obstacle diagnostics. Integrate with [NAV-TERRAIN1.md](../Navigation/NAV-TERRAIN1.md) and [combined terrain roadmap](../Navigation/NAV-AND-NATURAL-TERRAIN-ROADMAP.md). Preserve the existing dependencies for SLOPE1, RUGGED1 and SLOPE2; regional routing and world activity are optional evidence-driven follow-ups, not blanket prerequisites. BATTLE-LOAD0 is intentionally small and can be implemented separately by the assistant before Codex handles later phases.

## Mandatory preparation and source anchors

Read AGENTS.md and mandatory root documents in full; relevant UI/SciFi, BENCHMARK, navigation, obstacle, scenery and terrain guides. Inspect the live implementation before editing. Key paths:

- BENCHMARK/BenchmarkArena.cs: StartPaintedBattle overloads, spawning branch of _Process, initial target preparation (512/frame), finalization, renderer initialization, Clear and scene exit.
- BENCHMARK/BenchmarkArena.AutoBattlerPlaytest.cs: RefreshAutoBattlerFields, RebuildBattleNavigation, deployment restrictions.
- Tactical HUD and campaign deployment Fight callbacks, editor Test Clash/return, Benchmark panel, pause/withdraw/reset.
- GAMEPLAY/NAVIGATION/ObstacleNavigation.cs: per-catalog-type graphs, deferred constructor mode, BuildQueuedRoutes, exact corridor checks and route followers/cache.
- WORLD/OBSTACLES/ObstacleField.cs, ObstacleCellCompiler.cs; WorldPaint, ForestCover, ForestCrushing, WreckField, CommandBuildings; tier fields and bridge openings.
- GAMEPLAY/SIMULATION/SpatialGrid.cs, UnitState, CombatSystem.PrepareTargets; current simulation config.
- BENCHMARK/RTS/CommandSandbox.cs and Fortress Defense navigation lifecycle; inspect shared consumers, don't expand the initial loading UI to unrelated entrypoints unless they actually use Fight.

Current graph constructor generates clearance-checked corners and bridge approaches and allocates N² floats; checks N(N−1)/2 pairs per unit type. At Fight finalization RebuildBattleNavigation() is eager by default, including catalogue types not deployed. Deferred construction exists for some refreshes but still builds one entire graph synchronously when requested; merely enabling it can shift a freeze into live combat. NAV-TERRAIN1A already reports per-type constructor times, candidate counts, edge checks and memory, and has an opt-in bounded navigation setting (currently diagnostic only). Read its current docs. A 768 map has 9× the area of 256, but graph cost depends on obstacle/waypoint counts, not area alone. Static terrain is not inherently simulated every frame: SpatialGrid rebuilds occupied cells, and forests already have batching and event-driven work.

---

# BATTLE-LOAD0 — Loading screen and real stage progress

**Source implemented / awaiting owner validation.** The shared painted-battle owner shows a modal overlay, yields before synchronous setup, reports spawn/target counts and prepares the legacy graphs one per frame. Bounded navigation stays lazy. Individual legacy graph/field/renderer builds can still block; LOAD1 measures and LOAD2 slices expensive work. No algorithm or balance changes.

## Desired player experience

When Fight is accepted, immediately show a small centered navy/cyan loading overlay over the deployment view, dim the background and block duplicate input. Reuse existing UIMasterConfig and UI/SciFi styling and native Godot ProgressBar, not a new theme or interactive slider pretending to be progress. Keep it compact, readable and responsive at different viewport sizes. Suggested text (not new mandatory exact dimensions):

    PREPARING BATTLE
    Building navigation…
    [==================------]  ~75%
    Preparing battlefield routes

Stage names should reflect actual work, and measured counts should be displayed when available. A progress label is not a performance fix. No decorative delay or mandatory minimum duration once loading completes.

## Implementation

1. Locate actual Fight callbacks for tactical campaign/skirmish, Level Editor Test Clash and painted Benchmark battle. Create one reusable loading overlay/controller at the shared battle-start owner, or reuse an existing equivalent. Bind once; no separate screens per mode. Leave unrelated menu transitions and normal procedural generator loading untouched.
2. Validate deployment using existing rules before committing to startup. On accepted start, capture immutable deployment/settings (including authored headings, opening orders, priority, traps, seed) once, disable Fight and painting, display the overlay and yield a genuinely rendered frame before expensive synchronous initialization. A deferred call alone may run before a frame is presented; use the existing Godot frame-driven startup lifecycle or an explicit draw/frame boundary. Reject re-entrant starts. No simulation time, combat, reserves or mission dialogue advances while preparing.
3. Expose actual stage boundaries from StartPaintedBattle and the existing spawning _Process branch. Suggested phases: validating deployment (if substantial work), preparing battlefield/obstacles, spawning units (count/total), preparing targets (count/total), building navigation (graphs completed/total where available), initializing visuals/effects, ready. Use actual phases applicable to the mode, skip absent work, don't invent a completed count. Stage weights can be approximate and monotonic, explicitly labelled approximate. Within known-count phases use actual progress; unknown-length synchronous work may hold at the current value and show its label or native indeterminate mode. Never fake a time-based percentage or claim ETA.
4. Existing preparation already spans frames for unit spawning and initial targets. Preserve those budgets and counts. To show transitions before each costly phase, split orchestration at safe stage boundaries and yield between them. The initial small pass may still block during a single graph build; expose the navigation stage before that call. Where low-risk, split eager catalogue graph construction into one graph per preparation slice, retaining exact old graphs and routing behavior. Do not require a full incremental edge builder in LOAD0 (LOAD2 owns it). If even one graph is expensive, document the remaining freeze; don't claim an animated bar stays responsive during a blocked main thread. Keep Godot node/material/MultiMesh and RenderingServer work on the correct main thread; no unsafe Task.Run around engine objects.
5. Only mark 100% / close the overlay when the existing successful battle-ready transition has completed (units, initial targets, required navigation and renderers ready), immediately before normal simulation/HUD begins. Preserve pause, support controls, target initialization, army balance, mission dialogue and clock semantics. Do not run a second battle initialization on the next frame.
6. Handle invalid deployment, thrown preparation failures, scene exit, editor Return from Test, withdraw/reset and retry: hide/free overlay and clear pending state, restore appropriate UI and preserve valid deployment. Existing error reporting must remain visible. If cancellation during preparation is not safely supported, do not add a fake Cancel button; allow existing scene lifecycle to clean up. Cancel/exit invalidates any queued continuation. Preserve original exception context and do not swallow errors silently.
7. Minimal instrumentation needed for progress is allowed (counts/phase events); full timing report belongs to LOAD1. Reuse existing shared UI pattern, no loading scene duplication or extensive animation framework.

## Acceptance

- Fight immediately produces a visible overlay before expensive work, including on a 768 map; repeated clicks cannot launch duplicates.
- Labels and progress correspond to real work; phase count and completion are monotonic; graph stage is visible even if a graph stalls.
- Small maps do not wait unnecessarily. On successful battle, overlay disappears and normal HUD/clock/start events occur once.
- Invalid placement, retry and scene exit do not leave a stuck overlay or orphaned pending start.
- Same deployment, exact collision, combat and timing semantics once simulation starts; no graph algorithm or balance changes.
- Owner tests normal Skirmish/Campaign and editor Test Clash, 256 and 768 maps. Source review plus one practical build if available; note actual limitations. Update relevant docs and devlog, commit and push to main.

---

# BATTLE-LOAD1 — Measure the startup path

**Dependency:** LOAD0; reuse completed NAV-TERRAIN1A.

**Status:** Source Implemented — Awaiting Owner Validation.

`PERF-BATTLE-LOAD1` reports elapsed wall time, measured slices, process frames,
between-frame time, unattributed time, phase timings, and calling-thread
managed allocations. It records deployed and known reserve rosters against
catalogue graph costs, filtered field sharing and obstacle provenance. It
reuses the existing loading stages and graph timing. Legacy eager and bounded
on-demand scheduling continue to follow the current router settings.

See [report controls, configuration and limitations](../../BENCHMARK/README.md#battle-load1--retained-fight-startup-report).

Owner compares 256/512/768/1024 with 1k vs 1k on open and obstacle-heavy maps, identical roster, settings and repeatable seeds; include retry on unchanged map. Distinguish first-use shader/asset costs from warm starts. Do not infer timings from map area. Confirm principal blocker before choosing next optimization; if not navigation, prioritize measured bottleneck within separately authorized scope. No game behavior changes.

# BATTLE-LOAD2 — Optional pre-battle navigation preparation foundation

**Status:** Source Implemented — Awaiting Owner Validation. The Test Clash pilot
reuses the PROD1/PROD4 certificate owner and current effective fields. It adds
one bounded certificate attempt per loading frame and retains exact fallback.
See [controls and validation](../../BENCHMARK/README.md#battle-load2--optional-clearance-preparation).


**Historical revised LOAD2 scope (implemented; see status above):** LOAD1 source implemented, initial owner evidence sufficient to refine scope. On 256 and 768 maps Fight-to-ready was 276.604/294.971 ms, router 9.729/3.869 ms, zero eager graphs in bounded mode. Not matched comparisons; larger steep maps and warm retries still pending. Prioritize live simulation, not faster loading. Legacy incremental graph rewriting is deferred unless measured need returns.

- Extend the existing BATTLE-LOAD0/1 startup owner with one optional, bounded pre-Fight preparation stage after effective movement fields/router are ready and before battle-ready/SIM60. Reuse actual progress, cancellation/reset, error reporting and retained loading report. No separate loader, per-unit jobs or worker threads.
- Add a discoverable pre-Fight **Enable Experimental Navigation Preparation** master, default OFF, requested/effective state and profile scope. Use existing shared configuration and debug/deployment access; restart applies. Restricted/expensive profiles initially selected via existing data-driven traversal capabilities or explicit profile selection, not hard-coded unit names/tier. Derive demanded profiles from actual deployed ground units and known reserves; equivalent field/footprint/permission identities share; no aircraft or unused profiles. Unsupported/missing/late reinforcement uses existing path. No prepared heavy layer in infantry-only restricted mode.
- Stage existing work only: audit current MOVE-PROD1/4 immutable-field certificate owner and try a small real prewarm pilot for applicable selected fields if enabled by the independent movement switches. Reuse same proof storage, field identity, bounds, memory cap and verification; initialize battle ownership safely so prepared data is not discarded/rebuilt on first tick. No duplicated proof grid or new navigation graph. If current lifecycle cannot safely accept prewarm without architectural changes, keep original demand-driven proof build; report blocker and deliver preparation stage/demand diagnostics without fake work. Do not enable dormant PROD1/4 implicitly. Heavy profile selection for future advanced layers is distinct from field-wide short-step certificates.
- Bound work per slice and total preparation time/memory with explicit policy; do not run unbounded synchronous builds. Stop at budget and fall back safely, display honest ready/skipped/unsupported counts. Avoid prewarming legacy corner graphs merely to use time. Bounded and legacy routing behavior unchanged. Preserve existing authored placement/bridge/slope legality, targeting and movement. No blocking live preparation added. No stale prepared data after field replacement/map changes/retry; static cross-retry reuse and dynamic overlay work belong to NAV-CACHE1 and NAV-PERF2A/B.
- Extend PERF-BATTLE-LOAD1 with requested/effective preparation policy, demanded/selected profiles, jobs/fields completed/skipped, actual elapsed/max slice/bytes, reasons and existing proof readiness. F6/F7 reports continue via pinned Debug capture toolbar; distinguish prebuilt vs live-built proofs. Avoid forcing any graph build for reporting. Feature OFF means no extra allocations/scans/jobs/stage attributable to experiment. Use original behavior on unavailable data.
- Owner checks: same saved 256 and 768/1024 mountainous maps with a few tanks, infantry-only map, unchanged retry, toggles independently on/off (including PROD1/4 off), reset/exit, dynamic changes. Compare loading report and standard/deep capture at matched settings/army/camera/ticks; do not claim live speedup from prewarm alone. One basic build if practical, owner performs extensive testing.

**Out of scope:** new grid, connected regions, quadtree, native slope migration, new search topology, all-pairs paths, profile-wide route caching, parallelism, changes to unit balance, engagement or separation. Revised NAV-REGIONS1 owns the next connectivity substrate after QT1 removal. Do not create another roadmap.

**Owner evidence / follow-up:** See [master 512-map capture and next pilot](../../claude-optimize.md#2026-12-04--load2-owner-evidence-512-mountainous-map). LOAD2 observed prewarm, but reports not matched. NAV-CACHE1 separates demand selection, certificate construction and frame gaps, and makes the certificate work budget configurable.

# NAV-CACHE1 — Reusable static navigation data

**Status:** Original tiled pilot (NAV-QT1) is Rejected — Removed. Retain LOAD2's independent short-step certificate prewarm, corrected timing and configurable certificate budget. Static connectivity and revision handling now belong to revised NAV-REGIONS1, not a separate cache implementation. Reuse existing loading stage/demand selection; see [current unified connectivity-first sequence](../../claude-optimize.md#ordered-implementation-and-ownership). No persistent disk cache, no stale battle-local damage, no speculative cross-retry caching.

# NAV-TERRAIN1B / 1C — Bounded shared route planning

**Status:** Completed (source implemented) — awaiting owner validation.

Use the existing [NAV-TERRAIN1.md](../Navigation/NAV-TERRAIN1.md) full plan, not duplicate implementation. 1A is already source implemented. Complete 1B's candidate simplification, exact collision/clearance, safe local refinement and bounded work before 1C increases authoring limits. Integrate LOAD2 scheduler/cache rather than introducing independent jobs or keys. Keep exact collision on all cells, including distant ones. Preserve river and bridge connectivity, tier-specific movement, both factions, attack ranges and saved maps. Then proceed with the existing natural slope roadmap as authorized.

# NAV-REGIONS1 — Optimistic connectivity and search admission

**Source Implemented — Awaiting Owner Validation.** See the [implemented control, budgets and caller coverage](../../BENCHMARK/README.md#nav-regions1--optimistic-terrain-connectivity). Supersedes the previous coarse portal/region pathfinder proposal and NAV-TERRAIN1D's overlapping scope. Follow the [connectivity-first technical contract](../../claude-optimize.md#connectivity-first-technical-contract). Rasterize effective permanent movement blockers, compute sound optimistic components, integrate safe route admission and attack-zone eligibility in existing router/targeting. Keep exact collision and original pathfinder; unknown falls back. Do not build a new search engine. NAV-REGIONS1A builds compact block presence summaries during the same preparation pass and reports array payload and work within the existing budgets. NAV-REGIONS2 conservative grid A* deferred unless reachable-detour profiling justifies it. MOVE-PROD2A/B is source implemented. Conservative clearance fields for participating infantry/archer effective geometry use existing preparation owner, independent of restricted connectivity demand, with bounded complete publication and full dynamic obstacle invalidation. See master technical contract; no additional loading stage architecture.

Owner accepts roughly 10 seconds of useful map-load or Fight preparation for sustained runtime savings. Current complete navigation map builds are already inexpensive. Preserve default budgets until measured need. MOVE-CRUISE2 now prepares bounded static surface flags and triangle gradients under existing terrain/loading ownership (owner ~1.16k reports: 1,015,808 B gradient payload, 1.808–2.263 ms prewarm, 0 prepared surface cells; separate Fight-to-end 473.576 ms). Surface-bearing maps and correctness remain unvalidated. For any later preparation, account for actual geometry/terrain revisions, dynamic changes, complete publication, cancellation, elapsed/slice/retained/peak bytes and exact fallback. No separate loader, artificial wait, duplicate field or unconditional full-map precompute. Future map-load/deployment preparation and exact same-map retry reuse remain conditional.

# WORLD-ACTIVITY1 — Conditional active/dormant environmental chunks

**Dependency:** startup and live profiling establish an actual remaining map-size-dependent cost. Not needed just because a map is large. Reuse existing terrain/scenery chunk batching, occupied-cell grid and event-driven effects.

Prototype 64 × 64 world-unit activity regions and activation radius 128 units (proposed starting values, not mandatory tuning). Track nearby units, active relevant buildings, projectiles/hazards and effects through existing spatial/event data at bounded cadence. Consider larger wake radius and shorter sleep hysteresis, or conservative swept-motion prewake so fast movers, reserves, teleport/support arrivals and long-range actions do not miss effects. Distinguish render visibility from gameplay activity; camera can inspect unoccupied terrain, and strategic view still shows the entire map.

- Static heightfields, exact collision, LOS, navigation and map boundary remain queryable everywhere. Do not delete or deactivate blockers because no units are nearby; never make an empty river traversable or invalidate a long-distance route.
- Gate only measured expensive local cosmetic or environmental update work (tree fade/sway/leaf feedback, inactive cosmetic effects, local presentation updates) not already event-driven. Use existing active lists; settle/restore tree opacity and sway before sleep, wake without pop or stale visuals. Existing ForestCrushing.Step early-outs when inactive; don't add another scan to optimize an already idle subsystem.
- Active projectiles, damage, fire with gameplay consequences, geothermal hazards, timers, reinforcement/citadels, building production, targeting and AI remain authoritative; no sleeping distant units or changing combat resolution in this milestone. If a gameplay system needs local indexing, prove equivalent behavior including offscreen interactions and wake-ahead.
- Rendering uses camera culling/LOD independent of unit activity. Lazy visual streaming only if profiling proves loading or memory benefits, with prefetch, bounded upload, hysteresis and no disappearance in visible map/preview. Keep existing static data loaded where cheap.
- Add optional shared config/master switch with dormant disabled path, debug active region/counts and measured avoided work. No per-frame full-map scan, per-chunk process node, individual terrain simulation objects or duplicated spatial grid. Start with one demonstrated expensive subsystem, measure and expand only if justified.

Acceptance: same battle outcome/authoritative effects with feature on/off under identical conditions (account for existing route timing variability); camera over empty terrain still works; fast arrivals wake safely; long-range shots, water/cliffs/bridges and offscreen destruction remain correct. Report active regions, CPU/GPU costs and actual savings. Reject if extra bookkeeping outweighs benefit.

## Shared validation and targets

Aspirational Fight-to-ready targets for already loaded maps with 2,000 soldiers: 256 under 1 s, 512 under 2 s, 768 under 3 s, 1024 under 5 s. These are goals, not measured results. Also compare 10k and 25k soldiers when owner chooses. Measure actual phases and first live-frame spikes separately; do not merely shift cost into deployment or combat. Include cold and warm/retry timings, direct/open and complex obstacles, bridge clearance, mixed infantry/armor, later reinforcements, wreck/forest changes, and editor Test Clash. Keep loading overlay understandable if time targets are missed.

Follow repository minimal validation: focused diff/source review, one practical build if available, owner gameplay/FPS checks. For each authorized implementation update docs and roadmap status, append one concise devlog entry and push a focused commit to main. Never claim engine tests or actual speedup without evidence.
