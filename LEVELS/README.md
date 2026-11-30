# LEVELS — Playable Maps

Playable scenes and legacy catalog IDs are grouped by mode. The intended Main menu has Campaign, Conquest and Skirmishes; this is a presentation change, not a request to relocate scenes or rename saves:

| Campaign mode | Stable campaign ID | Level 001 scene |
| --- | --- | --- |
| Fortress Defense | `OpenRTS` | `FortressDefense/Level001/Level001.tscn` |
| AutoBattler | `Campaign001` | `AutoBattler/Level001/Level001.tscn` |

Fortress Defense Level 001 contains a hand-authored map. Use the [standalone Level Editor](../UI/Editor/LevelEditor.md) to create, reopen and register campaign maps through F6. The launcher adds return controls at runtime on campaign launch. Both modes can use the same `Level001` ID because progress is keyed by profile and campaign. Existing `Campaign001/Level001` progress still belongs to AutoBattler.

**Campaign:** [MISSIONS.md](../MISSIONS.md) is authoritative for the fixed mission sequence, persistent recruitment, rewards and custom objectives. [CONQUEST.md](../CONQUEST.md) and [SKIRMISHES.md](../SKIRMISHES.md) cover the separate configurable modes. Existing catalog IDs and authored map paths remain valid.

To add a level, author its scene and a `LevelDefinition` resource with a stable ID, display name, unique positive order, and scene path. Add the resource to the campaign's `Levels` array. Add modes as `CampaignDefinition` resources in `Catalog/DefaultCampaignCatalog.tres` in the order they should appear. The campaign menu orders levels by their authored order. The first level is unlocked, and each later level requires completion of its immediate predecessor.

`Runtime/LevelLauncher.cs` attaches the campaign exit input. **Escape** returns to the current mode’s level list after closing or clearing any active command controls. **Shift+Escape** records test completion and returns to the campaign when both a debug build and **Allow Development Completion** on the catalog are enabled. Direct editor launches leave campaign data alone.

For exports that use a selected-resource filter, include the menu scenes, UI config, campaign catalog and the level scenes referenced by path.

## Authoring playable command maps

The Command Sandbox uses a 5,000 × 5,000 world-unit square centered on the origin. The Ground node uses the shared `WORLD/TERRAIN/RENDERING/DefaultLevelGround.tres` in both campaign modes, with the same steel-slate texture as the flat Benchmark arena. New maps start flat at ground level and can be sculpted with **Paint elevation**. Its light outline marks X/Z ±2,500, with dark ground beyond. Zoom out and pan toward the edge to see it.

1. For a playable map, create a new Godot scene inherited from `BENCHMARK/RTS/CommandSandbox.tscn` and save it in your level folder. Existing Fortress Defense Level 001 already inherits the command scene.
2. Drag `WORLD/OBSTACLES/CommandWall.tscn` into the scene as a child of `Obstacles`. Move or resize the wall in the editor with no rotation. Each wall has its own box dimensions, including duplicates, so the red mesh handles resize one wall at a time. You can also set **Wall Size** directly in the Inspector. Save the level scene to keep those dimensions in play. Walls block movement and line of sight at their actual X/Z mesh bounds. Grid snapping is optional for walls.
3. Keep walls clear of the starting squad, the Citadel and the spawn markers. Press **F6** with your level open to test unit routing and Fabricator placement. Walls are registered once at startup.
4. Set the level resource's `ScenePath` to your new scene. For Level 002 or 003, add each new level resource to `FortressDefense/OpenRTS.tres` with its own ID and order.

The inherited scene exposes the opening layout in the 3D viewport:

