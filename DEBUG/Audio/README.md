# Audio diagnostics

Open `DEBUG/Audio/AudioTester.tscn` in Godot .NET and press **F6** in a debug build. The scene generates its test tones in memory. It does not modify any campaign mission.

- Play flat and left/right world sounds. Use **Stress world budget and preempt** to see the accepted count and whether the higher-priority cue replaced a lower-priority slot.
- Start the ambience bed, queue ordinary voices, then interrupt with the emergency voice. Listen for the mix to duck during speech and recover after it.
- Start deployment to see missing-clip text fallback. Start battle, advance the clock, publish the named event and release Blue reserves to exercise the sample triggers.
- Pause while the named event's transmission plays, resume, and try victory, defeat, cancel and retry. Restart deployment between outcome checks.

`SampleMissionDialogue.tres` is an Inspector example covering every trigger.
