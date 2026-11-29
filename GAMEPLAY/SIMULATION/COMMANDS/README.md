# Live tactical commands

TACTICAL-COMMANDS1 is source implemented and awaiting owner validation in short Missions and Skirmishes. Start a battle, click or drag to select Blue ground units, and hold Shift to add or toggle selection. Right-click ground to Move. Escape cancels a pending tool, then clears selection. The contextual HUD exposes Move, Attack Move, Halt, Guard, Guard & Return, Counterattack, Flank, Pincer, Focus Target and Auto Attack.

Click a destination once to preview Flank or Pincer and again to confirm. Right-click while previewing Flank to switch sides. Lateral orders use conservative formation envelopes and try four shared corridor candidates per wing. Narrow passages can be rejected for a large selection even when individual soldiers would fit. At the end of the approach the units resume autonomous combat. Move and lateral approaches suspend voluntary attacks while marching. Attack Move engages local targets and keeps its original route. Guard uses a local post, Guard & Return restores that post between engagements, and Counterattack resumes autonomy after contact ends.

Focus accepts visible enemy ground units or structures. Eligibility follows the primary weapon and structure damage rules. Dreadnaughts are excluded from Focus because their legacy multi-weapon targeting runs independently. Aircraft retain their existing flight AI. Focus blocks automatic targeting and independent roof/AA shots, while existing projectiles and incidental damage continue. Orders expire when invalid or after roughly 12 simulation seconds without progress or firing. The simulation appends unit IDs and does not reuse them within a battle.

`LiveTacticalOrders` stores compact membership and shared routes. Replacement commands supersede queued work for the same IDs. Assignment is bounded per simulation tick. Movement reuses the existing obstacle navigation and route budgets. Selection and preview calculations run on input. A shared overlay projects capped badges and formation routes without per-unit nodes. The overlay follows the tactical HUD’s cinematic visibility.

`BenchmarkConfig` exposes separate Missions and Skirmish availability, assignments per fixed tick, lateral offset, badge toggle, size and visible count. Fortress Defense and standalone Benchmark keep their normal controls.

## Contextual controls

Quick right-click on a visible enemy issues Focus Target. Quick right-click on terrain sends units toward a shared area sized by the selection's footprints. Units drop their original formation offsets and use normal separation as they arrive. A single unit receives a precise destination. Group moves can use nearby valid arrival points if the center is blocked. A stalled soldier already inside the arrival area can complete its order without pushing for the exact center.

With a selection, right-drag lays out ranked formation slots and previews footprint clearance. Shift held at press uses the freeform stroke. Holding K while releasing the formation issues Attack Move. K + left-click terrain also issues Attack Move. The Fortress Defense and tactical paths share the straight frontage and freeform slot calculations.

During a right-drag, pause with the button still held to freeze the preview and open formation orders. Select Move, Attack Move, Stand Ground or Guard Area and release to use those exact slots. Releasing in the center cancels. Releasing before the menu opens uses the usual Move or K + Attack Move.

Hold right-click without dragging to open the point radial menu. Release over a sector to order at the original press location, or release in the center to cancel. Stand Ground and Guard Area move units into assigned slots, then switch to Halt and Guard & Return respectively. Flank and Pincer retain their confirmation previews. The defaults are 0.35 seconds and 8 screen pixels, tunable as `LiveRadialHoldSeconds` and `LiveFormationDragPixels` in BenchmarkConfig.

Bombard accepts indirect explosive primary projectiles, including Light Artillery and Twin Rocket Launcher. It uses the existing weapon ranges, cooldown, shot spread, projectile interception and impact damage. It approaches when outside weapon range and continues until replaced. Aircraft, direct-fire guns and beam weapons are ineligible. An ineligible enemy click reports the exclusion instead of moving the army.

The shared overlay draws the one-second ground ping and up to 16 representative lines from selected troops. White lines point to assigned destinations. Pulsing red lines and crosshairs follow each designated target. The destination lines indicate orders, not obstacle routes.
