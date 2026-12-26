# 64 — Add mounts

> **Type:** feat
> **Scope:** `simulation`, `items`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/mounts.md`, `docs/README.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-105 decides the feature; read it first. Reserved: items 440 to 442; recipes 215 and 216; status effect 21 `unsaddled`; `SystemNoticeKind` 93. No opcode and no migration.

## Findings

- Verified: boats (ADR-094, `AuthoritativeWorld.Boats.cs`, `docs/boats.md`) derive speed on both ends from the held item and are predicted; follow that design.
- Verified: `MovementSystem.BaseWalkSpeed` is 180 and `SprintSpeed` 300.
- Suspected: status effects reach the client some ticks after the hit; prediction must correct once and without a visible jerk.

## Tasks

1. Mounts work as ADR-105 D1 to D7 describe, with drawings of the rider in four directions and a walk cycle.
2. Other players see the mount.
3. Tests that prove: speed per mount on road, grass and slowing ground; client and server agree over a replay with mounting, dismounting and a hit in between; no attack, skill, harvest or sprint while riding; unsaddled for 6 seconds; not in water, caverns, dungeon worlds, duels or war; wear and breaking; server speed checks accept the new top speed and still refuse a faster client; price and recipes against hours of play; no allocation in movement.

## Constraints

- ADR-105 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a mount that lets the player outrun every fight, or a speed limit loosened for everyone.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: each mount being ridden, another player on a mount.
- [ ] `docs/mounts.md` describes the feature and is linked from `docs/README.md`.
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

- Mounted combat, passengers, mounts that stand in the world.
