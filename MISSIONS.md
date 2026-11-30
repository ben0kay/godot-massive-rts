# Campaign — Authored Missions and Persistent Army Roadmap

**Repository:** ben0kay/godot-massive-rts · **Branch:** main  
**Design date:** 2026-11-29  
**Status:** Design approved in principle; persistent roster, recruitment, Headquarters and Clash deployment are source implemented in the older AutoBattler foundation. MISSIONS1 is source implemented and awaiting owner validation. Sequential unlocks, rewards and research are planned. This document does not authorize implementation of any milestone.

## 1. Identity and boundaries

Campaign is a fixed, loosely story-driven series of authored tactical battles in which the player builds one permanent Blue military force. **Campaign** is the game mode; **missions** are the individual operations within it, not a separate mode. Retain the filename MISSIONS.md and existing internal IDs/milestone names for compatibility. Begin with basic infantry and small engagements; expand into much larger combined-arms battles, sieges and defenses as the player recruits soldiers and invests in technology. The player chooses between quantity, quality, specialized equipment and saving for later.

| Mode | Economy and army | Progression |
| --- | --- | --- |
| Campaign | One persistent Credit balance, permanently owned army and researched technology. Restore all owned soldiers after battle. | One ordered storyline mixing Clash, Offense, Defense and custom objectives, with authored per-mission deployment limits. |
| Skirmishes / Instant Action | Each preset battlefield has its own authored baseline Credit budget; planned difficulty choices modify the temporary Blue allowance. Purchase a temporary army using the existing Skirmish purchase system and base unit stats. | Standalone scenarios; no Missions unlocks, banked Credits, owned troops or research carry over. |
| Conquest | Independent strategic economy, territory control, armies, infrastructure, research when implemented and persistent battle consequences. | Turn-based territorial war with auto-resolve or tactical encounters. |
| Fortress Defense | Separate in-match Carbon economy, workers, production and progressive waves. | Dedicated base-defense experience. |

The owner is considering removing fixed-roster scenarios from ordinary Skirmishes and placing them in a separate Daily Challenge mode. This is a **possible future change**, not an instruction to remove existing fixed-roster support, create Daily Challenge, or change Skirmish saves or gameplay now.

## 2. Settled Campaign rules

- One profile-local Campaign army and bank of Credits across every mission. No fresh level-specific spending currency or reset of purchased research between levels. A mission's deployment allowance limits the force committed, not permanent ownership or Credits.
- Permanent ownership: once a unit is purchased, it remains available for subsequent missions. Casualties, damaged health, battle expenditure of temporary abilities, defeat, retry and withdrawal do not remove owned units or charge replenishment fees. Battle-only spawned or granted assets do not become permanent recruits unless an explicit one-time campaign grant is authored and implemented.
- The same Credits pay for permanent recruits and research, including new unit unlocks, improvements to existing units and ability unlocks/upgrades. Unspent Credits carry forward without expiry. No second research currency.
- Permanent army ownership and mission deployment are separate. Many missions should have an author-defined deployment limit tailored to the enemy faction, force composition, objective, terrain and intended difficulty. The player chooses an eligible subset of owned units within that limit; unrestricted missions may still permit the whole army. No global ownership cap is introduced. Legal deployment areas, footprints and simulation capacity still apply; never silently truncate a force.
- The normal player prepares and paints formations, then uses existing autonomous tactical combat and supported opening orders/abilities. The owner additionally wants optional in-battle selection and tactical group commands in Missions (see Sections 7.2–7.3), reusing Fortress Defense controls where practical. Units still fight autonomously when not explicitly ordered; no requirement for intensive individual-unit micromanagement.
- The owner authors maps, Red formations and reserves, terrain, defenses, objectives and Blue deployment areas. Do not automatically overwrite, generate or rebalance existing authored maps.
- Retain stable profile, campaign, level, unit and research identities. Skirmishes, Conquest, Fortress Defense and Benchmark remain isolated.

### Permanent roster and mission deployment allowances — owner direction

The permanent roster can grow continually across the Campaign, even when the next operation calls for a much smaller force. Recruitment spends banked Credits once to add units permanently. Selecting, placing, reserving or fighting with those units does not spend Credits again. Units not committed remain in the permanent roster; deployed casualties are restored after the mission under the existing permanent-ownership policy.

Limited operations are a regular part of the Campaign, not exceptional side missions. Choose each mission's deployment mode and eligibility restrictions in relation to the authored enemy faction(s), composition, objectives and intended challenge, not the player's current roster or an automatic enemy-scaling formula.

#### Deployment mode — owner direction

| Mode | Authoring and player behavior |
| --- | --- |
| Unrestricted Owned Army | Any number of eligible owned troops within legal deployment space and actual simulation capacity. No additional count or rating limit. |
| Limited Unit Count | Author a maximum committed troop count. Choose any eligible owned combination within that count. |
| Limited Battle Rating | Author a maximum total Battle Rating. Sum the committed units' ratings using the shared catalogue rating source; this is a strength allowance, not a Credit budget or purchase. Proposed first pass uses authored base Battle Ratings consistently in the UI and validation; effective research-adjusted ratings are a later explicit policy. |
| Specific Roster | Author unit IDs and quantities for a curated operation. Proposed initial semantics: a mission-provided temporary roster, with the author explicitly choosing whether it must all be deployed or may be deployed as a subset; do not require ownership, debit Credits, grant permanent units or overwrite the player's roster. If an owned-only composition is desired, use eligibility and a cap or a later explicit owned-roster variant; do not conflate the two. |

Mode is a mission-local authoring choice, independent of objective type. All four modes are planned; implementation can be staged. Exact caps, roster quantities and fixed-roster subset policy remain author decisions.

#### Unit eligibility and exclusions — independent of deployment mode

