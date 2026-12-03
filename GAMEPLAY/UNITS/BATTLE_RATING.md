# Battle Rating audit

The saved unit definition is authoritative. The editor calculator uses compiled HP and weapons with the current draft, then normalizes to the live Circle Infantry reference at 100. The baseline is `100 × ((HP / reference HP) × (effective DPS / reference DPS))^0.70`. Apply the specialist factor and the editor's optional adjustment, then round upward in increments of 10 below 500, 50 below 1,000 and 100 thereafter.

## Estimation assumptions

- Effective DPS includes the main weapon, expected contribution from secondary weapons, and estimated extra damage. Alternating mounts share the first mount's cadence. Replacement mounts supply the primary weapon once.
- Prism includes both charge and recovery. Piercing accounts for up to 0.30 expected additional hits. Cleave assumes up to one additional target scaled by the attack arc and damage fraction. Shockwave attacks replace ordinary attacks at the authored cadence. Splash and shockwave estimate up to 0.75 additional targets based on blast radius, with radial falloff. Trample, first-hit and anti-cavalry bonuses use conservative opportunity weights.
- Tank roof gun uses 60% firing uptime. Its specialist factor includes a 0.82 adjustment for heavy handling and alignment, offset in part by range. Dreadnaught estimates 35% prow contact and 65% mounted-weapon uptime.
- Range above 25 adds up to 20%. Cavalry receives 8% for mobility. H Breacher gets 15% for structure access. Siege Ram uses its structure DPS with a 0.45 restriction multiplier. Worker uses a 30-point economic floor. A Commander and Mobile Generator use 1.50 and 1.60 factors for allied support.
- V-wing uses a four-shot burst plus the authored turn-away and a 0.70 air-only factor. Heavy Bomber uses three drops with a turn-away and an estimated two-second return leg. Its 1.30 factor reflects the benefit of flight. Interceptor adds 35% of its anti-air missile DPS. These, along with the support units and Dreadnaught, are especially matchup-dependent.
- In the Entity Editor, calculate against the current draft, optionally adjust the multiplier, then apply the recommendation or type a manual value. Save the unit through the existing workflow. The Godot editor add-on lists aircraft as well as ground units. The in-game Game Editor's unit-test workflow remains ground-only.

## Registered roster

| Unit (stable ID) | Old | HP | Primary DPS | Secondary DPS | Extra DPS | Baseline | Specialist | New |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Basic Infantry (`circle_infantry`) | 100 | 50 | 5.56 | 0.00 | 0.00 | 100 | 1.00× | **100** |
| Strong Infantry (`square_infantry`) | 160 | 85 | 10.91 | 0.00 | 0.00 | 233 | 1.00× | **240** |
| Archer (`triangle_archer`) | 120 | 25 | 7.20 | 0.00 | 0.00 | 74 | 1.00× | **80** |
| Cavalry (`diamond_cavalry`) | 220 | 105 | 17.50 | 0.00 | 1.57 | 399 | 1.08× | **440** |
| Elite Infantry (`pentagon_elite`) | 270 | 285 | 13.33 | 0.00 | 4.09 | 753 | 1.00× | **800** |
| Siege Infantry (`hexagon_siege`) | 500 | 600 | 21.82 | 0.00 | 14.30 | 2,111 | 1.00× | **2,200** |
| Light Artillery (`chevron_artillery`) | 450 | 500 | 17.78 | 0.00 | 4.21 | 1,313 | 1.20× | **1,600** |
| H Breacher (`h_breacher`) | 200 | 110 | 6.67 | 0.00 | 0.00 | 197 | 1.15× | **230** |
| Marksman (`long_triangle_marksman`) | 180 | 65 | 7.65 | 0.00 | 0.00 | 150 | 1.15× | **180** |
| Worker (`worker`) | 0 | 40 | 0.00 | 0.00 | 0.00 | 30 | 1.00× | **30** |
| Pikeman (`pikeman`) | 180 | 85 | 10.91 | 0.00 | 0.55 | 241 | 1.00× | **250** |
| Dreadnaught (`dreadnaught`) | 3,500 | 3,000 | 42.00 | 75.27 | 0.00 | 14,853 | 1.00× | **14,900** |
| Twin Rocket Launcher (`twin_rocket_launcher`) | 240 | 90 | 8.00 | 0.00 | 1.42 | 218 | 1.07× | **240** |
| Prism Lance (`prism_lance`) | 290 | 90 | 10.83 | 0.00 | 3.25 | 289 | 1.20× | **350** |
| Mobile Generator (`mobile_generator`) | 165 | 110 | 5.71 | 0.00 | 0.00 | 177 | 1.60× | **290** |
| Obliterator (`obliterator`) | 270 | 285 | 13.33 | 0.00 | 1.33 | 667 | 1.00× | **700** |
| Siege Ram (`siege_ram`) | 550 | 900 | 40.00 | 0.00 | 0.00 | 3,012 | 0.45× | **1,400** |
| V-wing (`v_wing`) | 100 | 75 | 28.57 | 0.00 | 0.00 | 418 | 0.70× | **300** |
| Heavy Bomber (`heavy_bomber`) | 100 | 135 | 14.40 | 0.00 | 3.88 | 461 | 1.30× | **600** |
| Interceptor (`interceptor_infantry`) | 240 | 85 | 10.91 | 2.60 | 0.00 | 270 | 1.00× | **280** |
| Rally Commander (`rally_commander`) | 320 | 260 | 10.91 | 0.00 | 0.00 | 509 | 1.50× | **800** |
| Tank (`tank`) | 800 | 1,050 | 66.67 | 10.00 | 16.29 | 6,054 | 0.91× | **5,600** |

Light Tank (`light_tank`): 800 HP, primary 50 DPS, expected splash 9.92 DPS, no secondary weapon, range factor 1.0867 and handling factor 0.90 (faster than Tank but cannon alignment remains). Existing formula recommends 3,600 after upward rounding. Provisional 650 Credits; no existing ratings changed.

LIGHT-TANK2: Primary DPS remains 50 (50 damage per second), but the smaller 1.6 splash radius reduces estimated extra DPS to 5.67 and the formula's recommendation to 3,500. Existing authored 3,600 BattleRating and 650 Credits retained pending owner balance review.

Light Tank cadence tuning (2026-11-30): 1.15 shots/s at 50 damage gives 57.5 primary DPS and approximately 6.52 expected splash DPS. Saved BattleRating 3,600 and 650 Credits deliberately retained for this narrow tuning pass; no roster-wide rebalance.

Tank Destroyer (`tank_destroyer`): 1,450 HP, 83.33 primary DPS, 12.99 estimated splash DPS, no secondary weapon; range factor 1.18 and provisional 0.80 alignment/stop factor yield 7,400 rounded BattleRating. Price 1,400 Credits. No future anti-tank tag bonus included.

Jackal (`jackal`): 180 HP, primary 24 DPS, no secondary/splash, range factor 1.00. Existing calculator baseline 682.73 (rounded 700). Authoring assumption: 20% of opportunities against melee infantry, adding 3.6 expected DPS for the 75% conditional bonus. Equivalent unrounded adjustment 1.103 (1.15^0.70), estimate 752.90, rounded up to 800. This is a manual specialist adjustment, not a change to the shared calculator. 140 Credits (5.71 rating/Credit), near Light Tank 5.54 and Tank Destroyer 5.29; provisional pending gameplay testing. No other ratings or prices changed.
