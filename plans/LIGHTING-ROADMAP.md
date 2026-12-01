# LIGHTING ROADMAP — One battlefield lighting model, reusable material finishes

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** Planned — no implementation authorized by this document alone.

## 1. Objective and owner direction

Establish a single source of truth for environmental lighting and a shared, inexpensive surface-lighting model. New assets should specify their material (satin metal, matte foliage, stone, bark, etc.) and natural colour, not invent another day/night lighting formula. Keep the distinct art direction, silhouette and special visual features of each asset.

The owner likes the current units' nighttime appearance: dark metallic surfaces, a restrained glossy/satin glint on light-facing bevels, readable faction accents and visible weapon effects. The current dark pine appearance is the natural-surface reference. Oak, birch and newly lit ground vegetation are too pale/vivid at night. This is a consistency problem, not a request to lower the global moonlight or redesign the units.

**Hard constraints:**
- Preserve the owner's existing live lighting controls, defaults, persistence and reset behavior. Reference screenshot: Time of Day 100%, Day fill 30%, Night fill 6%, Daylight 350%, Moonlight 172%, Direction 0°. These are owner-preferred observed settings, not evidence that the checked-in fallback resource contains those exact values. Trace the real settings owner; do not overwrite defaults to match a screenshot.
- Preserve current unit day/night appearance and pine night appearance as visual acceptance references; retain the glint, not a broad emissive glow. No arbitrary per-species night brightness overrides as the normal authoring workflow.
- Different material finishes should respond naturally to the same environment. White bark may remain brighter than green needles, but should not appear self-illuminated.
- Keep the current lightweight rendering architecture: shared cached materials, MultiMeshes, LODs, baked facets, fake ground shadows, bounded effects. No new individual lights, expensive PBR overhaul, real-time shadow requirement, per-instance material allocation or per-frame CPU scans.
- Preserve existing combat, detection/night gameplay, weather, snow, tree fading/sway, faction colours, hit flashes, cracks, wrecks, and genuinely emissive parts. Snow variants for ground vegetation are deferred.
- Separate refactoring for equivalent output from intentional appearance changes. Do not combine all milestones in a single unreviewable migration.

## 2. Workflow and source anchors

Before each authorized milestone read `AGENTS.md`, root `README.md`, `CodePreferences.md`, `endgoal.md` in full and applicable feature/authoring standards. Reinspect live source (this snapshot is from main at 95c30db). Coordinate with other scenery, unit LOD and VFX work; do not overwrite unrelated changes.

Primary files:
- `VISUALS/RENDERING/BattlefieldLighting.cs`, `BattlefieldNightConfig.cs`, `DefaultBattlefieldNight.tres`, `README.md`.
- `VISUALS/RENDERING/BattlefieldUnitLit.gdshader`, `MoonlightTint.gdshaderinc`, `SceneryLighting.gdshaderinc`, `BattlefieldDecorativeSurface.gdshader`, `BattlefieldVertexSurface.gdshader`.
- `VISUALS/FEEDBACK/UNIT_HITS/UnitSurface.gdshaderinc`, armor and wreck providers.
- `WORLD/WORLD_PAINT/ForestTree.gdshader`, `ForestCover.cs`, `RockSurface.gdshader`, `BridgeDeck.gdshader`, `ForestFloor.gdshader`, `UndergrowthMeshes.cs`, `PaintedWater.gdshader`.
- `WORLD/SCENERY/SceneryCatalog.cs`, `TreeAppearance.cs`, `OakTreeMesh.cs`, `BirchTreeMesh.cs`, `SCENERY_AUTHORING.md`.
- Terrain shaders under `WORLD/TERRAIN/RENDERING/`, walls, building/tower/aircraft materials, UI preview and benchmark/debug/environment settings; discover exact live owners.
- `project.godot` shader globals and renderer settings, Entity Editor, Level Editor thumbnail/preview, tactical and benchmark lighting lifecycle.

