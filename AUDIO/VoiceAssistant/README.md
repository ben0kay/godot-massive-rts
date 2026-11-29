# Voice Assistant

Use a flat OneShot AudioDefinition with the Voice category. Register shared cues in the default catalogue and store their clips and definitions under this feature. Place mission-exclusive clips with the owning level.

A request returns a unique token. The scheduler plays one recording at a time, preserves FIFO order at equal priority and lets higher priority preempt an interruptible transmission. The default waiting queue holds four entries. Expiration applies while waiting, and a scene can cancel its active and pending entries together. Lifecycle notifications carry the token and the Started, Finished, Interrupted, Cancelled or Rejected outcome.

For mission lines, the active token stays reserved through typing, speech, reading hold and fade-out. An emergency clip without text clears the interrupted narration. A line configured to resume requeues from the beginning with a new token.