- Allow-only list of stable unit IDs (reuse the existing AllowedBlueUnitIds contract where compatible); an empty/disabled whitelist means all otherwise eligible units. Optional per-unit exclusions use stable IDs, never display names.
- Exclude one or more unit categories by tag, e.g. Tank, Aircraft, Artillery, Cavalry, Support, Infantry. Introduce a shared authored multi-tag vocabulary for the unit catalogue (including aircraft) and Entity Editor before tag filters become functional. A unit may carry several tags. Use stable normalized identifiers and validate unknown/duplicate tags; do not infer tags from names, roles, shapes, tier or weapon type. Final vocabulary and assignments are a separate authoring decision. Existing units must not be silently misclassified.
- Exclude selected exact tiers (including fractional tiers) or an explicit inclusive tier range / minimum tier threshold. For example, exclude Tier 3, 4 and 5 exactly, or exclude Tier 3 and above including 3.5 and higher. Keep those two meanings distinct in the editor. Read existing SizeTier rather than deriving it from visuals or tags.
- Combine eligibility filters with any mode: intersect allow-only requirements with eligible roster, then remove every unit matching any exclusion (ID, any excluded tag, tier or range). Exclusions win. No exclusion means unchanged eligibility. Unrestricted refers to amount, not permission to ignore filters. Validate specific provided rosters against exclusions at authoring; report contradictory or impossible configurations instead of silently changing the authored roster. Filters affect the player's committed force, not authored enemies or separate protected scenario assets.
- Example: maximum 500 troops, exclude Tank and Artillery tags; or unrestricted count, exclude Tier 3 and above; or 10,000 Battle Rating, allow only infantry and support units. These numbers are illustrative.

#### Authoring and enforcement contract

Level Editor Map Settings / Campaign Deployment Rules should show the mode selector, relevant count/rating or roster controls and independent exclusions/allow-only controls. Display a readable summary and eligible unit preview; preserve authored settings on save/load/duplicate. Inspect existing AutoBattlerRules (BlueUnitLimit, AllowedBlueUnitIds and SkirmishMode) and the shared deployment paths. Do not repurpose Skirmish settings or interpret a legacy default BlueUnitLimit as a new Campaign cap without explicit mode metadata.

Show the rule summary in Headquarters, mission briefing and deployment: owned/eligible/committed counts, applicable remaining allowance, and clear disabled reasons for excluded units. Validate ground placement, aircraft, reserves, rectangle/brush, erase, restore/retry and final launch using one common policy. Count all committed player troops (including owned aircraft and reserves) against the same applicable limit; do not let separate tools bypass it. Mission-provided assets and supported in-battle spawns need an explicit accounting policy; use the temporary roster as the deployment source in Specific Roster mode. Retry restores the same valid deployment. Do not alter the saved roster or charge Credits when selecting, placing or removing troops.

Compile eligibility by archetype and maintain aggregate counts/rating on deployment changes; no per-frame full army scans or combat hot-path checks. Warn when a profile has no eligible troops, without granting units or changing caps automatically.
- Preserve unrestricted behavior for legacy missions with no authored limit. Existing authored opposition and objectives remain fixed. An author-facing estimator may recommend a cap but never silently apply one. No universal cap, automatic difficulty scaling or required ratio of limited/unrestricted missions.

Illustrative example: a player earns 500 Credits, purchases additional units and permanently expands their roster. If they own 200 troops but the next operation allows 30, they choose up to 30 from eligible owned troops. The other 170 remain available, and all 200 are still owned after battle. A later large offensive may allow the entire army. The value of recruitment is both larger available forces and a broader choice of specialists for restricted missions.

Existing new-profile behavior is 500 Credits, no purchased soldiers and Circle Infantry, Square Infantry and Triangle Archer available for recruitment. Preserve that baseline until the owner explicitly chooses a starter army or different starting balance. A guided tutorial or a one-time permanent starter grant is an open onboarding option; do not silently add free units to established saves.

## 3. Player journey and story

Profile → Campaign (Headquarters) → choose mission → briefing → select and deploy an eligible detachment of the owned army within the mission allowance → fight → results → Headquarters or next unlocked mission.

Campaign is the only fixed mission progression. The owner authors the sequence, map, enemy composition, objectives and scripted conditions; players choose their permanent army investment and eligible deployment within author-defined mission allowances, not global difficulty or a Skirmish-style purchase budget. Custom objectives may supplement or replace baseline Clash/Offense/Defense conditions when explicitly implemented. Conquest is a separate configurable sandbox, not a campaign chapter.

### Campaign landing page — CAMPAIGN-MENU1

Open the existing Headquarters directly from Main. Title it **Campaign**, with a compact profile/credit/owned-army summary, an ordered mission list grouped by authored chapters if metadata exists, and a selected-mission detail panel (name, map preview if cheap, description, primary objective, status and briefing button). Highlight the next available mission using existing progress rules. Keep completed missions replayable; do not pretend sequential unlocks or rewards are implemented where they are still planned. Retain functional Recruitment as a tab; Research and Army Overview may be added as existing functionality becomes available, not fake working controls. Back/Escape returns to Main. First UI pass is navigation/presentation only; no save migration, new maps, objectives, research or economy implementation.

The first UI pass is source implemented. The current catalogue has no authored chapter metadata, so the mission list follows MissionSequence directly. The owner wants the next development priority to be the full Headquarters home page, before new Campaign progression, research, deployment-limit or objective systems. See CAMPAIGN-HQ1 below.

### CAMPAIGN-HQ1 — Headquarters home page

Refine the existing Campaign screen, not the already-completed main menu routing. Reuse `AutoBattlerCampaignHeadquarters`, `AutoBattlerCampaignLevelPicker`, `AutoBattlerRecruitmentPage`, `MenuLayout`, `UIButtonFactory`, `UIMasterConfig` and the existing `LevelBriefing` map-preview and launch paths. This is a presentation milestone; no new reward, research, objective, deployment enforcement or save systems.

```text
CAMPAIGN HQ                                 Profile | Credits | Owned troops
[Headquarters] [Army] [Research - coming soon]
+----------------------+----------------------------------------------------+
| OPERATIONS           | COMMAND BRIEFING                                   |
| Mission 01 / state   | Selected mission title, type, status               |
| Mission 02 / state   | Authored briefing message                          |
| Mission 03 / state   | Lightweight selected-map preview                   |
| ... (scrollable)     | Objective, available intel, deployment and rewards |
|                      | [Mission Briefing]                                 |
+----------------------+----------------------------------------------------+
[Back to Main]
```

