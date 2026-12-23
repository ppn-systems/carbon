# 54 — Add base defence waves

> **Type:** feat
> **Scope:** `maps/building`, `server/world`, `desktop`
> **Depends on:** ADR-096 (carbon#339) and 50 (home decoration, carbon#343), both merged
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `tools/balance-sim/**`
> - `docs/base-defence.md`, `docs/building.md`, `docs/README.md`, `docs/balance/**`
> - `tests/**`

## Context

ADR-096 decides the feature; read it first. Structure kind `48`, item `405`, recipe `206`, opcode `0x40A8`, `CurrencyReason` `26`.

## Findings

- Verified: monsters that are blocked can break player structures and trigger spike traps (ADR-046); a destroyed structure drops 25 % of its material.
- Verified: `ChunkDelta` is the versioned save of a chunk's structures and construction sites; `docs/building.md` has owners and guest rights.
- Suspected: a structure destroyed in a battle that also drops material, and is then restored, creates material. ADR-096 D4 restores it, so it must not drop anything.
- Suspected: chests, crafting stations and furnaces hold items or running work. Restoring a furnace must not copy or lose its content.

## Tasks

1. Base defence works as ADR-096 D1 to D9 describe, with a battle display.
2. The balance report shows the reward of a won battle against 20 minutes of hunting at the same level (D6).
3. Tests that prove: waves, sizes, timing and level; victory, a fallen post, and leaving for 30 s each end the battle once and pay at most once; every structure broken in the battle comes back once at half durability with owner, rotation, floor below and content, also after a restart in the middle and when a player built on or removed that tile meanwhile; no material, item or gold is gained by losing structures, traps or the horn; the horn is spent only on a start and given back when a restart cancels; no start in a village, in Skyhaven, in a cavern, without rights, within two hours, or as the ninth battle; battle monsters leave when it ends, pay nothing and count for nothing; ticks during a battle do not allocate in steady state.

## Constraints

- ADR-096 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: battle monsters that turn on a neighbour's house. They break only structures of the plot under attack.
- Wrong result to avoid: a world save between the damage and the restore that keeps the damage for good.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of a battle and of its result, in Vietnamese.
- [ ] `docs/base-defence.md` describes the feature and is linked from `docs/README.md`.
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

- Raids nobody asked for, player against player sieges, and new monsters.
