# Movement Lab — SEP-A Incremental Optimization Roadmap

**Decision date:** 2026-12-03 · **Scope:** Movement Lab only · **Target:** 5,000 simultaneously active units at SIM60.
**Status:** SEP-A is the owner-preferred reference; A.1 has inconclusive performance results. A.2 is source implemented and awaits owner runtime validation. Subsequent milestones are deferred. No production adoption authorized.

Read AGENTS.md and its mandatory root documentation, the [lab README](../README.md), and the [general Movement Lab roadmap](../../../plans/MOVEMENT-LAB-ROADMAP.md). This document is authoritative for the next separation experiments; older A–D comparisons in those documents are historical.

## 1. Research findings and direction

- Weighted Grid (sep.baseline): original reference, superseded by A.
- SEP-A (sep.optimized-a, ../LabOptimizedSeparation.cs): footprint-sized contiguous grid, forward half-stencil, weighted pair corrections and terrain acceptance. Owner reports stable 60 FPS at 5,000 uniform infantry and 5,000 mixed-footprint units. Preferred reference for future production adaptation.
- SEP-B (sep.directional-b): rejected after opposing armies stopped collectively for about three seconds; strict sweeps and reservations are suspected contributors.
- SEP-C (sep.soft-c): rejected for excessive physical overlap despite acceptable FPS.
- SEP-D (sep.predictive-d): similar visuals to A, but extra predictive cost. Not being pursued.
- Weighted Grid and B/C/D are retired from the dropdown. Their source, documentation and stable IDs remain available for research. Off remains a diagnostic.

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

The Physical separation dropdown offers Off, SEP-A — Original (default), SEP-A.1 — Optimized Collision Mathematics, and SEP-A.2 — Redundant Collision Elimination. The other benchmark defaults carry over. Loading a snapshot with a retired solver stages Original and displays the substituted ID in the load notice. The original file remains intact until explicitly saved over.

Preserve original A and its stable ID permanently as the benchmark. Assign each new variant a stable ID, explicit version label and separate selected profile/path. Share unchanged code and buffers where practical, but select optimization paths outside hot loops. Original A must not acquire extra allocations, calculations or significant overhead. No inactive solver work, no duplicate live physical solver. A variant builds on the last owner-approved version, not automatically on rejected experiments. Preserve prior accepted versions and support direct comparisons with original A. Retain archived algorithm IDs for compatibility; explicitly report or handle legacy snapshots without silently changing their meaning.

Each milestone needs owner gameplay and performance acceptance before inheritance. Record status (Planned / Source Implemented / Awaiting Owner Validation / Accepted / Rejected), actual changes, IDs, settings, benchmark conditions/results and known limitations here. No implementation from future roadmap entries without separate approval.

## 3. LAB-SEP-A.1 — Optimized Collision Mathematics

**Source implemented · Awaiting owner validation.** A.1 uses stable ID `sep.optimized-a.1`. The solver builds a run-local cache from edited catalogue radii, weight, push resistance and configured gap. It uses one cached contact radius, squared radius and pair of mobility ratios for a uniform deployment. Mixed deployments store a type ID per occupied slot and select the same coefficients from a small ordered type-pair table. Reset and fresh benchmark runs reconstruct the cache. Strength stays in the original push calculation.

A.1 uses the same squared-distance rejection, square root, direction and coincident-position axis as Original. It keeps grid construction, traversal, accumulation, budgets, passes and terrain acceptance. For below-cap corrections, the squared cap check avoids a length calculation. Borderline or over-cap corrections use the original clamp. Roundoff near the cap boundary is covered by the correction checks. Both variants gate the same diagnostics behind detailed profiling and report nested scan and response CPU separately from grid and correction application. Original uses its original per-slot radius and mobility math and allocates no A.1 pair table.

### A.1 validation

Use fixed-tick A/B and Shift+F6 captures with identical deployment, tick count, catalogue, settings, profiling, camera and power profile. Compare A and A.1 at 1k / 2.5k / 5k infantry, 5k mixed-footprint, and sustained combat-off movement. Validate small cases of identical and mixed radii, differing weight/resistance, coincident positions, stationary blockers and terrain-clipped pushes. Keep common final overlap sampling enabled for quality comparisons; it is a bounded sample, not an exact census.

Record total sim and separation ms/tick, nested grid and clearance, scan/response cost (explicitly measured or labelled residual), candidate counts, budget hits, penetration, final overlap sample, movement progress, crowd stalls, time to range, achieved SIM60 and rendered FPS/1% lows. Natural movement and physical correctness are primary acceptance criteria. A 15–25% separation CPU reduction would be useful, but is an aspiration, not a result or requirement to sacrifice quality.

Source and diff review passed. A standalone float32 model matched the two response formulas for identical and mixed footprints, differing mobility, both coincident ID parities, stationary blockers and a simulated terrain rejection. A separate cap boundary check found no mismatches in 700,000 samples across seven caps. The .NET SDK was unavailable for a build or in-engine A/B. The standalone model does not exercise the Godot terrain implementation or measure runtime performance.

### Preliminary owner comparison