- **Header:** Campaign HQ title, compact persistent profile/Credit/owned-army/strength summary and top-level tabs. Headquarters is the default. Army combines the read-only permanently owned roster above the recruitment sliders. Both reuse the Skirmish briefing's roster chip and quantity row builders. Pending quantities spend no Credits until Recruit commits the entire selection atomically. Existing unlocks, prices, Disruptor inventory and save format are preserved. Research is a clearly disabled/coming-soon tab until MISSIONS3; no fake research tree or purchase buttons.
- **Left column:** vertically scrollable ordered mission cards using the existing catalogue and completion/availability checks. Show mission number, authored title, battle type and available/completed/locked/disabled status. Default to the next available unfinished mission; maintain selection when switching tabs where practical. Completed missions are replayable under existing rules. Group by chapters only if real metadata exists; do not invent names or add new unlock rules.
- **Main column:** present the selected mission like an incoming command briefing: title and status, authored description/briefing message prominently above or alongside the existing map preview, primary objective and real known enemy intelligence if cheaply available. Use the current metadata and objective text; do not invent dialogue, objectives or force estimates. Display deployment allowance and victory reward only when their underlying systems expose authoritative data; otherwise omit them or clearly mark them as not yet configured. A single Mission Briefing action opens the existing detailed briefing, never directly starts combat. Locked or unavailable missions cannot launch, and their preview/intel respects current visibility rules.
- **Presentation:** dark military-interface styling using shared UI theme, subtle faction accents, consistent panels, clear hierarchy and generous central briefing space. Use responsive Godot containers, a roughly 25–30% mission sidebar and flexible central pane at desktop widths; independent scrolling where needed, no overlap at supported resolutions. Keep existing live preview only for the selected available mission; release previous previews when selection changes, avoid running combat or per-mission SubViewports. No external artwork required for this pass.
- **Navigation and safety:** Back/Escape returns to Main; mission briefing cancellation and battle results return to the Headquarters via existing routes. Retain existing profile saves, recruitment transactions, MissionSequence, level IDs and all other modes. Do not make unsupported chapter progress, rewards or deployment caps look functional.
- **Acceptance:** actual registered missions populate the left list; selected mission updates central briefing/preview; locked missions cannot launch; roster and Credits reflect actual saved state after recruitment; Recruitment still works; Research clearly unavailable; back/return behavior and existing profiles remain intact. Source review and one practical build per CodePreferences.md; owner visual checks at normal resolutions. Append devlog only on implementation.

Headquarters is the central home for:
- **Missions:** ordered campaign chapters, mission names, battle type, completed/available/locked state, next mission and replay.
- **Recruitment:** permanent owned counts, stable unit catalogue, prices, unlock status, quantity purchase controls and available Credits.
- **Research:** connected technology tree with prerequisites, purchases and clear effects.
- **Army overview:** permanent roster, base/effective stats and estimated combat strength, with an understandable distinction between owned and deployed troops.

Briefing shows the story context, map preview, objective, known enemy forces, available roster, mission-specific deployment allowance/restrictions, terrain and expected reward. Deployment uses existing painting, rectangle, reserves, legal zone and opening-order systems. Repositioning units before battle consumes no additional Credits. A mission may grant temporary authored friendly structures (such as a Citadel), distinct from the permanent roster.

Results should explain victory/defeat, deployed forces, survivors, casualties, objective outcome, new Credits, updated balance, and next mission unlock. The player can return to Headquarters to spend or save Credits, retry or continue.

Keep narrative simple initially: authored titles, chapter labels, briefings and optional victory text, not expensive cutscenes or a branching narrative engine. Early missions teach deployment, infantry/ranged roles, recruitment, research and abilities gradually. Later missions introduce vehicles, artillery, siege, air and anti-air, difficult terrain and increasingly large battles. The story and specific authored levels remain the owner's decisions.

## 4. Unified mission sequence and battle types

One ordered sequence must support all three existing tactical objectives, not three independent campaign economies or separately advancing Clash/Offense/Defense tracks.

| Type | Player objective |
| --- | --- |
| Clash | Defeat the opposing field army and any objective-relevant enemies/defenses under existing Clash rules. |
| Offense | Attack an enemy fortress and destroy its Citadel using existing short Offense rules. |
| Defense | Protect the friendly Citadel using the existing short Defense encounter rules; do not turn it into the separate Fortress Defense campaign/economy. An explicitly authored Mission may use timed survival and scripted waves (see Section 7.1). |

Each mission has an explicit battle type and stable identity independent of its position in the storyline. Reuse the existing tactical launcher and simulation. Preserve existing mode-specific scene paths and IDs; inspect the catalogue and existing profile records before unifying. Different current catalogues can contain the same Level001 ID, so never merge records by bare level ID. A stable mission entry must reference the correct existing campaign/level identity or an explicit migration map. The new sequence order is authored, not derived from scene names or a hard-coded UI list. Keep existing Campaign001 and preset_battles.json compatibility; avoid destructive renames.

The first mission is available to ordinary profiles; later missions unlock on genuine completion of their predecessor (or explicitly authored prerequisites in a later approved extension). Completed missions remain replayable. Respect existing debug profile bypass and editor-only playtest workflows. Do not allow debug/editor test completion to become a normal reward exploit.

Illustrative first chapter only, not an instruction to create maps:
1. First Contact — Clash; small basic infantry engagement and deployment tutorial.
2. Reinforcements — Clash; introduce Credits, recruitment and research choices.
3. Hold the Line — Defense; protect a Citadel and learn defensive positioning.
4. Armored Threat — Clash; introduce counters, specialized units or terrain.
5. First Offensive — Offense; attack an enemy installation with a larger or better-equipped force.

## 5. Credits, rewards and the growing army

Keep recruitment and research purchases permanent and transactional. Use the Missions recruitment configuration for availability and the unit catalogue for base Credit prices. Balance both acquisition and upgrade costs against campaign earnings. Buying one unit type or upgrade should not automatically invalidate other playstyles.

Author each mission's first-clear victory reward in level metadata. Retain the earlier anti-farming proposal: base payout once per mission per profile; optional best-survival bonus pays only the improvement over the previously claimed best result. Defeat, withdrawal and stalemate pay zero by default. No repeated base Credits from replay, reload, repeated callbacks or pressing Continue twice. A replay may legitimately earn a documented incremental bonus.

For a survival bonus, count original deployed Blue troops (including committed reserves under one documented accounting policy) and their surviving originals, not free spawns or summons. Guard against zero original deployment and invalid outcomes. Offense and Defense rewards must depend on their real objective outcome, not merely enemy count or an unrelated Clash condition. Do not award a blank/invalid map as a free win.

