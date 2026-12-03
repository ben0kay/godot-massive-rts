# Movement Lab — SEP-A Incremental Optimization Roadmap

**Decision date:** 2026-12-03 · **Scope:** Movement Lab only · **Target:** 5,000 simultaneously active units at SIM60.
**Status (2026-12-03):** Original SEP-A remains the permanent reference. A.3 is the owner-preferred lab solver following successful 5,000- and 10,000-starting-unit rendered benchmarks; use four or eight workers (eight fastest measured, four a useful lower-worker option). A.1/A.2 showed no demonstrated benefit. A.3.1 is proposed; mixed-footprint/terrain and sustained-load acceptance remain open. Production target remains 5,000 simultaneous active units; 10,000 is optional lab stress testing, not a production commitment. No production adoption authorized.

Read AGENTS.md and its mandatory root documentation, the [lab README](../README.md), and the [general Movement Lab roadmap](../../../plans/Navigation/MOVEMENT-LAB-ROADMAP.md). This document is authoritative for the next separation experiments; older A–D comparisons in those documents are historical.

## 1. Research findings and direction

- Weighted Grid (sep.baseline): original reference, superseded by A.
- SEP-A (sep.optimized-a, ../LabOptimizedSeparation.cs): footprint-sized contiguous grid, forward half-stencil, weighted pair corrections and terrain acceptance. Owner reports stable 60 FPS at 5,000 uniform infantry and 5,000 mixed-footprint units. Permanent comparison reference; A.3 is now preferred for future production evaluation.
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

The Physical separation dropdown offers Off, SEP-A — Original (default), SEP-A.1 — Optimized Collision Mathematics, SEP-A.2 — Redundant Collision Elimination, and SEP-A.3 — Multithreaded Physical Separation. The other benchmark defaults carry over. Loading a snapshot with a retired solver stages Original and displays the substituted ID in the load notice. The original file remains intact until explicitly saved over.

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

### Preliminary owner comparison

Dense melee, flat terrain, seed 12345, fingerprint `20110D6C4EC974E5`, 5,000 Circle infantry, combat on, spacing 0.8, density 1, distance 10, target refresh 12, two passes, budget 64, gap 0, strength 0.8 and cap 0.3.

| Metric | Original A | A.2 |
| --- | ---: | ---: |
| Average FPS | 465.4 | 342.8 |
| Approx. 1% low FPS | 75.0 | 63.1 |
| Simulation ms/tick | 8.724 | 10.081 |
| Separation ms/tick | 5.692 | 6.823 |
| Scan and response ms/tick | 4.182 | 4.276 |
| Grid ms/tick | 0.665 | 0.832 |
| Correction application ms/tick | 0.840 | 1.004 |
| Mean / max observed penetration | 0.190 / 0.699 | 0.190 / 0.699 |
| Skipped ticks | 0 | 0 |

A.2 rejected 429,027 of 44,159,951 potential candidates (0.97%) and spent 0.704 ms/tick preparing bounds and masks. Bookkeeping outweighed the savings in this capture. Durations and surviving populations differed, so the result is preliminary. Original remained the preferred reference at that stage; A.3 now leads the owner benchmarks.

## 5. LAB-SEP-A.3 — Multithreaded Physical Separation

**Source implemented · Owner-preferred in tested dense-melee workloads; further terrain/mixed-roster validation pending.** A.3 (`sep.optimized-a.3`) derives directly from Original SEP-A. The simulation thread builds the same contiguous grid and holds its packed positions, IDs, radii and mobilities read-only during each worker batch. Every worker owns a contiguous range of source slots, including ranges that start inside a busy cell. The partition uses a reusable prefix sum of the original budget-limited pair count plus one unit of overhead per owner slot. Candidate order within each slot, pair coverage and mobility math are Original's.

