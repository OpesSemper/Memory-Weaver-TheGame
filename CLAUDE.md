# Memory Weaver

Anime-style action RPG for PC (Unity, C#, URP) with Rust rules logic and Blender art.
Development process comes from Claude Code Game Studios (MIT, `.claude/GAME_STUDIOS_LICENSE`,
upstream commit abc0de79, v1.3.0). Settings are in `project.yaml`.

Reply to the user in Thai.

## When rules conflict
1. The user
2. Safety and novel canon
3. The project instructions of the claude.ai project
4. This file
5. Game Studios defaults under `.claude/`

## Layout (overrides the template's `src/`)
- Unity project: `Game/` (code in `Game/Assets/MemoryWeaver/`)
- Tests: `Game/Assets/MemoryWeaver/Tests/EditMode/` and `PlayMode/`
- Rust rules plugin: `Native/`
- Blender scripts: `Tools/Blender/`
- Never create `src/` or a root-level `Assets/`.

## Approvals and git
- Ask the user before: canon or story changes, main game design, visual masters, sound
  direction, spending or buying assets or services, publishing, merging.
- Work on a short-lived branch, use Conventional Commits and open a pull request. Committing
  to that branch needs no separate approval (this replaces "No commits without user
  instruction" and "May I write?" in the template).

## Content rules
- This repository is public. No story spoilers, protected reveals or novel text in it.
  `design/narrative/` and `design/levels/` are git-ignored; GDDs in `design/gdd/` describe
  mechanics only.
- Romance only between characters who are both 18 or older.
- Continent of the Ninth is a reference for combat feel only; copy nothing from it.

## Models
Match model and effort to severity: P0 Opus xhigh, P1 Opus high, P2 Sonnet high,
P3 Sonnet medium. Nothing below Sonnet.

## Engine reference
The pinned notes are for Unity 6.3 LTS and the project uses 6000.7.1f1. Check APIs newer
than 6.3 against Unity's own documentation.

<!-- ENGINE-REFERENCE-IMPORT -->
@docs/engine-reference/unity/VERSION.md

## Framework rules
@.claude/docs/coordination-rules.md

@.claude/docs/coding-standards.md

Read `.claude/docs/context-management.md` when needed. `production/session-state/active.md`
is the session checkpoint.
