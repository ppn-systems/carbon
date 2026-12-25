# 129 — Quest chapters 6 to 10

> **Type:** feat
> **Scope:** `resources`
> **Depends on:** none
> **ADR:** ADR-121
> **Declared paths:**
> - `resources/config/quests.json`
> - `engine/Carbon.Progression/**`
> - `server/**`
> - `desktop/**`
> - `contracts/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

The quest book ends at the first boss, and three things in the present chain are wrong or unexplained.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **A mod that replaces the quest chain moves every saved character to the wrong quest.** Verified by reading: CharacterQuest.cs stores only Completed, Accepted, Progress and Hidden, and QuestService indexes Catalog[state.Quest.Completed]. quests is not a keyed array in docs/modding/README.md, so reordering it needs $replace. ADR-107 D8 asks for the current quest, progress and count to be saved, and no id is saved. It only affects servers that change the chain mid-save.
  Fix to start from: Persist the current quest id and resolve the index from it at load. If the id is gone, reset Accepted and Progress. This needs a column in both SQL stores.
- **The first-night quests need a builder's hammer, rope and plant fiber that the game never mentions.** Verified by reading: Characters start empty (CharacterCreator.cs). quests.json gives no hammer or rope before first_fire, and the quest texts never say how to get a hammer or fiber (en.ini first_blade and first_fire). The claim is overstated. The goal and text do name a hammer. wood_hammer is a station-less recipe in the crafting window (recipes.json), as is rope (3 plant_fiber). The plant_fiber hint says to twist it into rope. Dry bushes grow in the plains (BiomePropTables.cs) and slimes drop fiber.
  Fix to start from: Rewrite the vi and en first_blade and first_fire texts to name dry shrubs, fiber, rope and the hammer recipe. Optionally add wood_hammer to the first_hunt reward. No chapter-walking test or new quest is needed.
- **Quest 'Reach level 15' asks for a level the game never shows.** Verified by reading: QuestService.cs advances the Realm goal with GetEquivalentStage(Power). The only client use of the stage is CharacterStatsPreview.cs, for stat math, and no widget draws that Level. 'Lv.' appears only on monster nameplates and target frames. Mitigation: the quest tracker shows the progress count toward 15, so the player sees it rise, but cannot find it on the character sheet.
  Fix to start from: Draw the stage as 'Level N' on the character sheet beside Power and realm, using the value CharacterStatsPreview already computes.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Part 2, ADR-121 amends ADR-107.
- 30 quests, six per chapter. 6 'Mastery' (levels 15-30): sockets, enchanting, farm, pet. 7 'The Tower' (25-45): floors 5, 10, 15. 8 'Together' (35-55): rift tier 1 and 5, world boss, guild defence. Every group goal must have a solo quest beside it in text, but the chain stays linear, so ask only for things one player can reach: rift needs 2 players, therefore rift and world boss quests may be skipped with a 'skip' action that pays nothing. 9 'Far lands' (50-65): bosses by name, tier 5 gear. 10 'Storm' (65-80): tier 6 gear, tower floor 30, level 80.
- Goal kinds appended after Boss = 11: TowerFloor = 12, RiftTier = 13, WorldBoss = 14, Socket = 15, Harvest = 16 (a crop from an own plot), Tame = 17. TowerFloor and RiftTier count the stored best at once, as Realm does; the others count from acceptance.
- Rifts give no quest progress today (docs/rifts.md); only the RiftTier goal is the exception.
- Report deeds where they succeed through OnPlayerDeedLocked, including from the tower and rift worlds.
- Rewards: gold at most 20 minutes of hunting at the level, items from existing codes. The whole of chapters 6-10 is worth about 15 hours of hunting.
- Move 'alchemist' (needs bone dust) after 'bone_hunt'.
- The save is a completed count. Test: a character at 25 sees quest 26 open.
- Text in vi and en for each quest.

Stays out: branching quests, new NPCs, markers (package map-and-way-finding).

- The save keeps the id of the current quest beside the number of finished ones; a character whose quest is gone starts the quest at that place anew.
- The economy model for quests is built in prompt 121 at the same time; check the rewards by your own arithmetic and show it in the PR.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.
4. Write ADR-121 before the code it covers and mark it Accepted (the owner delegated the decision).

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
