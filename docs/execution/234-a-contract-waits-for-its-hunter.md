# 234 — A contract waits for its hunter

> **Type:** fix
> **Scope:** server
> **Depends on:** 164 part 2, 178, 231, 236
> **ADR:** a dated note in ADR-077 (D4), no new one
> **Declared paths:**
> - `server/Carbon.Application/Bounties/**`
> - `server/Carbon.Application/World/Bounties/**`
> - `server/Carbon.Abstractions/Persistence/IBountyStore.cs`, `server/Carbon.Abstractions/Persistence/BountyProgressRecord.cs`
> - `server/Carbon.Infrastructure/Persistence/InMemory/InMemoryBountyStore.cs`, `server/Carbon.Infrastructure/Persistence/Sql/SqlBountyStore.cs`
> - `server/Carbon.Application/World/WorldEnvironmentState.cs`, `server/Carbon.Application/World/WorldDirectory*.cs` (the day only)
> - `contracts/Carbon.Contracts.Items/BountyTierCatalog.cs` (comments only)
> - `desktop/Carbon.Desktop.Hud/Bounties/**`, `desktop/Carbon.Desktop/Gameplay/Bounties/**`, `desktop/Carbon.Desktop.Networking/Bounties/**`, `desktop/Carbon.Desktop.Abstractions/World/Bounties/**`
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tools/balance-sim/Carbon.BalanceSim/BountyRewardModel.cs`
> - `tests/server/**`, `tests/desktop/Carbon.Desktop.Tests/Bounty*.cs`, `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/economy.md`, `docs/balance/**`, `docs/adr/ADR-077-*.md`

## Context

Read in master at 2cc58615 and confirmed by a second reader. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **A contract is longer than its day.** A game day lasts 600 seconds. At the next one the server clears the contract, its progress and a reward that waits to be collected. Platinum asks for 18 to 28 kills of one species; with the pace of the repository's own player model an average one takes 672 seconds, a Gold one 588, a boss 720, and a dead boss comes back after 30 minutes. So the best contracts of the board can hardly be finished, and nobody is told before.
- **A higher rank is not a harder hunt.** `BountyBoardPolicy` builds the pools from `minLevel`, but a species that lives in caverns goes into Gold and Platinum at any level and into Wood and Bronze never. Eight of the 20 species of Platinum start at level 10 or below, the Wild Slime among them. The same rule stands a second time in `BountyRewardModel` of the balance tool.
- **The day belongs to one world, the book to all.** The day of the board comes from the clock of the world a player stands in. `/time add` moves that clock in one world only, so two worlds can disagree about the day, and a journey shows the board of another one.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — An accepted contract ends when the hunter ends it.** While a contract is accepted, or finished and not collected, the character's board stays on the day it was accepted, with its slots, its progress and its count of turns. Collecting or giving up the contract lets the board go on to the current day at once. Without an active contract the board changes with the day, as today.
2. **D2 — The store knows it too.** A character's board is loaded by its newest day that holds an active contract, otherwise by the current day; the cleaning of old days leaves rows of an active contract alone, on both databases. No change of the schema.
3. **D3 — One day for all worlds.** The day of the board comes from one clock for the whole server that no command of a single world moves. `/time add` keeps doing what it does for light, sleep and monsters.
4. **D4 — A rank means a strength.** The pools follow the level alone: Wood up to 6, Bronze up to 12, Iron 6 to 20, Silver 12 to 30, Gold from 18, Platinum from 24, for cavern species as for all others. A contract that sends its hunter into the caverns names a species that lives there. The rule stands once; the balance tool asks the policy's numbers or the mirror test pins them.
5. **D5 — The player reads it.** The tracker and the board say for an open offer when the board changes, and for an accepted contract that it waits for them. "Unclaimed is lost" goes, in both languages.
6. **D6 — The balance stays.** Rewards do not change. The report is written anew; the income per hour of bounties must stay under its limits with contracts that take longer than a day.

## Tasks

1. Tests first, each red on the old code: a contract accepted on day 5 and finished on day 7, over a sign-out, a restart of the server and a journey to another world; a finished one collected two days later; giving up on day 7 brings the board of day 7; the cleaning run beside an active contract, on SQLite and PostgreSQL; `/time add` in one world and the board in both; the lowest level of every pool from the shipped data.
2. D1 to D3. The day a character's board stands on is one rule of the domain in one place; today it is compared in at least four.
3. D4 to D6, the note in ADR-077.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). `WorldBountyCoordinator` is far too large already (prompt 206 takes it apart later): what you add goes into classes of its own, and the coordinator must not grow.
- A kill allocates nothing.
- No wire change, no schema change, no compatibility with old rows.
- Beside this prompt may run 165, 228 and 238.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- The balance report has no new critical and no new warning.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting the coordinator (prompt 206).
- More than one contract at a time, new ranks, new rewards.
- The look of the board window (prompt 178).
