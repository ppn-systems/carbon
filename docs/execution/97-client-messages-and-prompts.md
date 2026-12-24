# 97 — Make the client's messages true, readable and shown once

> **Type:** fix
> **Scope:** `client`
> **Depends on:** 86 and 89 to 94
> **Declared paths:**
> - `desktop/**`, `tests/desktop/**`
> - `tests/server/Carbon.Host.Tests/**` (only the loopback test of finding 14)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `server/Carbon.Application/Identity/AuthService.cs` (one comment)
> - `docs/*.md` (only what a task makes untrue), `docs/screenshots/**`, `tools/screenshots/**`

## Context

Prompts 86 to 94 were written in parallel. An audit read their merged tree. This prompt holds messages and prompts that are wrong. Prompts 98 (duplicated rules), 101 (menus, reconnect) and 102 (window layout, other HUD cards) edit `desktop/` at the same time. Each finding was confirmed by a second reader, by reading only: reproduce it in a test first.

## Findings

1. `HudLayout.GetToastTop` and `HudColumn.TreasureTrackerTop` start at the same place, so toasts lie on the treasure, boss, quest and bounty cards and both texts mix. Text is drawn after all boxes, so order does not help. With every card shown there is no room below them at 1280x720.
2. `ToastFeedWidget.Push` drops the oldest toast beyond `MaxToasts`: five item gains remove "Your bag is full" from "Take all" before it can be read.
3. `InventoryGainTracker` restarts its quiet window on each change, so a steady stream (`ChestBulkTransfer`, 54 stacks) announces nothing for seconds, then everything at once.
4. The same tracker calls any exchange of one item between forge levels the forge's work: trading a +0 sword for a +3 one says "Forged!", and the reverse says nothing.
5. A fish landed with a full bag raises two bag-full toasts (`FishingSession`, `RefusalNotices`).
6. `GuildWarInteraction` says "War challenge sent" before the server answers; a refusal then contradicts it. Trade and duel requests do the same.
7. `ChatPanelState` counts an offer's lifetime from when the line is read. Nothing reads while the pause menu or the death screen is up, so a dead offer shows live buttons.
8. Escape on the Skill Master's question (`TrainingConfirmPopupWidget`) closes the window with it. `docs/art/hud-ui.md` says the top layer closes first.
9. `ActionSession.TryCastSkill` is silent aboard a boat; while riding it says why.
10. `BuildingSession` never answers `/trust` when the connection drops during the request.
11. The search hint of `LanguageScene` keeps the old language after a change.
12. `auth.username_length` and a comment in `AuthService` say 3 to 24; registration takes 2 to 24 (`CharacterNameRules.MinLength`).
13. `SharedVectorArt.WarmAsync` drops a failed compile without a log line.
14. Suspected: a request sent without waiting for a reply and refused by the rate limit (auction, party, mail, duel, pet) gives no message.

## Tasks

1. Toasts never cover a card of the right column, at 1280x720 and larger, with the minimap on or off, five toasts and every card shown. Give one capture before and after in Vietnamese.
2. A warning or error stays its full time when gains follow it.
3. Gains are announced at least about every 1.5 s during a stream, without splitting the slot changes of one server action.
4. "Forged!" appears only after a forge reply. A traded piece is a gain; a piece that lost levels at the forge is not.
5. One event gives one bag-full toast, whichever message arrives first.
6. No text claims success before the server has shown it. Where the server sends nothing on success, word the line as an attempt.
7. An offer's life counts from its arrival, also under a menu or the death screen. An offer settled meanwhile has no buttons.
8. Fix findings 8 to 13.
9. Settle finding 14 with a loopback test. If the client gets a directive, show the existing "too fast" text, and never twice for a request that waits for its reply. If it gets none, report that and change nothing.

## Constraints

- No wire, server behaviour or config change.
- The frame allocates nothing new in steady state.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Each task has a test that fails without its change; the PR lists them.
- [ ] The layout test covers all four cards, five toasts, and both minimap states.
- [ ] The PR says what the test of finding 14 showed.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Item cards, "ask once" confirmations, the potion cooldown rule, offer lifetimes and the craft limit: prompt 98.
- Whether moving items from a chest to the bag counts as a gain: it does.
