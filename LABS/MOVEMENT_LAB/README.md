# Movement Lab

Open **Movement Lab** from the bottom of the Level Editor or run `MovementLab.tscn` directly with F6. From the editor, **Return to Editor** restores the suspended editing session. When launched directly, **Exit Lab** closes the run.

1. Select a deployment preset or set the count, seed and per-faction spawn weights. A faction with zero total weight deploys circles.
2. Under **Movement**, choose **Direct pursuit (baseline)** or **Preferred range**. Enable combat to compare their engagement behavior.
3. **Reset** spawns a fresh paused run. **Start** applies changed settings or resumes the current run after a pause. Changes to the configuration during play apply at the next Reset or Start.
4. Use WASD or arrows to pan, wheel to zoom and Home to frame. Click a unit to see its faction, role, status and health.
5. Use the top-right readout for FPS, visible primitives, active units, elapsed simulation time, achieved ticks per wall-clock second, mean simulation CPU time and discarded catch-up ticks. At 1× the target is 60 ticks per wall-clock second. All speeds keep the same simulation step size.

The lab's own viewport hosts its camera, flat arena and controls. `LabUnits.cs` owns the standalone catalogue, state and deterministic slot-based pursuit baseline. The optional direct-damage pass reads one position snapshot and applies damage simultaneously. `LabRenderer.cs` uses batches by shape and faction. Unit contact in the baseline is a pursuit stopping distance. The optional physical solver uses a lab-owned grid and handles moving and stationary units alike. Local avoidance is a later experiment. The [roadmap](../../plans/MOVEMENT-LAB-ROADMAP.md) tracks scope and validation status.

## Comparing or adding strategies

Direct pursuit is the default and advances to the edge of weapon reach. Preferred range closes farther before its first attack, then holds until the target leaves weapon reach. It does not backpedal when the target closes in, and choosing a new target clears the hold. Both strategies use the same contact pursuit with combat disabled.

For a comparison, keep the scenario, count, seed, faction weights and playback speed fixed. Run each strategy from Reset with combat enabled and compare at the same elapsed simulation time. The upper-right readout shows the strategy that is active in the current run.

Add a movement experiment by implementing the batch `LabMovement.Plan` method and registering it in `LabMovement.Options`. The lab assigns targets before planning, then applies movement and resolves damage after the batch. Plans read the same positions and write one proposal for each live unit with a target. Proposal storage is reused each tick.

## Separation and Shift+F6 captures

**Physical separation** starts off and applies at Reset or when Start respawns with changed settings. The solver uses two footprint-aware passes per SIM60 tick, up to 64 candidate checks per source unit per pass, 0.8 push strength and a 0.30 world-unit correction cap per unit per tick. Displacement accounts for weight and push resistance. Both factions participate. At very high density some pairs can go unexamined when the candidate budget is reached.

For an on/off comparison, select **Dense mixed formations**, turn off combat, set 100 units, and keep the seed and playback speed fixed. Reset, arm the capture with **Shift+F6** (or **Record**), and press Start. Press Shift+F6 again at the chosen simulated time to copy the report. Repeat with separation enabled, then try the same comparison with 1,000 or 5,000 units. Test an infantry-heavy or vehicle-heavy mix by changing the spawn weights for each faction. Use Preferred range with combat enabled to see how overlap correction affects units already holding an attack position.

Pause, Reset, end of battle, or a playback speed change also finishes an active capture. The report includes matching run settings, elapsed simulation ticks, achieved tick rate, skipped ticks, frame timing and tick CPU. With the solver on it also includes separation CPU, overlap observations across both correction passes, penetration and budget hits. The off path does not run a collision scan, so its overlap comparison is visual. Overlap observations count pairs encountered in each pass, including pairs seen again in a later pass.
