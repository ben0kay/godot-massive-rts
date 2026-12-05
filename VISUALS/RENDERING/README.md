# RENDERING

For any new or materially changed battlefield material, follow the [Lighting and Material Authoring Standard](LIGHTING_AUTHORING.md). Reuse its existing finish, shared math and provider/cache path; preserve colour/data lanes, emission and LOD behavior. Do not introduce asset-specific nighttime brightness compensation.

For the shared faction appearance and current unit/tower material contracts, read [Faction Visual Authoring Guide](../authoring.md).

`ArmyRenderer.cs` creates up to twenty-one MultiMesh batches (three factions × seven unit types), allocates exact deployment capacities and packs live slots on death. Dirty entries update reusable CPU buffers. Dense changes upload one buffer per affected batch. Sparse changes update individual slots. Projectile drawing lives in [PROJECTILES](../../GAMEPLAY/PROJECTILES/README.md). Soldier meshes are shared between factions and authored by `FacetedSoldierMeshes.cs` with brighter top faces and directionally darker sides (baked per-vertex grayscale tints). The existing MultiMesh blue/red/green instance colours multiply those tints; white damage flashes remain visible with darker side facets. Materials remain unshaded, requiring no lights or dynamic shadows; geometry and shading are shared per unit type. Dynamic shadow casting is disabled. Render sync runs on the main thread and is measured separately from simulation. Whole-batch culling and no LOD; no per-soldier nodes. BENCHMARK owns renderer creation/disposal.

## FB0 — Future hit-feedback ownership

[Hit feedback](../FEEDBACK/README.md) supplies flash and scale to the shared packed transforms. Both upload paths apply the temporary pulse to the shared mesh and use the compiled height for the ground-anchored centre offset. UNIT1 applies permanent size when building the mesh.

## VIS2 — Refined soldier silhouettes

`FacetedSoldierMeshes.cs` now generates a narrow sloped top-edge bevel with an intermediate baked lightness for each shape. Circle infantry has 16 radial sides instead of 12. The diamond cavalry is about 1.9:1 in XZ silhouette, elongated along the default X-axis marching direction (about 1.51 long × 0.80 wide at the UNIT1 default of 1.25×) with its long tips at the 0.756 gameplay footprint radius. Geometry is created once per unit type using one unshaded material, with the existing faction/type MultiMesh batches, packed transforms and feedback effects unchanged. Slightly more triangles per soldier can increase GPU geometry throughput, so compare FPS at 10k–20k units.

Soldiers turn toward deliberate movement, including charges, and keep their last heading while stationary. The packed transform contains yaw and hit-pulse scale, shared by the sparse and dense upload paths. Separation and shove corrections do not change facing.

Smooth soldier motion is on by default. It blends the latest two simulation poses and adds roughly one tick of visual latency. Extra uploads between ticks are limited to about 60 Hz. Projectile poses and hit feedback still update on simulation ticks. Disable smoothing for tick-only soldier uploads.

Circle Infantry bypasses visual yaw interpolation and rotation calculations because its shared mesh is rotationally symmetric. The renderer still interpolates Circle position and applies hit-pulse scaling, flash colour and MultiMesh uploads as before. Other unit shapes retain smooth turning.

Ranged recoil applies a visual-only XZ displacement to the packed MultiMesh transform after normal pose interpolation. An active-ID feedback list marks only recoiling soldiers dirty during recovery. No changes to simulation positions or projectile origins.

Light Artillery adds one shared beveled mesh containing the concave chevron and its centered barrel. Both pieces turn and recoil together in the same instance. Its Tier 3 upgrade scales the hull by 1.25× and doubles the barrel length relative to the scaled hull; The barrel is pitched 30° upward once during shared mesh construction. `UnitOutline.ArtilleryBarrelTip` drives both the baked barrel and the real projectile muzzle; the top-down editor preview uses the horizontal projection. The separation footprint retains its original conservative full-length clearance.

## Enhanced Hexagon Siege armour

The optional **Use Enhanced Hexagon Mesh** toggle in `GAMEPLAY/UNITS/UnitVisualConfig.tres` independently controls a heavier-looking Hexagon. The normal prism cap is darkened under six raised, trimmed armour wedges and a restrained central inset. All panels are generated once in the same mesh and use existing vertex colours, instance tint and optional FX2 crack material. Circle enhancement remains independently configurable. No per-unit nodes/materials/animation, footprint changes or extra draw calls per batch are introduced; the additional geometry still increases GPU triangles per visible Hexagon. Both the runtime and unit previews use the same toggle after scene reload.