**A.3 workers** stages the next Reset. Automatic selects up to four execution lanes and leaves two logical processors free where possible. Manual settings offer 1, 2 and 4, with 8 on processors where at least eight logical CPUs are available. Counts include the simulation thread and are capped by the logical CPU count. Fewer than 512 live units run serially. For larger passes the effective count also scales with budgeted work at roughly one lane per 4,000 candidates, capped at the run's worker limit. One worker follows the same A.3 scanner with the Original accumulation order.

The simulation thread scans its own range while reusable work items run on the .NET thread pool. Each worker accumulates both sides of each pair in its own correction array. Completion is synchronized before buffers are read, corrections are reduced in range order, and the simulation thread clamps and checks terrain before the next pass. Workers touch no scene nodes, renderer, terrain, or live unit state. Passes join synchronously, so pause, reset, benchmark cancel and scene exit leave no outstanding jobs or solver-owned threads.

Extra storage is one eight-byte correction vector per deployed slot per additional lane, plus an eight-byte work prefix per slot for multi-lane runs and small worker records. Each pass clears only the active lanes' live prefixes and reduces only active lanes. Parallel grouping changes floating-point summation order. Identical snapshots with the same partition have a stable reduction order, while long runs can diverge from Original or from other worker counts. Partition, clear, dispatch, waiting and reduction can dominate at low pair counts. Candidate balance measures pair counts, which approximate work because actual overlaps cost more.

Detailed captures report configured, available and peak effective workers, serial and parallel pass counts, per-lane candidates and the worst pass's busiest-to-mean candidate ratio. Partition, clear and reduction timings are elapsed on the simulation thread. Scan elapsed includes queue dispatch, the simulation lane and join. Longest worker scan is a wall-time observation per pass. Total separation includes all stages and is comparable against Original with identical profiling.

Use Original for Fixed-tick A and A.3 for Fixed-tick B. Repeat for 1, 2, 4 and Automatic. A.3 can also occupy both arms when only worker count changes. Match seeds, fingerprint, catalogue, terrain, tick count, profiling and independent overlap sampling. Test 100 soldiers, 1,000/2,500/5,000 infantry, 5,000 mixed footprints, stationary armies, allied tank passage, narrow passage and continuous movement with combat off. Compare total separation and simulation elapsed, overlap sampling, penetration, progress and crowd stalls. Use matched rendered runs for FPS and SIM60. Recheck coincident pairs, stationary blockers, terrain clipping, repeatability for each worker count and lifecycle transitions in Godot.

A standalone float32 model compared 40 snapshot and worker-count combinations. Candidate order, coverage and overlap counts matched Original. Single-lane corrections matched exactly and the largest parallel correction component difference was 0.00000155 world units before clipping. The .NET SDK was unavailable, so the model does not validate the C# threading lifecycle or Godot results.

A potential production trial would require an immutable snapshot of production collision inputs, bounded worker memory and measured contention with other phases. It would keep terrain, trample, yielding and authoritative position changes on the simulation thread and require separate approval and rollout controls.


### Owner runtime results — 2026-12-03

All captures use Dense melee, flat, seed 12345, 100% Circle both sides, combat on, auto columns, spacing 0.8, density 1, distance 10, target interval 12, nearest-local/preferred/direct/clamped/avoidance off, slope penalty 0.50, two passes, budget 64, gap 0, strength 0.8, cap 0.3, playback 1x and detailed profiling. Counts are **starting** populations, not sustained populations. These are owner-rendered captures, not matched fixed-tick trials.

**5,000 starting units**, fingerprint `20110D6C4EC974E5`.

| Metric | Original | A.3 / 1 | A.3 / 2 | A.3 / 4 | A.3 / 8 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Ticks | 630 | 620 | 626 | 635 | 629 |
| Final alive | 3,143 | 3,201 | 3,154 | 3,155 | 3,124 |
| FPS average | 370.3 | 353.8 | 467.5 | 534.1 | 588.0 |
| Approx. 1% low FPS | 62.3 | 61.1 | 85.3 | 92.6 | 103.8 |
| Simulation elapsed ms/tick | 9.617 | 9.709 | 7.739 | 7.052 | 6.785 |
| Separation elapsed ms/tick | 6.455 | 6.453 | 4.567 | 3.971 | 3.720 |
| Scan elapsed ms/tick | 4.737 | 4.469 | 2.457 | 1.722 | 1.284 |
| Reduction ms/tick | — | 0.000 | 0.090 | 0.252 | 0.494 |
| Mean observed penetration | 0.190 | 0.190 | 0.189 | 0.190 | 0.190 |
| Achieved Hz | 60.0 | 60.0 | 59.9 | 60.0 | 60.0 |
| Skipped ticks | 0 | 0 | 0 | 0 | 0 |

