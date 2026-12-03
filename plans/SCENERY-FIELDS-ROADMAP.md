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
| SCENERY-FIELDS2 — Long grass | Planned | Author long grass clusters and tune their shared generation and visual profiles. |
| SCENERY-FIELDS3 — Concealment | Planned | Define and validate gameplay rules for eligible fields. |
| SCENERY-FIELDS4 — Sunflowers | Planned | Author sunflower clusters and profile. |

1A exposes an internal placement API and shared rendering support for saved
fields. The first asset, Wildflower Bed, is registered with eight variants,
full/simplified geometry and Entity Editor inspection. Production placement is opt-in via per-type amount and size sliders and a
square editor stamp brush. Field-wide colour selection remains deferred. Check same-seed repeatability at 256, 512 and 1024, save/reopen,
mixed fields and grass, blocked terrain and buildings, and near, mid,
distant and strategic visibility. Godot runtime acceptance is pending.
