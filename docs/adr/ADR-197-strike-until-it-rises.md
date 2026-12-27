# ADR-197: Strike until it rises

- **Date**: 2026-12-27
- **Status**: Proposed
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Economy/`, `engine/Carbon.Items/`, `server/`, `desktop/`, `resources/`
- **Amends**: [ADR-024](ADR-024-forge-enhancement-outcomes.md) (D2, D4, wire); replaces D1 and the first rejected alternative of [ADR-093](ADR-093-gem-sockets.md)

## Context

One press of the forge button is one attempt. A long climb is many identical presses, so the player asks for series of 1, 10 or 100 that stop by themselves as soon as the piece rises a level, and never press on after that.

A weapon or armor piece came with its sockets open (ADR-093 D1), so a socket was never earned. The player asks to drill them, with the same presses.

## Decision

- **D1 — One request.** `UpgradeInventoryItem` carries `Attempts`, the most the series may run: 1 to `UpgradeInventoryItem.MaxAttempts` (100). The packet's bounds refuse any other value. The server runs the series inside one world command, one attempt after another, each with its own roll (its own attempt number in the secret stream of ADR-026) and its own full price. There is no timer, no request per attempt and no loop on the client.
- **D2 — When it stops.** The first of: an attempt raised the piece a level, also one that only won a dropped level back; it broke; gold, a material or the picked protection scroll is short for the next attempt; the count is used up. A dropped level alone does not stop it. Attempts already made stay made. When the first attempt cannot be paid, the answer is a refusal and nothing is spent. A picked scroll is spent on each attempt whose step it applies to; an attempt at a level where it can change nothing runs without it and spends none; when a step needs it and none is left, the series stops instead of going on unprotected.
- **D3 — The rule lives in the engine.** `AttemptSeries` is the rule of any series of paid attempts (stop when the step says so, when the next one cannot be paid, or when the count is used up) and knows nothing of what is attempted. `ForgeSeries` is its step for the forge, over `ForgeEnhancer`. It fills a `ForgeSeriesReport`: attempts made, level before and after, the last outcome, gold, materials and scrolls spent, experience earned, and why it stopped (`SeriesStop`). The server only calls it. A series raises the piece at most once, and its deed, quest mark and experience count as for the press that raised it. The world-wide announcement of ADR-024 is sent at most once, for how the series ended: the level it reached, or the broken piece.
- **D4 — The window.** Three chips, `x1`, `x10` and `x100`, stand beside the forge button. The choice is kept while the window is open and is `x1` again when another piece is chosen. The hammer plays one short volley, under two seconds for any count, then the net outcome once. A line says what happened, with the gold and materials spent. Under the button stands how many attempts the bag and purse pay for at this level. Where a series could break the piece (a step that can destroy, and no scroll that prevents it), `x10` and `x100` take a second press and the button says so; `x1` takes one. Keyboard and pad reach the chips.

- **D5 — No socket until it is drilled.** The tier still says how many a piece can have, with the same numbers. A byte of `ItemSockets` is `0` for not drilled, `255` for open and empty, else the gem (1 to 36). Sockets are drilled in order. Setting a gem needs an open socket; taking one out leaves it open. No old data is kept or converted: a piece saved before has its empty sockets undrilled and its gems where they were.
- **D6 — An attempt.** It costs gold by the item's tier and one drill bit, and may miss. A miss takes the cost and does nothing else: a drill never harms the piece, its level or its gems. The numbers are the `drill` block of `gems.json`: a chance of 50 % for the first socket and 20 % for the second, gold by tier, and the bit's item code. The roll comes from the server's secret stream with a domain of its own (`GameplayDomain.Drill`).
- **D7 — The bit** (`socket_drill`, item 531) is made at the forge from iron ingots, stone and coal, four at a time, and the smith always sells it. It is priced so that both sockets of a tier 5 piece cost on average about what taking it from +4 to +6 costs (7 attempts, about 26,000 gold and bits).
- **D8 — The same series.** `DrillSocket` is a packet of its own with its own reply: a slot and a count of 1 to 100. It ends when the socket opens, when gold or bits are short, or when the count is used up, by the same `AttemptSeries` as the forge; `DrillSeries` is its step. The next socket needs a new press.
- **D9 — The window.** On the gem tab a socket not drilled looks like solid metal with a mark, an open one as before, and one the tier does not allow is not drawn. Picking a socket not drilled turns the button into "Drill" with the chance, the price, the bits and the three chips. A hit bursts and leaves the hole; a miss sparks. An item card says how many sockets are open and how many the piece can have.

## Wire

- `UpgradeInventoryItem` (`0x50A0`) appends `byte Attempts`.
- `UpgradeInventoryItemReply` (`0x50A1`) keeps `Status`, `ItemId`, `Outcome` (of the last attempt), `NewLevel` and `ProtectionConsumed` (by the last attempt) and appends `Attempts`, `PreviousLevel`, `GoldSpent`, `ScrollsSpent`, `Stop` and `Materials`, one `SpentMaterialWire` row per item (ADR-191 D7).

- `DrillSocket` (C2S, forge block) carries `ushort SlotIndex` and `byte Attempts` (1 to 100, refused outside by the packet's bounds); `DrillSocketReply` answers it with `Status`, `ItemId`, `Socket`, `Attempts`, `GoldSpent` and `Stop`. The bits spent are the attempts.

No save format changes: the two bytes of `ItemSockets` take a new value, 255.

## Alternatives considered

- **A loop on the client, one request per attempt.** Rejected: the stop rule would run on the client, a lost connection would leave the series half told, and the flood limit would pace it.
- **A timer on the server, an attempt per tick.** Rejected: it needs state that outlives the request (what when the player walks away or trades), for a wait nobody asked for.
- **Go on until the piece is above the level it began at.** Rejected by the owner: a level that rose ends the series; it does not press on by itself.
- **A drill that can harm the piece.** Rejected by the owner: a failed drill never harms it.
- **A pity counter.** Out of scope: the price is judged on the average.

## Consequences

- A series is exactly as good as the same number of single presses: same odds, same price, no bonus.
- The reply of a single press says more than before; nothing else about it changes.
- A new piece gives no gem bonus until a socket is drilled into it, which is a new sink of gold, iron, stone and coal.