Persist reward claim, completion, best bonus and new balance atomically; update UI only after save succeeds. Purchases likewise validate current balance, availability, amount, prerequisites and stable IDs before saving. Previously migrated completions must not get duplicate base payouts.

Balance example (illustrative, not finalized prices or actual maps): a player who earns 1,500 Credits can spend 1,500 on recruits, invest part in a permanent upgrade, spend it all on research, or bank it toward a vehicle unlock. Every previously owned soldier remains available regardless of earlier casualties, but the number committed depends on each mission's allowance. An army-focused player may field more units in unrestricted battles and choose from more specialists in capped operations; a technology-focused player may field a smaller, stronger detachment.

### Difficulty and economy safety

Target an increasing overall challenge and sense of scale, not strictly more enemies in every level. Vary composition, Battle Rating, objectives, terrain, chokepoints, reinforcement timing, counters and defenses. Use authored deployment limits routinely to curate force size and composition, including small operations, balanced engagements and large open battles. Limits should be clearly communicated and justified by the scenario rather than monotonically increasing or scaling to the player's purchases. Do not secretly scale enemy armies to match purchases; authored enemy forces should remain predictable.

A fixed income campaign plus permanent purchases can create a soft-lock if players make poor investments. Before choosing a solution, test reasonable recruitment-heavy, research-heavy, balanced and saving strategies. Potential remedies include affordable useful early upgrades, clearly communicated unlock costs, optional replay improvement rewards, or an explicit recovery/respec/refund policy. Unlimited farming, free refunds and guaranteed rescue grants are not approved defaults. Avoid expensive technology prerequisites that leave a player unable to field a viable army.

## 6. Research tree — three kinds of progression

Research is persistent and Credit-funded. The tree gives meaningful strategic choices rather than simply advancing an automatic technology level.

| Research category | Purpose | Illustrative examples (not final balance) |
| --- | --- | --- |
| Unit unlocks | Add new recruitable units to the player's catalogue; unlocking a type does not automatically grant copies. | Pikeman, Diamond Cavalry, Long Triangle Marksman, Tank, Twin Rocket Launcher, Light Artillery, Prism Lance, aircraft, Dreadnaught. |
| Existing-unit upgrades | Improve eligible permanently owned and future recruits. | Infantry HP +5%, ranged damage +5%, vehicle speed +5%, shield capacity +10%. |
| Ability unlocks and upgrades | Unlock or improve supported military capabilities, for eligible units or campaign-level support as explicitly defined. | Improved shield/rally effects, airstrike or repair support access, additional charges or reduced cooldown for an existing supported ability. |

Use the live roster and existing supported mechanics, not an obsolete list. The exact tree, prerequisites, names, costs, numerical effects, ability availability, charges, cooldowns and stacking are open balance decisions. Do not assume the editor's unlimited test abilities are player abilities. Existing base unit capabilities must not be silently removed to populate a tree; new gated abilities need explicit authoring and ownership rules. Ability use, recharge and per-battle budgets remain separate from permanent research ownership; no persistent consumption of research.

### Research design and presentation

Possible branches: infantry/armor, weapons and precision, mobility/vehicles, siege/heavy manufacturing, air and anti-air, support and command. Start with a small connected tree, show Locked / Available / Purchased and affordability, prerequisite links, unit previews, exact current and upgraded stats or ability descriptions, cost, and affected unit types. Avoid misleading generic tier multipliers: eligibility can use stable unit IDs or well-defined catalogue tags; tier is primarily physical scale, not technology level.

Definitions should be data-driven with stable ID, label, description, branch, cost, prerequisite IDs, optional mission-clear requirement, eligible unit IDs/tags, effect type/value and stacking policy. Ability effects should identify supported ability definitions and parameters explicitly. Validate duplicate IDs, missing dependencies, cycles, unsupported effects and contradictory definitions. Purchase and Credit debit are one persistent transaction; no duplicate purchases. No respec by default.

### Runtime integration

Research definitions may eventually be shared with Conquest, but purchased IDs and effective stats must always come from the active mode's own state. Mission research applies to eligible player Blue units/abilities only, including reserve releases and supported spawns as appropriate. Red, Skirmishes, Fortress Defense, Benchmark and Conquest without its own research retain base stats.

Resolve modifiers before battle into a compact per-faction/per-archetype runtime snapshot; apply it consistently to health, damage, range, movement, shields, eligible abilities and relevant strength estimates. Do not edit shared UnitDefinition resources, clone assets per soldier or traverse a research graph in the mass combat hot path. Retry/reload must reproduce the same effective stats from the chosen persistent research state, and scene teardown must clear transient effects. Explicitly define additive/multiplicative rules and bounds; use small illustrative improvements (around 3–10%) initially. Ability integrations must reuse supported gameplay paths and follow their existing effect budgets.

## 7. Mission authoring

Extend the existing in-game Level Editor rather than making a separate map editor. The owner authors a mission's:
- Stable identity, display title, chapter/order, optional briefing and victory text, battle type and objective settings.
- Map dimensions, terrain, obstacles, forests, elevation, rivers, crossings, Red formations/defenses and reinforcement staging.
- Legal Blue deployment zones and scenario-provided friendly structures where applicable; no need to paint the player's permanent army.
- First-clear reward, optional maximum survival bonus and optional recommended strength/intelligence metadata.
- Deployment rules: unrestricted owned, limited count, limited Battle Rating or specific roster, with independent unit ID, tag and tier exclusions/allow-only eligibility. Choose settings for the opposing faction(s), composition and mission objective; see Section 2. Clearly communicate restrictions in Headquarters, briefing and deployment. Optional tutorial guidance.

Keep this metadata independent of Skirmish's existing per-level Credit Budget / Fixed Roster settings. Never read a Skirmish budget as a Mission starting balance or overwrite the player's permanent army when entering a mission. Preserve existing level assets, IDs, registration, mode-specific save destinations and unrestricted editor playtest behavior. Authoring tools should allow one to reorder mixed mission types without migrating or losing progress.

### Mission transmissions

Set the level's **Mission Dialogue Path** to a sequence resource to enable typewriter transmissions with optional recorded speech. See the [mission dialogue guide](LEVELS/Presentation/README.md) for available triggers, editor previews and clip ownership.

### Mission balance estimator (proposed)

