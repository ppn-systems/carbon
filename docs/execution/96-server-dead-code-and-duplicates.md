# 96 — Delete the server's dead code and give each duplicated rule one home

> **Type:** refactor
> **Scope:** `server`
> **Depends on:** 79, 80 and 82
> **Declared paths:**
> - `server/**`, `tests/server/**`, `tests/shared/**`
> - `engine/**` and `tests/engine/**` (only members that `server/` was the last to use)
> - `tests/architecture/**` (only stale allowlist entries), `docs/achievements.md`, `docs/quests.md`, `docs/survival-needs.md`

## Context

Prompts 76 to 82 split `AuthoritativeWorld` into classes (ADR-111). Prompt 83 cleaned the client. This one cleans the server, and closes issue #381. Read `tools/audit/README.md` for the tools.

## Findings

- Verified: `CompleteAsync` is written alike in the auction, mail and guild vault services, beside `HeldCommitQueue.CompleteAsync`. `ReadId` stands in `SqlAuctionStore`, `SqlMailStore` and `SqlSocialStore`; `Command` in `SqlGuildWarStore` and `SqlSocialStore`, beside `SqlCommitStore.Command`. `LogStoreFailure` stands in `ChatService` and `SocialState`; the rift and tower services log a store failure alike.
- Verified: `DuelService.MaxInvitesPerMinute` has no reader. The limit itself works: `Invite` keeps the last three ticks.
- Verified: the world keeps forwarders such as `ApplyDamageToPlayerLocked`, `OnMonsterKilledLocked` and `ApplyMonsterHitLocked` because tests reach them by reflection.
- Reported by the review of PR 422: `AuthoritativeWorld` keeps `_mutationSlotScratch` with `StageMutationSlotsLocked`, `_thornsScratch` and `StackSlotCap` without use, and layer and view-radius constants stand in several classes.
- Verified: the three documents name partial files that no longer exist.
- Suspected: many members that `tools/audit/DeadCode` lists for `server/` have tests as their only caller.

## Tasks

1. Go through every `server/` line of `DeadCode`. Delete what no product path uses, with its tests, unless the test guards a rule that still stands. What must stay becomes `internal` where it can. Check `#if DEBUG` code, reflection, JSON and packet generation before deleting.
2. Give each duplicated rule above one home. Run `find_duplicate_rules.py` for more. Code that only looks alike stays apart; say so in the PR.
3. Remove the forwarders of the world that only tests reach; the tests call the class that does the work.
4. Give the duel limit one source, the constant or the tuple.
5. Correct the three documents, and close #381 with what is left and why.

## Constraints

- No behaviour change: the transcript of `WorldMessageStreamTests` is identical on master and on the branch.
- No wire, schema, config key or environment variable change.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR gives the `DeadCode` count of `server/` before and after, and the reason for each group that stays.
- [ ] The PR says how the transcripts were compared, with the number of lines.
- [ ] The solutions also build in Debug.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Splitting `MonsterRewardService` or other classes further.
- Bugs found on the way: write them in the PR.
