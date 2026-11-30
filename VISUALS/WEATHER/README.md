# Battlefield weather

`BattlefieldWeather` owns one optional depth-aware camera pass per arena. Benchmark and Level Editor tactical Test controls bind to the same live instance in each arena. The tactical DEBUG header and each section can be collapsed. Expand Fog & Atmosphere to tune mist, drift and haze or disable the river contribution.

The shader reconstructs world positions from camera depth. River mist uses a filtered mask generated from the compiled water footprint when needed. The pass stays hidden when all weather effects are off. Drift pauses with the battle.

Debug changes are local to the running battle. Existing authored levels have no new weather settings.

## Cloud shadows

In Benchmark, open Rendering → Clouds. In a tactical Test, open DEBUG → Clouds. Cloud shadows default to off. Coverage, intensity, scale, edge softness, wind angle, drift speed, shape variation and seed are adjustable live. A wind angle of 0° moves toward world +X and 90° toward +Z.

The camera pass samples a shared seamless texture in reconstructed world XZ coordinates, with an optional second sample for gradual shape variation. The seed changes the sampling origin. Shadows darken opaque surfaces, including units and terrain, and fade as the battlefield approaches full night. The pass composites before typical transparent effects while cloud shadows, rain, wetness or overcast dimming are active. Transparent surfaces that do not write depth and opaque emissive materials can differ from true light attenuation. There are no per-unit queries or gameplay effects.

## Rain and presets

The tactical DEBUG panel and Benchmark Rendering section offer Clear, Partly Cloudy, Overcast, Misty, Light Rain and Heavy Rain. Manual weather edits select Custom. Reset Environment clears the temporary weather. In tactical Test it also restores the starting lighting sliders, including authored time of day.

Rain uses two screen-space streak layers in the existing pass. Intensity controls density, wind influence uses the Clouds wind direction projected into the camera view, and motion pauses with the battle. Ground wetness shades upward-facing opaque surfaces, including hills and roofs, and adds a subtle world-space sheen. Overcast presets dim the opaque battlefield and increase haze. The pass uses depth and does not model material reflections, precipitation impacts or overhead cloud meshes. Weather presets do not edit map files or battle rules.

## Starting weather tuning

Cloud shadows and fog/haze start disabled. When enabled manually, the starting cloud settings are 26% coverage, 70% intensity, 44 world-unit scale, 65% edge softness, 4.1 units/s drift, 45° wind, 31% variation and seed 42. Fog starts at 3% mist, 2.2 units/s drift and 24% haze, with river mist enabled. Clear / Reset Environment restores these values. Existing named weather presets retain their explicit overrides and inherit the shared defaults for other fields.