Build on the existing Skirmish budget estimator and shared Battle Rating calculation where useful, but adapt it to a cumulative campaign. Display enemy strength, roster/structure cost estimate, expected earnings before this mission (starting Credits plus prior first-clear rewards and optional survival bonus ranges), example player investment mixes and suggested reward ranges. Distinguish raw counts from combat power and account for objective/terrain factors qualitatively unless measured. Estimates are advisory; never automatically set a deployment cap, modify Red forces or silently adjust rewards. The author explicitly chooses the mission's allowance. Keep actual player balances separate from authoring reference estimates.

### 7.1 Custom objectives and Mission Event Editor — owner direction

Missions should be more interactive and varied than budget-based Skirmishes. Beyond the baseline Clash, Offense and Defense templates, the owner wants authored objectives, waves and battlefield events that make an individual mission feel like a military operation. Keep the objective system data-driven and scoped to the active mission, rather than writing a custom C# script for every level.

Examples of objectives:
- **Destroy all enemy artillery towers on the map.** Select the actual artillery building definition IDs and Red faction. Display the number remaining, e.g. 2/6 destroyed. Other enemies do not need to be eliminated unless another required objective says so.
- **Hold out for five minutes against incoming waves.** Author a 300-second simulation-time survival duration, a protected target or other explicit failure condition, and one or more staged Red reinforcement waves. Display a countdown. Reaching the duration with the required survival conditions met is success, even if Red units remain. The existing generic five-minute stalemate limit must not override an authored five-minute survival victory.
- Destroy a specific structure or group of structures, protect a Citadel or friendly formation, secure a designated area, defeat specified enemy forces, or survive a counterattack.
- Optional secondary objectives and sequential stages, e.g. destroy artillery → survive reinforcements → attack a Citadel. Further objective types such as capture/escort are proposed extensions, not existing mechanics.

Allow a mission to explicitly retain its current standard victory condition, supplement it with objectives, or replace it with a custom set. Distinguish required objectives, optional objectives and failure conditions. Required objectives must be satisfied according to an explicit combination/sequence rule; optional objectives do not block victory. Define deterministic precedence for simultaneous success/failure. Never let an invalid/missing target, empty artillery target set, a generic timeout or default enemy wipe silently award a custom victory. For destroy-all targets, explicitly define whether the scope is the authored initial set or also includes event-spawned targets, and how pending spawns affect completion. For survival, count simulation time rather than wall-clock time; pause and speed controls must behave consistently.

#### Per-mission resource ownership (owner requirement)

Keep objectives neatly stored **inside the owning mission level folder**, grouped by chapter. Use Godot typed Resource definitions and .tres assets produced by the Mission Event Editor. Suggested folder layout, adapted to actual project conventions:

```text
LEVELS/
  Missions/
    Chapter01/
      Level001/
        Level001.tscn
        Level001.tres
        Objectives/
          DestroyEnemyArtillery.tres
          SurviveFiveMinutes.tres
        Events/
          RedWave01.tres
          RedWave02.tres
      Level002/
        Objectives/
          ...
```

This illustrates the desired ownership, not a demand to move all existing maps during this documentation task. New mission content should follow the chapter/level layout; existing legacy map paths and stable campaign/level IDs must remain compatible. If an existing scene stays at its old path, keep its objectives/events together under its own level folder until a separately authorized safe migration. Do not create empty placeholder directories. Do not put every mission's objective assets into a single global list/folder or bake them into menu scripts. Shared Resource classes/evaluators belong to the relevant gameplay feature; mission-specific instances belong to that mission. Each level references its own objective/event resources explicitly through its metadata or a local manifest; do not depend on scanning file names or directory order to decide runtime behavior.

Each objective resource should have a stable mission-local ID, display text, type, faction/target/filter references, thresholds/duration as applicable, required/optional classification, activation/prerequisite references and explicit completion/failure semantics. Each event resource should have a stable ID, trigger, conditions, action parameters and a one-shot/repeat policy. Reference authored structures, regions, staged waves and formations through stable identifiers or validated resource references, not transient unit-array indices or display names. Validate missing assets, invalid targets, thresholds, incompatible objective combinations and dependency cycles before play. Keep mutable progress and event-fired flags in per-attempt runtime state, not in the authored .tres assets.

#### Mission Event Editor

Extend the existing Level Editor with a Missions-only **Objectives / Events** section. The owner can create, edit, reorder, duplicate, delete and inspect objectives and events, select target types or actual map entities/regions, configure conditions and preview the objective summary. Save .tres files in the selected mission's folders; keep references valid on rename/save-as/duplicate and avoid overwriting another mission's resources. For later chapter migrations, preserve identity and references.

A simple trigger → action workflow is preferred:
- Triggers: elapsed simulation time, objective completed, eligible target destroyed, casualty threshold or other explicitly supported event.
- Actions: release authored reinforcement wave, activate next objective, show story notification, enable supported temporary support or issue a supported authored order.
- Initial example: at 60 seconds release Red wave A; at 180 seconds release wave B; at 300 seconds complete the survival objective if its failure condition has not occurred. Reuse existing reinforcement staging/release and wave scheduling where practical, without importing Carbon, building production or endless Fortress Defense rules.

Show objectives in the pre-battle briefing and a compact in-battle tracker with progress, completion, failure and a countdown if applicable. Existing maps without custom resources must behave exactly as before. Retry, withdraw, scene exit and reset must clear pending triggers/waves and restore objective runtime state; editor playtest must not award campaign Credits. Mission results should report completed objectives. If bonus rewards are added later, integrate them into the existing idempotent campaign reward transaction, never pay directly from an event callback.

Prefer objective progress from shared death/destruction/spawn events, existing counters and bounded timer checks. No per-unit objective nodes, individual polling timers or full-army rescans every frame. Use existing shared spatial queries for area objectives at an appropriate bounded cadence. Keep the system dormant outside active custom-objective missions.

### 7.2 In-battle tactical group commands — owner direction

The owner wants live unit selection and tactical commands in Missions, building on the existing Fortress Defense unit-control system. This adds active battlefield decisions to the permanent-army campaign. It does not replace the autonomous combat simulation or make these commands mandatory for ordinary battles.

