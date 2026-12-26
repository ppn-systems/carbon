# 76 — Split the client session by responsibility

> **Type:** refactor
> **Scope:** `desktop/networking`
> **Depends on:** none; 72 and 78 change other client files in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/**`
> - `desktop/Carbon.Desktop.Abstractions/**`
> - `desktop/Carbon.Desktop/**` only where a caller or composition needs the new type
> - `tests/desktop/**`, `tests/architecture/**`
> - `docs/adr/ADR-111-world-features-as-classes.md` is read, not edited

## Context

ADR-111 decides the shape; read it first, D3, D6, D7 and D8 above all. `MultiplayerSession` is 26 partial files and more than 6,000 lines.

## Findings

- Verified: areas already split well are `RiftSession`, `DeathSession`, the mail, auction, pets, quests and party sessions; follow them.
- Verified: `python3 -I tools/audit/field_clusters.py MultiplayerSession desktop/Carbon.Desktop.Networking/Session/MultiplayerSession*.cs` lists which members share which fields. Sign-in, profile and token calls in `MultiplayerSession.Auth.cs` use only the connection; remote entity presentation uses only the replicated world.

## Tasks

1. Move each responsibility that still lives in the partial files into a class that owns its fields: sign-in and profiles, world entry and reconnect, local movement and prediction, actions and mutations, building, remote entity presentation, and the small per-feature parts.
2. `MultiplayerSession` keeps the connection, the lifecycle, the packet subscriptions and the forwarding its interfaces need.
3. An architecture test holds the list of partial files `MultiplayerSession` may still have; it may only shrink. It reports a new file by name with the remedy.
4. Each new class has tests of its own where the old tests needed the whole session for no reason.

## Constraints

- No behaviour change (ADR-111 D7): the same packets in the same order, the same saved records, the same tick order, no new lock and no new allocation in the tick or frame. A defect found on the way is listed in the PR, not fixed in it.
- Wrong result: a new class that receives `AuthoritativeWorld`, `WorldDirectory` or `MultiplayerSession`, or a wide interface that mirrors one of them, and reaches back through it. That moves text, not responsibility.
- One commit per extracted feature, each building with its tests green, so the review can follow it. Move code first and change it only where the new boundary needs it.
- The threads and locks that guard the replicated world and the inbox stay as they are; read `carbon-network` before moving any of it.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR has a table of old file, new class, fields owned and lines, and the size of `MultiplayerSession` before and after.
- [ ] The guard test fails when a new partial file is added.
- [ ] Existing tests pass with no changed expectation; changed construction code is listed.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- HUD, scenes and rendering (prompt 78).
- New features, renamed packets.
