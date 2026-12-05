# Test Clash preset maps

**BATTLE-PRESET1A–1E — Source Implemented, Awaiting Owner Validation**

- Test Clash deployment can save a named preset from **DEBUG → Preset Maps → Save Preset Map**. Names are unique across local presets, ignoring case.
- Presets live under `user://preset_maps/`. Each versioned entry contains a packed authored map, level metadata, the ordered Blue deployment and its starting settings. The service verifies staged data before publishing the directory.
- **Game Editor → Preset Maps** lists local presets and supports Open, Rename, and confirmed Delete. Open enters normal Test Clash deployment, with authored enemies and defenses loaded by the map. **Return from Test** opens the preset browser.
- The deployment format retains stable ground unit IDs, coordinates, grid scale and targeting preferences. Additional Test Clash data retains shared opening orders, aircraft paint and bomb targeting, reserves, the battle seed, camera view, lighting and weather. The map supplies authored Blue facing and Red formations.
- Optimization selections remain independent of the preset. Test Clash carries session settings for movement experiments, separation, navigation preparation, smooth motion and damage numbers into reopened presets. Project settings and shared debug preferences continue to control the other experiments.

## Owner acceptance

1. Generate a Clash map without saving the level. Paint an enemy army and add terrain, scenery or a defense. In Test Clash, paint Blue ground units and aircraft, set a reserve wave, assign an opening order and targeting preferences, and adjust the camera and weather.
2. Save the preset, then restart Godot and open it from the Game Editor. Compare both starting armies, placements, settings and the battlefield. Confirm that the original level is independent.
3. Fight, verify that saving is disabled during combat, retry deployment and run Shift+F6. Change an optimization setting and reopen the preset to compare with the same starting layout.
4. Save a second preset, check duplicate-name handling, rename it, and check the delete confirmation and return navigation.

Thumbnails and mid-battle saves are outside this milestone.
