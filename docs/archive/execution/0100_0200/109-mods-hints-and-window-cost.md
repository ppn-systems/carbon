# 109 — Mods load as the guide says, two hints, and three costs of the client

> **Type:** fix
> **Scope:** `client`, `engine/configuration`, `modding`
> **Depends on:** 86 and 96
> **Declared paths:**
> - `desktop/**`, `tests/desktop/**`
> - `engine/Carbon.Configuration/**`, `tests/engine/**`, `tests/server/**`
> - `examples/mods/**`, `docs/modding/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `docs/performance.md`, `docs/villages-and-traders.md`, `docs/quests.md` (only what a task makes untrue)

## Context

A fourth audit read traders, quests, mods and the cost of a frame; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompts 97 (messages), 98 (shared rules), 101 (menus), 102 (window layout, codex pages) and 105 (text fields) edit `desktop/` at the same time, 100 the answer to a sold-out item, 106 the skills of the sample mod: keep edits narrow in the types you share.

## Findings

1. Verified: an open trader window stays at "Restock in 0:00" with the old stock. The server sends stock only when asked, and `TradeInteraction.Sync` does not ask when the time is up.
2. Verified: the quest `first_night` says "Stand by your bed and lie down". The only way is the rest key (T), which no text near the bed or in the quest names.
3. Verified: `DefaultMergeKeyPolicy` finds fuels by `itemCode` and lairs of land bosses by `boss`; the documents use `item` and `monster`. An overlay that changes coal is appended, and the server refuses to start ("listed twice"); one that changes a lair adds a second one, and `$remove` does nothing.
4. Verified: no code places an NPC that a mod adds. The sample mod's description and the guide promise the Relic Scholar.
5. Verified: `ConfigJsonMerger` appends every array without a key to the one of the base game, also a recipe's `ingredients`. The guide does not say so.
6. Verified, cost estimated: every journey to another world writes one explored map and reads the next one in the frame (`ExploredMapArchive.BindWorld`): about 5 MB for 1,000 chunks, compressed and unpacked. Prompt 86 moved only the save every 8 s.
7. Verified, size estimated at 1 to 1.3 KB a frame: `CodexCompendiumPage`, `CodexBestiaryPage`, `CodexModalWidget` and `CharacterSheetModalWidget` build their texts anew in every frame while they are open, against core rule 4.

## Tasks

1. When the time is up, the window asks once and shows the new stock. The basket follows it. The wandering trader's window counts to its departure, as today.
2. The quest names the rest key as the player has bound it, in both languages.
3. An overlay changes or removes a fuel and a lair by the names the documents use. A test goes through every array of the shipped documents that holds objects and says by which key it merges, or that it is appended.
4. The guide says in both languages that `npcs.json` changes existing people and places no new ones, and that other arrays are appended unless the object around them says `"$replace": true`. The sample mod promises no Relic Scholar.
5. A journey costs the frame no compression, no unpacking and no disk. The map of the new world appears when it is read; what was seen meanwhile stays. Nothing is lost when a player travels back at once, travels twice, or quits right after a journey.
6. The four windows allocate nothing in a frame in which nothing changed. They follow a change of language, selection, discovery and bag at once.

## Constraints

- No wire, schema or config change. The file of the explored map keeps its format.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 5 holds the worker back and shows that `BindWorld` returns first, and that a map written and read again is the same after two quick journeys.
- [ ] Task 6 has an allocation test for each window.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Placing people that a mod adds.
- The mastery cards: prompt 106.
