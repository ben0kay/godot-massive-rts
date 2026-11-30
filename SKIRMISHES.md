# Skirmishes — Instant Action

**Design direction:** 2026-11-29. This document describes the intended player setup, not authorization to implement new gameplay.

## Identity
Standalone customizable battles using existing authored maps, opponents and shared autonomous combat. No permanent army, banked Campaign Credits, research or Conquest territory progression. Replay freely with different compositions and orders. Clash, Offense and Defense are objective templates, not separate economies. Keep fixed-roster challenges compatible; possible future Daily Challenge placement remains open.

## Player flow
Profile → Skirmishes (Instant Action) → battle type/map → briefing and difficulty/budget setup → temporary army purchase → deploy → fight → results → retry or Skirmishes. Preserve the existing three tactical catalog IDs, editor maps and launch flow.

## Difficulty and budget
Each map author sets a baseline Credit allowance and legal roster/deployment restrictions. Planned player-facing Easy / Normal / Hard choices change the temporary Blue allowance initially, not Red composition, health, damage, objectives or map data. Proposed illustrative multipliers: Easy 120%, Normal 100%, Hard 80% of the authored baseline; final values and rounding require owner approval. An optional Custom budget can follow later, subject to explicit bounds. These are player-facing adjustments, distinct from the editor Battle Rating budget estimator. Show the selected total and remaining Credits before purchase. Use existing authored unit prices and army builder; validate the same effective budget at briefing, launch and retry, with no mutation of authored resources. Fixed-roster maps retain existing fixed forces and should not display ineffective budget controls. Never carry temporary purchases into Campaign or Conquest.

## Map selection
Offer Clash, Offense and Defense; optional warfare-style tags (infantry, armored, siege, air, combined arms) can help organize the growing list. Preserve existing maps and authored level IDs. The owner intends a set of varied increasingly challenging maps, not a mandatory progression gate.

Fortress Defense is a distinct long-wave experience, not the short Defense battle template. Proposed secondary access: a clearly separated Fortress Defense entry in Skirmishes, preserving the existing Carbon economy, levels, saves and back navigation. Confirm final placement before removing current access.

## Scope and implementation
CAMPAIGN-MENU1 only reorganizes navigation and the Campaign landing page. The Skirmish difficulty/budget selector is a later focused implementation (SKIRMISH-SETUP1); inspect SkirmishArmyBudget, LevelBriefing, LevelLauncher, AutoBattlerRules and the existing editor budget estimator before editing. Keep existing save formats and simulation unchanged. See [endgoal.md](endgoal.md), [MISSIONS.md](MISSIONS.md), [CONQUEST.md](CONQUEST.md).
