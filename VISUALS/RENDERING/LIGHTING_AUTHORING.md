# Battlefield Lighting and Material Authoring Standard

**Status:** LIGHTING-AUTHORING1 complete (documentation and source consistency review). Runtime lighting migrations are source implemented; owner visual acceptance remains separate. Source reviewed at `7823ca8e`.

Read this guide before adding or materially changing a battlefield surface. Use the nearest production material and mesh provider, and follow the relevant [unit](../../GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md), [building](../../WORLD/BUILDINGS/BUILDING_AUTHORING.md), [scenery](../../WORLD/SCENERY/SCENERY_AUTHORING.md), [faction visual](../authoring.md) and [VFX](../VFX_AUTHORING.md) standards. This is an authoring contract, not authorization to redesign existing assets.

## 1. One environment, different finishes

`BattlefieldLighting.cs` owns the directional sun/moon and shader globals:

| Global | Purpose |
| --- | --- |
| battlefield_darkness | Time-of-day transition, 0 (day) to 1 (night) |
| battlefield_ambient_fill | Current fill for lit surfaces |
| battlefield_surface_light | Existing baked/unshaded exposure and tint |
| battlefield_light_direction | World-space direction toward the key light, normalized from the directional light basis |

Use the existing controller and reset lifecycle. Do not add another sun, global environment writer, per-object lighting updater, or competing day/night settings. Do not tune global lighting to compensate for one material. Map darkness and detection remain separately authored gameplay inputs; material changes must not change gameplay.

The owner's reference is the established satin-metal unit glint and dark pine appearance. Test Clash reference controls are day fill 30%, night fill 6%, daylight 350%, moonlight 172%, direction 0°, with time of day varied. These are session reference controls, not a directive to overwrite the resource fallbacks or saved maps. Preserve existing settings.

## 2. Reuse the correct finish

| Surface | Actual entry point | Response / reference |
| --- | --- | --- |
| Lit ground-unit armor | BattlefieldLighting.CreateUnitMaterials; BattlefieldUnitLit.gdshader | Satin Metal compile-time constants: diffuse 0.50, ambient 0.58, specular strength 0.36, exponent 18, facing gate 0.01, tint mix 0.40 toward (0.78,0.88,1.0), legacy moonlight. Standard Tank and basic infantry are references. |
| Lit structure armor | TowerLighting.gdshaderinc and TowerSatinHighlight.gdshaderinc | Structure satin: diffuse 0.72, specular 0.23, exponent 20, same gate/tint. Twin Minigun and Broadside are references. Full/Reduced/Minimal retain their existing gates, not unit coefficients. |
| New foliage | SurfaceFinish.MatteFoliage | Matte diffuse 0.72, ambient 0.58, no custom specular, albedo-scaled moonlight gain 0.12. Oak, birch crowns, grass, fern and shrub are examples. |
| New wood/bark | SurfaceFinish.WoodBark | Same matte base, moonlight gain 0.10. Birch bark, non-snowy dead crowns and fallen logs are examples. |
| Natural stones | SurfaceFinish.NaturalStone | Same matte base, moonlight gain 0.08. Painted rocks and small stones are examples. |
| Existing pine, shared default trunk, existing snow variants | SurfaceFinish.Legacy | Compatibility path; retain original moonlight and historical pine diffuse gain where applicable. Not the default authoring choice for new species. |
| Bridge and specialized matte steel | SceneryLighting.gdshaderinc / existing provider | Existing matte response and separate rail emission. Preserve bridge's hybrid floor. |
| Baked ground/overlays | Existing exposure-aware terrain shaders | Use battlefield_surface_light, not a new directional callback on the whole terrain. |
| Industrial slate / painted water | Existing surface shaders + battlefield_highlight_lobe | Shared half-vector math, but preserve slate world-space direction and water's ripple normals, facing weight, shore/fresnel and darkness-dependent glint. |
| Cliffs, shadow receivers, wrecks, baked/air/support/reserve paths | Existing dedicated material | Intentional compatibility or hybrid behavior; inspect the live owner before changes. |

