# TEST-ROBOTS1

**Source implemented. Owner build, gameplay and performance validation pending.**

## Controls

In the Level Editor sidebar, expand **Debug Robots**, enable the master and
choose Blue or Red. The Level Editor starts with Red selected. Hold **Alt** and left-click or drag on the map to paint.
Set the stamp count and radius to control density. **Erase selected faction**
uses the same brush and **Clear robots** removes the temporary layout. The
editor passes a copy to a Skirmish **Test Clash** session. Robot placements
are absent from map and preset saves.

In Test Clash, open **DEBUG → Debug Robots**. Either faction can be painted
during deployment. Test Clash starts with Blue selected and retains the
transferred placements and simulation settings. **Fight / Reset robots** starts the independent simulation
with the current robot layout and settings, including when there are zero
production soldiers. **Return robots to deployment** restores the painted
preview. The master stops simulation and releases the batch when disabled.
The robot simulation can run alongside a production battle. It has its own
lifecycle and leaves production Fight, retry, victory, and army counts to
the existing game.

The master defaults off and the six simulation options default on. Rules
apply at Fight or Reset. The presets provide melee, movement with targeting,
movement plus robot separation with combat off, and stationary separation.
With combat off, robots still close to footprint contact if movement and
targeting are on. With targeting off, robots have no pursuit objective.

## Simulation

The robot baseline snapshots Circle Infantry at **50 HP, 5 damage, 4 world
units/sec, 0.40 footprint radius, 0.88 melee reach, 0.9 second attack
interval and a 50° slope limit**. Speed is the authored 5 multiplied by the
default 0.8 simulation scale. Radius comes from half of the authored width
0.8. Reach includes the two footprints and the 0.08 melee tolerance at
zero extra gap. Imported catalogue or simulation settings have no effect
on these debug constants.

At SIM60, the robot grid supports staggered 30-tick target decisions, then
the battle advances toward retained targets, rebuilds for one bounded
overlap correction pass, and resolves simultaneous cooldown-based melee.
The local target query checks nine cells with a 64-candidate cap and uses a
living faction representative when those cells contain no enemy. Locomotion
and separation both use the robot-owned swept-circle field, then sample
the map height. Melee uses live range and a short terrain line test. Both
grid passes are dormant when targeting and separation are off. The active
list compacts after deaths and one MultiMesh renders the remaining robots.

Static terrain uses authored rocks, water with bridge openings, walls,
trenches and dense forest. The independent 50° slope compilation respects
authored crossings. Terrain Collision and Slope Restrictions switch their
respective blockers independently. Map bounds always apply. Blocked spawns
remain painted and are excluded at Fight. Robots take direct steps and can
stop at barriers. Direct mode has no detours. Both modes omit acceleration, wrecks, projectiles and specialist behavior.

## Measurements

The robot HUD reports both factions, achieved Hz, skipped steps, robot CPU
by pass, target searches, terrain blocks, overlapping pairs and attacks and
deaths. **Capture next 10 simulation seconds** records 600 ticks, then
**Copy robot capture** copies rules, map, seed, counts, timing and metrics.
FPS is shared with the scene. Robot CPU excludes rendering and production
simulation.

Compare 500 vs 500 with combat and separation independently on and off,
then check bridges, slopes and obstacle clipping on an actual mixed map.
Run 2,500 vs 2,500 for a stress capture, verify reset and master disable,
and test a separate normal army alongside robots. See the
[roadmap](../../plans/Debug/TEST-ROBOTS-ROADMAP.md) for acceptance.

## TEST-ROBOTS2 — Shared Flow Field Navigation

**Source implemented. Owner gameplay and performance validation pending.**

The navigation selector defaults to **Direct — Original**. Select **Flow
Field — Experimental** and a resolution of 0.5, 1.0, or 2.0 world units
before **Fight / Reset robots**. The default resolution is 1.0. Direct
allocates no navigation grid or fields. Flow builds one static grid from
the same independent obstacle field used for physical steps. It verifies
centers and cardinal links at the robot footprint. Cardinal links prevent
diagonal corner shortcuts, and the existing exact sweep still accepts
each actual step. Terrain Collision, Slope Restrictions and authored
crossings apply through the same field in both modes.

One shared field per faction uses uniform-cost multi-source integration.
Opposing occupied cells contribute representatives and legal nearby
approach centers. Each team checks for changed destination cells every
30 ticks, staggered by 15 ticks. Seed checks are sliced to 512 occupied cells and integration to 16,384
visits per team per tick and keeps the previous complete result during a refresh.
An unchanged destination set refreshes its live representatives without
rebuilding the integration field. Large fields can take longer than half
a second to publish. The grid cap is 1,048,576 cells. Choose a coarser
setting if the selected resolution exceeds it.

Robots keep only their current grid waypoint or attachment. They follow
the shared descending directions, then approach a live representative at
the destination. Scheduled melee selection prefers reachable local contact
or uses the field destination as its retained target. Missing or disconnected
routes provide no direction. A coarse grid can miss a narrow legal opening.
Robots can wait while an initial field builds or when a sampled destination
has moved or died. Separation and melee resolution keep their original
fixed-step behavior.

Enable **Show Flow Field** and select Blue or Red to see reachable cells
in cyan, blocked cells in orange, and unreachable cells in purple.
White arrows show direction. Large overlays are sampled and refresh only
on a completed field or faction change.

Captures include backend, grid dimensions and occupancy, static preparation
time, field CPU, completed refreshes, maximum refresh CPU, and unreachable
moving robots with an opposing faction and a completed field. Flow work
is included in robot total CPU. Compare Direct and Flow on matched flat,
mountain, bridge and disconnected layouts, with 500 vs 500 and 2,500 vs
2,500 robots. Repeat with combat or separation disabled. Turn the overlay
off for timing comparisons.
