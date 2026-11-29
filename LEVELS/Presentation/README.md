# Mission dialogue

1. In Godot, create a **MissionDialogueSequence** resource in the mission's `Dialogue/` folder.
2. Add **MissionDialogueDefinition** entries. Give each line a unique ID, speaker, text and trigger.
3. Set **Mission Dialogue Path** on the mission's LevelDefinition to the sequence's `res://` path. The in-game Level Editor also accepts the path under **Map Settings → Dialogue**. Enable **Use mission dialogue in this editor’s playtests** to preview it.
4. Leave the voice fields empty for text only. To add a mission-exclusive voice, import its clip into the mission's `Dialogue/Voice/` folder. Assign an AudioDefinition with the Voice category, OneShot mode and Positional off to **Voice Definition**. For a shared catalogue cue, set **Voice Cue Id**. A direct definition takes precedence when both are filled.

The path lets the campaign catalogue load metadata without loading all mission clips. Each eligible mission attempt loads its own sequence. Keep dynamically loaded sequences and clips in the export when using an export preset that includes only selected resources.

| Trigger | Example |
| --- | --- |
| DeploymentStarted | Display approach instructions when deployment is ready. |
| BattleStarted | Acknowledge the start of live combat. |
| BattleElapsedTime | Set **Trigger Seconds** to 30 for a line after 30 simulation seconds. |
| MissionEvent | Set **Trigger Event Id** to `artillery_destroyed` and call `PublishMissionEvent("artillery_destroyed")` from the objective owner. |
| ReinforcementsArrived | Fire when reserves first enter. Set **Trigger Event Id** to `blue` or `red` to filter by faction. |
| MissionVictory / MissionDefeat | Play after the result is confirmed, using the results overlay. |

Timed triggers use the SIM60 battle clock. Battle pause freezes mission speech and text together, including their reading hold. Simulation speed does not alter playback speed. Deployment speech continues during deployment. Retry, result transitions and leaving the scene clear outdated requests. Withdrawal clears the queue without a defeat line.
