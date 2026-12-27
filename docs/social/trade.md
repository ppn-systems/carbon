# Trading Between Players

How two players trade items and gold face to face ([ADR-059](../adr/ADR-059-p2p-trade.md)). For trading with village
traders, see [villages-and-traders.md](../world/villages-and-traders.md).

## Asking to trade

1. **Target the player.** Click another player in the world. The player target frame at the top left shows their name
   and health, with quick action icons: **Trade**, **Whisper**, **Add friend**, **Invite to guild**, **Duel** and
   **Party invite**. The frame keeps your recent player targets (`PlayerTargetWidget.MaxTargets` of them, the focused one
   counted) and lists the others under it; click a row to focus that player, click the frame to
   cycle, press **Esc** to clear the list.
2. **Press the Trade icon.** The other player sees a small notice directly above the minimap (the minimap moves down to
   make room): a trade icon, your name
   (cut with dots when it is too long; the pointer on it shows the whole name), **Accept** and **Decline**, and a bar
   that runs down. The request expires after `OfferLifetimes.TradeSeconds`. The same request also appears in their chat (System) as a line with Accept and Decline; either one
   answers it.
3. **Accept** opens the trade window for both players. **Decline** stops you from asking that player again for `DeclineCooldowns.Seconds`.

A request is refused when:

| Reason | Rule |
| :--- | :--- |
| Too far | The players are more than `PairProximity.ReachTiles` tiles apart. |
| In combat | Either player dealt or took a hit within `PairProximity.CombatWindowSeconds`. |
| Busy | Either player is dead, in a trade, in a duel, has sent a request, or already has a trade request or duel invitation waiting; also when one of the two blocks the other (neither is told which). |
| Too many requests | More sent requests than `RequestLimit.PerWindow` in `RequestLimit.WindowSeconds` (refused ones do not count). |
| Wait before asking again | The player declined you less than `DeclineCooldowns.Seconds` ago. |

## The trade window

| Part | What it does |
| :--- | :--- |
| Left grid | Your offer: up to `TradeAgreement.MaxLines` bag lines. Click a bag item to offer the whole stack; right-click to offer one more unit. Click an offered item to take it back; right-click to take back one unit. |
| Right grid | The other player's offer. Hover any item for its full tooltip: forge level, enchant lines, durability. |
| Gold row | The gold each side offers. The chips add fixed amounts of gold, `PlayerTradeLayout.GoldSteps` (right-click takes away); **0** clears it. You cannot offer more than you have. |
| Lock | Lock your offer. Press again to unlock. |
| Confirm | It opens `TradeAgreement.ConfirmCountdownSeconds` after both offers are locked; the button counts down. |
| Cancel | Cancel the trade. Closing the window also cancels it. |

The caption of each grid says in words where that side stands (choosing, locked, confirmed), with a tick once it has done
something. Only the next step a player can take is the ember button. Any change to either offer,
or either player unlocking, clears both locks and both confirmations, and the countdown starts again once both lock.
The trade happens the moment both players confirm.

While a trade is open your bag is frozen: you cannot move, split, sort, drop, destroy, craft, forge, repair, enchant,
sell to a trader or load a furnace until it ends.

## How a trade ends

| End | Notice |
| :--- | :--- |
| Both confirmed | Trade complete: the items and the gold change hands. |
| Cancel, closing the window | Trade cancelled. |
| Walking farther apart than `PairProximity.ReachTiles`, combat, death | Too far away / In combat / Busy. |
| The other player logs off | Player left. A player who quit in a fight stays in the world for a while and gets no new request ([death-and-leaving.md](../gameplay/death-and-leaving.md)). |
| Not enough room in a bag | Bag full. Nothing moved; make room and trade again. |
| An offered item changed (used, worn, eaten) | Offer changed. Nothing moved. |
| Gold above a balance or the gold cap | Gold limit. Nothing moved. |

## Why trades cannot duplicate items

- Offered items stay in their owner's bag until the swap; the offer only names bag slots. A trade that ends any way but
  "complete" has nothing to give back.
- The swap runs on the server, inside one world tick, under the world lock. It checks both players, every offered slot
  against the exact item that was offered, both gold amounts and caps, and the room in both bags, then moves everything
  at once. If anything does not fit, both bags are put back as they were.
- Lock and Confirm name the offer revision the window showed, so no one can confirm an offer that changed under them.
- Both characters are saved in the same batch. Each completed trade writes an audit line to the server log.
