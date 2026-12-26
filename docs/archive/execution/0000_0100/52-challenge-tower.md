# 52 — Add the challenge tower

> **Type:** feat
> **Scope:** `maps`, `server/world`, `desktop`
> **Depends on:** ADR-095 (carbon#339), merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`, `contracts/Carbon.Contracts.Common/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `tools/balance-sim/**`
> - `docs/challenge-tower.md`, `docs/README.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-095 decides the feature; read it first. NPC `213`, opcodes `0x40D8` and `0x40DC`, migration `0037_tower_progress`, `CurrencyReason` `25`.

## Findings

- Verified: `WorldDirectory` builds every world of `worlds.json` at boot and `ExecuteWorldTransferAsync` moves a player with an explicit destination, restoring the source world when entry fails. It treats any `Dungeon` world as a cavern when a portal tile is given.
- Verified: `WorldGeneratorFactory` maps `generatorKind` to a generator; the server and the client both build terrain from it. `fortune_teller` in `npcs.json` is the model for a hub NPC that opens a window.
- Verified: migrations are applied by id, so `0037` works while `0034` to `0036` are still on other branches.
- Suspected: a character saved in the tower world would load there after a restart. ADR-095 D8 sends them to Skyhaven.

## Tasks

1. The tower works as ADR-095 D1 to D8 describe, with a window at the NPC and a run display in the arena.
2. The balance report shows the gold and value of a full week of rewards against two hours of hunting at the same level (D5).
3. Tests that prove: floors, timer, levels and boss floors; checkpoints; death, time out, leaving, disconnect past 60 s and server restart all end the run and return the player once, alive, with nothing lost; the seventeenth player is refused and an arena is reused clean; each milestone pays once a week across the week change and across two requests at once, and a store failure neither pays nor marks it; tower monsters pay nothing and count for nothing; two runs side by side never see or hit each other; an idle tower adds no allocation to the tick.

## Constraints

- ADR-095 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: teleport scrolls, waystones, portals, resting or logging out used to keep a run alive or to skip a floor.
- Wrong result to avoid: sending wave contents or reward chances to a client before they happen.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of the window and of a boss floor, in Vietnamese.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] `docs/challenge-tower.md` describes the feature and is linked from `docs/README.md`.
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

- Groups, leaderboards and a queue.
