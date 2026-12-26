# 98 — Give the rules that the feature prompts duplicated one home each

> **Type:** refactor
> **Scope:** `client`
> **Depends on:** 82 and 89 to 94
> **Declared paths:**
> - `desktop/**`, `tests/desktop/**`
> - `contracts/Carbon.Contracts.Social/OfferLifetimes.cs`
> - `engine/Carbon.Combat/**`, `engine/Carbon.Items/Crafting/**`, `engine/Carbon.Progression/Characters/CharacterProgressionState.cs`, `tests/engine/**`
> - `server/Carbon.Application/World/PlayerTrade/PlayerTradeService.cs`, `server/Carbon.Application/World/Duels/DuelService.cs`, `server/Carbon.Application/World/Inventory/InventoryCommandService.cs`, `tests/server/**`
> - `tests/architecture/**` (only allowlist entries that this change makes stale or needs)
> - `docs/*.md` (only what a task makes untrue)

## Context

Prompts 86 to 94 were written in parallel. An audit read their merged tree and found rules that now stand in two or more places, some already different. Prompts 97 (messages, toasts), 101 (menus, reconnect) and 102 (window layout, forge selection) edit `desktop/` at the same time; keep edits narrow in `ActionSession`, `InventorySession`, `MultiplayerSession`, `AuctionModalWidget` and `ForgeAnvilModalWidget`. Prompts 95, 96, 99 and 100 work in `server/`.

## Findings

1. Verified: an item card is filled and drawn in `ItemHoverCard`, `AuctionTooltip`, `MailTooltip` and `PlayerTradeModalWidget`. They differ already: a weapon hovered in the bag or the crafting window is compared with the held one, but not at a trader, in a chest, the guild vault, the auction house, a letter or a player trade. Armor is compared everywhere. `ItemHoverCard` finds the value line by comparing strings.
2. Verified: "the first press asks, the second acts" is written in `LeaveConfirm`, `AbandonConfirm`, `PartyInteraction.AskOnce`, `GuildVaultInteraction` and the auction, mail and treasure confirmations. The first two ignore a second press within 0.4 s. The others do not, so a double click leaves the party, removes a member, hands over the lead, cancels a listing whose fee is not returned, or donates gold for good. `GuildVaultInteraction` also remembers the button, not the amount: when the guild gains a level between the presses, the second one donates the whole next level.
3. Verified: which held item waits for the potion cooldown is decided in `ItemUseRules.WaitsForPotionCooldown` (by `food.json`) and in `ActionSession` (`IsPotionCooling`, `IsMeal`, by the `food` tag).
4. Verified: `PlayerTradeService`, `DuelService` and `GuildWarRules` declare the lifetimes that `OfferLifetimes` holds. Only a test keeps them equal.
5. Verified: the craft limit 64 stands in `CraftPlan`, `InventorySession` and `InventoryCommandService`; the comment in `CraftPlan` names the wrong class.
6. Verified: `GameplayCommandSender.SendSkillTrainingAsync` has no caller. `SendBuildPermissionUpdateAsync` and `CharacterProgressionState.IsSkillUnlocked` have only tests.

## Tasks

1. One type fills and draws an item card in every window that shows one, and every window compares weapons and armor alike. The value line is left out by a parameter.
2. One type decides "ask, then act" for actions that cannot be undone. A second press within 0.4 s does nothing and the question stays. An answer counts only for what was asked: a changed amount or target asks again. Two-button dialogs, such as deleting a world, stay as they are.
3. One rule says what waits for the potion cooldown, for the hotbar and for the use.
4. The server and the engine take the lifetimes from `OfferLifetimes`. `engine/` may reference `contracts/`; no other edge is new.
5. One constant holds the craft limit, where client and server both reach it.
6. Delete the unused members; tests that used them call what the game calls.
7. Run `tools/audit/find_duplicate_rules.py` over `desktop/`. Merge what the prompts since 83 added and that is the same rule; list the rest in the PR.

## Constraints

- Only two things change for the player: weapon comparison in the six windows, and double clicks in task 2.
- No wire or config change, no change of a value.
- A shared type sits in the lowest layer that all its users reach.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] A test per window shows the weapon comparison; a test per confirmation shows that a double click does not act.
- [ ] The PR lists each rule, its one home and the copies removed.
- [ ] The solutions also build in Debug.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Dead code under `server/`: prompt 96.
- New windows, new confirmations, or a new look for the item card.
