# Habitat analysis — HABITAT1A

Source implemented; awaiting owner validation. This is diagnostic and authoring infrastructure only. No habitat-weighted placement is active.

`HabitatAnalyzer` receives the existing resolved forest (ordinary and dense), water, rock and marsh masks and terrain surface from `ProceduralBattlefield`. It samples one height per two-world-unit paint cell, derives slope using finite differences and constructs four deterministic four-neighbour distance fields (forest, nonforest, water and rock). Each pass visits each cell at most once. Distances are Manhattan distances between cell centres, not exact Euclidean or shoreline geometry distances; absent sources return positive infinity. Map edges are not automatically woodland boundaries. Woodland edges can occur inside or outside the forest. A cell may carry several tags at once (e.g. woodland edge, water edge and gentle slope).

`HabitatMap` provides compact indexed samples via TryGet. It is transient generator data, not saved or attached to battles. Default analysis widths in HabitatAnalysisSettings: woodland edge 8 world units, water edge 5, rock proximity 6. Slope thresholds: flat below 5 degrees, gentle 5 to below 20, steep 20 and above. Elevation is sampled absolute terrain height. Marsh is detected only when the supplied gameplay marsh mask contains cells; the current procedural generator does not create marsh automatically.

## Preview

In Level Editor > procedural map generator, choose **Habitat overview**, **Terrain slope** or **Terrain elevation** above the map preview, then press Preview. A colour legend appears in Map Intelligence. Overview chooses the highest-priority visible category (water edge, marsh, woodland edge, woodland interior, rocky surroundings, steep slope, open/other). This does not erase overlapping tags from analysis. Actual water, cliffs, large rocks and protected zones retain map colours. Slope is approximate from neighbouring cell-centre heights; elevation colours are relative to the current map's sampled min/max. Select **Normal map** and preview again to disable analysis. Normal generation bypasses the analyzer entirely. All preview modes generate identical authored placements with the same settings/seed.

## Authoring and future integration

Optional HabitatPreferences on DecorativeAppearance describes relative suitability, not a probability. Current grass, fern, shrub and stone registrations provide initial example weights. No preferences, restrictions, or habitat-specific ranking are enforced until HABITAT1B. Climate eligibility remains separate. Habitat data never participates in collision, navigation, unit simulation or rendering. HABITAT1B should consume the same analyzer and sample data before scatter, gated by its own generation toggle; keep the legacy scatter path unchanged when disabled. Fallen wood may adopt the same contract when LAYERS1C is implemented.

Owner checks: compare normal and diagnostic previews of the same seed; inspect forest boundaries, rivers/ponds, rock surroundings, flat and steep maps at 192 and 1024 sizes; verify applied maps have unchanged scenery and save normally. No measured generation or battle performance claims.
