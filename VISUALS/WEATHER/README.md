# Battlefield weather

`BattlefieldWeather` owns one optional depth-aware camera pass per arena. Benchmark and Level Editor tactical Test controls bind to the same live instance in each arena. The tactical DEBUG header and each section can be collapsed. Expand Fog & Atmosphere to tune mist, drift and haze or disable the river contribution.

The shader reconstructs world positions from camera depth. River mist uses a filtered mask generated from the compiled water footprint when needed. The pass stays hidden when fog, haze and cloud shadows are off. Drift pauses with the battle.

Debug changes are local to the running battle. Existing authored levels have no new weather settings.

## Cloud shadows

In Benchmark, open Rendering → Clouds. In a tactical Test, open DEBUG → Clouds. Cloud shadows default to off. Coverage, intensity, scale, edge softness, wind angle, drift speed, shape variation and seed are adjustable live. A wind angle of 0° moves toward world +X and 90° toward +Z.

The camera pass samples a shared seamless texture in reconstructed world XZ coordinates, with an optional second sample for gradual shape variation. The seed changes the sampling origin. Shadows darken opaque surfaces, including units and terrain, and fade as the battlefield approaches full night. The pass composites before typical transparent effects while shadows are active. Transparent surfaces that do not write depth and opaque emissive materials can differ from true light attenuation. There are no per-unit queries or gameplay effects.
