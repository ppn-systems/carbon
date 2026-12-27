# 365 — Strike until it rises, and sockets one drills

> **Type:** `feat`
> **Scope:** forge enhancement, sockets, the forge window, their packets, config and documents
> **Depends on:** #830 (353 part 3) on master. Part 2 also on part 1 and on prompt 366.
> **ADR:** 197, written in part 1 (D1 to D4) and completed in part 2 (D5 to D9); it replaces D1 and the first rejected alternative of ADR-093
> **Parts:** two pull requests, each on its own branch and by its own session
>
> 1. `feat/365-strike-until-it-rises`: D1 to D4
> 2. `feat/365-2-sockets-one-drills`: D5 to D9
>
> **Declared paths:** `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Economy/`, `engine/Carbon.Items/`, `server/`, `desktop/`, `resources/`, `tools/`, `tests/`, `docs/`

## Context

The owner asked for two things. Enhancing takes one press for one attempt; they want presses of 1, 10 and 100, where the series stops as soon as the piece rises a level, or when something runs out, and never goes on to the next level by itself. And sockets should not come with a piece: the player drills them, with the same presses.

Today `UpgradeInventoryItem` runs one attempt (`EnhanceWork`, `ForgeEnhancer.TryEnhance`). The number of sockets follows from the tier (`GemCatalog.GetSocketCount`, `gems.json:socketsByTier`) and every one is open. `ItemSockets` is two bytes, one gem code each, 0 when empty.

## Decisions

**Part 1, the series**

- **D1, one request.** `UpgradeInventoryItem` carries how many attempts at most: 1 to 100, any other value is refused by the packet's bounds. The server runs them in one world command, one after another, each with its own roll (its own nonce) and its own full price. No timer, no request per attempt, no loop on the client.
- **D2, when it stops.** The first of: the level rose; the piece broke; gold, a material or the picked protection scroll is short for the next attempt; the count is used up. A drop of a level does not stop it. The attempts already made stay made. When the first attempt cannot be paid, the answer is a refusal as today and nothing is spent. A picked scroll is spent on each attempt it applies to; when the last is gone the series stops instead of going on unprotected.
- **D3, the rule lives in the engine.** A class beside `ForgeEnhancer` runs the series and returns what happened: attempts made, level before and after, last outcome, gold spent, scrolls spent and why it stopped. `EnhanceWork` only calls it. Deeds, quests, experience and the public announcement count as if the player had pressed that many times, but the announcement is sent once, for the end. The reply carries this summary.
- **D4, the window.** Beside the forge button stand three chips, `x1`, `x10`, `x100`; the choice is kept while the window is open and goes back to `x1` when another piece is chosen. The hammer plays one short series, at most about two seconds for any count, then the outcome once. A line then says what happened, for example "Lên +7 sau 4 lần" or "10 lần, chưa lên" or "Hết đá sau 23 lần", with the gold and materials spent. Under the button stands how many attempts the bag and purse pay for. Where a series could break the piece (from `destroyMinLevel` without a scroll that prevents it), `x10` and `x100` ask for a second press and say so in the button; `x1` stays as it is. Keyboard and pad reach the chips.

**Part 2, drilling**

- **D5, a piece has no open socket until one is drilled.** The tier still says how many a piece can have, with the same numbers. A byte of `ItemSockets` is 0 for not drilled, 255 for open and empty, else the gem. Sockets are drilled in order. Setting a gem needs an open socket; taking one out leaves it open. No old data is kept or converted.
- **D6, an attempt.** It costs gold by tier and one drill bit, a new item, and may fail. A failure spends the cost and does nothing else: a drill never harms the piece, its level or its gems. Start with a chance of 50 % for the first socket and 20 % for the second. Chances, gold and the bit stand in `gems.json`; the roll comes from the server's secret stream with a domain of its own.
- **D7, the bit** (`socket_drill`) is made at the forge from iron ingots and stone dust or what is common at tier 3, several at a time, and the smith sells it. Judge the price so that both sockets of a tier 5 piece cost on average about what taking it from +4 to +6 costs. It uses the next free item id on master when you begin.
- **D8, the same series.** `DrillSocket` is a packet of its own with its own reply, one verb, with a slot and a count of 1 to 100. It stops when the socket opens, when gold or bits are short, or when the count is used up. The next socket needs a new press. Share the rule of the series with part 1 where they are one rule; do not bend either to fit.
- **D9, the window.** On the gem tab a socket not drilled looks like solid metal with a mark, an open one like today, and one the tier does not allow is not drawn. Picking a socket not drilled turns the button into "Đục lỗ" with the chance, the price and the three chips. A hit bursts and leaves the hole; a miss sparks. The card of an item says how many sockets are open and how many it can have, everywhere a card is shown: trade, auction, mail, chests, vault. The quest that asks for a set gem says that a socket is drilled first, and a new player at that chapter can afford it.

## Tasks

1. Check every type and number named here against the code first; the contracts are being changed by #829 and by part 5 of prompt 353.
2. Write the ADR part, then the rule with its tests, then command, packet and handler, then the window.
3. Look at the window as a player at 1280×720 and 2560×1440, in both languages, and with Reduce Motion.
4. Bring `docs/gameplay/gem-sockets.md`, the enhancement document, `resources/config/README.md` and the locale files to what is true.

## Constraints

- The server decides and rolls. The client shows, and what it says before the press (payable attempts, chances) comes from the synced rules.
- 100 attempts in one command stay under a millisecond; measure and say it.
- A series is exactly as good as the same number of single presses: same chances, same price, no bonus.
- No behaviour of `x1` changes but its summary.

## Definition of done

- [ ] A test holds that a series of n gives the same as n single attempts with the same rolls, stopped by the rule.
- [ ] Tests for each reason to stop, also when it falls on the first and on the last attempt.
- [ ] Hostile counts (0, 101, 255) are refused.
- [ ] Part 2: a tier's fresh piece has no open socket; a gem cannot be set into one that is not drilled; sockets survive save, chest, trade, mail, auction, vault and ground.
- [ ] Captures of the window before and after.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

More sockets than two, new gems (prompt 366), series for enchanting, cutting and combining, a pity counter.
