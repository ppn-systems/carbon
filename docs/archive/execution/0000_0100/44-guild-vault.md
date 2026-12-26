# 44 — Add the guild vault and guild levels

> **Type:** feat
> **Scope:** `social`, `server`, `desktop`
> **Depends on:** ADR-085 (carbon#327), merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/**`
> - `engine/Carbon.Economy/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/economy.json`, `resources/config/README.md`, `resources/maps/skyhaven.json`, `resources/localization/*.ini`
> - `docs/social.md`, `docs/economy.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-085 decides the feature; read it first. This prompt assigns what the ADR leaves open:

- Opcodes `0x5008`, `0x501C`, `0x501D`; migration `0034_guild_vault`; `CurrencyReason.GuildDonation = 20`.
- `WorldCommandKind` values `73` to `76` are yours (`70` to `72` belong to fishing and duels).

## Findings

- Verified: `SocialService` keeps guilds in memory and saves through `ISocialStore`, with one shared implementation, `SqlSocialStore`, for SQLite and PostgreSQL. It holds no world lock.
- Verified: characters, inventory blob and wallet included, are saved in batches by `CharacterPersistenceService` through `ICharacterStore.SaveBatchAsync`, with a record per character that may already be in flight. Nothing writes a character and another table in one transaction today.
- Verified: `ChestService` is the model for moving stacks between a bag and a shared container on the tick, and `ChestModalWidget` for its window. `AuthoritativeWorld.Chat.cs` charges `GuildCreate`.
- Verified: a world and its hub can be separate `AuthoritativeWorld` instances (`WorldDirectory`), so two guild members may act from different worlds.
- Suspected: the character cache under `Persistence/Caching` can serve or write a stale bag after a vault transaction that bypasses it.

## Tasks

1. The vault works end to end as ADR-085 D1 to D9 describe: open at the chest in Skyhaven, deposit, withdraw, donate, level up, log, and the rules on leaving and disbanding.
2. Migration `0034_guild_vault` exists for both providers, with stores for both and the in-memory double.
3. The client shows level, progress, slots and log, and lets a member do what their rank allows. Follow the chest and social windows; add no new style.
4. Tests that prove:
   - each rule of D3 and D7, including the 24 hours, the five stacks per day across a restart and a leave and rejoin, and a kicked member with the window open;
   - a failure at every step of the commit leaves bag, wallet and vault all before or all after, then a restart from the database agrees;
   - an older character save that was in flight, a periodic flush and a logout right after a vault operation never bring back the old bag;
   - two members who take the same slot at the same time, also from two worlds, get it once;
   - an item keeps its enhancement, durability, enchantments, affixes and freshness through deposit, restart and withdrawal;
   - donated gold is destroyed, ledgered with reason 20, and levels up at the exact thresholds;
   - the migration runs on a database with existing guilds, and twice.

## Constraints

- ADR-085 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a vault write and a character write in two transactions, or an answer to the client before the commit is known.
- Wrong result to avoid: database work on the tick thread, or a lock order that differs between the social and the world side.
- Wrong result to avoid: freshness that restarts, or keeps running at another rate, inside the vault. Say in `docs/social.md` which rate applies.
- Thresholds and slot counts come from `economy.json`, which stays server-only. The client learns them from the packets.
- PostgreSQL may not be available here. If so, say in the PR which PostgreSQL tests did not run.
- No protocol version bump.
- Prompt 42 (duels) and fishing (carbon#334) run in parallel. Put vault code in new files, and limit edits to shared files (`WorldCommandKind`, `WorldCommandExecutor`, `WorldDirectory`, `OutboundBatch`, `OutboundTickBuffer`, `HudComposition`, `HudOverlayRenderer`, the locale files) to the lines that hook it in.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR explains the commit order and what a crash at each step leaves behind.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] The PR shows real client screenshots of the vault and of its log, in Vietnamese.
- [ ] `docs/social.md` and `docs/economy.md` describe the feature.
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

- Combat or income bonuses by guild level, withdrawing gold, several vault pages, and guild war.
