# Missions — Persistent Army Campaign Design and Implementation Roadmap

**Repository:** ben0kay/godot-massive-rts · **Branch:** main  
**Design date:** 2026-11-28  
**Status:** Design approved in principle; persistent roster, recruitment, Headquarters and Clash deployment are source implemented in the older AutoBattler foundation. MISSIONS1 is source implemented and awaiting owner validation. Sequential unlocks, rewards and research are planned. This document does not authorize implementation of any milestone.

## 1. Identity and boundaries

Missions is a loosely story-driven series of authored tactical battles in which the player builds one permanent Blue military force. Begin with basic infantry and small engagements; expand into much larger combined-arms battles, sieges and defenses as the player recruits soldiers and invests in technology. The player chooses between quantity, quality, specialized equipment and saving for later.

| Mode | Economy and army | Progression |
| --- | --- | --- |
| Campaign → Missions | One persistent Credit balance, permanently owned army and researched technology. Restore all owned soldiers after battle. | One ordered storyline mixing Clash, Offense and Defense. |
| Skirmishes / Instant Action | Each preset battlefield has its own authored Credit budget. Purchase a temporary army using the existing Skirmish purchase system and base unit stats. | Standalone scenarios; no Missions unlocks, banked Credits, owned troops or research carry over. |
| Campaign → Conquest | Independent strategic economy, territory control, armies, infrastructure, research when implemented and persistent battle consequences. | Turn-based territorial war with auto-resolve or tactical encounters. |
| Fortress Defense | Separate in-match Carbon economy, workers, production and progressive waves. | Dedicated base-defense experience. |

The owner is considering removing fixed-roster scenarios from ordinary Skirmishes and placing them in a separate Daily Challenge mode. This is a **possible future change**, not an instruction to remove existing fixed-roster support, create Daily Challenge, or change Skirmish saves or gameplay now.

## 2. Settled Missions rules

- One profile-local campaign army and bank of Credits across all Missions battle types. No fresh level-specific allowance and no reset of purchased research between levels.
- Permanent ownership: once a unit is purchased, it remains available for subsequent missions. Casualties, damaged health, battle expenditure of temporary abilities, defeat, retry and withdrawal do not remove owned units or charge replenishment fees. Battle-only spawned or granted assets do not become permanent recruits unless an explicit one-time campaign grant is authored and implemented.
- The same Credits pay for permanent recruits and research, including new unit unlocks, improvements to existing units and ability unlocks/upgrades. Unspent Credits carry forward without expiry. No second research currency.
- Deploy all owned units or any subset. No arbitrary unit count, Battle Rating, supply cap or mission budget ceiling. Legal Blue deployment space, terrain, footprints, actual simulation capacity and explicit special scenario rules remain valid constraints; never silently truncate the army.
- The normal player prepares and paints formations, then uses existing autonomous tactical combat and supported opening orders/abilities. No new per-unit RTS micro system.
- The owner authors maps, Red formations and reserves, terrain, defenses, objectives and Blue deployment areas. Do not automatically overwrite, generate or rebalance existing authored maps.
- Retain stable profile, campaign, level, unit and research identities. Skirmishes, Conquest, Fortress Defense and Benchmark remain isolated.

Existing new-profile behavior is 500 Credits, no purchased soldiers and Circle Infantry, Square Infantry and Triangle Archer available for recruitment. Preserve that baseline until the owner explicitly chooses a starter army or different starting balance. A guided tutorial or a one-time permanent starter grant is an open onboarding option; do not silently add free units to established saves.

## 3. Player journey and story

Profile → Campaign → Missions → Headquarters → choose mission → briefing → deploy owned army → fight → results → Headquarters or next unlocked mission.

Headquarters is the central home for:
- **Missions:** ordered campaign chapters, mission names, battle type, completed/available/locked state, next mission and replay.
- **Recruitment:** permanent owned counts, stable unit catalogue, prices, unlock status, quantity purchase controls and available Credits.
- **Research:** connected technology tree with prerequisites, purchases and clear effects.
- **Army overview:** permanent roster, base/effective stats and estimated combat strength, with an understandable distinction between owned and deployed troops.

Briefing shows the story context, map preview, objective, known enemy forces, available roster, terrain and expected reward. Deployment uses existing painting, rectangle, reserves, legal zone and opening-order systems. Repositioning units before battle consumes no additional Credits. A mission may grant temporary authored friendly structures (such as a Citadel), distinct from the permanent roster.

Results should explain victory/defeat, deployed forces, survivors, casualties, objective outcome, new Credits, updated balance, and next mission unlock. The player can return to Headquarters to spend or save Credits, retry or continue.

Keep narrative simple initially: authored titles, chapter labels, briefings and optional victory text, not expensive cutscenes or a branching narrative engine. Early missions teach deployment, infantry/ranged roles, recruitment, research and abilities gradually. Later missions introduce vehicles, artillery, siege, air and anti-air, difficult terrain and increasingly large battles. The story and specific authored levels remain the owner's decisions.

