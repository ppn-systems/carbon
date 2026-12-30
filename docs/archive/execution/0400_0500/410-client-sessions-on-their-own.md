# 410 — Let the client's network features stand without the session that builds them

> **Type:** refactor
> **Scope:** `desktop/networking`
> **Depends on:** none (prompt 409 runs beside it, in `server/`)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/`
> - `tests/desktop/`
> - `tests/architecture/Carbon.Architecture.Tests/`
> - `desktop/`, `tests/` and `tools/`: only `using` lines and names that a move forces
> - `docs/adr/ADR-216-*.md`
> - `docs/`: only a moved path in a document that names it
> - `docs/execution/410-client-sessions-on-their-own.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-215 gave `server/Carbon.Application` three levels and a guard whose list of pairs only gets shorter. The client's projects have the same trouble and no such guard. This prompt makes the guard fit any project and clears the first one, `Carbon.Desktop.Networking`. The HUD and the rendering follow in prompts of their own and need the guard.

## Findings

A scan by text, so measure again with the guard.

- Verified: `Carbon.Desktop.Networking` has about 25 pairs of areas that name each other among 27 areas, and nearly all are with `Session`.
- Verified: `Session` holds two levels. `MultiplayerSession`, `SessionCore`, `SessionHero`, `SessionScene`, `SessionServices` and `SessionPartingList` build and drive every feature. `SessionFeature`, `PacketOutbox`, `MutationReplies`, `RequestRejections`, `SessionFeedback` and `ServerBusyException` are what every feature uses.
- Verified: outside `Session`, `Player` with `Replication` and `Replication` with `World` name each other.
- Suspected: `Carbon.Desktop.Hud` has about 64 pairs and `Carbon.Desktop.Rendering` about 42. Record what the guard measures; do not break them here.

## Tasks

1. Write ADR-216, status Proposed: the three levels of ADR-215 hold in the client's projects too, each project with its own list.
2. Make the guard of `AreaDependencyTests` take a project: its root namespace, its shared area, its composition area and its list. The server's rules and `AreaPairAllowlist.txt` stay as strict as they are. Give `Carbon.Desktop.Networking` a list of its own.
3. Move the shared types of `Session` into an area below the features, a few per commit.
4. Break the remaining pairs of `Carbon.Desktop.Networking`, one commit each, and shorten the list with each.

## Constraints

- Moves and dependencies only. No change of behaviour, of the order in which features start, part or are told of a reconnect, of threads or locks, of packets or of messages.
- The plausible wrong result: a feature is parted or cleared in another order on leaving a world or on a reconnect. Where no test holds that order, write one first and see it pass on the old code.
- Do not edit `AreaPairAllowlist.txt`: prompt 409 shortens it at the same time.
- Move a misplaced piece first; a narrow interface only when no move is right. No forwarding type and no copy under the old name.
- `MultiplayerSessionPartsTests` and the other guards are not loosened; they may follow a moved name.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard fails for the server and for `Carbon.Desktop.Networking` alike on a new pair and on a stale entry, each shown by a test.
- [ ] No feature of `Carbon.Desktop.Networking` names the area that builds the session, except cases the guard lists with a reason.
- [ ] The pull request states the pairs before and after, a reason for each pair that is left, and the measured pairs of `Carbon.Desktop.Hud` and `Carbon.Desktop.Rendering`.
- [ ] Every pushed commit builds `Carbon.slnx`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- `Carbon.Desktop.Hud`, `Carbon.Desktop.Rendering` and the other client projects, beyond forced names.
- Faults you find on the way: list them in the pull request, do not repair them.
