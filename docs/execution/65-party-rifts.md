# 65 — Add party rifts

> **Type:** feat
> **Scope:** `maps`, `server/world`, `desktop`
> **Depends on:** 60 (parties), merged
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/rifts.md`, `docs/README.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-106 decides the feature; read it first. Reserved: opcodes `0x4084`, `0x4085`; NPC 214; `NpcCapabilities` 1 << 8; `SystemNoticeKind` 94 to 97; `WorldCommandKind` 112 to 115; `CurrencyReason` 28; migration `0042_rift_progress`.

## Findings

- Verified: the challenge tower (ADR-095, `AuthoritativeWorld.Tower.cs`, `World/Tower`, `WorldDirectory.Tower.cs`) has arenas, waves, the clock, reconnect grace and daily or weekly claims; guild war moves several players at once and brings them back. Reuse both; do not write a third arena.
- Suspected: champion affixes in `MonsterAffixConfig` can carry some of the ten modifiers.

## Tasks

1. Rifts work as ADR-106 D1 to D9 describe, with all ten modifiers.
2. The offer window shows level, modifiers and who has agreed; the run shows room, clock and party.
3. Tests that prove: the offer and each way it ends; the held modifier pair; each modifier's effect; level limits for mixed parties; respawn and its 30 seconds; wipe, time-out, leave, disconnect, party disbanded and server restart return everyone once to Skyhaven alive with nothing lost; rewards once per member, the daily limit over midnight and restart, value against 20 minutes of hunting; no other gain inside; eight rifts side by side never touch; no allocation in the tick with 32 players.

## Constraints

- ADR-106 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: rewards farmed by swapping members, or a modifier pair that cannot be beaten at level 1.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the offer, a room, the boss, the result.
- [ ] `docs/rifts.md` describes the feature and is linked from `docs/README.md`.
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

- Random maps, keys, ranking lists, solo rifts.
