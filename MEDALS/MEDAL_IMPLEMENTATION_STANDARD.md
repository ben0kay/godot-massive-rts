# Medal implementation standard

1. Create a uniquely named folder under `MEDALS/DEFINITIONS/`.
2. Add a `MedalDefinition` resource with a permanent lowercase ID, display name, requirement text and display order. Give it an original `Medal.svg` consistent with the shared medal silhouette.
3. Set `Enabled` and `RequiresVictory`. Configure a rule below in the resource.
4. Register the definition in `DefaultMedalCatalog.tres` and verify the slot appears in Overview. Restart the session to reload the cached catalog.

| Rule | Parameters |
| --- | --- |
| `MedalThresholdRule` | `Metric`, `Direction` and `Threshold`. Counts use whole numbers, fractions range from 0 to 1, and time is in simulation seconds. Bounds are inclusive. |
| `MedalCompositionRule` | `MinimumDistinctUnitTypes` and `MinimumUnitTypeFraction`. Every qualifying type must reach the configured share of the actual force. |

Adding a definition for an existing rule only requires resource and artwork changes. For a new condition, add an isolated `MedalRule` under `MEDALS/RULES/`. Validate its parameters in `IsValid`, handle missing or inconsistent statistics in `IsMet`, and document the rule here. Extend the snapshot only for facts absent from existing statistics. Capture those facts at existing battle event boundaries and reuse existing result scans.

Verify inclusive limits, defeat gating, simultaneous awards, disabled definitions and a reset between attempts. Use a stable ID in any future code that refers to the medal.
