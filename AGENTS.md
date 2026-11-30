# AGENTS.md — Godot Massive RTS

## Mandatory reading for AI agents

Any AI agent asked to read this file **must also open and read all three documents in full** from the root of the repository on the branch it is working from, before proceeding with the task.

1. [README.md](README.md) for the main project overview, architecture and current development state.
2. [CodePreferences.md](CodePreferences.md) for the owner's coding, validation and Git workflow requirements.
3. [endgoal.md](endgoal.md) for the long-term design direction.

This requirement applies every time an AI agent is asked to read `AGENTS.md`, including for read-only tasks, reviews and small edits. Read the actual files. Prior conversations, cached summaries and feature-level READMEs do not satisfy this requirement.

If any of the three files cannot be accessed, report which file is unavailable and resolve access before continuing with the task.

Apply the relevant guidance from all three documents. Read any additional feature documentation required by the task and check the current source before making implementation decisions.

## Sci-fi UI cosmetics

For glowing frames, buttons and sliders, read [UI/SciFi/README.md](UI/SciFi/README.md) and reuse the shared components and styling API.

## Building authoring

Before adding or migrating a building, read [Building Authoring](WORLD/BUILDINGS/BUILDING_AUTHORING.md) and the linked tower implementation standard. Reuse catalog capabilities for compatible buildings.

## Unit creation

Before adding or materially changing any ground unit or aircraft, read the [Unit Creation Standard](GAMEPLAY/UNITS/UNIT_IMPLEMENTATION_STANDARD.md) in full and follow its numbered creation requirements and technical reference. Read the linked [visual authoring guide](VISUALS/authoring.md) and inspect the closest live unit. New compatible ground units require LOD0/1/2, an appropriate strategic symbol, explicit tags, canonical previews and applicable cosmetic effect LOD integration; every unit requires a recorded assessment of all creation items. Do not silently skip unsupported features or expand scope into unapproved infrastructure, balance or mode unlocks. The standard Tank is the reference for adaptive ground visuals.