Inspect and reuse appropriate parts of:
- GAMEPLAY/SIMULATION/COMMANDS/CommandMovement.cs (existing shared movement, formation slots, attack-move and pursuit).
- BENCHMARK/RTS/SquadCommandInput.cs and CommandOverlay.cs (existing selection and command input/preview; currently coupled in places to building/Carbon controls).
- UI/GameplayHUD/SelectionHud.cs, GAMEPLAY/DEPLOYMENT/DeploymentOrderOverlay.cs, OpeningOrders.cs and existing targeting/navigation/icon systems.

Extract narrowly shared, mode-neutral functionality only where necessary. Do not instantiate the Fortress Defense scene or introduce its economy, production UI or workers into Missions. Keep existing Fortress Defense controls working. Skirmishes and other modes retain their current behavior unless separately approved.

During an active eligible Mission, select friendly units or drag a selection rectangle, view selected composition, and issue a tactical command from a small contextual bar or shortcut. Support normal move/attack-move, hold/return to auto where appropriate using existing semantics; extend with Flank, Pincer and Focus Target. Exact hotkeys, command availability by mission/tutorial/research, cancellation UI and air-unit policy are open tuning/design choices. For ground-route orders, respect footprint, terrain, cliffs, bridges and obstacles. Never allow a command to bypass movement or weapon eligibility.

#### Flank

Select a formation, choose a target location and desired left/right flank (or preview a viable side), then order the group around the target rather than directly through it. Derive a lateral approach from group-to-target direction in world XZ, not screen left/right, and choose a legal lateral waypoint/approach area. Reuse existing shared routes/formation slots and staggered routing. Let units respond to nearby threats using the documented movement/attack-move policy, then converge on the intended approach and resume autonomous combat. Show route preview and clear failure feedback; no teleportation or forcing units through impassable terrain.

#### Pincer attack — explicit owner requirement

Select any eligible group of units during combat, choose Pincer, then click a target spot. Automatically split the selection into two roughly equal wings (half left and half right, odd unit assigned deterministically; proposed initial split by count with sensible spatial assignment). Both wings approach the same target from opposite sides, using lateral waypoint(s) offset from the group-to-target axis, then converge on the target. Avoid obstacles and respect route/footprint constraints. Choose sensible separation based on formation width and configurable lateral distance; do not hard-code it to screen coordinates.

Preview the two routes/approach arrows and target before confirmation. If a flank route is blocked, attempt a bounded legal alternative using shared navigation; if neither reasonable route exists or one wing cannot reach its assigned side, communicate the limitation and use an explicit safe policy (cancel/replan or owner-approved fallback), rather than silently abandoning the pincer or stalling forever. For one eligible unit, disable Pincer with a reason or use a clearly explained fallback. No requirement to force synchronization, hold a wing indefinitely, or guarantee encirclement against moving enemies. Proposed first pass: both wings move via their respective approach points and return to normal combat once the order is finished. Fine-grained timing, engagement policy and split-by-strength options can be tuned later.

#### Focus Target — explicit owner requirement

Select friendly units and then click one specific enemy unit or structure as the priority target. Eligible selected soldiers **ignore other enemy targets and pursue/attack only the designated target until it is destroyed or becomes invalid**, then automatically return to their normal autonomous behavior. Incoming damage, separation, movement and defensive survival logic still apply; ignoring other targets means suppressing ordinary attack target acquisition, not invulnerability or bypassing projectile collision.

Validate target identity, hostility, weapon eligibility (air/ground, structure permissions), life state and reachability. A target may move: use existing bounded pursuit and target-position refresh rather than new independent pathfinding every frame. Preserve LOS, attack range, minimum range, cooldown, footprint and damage rules. If a designated target cannot be attacked by a selected unit (e.g. ground-only weapon versus aircraft), exclude that unit with feedback rather than leaving it indefinitely stuck. Handle dead/despawned, changed-faction, stale/recycled IDs and persistently unreachable targets safely; use a bounded retry/invalidity policy rather than a permanent unreachable lock. New orders or explicit cancellation supersede the focus order. Return to auto when the target is gone/invalid; do not immediately reacquire an obsolete forced target. The order is transient per battle and never saved into permanent roster state.

### 7.3 Command feedback and performance

The owner wants small icons on or above commanded units to indicate the active tactical order. Reuse existing overhead/command indicator rendering and icon conventions wherever possible. Examples: curved arrow for Flank, paired converging arrows for Pincer, crosshair for Focus Target; distinguish left/right pincer wings if helpful. Use small, readable faction-tinted or neutral holographic symbols with restrained glow. Mark the destination and selected target, and show selection/route feedback. Display icons only while the corresponding order is active; remove immediately when finished, canceled, invalidated or superseded. At distant zoom or huge selections, use batched/group-level indicators and cull/limit visual clutter; avoid a Label3D, Sprite3D, node, timer or script per soldier. Provide feedback for rejected or partial orders.

Build on the project's data-oriented and bounded command-processing approach in endgoal.md and CodePreferences.md. Acknowledge commands immediately; costly routing or assignment can be spread across frames (the owner accepts several seconds for thousands of soldiers). Store compact shared group orders, wing definitions, target handles and order/version IDs; per-unit data should remain minimal. Shared destinations/waypoints and cached routes are preferred when valid. New commands supersede queued work; death, despawn, reset, retry and scene exit invalidate stale work. Focus Target may require a compact explicit-target override in existing targeting logic, not a parallel targeting engine. No per-frame all-army scans or independent pathfinding for every unit. Keep normal simulation/movement/separation active during order distribution. Measure only if separately requested; no promised FPS.

## 8. State, saves and integration

The current permanent roster foundation lives under LEVELS/AutoBattler/PROGRESSION/ and UI/Menus/AutoBattler/. It already stores Credits, owned unit quantities, purchased research IDs, completion and claim-related fields. Inspect live code before changing it, reuse the existing atomic JSON writer, and preserve per-profile separation. Keep old save files and recoverable backups; do not delete or reset a valid save.

Use one authoritative Missions state with stable mission identity, purchased research IDs, owned quantities, balance, completed missions, claimed rewards, best survival results and any explicitly implemented one-time grant markers. Version and migrate only when necessary; handle overlapping level IDs across old battle-type catalogues. Define migration for already completed levels before applying rewards. Do not create a second competing campaign economy or save store. Existing generic progression synchronization must be idempotent and recoverable.