| Metric | Original A | A.1 |
| --- | ---: | ---: |
| Average FPS | 59.9 | 59.6 |
| Simulation CPU/tick | 10.508 ms | 11.075 ms |
| Separation CPU/tick | 6.823 ms | 7.587 ms |
| Mean observed penetration | 0.190 | 0.188 |
| Skipped ticks | 0 | 0 |

The rendered captures had different durations and casualty counts. A.1's benefit remains inconclusive and the owner selected Original as the base for A.2.

## 4. LAB-SEP-A.2 — Redundant Collision Elimination

**Source implemented · Awaiting owner validation.** Stable ID `sep.optimized-a.2`. A.2 uses Original's contact and push calculations, grid, correction cap and terrain acceptance.

After packing each pass's live positions, A.2 summarizes occupied cell center bounds and the largest effective radius. It checks the four forward neighbors when an occupied cell pair represents at least four possible pairs before the candidate budget is applied. It rejects a group only when the minimum squared distance between cell contents is at least the square of the two maximum radii added to the gap. Both comparisons use the same float operations as Original. Own-cell contacts and uncertain neighbors go through the original scan.

The candidate budget still determines the same prefixes before any range is rejected. Rejected candidate slots consume budget and retained slots preserve their order. All living stationary units remain in the grid and are eligible for correction and blocking. A.2 rebuilds its summaries before every pass using the latest positions and live occupancy, including any displacement from terrain-accepted pushes. Run reset rebuilds from edited footprints and gap. No previous-pass or previous-tick clearance is retained. Exact cache invalidation would add position and membership tracking to save comparatively cheap distance checks, so this experiment measures the same-pass group proof first.

A.2 allocates one 20-byte bounds struct and one byte mask per existing grid cell capacity on the project’s single-precision runtime. It reuses those arrays. Preparation adds two bounded sweeps of cell entries and one sweep of packed positions. Dense neighboring cells and sparse singleton pairs may provide little savings, so measure total separation CPU, which includes this overhead. Detailed captures report potential candidates within the original budget, group rejects, individual checks, contacts and budget hits. Bounds and mask construction have a separate nested timing. Applying the masks is included in scan and response time. Grid construction and correction retain their separate timings.

### A.2 acceptance

A standalone float32 model matched Original contact order and candidate-budget counters in 640 pass snapshots, with 10,463 group rejects. It covered varied footprints, budgets, gaps, coincident positions and new snapshots after corrections and movement. The .NET SDK was unavailable, so the C# build and in-engine comparisons, including terrain clipping, remain pending.

Use Original for **Fixed-tick A** and A.2 for **Fixed-tick B**. Match seed, deployment fingerprint, catalogue, settings, tick duration, profiling, and independent final overlap sampling. Compare Dense melee at 1,000, 2,500 and 5,000, Mixed infantry and tanks at 5,000, Stationary armies, Infantry vs stationary ranged, Tank through allied infantry, Narrow passage and Continuous march with combat off. Use matched rendered captures for visual quality, FPS and SIM60.

Check that candidates and budget hits match, overlaps and penetration agree, and possible contacts introduced by movement or the first correction pass still reach the Original response. Include mixed radii, coincident and stationary bodies, terrain-clipped corrections and reset with changed gap and footprint settings. Evaluate group rejects against total separation CPU and both bookkeeping and scan timings before accepting A.2.

If the experiment is approved for transfer, compute conservative bounds from the production solver's actual per-pass position and footprint snapshot. Preserve production pair budgets and order, and keep candidate rejection separate from allied yielding, terrain clipping and displacement. Independently profile the prep and filtering cost in production.

## 5. Later milestones

| Milestone | Scope | Status |
| --- | --- | --- |
| LAB-SEP-A.3 | Parallel physical separation | Planned |
| LAB-SEP-A.4 | Mixed-footprint spatial indexing if profiling justifies it | Deferred / low priority |
| LAB-SEP-A.5 | Experimental GPU compute | Deferred |

**A.3:** Parallelize immutable snapshot pair work with bounded reusable worker-local corrections or another race-free deterministic reduction. Preserve pair coverage, budgets and correction quality; include scheduling/reduction/synchronization in timings. Keep scene/terrain thread-safety constraints and reset lifecycle. No new work when original A is selected.

**A.4:** Large deployed footprints set the current grid width. Investigate finer or multi-size indexing only if mixed-army profiling proves significant wasted candidates. Owner already reports 60 FPS for mixed 5k, so this is lower priority. Preserve cross-size pair coverage and bounded memory.

**A.5:** Separate research on GPU-resident data and compute collision response, transfers, readback/synchronization, terrain acceptance and determinism. Measure end-to-end simulation and renderer impact, not kernel-only speed. No GPU migration until separately approved.

## 6. Production transfer

The lab is an independent experimental harness. Maintain a clear mapping from each accepted variant's data, grid, pair processing and correction stages into production GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs. Production integration must preserve terrain clearance, slope and tier limits, trample, allied yielding, stationary blockers, existing diagnostics and SIM60. Do not replace production solver or assume lab performance transfers directly. Require a separate owner-approved integration milestone with an independent selectable baseline and matched production benchmarks.