One focused commit per authorized milestone, on main unless otherwise instructed. Update actual feature docs, roadmap status and append one concise devlog entry for completed implementation or bug fixes. Follow minimal validation: source/diff review and one basic build if practical for C# changes; no extensive simulation, repeated tests or benchmarks by default. Shader import/compilation needs Godot; a C# build alone does not prove it. Report unavailable checks and owner-side acceptance; never claim FPS without measurement.

---

# 01 — LIGHTING-AUDIT1: Audit and preserve visual baselines

**Status:** Planned.  
**Scope:** Investigation and documented implementation contract, no broad shader changes.  
**Dependency:** None.

## 3. Known starting facts (verify on current branch)

- `BattlefieldLighting.Apply` drives one directional light, its energy and colour, and globals `battlefield_darkness`, `battlefield_ambient_fill`, `battlefield_light_direction`, `battlefield_surface_light`. It interpolates day/night light and fill and uses a separate exposure curve for baked/unshaded surfaces. Reset restores globals. Trace caller overrides, preview lights and saved debug settings.
- Unit lighting uses diffuse 0.50/PI, a half-vector specular lobe (exponent 18, intensity 0.36/PI, highlight tint mixed 40% towards vec3(0.78, 0.88, 1.0), gated by facing > threshold), and shared moonlight contribution. Preserve exact expressions, including operation order and threshold, until equivalent output established.
- UnitSurface uses 0.58 × ambient fill × albedo for ordinary lit surfaces, but contains special branches (wrecks, cracks, concealment, armor emission, etc.). Do not flatten them.
- Trees use 0.72/PI diffuse, 0.58 × ambient fill, shared moonlight, and a pine-specific diffuse RGB multiplier (1.15, 1.85, 1.02) when foliage && !snowy && !oak. Oak and birch configure oak=true (neutral-lighting flag, not a biological classification).
- Pine supplies a dark #3b683d source_color uniform plus near-white seeded instance tint. Oak/birch supply white material and actual seasonal colours through instance RGB; vertex shading differs by mesh. Birch bark uses baked white/dark vertex colour. This may cause different effective albedo under the active colour-space pipeline.
- Decorative surface and rock lighting use 0.72/PI diffuse and the same moonlight; decorations multiply baked vertex tones by instance tint. SceneryLighting include already serves rock/bridge. Do not create competing includes.
- MoonlightTint currently adds an albedo-independent blue component (mix toward vec3(0.34, 0.48, 0.78), 0.35) with 0.42/PI × facing² × darkness; investigate whether it disproportionately lifts dark or differently encoded surfaces. Preserve units initially.
- Some terrain and other shaders intentionally use the baked `battlefield_surface_light` route; others are lit or hybrid. They should not all be made lit automatically.

## 4. Audit deliverables

Produce a compact audit report in `plans/LIGHTING-AUDIT1-REPORT.md` (or a clearly labeled section here), with exact live file references and:

### A. Lighting ownership and lifecycle
Map settings/resources and debug UI -> environment controller -> Godot light and globals -> shaders. Identify all writers, reset and scene transitions, separate gameplay darkness usage, preview lighting and renderer backend. Identify actual stored settings versus fallback values; do not silently normalize them.

### B. Shader/material inventory
For each active surface family, list:
- shader/include/material provider and mode/preview consumers;
- albedo inputs (source_color uniforms, mesh colours, MultiMesh colours, textures, masks) and their expected spaces;
- normal/facing convention, diffuse/specular response, ambient floor, moonlight, emission, opacity/render mode;
- LOD/strategic fallbacks, caching, material count, special behaviors to preserve;
- recommended profile and migration milestone.

Cover units/aircraft, defenses/buildings/walls/bridges, trees/bark/snow, shrubs/grass/ferns/stones, rocks/cliffs, terrain/water, wrecks and important unlit/FX exceptions. Distinguish active and unused legacy paths. No exhaustive cosmetic rewrite.

