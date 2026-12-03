# LIGHTING ROADMAP — One battlefield lighting model, reusable material finishes

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** Completed — all seven milestones completed at documentation/source level. Owner reports tanks retain their appearance. Runtime visual acceptance of the lighting migrations and renderer colour-space comparison remain outstanding.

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

**Status:** Complete. See [audit report](LIGHTING-AUDIT1-REPORT.md).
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

Produce a compact audit report in `plans/Visuals/LIGHTING-AUDIT1-REPORT.md` (or a clearly labeled section here), with exact live file references and:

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

**Status:** Source implemented. Awaiting owner visual validation.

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

**Status:** Source implemented. Awaiting owner visual validation.

**Dependency:** LIGHTING-AUDIT1 and LIGHTING-CORE1 source implemented, with unit and pine baselines reviewed.  
**Scope:** Establish the reusable finish contract and prove compatibility with the existing satin-metal unit response. Do not intentionally change the appearance of any existing asset in this milestone.

## 9. Preflight and implementation boundaries

Read the actual AUDIT1 report and CORE1 diff and inspect the shared helpers they implemented. This detailed plan was expanded against main at 08a57fae, which still had the original lighting implementations; helper names below are proposed, not existing APIs. If the prerequisites have not landed, stop and report the dependency rather than implementing a second lighting core. If the owner has not visually accepted CORE1, record that status and obtain the baseline comparison before intentional appearance migration in SCENERY1.

Use the rendering ownership and material factory already present in `VISUALS/RENDERING/BattlefieldLighting.cs` and the CORE1 shader include(s). Read the unit and scenery authoring standards and current LOD/wreck providers. Do not alter the environment controller, slider defaults, shader globals, saved environment settings or gameplay darkness. Do not migrate terrain, buildings, water, VFX or author new meshes.

## 10. Material finish contract

Separate the following independent concerns:

| Concern | Ownership |
| --- | --- |
| Sun/moon intensity, direction, tint, ambient fill, time of day | Existing environment controller and globals |
| Surface light response | Shared named finish profile and CORE1 math |
| Natural/faction/seasonal colour and baked facet shading | Existing asset authoring, palette and instance data |
| Snow, alpha, sway, animation, cracks, masks, destruction | Existing surface-specific shader/provider |
| True emission (weapons, engines, emissive armor accents) | Existing explicit emissive layer; not ambient compensation |

Introduce one compact typed representation for finish selection (e.g. SurfaceFinish and immutable SurfaceLightingProfile, names illustrative). Keep it in rendering ownership. Use the simplest practical representation: shared shader presets/constants plus a typed C# binding helper, or a single typed preset catalogue if runtime tuning is necessary. Do not maintain independently tuned copies of the same coefficients in shader and C#. Do not create per-asset resources or a new universal material editor unless there is a demonstrated need.

A finish specifies diffuse response, ambient response, specular strength, specular exponent (or documented roughness mapping), highlight tint and mix, and moonlight response mode/strength. Retain compatibility parameters for any legacy diffuse RGB multiplier until migrated. Use finite nonnegative gains and bounded blend factors; explain the units and ranges, and do not imply that the custom exponent is Godot's physically based roughness. Use one shared lighting implementation, with cheap matte paths that do not evaluate unused specular work. Where the audit identifies baked/hybrid surfaces, support their existing route without pretending it is identical to the directional model.

### A. Required named finishes

| Finish | Required behavior and initial reference |
| --- | --- |
| Satin Metal | Exact current unit response: diffuse 0.50/PI, ambient coefficient 0.58 for ordinary lit branch, specular 0.36/PI, exponent 18, tint mix 0.40 toward (0.78,0.88,1.0), original facing gate, and original moonlight function. Preserve actual CORE1-equivalent values if expressed differently. |
| Matte Foliage | Low/no specular, natural colour and facet shading, reference current pine nighttime appearance. Prepare a shared natural-material response, not one preset per species. |
| Wood/Bark | Matte wood response, usable for dark trunks, pale birch bark and fallen logs; colour differences remain in albedo. |
| Natural Stone | Rough matte response, suitable for both small stones and large rocky outcrops. |
| Legacy compatibility | Explicit equivalent response for existing callers not yet migrated, including pine's historical RGB gain and existing additive moonlight behavior where required. Not the preferred profile for new assets. |

Terrain/Matte Ground and Wet Surface are future profiles or clearly documented extension points; do not ship unused speculative shaders. Snow remains an appearance treatment with its own authored albedo and existing snow masks; do not create snowy grass/fern variants.

Do not treat example natural-material values as final calibrated values: use the AUDIT1 findings and pine reference to choose starting values, record them once in the shared finish source, and mark them provisional until SCENERY1 owner validation. Preserve the current legacy natural-material bindings until that milestone. No changes to global MoonlightTint behavior for units.

### B. Moonlight and material response

