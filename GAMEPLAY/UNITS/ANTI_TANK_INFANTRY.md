# UNIT-ANTI-TANK1 — Anti-Tank Infantry

Source implemented; owner validation pending. Reference: Square Infantry body/mobility, Archer ranged behavior, Tank Destroyer tag bonus, Twin Rocket fixed mounts. Unit Creation Standard assessment:

| # | Decision |
| --- | --- |
| 01 | Stable anti_tank_infantry ID; short-range anti-tank specialist; weak against infantry swarms. |
| 02 | Infantry + Ranged + Fighter (97), ground; no new tag. |
| 03 | T1, Square gameplay outline, width 0.8, height 0.4125, size 1. |
| 04 | 70 HP vs Square 85; default resistances, charge resistance 0.35. |
| 05 | Speed 3.8, turn 270°/s, 50° slope like Square/Archer; default acceleration, terrain tilt/uphill penalty and separation. |
| 06 | Kinetic 10 per 2 s (5 DPS); 20 per hit vs Tank tag before mitigation; range 5.76 (25% of authored Archer 23.04); no minimum range, magazine, splash or spread. |
| 07 | Ground units only, normal target acquisition, existing user tag targeting; no forced tank-only mode, structure or aircraft attacks. |
| 08 | Rating calculator baseline source formula: 100 × ((70/50) × (5/(5/0.9)))^0.70 ≈ 118; suggested 1.1 author adjustment for situational tank bonus gives 130 rounded up. Calculator does not automatically value generic tagged bonus; actual editor calculation pending. 20 Credits, rating/Credit 6.5 vs Square 16 and Archer 6.67. |
| 09 | Cached tapered broad infantry shell with two feet and horizontal upper-left cylindrical tube. |
| 10 | Shared armor masks, faction paint and satin-metal lighting; no material/lighting overrides. |
| 11 | Distinct LOD0/1/2 builders using shared one-surface mesh cache; progressively fewer pieces/facets, same feet and tube pose. Source-derived triangle reduction, runtime check pending. |
| 12 | Custom infantry-size strategic symbol with tapered nose and asymmetric tube mark. |
| 13 | Canonical static mesh shared with live, thumbnails and placement previews; verify in editor. |
| 14 | Square gameplay footprint/height retained; decorative tube is not a separate hitbox. |
| 15 | One fixed RocketMount (not an independent turret); same authored pose used for geometry and muzzle, primary cooldown; no secondary shot. |
| 16 | Shared Square walk toggle/gait with foot tags and small existing ranged recoil; no new animation nodes. |
| 17 | Dedicated InfantryRocket resource reuses Broadside mesh and shared direct projectile/launch/wake/spark paths. 0.12 visual scale, 0.20 launch scale, smoke size 0.20 and lifetime 0.40 relative to existing defaults; no explosive area or fire/crater. |
| 18 | No casings; existing UnitEffectLod only supports casing suppression, flight smoke uses existing shared bounded pool; no separate effect LOD infrastructure. |
| 19 | Shared infantry death feedback; no retained or navigation wreck, fire or tread marks. |
| 20 | Existing Tank tag bonus (2×); no other ability. |
| 21 | Appended dense ground index 24 without renumbering older types, default resource registration and legacy fallback. |
| 22 | Shared catalogue-driven Entity Editor/placement plus explicit Infantry placement category; verify in-game. |
| 23 | No new mode recruitment, production or campaign unlocks authorized. |
| 24 | Shared batched render, fixed primary firing and capped projectile/smoke pools; no per-soldier nodes or new searches. |
| 25 | Source inspection only; owner build, visual LOD, muzzle/terrain LOS, damage vs tagged/non-tagged units, smoke and mass battle checks pending. |
| 26 | This assessment and root devlog entry. |

The exact authored rating, cadence, size and other tuning are provisional, except the requested range and bonus. No existing projectile or unit definitions modified.
