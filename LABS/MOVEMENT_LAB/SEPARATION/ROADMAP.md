# Movement Lab — SEP-A Incremental Optimization Roadmap

**Decision date:** 2026-12-03 · **Scope:** Movement Lab only · **Target:** 5,000 simultaneously active units at SIM60.
**Status:** SEP-A is the owner-preferred reference; A.1 planned, subsequent milestones deferred. No production adoption authorized.

Read AGENTS.md and its mandatory root documentation, the [lab README](../README.md), and the [general Movement Lab roadmap](../../../plans/MOVEMENT-LAB-ROADMAP.md). This document is authoritative for the next separation experiments; older A–D comparisons in those documents are historical.

## 1. Research findings and direction

- Weighted Grid (sep.baseline): original reference, superseded by A.
- SEP-A (sep.optimized-a, ../LabOptimizedSeparation.cs): footprint-sized contiguous grid, forward half-stencil, weighted pair corrections and terrain acceptance. Owner reports stable 60 FPS at 5,000 uniform infantry and 5,000 mixed-footprint units. Preferred reference for future production adaptation.
- SEP-B (sep.directional-b): rejected after opposing armies stopped collectively for about three seconds; strict sweeps and reservations are suspected contributors.
- SEP-C (sep.soft-c): rejected for excessive physical overlap despite acceptable FPS.
- SEP-D (sep.predictive-d): similar visuals to A, but extra predictive cost. Not being pursued.
- Preserve historical source and documentation for all experiments; remove Weighted Grid and B/C/D from the selectable menu during A.1. Keep Off as a diagnostic. Do not delete stable IDs or silently reinterpret saved experiments.

### Measured reference (owner, Performance power profile)

Dense melee, flat, seed 12345, 5,000 Circle infantry, fingerprint 20110D6C4EC974E5, spacing 0.8, distance 10, density 1, auto columns, combat on, target interval 12, nearest-local / preferred / direct / clamped / avoidance off, slope penalty 0.50, 1x. Separation: two passes, budget 64, gap 0, strength 0.8, cap 0.3.

| Metric | Original A | Latest A | Latest D |
| --- | ---: | ---: | ---: |
| Render FPS | 60.1 | 59.9 | 45.6 |
| Approx. 1% low FPS | 50.2 | 41.5 | 10.2 |
| Total simulation ms/tick | 10.005 | 10.508 | 13.679 |
| Combined separation ms/tick | 6.591 | 6.823 | 10.254 |
| Physical separation ms/tick | 6.591 | 6.823 | 6.964 |
| Predictive avoidance ms/tick | 0 | 0 | 3.290 |
| Mean observed penetration | 0.190 | 0.190 | 0.189 |
| Achieved Hz | 60.0 | 59.9 | 59.9 |
| Skipped ticks | 0 | 0 | 0 |

Latest A: 583 ticks / 9.72 simulated seconds, 5,000 to 3,377 alive; grid 0.699 ms/tick, correction application/clearance 1.051, remaining separation 5.073 (derived residual, not directly instrumented scan time). Candidates 44,784,149, observed overlaps 12,772,356, max penetration 0.699, zero budget hits, zero crowd stall. D: 636 ticks, 5,000 to 3,117 alive, zero crowd stall, 804,033 avoidance budget hits. D total simulation cost about 30% higher in these captures. Runs differ in duration and survivor counts; use matched fixed-tick tests for causal claims. Mixed-footprint 5k success is owner-reported without detailed capture here.

Earlier A at 18.827 ms/tick and D at 24.058 ms/tick were measured under an incorrect laptop power profile. The owner restored Performance mode and A returned to near its earlier performance. Do not treat those restricted-power recordings as software regressions or use them for comparative claims.

## 2. Versioning and acceptance contract

The Physical separation dropdown is the master selector. A.1 includes the UI cleanup and versioning foundation (no separate implementation milestone needed). Intended initial menu after A.1: Off, SEP-A — Original, SEP-A.1 — Optimized Collision Mathematics. Make original A the startup separation choice, preserve all other startup benchmark defaults. The current source still has the old selectors/default until this work is implemented.

Preserve original A and its stable ID permanently as the benchmark. Assign each new variant a stable ID, explicit version label and separate selected profile/path. Share unchanged code and buffers where practical, but select optimization paths outside hot loops. Original A must not acquire extra allocations, calculations or significant overhead. No inactive solver work, no duplicate live physical solver. A variant builds on the last owner-approved version, not automatically on rejected experiments. Preserve prior accepted versions and support direct comparisons with original A. Retain archived algorithm IDs for compatibility; explicitly report or handle legacy snapshots without silently changing their meaning.

Each milestone needs owner gameplay and performance acceptance before inheritance. Record status (Planned / Source Implemented / Awaiting Owner Validation / Accepted / Rejected), actual changes, IDs, settings, benchmark conditions/results and known limitations here. No implementation from future roadmap entries without separate approval.