### C. Colour-space verification
Determine actual active Godot renderer(s), shader output colour space and conversion semantics for source_color uniforms, COLOR (vertex × instance tint), MultiMesh packing and texture sampling. Inspect concrete C# authoring APIs and shader operations. Do not assume every RGB value is sRGB, automatically linearized, or safe to convert again.

Use the same known reference colour in material uniform, mesh vertex and instance paths to compare effective appearance at matching lighting, if a small diagnostic is practical. Identify whether current pine vs oak/birch differences are due to encoding, palette brightness, normals, material gains, moonlight or combinations. Record a proposed canonical colour contract (where conversion occurs exactly once, alpha/data channels unchanged) and unverified assumptions. If runtime validation unavailable, mark the hypothesis and owner verification required rather than asserting a cause.

### D. Reference appearances
Document a small repeatable owner check: same terrain/seed/camera, pine, oak, birch (bark), fern, shrub, stone, basic infantry and standard tank, one representative tower, day/dusk/full night, current preferred slider settings. Capture existing appearance if engine readily available; otherwise specify owner screenshot procedure. The comparison should include bright and shadowed sides, rotation/view-angle glint, seasonal colours and unit faction readability. Do not tune global lighting to compensate for a surface.

### E. Migration decisions
Recommend the smallest shared shader helper API, explicit material data contract, compatibility strategy, and order. Identify exceptions which cannot safely use the same math (unlit symbols, glow, water, etc.). List uncertainty/blockers and any required user decision. No speculative multi-layer material editor or new lighting engine.

## 5. Acceptance

- Current lighting control owner, color paths, active shaders and known differences documented.
- Unit glint and pine baseline, actual settings, and preservation constraints recorded.
- Colour contract grounded in source and, where possible, a bounded comparison; unknowns explicitly called out.
- Clear list of migrations and exceptions; no unintended runtime changes.
- Audit report is usable by the next AI without this conversation.

---

# 02 — LIGHTING-CORE1: Shared lighting functions, compatibility-first

**Status:** Planned.  
**Dependency:** LIGHTING-AUDIT1 report.  
**Scope:** Shared inexpensive lighting math and compatible wrappers; do not intentionally rebalance scenery or units in this milestone.

## 6. Target architecture

One environment controller (existing BattlefieldLighting) owns all global lighting/time settings. Shared shader include(s) under VISUALS/RENDERING own math; surface-specific shaders retain geometry animation, masks, camouflage, snow, opacity, texture logic and emission. Material properties determine response, not object/species identity. Reuse the existing moonlight and scenery includes, reorganizing only as needed to establish one canonical implementation.

Suggested logical interface, not a mandated API:
- diffuse(albedo, normal/light or facing, light colour, attenuation, response)
- specular(albedo, normal/light/view or precomputed values, light colour, attenuation, strength, exponent, tint mix)
- ambient(albedo, fill, response)
- moonlight(albedo, light colour, facing, attenuation, darkness/response)
- explicit baked/unlit environment modulation where appropriate.

Godot shader built-in scope and preprocessor rules matter: pass required values into pure helpers; do not assume light() built-ins are accessible from arbitrary functions. Keep shader globals declared once per compilation path. Do not add another controller or per-frame material parameter propagation.

## 7. Implementation sequence

### A. Extract common math
Move duplicated Lambert-like diffuse and satin specular calculations into a shared include (e.g. `BattlefieldSurfaceLighting.gdshaderinc`; choose naming after audit). Preserve original constants and formulas for existing callers initially. Retain the public moonlight_tint entry point or update all active callers atomically. Preserve exact light-facing threshold, half vector, exponent, color blend, attenuation, ambient and moonlight behavior for unit profile. Avoid changing the light() shader semantics, render modes or Godot built-in lighting inadvertently.

