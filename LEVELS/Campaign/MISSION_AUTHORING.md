# Mission Authoring and Creation Standard

Status: Proposed architecture; existing capabilities identified below. This guide does not authorize implementation or relocation of existing content.

Read root AGENTS.md, README.md, CodePreferences.md, endgoal.md and MISSIONS.md before creating or changing missions. See LEVELS/Presentation/README.md for existing dialogue authoring.

## 1. Mission creation index

Every mission should account for:

1. Stable campaign/mission identity, title, order, prerequisites and briefing.
2. Battlefield reference, terrain, scenery, deployment areas, starting forces and reinforcements.
3. Deployment allowances, eligible roster and scenario-provided assets.
4. Victory/failure conditions and optional objectives.
5. Rewards and progression.
6. Dialogue sequence, speakers, text, optional voice and presentation.
7. Event triggers, named battlefield bindings and scripted actions.
8. Compatibility validation, retry/reset behavior and editor playtest.

Record non-applicable items explicitly. Do not invent unsupported gameplay APIs or balance values.

## 2. Ownership and folder structure

LEVELS/Campaign/ is the proposed long-term home of campaign content. Current Clash missions remain registered in LEVELS/AutoBattler/Campaign001.tres (Level001, 002, 003, 008, 009, 010); Defense and Offense campaign catalogues are under LEVELS/Campaign/Defense and Offense. Do not confuse standalone Skirmishes or Fortress Defense with campaign missions.

Proposed example (create only folders containing actual files):

```text
LEVELS/Campaign/
  MISSION_AUTHORING.md
  Clash/
    Level001/
      Level001.tres
      Battlefields/
        Plains.tscn
        RiverValley.tscn
      Dialogue/
        Transmissions.tres
        Voice/
      Events/
        MissionEvents.tres
        Objectives.tres
```

Keep mission identity and content independent of physical battlefield. Retain existing LevelDefinition and catalog infrastructure where practical; do not introduce a competing progression store. Preserve campaign/level ID pairs, existing saves and resource references. A future folder migration is a separate approved task.

## 3. Mission definition

The mission owns stable identity, title, narrative briefing, progression order, prerequisites, deployment policy, rewards, objectives and references to dialogue/events and the selected battlefield. Use existing typed resources and implemented fields; consult MISSIONS.md for planned fields. Preserve permanent roster ownership and first-clear reward semantics; never treat a battlefield replacement as a new mission completion identity.

## 4. Battlefield

The battlefield owns physical terrain, scenery, camera setup, legal deployment regions, placed units/structures, and map-specific reinforcement staging and named bindings. Generate or paint a replacement using the existing Level Editor. Save it separately and assign its scene to the existing mission. Recompute map-specific preview/metadata as needed. Do not overwrite mission content when saving generated terrain. Preserve authored enemy composition and objective suitability or explicitly rebalance them. No automatic runtime procedural randomization is implied.

## 5. Dialogue and presentation

Existing MissionDialogueSequence, MissionDialogueDefinition, MissionDialoguePath, NarrationDisplay and shared audio already support typewriter transmissions and optional voice. Reuse them. Existing LevelDefinition has separate ScenePath and MissionDialoguePath, but the battle runtime currently reads dialogue from map level settings; audit launch and editor save/playtest paths and make mission metadata authoritative, with a safe legacy fallback. Load only the selected sequence/voice resources at attempt time.

Each line needs a stable unique ID, speaker, text, trigger, optional voice definition/cue, and supported presentation settings. Keep dialogue in mission-owned Dialogue/; avoid embedding narrative text in terrain scenes. Use neutral location wording or semantic marker names when portability matters. Preserve current pause, simulation-clock, queue, retry and result semantics. Future presentation improvements may include top-right placement verification, priority, typing speed, hold duration, preview and skip controls; inspect existing support before adding fields.

## 6. Events and battlefield bindings