- **CameraStart** sets the point the camera looks at and its Y rotation sets the opening yaw. Set Opening Camera Size on the level root to change the opening zoom.
- **BlueSpawn** marks the middle of the starting squad's front row. Its Y rotation turns the formation. Set **Enemy Spawn Edge** on the level root or in the Wave Editor panel to choose the single boundary where waves enter.
- **Citadel** is an instance of `WORLD/BUILDINGS/CITADEL/Citadel.tscn`. Move it in X/Z and keep the default scale and rotation. The 10 × 10 footprint snaps to the two-unit grid on play, with centers on odd X/Z coordinates. Its new position is also the objective for enemy waves.

### Starting units and elevation

- Drag `GAMEPLAY/DEPLOYMENT/COMMAND/CommandUnitPlacement.tscn` under **StartingUnits**. Set **Unit**, **Faction**, and **Count** on each placement. Use count 1 for a single soldier. Larger counts form ranks behind the marker, and its Y rotation controls their direction. The editor shows one representative model and a count. Red placements are present at load and join the attack when Wave 1 starts. Disable **Spawn Default Blue Squad** on the level root to use just your own placements.
- Drag `WORLD/TERRAIN/AUTHORING/TerrainHill.tscn` under **Terrain**. Move it in X/Z and set **Radius** and **Rise**. The editor previews the sampled surface. Commands, starting units, waves, moving troops and prop bases use that same surface. Leave Terrain empty for a flat map.
- Place upright props on level sites. The Fabricator rejects sites that vary by more than 0.5 world units across its footprint. Authored walls and Citadels warn about uneven sites and preview at the highest sampled point.

**Map Size** in each Fortress Defense level’s `.tres` resource is the playable width and depth in world units. Fortress Defense Level 001 uses 256 × 256. Edit and save `FortressDefense/Level001/Level001.tres` to resize that level. Assign each new level’s own resource to its scene root’s **Level Settings** field. If that field is empty, the level loads the adjacent same-name resource when its **Scene Path** matches. Reducing the size shows a warning on the root. Authored nodes stay in the scene even if they fall outside the new playable bounds. Press **Home** in a running command level to center the camera and zoom out to the map overview. The selected wave edge follows the playable boundary.

### Carbon deposits

Drag `WORLD/RESOURCES/CARBON/CarbonDeposit.tscn` under **Resources**, move or duplicate it, and set **Initial Carbon** in the Inspector. The deposit reserves its grid footprint when played. Select the Citadel in-game to queue Workers using the shared Carbon balance.

### Offense battle result

Destroy the authored Red Citadel to win, even if defenders remain. The shared arena checks the objective at the simulation tick boundary, before rebuilding navigation for destroyed defenses, and stops further catch-up ticks when victory or defeat occurs. If both conditions occur in the same tick, Citadel destruction takes precedence. The top HUD shows enemy Citadel HP alongside army counts. Retry creates a fresh objective and clears the terminal flag. Source reviewed; owner validation and expanded exception stack trace pending if errors persist.


## Skirmishes and Fortress Defense authoring

The Level Editor opens on Skirmishes, with Clash, Offense, and Defense level lists.
Choose Fortress Defense in the mode picker to author progressive-wave levels.
Save registers the level in the selected list. Existing Campaign levels retain their
paths. Existing Offense Level001 appears under Skirmishes → Offense.

Skirmish Map Settings can author a Credit Budget or a Fixed Roster. Budget maps
use the scrollable briefing sliders to buy a temporary army with per-unit Credit
prices. The purchased roster carries into deployment and survives retry.
Leaving the level discards the selection. Editor test deployment
remains an unrestricted authoring tool. Offense maps require a Red Citadel, while
Defense maps require a Blue Citadel and use Blue preplaced structures. Fortress
Defense uses its progressive waves and its own level list.

The Skirmishes briefing shows the map, objective and compact enemy roster beside
the army builder or the fixed roster. Each roster tile shows its unit icon and quantity. Hover for the
unit name. Rosters wrap on narrower displays. The Clash briefing previews
Precision Airstrike and Repair Pod, which are currently playable in the Level
Editor's Test Clash.
