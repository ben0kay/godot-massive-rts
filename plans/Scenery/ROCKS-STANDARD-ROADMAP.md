# ROCKS-STANDARD1 — Modular rock scenery

Status: Source Implemented. Awaiting Owner Validation.

| Phase | Implementation |
| --- | --- |
| 1A | Catalogue rock profiles and a formation-stamp provider. The original geometry, seed, colour and shadow path remains the default. |
| 1B | Map default and sparse appearance overrides, with stable saved IDs. RockCells remains authoritative for obstacles. |
| 1C | Catalogue-driven paint cards, brush selection and production-geometry LOD previews in the Entity Editor. |
| 1D | Climate-compatible single-type or mixed formation generation after rock placement, using a separate seed stream. |
| 1E | Existing adaptive chunks, shared material, contact shadows, strategic tier and cached mesh LODs. Broad boulders stop at type boundaries. |
| 1F | Layered Rock Outcrop reference with a flatter silhouette and sediment bands. |

The map stores effective generated and painted overrides together. The Level
Editor replaces these assignments on repaint and retains them through undo.
Out-of-bounds assignments follow their rock cells when the map is resized.
Provider-specific editable materials and regional geology remain future work.

For acceptance, open an existing outcrop map and compare daylight and night.
Paint adjacent types, undo and redo, and save/reopen. Generate the same seed
with Original and Mixed appearances and compare the rock cell and obstacle
rectangle counts, then inspect each tier and strategic view.

## ROCKS-SNOW1 — Source implemented / awaiting owner validation

Shared optional snow profile, baked crown/bevel colour, deterministic variation, saved coverage, snowy climate selection and production LOD previews. Both stock rock types support snow; Layered Outcrop is now eligible in snowy climates. No geometry, obstacle, navigation, or shader changes. Existing snowy maps default to 85% unless explicitly overridden; temperate appearance remains unchanged. See the scenery authoring standard for controls and acceptance.
