# 106 — Skills, meals, gear and speed do what the client shows

> **Type:** fix
> **Scope:** `server/world`, `client`, `engine/progression`
> **Depends on:** 95 and 96
> **Declared paths:**
> - `server/Carbon.Application/World/**`, `tests/server/**`, `tests/shared/**`
> - `engine/Carbon.Progression/**`, `engine/Carbon.Survival/**`, `engine/Carbon.Prediction/**`, `engine/Carbon.Items/**`, `tests/engine/**`
> - `desktop/Carbon.Desktop.Networking/**`, `desktop/Carbon.Desktop.Abstractions/**`, `desktop/Carbon.Desktop.Hud/Character/**`, `tests/desktop/**`
> - `resources/config/food.json`, `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `examples/mods/crimson_relics/**`, `docs/modding/**`
> - `docs/*.md` (only what a task makes untrue)

## Context

A fourth audit read combat, survival and prediction; a second reader confirmed each finding, by reading only. Reproduce each in a test first. Prompts 97, 98, 101, 102 and 105 edit `desktop/`, prompts 99, 100, 103, 104, 107 and 108 `server/Carbon.Application/World/` at the same time: keep edits narrow in `ActionSession`, `AuthoritativeWorld` and the skill windows.

## Findings

1. Verified: `RecomputeDerivedStats` alone rebuilds `PlayerState.Stats`, the enchant sums and the look others see. Chests, shops, auctions, letters, the guild vault, crafting and pickups change the held slot and call only `MarkCharacterDirtyLocked`. A character that puts an enchanted weapon into a chest keeps its crit, attack speed, mana and lifesteal for the next weapon or bare hands. A weapon crafted into the selected slot gives nothing until another slot is selected. The character sheet shows other numbers, because the client computes its own.
2. Verified: mastery cards compute `base * (1 + ratio * (rank - 1))` from `skills.json`; the server uses `SkillMasteryPolicy`. At rank 7 the card says +145 % for Unarmed and the fight gives +126 %; Blade and Bow 93 and 84, Arcane Focus 110 and 98, Axe and Pickaxe 93 and 70.
3. Verified: a card shows `ProcChance`; the server adds 0.15 for each visual tier above the first (`SkillStatusService`, `PlayerActionService`). The card is 15 points low from rank 3 and 30 from rank 6.
4. Verified: the texts of Shadow Dash promise haste, but it causes bleeding. Those of Iron Aegis promise a cleanse and resistance, but it heals, raises regeneration and gives haste at tier 3.
5. Verified: `cavern_mushroom_stew` and `spiced_hunter_roast` have a nutrition of 0.55 and 0.75. The food bar counts to 100 and every other food gives 5 to 60.
6. Verified: `SurvivalService.ConsumeEatenItemLocked` applies health, mana and stamina only. The Hearty Meal effect that these two meals promise is given on the potion path, which no food reaches, so nobody can ever have it.
7. Verified: the server multiplies speed by `NeedsSystem.GetMoveScale` (hunger, tiredness, food poisoning) and `MovementSession` does not. At a factor of 0.8 the two drift by 1.2 px a tick against a threshold of 2 px, so a hungry player is pulled back all the time.
8. Verified: a standing player whom the server moves by less than 64 px (Earthshatter Slam, a dash that a wall ends, the push of a duel blow) sees it up to 2.5 s later: `PredictionReconciler` has already used the acknowledged tick.
9. Verified: `AbilityInputEncoding.EncodeSkill` knows the ids 1 to 109 and gives 0 for any other, and 0 means hotbar slot 1. A mod's skill with a higher id spends predicted mana and then uses the item in slot 1, a potion or a scroll too. The sample mod's Crimson Rend has the id 9101.

## Tasks

1. When the held or a worn item changes, by whatever way, stats, enchants and look follow in the same tick, and the client gets its stats. A bag change that leaves them alone, such as arrows, wood or wear, causes no rebuild and no message.
2. Every mastery card and tooltip shows, for this rank and the next, what the server gives. One function holds the numbers.
3. Card and server take the chance from one function.
4. The texts of both skills say what they do, in both languages.
5. The two meals feed 55 and 75. A test keeps every shipped food at 5 or more.
6. A finished meal gives its effect and its cleansing as a potion does, from one method.
7. The client predicts the slow-down of hunger, tiredness and food poisoning with the server's function, on foot and mounted; none in creative mode.
8. A standing player sees a displacement with the next state that arrives, smoothed like other corrections. Nothing changes for a player who moves.
9. A skill that cannot be sent is not cast: no mana, no cooldown, no message. Loading refuses an active skill whose id is above 109 and names it. Crimson Rend gets a free id, and the modding guide names the range.

## Constraints

- No wire change. No balance change besides task 5: where card and server differ, the card follows the server.
- The tick and the frame allocate nothing new.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The test of task 1 covers putting away and taking out through a chest, a sale, crafting and a pickup, and counts messages for a change that leaves the held item alone.
- [ ] The test of task 2 compares card and server for every mastery at ranks 1 to 7.
- [ ] The test of task 7 lets client and server walk for five seconds in each state and counts no correction.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A wider field for skill ids.
- Item cards: prompt 98. Window layout: prompt 102.
