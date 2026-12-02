# NAVIGATION — Static Obstacle Routes

ObstacleNavigation prepares a corner visibility graph per compiled unit footprint when a battle with walls starts. Clear corridors use ordinary steering. Blocked corridors use shared routes keyed by source and destination sectors and unit type. A cached route must pass the exact start-to-entry and exit-to-goal checks before use. Incompatible coarse entries fall back to smaller sectors. While a route request is pending, a soldier can approach the wall and wait just outside its footprint clearance. An unreachable goal can still leave a unit holding. Soldiers carry speed through route waypoints and brake at their actual stopping position. Route exits can lead to a clear position within attack range of a target whose centre is too close to a wall for the attacker’s footprint.

Route builds are limited per rendered frame. The Inspector exposes sector size, cache capacity, and builds per frame under **Obstacles** in BenchmarkConfig. The overlay reports queue depth and latency. The rectangle cap bounds graph preparation and storage. Dense congestion at a corner and very tight or complex openings still need owner testing. Pending-route timing can vary with rendering frame rate.

The wall field independently clips each ground displacement, including cavalry and crowd separation. Maps without walls allocate no navigation graph or route state.

Route followers check up to three waypoints ahead and take the furthest visible one in that window. If the next leg becomes blocked, a follower can return to the previous corner. Waypoints are placed 0.35 units beyond the footprint clearance. Tight gaps can lose a waypoint that fit with the previous smaller margin.

### Unit wrecks

[WreckConfig.tres](WreckConfig.tres) controls heavy unit wrecks globally, sampled at battle creation. **Unit Wreck Collision** defaults off: the existing wreck meshes, fires and crush footprints remain, but unit wrecks are omitted from movement navigation and do not trigger route refresh on creation or removal. **Unit Wreck Crushing** defaults on: a strictly higher-tier moving unit can remove a wreck and extinguish its fire by sweeping across the existing reduced footprint. These settings are independent; per-unit `LeavesNavigationWreck` still opts into the retained heavy wreck system. Restart the battle after tuning. The existing 32-entry shared unit wreck and generic husk capacity remains unchanged.

### Building husks

WreckField also owns temporary burnt building footprints. Neither global unit toggle affects building husks, authored ruins or permanent destroyed tower footprints. A generic building husk keeps its original XZ rectangle as movement-only rubble for 30 unpaused battle-frame seconds, with interior escape and wreck tier 4 (larger tiers can crush it using the existing swept path). Expiry or crush removes both visual and footprint and requests normal navigation refresh. Placement over a building husk is blocked in Fortress Defense, including extractors. Existing deposits remain obstacles independently. No new projectile cover or targetable rubble. Overflow falls back to the normal destruction effect without a retained obstacle.

## NAV-TERRAIN1A

**Source implemented. Awaiting owner validation.**

In Test Clash, tactical level play or Fortress Defense, start the battle and press **Shift+F4**, then paste into a text editor. The shortcut copies a snapshot. In Benchmark, **F4** still toggles the performance details and **Shift+F4** also copies the existing performance text. The generator preview labels its generated cell counts separately. The battle report gives authored entry counts, compiled rock and water cell counts after bounds and rock precedence, and exact rock/water rectangle counts before and after opening bridge cells. The live movement field reports rectangle sources, including dense forest after any crushing, and bridge count. The shortcut reads existing state and does not force deferred graphs to build.

Each built unit type reports the active graph's clearance-checked point count, unique positions, all-pairs corridor checks, dense matrix payload bytes and constructor time. The unique count is for comparison and leaves the legacy graph intact. Timing excludes tier-field construction and route solving. Bridge approach checks, start/goal links and route searches are outside the reported pair count. Queue depth, failures and cache counters describe the current router and reset with its existing diagnostics or field refresh. An empty or deferred graph is reported as such. No owner map or FPS timings were measured for this milestone.

**Audit.** Procedural river/lake/rock generation, editor strokes and save validation converge on WorldPaint's exact compilation. The existing paint safety cap is 16,384 cells. The legacy combined exact rock/water cap was 128 both before and after opening bridges. Painted wall layers retain 128 each, static dense forest 512, and cliff rims 512 per cliff. Benchmark deployment walls have their own 64 rectangle limit. Dynamic forest keeps exact contact and retains the legacy 128 rectangle sampling rule in the corner graph. Rock, water, dense forest and other known blocker sources are now identified by runtime-only metadata, separate from cover and tier reachability rules.