Eight workers reduced observed separation elapsed by 42.4% and total simulation elapsed by 29.4% relative to the contemporary Original run. Four workers reduced separation by 38.5% and total simulation by 26.7%. All captures reported zero crowd stall and zero candidate budget hits. Eight-worker peak candidate imbalance was 1.13x.

**10,000 starting units**, fingerprint `F97374451D1159C4`.

| Metric | Original | A.3 / 4 | A.3 / 8 |
| --- | ---: | ---: | ---: |
| Ticks | 522 | 628 | 633 |
| Wall seconds | 9.60 | 10.48 | 10.56 |
| Final alive | 8,085 | 7,125 | 7,115 |
| FPS average | 50.4 | 100.2 | 162.4 |
| Approx. 1% low FPS | 5.7 | 28.4 | 54.6 |
| Worst frame ms | 178.76 | 39.79 | 23.09 |
| Simulation elapsed ms/tick | 16.953 | 13.943 | 13.247 |
| Max sim tick ms | 28.040 | 22.371 | 21.734 |
| Separation elapsed ms/tick | 10.604 | 7.489 | 7.077 |
| Scan elapsed ms/tick | 7.562 | 2.977 | 2.108 |
| Grid ms/tick | 1.450 | 1.788 | 1.690 |
| Correction application ms/tick | 1.584 | 1.803 | 1.678 |
| Reduction ms/tick | — | 0.547 | 1.223 |
| Mean observed penetration | 0.191 | 0.194 | 0.194 |
| Achieved Hz | 54.4 | 59.9 | 60.0 |
| Skipped ticks | 3 | 0 | 0 |

Eight workers reported 92,844,350 candidate checks, 24,762,720 observed overlaps, zero budget hits, zero crowd stalls, one stuck unit at capture end and peak candidate imbalance 1.14x. Partition/clear/reduction were 0.342/0.030/1.223 ms/tick; dispatch/join 0.011/0.682 ms/tick are nested in scan elapsed. Original's shorter simulated duration and differing casualties limit strict speedup attribution. Mean penetration is observed contact depth, not an independent final-overlap census.

**Owner decision:** A.3 is best so far; prefer manual 4 or 8 workers for lab testing, with 8 the fastest measured. Automatic still caps at four and Original is still the startup selection; this documentation update does not change either. Do not raise the production target to 10,000 or treat lab FPS as production FPS. No need to chase larger stress counts before integration. A.3.1 may be tried next; if it is not beneficial, retain A.3. Before enabling a production trial, check mixed footprints, stationary blockers, narrow passage/terrain and sustained combat-off behavior at 5,000. Full game profiling and owner acceptance remain separate.

## 6. LAB-SEP-A.3.1 — Correction Reduction Optimization

**Proposed / not implemented.** Derive only from A.3; retain A.3, Original, A.1 and A.2 independently. New selectable ID `sep.optimized-a.3.1`, label SEP-A.3.1 — Optimized Correction Reduction. Reuse A.3 worker settings, effective worker rules, lifecycle and fixed-tick comparison support. Preserve startup defaults.

Review `LabOptimizedSeparation.Parallel.cs` and its owning partial, registry, run settings, controller, capture and comparison infrastructure. Today ScanParallel joins all workers, checks failures, then loops over each additional worker's complete correction array and adds every live slot to the simulation-lane correction array. At 5k this reduction costs 0.252 ms/tick (4 workers) or 0.494 (8); at 10k it costs 0.547 or 1.223 respectively. These are measured elapsed costs, not guaranteed recoverable savings.

