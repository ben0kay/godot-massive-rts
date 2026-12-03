# Scenery Fields Roadmap

Scenery fields are compact, infrequent vegetation patches that share the same
placement and visual infrastructure across species.

| Milestone | Status | Scope |
| --- | --- | --- |
| SCENERY-FIELDS1A.1 — Definitions and persistence | Source implemented | Catalogue profiles and independent saved cell IDs with deterministic appearance. |
| SCENERY-FIELDS1A.2 — Shared field generation | Source implemented | Seeded square, rectangle, irregular and composite patches with occupancy, clearance, habitat and budget checks. |
| SCENERY-FIELDS1A.3 — Shared visual infrastructure | Source implemented | Cached cluster variants, independent instance caps and existing WorldPaint MultiMesh chunks and LOD. |
| SCENERY-FIELDS1B — Flower visual authoring | Source implemented | Author flower clusters with stems, leaves and petals, muted petal variants and shared lighting. |
| SCENERY-FIELDS1C — Procedural and editor integration | Source implemented | Wire asset selection and sparse placement controls into procedural generation, preview/review, painting and undo/redo. |
| SCENERY-FIELDS1C.1 — Organic meadow refinement | Source implemented | Visible controls, larger connected irregular patches and denser flower cluster geometry. |
| SCENERY-FIELDS1C.2 — Wildflower readability and LOD | Source implemented | Seeded cell variation, longer field visibility and substantially cheaper simplified meshes. |
| SCENERY-FIELDS1D.1 — Density and height | Source implemented | Optional catalogue growth profiles, bounded cached density tiers and persistent visual overrides. |
| SCENERY-FIELDS1D.2 — Natural density distribution | Source implemented | Two-cell edge falloff and deterministic interior density variation. |
| SCENERY-FIELDS1D.3 — Generator and editor integration | Source implemented | Procedural controls, appearance repaint with undo/redo, and production mesh inspection. |
| SCENERY-FIELDS2 — Long grass | Planned | Author long grass clusters and tune their shared generation and visual profiles. |
| SCENERY-FIELDS3 — Concealment | Planned | Define and validate gameplay rules for eligible fields. |
| SCENERY-FIELDS4 — Sunflowers | Planned | Author sunflower clusters and profile. |

Wildflower Bed is the first registered field. Amount controls patch
placement. Plant density, height, edge falloff and density variation
control appearance within the occupied cells. Field assets use shared
placement, persistence and batching. See the [scenery authoring standard](../../WORLD/SCENERY/SCENERY_AUTHORING.md)
for growth profile authoring and mesh limits.

Owner checks: compare the same seed at low and high density and height,
checking identical footprints in the overhead preview. Inspect the plants
in 3D review, then use Back and Finalize. Paint and repaint neighboring
regions at different densities and heights, erase, undo/redo and save/reopen.
Inspect full and simplified meshes, distant visibility and strategic culling.
Godot runtime acceptance is pending.
