# Fabricator production

Edit `FabricatorRecipes.tres` to tune each registered unit's batch. Keys use stable unit IDs and each vector stores batch size (X), Carbon cost (Y), and seconds (Z). Combat stats still come from the unit catalog.

Each Fabricator uses the player's shared Carbon balance and snapshots one paid recipe at a time. Changing the dropdown or turning off automatic production takes effect for the next batch. Finished units release individually, with a minimum 0.075-second interval (2× the previous dispensing rate). Units move 1.5× their authored speed only while clearing the Fabricator exit, then return to their normal speed. Units may overlap on release and separate during movement. A physically blocked exit retains the remaining batch for retry.

The H Breacher recipe produces six units for 165 Carbon in 12 seconds, followed by the normal release sequence.

The Long Triangle Marksman (`long_triangle_marksman`) can also be produced from the same catalogue-fed unit picker: 8 units for 210 Carbon in 14 seconds. Its stats are controlled by `GAMEPLAY/UNITS/DEFINITIONS/LongTriangleMarksman.tres`.

The Citadel queues one Worker per paid order using the shared Carbon balance. Tune cost, time and queue length in `DefaultCitadelWorkerSettings.tres`, or assign a level override via **Worker Production Settings**. A finished Worker waits for an open exit and available troop slot. Worker orders are manual.

Current shared prices for the recently tuned units:

| Unit | Batch size | Batch Carbon cost | Seconds | Credits per unit in Skirmishes |
| --- | ---: | ---: | ---: | ---: |
| Tank | 1 | 1,000 | 22 | 1,000 |
| Twin Rocket Launcher | 4 | 400 | 15 | 100 |
| Light Artillery | 3 | 600 | 18 | 200 |
| Rally Commander | 1 | 500 | 25 | 500 |
| Siege Ram | 1 | 250 | 20 | 250 |

Siege Ram pricing and the two newly added production times are provisional pending owner testing. Missing recipes leave a zero-sized unavailable slot (excluded from the picker); explicitly malformed recipes still fail validation. This allows registered combat units to remain unavailable for production until a recipe is authored.

Budget Skirmishes use the same validated batch size and price as the Fabricator, in Credits. Buying individual units costs `ceil(quantity × batch cost ÷ batch size)` per type. Removing units refunds the difference between subtotals. Units without a positive Fabricator price stay unavailable in the builder. Aircraft also require a supported purchase and placement path.
