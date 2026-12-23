# 53 — Add the auction house

> **Type:** feat
> **Scope:** `economy`, `server`, `desktop`
> **Depends on:** ADR-086, and 44 (guild vault, carbon#342), both merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`, `contracts/Carbon.Contracts.Common/**`
> - `engine/Carbon.Economy/**`, `engine/Carbon.Creatures/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/economy.json`, `resources/config/npcs.json`, `resources/config/README.md`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/auction-house.md`, `docs/economy.md`, `docs/README.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-086 decides the feature, its opcodes, reasons, NPC id and migration `0035_auction_house`; read it first.

## Findings

- Verified: prompt 44 built the pattern this needs: apply on the tick only what leaves the player, hold the character, wait for older saves, commit character and shared rows in one transaction, look the operation id up when an answer is lost. Reuse that code; do not write a second one.
- Verified: the review of prompt 44 found items duplicated when a held character traded. `AuthoritativeWorld.IsBagLocked` and `CharacterPersistenceService.OwesSave` close it; every auction step uses both.
- Verified: free numbers for this prompt are `SystemNoticeKind` 67 to 70 and `WorldCommandKind` 80 to 84. Take no others.
- Verified: `npcs.json` and `fortune_teller` are the model for a hub NPC that opens a window; `PlayerTrade` holds the item log line of ADR-059 D8.
- Suspected: a search over all listings on every page request is slow with many listings. Measure with 20 000.

## Tasks

1. The auction house works end to end as ADR-086 D1 to D11 describe.
2. The window has search, own listings and the claim box, and shows fee, tax and what the seller will receive before the player confirms.
3. Tests that prove:
   - two buyers at once, a buyer against a cancel, and a buyer against the expiry each end in exactly one outcome;
   - a failure at every step of post, buy, cancel and claim leaves item and gold all before or all after, and a restart agrees;
   - gold is conserved except the fee and the tax, at 1 gold and at the highest price, with no overflow;
   - an item keeps its enhancement, durability, enchantments and affixes through sale, expiry and claim, and a claim into a full bag loses nothing;
   - buying from any character of the same account is refused, as are perishable, bound or equipped items, the eleventh listing, a price outside the range and every action away from the NPC;
   - a listing expires while the server is off; an old save in flight never brings a sold item back;
   - the migration runs twice; queries never run on the tick thread, and one page over 20 000 listings has its time in the PR.

## Constraints

- ADR-086 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a buyer charged for a listing whose price or item changed since the page was drawn. The request names listing and price, and the server compares.
- PostgreSQL may not be available here. If so, say in the PR which PostgreSQL tests did not run.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of the three tabs, in Vietnamese.
- [ ] `docs/auction-house.md` and `docs/economy.md` describe the feature.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Bidding, mail, price history, and opening the auction away from the NPC.
