# ADR-069: Community Modding Platform and Removal of Gameplay Hardcodes

- **Date**: 2026-12-08
- **Status**: Accepted
- **Scope**: `contracts/` (`WireProtocol`, `CommandFeedbackCode`, `CommandFeedbackTokens`), `engine/` (`Carbon.Configuration/Merging`, `Carbon.Configuration/Modding`, `Carbon.Configuration/Modding/Scripting`, `Carbon.Items`, `Carbon.Combat`), `server/` (`Carbon.Infrastructure`, `Carbon.Infrastructure.Config`, `Carbon.Application`, `Carbon.Host`), `desktop/` (`Carbon.Desktop.Abstractions`, `Carbon.Desktop.Audio`, `Carbon.Desktop.Networking`, `Carbon.Desktop.VectorArt`, `Carbon.Desktop.Rendering`, `Carbon.Desktop.Hud`, `Carbon.Desktop`), `graphics/` (`Carbon.Graphics.Audio`), `resources/config/` (`skills.json`, `npcs.json`), `examples/mods/crimson_relics/`, `docs/modding/`

## Context

Carbon runs natively AOT-compiled (`PublishAot = true`, ADR-003) on both server (`Carbon.Host`) and client (`Carbon.Desktop`). Consequently, C# plugin DLL loading (`AssemblyLoadContext`, reflection-based deserializers, runtime IL emit) is unsupported and unsafe. Meanwhile:
1. Carbon already ships 23 server-authoritative config JSONs, FNV-1a manifest syncing (`GameConfigStore` / `ConfigSyncClient`, ADR-014), vector `.cvg.json` art, `.ogg` + `audio.json` cues, `.png` sprite VFX, and `.ini` localization.
2. However, skills (`SkillCatalog`), friendly NPCs (`WorldActorCatalog`), status visual masks, boss identity checks, and client asset loaders still contained hardcoded C# tables or single-directory lookups with no mod pack overlay pipeline.

## Decision

- **D1 — Three-Tier AOT-Safe Modding Architecture (`mods/<mod>/` folders and `.zip`/`.cpack` archives)**:
  1. **Tier 1 (Content / Data Packs)**: `config/*.json` overlays merged atomically into `GameConfigStore` via AOT-safe `ConfigJsonMerger` (`JsonNode` deep-merge + `$replace` / `$append` / keyed upsert & `$remove` rules), then canonicalized, hashed, and automatically synced to connecting clients over the existing `ConfigManifest` / `ConfigDocument` stream (ADR-014).
  2. **Tier 2 (Layered Resource Packs)**: Client asset loaders (`VectorArtLibrary`, `AudioCatalog` + `OggAssetSource`, `SpriteVfxLibrary`, `LocaleCatalog` + `GameText`) layer active mod `assets/{art,audio,vfx,localization}` cleanly over the shipped `resources/` base assets.
  3. **Tier 3 (Sandboxed Server Behavior Scripts)**: Declarative `.script.json` event rules executed safely by `ScriptRuntime` (`IScriptContext`) on the authoritative server (`on_world_start`, `on_player_join`, `on_command`, `on_monster_killed`, `on_night_start`, `on_blood_moon_start`), with bounded per-event step budgets (`MaxStepsPerEvent = 64`), zero runtime IL/reflection, and no untrusted code executed on clients.
- **D2 — Security & Archive Sandboxing**:
  - `ModDiscovery` enforces `[a-z0-9_]{2,48}` manifest IDs, topological dependency sorting, duplicate/cycle detection, zip-slip canonical path verification, 32 MiB archive size limit, 512 file cap, and strict extension allowlisting (`.json`, `.ini`, `.ogg`, `.png`, `.txt`, `.md`).
- **D3 — Hardcode Removal (`skills.json`, `npcs.json`, Declarative Visuals & Ranks)**:
  - Extract all 15 built-in skills to `resources/config/skills.json` with declarative `Tier2CleanseEffects` / `Tier3BonusEffectKey` / `Tier3BonusEffectLevel`, and embed + sync them from `ServerGameConfig` → `MultiplayerSession.ApplyConfigCatalog`.
  - Extract all 8 friendly NPCs to `resources/config/npcs.json` (`NpcCatalog`), embed + sync them, and replace hardcoded boss-archetype switches with `meta.Rank == MonsterRank.Boss`.
  - Add optional `VisualEffect` (`ActorVisualEffectMask`) on `StatusEffectDefinition` so custom status effects declare their visual overlay without editing C# switch tables.
- **D4 — Commands & Wire Protocol v24**:
  - Add `/mods` command (`CommandFeedbackCode.ModList = 80`) and dynamic mod slash commands (`ModScriptMessage = 81`).
  - Bump `WireProtocol.Version` from `23` to `24`.

## Consequences

- Community creators can ship weapons, consumables, recipes, skills, monsters, boss tables, spawns, NPCs, vector rigs/icons, SFX, localization, and server-side custom commands/events in self-contained folders or `.zip`/`.cpack` archives while keeping 100% Native AOT compatibility and zero hot-path allocations.

## Note (prompt 229)

- A mod command belongs to one mod; two mods under one name are refused at load.
- `requiredPermission` is asked for each rule when the command runs. A rule without one asks for `command.mods`. The command is listed for whoever may run at least one of its rules.
- A `null` in a script where a value is required, a rule or action entry included, refuses the script.
- A mod cannot overlay `roles.json`.
