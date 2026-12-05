# UNIT-MONOLITH1 — First-pass unit creation assessment

Reference: Strider for ground mobility, gait, beam and visual conventions; Tank for adaptive LOD; Dreadnaught for heavyweight contrast. New stable ID monolith at appended ground index 25. No existing unit resources changed.

| Standard item | Assessment |
| --- | --- |
| 01 Identity/role | Implemented — tall twin-beam formation breaker; slow, expensive, minimum range; vulnerable to close attackers and concentrated heavy fire. |
| 02 Tags | Implemented — Vehicle, Walker, Ranged, Fighter (610); not Tank or Aircraft. |
| 03 Economy/rating | Provisional 850 Credits / BR 6100. Existing estimator: reference 50 HP × 5/.9 DPS; primary 120 × 3/7 = 51.429 DPS; splash coverage 2/8 × (1+2×.5)/3 = .1667, extra 2.143 DPS; HP 1600, range specialist 1+13/150; estimated 6006.83, rounded up to 6100. No specialist adjustment. Rating/Credit 7.18 vs Strider 7.91, Tank 5.60 and Dreadnaught 29.80. Premium price provisional; not a claim of competitive balance. |
| 04–10 Gameplay/geometry | Implemented via existing Hexagon outline and typed stats: height 6.5 width 5.5, tier 6, HP 1600, speed 2.8, turn 55°/s, slope 50°, uphill penalty 50%, tilt 10%, pass-over cap 3. Existing separation, placement, traversal and damage rules apply; no new hit geometry. No extra armor/shield/charge mechanics. |
| 11–16 Weapon and visual integration | Implemented shared twin sustained ground beams, 60 DPS per ray, 3s active / 4s recovery, 5–38 reach, .15s sampling, .65 aim spread, nonpiercing, stationary tracking, two authored offsets. Tall faceted diamond hull, swept segmented spider-like legs and twin emitters across canonical/reduced/minimal meshes; existing shared gait tags, faction masks, heavy strategic symbol, cached mesh/preview path. Geometry review only; exact triangle counts, clipping, palette and preview alignment unverified. |
| 17 Projectile/VFX | Existing reuse — SustainedLaser style, two pooled rays, no projectile or new shader/renderer. |
| 18 Effect LOD | Existing reuse — generic sustained beam impact flare suppression at Minimal; main beams retained. |
| 19 Death/wrecks | Existing default death feedback; registered mesh LOD reuse when applicable. No new retained navigation wreck opt-in. |
| 20 Abilities | Existing reuse — BEAM-AOE1 radius 2, 25% damage, 50% edge, 6 victims/ray; shared tracking and clearance opt-ins; no extra mechanics. |
| 21 Catalogue | Implemented — appended stable index, default resource and legacy fallback. |
| 22 Editor/deployment | Source registration — Vehicles picker, catalogue-driven editor/preview/placement, existing tag and tier filters. Owner verify runtime. |
| 23 Production | Not authorized — no new recipes, mode unlocks or preset army compositions. |
| 24 Lifecycle/performance | Existing shared arrays, renderer, gait, two-ray state, bounded damage and effect pools. Extra ray and splash queries are real costs. No new combat scheduler, per-leg physics or individual render nodes. |
| 25 Validation | Source review only; no Godot/.NET build or measured FPS. Owner verify placement, filters, preview/three LODs, gait, weapon origins, twin tracking/splash, interruption and reset, slope, bridge clearance, pass-over toggle, performance and night visuals. |
| 26 Documentation | Unit README, this assessment, devlog. |

First pass, not runtime accepted. Reuse existing whole-chassis tilt and gait; feet can float/clip, nominal beam origins may diverge slightly with cosmetic tilt/bob. Both beams share one target and cycle, not independent targeting. Existing 128-ray visual cap is presentation only. No combat framework changes.
