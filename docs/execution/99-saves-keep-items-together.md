# 99 — Never save a character without what it exchanged items with

> **Type:** fix
> **Scope:** `server/world`, `server/identity`
> **Depends on:** 95
> **Declared paths:**
> - `server/Carbon.Application/**`, `server/Carbon.Handlers/Identity/**`
> - `server/Carbon.Abstractions/**`, `server/Carbon.Infrastructure/Persistence/**` (no schema change)
> - `tests/server/**`, `tests/shared/**`
> - `docs/persistence.md`, `docs/trade.md`, `docs/smelting.md` (only what a task makes untrue)

## Context

An audit followed every item and coin to the store; a second reader confirmed it, by reading only. In each case below an item can exist twice or be lost. Read ADR-053 D5, ADR-059 D4, ADR-085 D5, ADR-088, ADR-097 and ADR-103 D9 first. Prompt 96 cleans up in the same folders and prompt 100 runs beside this one: keep edits narrow in `AuthoritativeWorld`.

## Findings

1. Verified: `IdentityHandlers.HandleCharacterSelectAsync` reads the newest state of a character, may wait for the store in `ApplyCharacterLookAsync`, then enters the world with what it read. `AuthoritativeWorld.TryEnterWorld` ends the older session and ignores its newer state, so what that session gave away meanwhile is back in the bag.
2. Verified: `WorldDirectory.TryEnterWorld` ends an older session only in the world it enters. A guild war fighter selected on a second connection lives twice. When the war ends, the old bag replaces the new one. The normal client can do this with a remembered token.
3. Verified: `ApplyCharacterLookAsync` writes a whole row from that older state, past holds and past `CharacterWriteLedger`.
4. Verified: auction, mail and guild vault commits write the bag at once, but the chest or furnace that an item came from up to 10 s later. `OwesSave` knows trades and waiting records, not chunks.
5. Verified: `TrySnapshotAndLeaveForTransfer` drops the mark of a trade that is not saved yet, then the traveller is saved alone. A chest or furnace move just before a zone change has the same gap.
6. Verified: without farm plots, `WorldPersistenceFlusher.SaveAsync` writes chunks and characters in two transactions. `FarmCommit` already writes both in one.
7. Verified: `WorldCodexCoordinator` saves a codex whose load failed or is still running, so the few entries of this visit replace the stored ones for good. A failed load is never repeated.

## Tasks

1. A character enters with its newest state, taken in the step that ends every other session of it in any world. It is never live twice, and the world it left does not write it afterwards. The requested look is put on that state and saved with it.
2. A character's row is stored together with, or after, the chest, furnace, plot and trade partner rows it exchanged items with: in the flush, in an auction, mail or vault commit, and on a zone change.
3. A codex is written only after its load succeeded. A failed load is repeated, and what the player found or killed meanwhile is added, not lost.
4. Look for the same gaps in the other places that write one character's row or a row loaded after entry. Fix them or list them in the PR.

## Constraints

- No packet and no schema change. A new order of writes that contradicts an accepted ADR is a blocker issue.
- A player who takes an item from a chest can list, mail or donate it at once: the commit waits for the save, it is not refused.
- A chest or furnace move on its own starts no save. The tick allocates nothing new.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] For findings 1 to 5 and 7 a test that fails without its change; the PR lists them.
- [ ] A test stops the store after each single write of a flush, of a commit after a chest move, and of a zone change after a trade. After a reload no item or coin is doubled or gone.
- [ ] A test shows the war fighter of finding 2 live in one world only, with one bag, after the war has ended.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Server.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Items lying on the ground, which are never saved.
- Refusing a login while the account is online.
- Saving the world clock.