## SHADOW1 — Ground shadows

The benchmark draws optional translucent oval shadows beneath soldiers and offset rectangular shadows for walls and defense footprints. Soldier batches share one oval mesh and reuse the army renderer's live slots, dirty updates and interpolated ground positions. Recoil and hit pulses affect the soldier mesh only. Static obstacle shadows are built with the battle layout. **Display and controls → Ground shadows** is enabled by default and stops shadow drawing and soldier shadow uploads when switched off.

## SHADOW1-B — Darker, tighter, directional shadows

The shared unshaded ground-shadow material now uses **0.52 alpha instead of 0.26** (about twice the opacity). Soldier shadow ellipse sizes are **80% of their previous size**, except **Pentagon (70%)** and **Hexagon (58%)**, keeping the large units' shadows compact. Their world-space offsets are **+0.40 footprint in X** and **−0.16 footprint in Z**, casting slightly right/down at the default 45° camera view to imply sunlight from the upper-left. Static obstacle/tower shadows use the same general direction, with a centered **10% footprint-size reduction**. This is a shared material/transform/mesh-only visual change: no individual light or shadow nodes, gameplay positioning, collision, death feedback, interpolation, or shadow-toggle logic changed. Source-implemented; pending owner visual validation at normal gameplay zoom.

## VIS2-B — Stronger soldier side contrast

The shared soldier meshes now bake **25% darker side faces** and **12.5% darker bevel faces** into the unshaded vertex colors, leaving top faces and faction palette unchanged. Applies to every soldier outline, including H Breacher and artillery, without affecting sizes, collision, batching, hit feedback, or building geometry (the public beveled-rectangle helper retains the previous shade by default). Owner in-game visual validation pending.

### Unit ground aura

ArmyRenderer caches opted-in unit types once and packs their live member slots into one lazy 256-instance additive ground-plane batch during Sync. The shader animates opacity from TIME even when the army is stationary; no per-unit timers, material instances or spatial queries. Position uses GroundPose (same interpolation as the blob shadow). Flat terrain approximation may clip slopes; depth testing stays enabled. Special reserve-entry clip renderers omit the aura. Only Mobile Generator opts in by default.

Ground vehicles above size tier 1 follow the terrain triangle under their rendered position, with visual lean capped at 35 degrees. Other ground units above tier 1 use 45% of the local gradient and cap at 15 degrees. Tier 1 meshes, airborne units, level terrain and strategic icons skip the hull's slope sample. Dreadnaught mount visuals use the same tilt calculation as the hull. These visual limits are independent of movement limits, collision and projectile origins.

### Battlefield darkness

Darkness ranges from 0% (daylight) to 100% (deep night). **Camera → Darkness** in tactical battles and **Rendering → Lighting** in Benchmark adjust it live. Test Clash also exposes separate daylight, moonlight, fill and direction controls. Map darkness and detection are authored in level settings. Test Clash slider changes are session-local. `BattlefieldLighting` applies the directional light and shader globals and resets those globals on scene exit.

`DefaultBattlefieldNight.tres` sets the fallback night endpoints. Full night uses 30% of baseline sun strength, 25% of baseline fill, a cool tint and 6% of baked surface light before tinting. Test Clash, the Level Editor and generated map review share 30% day fill, 6% night fill and 172% moonlight defaults, with the same directional sun and shadow policy. The moonlight slider is relative to the fixed 350% daytime reference.

`BattlefieldSurfaceLighting.gdshaderinc` shares diffuse, ambient and satin calculations. The lit unit shader retains its 0.50/PI diffuse gain, 0.58 ambient gain and gated exponent-18 satin highlight. Trees and the matte scenery wrapper use 0.72/PI diffuse, with the original pine diffuse tint kept on its existing branch. `MoonlightTint.gdshaderinc` remains the shared moonlight contribution. Decorative props and rocks support natural finishes. Bridges retain the original matte callback and their distinct rail emission.