Scope:
- Optimize only post-join reduction. Start with a slot-major accumulation or cache-sized slot blocks and local accumulator, preserving each slot's exact worker addition order (lane 0, 1, ... effective count - 1). Compare memory traffic and bounds-check/JIT costs against current worker-major loop; use the simplest measured winner. Consider bounded vectorization over independent slots only if arithmetic/order and compatibility are preserved.
- No second worker dispatch by default: reduction is relatively short at the 5k production target. Only consider bounded disjoint-slot parallel reduction if measured savings exceed extra dispatch/join; do not add a second pool or modify scan scheduling. Prefer a serial reduction optimization first.
- Reuse existing worker arrays; no per-tick allocations or per-pair caches. Only active worker lanes and live slots participate. One-lane reduction is a no-op. Inactive A.3.1 incurs no work. Preserve failure handling, synchronous join, reset and scene exit.
- Preserve original A.3 collision math, candidate coverage, worker partitioning, pass count, per-slot summation order, cap, terrain acceptance, authoritative position writes, stationary blockers and every non-separation system. No terrain calls from workers. Do not combine grid redesign, correction application changes, A.1/A.2 or production transfer into this task.
- Preserve separate reduction/scan/grid/clearance timings and total elapsed including all overhead. If an optimized path adds any extra dispatch or bookkeeping, time it explicitly without double-counting. No less accurate diagnostics in the candidate.
- Compare A.3 vs A.3.1 at identical worker settings, seed, catalogue, fingerprint, profiling, tick duration and final-overlap sampling. Primary 5k at four and eight workers (600 fixed ticks); secondary 10k at eight workers. Check one-lane and low-workload serial fallback, reset with different workers, mixed footprints, terrain clipping and stationary units. Verify identical correction vectors for the same worker inputs including negative, zero, mixed and large values; same lane order should preserve rounding. Use repeated rendered captures if owner wants FPS evidence. No prolonged test suite; source/diff review and one basic build if practical per repository rules.
- Acceptance: lower total separation elapsed, not just reduction timing; unchanged physical quality and SIM60. A useful result could save a fraction of a millisecond at 5k; do not force an optimization if overhead wins. If A.3.1 is inconclusive or slower, keep A.3 as preferred. Record actual design, settings, results and remaining caveats in roadmap/README; append devlog for implementation and commit/push main.

Production integration is a separate future owner authorization. Parallelize production pair work without replacing production-specific collision rules, retain a restart-applied off/legacy toggle with no inactive worker overhead, and measure full-game 5k performance. Other systems may later use bounded snapshot-based parallel work only after profiling their dependencies; avoid independently oversubscribing all CPU lanes.

## 7. Later milestones

| Milestone | Scope | Status |
| --- | --- | --- |
| LAB-SEP-A.4 | Mixed-footprint spatial indexing if profiling justifies it | Deferred / low priority |
| LAB-SEP-A.5 | Experimental GPU compute | Deferred |

**A.4:** Large deployed footprints set the current grid width. Investigate finer or multi-size indexing only if mixed-army profiling proves significant wasted candidates. Owner already reports 60 FPS for mixed 5k, so this is lower priority. Preserve cross-size pair coverage and bounded memory.

**A.5:** Separate research on GPU-resident data and compute collision response, transfers, readback/synchronization, terrain acceptance and determinism. Measure end-to-end simulation and renderer impact, not kernel-only speed. No GPU migration until separately approved.

## 8. Production transfer

The lab is an independent experimental harness. Maintain a clear mapping from each accepted variant's data, grid, pair processing and correction stages into production GAMEPLAY/SIMULATION/SEPARATION/SeparationSystem.cs. Production integration must preserve terrain clearance, slope and tier limits, trample, allied yielding, stationary blockers, existing diagnostics and SIM60. Do not replace production solver or assume lab performance transfers directly. Require a separate owner-approved integration milestone with an independent selectable baseline and matched production benchmarks.
