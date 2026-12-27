# Auction House

How players sell to each other without standing together ([ADR-086](../adr/ADR-086-auction-house.md)). For face-to-face
trading see [trade.md](trade.md).

## Where

The auctioneer (the `npcs.json:npcs` row with the `Auction` capability) stands on Skyhaven's plaza (`AuctionSite`). Press
`GameAction.Interact` next to them, or click them. Listing, buying, cancelling and claiming need the character to stand next to them, and walking away closes the
window.

## Rules

- **Buy now only.** The seller names one price for the whole stack; there is no bidding.
- **Listings.** A character can have only so many listings (`economy.json:auction.maxListings`), each for a fixed time
  (`listingHours`), with a price inside set bounds (`minPrice`, `maxPrice`).
- **Fee and tax.** Listing costs a share of the price, with a floor (`economy.json:auction.feePercent`, `minFee`), never
  refunded. A sale takes a tax from the seller (`taxPercent`).
- **What can be sold.** The listed stack leaves the bag and keeps its forge level, durability and enchantments. Food that
  can spoil is refused. Only bag items can be listed, so equipped items cannot.
- **Claim box.** Sale money, expired items and cancelled items wait there for the character, with no time limit, until
  claimed at the auctioneer. An item claim into a full bag is refused and stays in the box.
- **Kept for a while.** A closed listing is deleted `FinishedBusinessSweep.KeptFor` after it would have run out, a
  collected claim that long after it was collected; what is open or not collected is never deleted. The server does this
  once after the start and then every `FinishedBusinessSweep.Every` ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D6). The log line of each deal is the history
  that stays.
- **One outcome.** A listing ends once: sold, expired or cancelled. Two buyers at once: one gets it.
- **No self-dealing.** A listing of any character on your own account cannot be bought.
- **No surprise price.** The buy request names the listing and the price on screen; the server refuses a different one.

Refusals reach the player as `AuctionResultCode` and are worded by the client.

## Window

- **Browse:** name, category and item tier filters; order by ending soon or price; a page of `AuctionLimits.PageSize` rows, all on screen in
  two columns. A filter chip opens its list. A click on a row shows it in the pane, where **Buy** takes two clicks. A
  price the player cannot pay is dimmed, **Buy** is off and the pane says how much gold is short. The client turns the
  typed name into item ids (at most `AuctionLimits.MaxSearchItemIds`), since names are in the client's language.
- **My listings:** the character's listings and the bag. A click on a listing shows it in the pane with **Cancel**, which
  takes two clicks. A click on a bag item puts the sale there: price, fee, tax and what the seller receives before the
  second click lists. **List for sale** is off, with the reason above it, until an item and a price are set. A double
  click only asks.
- **Claim box:** rows in two columns that scroll, one **Claim** button each.
- What was just bought or listed stays on the pane's stage until something else is chosen.

## Server

Opcodes `0x5100`, `0x5102`, `0x5106`, `0x5108`, `0x510A` (client) and `0x5101`, `0x5900`, `0x5901` (server). Each change holds the character, waits for older saves,
keeps wallet room for the gold it may give back or bring in ([economy.md](../gameplay/economy.md)),
and commits listing, claim box, bag and wallet in one database transaction (tables
`auction_listings` and `auction_claims`) on the same path as the guild vault. When the answer to a commit is lost, the
operation id is looked up before anything is given back. Searches and commits run outside the world lock. Every
successful change writes one log line. Expiry is settled from the stored time when the house is next used, so a listing
that runs out while the server is off expires all the same.

Money is ledgered as `CurrencyReason.AuctionFee` and `CurrencyReason.AuctionSale`.
