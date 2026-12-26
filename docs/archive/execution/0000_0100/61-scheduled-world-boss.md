# 61 — Add the scheduled world boss

> **Type:** feat
> **Scope:** `creatures`, `server/world`, `desktop`
> **Depends on:** none; 60 runs in parallel and both touch kill rewards
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/world-boss.md`, `docs/README.md`, `docs/monsters.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-102 decides the feature; read it first. Reserved: opcode `0x1137`; `SystemNoticeKind` 85 to 87; `CurrencyReason` 27; items 490 to 494 if a boss needs its own material.

## Findings

- Verified: `BossLairSystem` with its `ILairSource` types spawns lair bosses, `spawning.json` lists them, and `ThreatTable` tracks threat.
- Verified: the weather service (ADR-091) shows a schedule from UTC periods and the secret key, and `WorldEventBannerWidget` shows event banners.
- Suspected: spawning far from any player needs loaded chunks; check how lairs and chunk streaming treat a boss nobody is near.

## Tasks

1. The event works as ADR-102 D1 to D9 describe.
2. The client shows the announcement, a map marker, a countdown, the player's own contribution and the result.
3. Tests that prove: the schedule across restarts and clock steps, the skipped turn without a valid spot, no repeat of the last species; health growth keeps the fraction and stops at 30; both ways to qualify and just missing them; one reward per character per turn, also with relog, full bag and death; no reward on time-out; structures untouched; the leash; reward value against 15 minutes of hunting at stages 10, 40 and 100; tick time and outgoing bytes with 50 players around the boss, with no allocation in steady state.

## Constraints

- ADR-102 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a player who logs in twice or changes world getting two rewards, or the client learning the next spot before the announcement.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the announcement on the map, the fight, the result.
- [ ] `docs/world-boss.md` describes the feature and is linked from `docs/README.md`.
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

- Ranking lists, new boss species, bosses at sea.