### B. Compatibility material responses
Introduce only the minimal shared parameter representation needed for the extraction: explicit diffuse gain, ambient gain, specular strength/exponent/tint, moonlight response and optional existing diffuse RGB tint. Named constants or shared compiled defaults are acceptable for this milestone. Do not require every asset to migrate to a new resource immediately; LIGHTING-MATERIALS1 owns the reusable authoring profiles. Keep pine's legacy RGB multiplier as a compatibility parameter (not a new standard for future species).

### C. Migrate initial callers without appearance changes
Migrate unit lit shader and ordinary unit ambient branch first, retaining special branches and exact pre-existing numeric response. Migrate SceneryLighting wrapper, ForestTree and DecorativeSurface to helpers with legacy-equivalent parameters. Rock/bridge consumers of the wrapper must keep existing output. Keep terrain baked and hybrid paths unchanged unless mechanically equivalent and explicitly within scope. Do not silently alter snow, ALPHA/custom data, two-sided faces, surface normals, instance colours, camouflage, wreck or emission contracts.

### D. Colour boundary
Use the audit's established colour contract. Do not perform broad conversions during extraction if they change visual output. If a verified inconsistency requires correction, isolate and document it for LIGHTING-MATERIALS1/SCENERY1, with an explicit compatibility path. Preserve alpha and non-colour UV/custom-data payloads. If unresolved, retain current encoding and report it.

### E. Controller and integration
Keep existing shader globals and settings ownership. No duplicate environment state, new sun, global intensity changes, or gameplay darkness changes. Ensure all existing shader includes compile on the active backend; preserve isolated previews and scene reset. Prefer a small shared helper rather than an all-in-one mega-shader, no expensive unused specular calculations for matte surfaces. No extra textures, material surfaces, per-instance buffers or shader variants without evidence.

## 8. Acceptance

- Same unit lighting coefficients and highlight lobe, same faction colors and unit glow; no intentional visual change at any time of day.
- Same pine, oak, birch and decorative behavior as before extraction (the actual visual correction belongs to SCENERY1).
- Existing rock and bridge wrappers still function, no duplicate uniform/function definitions.
- No changed saved settings, defaults, geometry, gameplay, LOD or batching; no per-unit/per-tree processing or new shadow costs.
- Focused source comparison and one practical build/import check; report shader compilation separately. Owner compares the audit reference scene and current preferred night settings, including camera rotation. If baseline changes unexpectedly, stop and resolve before profile migration.

---

# 03 — LIGHTING-MATERIALS1: Shared material authoring profiles

**Status:** Planned brief. **Dependency:** CORE1.

Establish reusable typed material finish definitions at the existing rendering/material ownership boundary (shared presets/resources or compact typed data, choose simplest compatible approach). Proposed profiles: Satin Metal (unit reference), Matte Foliage (pine reference), Wood/Bark, Natural Stone, Terrain/Matte Ground, Wet Surface (later). Snow can be a shared material/appearance treatment later, not a new ground vegetation asset in this task.

Define canonical albedo encoding, diffuse/ambient response, specular strength and roughness/exponent mapping, highlight tint, moonlight response and separate emission semantics. Ensure parameter names/ranges have clear meaning, no competing night brightness knobs. Keep authored hue, saturation, seasonal palette, faction accents and mesh shading separate from finish. Use compatible defaults and compile/cache shared materials once; allow meaningful finish overrides for distinct substances, not per-species night patches. Existing shaders need not become identical.

Acceptance: unit reference retains exact satin response; documented profile API and colour input contract, material sharing and no extra per-instance work. No wholesale asset migrations before SCENERY1.

# 04 — LIGHTING-SCENERY1: Fix natural surface lighting

**Status:** Planned brief. **Dependency:** MATERIALS1.

Migrate pine, oak, birch, dead/snowy tree appearances, bark, grass, fern, shrubs and stones/rocks to shared appropriate finishes in small reviewable passes. Use current pine night look as reference; solve verified colour-space inconsistency first. Neutral matte foliage should retain natural daytime and seasonal colours with dark shadowed sides and restrained moonlit highlights. Do not make birch bark glow, but preserve white-bark identity. Remove species-specific lighting logic only once equivalent/revised appearance is accepted. Apply shared foliage/bark/stone properties rather than per-species night sliders. Consider changing the additive blue moonlight contribution for the natural-material profile to albedo-aware illumination if audit supports it; don't globally change unit glint.