Relevant starting points (verify against current main):
- LEVELS/AutoBattler/PROGRESSION/AutoBattlerCampaignState.cs, AutoBattlerCampaignStore.cs, AutoBattlerRecruitment.cs and recruitment config.
- UI/Menus/AutoBattler/AutoBattlerCampaignHeadquarters.cs, AutoBattlerCampaignLevelPicker.cs and recruitment page.
- LEVELS/Catalog/CampaignCatalog.cs, CampaignDefinition.cs, level definitions and catalogue resources; LEVELS/Runtime/LevelLauncher.cs and session/briefing paths.
- LEVELS/AutoBattler/BenchmarkArena.Campaign.cs, AutoBattlerRules.cs and shared tactical battle/objective/deployment systems.
- SYSTEMS/Saving/ and SYSTEMS/Profiles/; UI/Editor/ and UI/GameplayHUD/.
- Existing SkirmishArmyBudget, SkirmishForceEstimate and editor budget estimator for advisory authoring reuse only.

Preserve the existing Godot 4 .NET/C# data-oriented simulation, batch rendering, fixed-step scheduling and bounded work. Use event-driven Headquarters UI and cached modifier snapshots. No strategic simulation or per-soldier scripts are needed for Missions. Keep F5 player flows distinct from F6 authoring and Benchmark.

## 9. Implementation roadmap

These are independently authorized stages. They supersede the scope/order of the unfinished legacy CAMPAIGN2 / CAMPAIGN3-A / CAMPAIGN3-B plans where necessary, while retaining their save, economy and performance guardrails. Do not implement the next stage automatically.

| Milestone | Scope | Status |
| --- | --- | --- |
| MISSIONS1 — Unified campaign foundation | One ordered mixed-type mission sequence and shared Headquarters, persistent roster deployment across Clash/Offense/Defense, stable IDs and compatibility. | Source Implemented / Awaiting Owner Validation |
| CAMPAIGN-HQ1 — Headquarters home page | Refine the existing mission sidebar and central command briefing, top navigation, read-only unit roster and truthful future-system placeholders. Next priority before remaining Campaign systems. | Source implemented / awaiting owner validation |
| MISSIONS2 — Credits, rewards and progression | First-clear and optional incremental survival rewards, results, banked Credits, true sequential unlocks and safe replays. Reuses unfinished CAMPAIGN2. | Planned |
| CAMPAIGN-DEPLOY1 — Mission deployment allowances | Unrestricted owned army and limited troop count foundation; shared eligibility/accounting, unit ID/tier filters, editor/briefing/painter feedback, launch validation and legacy compatibility. | Planned |
| CAMPAIGN-DEPLOY2 — Advanced deployment modes | Limited Battle Rating and specific temporary roster modes; shared unit-tag metadata and exclusions, Entity Editor support, same deployment validator. Depends on CAMPAIGN-DEPLOY1. | Planned |
| MISSIONS3 — Research tree | Persistent Credit-funded unit unlocks, stat modifiers and supported ability unlocks/upgrades; efficient player-only runtime application. Reuses and expands CAMPAIGN3-A. | Planned |
| MISSIONS4 — Mission authoring and balance | Editor metadata, chapter/order, story/rewards, cumulative economy estimator and authoring workflows. Reuses CAMPAIGN3-B as applicable. | Planned |
| MISSIONS5 — Tutorial and narrative | Guided first missions, gradual mechanic introduction, story briefings/chapter presentation and owner-authored content. | Planned |
| MISSIONS6 — Presentation and polish | Later research presentation, advanced army overview, useful deployment templates and results refinements, building on CAMPAIGN-HQ1. | Planned |
| MISSIONS7 — Custom objectives and event authoring | Per-mission .tres resources, objective tracker/evaluator, Mission Event Editor, timed waves and custom win/failure conditions. See Section 7.1. | Planned |
| MISSIONS8 — Live tactical command foundation | Reuse Fortress Defense selection/movement, contextual orders and batched order indicators in Missions. See Sections 7.2–7.3. | Source implemented in TACTICAL-COMMANDS1 / awaiting owner validation |
| MISSIONS9 — Advanced tactical commands | Flank, Pincer and Focus Target with shared navigation, target overrides, order previews and safe cancellation/invalidity. See Sections 7.2–7.3. | Source implemented in TACTICAL-COMMANDS1 / awaiting owner validation |

### Stage boundaries and owner acceptance

**MISSIONS1:** inspect existing catalogues and old completion identity; make all battle types reachable through one Headquarters and permanent roster with correct objective routing. Existing authored maps and profile assets remain intact. Verify switching battle types retains Credits/roster and does not accidentally use a Skirmish budget or decrement casualties. Until MISSIONS2, do not pretend rewards/unlocks are finished or award placeholder Credits; retain a safe debug/validation path.

The Headquarters lists registered missions from the three existing Missions catalogs. To set a cross-type storyline order, edit `MissionSequence` in `LEVELS/Catalog/DefaultCampaignCatalog.tres` with entries such as `Campaign001/Level001` and `CampaignDefense/Level001` once those levels exist. Entries omitted from the list follow by authored level Order, using catalog order for ties. The current catalog contains six Clash maps. Defense and Offense appear once missions of those types are registered through the existing editor workflow. The first enabled mission and existing Level001 entries are available to ordinary profiles. The debug profile can open any enabled mission. Completion display uses the original campaign/level pair and only reads legacy permanent-roster completions for Clash.

**CAMPAIGN-HQ1:** implement the presentation and acceptance contract in Section 3 before further Campaign gameplay systems. Preserve existing availability and launch logic; use real profile/catalogue data. Research, reward and deployment-limit mechanics remain separately authorized milestones.

**MISSIONS2:** use genuine objective victory to atomically pay once and unlock the next mixed-type mission. Retry, replay, defeat and reload cannot duplicate Credits or consume ownership. Expose minimum editable reward values needed for this stage even if full editor UX waits for MISSIONS4. Verify a profile can finish Clash, progress to Defense/Offense, bank Credits and spend them after returning.

**CAMPAIGN-DEPLOY1:** inspect existing AutoBattlerRules, roster deployment and reserve/aircraft paths. Add an explicit per-mission unrestricted/count-limit setting and common validation/accounting path, with stable-ID allow/exclude lists and tier exclusions/ranges. Show allowance and exclusions at authoring, briefing and deployment; verify placing, erasing, reserving, retrying and launching cannot bypass limits or eligibility and ownership/Credits never change. Legacy missions preserve current unrestricted/whitelist behavior. Keep editor sandbox playtests distinct from validation of real Campaign limits.

