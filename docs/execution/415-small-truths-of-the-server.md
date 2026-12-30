# 415 — Report failed background work and say server facts once

> **Type:** refactor
> **Scope:** server
> **Depends on:** 409, 414
> **Declared paths:**
> - `server/**`
> - `contracts/**`: only a removed name
> - `tests/server/**`
> - `tests/architecture/Carbon.Architecture.Tests/*Allowlist.txt`: only shorter
> - `docs/execution/415-small-truths-of-the-server.md`
> - `docs/archive/execution/0400_0500/`

## Context

A survey of the server found one fault and a few facts written twice. Each is small; together they are one pass over the server after prompt 409 has moved its files.

## Findings

- Verified: `QuestStoredBest.ReadLocked` starts a task that reads the stored best and nobody observes. If the read fails, the quest goal stays where it was and nothing is logged.
- Verified: `PasswordRenewal`, `SaveSoon`, `QuestStoredBest` and `HuntFlush` each start background work with a policy of their own for errors.
- Verified: `AuctionListingState` is named nowhere; `SqlAuctionStore` writes the states as 0 to 3 in its SQL.
- Verified: `InventoryHandlers.HandleListInventoryAsync` maps an item to `ItemSlotWire` and `ItemStackWire` by hand while `ItemRows` in `Carbon.Host` calls itself the one writer.
- Verified: `OutpostRaising` and `SeaGuardRaising` share the steps from scaling to the monster's birth. The guards of a treasure (`GuardRaising`) are plain on purpose until the owner says otherwise.
- Verified: `GuildWarHandlers` accepts a missing service and then ends the request without a reply; production always passes one.
- Verified: the dead-code audit names unread members in `server/`, among them `AuthoritativeWorld.GetCharacterSaveStamp` and `CountUnsaved`, `IMaterialSource.CountOf` with its implementers, and fields of several outcomes and snapshots.

## Tasks

1. In a commit of its own (`fix`): a failed read of the stored best is logged with character and quest, and tried again at the next occasion that reads it. The test fails on the old code.
2. Let the four kinds of background work share one rule for errors where that makes the code shorter; keep each one's own guard against running twice.
3. Name the auction states once and let the SQL take them from there. The stored numbers do not change.
4. Map an item to its wire row in one place that handlers and host can both use, without a new layer edge.
5. Raise the guards of outposts and sea places through one method.
6. Make the guild war service required, and remove the unread members of `server/` under the rules of prompt 414.

## Constraints

- The plausible wrong result: guards drawn from the same random stream in another order, so that worlds differ. Another: a retry that asks the database every tick.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. 409 must be merged; read where it has moved things.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] `QuestStoredBest`: a store that fails once leaves a log line and the goal advances after the next read.
- [ ] Recorded runs of outposts and sea places pass with no changed expectation.
- [ ] No packet, column or stored value changed.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Limits on how often a request may be sent; the refusal codes; the lists of `WorldFeatures` and `WorldTickOrder`.
- Faults found on the way: list them in the pull request.
