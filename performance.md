# Performance

## PERF1 — Reduce local enemy search frequency

**Status:** Planned — not implemented.

Ground units on Auto Attack should search for nearby enemies less frequently:

| Target state | Current | Planned |
| --- | ---: | ---: |
| No valid target | 0.2 s | 0.3 s |
| Valid living target | 0.2 s | 0.5 s |

- Apply to the shared ground-unit Auto Attack acquisition system; stagger searches across units (9 and 15 acquisition steps at 30 Hz).
- Keep movement, attack execution, target validity checks and long-range pursuit intervals unchanged.
- Preserve separate aircraft, tower, independent weapon and explicit tactical-order targeting behavior.
- Expose both intervals in the Benchmark UI for live comparison.
- At 20,000 eligible units, scheduled local searches fall from 100,000/s to roughly 66,667/s without targets or 40,000/s with valid targets. These are theoretical search counts, not measured FPS gains.

**Implementation:** `BENCHMARK/CONFIG/BenchmarkConfig.cs`, `GAMEPLAY/COMBAT/CombatSystem.cs`, and the existing Benchmark UI.

**Validation:** Compare targeting CPU time, FPS and responsiveness in equivalent large battles before and after the change.