The [lighting audit](../../plans/Visuals/LIGHTING-AUDIT1-REPORT.md) documents material inputs, preview behavior and the reference scene for visual validation. CORE1 preserves existing color encodings pending that comparison.

### Surface finishes

The existing lit unit shader selects Satin Metal at compile time. Its diffuse gain is 0.50, ambient gain is 0.58, and satin strength is 0.36 (diffuse and satin gains are divided by PI). The highlight exponent is 18, with a 40% blend toward (0.78, 0.88, 1.0) and a 0.01 light-facing gate. It uses the original moonlight function. The baked unit, aircraft, wreck and reserve-entry paths retain their own material selection.

For natural surfaces, pass a `SurfaceFinish` to `ForestCover.TreeMaterial` or `BattlefieldLighting.CreateDecorativeSurface`. The rock material can use `SurfaceFinishBinding.ApplyNaturalSurface` directly. Bind once at construction and cache the shared material or mesh. The finishes share 0.72 diffuse gain, 0.58 ambient gain and zero specular. Their provisional albedo-scaled moonlight gains are 0.12 for Matte Foliage, 0.10 for Wood/Bark and 0.08 for Natural Stone. `Legacy` is the default and retains the original additive moonlight. Oak, birch and ground vegetation use Matte Foliage. Birch bark, broadleaf branches, non-snowy dead crowns, twigs and logs use Wood/Bark. Painted rocks and small stones use Natural Stone. Pine, the shared default trunk and existing snow variants retain Legacy, including the original pine diffuse RGB gain where applicable. The scenery change removes the fixed blue moonlight contribution for migrated surfaces. Color packing is preserved pending a renderer swatch comparison.

Keep palette pigments, baked shading and data lanes in their existing paths. The `source_color` hint handles the shader uniform or texture boundary. Mesh and MultiMesh colors enter through `COLOR` and may already be multiplied by the time the shader consumes them. Preserve their current packing while the renderer swatch comparison is pending. Keep alpha, UV masks and instance custom data out of pigment conversion. Ambient fill and reflected moonlight are separate from authored emission.

### Adaptive unit mesh LOD