Preserve all tree custom-data, fade, snow, destruction, seeded tint, decorative habitat/placement, MultiMesh and LOD contracts. Keep snow vegetation variants deferred. Owner compares daytime, dusk and 100% night under preferred settings, including full/simplified/distant tiers and previews. Do not touch global exposure to make scenery pass.

# 05 — LIGHTING-STRUCTURES1: Buildings, defenses, walls, bridges

**Status:** Planned brief. **Dependency:** MATERIALS1; preferably SCENERY1 accepted.

Audit structure material and LOD variants and use shared satin metal, matte stone or other appropriate finish. Preserve faction readability, armor two-tone style, decorative accents, damage/wreck states, shield/weapon/industrial emissions and strategic markers. Reuse current structures' existing material providers and LOD infrastructure; do not rebuild meshes or migrate gameplay. Bridges and walls may mix metal/ground/emissive materials; do not force one finish onto the whole structure. Keep genuine emission independent of ambient/exposure as appropriate. Owner checks representative tower, citadel, wall, bridge and wreck at several zooms/time settings.

# 06 — LIGHTING-TERRAIN1: Ground, cliffs, water and remaining surfaces

**Status:** Planned brief. **Dependency:** MATERIALS1; preferably STRUCTURES1 accepted.

Review natural earth, forest floor, marsh, road, trench, cliff/plateau, industrial/steel terrain, water, snow and other applicable hybrid/baked surfaces. Preserve the dark ground the owner likes, avoid making it as visually dominant as armies. Baked/unlit terrain may remain efficient and consume shared environment modulation rather than a full direct-light shader. Water and wet surfaces can have a distinct shared wet finish with controlled reflection/glint; keep existing shader effects and no new expensive reflections. Audit remaining wreck/debris and unlit effect consumers; explicitly retain deliberate exceptions. No terrain generation, collision, weather or gameplay changes. Owner checks existing maps, slopes, water and visibility at day/night.

# 07 — LIGHTING-AUTHORING1: Authoring standard and final consolidation

**Status:** Planned brief. **Dependency:** Prior applicable migrations.

Document actual shared environment ownership, shader functions, material profile selection, colour-space conventions, normal/winding requirements, emission, LOD/preview behavior, performance constraints, and legitimate exceptions. Provide small reference examples for satin metal (tank/infantry), matte foliage (pine), white bark (birch), stone and terrain. Link from VISUALS/authoring.md, rendering README, scenery authoring, unit/building standards and AGENTS.md as appropriate. Require future agents to reuse profiles and central helpers instead of copying light() calculations or adding asset-specific night compensation. Update docs only for live APIs. Remove dead duplicate lighting code only after confirming no active callers; preserve legacy compatible assets/saves.

## 9. Summary and execution order

| Order | Milestone | Detail | Status |
| --- | --- | --- | --- |
| 1 | LIGHTING-AUDIT1 | Full plan; audit report and baselines | Planned |
| 2 | LIGHTING-CORE1 | Full plan; equivalence-first extraction | Planned |
| 3 | LIGHTING-MATERIALS1 | Brief; reusable finishes | Planned |
| 4 | LIGHTING-SCENERY1 | Brief; correct natural surfaces | Planned |
| 5 | LIGHTING-STRUCTURES1 | Brief; structures and bridges | Planned |
| 6 | LIGHTING-TERRAIN1 | Brief; terrain and water | Planned |
| 7 | LIGHTING-AUTHORING1 | Brief; final documentation and consolidation | Planned |

Expand each later brief against the actual implementation when separately authorized. Owner visual acceptance is required before declaring the final appearance accepted.
