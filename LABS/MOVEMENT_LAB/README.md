# Movement Lab

Open **Movement Lab** from the bottom of the Level Editor or run `MovementLab.tscn` directly with F6. From the editor, **Return to Editor** restores the suspended editing session. When launched directly, **Exit Lab** closes the run.

1. Select a deployment preset or set the count, seed and per-faction spawn weights. A faction with zero total weight deploys circles.
2. Under **Movement**, choose **Direct pursuit (baseline)** or **Preferred range**. Enable combat to compare their engagement behavior.
3. **Reset** spawns a fresh paused run. **Start** applies changed settings or resumes the current run after a pause. Changes to the configuration during play apply at the next Reset or Start.
4. Use WASD or arrows to pan, wheel to zoom and Home to frame. Click a unit to see its faction, role, status and health.
5. Use the top-right readout for FPS, visible primitives, active units, elapsed simulation time, achieved ticks per wall-clock second, mean simulation CPU time and discarded catch-up ticks. At 1× the target is 60 ticks per wall-clock second. All speeds keep the same simulation step size.

The lab's own viewport hosts its camera, flat arena and controls. `LabUnits.cs` owns the standalone catalogue, state and deterministic slot-based pursuit baseline. The optional direct-damage pass reads one position snapshot and applies damage simultaneously. `LabRenderer.cs` uses batches by shape and faction. Unit contact in the baseline is a pursuit stopping distance. Crowding, physical separation, local avoidance and spatial indexing belong to later experiments. The [roadmap](../../plans/MOVEMENT-LAB-ROADMAP.md) tracks scope and validation status.

## Comparing or adding strategies

Direct pursuit is the default and advances to the edge of weapon reach. Preferred range closes farther before its first attack, then holds until the target leaves weapon reach. It does not backpedal when the target closes in, and choosing a new target clears the hold. Both strategies use the same contact pursuit with combat disabled.

For a comparison, keep the scenario, count, seed, faction weights and playback speed fixed. Run each strategy from Reset with combat enabled and compare at the same elapsed simulation time. The upper-right readout shows the strategy that is active in the current run.

Add a movement experiment by implementing the batch `LabMovement.Plan` method and registering it in `LabMovement.Options`. The lab assigns targets before planning, then applies movement and resolves damage after the batch. Plans read the same positions and write one proposal for each live unit with a target. Proposal storage is reused each tick.