The original moonlight contribution mixes surface colour with a fixed blue RGB value; that can raise dark surfaces independently of their reflectance. If AUDIT1 confirms the issue, provide a shared albedo-aware natural-material option in the CORE1 helper architecture (e.g. multiply albedo by a normalized cool tint and facing term, rather than adding a fixed blue base). Keep the existing legacy calculation for Satin Metal verbatim. This is a finish-family response, not a night multiplier for every tree. A black non-emissive natural surface should not acquire visible blue emission solely from the tint function. Avoid double tinting or applying the baked nighttime exposure on top of lit ambient/direct light without evidence.

If the audit has not settled this issue, keep the new response behind the explicit natural finish binding and document the unverified hypothesis. Never change a shared helper globally to fix a scenery-only issue.

### C. Canonical colour handling

Record the exact authoring/packing/shader colour contract established by AUDIT1, including renderer differences. In particular distinguish source_color uniforms, mesh colour, MultiMesh instance RGB, linear or encoded values, and non-colour channels. Apply any verified conversion at a single well-defined boundary; do not convert the already-multiplied COLOR blindly or double-convert uniform colour. Preserve alpha and custom data. A palette colour swatch remains a human-facing authored colour, not a reason to change saved palette values.

If the renderer behavior remains unverified, retain legacy colour handling for existing assets, identify the remaining owner diagnostic, and defer the correction in SCENERY1. Do not reinterpret unit faction channels, armor mask inputs, UV, fracture payloads or instance custom data.

## 11. Implementation sequence

1. Define the profile schema and central defaults alongside the actual CORE1 helpers. Document exactly how a material requests a finish.
2. Bind existing shader materials at construction time, through a narrow shared factory or helper where applicable. Reuse the existing caches and shader resources. Keep tree opacity/sway and decorative opaque shaders distinct; no mega-shader or per-instance material copies. Include guards and global declarations must compile cleanly for every include path.
3. Establish Satin Metal as a compatibility reference using the live unit shader and ordinary ambient path. If CORE1 already exposes equivalent constants, reuse them rather than rewriting the unit shader. Preserve the exact original math and special UnitSurface branches. Check the real unit, aircraft, reserve-entry, LOD and wreck consumers of shared includes; don't accidentally migrate an unlit or special branch.
4. Make Matte Foliage, Wood/Bark and Natural Stone available to the existing material providers for the next milestone, without switching production scenery to new calibrated values yet. Keep the existing factory defaults compatible for any caller not explicitly migrated.
5. Add concise rendering documentation with the actual profile names, fields, default values, binding calls and colour contract. Update roadmap status and devlog. Do not invent future authoring APIs as if implemented.

## 12. Performance, validation and acceptance

Profiles are selected once per shared material/surface, never per unit, tree or frame. No new global manager, additional lighting passes, texture sampling, realtime shadows, repeated material allocations, per-frame propagation or larger instance buffers. Do not add a permanent toggle merely to duplicate core math; if an optional response is genuinely introduced, keep its fallback explicit and follow the repository's configuration policy.

- Source-check the pre/post unit expressions (diffuse, ambient, specular lobe and tint, moonlight, emission and render modes) for equivalence; one basic C# build if practical, and one focused Godot shader import check if readily available.
- Owner compares standard Tank, basic infantry, faction accents and an applicable aircraft at day, dusk and full night, rotating the camera to verify the same glossy glint. Keep the preferred live settings unchanged.
- Confirm legacy scenery, tree fade, rocks/bridges and previews are not intentionally rebalanced at this stage.
- Profiles must be usable by the next agent without copying formulas; report actual paths and calls, and explicitly list deferred consumers and any colour-space uncertainty.
- Stop if unit appearance changes unexpectedly. Source implementation is not visual acceptance.

---

# 04 — LIGHTING-SCENERY1: Fix natural surface lighting

**Status:** Source implemented. Awaiting owner visual validation.

**Dependency:** MATERIALS1 source implemented; CORE1 and unit compatibility reviewed; use the AUDIT1 colour findings.  
**Scope:** Intentional natural-surface visual correction, without altering global lighting, units or gameplay. Implement as a focused scenery migration; if the scope proves too risky, report and split into reviewable subpasses with owner approval.

## 13. Visual target and scope

The dark pine forest is the natural-surface benchmark. Under the owner's preferred full-night settings (night fill 6%, moonlight 172%, subject to actual saved settings), oak/birch and decorative vegetation currently appear luminous pale turquoise. Make foliage darker and naturally matte, with restrained directional highlights and visibly shaded faces. Daytime should retain its seasonal hue variation and faceted geometry. Birch bark should remain recognizable as white bark without glowing like a light source. Natural stone should read as matte rock, not metallic armor. These are visual targets, not permission to dim the global light or add one-off species controls.

Do not modify units' satin profile, any shared legacy helper in a way that affects units, global exposure, terrain, water, bridge/building finishes, or new snow/mesh features. Keep existing fallen-tree destruction distinct from decorative logs.

### A. Explicit migration inventory

