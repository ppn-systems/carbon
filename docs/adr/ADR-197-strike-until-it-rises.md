# ADR-197: Strike until it rises

- **Date**: 2026-12-27
- **Status**: Proposed
- **Scope**: `contracts/Carbon.Contracts.Items/`, `engine/Carbon.Economy/`, `engine/Carbon.Items/`, `server/`, `desktop/`, `resources/localization/`
- **Amends**: [ADR-024](ADR-024-forge-enhancement-outcomes.md) (D2, D4, wire)

## Context

One press of the forge button is one attempt. A long climb is many identical presses, so the player asks for series of 1, 10 or 100 that stop by themselves as soon as the piece is better, and never go on to the level after that.

A second part of this decision (drilling sockets, D5 onwards) is written by the change that builds it.

## Decision

- **D1 — One request.** `UpgradeInventoryItem` carries `Attempts`, the most the series may run: 1 to `UpgradeInventoryItem.MaxAttempts` (100). The packet's bounds refuse any other value. The server runs the series inside one world command, one attempt after another, each with its own roll (its own attempt number in the secret stream of ADR-026) and its own full price. There is no timer, no request per attempt and no loop on the client.
- **D2 — When it stops.** The first of: the piece is above the level it had when the series began; it broke; gold, a material or the picked protection scroll is short for the next attempt; the count is used up. A dropped level does not stop it, so a series that drops may climb back and goes on until it is above where it started. Attempts already made stay made. When the first attempt cannot be paid, the answer is a refusal and nothing is spent. A picked scroll is spent on each attempt whose step it applies to; an attempt at a level where it can change nothing runs without it and spends none; when a step needs it and none is left, the series stops instead of going on unprotected.
- **D3 — The rule lives in the engine.** `AttemptSeries` is the rule of any series of paid attempts (stop when the step says so, when the next one cannot be paid, or when the count is used up) and knows nothing of what is attempted. `ForgeSeries` is its step for the forge, over `ForgeEnhancer`. It fills a `ForgeSeriesReport`: attempts made, level before and after, the last outcome, gold, materials and scrolls spent, successes and experience earned, and why it stopped (`SeriesStop`). The server only calls it. Deeds, quests and experience count every success as if the player had pressed that many times. The world-wide announcement of ADR-024 is sent at most once, for how the series ended: the level it reached, or the broken piece.
- **D4 — The window.** Three chips, `x1`, `x10` and `x100`, stand beside the forge button. The choice is kept while the window is open and is `x1` again when another piece is chosen. The hammer plays one short volley, under two seconds for any count, then the net outcome once. A line says what happened, with the gold and materials spent. Under the button stands how many attempts the bag and purse pay for at this level. Where a series could break the piece (a step that can destroy, and no scroll that prevents it), `x10` and `x100` take a second press and the button says so; `x1` takes one. Keyboard and pad reach the chips.

## Wire

- `UpgradeInventoryItem` (`0x50A0`) appends `byte Attempts`.
- `UpgradeInventoryItemReply` (`0x50A1`) keeps `Status`, `ItemId`, `Outcome` (of the last attempt), `NewLevel` and `ProtectionConsumed` (by the last attempt) and appends `Attempts`, `PreviousLevel`, `GoldSpent`, `ScrollsSpent`, `Stop` and `Materials`, one `SpentMaterialWire` row per item (ADR-191 D7).

No save format changes.

## Alternatives considered

- **A loop on the client, one request per attempt.** Rejected: the stop rule would run on the client, a lost connection would leave the series half told, and the flood limit would pace it.
- **A timer on the server, an attempt per tick.** Rejected: it needs state that outlives the request (what when the player walks away or trades), for a wait nobody asked for.
- **Stop at any success, also one that only wins a dropped level back.** Rejected: the player asks for a level higher than the one they hold.

## Consequences

- A series is exactly as good as the same number of single presses: same odds, same price, no bonus.
- The reply of a single press says more than before; nothing else about it changes.