## 4. Unified mission sequence and battle types

One ordered sequence must support all three existing tactical objectives, not three independent campaign economies or separately advancing Clash/Offense/Defense tracks.

| Type | Player objective |
| --- | --- |
| Clash | Defeat the opposing field army and any objective-relevant enemies/defenses under existing Clash rules. |
| Offense | Attack an enemy fortress and destroy its Citadel using existing short Offense rules. |
| Defense | Protect the friendly Citadel using the existing short Defense encounter rules; do not turn it into the progressive-wave Fortress Defense mode. |

Each mission has an explicit battle type and stable identity independent of its position in the storyline. Reuse the existing tactical launcher and simulation. Preserve existing mode-specific scene paths and IDs; inspect the catalogue and existing profile records before unifying. Different current catalogues can contain the same Level001 ID, so never merge records by bare level ID. A stable mission entry must reference the correct existing campaign/level identity or an explicit migration map. The new sequence order is authored, not derived from scene names or a hard-coded UI list. Keep existing Campaign001 and preset_battles.json compatibility; avoid destructive renames.

The first mission is available to ordinary profiles; later missions unlock on genuine completion of their predecessor (or explicitly authored prerequisites in a later approved extension). Completed missions remain replayable. Respect existing debug profile bypass and editor-only playtest workflows. Do not allow debug/editor test completion to become a normal reward exploit.

Illustrative first chapter only, not an instruction to create maps:
1. First Contact — Clash; small basic infantry engagement and deployment tutorial.
2. Reinforcements — Clash; introduce Credits, recruitment and research choices.
3. Hold the Line — Defense; protect a Citadel and learn defensive positioning.
4. Armored Threat — Clash; introduce counters, specialized units or terrain.
5. First Offensive — Offense; attack an enemy installation with a larger or better-equipped force.

## 5. Credits, rewards and the growing army

Keep recruitment and research purchases permanent and transactional. Reuse the existing Missions/AutoBattler recruitment configuration and shared unit catalogue; do not assume Skirmish Fabricator prices must also become Missions prices. Balance both acquisition and upgrade costs against campaign earnings. Buying one unit type or upgrade should not automatically invalidate other playstyles.

Author each mission's first-clear victory reward in level metadata. Retain the earlier anti-farming proposal: base payout once per mission per profile; optional best-survival bonus pays only the improvement over the previously claimed best result. Defeat, withdrawal and stalemate pay zero by default. No repeated base Credits from replay, reload, repeated callbacks or pressing Continue twice. A replay may legitimately earn a documented incremental bonus.

For a survival bonus, count original deployed Blue troops (including committed reserves under one documented accounting policy) and their surviving originals, not free spawns or summons. Guard against zero original deployment and invalid outcomes. Offense and Defense rewards must depend on their real objective outcome, not merely enemy count or an unrelated Clash condition. Do not award a blank/invalid map as a free win.

Persist reward claim, completion, best bonus and new balance atomically; update UI only after save succeeds. Purchases likewise validate current balance, availability, amount, prerequisites and stable IDs before saving. Previously migrated completions must not get duplicate base payouts.

Balance example (illustrative, not finalized prices or actual maps): a player who earns 1,500 Credits can spend 1,500 on recruits, invest part in a permanent upgrade, spend it all on research, or bank it toward a vehicle unlock. They bring every previously owned soldier into later missions regardless of earlier casualties. An army-focused player may field many more units than a technology-focused player.

### Difficulty and economy safety

Target an increasing overall challenge and sense of scale, not strictly more enemies in every level. Vary composition, Battle Rating, objectives, terrain, chokepoints, reinforcement timing, counters and defenses. Give smaller specialized engagements room in the story without imposing arbitrary caps on normal deployment. Do not secretly scale enemy armies to match purchases; authored enemy forces should remain predictable.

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
- Optional explicitly authored tutorial guidance or special roster restrictions only if needed, visibly communicated; normal missions allow the full owned roster.

Keep this metadata independent of Skirmish's existing per-level Credit Budget / Fixed Roster settings. Never read a Skirmish budget as a Mission starting balance or overwrite the player's permanent army when entering a mission. Preserve existing level assets, IDs, registration, mode-specific save destinations and unrestricted editor playtest behavior. Authoring tools should allow one to reorder mixed mission types without migrating or losing progress.

### Mission balance estimator (proposed)