Tactical and Fortress Defense field assembly layer terrain, structures and wrecks into the exact movement field. Clear corridors bypass routing. Blocked corridors use the existing sector/type cache, smaller-sector retry and budgeted queue. Graph refreshes continue to defer construction where the current wreck and forest lifecycle already does so. The principal setup cost is the per-type graph's N(N−1)/2 exact corridor checks and N² floats, where N includes all accepted corners and bridge approaches. The paint cap limits one contributor to N and the dense forest sampling limit addresses another.

**Next-phase sizing proposal.** Evaluate a starting ceiling of 256 total candidates per type, including reserved fitting bridge approaches. That implies at most 32,640 graph edge checks and 256 KiB of matrix payload per type. Start refinement trials with up to 512 expansions per shared queued slice and 4,096 per request over multiple slices, using the existing route request budget. A slice or request limit should return a retryable result, with safe exact movement and backoff. Tune these proposed numbers against river, bridge and forest snapshots before adopting them.

## NAV-TERRAIN1B

**Source implemented. Awaiting owner validation.**

In `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`, open **Terrain Navigation → Enable Bounded Terrain Navigation**. The shared default resource now enables this setting (SLOPE1A.1 owner request). Restart the battle or level session after changing it. Off uses legacy routing for legacy-sized fields; NAV-TERRAIN1C still forces bounded routing for expanded terrain. Both settings retain the same exact obstacle fields and editor, generator and save limits. If the resource cannot load, the existing constructor fallback remains off.

With the switch on, graphs build as unit types request detours. Simple fields (up to 32 rectangles per tier) retain legacy corner candidates. On larger fields, local occupancy samples remove straight or buried rock/water vertices, and surviving clearance points are deduplicated in deterministic order. Fitting bridge approaches get first allocation. The graph accepts at most 256 total points and inspects at most 2,048 blocker rectangles per type. Overflow falls back to the fitting bridge approaches plus refinement. Every graph link uses the tier-specific exact corridor check.

A missed graph route starts a shared, resumable grid search in the existing request queue. One active search takes up to 512 frontier pops per update and 4,096 total. It begins on a one-unit lattice anchored at the representative start. Backed-off retries use half-unit spacing. Legal bridge endpoints act as exact links even when they fall between samples. The search validates footprint bounds, diagonal sweeps, smoothing skips and the final approach. Field refresh replaces the router and its pending searches along with the existing route caches.

The exact field can conclusively reject a point goal that cannot fit. A grid miss or budget limit remains inconclusive. The cache backs off retries for 120 router updates, and structure probes can try other attack positions. The bounded grid can still miss a very narrow or long detour. **Shift+F4** reports refinement attempts, solves and inconclusive results alongside graph sizes and queue depth. For owner validation, compare the same river/forest map with the switch off and on, including a narrow bridge for infantry and tanks and an impossible crossing.

## NAV-TERRAIN1C

**Source implemented. Awaiting owner validation.**

The shared exact rock/water authoring limit is 192 by default. Set **Terrain Navigation → Exact Terrain Rectangle Limit** (128–256) in `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`. Generator, stroke, bridge and save checks use the same setting. The cell budget stays at 16,384, with separate unchanged budgets for painted walls and dense forest. Both the original and bridge-opened maps must fit the exact rectangle limit.

Previously saved maps can still compile up to the 256 hard ceiling after the authoring limit is lowered. Fields that exceed the legacy 128 rectangles before or after bridge openings automatically select bounded routing in tactical battles, Test Clash and Fortress Defense. Legacy-sized maps follow the existing master switch, now on in the shared default resource. Neither route choice changes the compiled cells or saved format. The procedural preview shows exact rectangles before bridges and indicates which budget constrained generation. Shift+F4 shows compiled counts on both sides of bridge processing and flags when terrain requires bounded routing.

Owner validation: compare a high-detail river and irregular lakes on the same seed at authoring limits 128 and 192, then finalize, draw a bridge, save, reopen and run Test Clash with the global switch off. Confirm the bridge remains passable for eligible footprints, rocks and water still block ground movement, and the report shows bounded routing if the legacy limit is exceeded.

### Selected unit diagnostics

In **Test Clash**, select one friendly ground unit in the live battle to see its debug readout. **Shift+F5** toggles the box in battles with live selection. The box samples the unit's target, order, latest navigation decision, queue depth/capacity and actual horizontal distance moved about four times a second. It traces one selected unit and does not request routes or run additional pathfinding.

