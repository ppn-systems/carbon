# 48 — Add the wandering trader

> **Type:** feat
> **Scope:** `economy`, `server/world`, `desktop`
> **Depends on:** ADR-089 (carbon#331), merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/**`, `contracts/Carbon.Contracts.Entities/**`
> - `engine/Carbon.Primitives/Random/GameplayDomain.cs`, `engine/Carbon.Economy/**`, `engine/Carbon.Creatures/**`, `engine/Carbon.Maps/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/villages-and-traders.md`, `docs/economy.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-089 decides the feature; read it first. This prompt assigns what the ADR leaves open:

- NPC `212`, trader profile `wanderer`.
- Notices take the next free values of `SystemNoticeKind` after you merged `master`; another prompt may add some first.
- The old treasure map (item 385, prompt 47) joins the stock only if it is on `master` when you merge it. Otherwise prompt 47 adds it.

## Findings

- Verified: `SettlementNpcSpawner` fills a village once per loaded chunk (`EnsureVillageBuilt`, `PopulateAround`) and never removes a single actor. `TraderKeyOf` gives a trader's stock key.
- Verified: `TraderStockRoller`, `TraderClock` and `TraderBook` roll, time and record the shared stock; `TraderCatalog` validates the buyback ratio of a profile.
- Suspected: `TraderCatalog` rejects a price of two to three times the list price (`maxPriceVariancePercent` is 50) and a buyback ratio of 0 for a gold profile. ADR-089 D5 allows the ratio.
- Suspected: stock rolled from the public world seed would let a client predict the visit or the goods.

## Tasks

1. The trader arrives, sells, warns and leaves as ADR-089 D1 to D8 describe.
2. The client shows the notices, the minimap icon and the trade window without a sell side.
3. Tests that prove:
   - the schedule is the same after a restart, differs between villages, hits 15 % over many windows, and does not follow from the world seed;
   - each player in range gets each notice once, including one who walks in later, and nobody outside gets any;
   - a village loaded in the middle of a visit has the trader, and one loaded after it does not;
   - on leaving, an open window closes, and a late purchase is refused without losing gold or stock;
   - selling to the trader is refused by the server;
   - sold-out stock stays sold out across a restart in the same visit, and the next visit has new stock;
   - every item of D4 is priced at two to three times its list price, and none is a weapon, an armour or boss-only;
   - ticks between visits do not allocate.

## Constraints

- ADR-089 wins over this prompt. A conflict between them is a blocker issue.
- Wall-clock time comes from the injected time provider, never from `DateTime.UtcNow`.
- Wrong result to avoid: scanning all villages or all players on every tick.
- Wrong result to avoid: raising the price limits for the other traders.
- No opcode, no migration, no protocol version bump.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR has the stock table with prices.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] The PR shows real client captures of the arrival notice and the trade window, in Vietnamese.
- [ ] `docs/villages-and-traders.md` describes the feature.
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

- A visit to Skyhaven, server-wide announcements, and buying for diamonds.
