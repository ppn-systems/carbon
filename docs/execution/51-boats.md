# 51 — Add boats

> **Type:** feat
> **Scope:** `simulation`, `server/world`, `desktop`
> **Depends on:** ADR-094 (carbon#339), merged
> **Declared paths:**
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/boats.md`, `docs/README.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-094 decides the feature; read it first. Items `403` and `404`, recipes `204` and `205`.

## Findings

- Verified: `water.json` gives speed per depth tier and oxygen; swimming drains stamina by `stamina.json`. `PredictionReconciler` replays movement on the client.
- Verified: `EntitySpawn` and `EntityEquipmentChanged` carry `EquippedWeaponId` to other clients.
- Suspected: selecting another hotbar slot reaches server and client prediction on different ticks. A speed change that follows the slot then causes a correction. Measure it, and make both sides change on the same input.
- Suspected: item 403 and 404 sit after a gap in the ids; other prompts fill 384 to 402.

## Tasks

1. Boats work as ADR-094 D1 to D7 describe.
2. The player and others see the hull under the character, facing the way it moves, with a wake.
3. Tests that prove: speed at every depth for both boats, on server and in prediction, with no correction over a voyage that starts, turns, changes slot and lands; no stamina or oxygen use on board, and both again on leaving; attacks, skills, sprint and jump refused by the server; wear by distance time and by hits, and the boat breaking in deep water leaves a living swimmer; a boat in the bag, or selected on land, does nothing; other clients learn of a boat through the existing packets.

## Constraints

- ADR-094 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a client that claims to be on a boat. The server decides from its own hotbar and depth.
- Wrong result to avoid: a boat crossing land, cliffs or walls, or its speed kept for a tick on shore.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of both boats, and one seen by a second client.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] `docs/boats.md` describes the feature and is linked from `docs/README.md`.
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

- Passengers, cargo, boats left on the water, and fighting from a boat.
