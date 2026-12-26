# ADR-059: Player-to-Player Trade

- **Date**: 2026-12-01
- **Status**: Accepted
- **Amends**: [ADR-017](ADR-017-tick-queued-world-commands.md) (a third command queue, drained on the same tick), [ADR-025](ADR-025-villages-from-real-structures-and-trader-npcs.md) (traders refuse a bag frozen by a trade)
- **Scope**: `contracts/Carbon.Contracts.Items/` (trade packets and enums), `server/Carbon.Application/World/PlayerTrade/`, `server/Carbon.Handlers/Items/ItemHandlers.PlayerTrade.cs`, `server/Carbon.Host/Networking/WorldOutboundSink.PlayerTrade.cs`, `desktop/` (player target frame, request notice, trade window), `resources/localization/`

## Context

Players could only trade with village traders (ADR-025). The owner asked for trading between players: target another
player, press a small Trade icon, the other player sees a small request notice near the minimap and accepts or declines,
and both then trade items and gold in a window. The players must stand near each other, requests must not be spammable,
and confirming must be safe. A trade moves items and gold between two characters, so it is the easiest place in the
game to duplicate either: the design must make a dupe impossible, not unlikely.

## Decision

- **D1 — State machine.** A trade is `Requested → Open → Locked → (both confirm) → Closed(Completed)`; any step can end
  in `Closed` with a reason (`PlayerTradeResult`). `Requested`: the request waits up to **20 s** for the answer.
  `Open`: both players edit their offers; each may lock. `Locked`: both offers are locked; Confirm opens after a
  **3 s** countdown. Any offer change, or either player unlocking, clears both locks and both confirmations, returns
  to `Open` and restarts the countdown. When both players confirm, the swap runs at once and the trade closes.
- **D2 — Offers name bag slots; nothing moves until the swap.** An offer is up to 9 bag lines (slot, expected item,
  units) and a gold amount. The server copies the offered item (forge level, durability, enchant lines, instance id) into
  the offer. Items stay in their owner's bag until the swap, so a trade that ends any other way — cancel, decline,
  timeout, walking apart, combat, death, disconnect — has nothing to roll back.
- **D3 — The bag is frozen while a trade is open.** From accept to close, the world refuses the player's bag commands
  (`WorldCommandExecutor`: move, split, sort, drop, destroy, craft, forge, repair, enchant; `TradeService`: trader sell
  and buy; `FurnaceService`: furnace transfers) with `Forbidden`. Changes that are not bag commands (tool wear, eating,
  building, loot pick-up, equipping by hotkey) still happen, as does any bag command this list misses: the swap's
  re-check in D4 is the backstop for all of them, and a changed offered slot ends the trade `OfferChanged` with nothing
  lost.
- **D4 — Atomic swap with full re-validation.** The swap runs inside the world tick, under the world lock, as one
  command. It re-checks, in order: both players present, alive, out of combat and within reach; every offered slot still
  holds the offered item (same id, instance id, forge level, durability, enchant lines, at least the offered units —
  otherwise `OfferChanged`); both gold amounts within the giver's balance and the receiver's gold cap (`GoldLimit`).
  It then copies both bags, takes every offered unit out, and adds each side's items to the other bag. If any item does
  not fit, both bags are restored from the copies and the trade ends `NoSpace`. Only then does gold move: both spends
  first, then both credits (`CurrencyReason.Trade`, each with the other character as counterparty in the ledger). If a
  gold step still fails (a balance changed between the check and the transfer), the steps already taken are reversed
  with `CurrencyReason.Refund`, both bags are restored, and the trade ends `GoldLimit`: the swap never throws and never
  leaves half a trade. The
  live item changes hands, so forge level, enchant lines and durability travel with it. Both characters are marked dirty
  in the same tick, so the next save batch writes both in one transaction.
- **D5 — Gates.** Distance: at most **4 tiles** between the players at request, at accept, on every tick while the
  trade runs (else `TooFar`), and at the swap. Combat: a player who dealt or took a hit in the last **5 s** cannot
  request, accept, keep or finish a trade (`InCombat`). Busy: a player in a trade, with a request out, or with a request
  waiting cannot be asked (`Busy`). Rate limit: **3 sent requests per minute** per character, kept across relogs
  (`RateLimited`); a refused request (too far, busy, in combat, cooldown) is not charged, and the handlers' packet rate
  limit bounds how often a player can try. One waiting request per target; a decline blocks the same requester toward
  that player for **30 s** (`Cooldown`).
  [ADR-147](ADR-147-one-question-at-a-time.md) adds: a waiting duel invitation makes a player busy too.
