# Shared audio

`GameAudio` is the persistent autoload. `AudioBuses.tres` sends Music, Ambience, WorldSFX, UI and CompanionVoice to Master. Options saves all six levels. During speech, the mixer adds temporary offsets to the current user levels. The default offsets are −8 dB Music, −5 dB WorldSFX and −3 dB Ambience. Tune these and the attack/release durations in `DefaultAudioConfig.tres`.

| File | Purpose |
| --- | --- |
| `AudioManager.cs` | Registers cues, pools flat and positional players, tracks emitters and mixes buses. |
| `AudioDefinition.cs` | Configures an individual cue's stream, priority, limits, positioning and emitter behaviour. |
| `DefaultAudioCatalog.tres` | Registers shared cues on startup. The initial catalogue is empty. |
| `DefaultAudioConfig.tres` | Playback and emitter budgets, culling switches and ducking. |
| `VoiceAssistant/VoiceAssistant.cs` | One spoken channel and a priority queue shared with mission dialogue. |

Create an **AudioDefinition**, assign a stable ID and optionally assign an imported WAV, OGG or MP3. Add shared definitions to the catalogue, or register them explicitly through `RegisterSound`. The normal playback methods return whether they accepted a request. Missing streams and unknown IDs are safe to request.

| Method | Use |
| --- | --- |
| `Play(id)` | Flat one-shot. |
| `PlayAt(id, position, source)` | World one-shot at coordinates, with an optional numeric source ID for cooldowns. |
| `StartEmitter(id, position, source)` | Persistent loop or intermittent cue. Use `MoveEmitter` to update a location and `StopEmitter` for fade-out. |
| `Voice.Say(id)` | Queue a non-positional CompanionVoice cue. |

Pass the battle or scene as the optional owner for scene-owned playback. One-shots and emitters otherwise belong to the current scene. Larger armies should submit representative presentation events. Positional requests have a per-render-frame work cap. Enable **Merge Nearby Shots** to sample one request per cue and 24-world-unit cell per frame. The listener uses the active root viewport camera and follows its ground focus in isometric mode. Positional audio in secondary viewports requires its own listener and player ownership integration.

See the [mission authoring guide](../LEVELS/Presentation/README.md) and [audio diagnostics](../DEBUG/Audio/README.md).
