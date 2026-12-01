# LEVELS-STRUCTURE1 — Unified Level Hierarchy

Status: Planned; owner-approved target organization, implementation pending.
Read AGENTS.md and mandatory root documents, LEVELS/README.md, MISSIONS.md, SKIRMISHES.md and Campaign/MISSION_AUTHORING.md before implementation.

## Objective

Keep LEVELS/ as the root for playable levels, grouped by game mode. Campaign is one authored storyline with mixed battle types; Clash, Offense and Defense are battle types, not separate campaigns. Skirmishes are grouped by battle type for convenient browsing. Preserve all existing content and behavior.

## Target hierarchy

```text
LEVELS/
  README.md
  LEVELS_HIERARCHY.md
  Campaign/
    MISSION_AUTHORING.md
    Campaign.tres
    Missions/
      Mission001/
        Mission001.tres
        Battlefields/
          Battlefield.tscn
        Dialogue/
        Events/
        Objectives/
      Mission002/
      Mission003/
      ... Mission010/ and beyond
  Skirmishes/
    Clash/
    Offense/
    Defense/
  FortressDefense/
  Conquest/                 # when actual playable level content exists
  Shared/
    Catalog/
    Runtime/
    Presentation/
    Battlefields/           # only genuinely reusable level assets
    Events/                 # future, when implemented
    Objectives/             # future, when implemented
```

Illustrative filenames and directories: create only folders with actual content. Numbered mission folders follow the existing authored progression, not battle type or legacy numeric ID. Do not create ten empty missions or invent new mission content. Keep dialogue, events and objectives mission-owned and independent of the replaceable battlefield. This hierarchy supersedes the type-separated campaign folder example in MISSION_AUTHORING.md; update that guide during implementation. Keep battle mechanics in GAMEPLAY, reusable map components in WORLD, UI in UI, visuals in VISUALS and services in SYSTEMS. Do not move Conquest's existing strategic gameplay code just to populate LEVELS/Conquest.

## Phase A — Audit and migration mapping

Inspect the live tree, DefaultCampaignCatalog, campaign definitions, LevelDefinition, mission ordering/tree, launch paths, progression keys, editor save/open/register flows, dynamic resource loading and exports. Record each authored level's old path, target path, mode, battle type, order and stable identity. Current known legacy sources include AutoBattler/Campaign001.tres (Clash), Campaign/Offense and Campaign/Defense, standalone Offense, and Skirmishes/Clash and Defense. AutoBattler also contains shared battle runtime code: do not blindly move the whole folder into Campaign. Verify actual registrations, unregistered authored content and shared references. Resolve numbering collisions without changing identity or silently discarding maps. Preserve existing authored order; ask owner if ambiguous.

## Phase B — Consolidate authored content

Move campaign assets into Campaign/Missions/MissionNNN. Expose one unified ordered campaign catalogue/view with explicit battle type metadata; reuse existing mixed-type aggregation if suitable. Do not require one new physical catalogue resource if existing legacy registrations are needed for compatibility. Keep stable legacy campaign/level ID pairs or explicit lossless compatibility mapping; folder names and display numbers are not save keys. Preserve unlocks, prerequisites, medals, first-clear rewards, roster, Credits and research. Avoid duplicate catalogue entries and reward eligibility. Preserve skirmish categories, budgets and fixed rosters. Move standalone Offense assets according to actual usage; keep Fortress Defense distinct.

## Phase C — Shared infrastructure and references

Move genuinely shared level infrastructure under Shared where appropriate after dependency audit; leave mechanics with their owning feature. Preserve Godot resource UIDs and .uid sidecars; update res:// paths, ext_resource references, C# constants, project/export configuration, dynamic string paths, inherited scenes, previews and documentation links. Inspect adjacent same-name resource lookup and scene root Level Settings references before separating battlefield and mission resource paths; adapt existing lookup explicitly or retain compatible layout until modular milestone. No broad runtime rewrite or new gameplay features.

## Phase D — Authoring workflow

Update Level Editor to save/open/register Campaign missions in the unified folder regardless of battle type; Skirmishes continue using type-specific folders. Preserve existing mission content when editing a battlefield. Ensure editor playtests, retry, results and return navigation still use the correct mode and identity. Update LEVELS/README.md, Campaign/MISSION_AUTHORING.md and relevant editor/roadmap links. Retire legacy directories only when no required files or references remain.

## Acceptance and constraints

- Every existing authored mission and skirmish remains available exactly once in its intended player-facing list; preserve ordering and battle rules.
- Existing profiles retain progression and rewards; no reset, duplicate reward or cross-mode contamination.
- All moved scenes, resources, dialogue/voice, previews and export references resolve.
- New campaign maps save into unified Missions regardless of battle type; new skirmishes save into the correct category.
- Fortress Defense and Conquest retain current behavior; Benchmark remains independently runnable.
- No terrain, unit, balance, UI cosmetic or performance changes. No new per-frame work.
- Follow minimal validation: focused diff/reference audit, one practical C# build if code changed; owner performs gameplay/editor acceptance. Report unverified checks and any migration blockers. Append devlog for source implementation and push one focused commit to main.

This is a prerequisite organizational milestone for MISSION-MODULAR1 and MISSION-SWAP1, not authorization to implement those later systems. Do not delete legacy content to achieve a tidy tree.

The retained Campaign Clash, Skirmish Clash, Skirmish Offense and Fortress Defense assets are their respective Level001 entries. Campaign and Skirmish Defense currently have no authored maps.