| Asset family | Finish and compatibility requirement |
| --- | --- |
| Pine | Matte Foliage; use the existing dark appearance as reference. Retain legacy pine gain until a replacement is demonstrated equivalent enough for owner acceptance. |
| Oak and Birch crowns | Same Matte Foliage finish; preserve all seasonal stops, seeded colour variation and faceted vertex tones. Correct verified colour-space inconsistencies. |
| Tree trunks, dead trees and branches | Wood/Bark; preserve individual bark tones, branch immunity to seasonal tint and white/dark birch markings. |
| Existing snowy pine/dead appearances | Preserve snow mask and coverage; use the appropriate underlying finish or a documented compatibility snow path. Do not add species or alter snow selection. |
| Grass Tuft, Woodland Fern, Low Scrub Bush (all tiers) | Matte Foliage; retain folded geometry, normals, two-sided behavior, seeded tint and opacity policy. |
| Small Stone Cluster, large Rock Outcrop | Natural Stone; preserve dimensions, mesh normals, obstacle vs decorative distinction and existing LODs. |
| Fallen Log (both tiers) | Wood/Bark; preserve end grain, branch stubs, tinted surfaces, elongated footprint and independent saved layer. |
| Legacy undergrowth grass/fern/scrub/reeds/cattail/stone/twig | Assign appropriate foliage/stone/wood finish by shape in its shared provider. Preserve the old preset IDs and behaviour. |

Inspect live providers rather than assuming all props share the same material. At the planning snapshot `UndergrowthMeshes` caches a single ShaderMaterial for its shapes, and `SceneryCatalog` registers Fallen Log through FallenLogMesh.Get. Locate the current fallen-log provider and its material surfaces. RockSurface uses SceneryLighting; bridge also uses that wrapper, so a global wrapper change would be out of scope.

## 14. Implementation sequence

### A. Correct the colour boundary before tuning

Re-read the audit and actual MATERIALS1 implementation. Trace effective albedo on ordinary pine (dark source_color uniform × near-white tint × baked shade), oak/birch (white uniform × seasonal instance tint × baked shade), white birch bark (vertex colour), and decorations/rocks (vertex × instance tint). Trace actual MultiMesh writers and preview writers; verify material colour and instance colour encoding on the active renderer.

If verified, normalize the natural-surface colour input at the documented single boundary so equivalent authored colours have comparable response. Account for baked grayscale shade and raw tint separately where needed: nonlinear conversion of their combined product is not automatically equivalent to converting each appropriately. Preserve alpha and custom-data channels, wood surfaces that deliberately ignore seasonal tint, and seeded colour identity. Keep palettes as authored data; do not permanently darken all RGB values to fix only night. If diagnostic evidence is absent, document the limitation and use the smallest reversible profile-only correction, not a speculative global conversion.

### B. Forest migration

Update `ForestCover.TreeMaterial`, `ForestTree.gdshader`, registered crown/trunk providers and existing cache keys as needed to select shared finishes by surface purpose. Keep shader material creation centralized and cached per compatible material/tier, never per instance. The oak flag currently represents neutral diffuse response; replace the lighting use of that flag with an explicit compatibility/profile response only when safe, without breaking callers or snow behavior.

Use shared foliage/bark response from MATERIALS1. Calibrate natural moonlight so reflected light remains tied to albedo and the directional facing term. Start with one foliage profile across oak, birch, pine and other vegetation, plus bark/stone profiles; no arbitrary per-species night multipliers. If the pine reference needs a temporary legacy binding, document it as a migration exception, not a future authoring standard. Adjust profile-wide values only against the reference scene and preserve daylight readability. If owner verification shows a substantial pine change, retain the reference compatibility behavior until explicitly approved.

Preserve all four tree tiers and the existing strategic overhead appearance; no new geometry, sway cost or transparent draw passes. Preserve `COLOR.a`, `INSTANCE_CUSTOM` sway, snow UV masks, fallen/crushed transforms, lean, bounds and batch material/tint compatibility. Ensure branches stay neutral when seasonal crown tint changes. Check birch trunk opacity and separate trunk preview path, previously a known editor issue.

### C. Decorative and rock migration

Use the existing opaque decorative shader and the shared helpers/finish bindings; do not create a separate shader for each plant. Change the current single undergrowth material cache to a bounded shared cache keyed by finish where required (foliage, stone, bark), retaining one material surface per existing mesh when possible. Route Grass, Fern, WoodlandFern, Scrub, LowShrub, LowShrubSimplified, Reeds and Cattail to foliage, Stone to stone, Twig to wood unless its actual live geometry requires another existing finish. Apply Wood/Bark to FallenLogMesh surfaces as appropriate without inventing new surfaces or losing bark/end-grain differentiation.

Migrate RockSurface/rock provider explicitly to Natural Stone while leaving bridge consumers of SceneryLighting on their existing compatibility response. Preserve opaque/double-sided policies, normals and winding; do not redo the fern mesh or turn on dynamic shadows. Preserve decorative and large-rock LODs, hidden/strategic behavior, all four decorative-layer budgets, chunk culling, seed/tint choices, habitat metadata and scatter settings. No navigation, collision, cover or clearance changes. No new snow variants.

### D. Editor and preview parity

Trace `UI/Editor/RuntimeEntityEditor.Scenery.cs` and Level Editor placement palette mesh preview paths. Ensure they consume the same canonical production mesh/material providers and appropriate tint packing. Do not globally change the preview lighting or silently modify units in the editor. If a preview uses isolated studio light rather than battle environment, document that difference; the same material should respond coherently to its actual light. Preserve existing unit-preview pine reference, tree trunk visibility, seasonal controls and habitat information. Do not create separate preview-only colours to conceal a runtime discrepancy.