**CAMPAIGN-DEPLOY2:** extend the same policy to Battle Rating and specific temporary rosters, and introduce authored multi-tag unit metadata and tag exclusions. Validate catalogue tags, fractional tiers, combined exclusions, rating arithmetic and provided roster contradictions. Verify ground/air/reserve paths cannot bypass caps, a temporary roster never affects permanent ownership, and existing missions/Skirmishes remain unchanged. See Section 2 for the full contract. Both deployment milestones are planned, not implementation authorization.

**MISSIONS3:** build a data-driven research catalogue and connected UI, unlock recruitable units, apply a representative permanent stat upgrade and supported ability research. Keep effects limited to the Mission player and confirm retries/reserves use correct effective stats. Scope larger new ability mechanics separately. Test locked prerequisites, insufficient Credits, persistence, and no stat leakage to other modes.

**MISSIONS4:** extend the existing Level Editor without altering old scenes; support authoring the mixed sequence, story, objective and reward data plus advisory balance. Verify the owner's authored data round-trips without changing Skirmish budgets or fixed-roster modes.

**MISSIONS5/6:** implement only the explicitly approved tutorial/narrative/presentation content after the core loop and authoring workflow are accepted. Do not assume the illustrative first chapter is the final storyline.

**MISSIONS7:** implement the first supported objective types (destroy all specified artillery towers and timed survival against authored waves), local resources, editor authoring, briefing/HUD tracking and deterministic result integration. Verify a mission can win with unrelated enemy units alive if its custom conditions allow, survive exactly five simulation minutes without a generic stalemate overriding it, and retry without duplicate events or payouts. Validate legacy/default battles remain unchanged. Expand additional objective/action types only as authorized.

**MISSIONS8:** reuse existing live selection and normal move/attack-move/hold or return-to-auto command support in eligible Missions, with order feedback and bounded processing. Verify friendly-only selection, input isolation, retry cleanup and Fortress Defense regression safety. No advanced tactics or new economy in this stage.

**MISSIONS9:** implement Flank, Pincer and Focus Target on that foundation. Verify a selected mixed ground formation divides into two sensible wings and navigates around obstacles; a flank routes legally; eligible focused units suppress normal target acquisition until the target dies/becomes invalid or the order is canceled, then return to auto. Verify mixed weapon eligibility, replacement orders, unreachable targets, death/recycled IDs, and compact indicator cleanup at large army sizes. No new per-soldier nodes or unbounded route work.

These are proposed milestone names/order; they are not implementation authorization. MISSIONS7 can be prioritized earlier after the core reward loop if the owner explicitly chooses; MISSIONS8 must precede MISSIONS9. Keep MISSIONS1–6's existing status and scope intact.

## 10. Open decisions

- Keep existing 500-Credit/no-soldier start, or a one-time permanent tutorial starter force and revised starting balance?
- Mission count, story, chapters, exact enemy compositions, rewards, survival bonus and progression curve.
- Research tree topology, exact unit unlock order, ability effects/charges/cooldowns, costs, stat stacking and any recovery policy for poor spending.
- Exact authored count/rating caps, roster compositions, frequency of restricted operations, final unit tag vocabulary/assignments, research-adjusted rating policy and specific-roster subset policy. Four deployment modes and independent exclusions are settled direction; numerical settings and implementation details remain open.
- Whether fixed-roster Skirmishes are eventually replaced by a separate Daily Challenge. This is outside Missions and remains optional.
- How and when shared research definitions are reused by Conquest, without sharing player ownership or changing that roadmap.
- Exact custom objective combination/failure rules, bonus reward policy, wave/target references and optional objective types beyond the initial artillery destruction and timed survival examples.
- Tactical order availability, hotkeys, air-unit policy, flank/pincer offset and engagement/fallback rules; icon style and zoom/visibility limits. Focus Target's ignore-other-targets and automatic return-to-auto behavior is an owner requirement, not an open balance choice.

## 11. Implementation and validation conventions

Read README.md, CodePreferences.md, endgoal.md, this document, applicable AGENTS.md and relevant live source before implementation. The older [AutoBattler progression plan](LEVELS/AutoBattler/CAMPAIGN_PROGRESSION_IMPLEMENTATION_PLAN.md) contains valuable detailed transaction, deployment and modifier guardrails; this root document governs current Missions direction. The older [original design](LEVELS/AutoBattler/AUTOBATTLER_CAMPAIGN_DESIGN.md) is historical context. Do not interpret obsolete per-mission allowances, casualty uncertainty or separate battle-type progress as current requirements.

Follow one focused commit per authorized stage, concise append-only devlog entry for implementation, brief source/diff review and one practical dotnet build if available. Owner handles extensive Godot visual/gameplay/performance validation. Mark source-implemented stages Awaiting Owner Validation, not Accepted. Documentation-only work needs no devlog entry or build. Do not alter Conquest, Skirmishes or other modes as part of Missions unless explicitly authorized for a shared-system integration.

TACTICAL-COMMANDS1 brings live ground commands, selection and advanced orders from MISSIONS8–9 into shared short tactical battles. The same controls are available in Skirmishes for testing. See the [live commands guide](GAMEPLAY/SIMULATION/COMMANDS/README.md). Mission objectives and the event editor remain separate milestones.

**CAMPAIGN-HQ2 — Army tab (source implemented):** compact blue owned-roster cards wrap across the full panel width, with scrolling after three rows. Below, shared Skirmish quantity sliders stage permanent recruits and Disruptor tiles with live balance, quantity, cost and strength totals. Recruit validates the latest saved balance and commits the complete selection atomically; Clear cancels pending quantities. Research, availability and deployment rules unchanged. Owner visual and purchase validation pending.

**Campaign mission graph (source implemented, awaiting owner validation):** Missions now live beside Headquarters. Graph links follow the enabled entries in `MissionSequence` plus existing ordered fallback entries. A disabled entry is inspectable but does not block later missions. Existing completions retain replay access and the debug profile can inspect and deploy any enabled mission with an available scene. Tactical wins write the existing per-profile completion record, including successful Defense timeouts. The graph, briefing and deployment use the same prerequisite rule.
