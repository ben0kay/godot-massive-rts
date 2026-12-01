# LIGHTING ROADMAP — One battlefield lighting model, reusable material finishes

**Repository:** `ben0kay/godot-massive-rts`  
**Branch:** `main`  
**Engine:** Godot 4 .NET / C#  
**Status:** LIGHTING-AUDIT1 complete. LIGHTING-CORE1 and LIGHTING-MATERIALS1 source implemented, awaiting owner visual validation. Later milestones require separate authorization.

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

**Status:** Planned.  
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

**Status:** Planned brief. **Dependency:** MATERIALS1; preferably SCENERY1 accepted.

Audit structure material and LOD variants and use shared satin metal, matte stone or other appropriate finish. Preserve faction readability, armor two-tone style, decorative accents, damage/wreck states, shield/weapon/industrial emissions and strategic markers. Reuse current structures' existing material providers and LOD infrastructure; do not rebuild meshes or migrate gameplay. Bridges and walls may mix metal/ground/emissive materials; do not force one finish onto the whole structure. Keep genuine emission independent of ambient/exposure as appropriate. Owner checks representative tower, citadel, wall, bridge and wreck at several zooms/time settings.

# 06 — LIGHTING-TERRAIN1: Ground, cliffs, water and remaining surfaces

**Status:** Planned brief. **Dependency:** MATERIALS1; preferably STRUCTURES1 accepted.

Review natural earth, forest floor, marsh, road, trench, cliff/plateau, industrial/steel terrain, water, snow and other applicable hybrid/baked surfaces. Preserve the dark ground the owner likes, avoid making it as visually dominant as armies. Baked/unlit terrain may remain efficient and consume shared environment modulation rather than a full direct-light shader. Water and wet surfaces can have a distinct shared wet finish with controlled reflection/glint; keep existing shader effects and no new expensive reflections. Audit remaining wreck/debris and unlit effect consumers; explicitly retain deliberate exceptions. No terrain generation, collision, weather or gameplay changes. Owner checks existing maps, slopes, water and visibility at day/night.

# 07 — LIGHTING-AUTHORING1: Authoring standard and final consolidation

**Status:** Planned brief. **Dependency:** Prior applicable migrations.

Document actual shared environment ownership, shader functions, material profile selection, colour-space conventions, normal/winding requirements, emission, LOD/preview behavior, performance constraints, and legitimate exceptions. Provide small reference examples for satin metal (tank/infantry), matte foliage (pine), white bark (birch), stone and terrain. Link from VISUALS/authoring.md, rendering README, scenery authoring, unit/building standards and AGENTS.md as appropriate. Require future agents to reuse profiles and central helpers instead of copying light() calculations or adding asset-specific night compensation. Update docs only for live APIs. Remove dead duplicate lighting code only after confirming no active callers; preserve legacy compatible assets/saves.

## 16. Summary and execution order

| Order | Milestone | Detail | Status |
| --- | --- | --- | --- |
| 1 | LIGHTING-AUDIT1 | Full plan; audit report and baselines | Complete |
| 2 | LIGHTING-CORE1 | Full plan; equivalence-first extraction | Source implemented |
| 3 | LIGHTING-MATERIALS1 | Full plan; reusable finishes and compatibility | Source implemented |
| 4 | LIGHTING-SCENERY1 | Full plan; correct natural surfaces and preview parity | Planned |
| 5 | LIGHTING-STRUCTURES1 | Brief; structures and bridges | Planned |
| 6 | LIGHTING-TERRAIN1 | Brief; terrain and water | Planned |
| 7 | LIGHTING-AUTHORING1 | Brief; final documentation and consolidation | Planned |

Expand each later brief against the actual implementation when separately authorized. Owner visual acceptance is required before declaring the final appearance accepted.
