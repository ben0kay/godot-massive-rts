# Battlefield weather

`BattlefieldWeather` owns the optional depth-aware atmosphere pass and independent transient lightning subsystem per arena. Benchmark, Test Clash and generated map review bind the same shared controls to a weather instance for each view. The tactical DEBUG header and each section can be collapsed. Expand Fog & Atmosphere to tune mist, drift and haze or disable the river contribution.

The shader reconstructs world positions from camera depth. River mist uses a filtered mask generated from the compiled water footprint when needed. The pass stays hidden when all weather effects are off. Drift pauses with the battle.

Debug changes are local to the active battle or map review. Back and Finalize release the review camera and its weather effects. Existing authored levels have no new weather settings.

## Cloud shadows

In Benchmark, open Rendering → Clouds. In a tactical Test, open DEBUG → Clouds. Cloud shadows default to off. Coverage, intensity, scale, edge softness, wind angle, drift speed, shape variation and seed are adjustable live. A wind angle of 0° moves toward world +X and 90° toward +Z.

The camera pass samples a shared seamless texture in reconstructed world XZ coordinates, with an optional second sample for gradual shape variation. The seed changes the sampling origin. Shadows darken opaque surfaces, including units and terrain, and fade as the battlefield approaches full night. Forest floor, marsh and road overlays draw before the weather pass in every preset. Water, ground vegetation and rocks use opaque surfaces and already draw before it. The pass composites before typical transparent effects while cloud shadows, rain, wetness or overcast dimming are active. Transparent surfaces that do not write depth and opaque emissive materials can differ from true light attenuation. There are no per-unit queries or gameplay effects.

## Rain and presets

The tactical DEBUG panel and Benchmark Rendering section offer Clear, Partly Cloudy, Overcast, Misty, Light Rain and Heavy Rain. Manual weather edits select Custom. Reset Environment clears the temporary weather. In Test Clash and generated map review it also restores the starting lighting sliders, including authored time of day.

Rain uses two screen-space streak layers in the existing pass. Intensity controls density, wind influence uses the Clouds wind direction projected into the camera view, and motion pauses with the battle. Ground wetness shades upward-facing opaque surfaces, including hills and roofs, and adds a subtle world-space sheen. Overcast presets dim the opaque battlefield and increase haze. The pass uses depth and does not model material reflections, precipitation impacts or overhead cloud meshes. Weather presets do not edit map files or battle rules.

## Starting weather tuning

Cloud shadows and fog/haze start disabled. When enabled manually, the starting cloud settings are 26% coverage, 70% intensity, 44 world-unit scale, 65% edge softness, 4.1 units/s drift, 45° wind, 31% variation and seed 42. Fog starts at 3% mist, 2.2 units/s drift and 24% haze, with river mist enabled. Clear / Reset Environment restores these values. Existing named weather presets retain their explicit overrides and inherit the shared defaults for other fields.

## WEATHER6 — Lightning & Storms

In tactical Test, expand DEBUG → Lightning & Storms; in Benchmark, expand Rendering → Lightning & Storms. Lightning starts disabled and requires neither rain nor cloud shadows nor overhead clouds. Enable it to schedule random world-space strikes (5–13 seconds by default), or use the manual random/near-camera buttons. Minimum and maximum intervals are sorted when scheduling. Entire Map uses the current battlefield boundary; Near Camera and Mixed are alternatives.

One strike is active at a time. Its endpoint samples current terrain once. A reusable depth-tested crossed-ribbon mesh has a bright core, blue halo and optional branches; geometry is rebuilt only on strike. A separate depth/screen-aware additive camera pass runs only during the flash, with local XZ falloff over opaque scene surfaces and weaker distance-attenuated atmospheric brightening. This is an approximation, not true shadow-casting illumination or material reflection; transparent effects can differ. Daylight attenuates illumination. Default radius 65 units, brightness 75%, atmosphere 12%, duration .35 s, height 90 units. Reduce atmospheric flash removes the broad flash. Manual strikes are rate limited. Existing weather presets do not enable lightning; Clear / Reset Environment disables it and restores defaults.

Periodic strikes pause with the battle; a current/manual flash finishes decaying while paused to avoid a bright frozen frame. Battle reset clears the active effect, retaining debug settings. Camera-owned meshes are released with the scene. No per-unit queries, real lights, gameplay damage, thunder audio or persisted map settings. Owner visual and FPS validation pending.