Existing triggers: DeploymentStarted, BattleStarted, BattleElapsedTime, MissionEvent, ReinforcementsArrived, MissionVictory, MissionDefeat. Existing PublishMissionEvent(string id) provides a named event hook. New triggers are proposed, not implemented by this document.

Prefer semantic event IDs over coordinates or node paths. Example: mission listens for forward_position_reached; battlefield supplies a named region forward_position; shared evaluator publishes the event when the authored Blue entry condition is met. A replacement map may locate the region anywhere suitable. Named structure/formation targets work similarly (enemy_artillery, reserve_group). Use stable IDs rather than runtime soldier indices.

Potential additional conditions: first selection/order, friendly casualty, army strength threshold, named region entry, named structure/group destruction. Define faction, threshold, once/repeat behavior and timing explicitly. Keep objective evaluation authoritative and independent of dialogue playback. Scripted actions must be typed, bounded and deterministic where gameplay-affecting; no arbitrary code execution from resources. Reuse existing simulation events, aggregate counters and spatial queries; no per-soldier nodes or full-army scans every frame.

## 7. Objectives and rewards

Reuse existing Clash, Offense and Defense rules until custom objective support is approved. For custom objectives specify required named bindings, success/failure conditions, combination rules and result priority. A missing required objective binding must block activation rather than silently grant victory or hang the mission. Optional dialogue bindings may warn and skip only when explicitly authored optional. Keep reward transactions and completion in existing campaign progression; editor previews must not grant normal rewards.

## 8. Battlefield swap and validation

Proposed editor workflow: select existing mission, generate/open replacement battlefield, save as a separate scene, inspect compatibility, assign scene reference, preview mission and commit selection. Preserve dialogue, events, rewards, progression and deployment policy. Validate scene existence, battle type, deployment areas, enemy forces, required structures/regions/formations, unique binding IDs, relevant reachability and dialogue/event references. Reject missing required bindings; warn on optional ones. A failed swap leaves the previous mission assignment intact. Existing missions without new metadata must remain playable.

## 9. Mission Content Editor (future)

Extend existing Game Editor with General, Battlefield, Dialogue, Events and Objectives views. Provide dialogue sequence editing, trigger selection, voice selection and preview, marker binding status, compatibility report and explicit battlefield replacement. Reuse shared SciFi UI components and existing Level Editor; avoid a parallel map editor. Keep authoring and unrestricted playtests distinct from normal campaign launch.

## 10. Proposed milestones

- MISSION-MODULAR1: Audit existing mission metadata, launch and save paths; establish mission-owned dialogue and independent battlefield references with legacy compatibility.
- MISSION-SWAP1: Editor replacement workflow, preserve metadata, basic compatibility checks and rollback on failure.
- MISSION-TRIGGERS1: Shared attempt-local event evaluation and supported portable triggers.
- MISSION-MARKERS1: Named regions, structures and formation bindings in existing map authoring.
- MISSION-VALIDATION1: Expanded binding/objective compatibility checks and diagnostics.
- MISSION-EDITOR1: Mission content editor, reuse existing resources and previews.
- MISSION-PRESENTATION1: Refine existing typewriter UI and supported controls.

Coordinate with root MISSIONS.md milestones (especially MISSIONS4, 5 and 7); avoid duplicate systems. Each stage requires separate authorization. Keep optional event collection dormant when unused and use existing feature configuration conventions. Clear attempt-local state on retry, withdrawal and scene exit.

## 11. Acceptance and AI handoff

For an initial vertical slice, use one existing mission with two compatible battlefield scenes and the same dialogue resource. Verify unchanged campaign ID, briefing, progression and rewards; dialogue fires once per authored trigger on each map; retries reset state; missing required marker is rejected; editor previews do not award progression. Preserve other modes. Follow minimal validation policy: focused source review and one practical build for C# changes; owner performs gameplay/visual acceptance. Update relevant documentation and append devlog only for implemented source changes.
