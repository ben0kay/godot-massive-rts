# Universal battle medals

Campaign, Skirmishes and tactical Test Clash show the same battle-local medal catalog in the results Overview. Test Clash labels the slots as a test attempt. Resources live in each medal’s definition folder. The evaluator reads the enabled catalog once and rules evaluate independently against the same completed snapshot.

| Medal | Victory requirement |
| --- | --- |
| Perfect Strategy | No accepted live player command |
| Flawless Victory | A nonempty committed Blue force and zero casualties |
| Overwhelming Victory | At least 80% of the committed Blue force survives |
| Underdog | Enemy starting unit Battle Rating is at least 1.5× Blue’s |
| Speed Victory | Elapsed simulation time is at most 60 seconds |
| Combined Arms | At least five distinct committed unit types represent 5% or more each |

Starting Battle Rating includes ground troops, aircraft and prepared reserves for both sides. Structures and Citadels are excluded. Survival and composition use troops that actually entered the battle, and count living withdrawals as survivors. Speed uses completed simulation ticks. The arena counts accepted live orders, live targeting changes and combat support calls once per action. The current reserve system releases on an automatic schedule.

Results are scoped to the current attempt and convey no rewards. See the [implementation standard](MEDAL_IMPLEMENTATION_STANDARD.md) for authoring.