**Route queue full** means the scheduler could not accept that unit's request on the last attempt. **Waiting for route** or **Refining route** indicates pending work. **Refinement inconclusive** means no validated route was found within the search's limits. A clear route or active detour with little movement points to a later stage, such as contact, crowd steering, or combat stopping. **Shift+F4** still captures the battle-wide counters for comparison.

## NAV-RESPONSIVENESS1A — Route diagnostics

In Test Clash, **Shift+F5** shows the selected unit’s latest steering decision,
request age, route endpoints, footprint, authored slope limit and sampled
movement. **Shift+F4** copies queue depth, oldest and completed waits,
admissions, duplicate and overflow counts, graph and refinement work,
recent route timing, router refreshes and the visible selected-unit details.
Queue ages are router updates. The rolling counters cover the current HUD
interval. A bounded search that finds no route is inconclusive. An exact
point goal that fails footprint clearance is blocked for that request.

## NAV-RESPONSIVENESS1B — Independent route scheduling

Bounded terrain routing admits requests against one shared cap. Ordinary
graph searches and deferred refinement each keep FIFO order. One active
refinement retains its workspace and the original request age. When both
queues have work, a default tactical update allows up to four ordinary
searches and 256 refinement pops. Single-lane limits are eight searches or
512 pops. Cold graph construction takes a dedicated update, with at most
one graph built. The 4,096-pop limit per request and 120-update retry
backoff still apply. The existing update cadence and exact clearance rules
still apply in tactical and Fortress battles.

Independent scheduling defaults off after the owner observed fewer units moving in a river battle. Mixed updates can extend a full refinement from eight to sixteen router updates. For an A/B capture, enable **Enable Independent Route Scheduling** in `res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` and restart the battle.

## NAV-RESPONSIVENESS1D — Shared route reuse

A blocked unit with a movement goal can join an existing same-type detour
from its source sector or the nearest adjacent source sector. It checks
the exact entry and its own final approach. The index holds one key per
source sector and type and follows existing cache eviction and router
refresh. Probes are staggered and check up to six waypoint entries per
candidate route. Requests with no steering demand for more than 120
router updates expire when selected for service. Structure probes keep
their existing lifetime.

**Enable Shared Route Reuse** in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres` defaults
on and is read at battle setup. Toggle it and restart to compare shared
hits, expired requests, queue age and route CPU using Shift+F4. Route-end
checks reuse their last result only for the same field, goal, footprint
and stopping range. The capture counts these reused checks separately.

### Selected unit debug visuals

In Test Clash, **DEBUG → Simulation & Combat → Selected Unit Debug Visuals**
and **Shift+F5** control both the route box and the red clearance overlay.
A single selected ground unit shades cells whose centres fail the unit’s
footprint check against the current movement profile or map edge. This
shows local clearance rather than connectivity from the unit’s position.
The overlay samples incrementally and refreshes on movement-field changes.
Large maps use larger display cells. Display sampling leaves simulation
collision and route budgets untouched.


## NAV-ENGAGEMENT1A and 1B

**Source implemented. Awaiting owner validation.**

Open **Autonomous Engagement** in
`res://GAMEPLAY/SIMULATION/CONFIG/DefaultSimulationSettings.tres`.
All three switches default off. Reload the battle scene after changing them.

- **Enable Engagement Diagnostics** works independently. Shift+F4 includes one
  count per steering call, grouped by outcome, on the router's existing counter
  interval. Shift+F5 adds range, cover, terrain and stopping information for
  the selected autonomous combatant in Test Clash. The existing route details
  show the current request age, source, goal and sampled movement. A bounded
  search miss reports inconclusive. Exact point blockage describes footprint
  clearance at that point.
- **Enable Autonomous Engagement** and **Enable Weapon Aware Approaches** must
  both be on to change ranged approaches. Tactical units and guards try the
  straight-in firing point using the unit footprint and terrain-grounded weapon
  geometry. Navigation routes to that point with zero stopping radius. The
  existing Fortress wave approach samples use the same weapon validity check.
  Shot geometry is evaluated with the aimed mount and the nominal projectile
  arc where applicable. Actual combat still resolves the live muzzle, cover,
  blockers, trajectory and impact. Exact pursuit remains the fallback in the
  absence of a valid firing point.

For the owner check, replay the same mountain seed with tanks and infantry on
both sides and capture a selected tank with Shift+F4. Compare a visible
summit-edge target with one behind the crest. Also compare a valid shot across
water with a melee unit attempting the same crossing.


