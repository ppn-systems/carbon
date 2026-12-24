# 90 — Make selling, storing, the auction and mail quicker and safer

> **Type:** feat
> **Scope:** `desktop/hud`, `desktop`
> **Depends on:** none; 88, 89 and 91 edit neighbouring files in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/{Trade,Storage,Auction,Mail,Festivals}/**`, and the trade, chest, vault, auction, mail and festival files in `desktop/Carbon.Desktop.Hud/Windows/**`
> - `desktop/Carbon.Desktop/Gameplay/{Trade,Storage,Auction,Mail}/**`
> - `desktop/Carbon.Desktop.Networking/{Commerce,Storage,Mail,Auction}/**`, `desktop/Carbon.Desktop.Networking/Social/GuildVaultSession.cs`, `desktop/Carbon.Desktop.Networking/Player/FishingSession.cs`
> - `desktop/Carbon.Desktop.Abstractions/World/Trading/**`
> - `resources/localization/*.ini`, `docs/economy.md`, `docs/mail.md`, `docs/auction-house.md`, `docs/fishing.md`, `docs/seasons.md`
> - `tests/desktop/**`, `tools/screenshots/**`, `docs/screenshots/**`

## Context

An audit walked through every existing feature as a player, and a second reader tried to refute each finding. These were left standing. Paths and members are from `master` at `6a1dc9de`. Read ADR-025, ADR-072, ADR-085, ADR-086 and ADR-110 first.

## Findings

- Verified: the trader window has no item tooltip; the chest and the guild vault show only a name (`TradeModalWidget`, `ChestModalWidget`, `GuildVaultModalWidget`). `AuctionTooltip` shows how a sibling does it.
- Verified: a piece with enchant lines or gems but no forge level sells without the warning a forged one gets (`TradeBasket`, `HasEnhanced`).
- Verified: selling takes one Shift-click per stack, and only 3 basket lines can be seen or changed.
- Verified: chest and vault move whole stacks only, though the server takes a quantity.
- Verified: the auction never shows the player's gold, keeps Buy lit when it cannot be paid, and cancels a listing on one click.
- Verified: mail drops the draft when another window opens and has no reply. An attachment is a slot number, so whatever lies there at sending goes out.
- Verified: fishing says nothing when the fish escapes or the line is lost.
- Verified: the festival shop names arrow keys that do nothing and buys one item per press.

## Tasks

1. Full item tooltips in the trader, chest and vault windows. Beside a trader's price no second price appears.
2. The sale warning covers enchant lines and gems. Do this before task 3.
3. The basket shows and edits every line, and one button stages all raw materials outside the hotbar.
4. Chest: right-click one, Shift+right-click half, and buttons for "take all" and "store what is already here", paced under the server's rate limit and stopping at a refusal. Vault: partial deposit only (ADR-085 D3).
5. Auction: gold shown, unaffordable rows marked by more than colour, cancelling asks once.
6. Mail: the draft survives until it is sent or the character changes, a reply button, and an attachment lets go when its slot no longer holds that item.
7. Fishing says how it ended, unless the gain itself says it.
8. The festival shop names the right keys; Shift buys 5, as at the trader.

## Constraints

- The server decides; the client checks first only to explain. Balance numbers, prices, odds and rewards stay as they are.
- Every text in `vi.ini` and `en.ini`, short, stating a fact. New controls look like their siblings, work with mouse and keyboard, and take part in `CollectFocus`.
- No per-frame allocation: no capturing lambda and no string built each frame.
- Look up a feature's ADR before changing how it works. A finding that turns out wrong is reported and not "fixed".
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Tests cover each task, and the PR says which were seen failing without the change.
- [ ] The PR shows real client captures in Vietnamese of what changed on screen, at 1280x720.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Refusals of chests and traders to open (prompt 88).
- Server changes and new packets.
