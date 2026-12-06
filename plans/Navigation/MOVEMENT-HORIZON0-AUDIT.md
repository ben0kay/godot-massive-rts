# MOVE-HORIZON0 — Safe-window readiness

## Source findings

The paired owner capture reduced movement from 9.399 to 8.056 ms/tick and
full Steer calls from 1,802,703 to 500,335. Direct corridor queries moved from
433,863 to 428,371. Steer calls, memo checks, geometry queries and scheduled
issues have different denominators. A full Steer can reuse a memo with zero
geometry. A fresh clear direct check usually performs a footprint-radius
probe and then an expanded probe. A shortened approach can require a failed
direct check, a shortened movement corridor and a sight segment before the
expanded probe. A blocked result can add a negative inset probe. Waypoint
attachment can test several segments before storing an expanded proof.
Scheduling itself consumes prior evidence and can issue with zero new queries.
The extra margin work also supports ordinary memo reuse, so it cannot be
assigned to CRUISE2 by comparing proof counts alone.

The legacy direct allowance is 0.5 units from each original anchor. At 5
units/sec, unimpeded marching at SIM60 spends it in about six ticks. Target
motion, separation or shoves can consume it sooner. Waypoint proofs instead
check soldier distance from the original segment, allowing longer reuse along
the segment. The target anchor, route sector, waypoint arrival and progress
can still terminate a window. The live target ID is checked independently.
Source supports these failure mechanisms. Their relative frequency, renewal
geometry cost, and correlation with slow ticks require the owner captures.

F6 and F7 record first failed guards, allowed and completed lifetime buckets,
retained guidance and peak issues. First/subsequent issue is capture-local.
Missed visits, death outside the movement loop and router replacement can be
observed at a boundary. Such lifetimes end at observation. F7 additionally
counts actual nonempty-field corridor queries, split by direct, following,
refinement and other callers. Issuing-Steer counts include failed subqueries.
Margin-probe counts distinguish expanded direct, inset direct and expanded
waypoint work. Endpoint and progress failures locate the guard, not the writer.

## Authorities and ordering

- The arena advances live and opening orders, disruptors and acquisition
  before ordinary movement. Serial movement changes positions that subsequent
  pursuers read. Guards, morale/retreat and trample run separately. Normal
  separation including SEP-A.3 and HardSeparation write accepted corrections
  after movement. Dreadnaught hull contacts and geothermal hazards can move
  units independently. Grounding updates Y after accepted XZ motion.
  CommandMovement owns a separate command-sandbox path. Deployment,
  reinforcements, waves, fabrication and reset initialize or replace unit
  state.
- Combat acquisition, live/opening orders, guards, morale, death and spawn
  can change target identity, eligibility or intent. Health, retreat, airborne
  state, holds and live weapon/contact state matter even with unchanged target
  ID. Forest and trench detection depend on both observed positions and
  concealment, including timed trench reveal. Detection is observer-specific.
- Movement permissions depend on the unit footprint, tier, slope limits and
  effective obstacle field. The arena replaces navigation on relevant wreck,
  defense and dense-forest changes. Bridge, map-boundary and clearance escape
  rules apply. Barricades and crushable nonblocking wrecks retain independent
  gameplay effects even when navigation does not rebuild.
- MoveSpeed and facing are authoritative outputs. Orders, holds, morale,
  trample and clipping can interrupt motion. UnitState resolves roads,
  marsh, heavy rubble, forest and live faction disruption. Directional slope
  depends on the exact heightfield triangle, plateau, direction and tier
  multiplier. MeleeSteering owns contact hold, stall, wait and sidestep state.

## HORIZON1 dependency audit

| Candidate | Existing authority and work | Safe reuse, wakeup and exact fallback |
| --- | --- | --- |
| Navigation guidance | Router, ApproachMemo, Follower, effective field and route index | Reuse original positive anchors with a conservative residual. Observe target identity, route or waypoint changes, field/radius, contact, order and progress. Re-evaluate on invalidation. Delayed direct reattachment can change the march. |
| Cruise guards | Live actor/target, intent, detection, progress and geometry | Hoist immutable or versioned facts. Timer-only expiry requires a proven bound covering all intervening writers. Keep anchored checks if there is no bound, and keep immediate semantic wakeups. |
| Collision clipping | ClipMove checks swept radius, boundary and escape; PROD1/4 can certify individual steps | The whole actual sweep must fit a positive proof for the same field/radius and remain within the boundary. Sidesteps and external displacement can change the sweep. Use ClipMove when uncertain. Separation must prove its own corrections. |
| Direction and normalization | Current soldier position and target or waypoint determine direction | Reuse only with equivalent geometry. Holding direction across a moving target changes the trajectory, signed slope, facing and subsequent contact. |
| Arrival and braking | Distance, stop, acceleration, speed and waypoint arrival | Skip braking calculation only if bounded relative approach cannot reach braking distance. Speed, target and waypoint changes require refresh. Keep exact arrival. |
| Terrain speed | Current cell flags, forest, disruptors and unit movement stats | Reuse prepared flags with exact cell and snapshot identity. A time window needs a bound to the nearest relevant cell or effect transition. Preserve live forest/disruption and exact overlap order. |
| Directional slope | Exact triangle gradient, plateau, heading and unit grade response | Cache the gradient only while triangle and plateau membership are proven. A changed heading still needs the dot and speed curve. Fall back to exact sampling at edges. |
| Grounding | Height at final accepted XZ position | Skip only when height stays exactly constant with proven accepted position. Stale Y can change range and presentation. |
| Sidestep | Local crowd, progress, wait and hold state | Keep live processing until lack of relevant crowd or a stall is cheaply proven. Static clearance cannot prove crowd clearance. |
| Facing | Accepted direction, turn limits and combat ownership | Skip only when heading is already equivalent and combat ownership is stable. Changes can alter weapon eligibility and visuals. |
| Forest, wreck and barricade | Actual sweep plus independent crush/traversal rules | Hoist absent features and immutable ineligibility. Spatial skips need a conservative sweep and a valid effect revision. Preserve exact effects where blockers or side effects can appear. |

PROD1/4 share a coarse occupancy prefix for a bounded step envelope. It
does not itself supply a continuous residual or expiry. PROD2 traces a
conservative distance-field lower bound with residual clearance over the
whole checked segment. Its size, step, length, radius, quantization, boundary
and effective-field restrictions still apply. Evaluate reusing that owner
for wider residuals or using a bounded exact padded sweep. Unavailable,
unsupported and near-geometry cases must fall back. No all-writer
displacement bound has been established for 30 ticks.

Use the saved 3,175-unit CRUISE2 deployment with PROD1/4 on, PROD2 off,
SEP-A.3 four workers and SIM60. Compare separate Shift+F6 and Shift+F7
runs with the same camera, map, seed and deployment. Peak renewal and
slow-tick overlap is a lead for measurement. HORIZON1 awaits captures and
separate owner approval.