- **D6 — Revisions.** Every offer change raises the trade's revision. Lock and Confirm carry the revision the window
  showed; a press on an older revision is refused. A player can never lock or confirm an offer they did not see.
- **D7 — Bound and quest items.** The item tables have no bound or quest-item flag today, so nothing is rejected on
  that ground. The flag and its check belong to the ADR that adds such items; `PlayerTradeOfferCheck.Read` carries a
  TODO at the spot.
- **D8 — Audit.** Every completed trade logs one information line: the trade id, both characters (name and id), the gold
  and the items each gave (`id x units`, `+level`, packed enchant lines).
- **D9 — Packets (wire impact).** Six packets in the Items band at `0x40C0–0x40CF`: `PlayerTradeRequest` (`0x40C0`),
  `PlayerTradeRespond` (`0x40C1`), `PlayerTradeOffer` (`0x40C2`, the whole offer), `PlayerTradeCommand` (`0x40C3`,
  Lock / Unlock / Confirm / Cancel with the revision), `PlayerTradeInvite` (`0x40C8`, S2C: who asks, and the expiry) and
  `PlayerTradeStatus` (`0x40C9`, S2C: the whole trade as one player sees it, the item lines as parallel columns with
  forge level, durability and enchant lines). The trade's own queue answers every command `Ok`; the outcome reaches both
  players as a `PlayerTradeStatus`, and a refused request comes back as `Closed` with the reason. Outbound packets are
  pooled (`PacketFactory<T>.Acquire()`, ADR-043). `WireProtocol.Version` becomes **18**: chat (ADR-058, #290) merged
  first with 17, and this change takes the next number. The trade band `0x40C0–0x40CF` (Items) does not overlap chat's
  Social band `0x5000–0x50FF`.
- **D10 — Client.** Clicking another player targets them: a player target frame at the top left shows the focused
  player and small icons (Trade; Whisper, Friend and Guild as disabled placeholders until those systems land — wired by [ADR-060](ADR-060-friends-guilds.md) D10), with the
  other recent player targets (up to 3) as compact rows; clicking the frame cycles the focus, Esc clears the list. An
  incoming request shows as a small notice in a slot directly above the minimap (the minimap, clock and status column
  moves down by the notice's height while it shows, the `columnInset` of the `HudColumnLayout` helpers): a trade icon, the requester's
  name (a marquee when too long), Accept and Decline, and a bar that runs down to the expiry. The trade window shows both
  offers side by side with their gold, the bag, the gold steps, and Lock / Confirm (with the countdown) / Cancel, of which
  only the possible next step is ember. The state of each side is a word in the caption line of its card (Choosing,
  Locked, Confirmed), with a pixel tick once that side has done something; no coloured outline and no icon-only badge
  carries it. The hovered item's card (enchant lines included) never covers the partner's offer. Closing the window
  cancels the trade. The request is also mirrored in the invited player's chat as a `SystemNoticeKind.TradeInvite`
  line with Accept and Decline (ADR-058 D9, `ISystemNoticeService.Offer`, same 20 s lifetime). The world queues the offer
  under its lock and sends it after the tick's dispatch, outside the lock; an answer from chat is queued exactly like a
  click on the notice above the minimap, so both paths meet in the same `PlayerTradeRespond` command.

## Consequences

- Players can trade items and gold safely face to face. The economy gains a player market alongside traders.
- While trading, a player cannot rearrange the bag; to make room for what they will receive, they cancel, sort and ask
  again.
- Clients on protocol 17 cannot connect to a protocol 18 server.

## Alternatives considered

- **Move offered items into escrow when offered.** Rejected: escrow is a second place items live, needs its own saving,
  and must be rolled back on every way a trade can end. Leaving items in the bag and re-checking at the swap has nothing
  to roll back.
- **Lock only the offered slots.** Rejected: crafting, sorting and trader baskets touch slots indirectly, so every bag
  path would need to know about trades. Freezing the whole bag is one check per command kind, and the swap re-check still
  covers every other change.
- **Swap on a single confirm with no countdown.** Rejected: a player could change the offer and get it confirmed in the
  same moment. The countdown and the revision check make every confirmation refer to an offer that stood still.
