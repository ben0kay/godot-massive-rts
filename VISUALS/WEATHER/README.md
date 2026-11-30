# Battlefield weather

`BattlefieldWeather` owns one optional depth-aware camera pass per arena. Benchmark and Level Editor tactical Test controls bind to the same live instance in each arena. The tactical DEBUG header and each section can be collapsed. Expand Fog & Atmosphere to tune mist, drift and haze or disable the river contribution.

The shader reconstructs world positions from camera depth. River mist uses a filtered mask generated from the compiled water footprint when needed. The pass stays hidden while fog and haze are off. Drift pauses with the battle.

Debug changes are local to the running battle. Existing authored levels have no new weather settings.
