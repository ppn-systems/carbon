# 414 — Remove members nobody reads

> **Type:** refactor
> **Scope:** repo
> **Depends on:** 411, 412, 413 (shared files)
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `graphics/**`
> - `desktop/**` except `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Networking/**,` `server/**`: only the argument or initialiser a removed member forces
> - `tests/**,` `tools/**`: only what a removed member forces
> - `docs/**`: only a removed name in a living document
> - `docs/execution/414-what-nobody-asks-for.md`
> - `docs/archive/execution/0400_0500/`

## Context

`tools/audit/DeadCode` found 156 members that no code names, on master at ec058cdbf, against no orphan art, no unused text and no unread config key. Values computed, sent or filled in and never read are the costly part: they look as if something relied on them.

## Findings

- Verified: the audit's `unreferenced` rows for this scope include `RoomStats` (six counts), `MonsterArchetypeSpec` (four), `BountyContractView` rewards, `ProfileStatusOutcome` (five), `CharacterRosterEntry` (four), `BalloonSky` (five), `DoorPalette` (seven), `WorldPortalLink` (three), `GlDebugOutput`, `IGameWindow.DisplayChanged` and `OggPcmSource.SeekToStart`.
- Suspected: a part of the rows is false. The tool does not see reflection, JSON binding and Nalix' generator, and a positional record's property may be used by its equality (`NameplateTitleKey`, cache keys).

## Tasks

1. Run the audit on fresh master and judge each `unreferenced` row of the scope: remove, or keep with the reason in a table in the pull request.
2. Where a removed value was computed or carried only for this member, remove that work too, up to its source inside the scope.
3. Look through the `test-only` rows for production code that only its own test calls, and remove both where nothing else is lost. A seam that tests need stays.

## Constraints

- The plausible wrong result: a wire or save field removed because the client does not read it. No packet, database column or saved format changes here; list such fields instead. Another: a config property removed so that its key is refused or ignored.
- Refactoring only: nothing a player sees or an operator reads changes, except where a task says so. No recorded hash, golden or picture is written again.
- By the owner's word: no version number rises, no other game is named, and locally only an incremental Release build, the tests named below and the architecture tests run. `tools/ci/verify.sh` is not run; CI does the rest.
- No abstraction beyond the tasks, no forwarding member under an old name, no guard or limit loosened.
- Prompts 409 (`server/`) and 410 (`desktop/Carbon.Desktop.Networking/`) run beside this one. A row in those directories is left to a later prompt.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker, not an ad-hoc change.

## Definition of done

- [ ] The audit's `unreferenced` rows of the scope are gone or each has its reason in the pull request.
- [ ] `WireAudit` and the wire manifests are unchanged.
- [ ] No test was removed without naming what it held.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet run --project tools/audit/DeadCode -c Release -- . /tmp/deadcode.tsv
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Dead rows of `server/` and `Carbon.Desktop.Networking`; `StaticOpCode` and `Validate` members of packets.
- Faults found on the way: list them in the pull request.