### E. Documentation and handoff

Update the rendering README and `WORLD/SCENERY/SCENERY_AUTHORING.md` with actual finish selection, colour authoring rules, exceptions and provider examples for new trees/ground plants/stones/logs. Include a concise before/after material mapping and the central profile defaults changed. Mark the milestone source implemented awaiting owner validation, append devlog and push. Leave STRUCTURES1 and TERRAIN1 untouched.

## 15. Owner acceptance and minimal validation

Use one repeatable mixed-woodland map with current preferred lighting, identical seed/camera and comparable full, simplified and far tiers. Check:

| Check | Required outcome |
| --- | --- |
| Full daylight | Recognizable natural colour, oak autumn palette, birch white bark, textured-looking facets without additional texture requirements; no unintended unit change. |
| Dusk | Smooth transition, no sudden tint jump or profile switch. |
| Full night | Pine remains dark; oak/birch/fern/shrub no longer look self-luminous; visible moon-facing facets and darker unlit sides; white bark and stone remain identifiable. |
| Units beside scenery | Same unit glint, faction colours, readable weapons and emission at unchanged slider values. |
| Forest special paths | Dense forest fade, sway, snow, fallen/crushed trees, all four LODs and editor trunk preview remain functional. |
| Decorative paths | Grass/fern/shrub/stone/log and legacy brush render, correct near/mid/far visibility, same saved/painted/procedural placement. |
| Shared renderer | No unexpected bridge/terrain/building changes, no per-instance materials, no new geometry or draw surfaces required solely for lighting. |

Source/diff review and one basic build if practical; report Godot shader import/visual checks separately and any unavailable tools. Owner performs visual and FPS acceptance; if testing is unavailable do not claim the bright-night issue solved visually. Report precise shared values, any compatibility exceptions and known residual differences. Do not proceed to subsequent milestones without authorization.

---

# 05 — LIGHTING-STRUCTURES1: Buildings, defenses, walls, bridges

**Status:** Source implemented. Awaiting owner visual validation.

**Dependency:** LIGHTING-AUDIT1, CORE1, MATERIALS1 and SCENERY1 source implemented; confirm compatibility and record owner visual review status before migrating.  
**Scope:** Consolidate active structure lighting onto the shared lighting model, retaining the established structure palette, satin finish, emission and material LOD behavior. Separate compatibility extraction from any intentional visual correction. No unit, scenery or terrain rebalancing.

## 16. Live source and prerequisites

Planning snapshot: main at 7bac97d. The audit, core and materials commits are visible; SCENERY1 is reported complete by the owner but is not yet present in this snapshot. Re-read current main and the SCENERY1 diff before implementation; use actual APIs and confirm shared natural finishes work. Do not assume a planned API exists or recreate missing prerequisites.

Read the root mandatory docs, audit report and the live building authoring standard (`WORLD/BUILDINGS/BUILDING_AUTHORING.md`), its linked visual/technical references and VFX authoring standard where relevant. Relevant source:

- `VISUALS/RENDERING/BattlefieldSurfaceLighting.gdshaderinc`: live pure diffuse, ambient and satin helpers.
- `VISUALS/RENDERING/MoonlightTint.gdshaderinc`, `NaturalSurfaceLighting.gdshaderinc`, `SurfaceFinish.cs`, `SceneryLighting.gdshaderinc`: inspect actual legacy/natural response paths. At snapshot, SurfaceFinish is Legacy/MatteFoliage/WoodBark/NaturalStone and SurfaceFinishBinding.ApplyNaturalSurface sets natural_moonlight_gain; it is not a generic metal API.
- `WORLD/BUILDINGS/RENDERING/{TowerLighting.gdshaderinc,TowerSatinHighlight.gdshaderinc,TowerArmor.gdshader,BroadsideArmor.gdshader,StructureArmorLod.gdshader}`, `TowerArmorGeometry.cs`, `DefenseRenderer.cs`, `BuildingVisualProvider.cs`, `BuildingLodMeshes.cs` and actual material creation/cache owners.
- `WORLD/OBSTACLES/{IndustrialWall,FactionWallLod}.gdshader` and wall material providers; `WORLD/WORLD_PAINT/{BridgeDeck.cs,BridgeDeck.gdshader}`.
- `VISUALS/RENDERING/{StructureLodSettings,WreckMaterials}.cs`, existing unit armor/wreck shader paths, strategic renderer, shield/reactor and shared VFX providers; Entity Editor defense previews and Level Editor placement thumbnails. Verify all active structure paths in Skirmish/Campaign, Benchmark/Test Clash and Fortress Defense. Conquest map materials remain out of scope unless they demonstrably share a modified provider.

## 17. Material and compatibility decisions

The unit satin appearance is locked. Structures should use the same lighting **functions**, but need not use the same finish values. Tower satin is deliberately subtler than the current unit satin: exponent 20, strength 0.23/PI versus unit exponent 18 and strength 0.36/PI; both use 40% highlight tint toward (0.78,0.88,1.0) and facing gate 0.01. Tower diffuse is 0.72/PI versus unit 0.50/PI. Retain these distinct response profiles unless the owner explicitly approves a change.