Diffuse and satin strength gains are divided by PI in the helpers. Natural gains are provisional until owner comparison; do not introduce per-species night-brightness overrides. There is no generic C# Satin Metal enum or universal material editor: the current natural binding API is specifically for natural shaders. Do not invent an API in asset code.

### Practical examples

Tree crown provider (follow OakTreeMesh for real geometry and caching):

```csharp
foliage.SetMaterial(ForestCover.TreeMaterial(
    Colors.White, foliage: true, oak: true,
    finish: SurfaceFinish.MatteFoliage));
```

The existing oak flag is a legacy lighting selector, not a new species-specific calibration mechanism. Preserve wood surfaces that intentionally ignore crown tint. For bark follow BirchTreeMesh and choose WoodBark. For decorative plants:

```csharp
material ??= BattlefieldLighting.CreateDecorativeSurface(SurfaceFinish.MatteFoliage);
```

Cache that material and mesh. FallenLogMesh uses WoodBark; UndergrowthMeshes chooses its bounded cache by finish. For a compatible painted rock ShaderMaterial using RockSurface, follow WorldPaintMeshBuilder and call `SurfaceFinishBinding.ApplyNaturalSurface(rock, SurfaceFinish.NaturalStone)` once at construction. The binding sets natural_moonlight_gain; it is not valid for arbitrary unrelated shaders.

For a tank, reuse the existing unit mesh, armor UV contract and lit material factory. For a tower, reuse its production armor provider, RGB mask contract and LOD materials. Do not add custom lighting just to make a new unit or tower a different shade.

## 3. Shared shader math

`BattlefieldSurfaceLighting.gdshaderinc` owns the pure helpers:

- `battlefield_diffuse(albedo, light_color, facing, attenuation, gain)`
- `battlefield_ambient(albedo, fill, gain)`
- `battlefield_highlight_lobe(normal, light, view, exponent)`
- `battlefield_satin(albedo, normal, light, view, light_color, facing, attenuation, strength, exponent, tint, tint_mix, facing_threshold)`

`MoonlightTint.gdshaderinc` owns the historical additive moonlight used by the unit/structure compatibility paths. `NaturalSurfaceLighting.gdshaderinc` includes both shared files and provides `natural_surface_moonlight`; its explicit natural finish multiplies albedo by the already tinted light, facing squared, gain and darkness. Negative gain retains legacy behavior. Do not add a second cool-light term or apply baked exposure on top of ordinary direct lighting without a demonstrated need.

Follow existing include chains; do not include the same definitions twice. Pass shader built-ins explicitly to helpers. Custom light callbacks use Godot's consistent view-space NORMAL/LIGHT/VIEW; baked slate uses the controller's world-space direction with world-space normals/view vectors. Do not conflate camera orientation with light direction. Use a nonnegative facing term; preserve existing facing gates and attenuation where extracting math. Matte surfaces need no new satin work.

## 4. Colour, normals and emission

- Author natural and faction pigments in existing palettes; treat authored pigment RGB as sRGB intent, not proof of the encoding of an existing GPU lane. The intended Forward+/Mobile lighting space is linear; Compatibility differs. Keep the existing source_color uniform/texture hint and actual mesh/instance packing. A source_color hint does not establish the encoding of COLOR. Mesh shade and instance RGB may already be multiplied; do not blindly decode the product or convert an already-decoded input again.
- The audit's controlled swatch comparison is still outstanding. Do not claim that the pine/broadleaf discrepancy was proven to be a colour-space error. Before a future conversion, verify the actual backend with equal pigment in hinted uniform, vertex and MultiMesh instance paths, then change one established boundary only. Preserve existing palette swatches and seeded variation.
- Numeric masks, baked shade grades, UVs, opacity, animation and INSTANCE_CUSTOM are not ordinary pigments. Unit armor UV and packed alpha/custom-data contracts differ from structure RGB material masks (steel R, faction paint G, trim B). Preserve the provider's faction and damage lanes, not raw literal team colours.
- Give new faceted meshes correct outward flat normals and Godot clockwise front-face winding. Match the production provider, avoid degenerate faces and retain two-sided leaf policy where applicable. Keep snow UV masks and tree canopy opacity/sway data unchanged. Use existing geometry and tonal shading rather than compensating for missing normals with brightness.
- Ambient fill may be implemented using EMISSION as an inexpensive ambient floor; this is distinct from true emission (reactors, weapons, lamps, faction trim, exhaust). Preserve each owning shader's actual emission composition. Structure steel's nonlinear fill (0.78 * sqrt(fill) where authored) is deliberate compatibility, not permission to apply it to foliage or units. Do not attach real lights to individual emissive props.

