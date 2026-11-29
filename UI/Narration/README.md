# Narration display

`NarrationDisplay.tscn` hosts a mouse-transparent tactical transmission card with a single RichTextLabel. It reveals characters at presentation speed and sleeps when hidden or paused. `DefaultNarrationConfig.tres` controls the card size, reveal rate, reading hold and fades. The same card moves above the results overlay for outcome transmissions.

The mission controller opens the card from the active voice token, completes the reveal if speech ends early, and releases the token after the reading hold and fade. **Mission narration text** and **Instant text reveal** are in Options. Voice volume is independent of both settings.