Build on the existing Skirmish budget estimator and shared Battle Rating calculation where useful, but adapt it to a cumulative campaign. Display enemy strength, roster/structure cost estimate, expected earnings before this mission (starting Credits plus prior first-clear rewards and optional survival bonus ranges), example player investment mixes and suggested reward ranges. Distinguish raw counts from combat power and account for objective/terrain factors qualitatively unless measured. Estimates are advisory; never cap deployment, auto-modify Red forces or silently adjust rewards. Keep actual player balances separate from authoring reference estimates.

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
| MISSIONS2 — Credits, rewards and progression | First-clear and optional incremental survival rewards, results, banked Credits, true sequential unlocks and safe replays. Reuses unfinished CAMPAIGN2. | Planned |
| MISSIONS3 — Research tree | Persistent Credit-funded unit unlocks, stat modifiers and supported ability unlocks/upgrades; efficient player-only runtime application. Reuses and expands CAMPAIGN3-A. | Planned |
| MISSIONS4 — Mission authoring and balance | Editor metadata, chapter/order, story/rewards, cumulative economy estimator and authoring workflows. Reuses CAMPAIGN3-B as applicable. | Planned |
| MISSIONS5 — Tutorial and narrative | Guided first missions, gradual mechanic introduction, story briefings/chapter presentation and owner-authored content. | Planned |
| MISSIONS6 — Presentation and polish | Headquarters/research presentation, army overview, useful deployment templates and results refinements. | Planned |

### Stage boundaries and owner acceptance

**MISSIONS1:** inspect existing catalogues and old completion identity; make all battle types reachable through one Headquarters and permanent roster with correct objective routing. Existing authored maps and profile assets remain intact. Verify switching battle types retains Credits/roster and does not accidentally use a Skirmish budget or decrement casualties. Until MISSIONS2, do not pretend rewards/unlocks are finished or award placeholder Credits; retain a safe debug/validation path.

The Headquarters lists registered missions from the three existing Missions catalogs. To set a cross-type storyline order, edit `MissionSequence` in `LEVELS/Catalog/DefaultCampaignCatalog.tres` with entries such as `Campaign001/Level001` and `CampaignDefense/Level001` once those levels exist. Entries omitted from the list follow by authored level Order, using catalog order for ties. The current catalog contains six Clash maps. Defense and Offense appear once missions of those types are registered through the existing editor workflow. The first enabled mission and existing Level001 entries are available to ordinary profiles. The debug profile can open any enabled mission. Completion display uses the original campaign/level pair and only reads legacy permanent-roster completions for Clash.

**MISSIONS2:** use genuine objective victory to atomically pay once and unlock the next mixed-type mission. Retry, replay, defeat and reload cannot duplicate Credits or consume ownership. Expose minimum editable reward values needed for this stage even if full editor UX waits for MISSIONS4. Verify a profile can finish Clash, progress to Defense/Offense, bank Credits and spend them after returning.

**MISSIONS3:** build a data-driven research catalogue and connected UI, unlock recruitable units, apply a representative permanent stat upgrade and supported ability research. Keep effects limited to the Mission player and confirm retries/reserves use correct effective stats. Scope larger new ability mechanics separately. Test locked prerequisites, insufficient Credits, persistence, and no stat leakage to other modes.

**MISSIONS4:** extend the existing Level Editor without altering old scenes; support authoring the mixed sequence, story, objective and reward data plus advisory balance. Verify the owner's authored data round-trips without changing Skirmish budgets or fixed-roster modes.

**MISSIONS5/6:** implement only the explicitly approved tutorial/narrative/presentation content after the core loop and authoring workflow are accepted. Do not assume the illustrative first chapter is the final storyline.

## 10. Open decisions

- Keep existing 500-Credit/no-soldier start, or a one-time permanent tutorial starter force and revised starting balance?
- Mission count, story, chapters, exact enemy compositions, rewards, survival bonus and progression curve.
- Research tree topology, exact unit unlock order, ability effects/charges/cooldowns, costs, stat stacking and any recovery policy for poor spending.
- Whether special missions may deliberately grant temporary units or restrict deployment; no normal deployment cap.
- Whether fixed-roster Skirmishes are eventually replaced by a separate Daily Challenge. This is outside Missions and remains optional.
- How and when shared research definitions are reused by Conquest, without sharing player ownership or changing that roadmap.

## 11. Implementation and validation conventions

Read README.md, CodePreferences.md, endgoal.md, this document, applicable AGENTS.md and relevant live source before implementation. The older [AutoBattler progression plan](LEVELS/AutoBattler/CAMPAIGN_PROGRESSION_IMPLEMENTATION_PLAN.md) contains valuable detailed transaction, deployment and modifier guardrails; this root document governs current Missions direction. The older [original design](LEVELS/AutoBattler/AUTOBATTLER_CAMPAIGN_DESIGN.md) is historical context. Do not interpret obsolete per-mission allowances, casualty uncertainty or separate battle-type progress as current requirements.

Follow one focused commit per authorized stage, concise append-only devlog entry for implementation, brief source/diff review and one practical dotnet build if available. Owner handles extensive Godot visual/gameplay/performance validation. Mark source-implemented stages Awaiting Owner Validation, not Accepted. Documentation-only work needs no devlog entry or build. Do not alter Conquest, Skirmishes or other modes as part of Missions unless explicitly authorized for a shared-system integration.