## NAV-ENGAGEMENT1B.1

The Autonomous Engagement group in `DefaultSimulationSettings.tres` exposes
decision scheduling, frequency (1, 2, 4, 10 or 60 Hz), firing-position caching,
and scheduled decision staggering. The switches default off. The recommended
trial enables all three switches at 2 Hz with Autonomous Engagement and
Weapon Aware Approaches enabled. Tactical debug controls stage the same
settings for the next battle scene reload.

The planner admits up to 128 decisions per simulation tick. The configured
period is independent of allocated capacity. Only eligible requests enter
planning. With staggering off, requests become due together and overflow
spills across ticks. Scheduling always retains intentions, even if the
standalone cache switch is off.
Cached decisions keep
their point or exact pursuit between updates. Affected entries are discarded
on target, weapon, order, material position or geometry changes. An
uncached deferred tactical decision uses ordinary approach behavior,
and deferred cached decisions without valid goals also use ordinary approach behavior.
Immediate collision, attack and projectile simulation still run normally.

Shift+F4 reports decisions per simulation second, deferred calls, firing-point
attempts, visibility checks, reuse, invalidations and planning CPU for the
battle. The configured frequency is a planning cadence for eligible units.


## NAV-ENGAGEMENT1B.2

**Enable Engagement Fast Paths** defaults off. It can be compared independently
of scheduling and firing-position caching with the engagement master and
weapon-aware approaches enabled. Reload the battle to apply the resource or
tactical debug option. On clear, flat geometry, an already usable direct
shot can hold without predicting a muzzle or searching for a firing point.
Speculative visibility work in tactical and guard steering runs under planning admissions. Existing same-endpoint sight results are reused
when available. Indirect planning skips the terrain sweep only where a
nonnegative arc stays over flat ground, and still checks applicable cover.
Fortress waves keep their existing bearings and use the same weapon predicates.
The firing and projectile simulation still use their live collision rules.

Shift+F4 also distinguishes terrain queries and fast-path hits. Compare the
same open-plains and mountain seed at 2 Hz with fast paths off and on. Include
direct, prism and indirect weapons, cover and trenches, and a moving target.


## NAV-ENGAGEMENT1B.3 and 1B.4

The master and **Weapon Aware Approaches** jointly gate hypothetical
engagement work. The existing router, movement and weapons still run with
the master off. Enable **Engagement Diagnostics** independently. Shift+F4
shows per-outcome steering calls and distinct units for the counter interval.
Transient routing outcomes never reject a target. A cached unsuccessful
search can suppress the same request even after its timed cooldown expires.

Regular pursuit retains its standoff when a proposed goal is unavailable.
The shared validator reports accepted, within standoff, outside bounds,
clearance blocked, or weapon invalid. It checks the same playable footprint
bounds used by the router. Swept travel and real firing retain their usual
checks. With caching enabled, positive points are reused until invalidated
or refreshed after four planning periods. Negative outcomes have a
quarter-second minimum retry interval for equivalent inputs. Blocked
corridors, shot obstruction and invalidated intentions drive new planning.
Existing Fortress bearings are capped under the same admission policy.

Two independent switches default off in **Autonomous Engagement** in
`DefaultSimulationSettings.tres` and in tactical **Debug → Simulation & Combat**.
They require the master and weapon-aware approaches. Reload the battle scene
after changing any of these settings.

- **Enable Engagement Current Shot Prediction** adds a predictive check for
  the current position when legacy movement considers a shot clear.
- **Enable Engagement Indirect Arc Prediction** runs the sampled nominal arc
  for a hypothetical position. With it off, the planner uses the conservative
  chord from muzzle to aim against relevant terrain and cover. Some positions
  that can fire over relief may be rejected by this approximation. Actual
  artillery always uses its existing trajectory and collision.

Owner check: compare identical open-field and mountain seeds at 2 Hz with
the master off, then on. Check normal ranged standoff, visible plateau edges,
hidden crest targets, artillery over terrain, river shots and crossings,
dense forest, guard limits, and Fortress reinforcements. Repeat with the
prediction switches separately and capture Shift+F4 plus FPS on identical
large battles.


## NAV-ENGAGEMENT1B.5 and PERF-CAPTURE1

