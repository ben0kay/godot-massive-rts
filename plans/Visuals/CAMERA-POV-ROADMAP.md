# CAMERA-POV1 — Cinematic single-unit follow

**Status:** Planned — not implemented; awaiting owner authorization.
**Scope:** Shared battlefield camera, live single-ground-unit selection, cinematic HUD, lightweight lifetime combat statistics. Aircraft deferred.
**Updated:** 2026-12-05. Incorporates Codex's camera restoration, perspective LOD, statistics attribution and terrain clearance refinements.

## Objective

Select exactly one living ground unit during a live battle and click **POV** beside its selection portrait. Watch it from a smooth third-person chase camera, with ordinary battlefield UI and tactical overlays hidden and only a compact left-side statistics panel visible. Click **POV — Exit** to return to the previous tactical camera and UI. This is spectator-only: the unit continues its existing AI, orders and combat at the existing battle speed.

## Preparation

Read AGENTS.md and all required root documents, relevant visual and Sci-Fi UI authoring guides, and current source before implementation. Reuse the actual shared owners, including:

- `VISUALS/CAMERA/IsometricCamera.cs`, `UI/Shared/BattlefieldCameraControls.cs` and existing camera snapshot/restore support.
- `UI/GameplayHUD/TacticalSelectionDock.cs`, `SelectionHud.cs`, `AutoBattlerHud.cs`, Fortress Defense HUD and battle lifecycle owners.
- `VISUALS/FEEDBACK/LiveCommandOverlay.cs`, `SelectedUnitRange.cs` and command/debug overlay visibility paths.
- `GAMEPLAY/SIMULATION/UnitState.cs`, existing damage, death, kill-credit, veterancy, projectile, melee, beam and splash attribution.
- Existing world heightfield, World Paint, strategic-view, army/effect LOD and perspective/free-roam code.

Paths and implementation details are references to inspect, not permission to assume future APIs exist.

## CAMERA-POV1A — Follow camera and terrain clearance

Extend the shared IsometricCamera; do not introduce a competing battlefield camera. Use one followed identity, validated against the current battle/unit lifetime. Derive camera distance, height and look-at from authored unit dimensions, footprint, and heading rather than individual unit IDs. Use interpolated visual position where available, otherwise the authoritative position. Smooth position, heading, elevation and look-at independently of frame rate; avoid inheriting hit wobble, barrel recoil or hull tilt. Preserve heading through momentary zero facing or idle states. Perspective chase camera only in this milestone.

Maintain camera clearance above the terrain and perform a bounded camera-to-unit terrain segment check using the shared heightfield (including cliffs/plateaus). A ridge between camera and target must not hide the unit merely because the camera itself is above ground. If blocked, pull in toward the unit to a safe distance and ease outward when clear. Recheck the final smoothed pose for ground clearance and terrain occlusion; prefer immediate inward correction over smoothing through a hill. Keep minimum safe framing and a bounded fallback for extreme terrain. Do not scan soldiers or raycast against every scenery object. Terrain clearance is the required first pass; physical scenery collision is not required.

## CAMERA-POV1B — Entry, single owner, restore and lifecycle

One battle-scoped owner coordinates POV and one idempotent exit path handles button, Escape (respect existing modal/input priority), death/invalid identity, reset, battle completion, scene exit and disabling the feature. Show POV only for exactly one eligible living ground unit selected during a live battle. Existing selection permissions remain unchanged. Pin the unit lifetime, not merely its reusable slot; never silently switch to another unit when selection changes. Aircraft, structures and pre-battle deployment are excluded.

Snapshot visible and internal camera state before entry: transform, focus, current Size and targetSize, yaw/tilt, projection, FOV, near/far where changed, top-down/free-roam state, pending zoom anchor and pan/velocity/interaction state as applicable. Reuse/extend existing snapshot helpers, preserving internal zoom targets and preventing stale smoothing/input from moving the restored camera unexpectedly. Capture HUD/overlay visibility and selection identity as well. Release incompatible mouse capture, suppress ordinary pan/zoom/orbit/command inputs while following, and avoid switching the camera's underlying mode inadvertently. Restore the snapshot once, synchronize camera-control labels and toggles, and restore previous selection only if still valid. If a follow target dies, restore tactical view without selecting a reused slot. On battle end, results/modal screen takes priority over old HUD state; cleanup must not resurrect the combat HUD or override a new scene's camera. Repeated entry/exit and reset must leave no stale subscriptions or captured input.

## CAMERA-POV1C — Cinematic presentation

Add a compact **POV** button beside the existing single-unit selection portrait. While active, hide normal army counts, minimap, selection dock, targeting/deployment/command controls, camera controls, debug panels, selection circles/footprints, target lines and ordinary tactical overlays. Keep terrain, scenery, models, animations, projectile effects and battle visuals active. Reuse shared HUD visibility/input mechanisms; snapshot each relevant prior visibility state and do not free or reconstruct the normal HUD. Suppress ordinary battlefield selection and command input so the hidden interface cannot issue orders. Keep pause/modal/results and battle lifecycle handling functional. Restore prior visibility rather than blindly showing all controls. No automatic pause or simulation-speed change.

## CAMERA-POV1D — Compact left-side statistics panel

Use existing Sci-Fi UI and faction styling: restrained translucent dark background, small readable typography, subtle faction accents, no large portrait, minimal battlefield obstruction. Include an always accessible **POV — Exit** button. Refresh data at roughly 5–10 Hz, not each simulation tick or render frame; the follow camera updates independently.

