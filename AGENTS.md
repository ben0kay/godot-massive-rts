# AGENTS.md — Godot Massive RTS

## Mandatory reading for AI agents

Any AI agent asked to read this file **must also open and read all three documents in full** from the root of the repository on the branch it is working from, before proceeding with the task.

1. [README.md](README.md) for the main project overview, architecture and current development state.
2. [CodePreferences.md](CodePreferences.md) for the owner's coding, validation and Git workflow requirements.
3. [endgoal.md](endgoal.md) for the long-term design direction.

This requirement applies every time an AI agent is asked to read `AGENTS.md`, including for read-only tasks, reviews and small edits. Read the actual files. Prior conversations, cached summaries and feature-level READMEs do not satisfy this requirement.

If any of the three files cannot be accessed, report which file is unavailable and resolve access before continuing with the task.

Apply the relevant guidance from all three documents. Read any additional feature documentation required by the task and check the current source before making implementation decisions.

## Lessons learned reference

Consult [lessons-learned.md](lessons-learned.md) for relevant past regressions and their resolutions before modifying related systems. Use it as a reference during source review and add concise entries when requested by the owner. The existing mandatory reading and minimal validation policy remain unchanged.

## Sci-fi UI cosmetics

For glowing frames, buttons and sliders, read [UI/SciFi/README.md](UI/SciFi/README.md) and reuse the shared components and styling API.

## Building creation

Before adding or materially changing a building, read the indexed [Building Creation Standard](WORLD/BUILDINGS/BUILDING_AUTHORING.md) in full and the linked tower technical standard and visual guide. Inspect the nearest live provider. Compatible new buildings require canonical LOD0, authored Reduced/Minimal meshes for all relevant components and variants, consistent faction palette, strategic representation and editor previews, with applicable gameplay/effect registration. Account for every requirement; do not silently skip unsupported capabilities or expand scope. Twin Minigun is the provider/LOD reference.

## Unit creation

Before adding or materially changing any ground unit or aircraft, read the [Unit Creation Standard](GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md) in full and follow its numbered creation requirements and technical reference. Read the linked [visual authoring guide](VISUALS/authoring.md) and inspect the closest live unit. New compatible ground units require LOD0/1/2, an appropriate strategic symbol, explicit tags, canonical previews and applicable cosmetic effect LOD integration; every unit requires a recorded assessment of all creation items. Do not silently skip unsupported features or expand scope into unapproved infrastructure, balance or mode unlocks. The standard Tank is the reference for adaptive ground visuals.

## Shared visual effects

Before adding or materially changing effects for a unit, projectile or building, read [VFX Authoring](VISUALS/VFX_AUTHORING.md) in full. Reuse existing typed style resources and shared providers for color, size, intensity, duration and other supported variants; do not duplicate shaders, pools or renderers for a cosmetic change. Check actual emitter support, preserve gameplay radii and timing, use shared budgets/LOD, and report any missing authoring hookup rather than assuming a planned API exists.

## Scenery creation

Before adding or materially changing scenery, read the [Scenery Authoring Standard](WORLD/SCENERY/SCENERY_AUTHORING.md) in full and inspect the closest live provider.

## Battlefield lighting and materials

Before adding or materially changing battlefield meshes, materials or lighting, read [Lighting and Material Authoring Standard](VISUALS/RENDERING/LIGHTING_AUTHORING.md). Reuse the existing BattlefieldLighting controller, shared lighting helpers and appropriate production finish. Preserve current unit satin glint, natural pine reference, global controls, colour/data packing, LODs and true emission. Do not copy lighting formulas, add per-asset night brightness workarounds or force deliberate baked/FX compatibility paths into a lit shader. Follow the relevant unit, building, scenery and VFX standards as well.