## 5. Rendering and preview rules

Select and bind finishes at shared material construction. Cache meshes/materials by existing provider/variant/tier/finish, preserve MultiMesh batches, instance formats, transparency/depth modes, fake shadows, LODs, strategic symbols and existing cosmetic update budgets. No per-unit/tree/material allocation, per-frame scans or extra passes. Do not increase mesh surfaces just to classify a material unless separately justified and approved. Preserve the distinction between live trees, decorative logs and gameplay obstacles.

Use the actual production mesh/material path for Entity Editor, Level Editor and placement previews. Isolated preview worlds may have their own studio lights; shader globals are renderer-wide. Reuse the existing editor/battle lighting and reset behavior, not preview-only colors to hide a battle discrepancy. Preserve unit baked preview and reserve-entry paths, faction tint, bark opacity and current LOD visibility.

## 6. Final source consistency review

The tracked shader tree at the review commit contains 73 shader/include files. The review targeted the battlefield surface callbacks, shared includes, material bindings, global writers and compatibility factory references, not every effect or an engine compile. The audit report is historical baseline; this table records the post-migration state.

| Path/family | Source finding / disposition |
| --- | --- |
| Unit lit + UnitSurface | Shared diffuse, ambient and satin helpers; unit constants and legacy moonlight retained. |
| ForestTree / decorative / RockSurface | Shared natural helper, explicit finish binding in providers; oak/birch, plants, wood and stones migrated. Pine/default trunk/snow retain deliberate Legacy. |
| TowerLighting / TowerSatinHighlight / structure LOD / industrial and faction walls | Shared diffuse and satin via existing wrapper; original gates, moonlight presence/absence and hybrid floors retained. |
| BridgeDeck | Active SceneryLighting compatibility wrapper; do not delete. |
| Slate / PaintedWater | Shared highlight lobe; slate reads battlefield_light_direction; water retains distinct response. |
| CliffRock | Still uses clamped direct term, baked floor and legacy moonlight. Deliberate pending natural-surface visual acceptance; do not blindly change. |
| PlateauShadowReceiver / SteelSlateShadowReceiver | Shared diffuse with existing constant-facing comparison policy; retain benchmark receiver behavior. |
| BattlefieldVertexSurface | Active factory consumer TerrainRenderer.cs; audit baseline said no tracked caller, but current source has one. Retain factory/shader. |
| Baked unit/airframe/support/reserve, wrecks, overlays and FX | Keep dedicated shaders and data contracts. Not candidates for blanket migration. |

The repository search for GlobalShaderParameterSet found BattlefieldLighting as the only writer. The custom light callback search found 13 shader/include paths; each was reviewed against its existing response or documented exception. No obsolete lighting code was proven safe to remove, and no runtime source was changed during this pass.

## 7. Acceptance and handoff

Source review is not shader compilation or visual acceptance. For an approved future material change, review its diff, relevant include chains and binding/cache paths. Follow CodePreferences: one practical C# build if applicable, focused Godot import if readily available, owner gameplay/visual/FPS testing. For documentation-only work no build is required.

Owner comparison: fixed map/seed/camera, current preferred controls, day/dusk/night; rotate camera and key direction independently. Compare units, pine and broadleaf foliage/bark, decorative props, stone, tower/wall/bridge and terrain/water. Verify Full/Reduced/Minimal/Strategic behavior as applicable and preview return/reset. Record actual hardware/measurements only if measured. The existing unit glint and pine reference are not permission for unverified profile changes. If a visual regression remains, address the affected shared finish in a separate approved fix, not a new per-asset lighting system.

See [lighting roadmap](../../plans/Visuals/LIGHTING-ROADMAP.md) and [baseline audit](../../plans/Visuals/LIGHTING-AUDIT1-REPORT.md).