| Surface | Compatibility-first target |
| --- | --- |
| TowerArmor / BroadsideArmor full | Shared structure satin response; preserve existing diffuse, moonlight, armor masks, status modes and fragment composition. |
| StructureArmorLod Reduced | Same cheap existing satin and diffuse response; preserve static trim and supported status cues. |
| StructureArmorLod Minimal | Existing diffuse/static faction path; no new satin, animated trim, charge, magazine, cracks or reactor work. |
| FactionWall and its LODs | Structure satin where currently enabled; existing faction mask/paint and quality-specific lamp/marker behavior. |
| Industrial wall / basin trim | Existing matte steel or hybrid exposure route, as appropriate; preserve two-sided faces, lamps and distinct faction wall path. |
| Bridge deck / rail | Existing matte/hybrid response and amber rail glow; a bridge need not become glossy armor. |
| Destroyed structure | Existing dark wreck finish, canonical rest/current weapon pose and existing exposure-aware baked/crack path. Do not turn a wreck into intact glossy armor. |
| Citadel, prefab, fabricator, extractor, other live buildings | Inspect real provider and material; reuse compatible finish, preserve unsupported or specialized path explicitly. |
| Strategic and deliberate emissive surfaces | Existing unlit/marker/effect path; do not add surface lighting to gameplay indicators. |

Introduce a shared named structure-satin compatibility profile in the rendering ownership only if the current shared constants/helpers cannot express it cleanly. A small shader preset/include or typed binding is sufficient. Reuse SurfaceFinish for natural materials, but do not overload its natural-moonlight sentinel as a metal parameter. No new universal material system. Keep coefficients defined once per actual finish. Existing metallic tint, faction colour and procedural patterns remain in surface shaders.

### Important distinction: reflected light versus genuine emission

BroadsideArmor uses steel fill proportional to 0.78 * sqrt(fill), while its painted armor uses 0.55 * fill. TowerArmor uses 0.55 * fill. Industrial wall uses different fill for faction metal and non-faction steel; basin trim uses baked exposure. Bridge emission includes an exposure and ambient term plus genuine rail glow. These deliberately different terms are not interchangeable.

Separate ambient floor expressions conceptually (and via helpers only where equivalent) from true lamp, reactor, charge, shield and weapon emission. Preserve nonlinear fill, clamps, operation order and status/damage branches during extraction. At 6% night fill, sqrt(fill) gives substantially more fill than fill itself; flag this as a possible source of over-bright steel, not authorization to remove it. If the owner later wants a darker structure finish, tune a shared structure-material response with before/after comparison, not a per-building night multiplier or global lighting change.

## 18. Implementation sequence

### A. Inventory and freeze a comparison baseline

Map all active full/reduced/minimal/strategic material paths, provider caches, faction variants, masked steel/paint/trim lanes, damage and destruction materials. Check the actual scene owners rather than assuming that every defense uses BroadsideArmor. Record unsupported special materials, unlit paths, and current fallback behavior. Record a fixed comparison scene with Tank/basic infantry, two factions, Twin Minigun, Railgun or Broadside, AA/Barrage, Shield Generator, shelter/citadel, faction/industrial wall, bridge and destroyed structure where available. Use current Level001/catalog or existing valid authored maps; do not rely on removed historical Level003 paths. Test day/dusk/night using existing controls.

### B. Compatibility-first shared structure lighting

1. Replace the duplicate tower satin math inside TowerSatinHighlight with a thin wrapper over CORE1's battlefield_satin, preserving the exact tower coefficients, gate and inputs. Keep the wrapper entry point until all active callers are reconciled. Ensure shared include guards/uniform declarations do not duplicate across TowerLighting, StructureArmorLod and wall shaders.
2. Route equivalent diffuse expressions through battlefield_diffuse and linear ambient expressions through battlefield_ambient where semantics are identical. Keep the original legacy moonlight term where present. Do not add moonlight to Reduced/Minimal or faction-wall paths that currently omit it; verify the actual light() callbacks. Preserve current render modes, two-sided normals, attenuation and custom light accumulation. Do not change global helpers in a way that affects units or natural scenery.
3. Preserve the shader-specific nonlinear steel fill and hybrid exposure terms. If repeated, extract only an equivalent named structure fill helper; do not replace it with the ordinary unit or foliage ambient response. Keep separate true-emission additions, flicker/status logic and material masks unchanged.
4. Migrate wall and bridge material providers explicitly and check both normal and LOD variants. Bridge already consumes SceneryLighting; retain its existing matte compatibility response if no additional migration is needed. Never change a shared wrapper globally to fix one structure.
5. For any natural stone/wood component actually present, use the SCENERY1-approved natural finish only if it has a compatible existing material path and intended appearance. Otherwise document the exception. Do not split mesh surfaces or invent material masks merely to classify every object.

### C. Preserve status, LOD, wreck and preview contracts