Only the standard Tank opts in. Live batches swap shared mesh references while retaining their packed buffers. See [unit LOD authoring](../authoring.md#adding-a-live-unit-lod-mesh) for registration and debug instructions.

### Strategic view

In a supported battlefield, zoom out to tilt the orthographic camera smoothly to overhead. Scroll back in to restore the authored angle. The transition defaults to 42–115% of the map extent, adjusted for viewport aspect and clamped to the allowed zoom. Edit `StrategicViewSettings.tres` to tune the band or disable automatic camera tilt or icons independently. The editor's manual top-down toggle and FreeRoam keep their own behavior.

Extreme zoom swaps the live army and aircraft batches to role symbols, flattens trees and rocks, and shows faction markers for tower batches and Citadels. The army shader retains the dense-forest concealment pattern. Mine slots do not get markers. Existing terrain and crossings remain visible. Reserve entry batches retain their clipping shader and switch when their units join the live army.

Benchmark **Rendering → Strategic View** and Test Clash **DEBUG → Rendering & Effects → Strategic View** provide comparison overrides. **Force Icons** applies at overhead pitch. Use **Force 3D** at the same zoom to compare submissions. **Shift+F4** includes camera pitch, zoom, active presentation and ground icon count. Aircraft shadows, exhaust and trails are suppressed in overhead icon mode. Other combat effects and structure animation state retain their existing lifecycles.

### Strategic icon artwork and size

Strategic unit icons use a single unlit surface per batch with a dark border and optional internal markings. Icon size is measured in viewport pixels, with a configurable scale, outline thickness and limits. The optional density policy reduces ground icon size using the existing live count. See [strategic icon authoring](../authoring.md#adding-a-strategic-unit-icon) for the four reference icons and stable-ID registration.

Ground and aircraft icons refresh their transforms at up to 20 Hz by default. Tune `IconUpdatesPerSecond` in `StrategicViewSettings.tres`. The normal 3D render paths use their usual update cadence.

### Structure lighting

`TowerSatinHighlight.gdshaderinc` routes towers and walls through the same diffuse and satin functions as unit armor. The structure finish uses 0.72 diffuse gain, 0.23 satin strength and exponent 20, with the existing 0.01 facing gate and 40% cool highlight tint. Full towers and industrial walls retain their original moonlight term. Reduced armor and faction walls retain their existing matte or satin tier gates, and Minimal and Strategic keep their inexpensive paths. Steel retains its nonlinear fill where authored. Lamps, shield cores, charge cues and other true emission remain in their owning materials. Bridges use the original matte wrapper with amber rail emission. Wrecks retain the dark exposure-aware finish, and specialized building materials keep their existing providers.

### Terrain and wet finishes

Earth, trench and paint overlays already share the controller's baked exposure. Slate uses the controller's world-space light direction for baked directional detail. Slate and painted water share `battlefield_highlight_lobe` while choosing their own normals, exponents, facing weights and tint. Cliffs retain the clamped hybrid response and legacy moonlight until natural-finish visuals are accepted. Benchmark-only receivers retain their existing attenuation and shadow policy. Unit debris, splats, strategic overlays, fake shadows and VFX keep their existing specialized routes.

### AIR-LOD1 — Aircraft mesh quality infrastructure

Aircraft use the existing UnitLodPolicy, UnitVisualConfig EnableAdaptiveUnitMeshLOD and Full/Minimal hysteresis thresholds, and shared MeshOverride. AirSquadronVisuals tracks requested/effective quality per cached type batch using the canonical mesh XZ span (world units), changing only MultiMesh.Mesh on actual transitions. Strategic icons take precedence and leaving icon mode restores the active 3D tier/material. Entity Editor exposes aircraft tier choices with explicit unavailable fallback, and Shift+F4's existing CPU metrics report includes aircraft requested/effective tiers, projected size, instances and per-mesh triangle counts. UnitLodMeshes.ForAircraft shares Assets/validation with ground meshes, uses the aircraft material override and has a separate stable-ID builder registry/cache; AIR-LOD2 registers V-wing and Heavy Bomber production builders (see below). Custom and legacy airframes stay Full. No geometry, flight, shadow, exhaust or combat changes in this milestone. Owner runtime/build validation pending.

### AIR-LOD2 — Enhanced deployable airframe meshes

V-wing and Heavy Bomber share the existing AirframeMeshes builder, +Z nose, original planform, full mesh bounds and UV armor channels. LOD1 omits small decorative plates/vents; LOD2 additionally flattens convex plate bevels. Initial AIR-LOD2 source counts (superseded by AIR-LOD2B below): V-wing 570 / 438 / 268; Heavy Bomber 834 / 618 / 380 (Full/Reduced/Minimal). The aircraft cache validates actual mesh counts and complete AABB against canonical at asset creation; invalid tiers fall back. Entity Editor uses the live aircraft material override for full and lower previews. No support aircraft, repair drone/pod, exhaust, shadows, flight, projectile or crash changes. Owner should force tiers and check day/night faction appearance, engine and wingtip alignment, banking, crash poses and strategic exit; runtime/build validation pending.

### AIRFRAME-VISUALS1 / AIR-LOD2B — Six-channel palette and stricter aircraft LOD budgets

AIRFRAME-VISUALS1 / AIR-LOD2B: Enhanced deployable aircraft now reuse Tank Destroyer's six shared UV armor channels (steel, charcoal, exposed steel, primary paint, secondary paint, emissive trim). LOD0 geometry and gameplay attachment locations are unchanged; lower tiers are independently composed from the original outlines, merged parts and single-ring convex plates with 4*n-4 triangles. Source-derived triangles Full/Reduced/Minimal: V-wing 570/220/96; Heavy Bomber 834/216/108. The aircraft cache rejects tiers above half the preceding tier or with mismatched canonical AABB. Custom/legacy meshes, support actors, ground units, effects and simulation remain unchanged. Owner build, actual mesh diagnostics, visual and FPS checks pending.

### Off-screen ground batch LOD

In **Unit Mesh LOD**, enable **Reduce fully off-screen batches** for an opt-in comparison. With Automatic mesh LOD and an orthographic camera, each living ground faction/type batch whose bounds are fully outside the padded frustum uses its lowest available mesh. A wider exit margin keeps the batch stable around the edge. The option is off by default, applies live, and leaves forced LOD choices and strategic icons in control. Shift+F4 reports the number of downgraded batches and instance counts by actual mesh tier. Mixed batches spanning the view retain their zoom-based mesh. This option changes mesh selection only.
