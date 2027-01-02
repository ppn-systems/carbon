# 446 — Quests that ask for a choice, and deeds worth telling

> **Type:** feat
> **Scope:** `engine/progression`, `server/quests`, `contracts/adventures`
> **Depends on:** none. Runs beside 444 and 445; whoever is merged second takes `master` in. 447 (the quest window) starts after this one and 445.
> **Declared paths:**
> - `engine/Carbon.Progression/**`
> - `engine/Carbon.Economy/Rules/QuestPowerRule.cs`
> - `contracts/Carbon.Contracts.Adventures/**`
> - `server/Carbon.Abstractions/**`
> - `server/Carbon.Application/Data/Stores/Identity/CharacterStore.cs`
> - `server/Carbon.Application/Data/Tables/Identity/Character.cs`
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Handlers/Adventures/**`
> - `server/Carbon.Runtime/Networking/Sinks/Economy/**`
> - `app/Carbon.App.Abstractions/World/Activities/Runs/**`
> - `app/Carbon.App.Networking/Player/Activities/**`
> - `app/Carbon.App.Hud/Activities/Quests/**`
> - `resources/config/quests.json`
> - `resources/localization/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/quests.md`

## Context

ADR-223 (accepted) gives the quest chain a story. This is its first part: the rules, the wire, the save and the chain itself. The quest window comes in 447, the story's words in the two prompts after it. The chain is playable after this prompt.

## Findings

- Verified: the chain is `quests.json`, read by `QuestCatalog` and resolved by `QuestRules.Compile`. `QuestGoalRules` and `QuestChainRules` are asked by server and client. `QuestHandIn.TryHandInLocked` pays and passes on in one step; `CharacterQuest` is saved with the character's row.
- Verified: the deeds to count are already announced as achievements: `AchievementDeed.OutpostFreed` (`OutpostFreedNews`), `TreasureFound` (`TreasurePrize`), `BountyClaimed` (`BountyClaimAftermath`). `PlayerDeeds` holds both roads. No deed exists for opening the chest of a sea place (`World/SeaPlaces`).
- Verified: six quests use `QuestGoalKind.Realm`, and `Carbon.BalanceSim` (`QuestLine.DueLevels`, `QuestRewardModel`) reads the level of every quest from them.
- Verified: a directory whose tables differ is refused by `DatabaseGuard.MapOpenFailure`.

## Tasks

1. **Goal kinds.** Add `Outpost = 18`, `Treasure = 19`, `Bounty = 20`, `SeaChest = 21`, all without a target. An outpost counts for each fighter told of its fall, a treasure and a bounty as their achievements do, a sea chest for whoever opens one that was filled by the fall of its guards; the same filling counts once for a player. Delete `Realm` with everything only it needs, `QuestGoalSource.Level` included. `Sleep` takes the optional target `inn`, which counts only a bed of a wayfarer inn (`InnSites`).
2. **Choices.** A quest may have a `choice`: one of `first_ember`, `confession`, `embers`, `root_fire`, each with two options, `1` and `2`. An engine type holds the four answers of a character (0 is not answered), and the rules that say whether an answer is due, allowed or already given. `TurnInQuest` carries the answer as one byte. The server refuses, and changes nothing, when one is missing, unknown, or sent for a quest without a choice. The answer is saved in the character's row in the same step as the reward and the next quest, and `QuestChangedEvent` carries all four.
3. **Fields for the story.** `QuestDefinition` gets `speaker` (an NPC code, checked at the start of the server), `scene` (a lower_snake id, or empty) and `recommendedLevel` (1 or more, never falling along the chain; it stops nobody).
4. **The chain.** Remove and add the quests of the table in ADR-223 D10, so that each chapter keeps its number of quests and its sums of gold and Power. Ids of the new ones:

   | Chapter | New ids | Goal |
   | :--- | :--- | :--- |
   | 4 | `bones_badge`, after `bone_hunt` | Talk, `master_blacksmith` |
   | 5 | `board_work`, `keeper_words`, before `report_elder` | Bounty 1; Talk, `shrine_keeper` |
   | 6 | `land_breathes`, last | Outpost 1 |
   | 7 | `buried_night` after `tower_five`; `tower_asks`, last | Treasure 1; Talk, `tower_keeper` |
   | 8 | `together_outpost`, right before `together_boss` | Outpost 1 |
   | 9 | `far_boat`, `far_chest`, before `far_titan` | Craft the Wooden Boat; SeaChest 1 |
   | 10 | `storm_inn` before `storm_overlord`; `storm_elder`, the last quest of all | Sleep at an inn; Talk, `elder` |

   `first_fire` to `first_boss` and the rest keep their ids. Give every quest a `speaker` and a `recommendedLevel` that follows the levels the removed quests named. Write plain words for the new quests in both languages; the story prompts replace them. No shipped quest has a `choice` or a `scene` yet.
5. **The simulation** reads `recommendedLevel` where it read `Realm`, and judges the chain by the same limits.
6. **The client** keeps working: the book shows the new goals with a fitting picture, `QuestGuide` marks the nearest village for a bounty and nothing it cannot know, the answers reach `QuestView`, and the client sends 0 for now.
7. **Tests**: each new kind counts by its real deed through the world and not by a neighbour of it; a hand-in with a missing, unknown or uncalled-for answer pays nothing and moves nothing; an accepted one is still there after the store is opened again; no answer changes later; the whole chain can be played through (`QuestPlaythroughTests`); chapter sums of gold and Power are as before.
8. Bring `docs/gameplay/quests.md` up to date.

## Constraints

- The owner wants no compatibility with what was saved or sent before, and no version numbers raised: `DatabaseGuard.Version`, `WireProtocol.Version` and the document's `version` stay. No code reads an old row, an old chain or an old packet, and no quest id is mapped to another.
- A quest that needs other players can still be skipped, with a solo quest right before it. A quest with a choice can never be skipped.
- Deeds are announced under the world lock and allocate nothing. Inside a rift only the rift's tier counts.
- The answers of a character go to that player alone.
- Wrong result to avoid: paying first and refusing the answer afterwards, or saving the answer apart from the reward.
- A reward gives the same gold, Power and items whatever the answer.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -n "QuestGoalKind.Realm"` finds nothing.
- [ ] `quests.json` holds 55 quests, five in each of chapters 1 to 5 and six in each of 6 to 10, and the ids of ADR-223 D10 are gone.
- [ ] The tests of task 7 pass, and fail when the change is reverted.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The window for choices and scenes, the story's words, titles and the ending letter.
- The side stories of ADR-223 D12.
- Balance numbers outside the quests.