Building masks encode steel R, faction paint G, trim B, not a literal RGB pigment; do not apply sRGB conversion to them. Preserve UV status/animation payloads and actual faction colour path. Use the audit's verified colour contract for any new input; no speculative conversion of COLOR, masks, tint uniforms or shared instance buffers.

Keep separate base/head/weapon meshes, cache keys and material variants; no new geometry or component transforms. Preserve existing provider LODs, pose sampling cadence, firing origins, muzzle attachments, shield state and all gameplay. Minimal remains cheap and strategic markers remain unchanged (including hidden mines). Maintain canonical wreck meshes and damage state; inspect WreckMaterials.Structure and UnitSurface before touching them. Shared unit wreck code is outside intentional appearance changes. Document deliberate legacy wreck behavior instead of blindly migrating it to the tower satin finish.

Entity Editor and Level Editor previews must use actual production providers with their existing isolated lights and faction tint. No preview-only recolouring or changes to unit previews, camera framing, or scene/global lighting lifecycle. Check forced Full/Reduced/Minimal and return from strategic view; ensure shader materials are shared rather than created per preview instance or per structure.

### D. Documentation and validation

Document the live structure finish, coefficients, helper entry points, emission distinction, LOD exceptions and provider binding in rendering README and building/visual authoring standards. Update roadmap status and append devlog. Follow minimal source/diff review and one practical build if C# changes; import shaders once if Godot readily available. Do not run extended benchmarks or claim GPU improvement without measurement.

## 19. Acceptance

| Check | Required result |
| --- | --- |
| Units and pine beside structures | Existing glint, faction colours and natural reference unchanged at identical controls. |
| Full structure day/night | Same established metal palette and restrained glint; no unintended fill/colour changes. |
| Reduced / Minimal / Strategic | Existing palette continuity, cheap status/animation policy, no new distant lighting work. |
| Shield/reactor, Railgun charge, AA magazine, lamps and bridge rails | Existing independent emission and status behavior retained. |
| Walls, bridge and wrecks | Correct material response, no accidental brightening, transparency or loss of damaged appearance. |
| Editor and battle | Same material providers, stable faction and variant choices, no scene reset regression. |
| Performance | Same mesh/batch counts, no per-instance materials, additional shadows, lights or per-frame CPU work. |

Record actual changed shader paths, compatibility exceptions, owner visual review status and any shader import blockers. Stop on unexpected unit regressions. Any intentional structure appearance correction must be isolated, described and justified against the owner reference rather than silently bundled with equivalence extraction. Do not implement TERRAIN1 in this commit.

---

# 06 — LIGHTING-TERRAIN1: Ground, cliffs, water and remaining surfaces

**Status:** Source implemented. Awaiting owner visual validation.

**Dependency:** MATERIALS1 and SCENERY1 source implemented; STRUCTURES1 source implemented and compatibility reviewed.  
**Scope:** Consolidate terrain environment response, preserve the dark battlefield and readable terrain features, and correct independently hard-coded lighting direction where justified. Keep efficient baked/unlit and hybrid paths; do not turn the entire terrain into a lit PBR surface.

## 20. Live terrain inventory

Re-read the audit report and actual prior lighting commits. Inspect all active terrain styles and providers, including Benchmark shadow receivers and map boundary rendering. At planning snapshot:

| Family | Existing behavior to preserve |
| --- | --- |
| NaturalEarth.gdshader | Unshaded procedural soil, noise/grit, map boundary and optional editor grid; multiplies ALBEDO by battlefield_surface_light. |
| SteelSlateSurface.gdshaderinc and consuming shader(s) | Procedural hard-surface details, baked sheen, exposure modulation and separate night sheen; hard-coded world-space moon_key and directional calculations require review. |
| TrenchLining.gdshader | Unshaded patterned lining with shared exposure. |
| ForestFloor.gdshader | Transparent unshaded forest litter/frost, marsh/wet mud, road/pavement overlays; shared exposure and existing alpha/depth policy. |
| CliffRock.gdshader | Procedural strata/fissures/cap; 0.43 × baked exposure floor, clamped light colour / PI and 0.34 direct term, existing moonlight, no specular. |
| PlateauShadowReceiver.gdshader and Benchmark ground receivers | Dedicated hybrid/shadow comparison paths, not ordinary unshaded terrain. |
| PaintedWater.gdshader | Procedural ripples, shore/depth blending, fresnel/sky reflection modulated by baked exposure; actual-light half-vector exponent 48, glint gain lerped 0.16 to 1.35 with darkness and multiplied by facing. |
| Baked overlays, decals, splats, fragments and deliberate FX | Existing exposure-aware or unlit behavior. Review ownership; do not migrate unit debris or effects merely to remove every unique shader. |

Paths are under `WORLD/TERRAIN/RENDERING/`, `WORLD/WORLD_PAINT/`, `BENCHMARK/RTS/` and `VISUALS/FEEDBACK/`. Inspect `WORLD/TERRAIN/AUTHORING/CommandTerrain.cs`, WorldPaint providers, terrain style catalog, water/height providers, `BattlefieldLighting.cs`, project shader globals, and current scene/editor setup. Discover current files and callers rather than treating this list as exhaustive. Ground materials and overlays may have different owners and shared shader includes.