Display supported, authoritative fields:

- Unit name, faction, tier, role/classification.
- Current/max health, percentage/bar; shield status separately when available.
- Confirmed kills, total actual HP damage dealt and received, simulation time alive.
- Actual movement speed (not authored maximum mislabeled as current speed), target name/distance if valid, effective attack range, and activity (moving, engaging, idle, reloading, etc.) where reliably available.
- Magazine ammunition/reload state where applicable.

Avoid fabricated stats; omit unsupported fields or label unavailable. Do not expose hidden enemy information beyond existing selection/visibility permissions. Read the current target only; no extra acquisition.

## CAMERA-POV1E — Event-driven lifetime attribution

Audit existing authoritative HP and death processing before adding counters. Existing kill-credit paths have mode and attacker-validity gates: preserve their behavior for veterancy/rewards, and define separate POV confirmed-kill statistics where necessary. Record all supported battle-lifetime events from spawn, not merely events after entering POV.

Count actual HP lost after mitigation, capped at HP remaining before the hit; exclude overkill, shield absorption, rejected damage and healing from HP damage counters. Record shield status separately. Credit a kill once on the authoritative alive-to-dead transition with a valid attributable attacker lifetime. Define and document supported target kinds (ground unit kills as the core count; any other counts separately labeled if supported), friendly/environmental damage policy, and unavailable attribution. Do not change existing combat, XP, veterancy, kill rewards or damage rules to make statistics easier.

Reuse existing compact counters or allocate bounded arrays alongside UnitState only when enabled. Reset on spawn/reuse/battle reset. Use existing stable identity/generation tokens, or a minimal lifetime token if absent, including in delayed projectile/beam sources where required to prevent stale slot credit. A delayed projectile from an earlier lifetime must not add kills or damage to a replacement unit. Credit valid delayed shots from a still-valid lifetime regardless of whether POV is active; define how dead source records are retained or ignored without misattributing them. Avoid duplicate credit across splash, secondary effects, death callbacks and legacy reward hooks. Cover projectile, melee, beam and splash routes where safe; document missing routes instead of speculative combat rewrites. Use shared event paths with no added army scans, per-unit nodes, timers or searches. This foundation may later support MVP/veteran displays, but those features are out of scope.

## CAMERA-POV1F — Perspective LOD, config and performance

The current world paint and strategic symbols depend on orthographic scale; army meshes/effects share a global LOD estimate. Explicitly audit all live consumers. Do not pass an obsolete orthographic Size into perspective decisions. Provide a bounded perspective scale estimate from FOV, viewport and actual follow distance, using existing scale helpers where suitable. Explicitly suppress strategic view/icons during follow and restore them according to the restored camera on exit. Ensure followed unit remains detailed (a bounded selected-unit override only if existing batching supports it) without forcing all 5,000 soldiers to full detail. Preserve distant scenery/army/effect budgets, hysteresis and normal-camera LOD behavior; don't add a global per-unit distance pass or break existing batches. Perspective rendering can expose more geometry; measured parity is not assumed.

Use a shared typed camera resource or existing appropriate config. Provide EnablePOV (default on), dimension-based distance/height multipliers, min/max chase distance, position/heading smoothing, FOV, terrain clearance and statistics refresh rate. Document exact resource path/defaults and restart semantics at implementation. Disable must hide entry, exit active follow safely, skip follow work and bypass new lifetime statistics collection/storage where not independently required by existing systems. Existing veterancy/rewards remain active according to their own settings.

One followed unit, no follow or panel processing while inactive, bounded terrain queries only while following. Lifetime counters, if enabled, update on existing combat events even before POV entry. Do not claim zero overhead for that event work; preserve SIM60 and assess against the 5,000-active-soldier target.

## Acceptance and owner validation

First in-game sequence:
1. Circle Infantry crossing a ridge: close framing, no underground camera or hidden subject behind the ridge, smooth recovery.
2. Monolith turning on a slope: scale-appropriate framing, smooth heading, detailed followed model without whole-army full LOD.
3. Followed unit dies: camera and prior HUD restore automatically, invalid selection cleared.

Also verify flat terrain, steep cliffs, both camera size extremes, ordinary tank combat, terrain occlusion recovery, paused/resumed battle, repeated enter/exit, Escape, camera with in-progress zoom (Size versus targetSize), prior top-down/free-roam and hidden debug state, reset/scene exit and result screen priority. Check selection eligibility (single living ground unit only), persistent original orders/simulation speed, no hidden tactical inputs and no ordinary tactical overlays during POV. Confirm one kill before POV entry and one delayed projectile kill, overkill and shields, beam/melee/splash attribution, slot reuse and disabled feature behavior. Compare close perspective with normal tactical view for army/scenery/effect LOD and performance on the same battle; owner measures FPS/SIM60, not inferred from a successful build.

## Delivery

Implement only after owner authorization, in dependency order; keep each phase reviewable. Follow minimal validation policy: focused source/diff review and one basic dotnet build if practical, with extended Godot gameplay/performance acceptance left to owner. Record actual changes, supported statistics attribution, limitations, config and owner checks here, update relevant feature docs and append one concise devlog entry in the implementation commit. Push to main unless directed otherwise.

## Deferred extensions

First-person/turret cameras, free orbit, user-adjustable chase distance, aircraft, automatic cinematic switching, battle highlights, replays, manual unit control and weapon aiming. No new combat mechanics or broad camera rewrite.
