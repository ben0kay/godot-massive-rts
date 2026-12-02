# Lessons Learned

A living reference for future AI agents and developers working on Massive RTS. Record significant regressions, their confirmed cause, the fix, and the practical lesson that prevents recurrence. Keep entries concise, link the relevant commits, and distinguish source review from actual runtime validation. This is a reference alongside AGENTS.md, not a replacement for the project's coding or minimal validation policy.

## 2026-12-02 — UNIT-PALETTE1: Level Editor initialization order

**Introduced by:** [90fb800 — UNIT-PALETTE1](https://github.com/ben0kay/godot-massive-rts/commit/90fb80050898a2e3dfca8b0a67ecb3d0f8c89351) (AI implementation).
**Resolved in source by:** [94c8bb0 — Defer Level Editor palette setup until a map assigns its mode](https://github.com/ben0kay/godot-massive-rts/commit/94c8bb012530a55b18ecaedecc1245fc72095540) (Codex).

### Symptoms

- Opening an existing level such as Level001 displayed the battlefield behind the level picker instead of completing the editor transition.
- Finalizing a procedurally generated level could throw a null-reference exception.
- Both workflows shared the same editor startup failure; the problem was not necessarily in map generation or saving.

### Root cause

UNIT-PALETTE1 called `unitFilter.Refresh(choice => choice.Domain != UnitDomain.Air || AutoBattlerRules.SupportsAircraft(mode.CampaignId))` and `ShowPalettePage(0)` during `BuildPlacementPalette()` in `UI/Editor/LevelEditor.PlacementPalette.cs`.

The interface is built before any map is opened. `OpenMap()` in `UI/Editor/LevelEditor.cs` assigns `mode = adapter` later. The early filter dereferenced an unassigned mode; the early page selection also reaches mode-dependent helpers such as `RefreshFactionPicker()`. This could interrupt UI initialization and leave a partially constructed editor.

### Resolution

Codex removed both premature calls from `BuildPlacementPalette()`. That method builds controls, cards and page references without applying map-specific settings. The existing `SetPlacementPaletteMode()` path, invoked by the editor's tools setup after `OpenMap()` assigns the mode, handles eligibility filtering and initial page selection. No new deployment permissions or gameplay changes were necessary.

### Lessons for future AI changes

- Trace the whole initialization lifecycle and all callers before adding mode-, map-, profile- or scene-dependent UI logic. Distinguish construction from binding initialized state.
- Review callbacks and helper methods transitively: a harmless-looking page switch, refresh, or event subscription can access an uninitialized dependency. A populated catalogue does not imply an active map or campaign mode.
- Prefer the existing post-initialization hook over duplicating setup inside constructors or UI builders. Do not hide the problem with a guessed default mode or broad exception swallowing.
- For shared editor changes, inspect both existing-level opening and procedural Finalize, including how the picker is dismissed. Also consider switching maps/modes and whether signals fire during construction.
- Follow minimal validation: review initialization order and definite assignment, run a basic C# build where available, and smoke-test the affected entry paths if practical. Compilation alone cannot detect this lifecycle bug. If Godot is unavailable, explicitly report which runtime checks remain for the owner; do not equate source completion with runtime acceptance.

**Validation status:** Codex reviewed the source fix. Godot .NET editor runtime confirmation was not performed by Codex; opening Level001 and procedural Finalize remain owner checks at the time of this entry.