## 21. Target architecture and decisions

One existing BattlefieldLighting controller owns the real directional light, direction, time of day, ambient fill and baked exposure. Each surface family uses that environment through the appropriate route:

- **Baked matte terrain:** Existing low-cost exposure modulation, without custom light() on every ground fragment. Keep noise/pattern and normal/height information independent of exposure.
- **Hybrid natural rock/cliff:** Use shared natural-surface response where equivalent or intentionally approved. Preserve existing strata and terrain geometry, and the distinct exposure/direct balance. Do not blindly substitute the full painted-rock 0.72 diffuse gain for cliff's clamped 0.34 term.
- **Industrial ground:** Shared environment direction and exposure with a restrained material-specific sheen; it should not compete with units for metallic highlights.
- **Wet/water finish:** Retain water-specific ripple normals, depth/shore, fresnel and view-dependent glint. A small named wet-finish helper/preset is useful only if there is actual reusable behavior. No new global wetness/weather manager, expensive reflection passes, screen-space reflection or new textures.
- **Deliberate unlit and emissive exceptions:** Strategic overlays, editor aids, fake ground shadows, projectile/spill lights, genuine glow and weather retain their own purpose. They need not be forced onto directional surface lighting.

Use the existing baked exposure value, not another global darkness multiplier. Do not apply the exposure twice to a reflected/ambient term, or brighten the whole map with the unit satin response. The actual unit appearance, pine reference and current environment controls are protected. Keep the owner-approved darker ground at night as the primary terrain reference.

## 22. Implementation sequence

### A. Inventory and minimal shared baked response

Trace each active terrain, overlay and hybrid material and its consumers, including any benchmark-only alternate shaders, preview material copies and reset lifecycle. Record authored procedural RGB vs source_color uniform vs vertex/instance pigment, noise/data texture and mask semantics. Preserve the verified colour contract; do not globally reinterpret procedural constants, noise values or non-colour channels.

Most baked paths already consume battlefield_surface_light. If they are already correct, leave them alone and document the contract rather than mechanically rewriting every shader. Extract a small pure baked-modulation helper only if it genuinely removes duplicated or divergent behavior, and keep the multiplication, alpha/depth behavior and draw cost equivalent. No new render pass, scene-level lighting writer or shader global with overlapping meaning.

### B. Industrial terrain — real lighting direction, not a hard-coded moon

Inspect SteelSlateSurface's full sheen math and every consuming shader. At snapshot its moon_key is normalize(vec3(-0.48,0.50,0.53)), while BattlefieldLighting already updates battlefield_light_direction from the actual sun basis. The audit reported that the global had no shader reader. This is a concrete single-source-of-truth improvement: make the slate's intended directional moon sheen follow the existing environment direction rather than a separate fixed light.

Verify the global's sign, normalization and world/view coordinate convention against actual sun orientation, the terrain normal and default light setup. Use the existing global and a safe normalized fallback if required; never add a competing direction controller. Check both the night sheen and any fixed daytime sheen direction; retain deliberately authored pattern orientation if it is not a light vector. Document the small intentional difference from the old fixed direction, including default-direction appearance and slider rotation response. Preserve default darkness, low ground brightness, polished/matte distinction, grid and map-edge masks, local terrain-normal influence and existing unshaded route. Avoid applying both full fake and actual directional light to the same surface.

If changing direction breaks the owner-approved default ground appearance, keep the compatibility path and report the discrepancy rather than retuning global light. A finish-wide terrain sheen adjustment is acceptable only when needed to preserve the intended ground hierarchy and explicitly documented.

### C. Natural terrain, cliffs and overlays

Keep natural earth, trench, forest floor, snow/frost, road and marsh material patterns on their current efficient baked path. Preserve world-space pattern continuity, procedural detail, road/seam mask, alpha falloff and sort/depth settings, editor alignment grid, map bounds and map edge transitions. Review that overlays darken consistently with underlying terrain and do not look luminous at night. Fix an actual double exposure or mismatch only if shown in source or a bounded diagnostic; record the changed term.

For cliffs and plateau caps, separate the procedural pigment from the environment math. Reuse the shared diffuse/ambient functions only where mathematically equivalent; a clamped light-color path may need a documented hybrid wrapper rather than a standard gain. If SCENERY1 natural moonlight has been approved, use the albedo-aware Natural Stone response for cliffs where appropriate, retaining the direct/ambient balance and no specular. Verify that a cap does not become an overly bright band relative to adjacent ground and painted rock. Keep benchmark shadow-receiver paths and comparison toggles intact, with no new realtime shadows. Do not change terrain height, geometry, normal generation, cliff collision, traversal, or paint footprints.

### D. Water and wet surfaces

Preserve the current water shader's cheap procedural ripple normals, fwidth detail attenuation, shoreline and depth colours, fresnel sky term and exposure modulation. Water's reflected sky/shore glimmer is not a weapon-like emissive effect. Keep its distinct view-dependent directional glint and existing darkness interpolation; do not use the unit satin helper as a drop-in replacement if it would change facing weighting, exponent, tint, or gain. Extract a shared low-cost wet highlight helper only if it expresses the existing formula and is useful to an existing consumer (e.g. compatible wet marsh detail); otherwise keep the water-specific math and document it.

