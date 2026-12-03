# Movement Lab

Open **Movement Lab** from the bottom of the Level Editor or run `MovementLab.tscn` directly with F6. From the editor, **Return to Editor** restores the suspended editing session. When launched directly, **Exit Lab** closes the run.

1. Select a deployment preset or set the count, seed and per-faction spawn weights. A faction with zero total weight deploys circles.
2. **Reset** spawns a fresh paused run. **Start** applies changed settings or resumes the current run after a pause. Changes to the configuration during play apply at the next Reset or Start.
3. Use WASD or arrows to pan, wheel to zoom and Home to frame. Click a unit to see its faction, role, status and health.
4. Use the top-right readout for FPS, visible primitives, active units, elapsed simulation time, achieved ticks per wall-clock second, mean simulation CPU time and discarded catch-up ticks. At 1× the target is 60 ticks per wall-clock second. All speeds keep the same simulation step size.

The lab's own viewport hosts its camera, flat arena and controls. `LabUnits.cs` owns the standalone catalogue, state and deterministic slot-based pursuit baseline. The optional direct-damage pass reads one position snapshot and applies damage simultaneously. `LabRenderer.cs` uses batches by shape and faction. Unit contact in the baseline is a pursuit stopping distance. Crowding, physical separation, local avoidance and spatial indexing belong to later experiments. The [roadmap](../../plans/MOVEMENT-LAB-ROADMAP.md) tracks scope and validation status.