## 3. LAB-SEP-A.1 — Optimized Collision Mathematics

**Planned.** Implement only this milestone when authorized by the owner, including section 2.

Inspect LabOptimizedSeparation.cs, LabAlgorithms.cs, LabUnits.cs, LabRun.cs, the controller and LabCapture.cs. A currently builds a padded contiguous grid per pass, uses own-cell successors and four forward cells, accumulates weighted pair pushes, clamps and terrain-checks correction. Keep targeting index and search radius independent.

- Precompute compatible unit-pair contact distances, squared contact distances, relative mobility/push weights and reusable response coefficients where profitable. Respect edited unit definitions and gap/strength changes; rebuild at run initialization/reset. Measure whether lookup costs negate benefits.
- Optimize ScanRange: squared-distance rejection first; reduce repeated divisions, radii, mobility ratios, redundant vector arithmetic and unnecessary square roots. Prefer algebraic equivalence, not approximations that materially alter behavior.
- Investigate a uniform-radius/mobility fast path selected once per configuration, with a correct general mixed-footprint path. Do not assume same radius implies same mobility.
- Reduce unnecessary diagnostic work when detailed profiling is off; maintain equal profiling accuracy and matched settings in comparisons. Do not manufacture a speedup by counting less only in A.1.
- Optimize zero correction rejection and clamping if worthwhile. Preserve terrain acceptance, cap, strength, passes, budget, pair traversal/order, stationary blockers, weighted response, coincident-position handling and all non-separation behavior. Document any floating-point differences.

Do not skip contacts, reduce passes/frequency, redesign grids, parallelize, add GPU work or change production code in A.1.

### A.1 validation

Use fixed-tick A/B and Shift+F6 captures with identical deployment, tick count, catalogue, settings, profiling, camera and power profile. Compare A and A.1 at 1k / 2.5k / 5k infantry, 5k mixed-footprint, and sustained combat-off movement. Validate small cases of identical and mixed radii, differing weight/resistance, coincident positions, stationary blockers and terrain-clipped pushes. Keep common final overlap sampling enabled for quality comparisons; it is a bounded sample, not an exact census.

Record total sim and separation ms/tick, nested grid and clearance, scan/response cost (explicitly measured or labelled residual), candidate counts, budget hits, penetration, final overlap sample, movement progress, crowd stalls, time to range, achieved SIM60 and rendered FPS/1% lows. Natural movement and physical correctness are primary acceptance criteria. A 15–25% separation CPU reduction would be useful, but is an aspiration, not a result or requirement to sacrifice quality.

Follow the repository minimal validation policy: focused source/diff review, one basic build if practical for code changes, bounded targeted comparisons only; owner runtime validation is final. Update this roadmap and lab README, append devlog for implementation, commit/push to main.

## 4. Later milestones (not authorized by A.1)

| Milestone | Scope | Status |
| --- | --- | --- |
| LAB-SEP-A.2 | Safe elimination of redundant collision checks | Planned |
| LAB-SEP-A.3 | Parallel physical separation | Planned |
| LAB-SEP-A.4 | Mixed-footprint spatial indexing if profiling justifies it | Deferred / low priority |
| LAB-SEP-A.5 | Experimental GPU compute | Deferred |

**A.2:** Investigate skipping repeated verified-clear, unchanged stationary pairs or cells with conservative validity proofs. Still index all living stationary blockers, resolve existing overlaps, handle movements from ordinary motion and prior correction passes, reset/spawn/death and attribute changes. Never skip just because voluntary movement is zero. Preserve traversal/budget semantics or document any change. Cache overhead must be justified by measurements.

**A.3:** Parallelize immutable snapshot pair work with bounded reusable worker-local corrections or another race-free deterministic reduction. Preserve pair coverage, budgets and correction quality; include scheduling/reduction/synchronization in timings. Keep scene/terrain thread-safety constraints and reset lifecycle. No new work when original A is selected.

**A.4:** Large deployed footprints set the current grid width. Investigate finer or multi-size indexing only if mixed-army profiling proves significant wasted candidates. Owner already reports 60 FPS for mixed 5k, so this is lower priority. Preserve cross-size pair coverage and bounded memory.

**A.5:** Separate research on GPU-resident data and compute collision response, transfers, readback/synchronization, terrain acceptance and determinism. Measure end-to-end simulation and renderer impact, not kernel-only speed. No GPU migration until separately approved.

## 5. Production transfer

The lab is an independent experimental harness. Maintain a clear mapping from each accepted variant's data, grid, pair processing and correction stages into production GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs. Production integration must preserve terrain clearance, slope and tier limits, trample, allied yielding, stationary blockers, existing diagnostics and SIM60. Do not replace production solver or assume lab performance transfers directly. Require a separate owner-approved integration milestone with an independent selectable baseline and matched production benchmarks.