Open **Debug → Simulation & Combat → Autonomous Engagement** in a tactical
battle. **Legacy** turns the master off. **Optimized 2 Hz** stages the master,
weapon-aware approaches, scheduling, retained firing points, staggering and
ordinary-combat fast paths. Diagnostics are independent. The Advanced section
contains the frequency and individual switches, including both experimental
predictions. The menu shows active and staged values. Restart the battle
to apply staged settings.

The planner keeps per-tick limits of 128 admissions, 128 candidate validations
and 128 reserved predictive terrain queries. A sampled indirect arc reserves
up to eight terrain queries. Blocked pursuit outcomes prompt tactical and
guard planning without a duplicate corridor probe. Fortress corridor checks
run only when a decision is due. A budget-deferred refresh leaves its previous
valid firing point available. The master off creates no planner or firing-point
cache. Movement and real weapons retain their existing cadence and collision.

In tactical battles or the benchmark arena, press **Shift+F6** to start.
Press it again to stop and copy the report. Shift+F4 remains the instant
diagnostic snapshot. The recorder samples elapsed frame times with a fixed
histogram. The 1% low is the inverse mean of the slowest 1% of frame times,
estimated with quarter-millisecond buckets. Ground and aircraft composition
is read at the start and end. Navigation time tracks route construction.
Steering and engagement planning are included in movement CPU time. Route
queue peaks are sampled at rendered-frame boundaries. Keep camera, speed
and seed fixed for the comparison.

Compare a melee-heavy open field, a mixed ranged-infantry battle and a
dedicated armored battle on the same seeds in both presets. Use the mountain
and river maps to verify standoff, firing-point retention and collision.


## NAV-ENGAGEMENT1C

Select **Optimized 2 Hz**, then enable **Alternative firing positions (1C)**
under **Debug → Simulation & Combat → Autonomous Engagement → Advanced**.
Restart the battle. Both existing presets leave 1C off. The master and
weapon-aware approaches are prerequisites. When 1C is effective, decisions
are scheduled and staggered and movement intentions are retained.

A blocked ranged approach tries the straight-in point first, then up to
eight bearings at three standoff distances. An admission considers up to
three alternative slots and stops at the first valid point. Validation
checks bounds, footprint, guard limits and weapon eligibility. The existing
router checks reachability separately. A failed point route resumes the
sequence, skips up to two recently rejected endpoints, and keeps the same
enemy. Queue waits and budget deferral preserve eligible intentions.
Target changes, material motion, relevant field replacement and explicit
orders invalidate affected state. The existing 128 admission, candidate
and reserved terrain-query budgets remain. For enabled indirect-arc
prediction, the planner reserves up to nine queries for a chord and the
eight arc segments. A clear chord accepts the nonnegative nominal arc
early. With arc prediction off, the conservative chord may reject a usable
indirect shot. Real artillery keeps its own trajectory and collision.

Shift+F4 with engagement diagnostics and Shift+F6 include investigation
counts, rejection reasons, budget deferrals and failed point routes. The
selected-unit debug box shows the investigation or known firing destination
and marks the accepted point on screen.

Owner comparison: test a tank and Light Artillery against plateau infantry,
an alternate-angle setup, and open field. Then use seed 12345 with the same
2,102 starting units, camera and battle speed for two 30-second Shift+F6
recordings. Compare Optimized 2 Hz with 1C off and on.


## NAV-ENGAGEMENT1D

Enable **Advanced → Closest Reachable Approach (1D)** with 1C on, then
restart the battle. The master, weapon-aware approaches and 1C are
prerequisites. Legacy and Optimized 2 Hz both leave 1D off.

Only failed bounded refinement of a validated firing-position goal can
supply partial progress. The refinement ranks popped nodes by improvement
toward that position minus one quarter of route cost. It requires at least
two units of progress or twice the footprint radius, whichever is larger,
and extra endpoint clearance. It reconstructs at most 24 existing links
once, with no smoothing pass or extra search. Existing entry and swept
clearance checks apply. Partial progress is distinct from a completed
route and is excluded from the shared complete-route index.

A follower holds near the partial endpoint while normal combat continues.
After at least two decision periods, scheduled planning can continue the
1C investigation for the same enemy. Pending searches remain in the usual
queue. A failed graph-only search or an exact blocked goal yields no
partial route. Shift+F4 and Shift+F6 report 1D usage and reconstruction time.
The selected-unit box distinguishes the intended firing destination from
the partial endpoint.

Compare 1C on with 1D off and on using the same mountain deployment and
30-second capture settings. Also check impossible cliffs, bridge routing
and ordinary open-field combat.