Review that reflection/shore terms are not multiplied by exposure twice and glint remains limited to light-facing surfaces. Preserve the visual distinction between water and marsh, no broad luminous water plane, no new reflection probes, screen-space effects, extra dynamic lights or expensive per-pixel loops. Do not change water levels, traversal, bridge clearance, projectile/water interactions or wetness gameplay. No snow grass/fern variants.

### E. Remaining exposure consumers and preview parity

Search for battlefield_surface_light, battlefield_darkness, battlefield_light_direction, battlefield_ambient_fill and duplicated light() math. Classify remaining consumers as migrated, already canonical, deliberate exception or deferred. Wrecks, unit debris, splats, strategic icons and VFX are audit-only unless a narrowly scoped correction is essential and authorized; keep existing colors, visibility and lifecycle. Do not collapse legitimate unlit shaders into one generic shader or remove active compatibility entry points.

Confirm Level Editor and all battle modes share the same terrain material definitions and lighting controller; preserve local preview light setups, map darkness persistence, environment reset, weather overlays and existing shadow debug paths. Do not modify global defaults or gameplay detection. No changes to procedural generation, habitats, saved map structures, level hierarchy or newly simplified level catalogs.

### F. Documentation and minimal validation

Update rendering and terrain/world-paint authoring documentation with actual baked, hybrid and wet response contracts, direction convention and known exceptions. Document any intentional visual difference and its reason, plus the remaining migration inventory for AUTHORING1. Update roadmap and devlog; one focused commit to main. Source/diff review and one practical C# build if relevant, one Godot import check if available. Do not claim visual acceptance or FPS results without engine/hardware evidence.

## 23. Acceptance

Use a fixed current map or small owner-authored comparison scene with natural and industrial ground, slopes/cliffs, forest floor, road, trench, marsh, water/bridge, rocks and units. Compare at daylight, dusk and full night with unchanged preferred slider values. Rotate the lighting direction and camera independently.

| Check | Required result |
| --- | --- |
| Terrain hierarchy | Dark ground remains subordinate to armies at night; no flat glowing pavement or oversized new highlights. |
| Direction | Industrial moon sheen follows the actual light direction in the correct world-space orientation; camera rotation does not rotate the light itself. |
| Natural surfaces | Earth, cliffs and plateau caps are coherent with painted rocks and dark foliage; no artificial blue light on black materials. |
| Overlay continuity | Forest floor, frost, road, marsh and trench remain readable without seams, flicker, broken alpha or editor-grid regressions. |
| Water | Existing ripple, shore/depth gradient, view-dependent glint and crossing visuals retained; no broad self-luminous surface. |
| Gameplay / settings | No changes to movement, obstacles, height, detection, weather, map save fields, slider values or unit appearance. |
| Performance | No new terrain passes, textures or per-frame CPU work; existing baked routes and LOD policies remain efficient. |

Report exact shader paths, preserved routes, intentional visual changes, compatibility exceptions and owner-side checks. Stop before LIGHTING-AUTHORING1 unless separately authorized.

---

# 07 — LIGHTING-AUTHORING1: Authoring standard and final consolidation

**Status:** Complete — documentation and source consistency review. Runtime visual acceptance of previous migrations remains with the owner.

The permanent [Lighting and Material Authoring Standard](../../VISUALS/RENDERING/LIGHTING_AUTHORING.md) documents the actual shared helper signatures, natural finish bindings, unit/structure satin coefficients, colour/data boundaries, normals, emission, preview/LOD contracts and deliberate exceptions. AGENTS.md and the visual, rendering, unit, building and scenery standards link to it.

The final review checked the 13 custom light callback paths surfaced by repository search, the environment writer, natural providers and shared helper/include consumers. The baked vertex material has a live TerrainRenderer caller; pine/default trunk/snow, bridge, cliffs, shadow receivers, wreck and specialized baked/FX paths remain intentional compatibility routes. No obsolete code was proven safe to delete. No runtime source, settings or visuals were changed. The renderer swatch comparison, shader import and owner visual/FPS acceptance remain unverified.

## 24. Summary and execution order

| Order | Milestone | Detail | Status |
| --- | --- | --- | --- |
| 1 | LIGHTING-AUDIT1 | Full plan; audit report and baselines | Complete |
| 2 | LIGHTING-CORE1 | Full plan; equivalence-first extraction | Source implemented |
| 3 | LIGHTING-MATERIALS1 | Full plan; reusable finishes and compatibility | Source implemented |
| 4 | LIGHTING-SCENERY1 | Full plan; correct natural surfaces and preview parity | Source implemented |
| 5 | LIGHTING-STRUCTURES1 | Full plan; structure satin, LOD and emission compatibility | Source implemented |
| 6 | LIGHTING-TERRAIN1 | Full plan; baked/hybrid terrain, water and direction | Source implemented |
| 7 | LIGHTING-AUTHORING1 | Permanent authoring guide and final source review | Complete |

The planned sequence is complete at source/documentation level. Owner visual acceptance is required before declaring the final appearance accepted; any new fixes require separate authorization.
