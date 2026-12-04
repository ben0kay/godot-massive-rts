# OBSTACLES — Static World Blockers

**Status:** OBST1 source implemented. Awaiting owner validation in Godot.

[DEPLOYMENT](../../GAMEPLAY/DEPLOYMENT/README.md) authors wall cells. ObstacleLayout merges them into deterministic rectangles while preserving holes and gaps. ObstacleField indexes the rectangles in a static bounding volume tree. Ground movement uses exact circle overlap and swept rounded-rectangle contact. Ordinary motion, charge travel, trample shoves and each separation pass all clip against this field. Rendering combines the rectangles into one dark-gray mesh with the same beveled face shading as the soldiers.

Melee, cleave and direct-fire weapons check cover at attack time. Direct projectiles compare the earliest wall and unit contact along each flight segment. Walls win ties. The initial cover test is 2D across XZ, including for shallow arrow arcs. **Obstacle Fire** and **Blocks On Obstacles** on the projectile definition separately control aim permission and projectile contact. Indirect fire bypasses the aiming gate. Explosive shells use the same wall index with a vertical sweep against the configured wall height, so sufficiently high arcs clear the wall.

See [NAVIGATION](../../GAMEPLAY/NAVIGATION/README.md) for routing and the [OBST1 plan](OBST1_IMPLEMENTATION_PLAN.md) for the owner checks.

## Light Barricades

Barricades live in a separate WorldPaint cell lookup. Swept ground contacts modify the move in progress. Barricade damage never rebuilds an obstacle field or route graph, and targeting sight is evaluated independently.

## Faction defense wall finish

Painted faction walls use `IndustrialWall.gdshader` with the existing faction lamp tint and MultiMesh box profile. Their gunmetal plates, recessed seams, roof/side faction accents and satin highlights follow the defense tower palette and share `TowerSatinHighlight.gdshaderinc` with tower lighting. Neutral industrial walls, water basin trim, lamp selection/ground spill, light barricades, wall heights, footprints and obstruction rules retain their existing paths. No additional meshes, lights or batches are required. Owner visual checks: compare Blue/Red walls beside towers at close and battle zoom in daylight and moonlight; check corners, solid fills, lamps and neutral walls.

## Adaptive faction wall visuals

Painted Blue and Red walls reuse their merged rectangle transforms at every tier. Full retains the WALL-VIS1 shader, recessed profile and cached light spill. Reduced uses fewer subdivisions, large panel divisions, satin and simpler LEDs. Minimal uses an unsubdivided barrier and basic faction shading. Strategic uses a thin, flat-color strip at each wall's existing visible top, retaining gaps, corners and ownership. Ground spill is visible at Full only.

Only mesh/material and spill visibility change on a tier transition. Wall height, placement, navigation, cover and projectile blocking are unaffected. Neutral authored/painted industrial walls, light barricades and basin trim retain their own visuals. The existing combined wall contact shadows remain. Settings use the shared `StructureLodSettings.tres` resource and the existing strategic camera.


## MOVE-PROD1 / MOVE-PROD4 open-space clearance proof

`OpenSpaceClearance` builds a bounded summed-area occupancy grid from an effective field's immutable rectangles, including its compiled dynamic blockers. It certifies only whole swept bounding boxes with footprint and float guard margin, entirely inside allowable bounds. Occupied tiles and uncertain inputs use exact BVH clipping. Test Clash owns the grid lifecycle and passes it to voluntary movement and Normal separation through independent switches. Each displacement uses its actual start, candidate end, field and radius. [Controls and limits](../../BENCHMARK/README.md#experimental-movement-in-test-clash).
