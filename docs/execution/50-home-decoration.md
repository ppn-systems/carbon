# 50 — Add home decoration and cosiness

> **Type:** feat
> **Scope:** `maps/building`, `server/world`, `desktop`
> **Depends on:** ADR-092 (carbon#339), merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/Carbon.Contracts.Entities/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`, `graphics/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/building.md`, `docs/survival-needs.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-092 decides the feature; read it first. Structure kinds `36` to `47` are yours, in the order of D1.

## Findings

- Verified: `structures.json` and `StructureKind` define what can be built; furniture such as `wood_table` is the model, with `minifiable` packing (ADR-046) and guest rights.
- Verified: `RoomDetector`, `RoomStats` and `RoomRoleClassifier` (`engine/Carbon.Maps/Building/Rooms`) find enclosed rooms and their role bonus; `docs/survival-needs.md` lists rest rates and mood.
- Suspected: structure sprites, collision and the build palette each keep a table by kind that a new kind must join. Guards may list kinds.

## Tasks

1. The twelve pieces can be built, rotated, packed, damaged and drawn, with names in every locale.
2. Cosiness works by ADR-092 D2 and D3, on the server, and the room indicator shows its level.
3. Tests that prove: points, the halving and the cap for repeated pieces, and each threshold exactly; the rest and mood effects stop on leaving the room or opening a wall; placing or removing a piece updates the level; blueprints and pieces outside a closed room count nothing; no combat number or income changes; ticks do not recompute rooms that did not change.

## Constraints

- ADR-092 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a piece that blocks a door or traps a player. Rugs and wall pieces do not collide.
- Wrong result to avoid: refunding more material than a piece costs, by packing or deconstructing.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR has a table of the pieces with points and materials, and real client captures of a decorated room and of the palette, in Vietnamese.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] `docs/building.md` and `docs/survival-needs.md` describe the feature.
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

- Showing real items on a rack, dyes, and selling furniture.
