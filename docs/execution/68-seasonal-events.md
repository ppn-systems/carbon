# 68 — Add seasonal events

> **Type:** feat
> **Scope:** `server/world`, `items`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/seasons.md`, `docs/README.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-109 decides the feature; read it first. Reserved: opcodes `0x1139`, `0x4076`; NPC 216; `NpcCapabilities` 1 << 10; items 460 to 489; `StructureKind` 50 to 57; `SystemNoticeKind` 102 and 103; `WorldCommandKind` 121 and 122. No migration.

## Findings

- Verified: the wandering trader (ADR-089, `SettlementNpcSpawner.Wanderer.cs`) shows an NPC that comes and goes by schedule, and home decoration (ADR-092) how decorations are added.
- Suspected: lunar dates: compute the five dates of each year with two independent methods in a scratch script and record both in the PR; Vietnam and China can differ by a day (for example around Tết 2030), and Vietnam's date wins. The five events are Tết, Giỗ Tổ Hùng Vương (10th of the 3rd lunar month), Mid-Autumn, Halloween and Christmas.

## Tasks

1. Events work as ADR-109 D1 to D7 describe, all five with their own goods and Skyhaven decoration.
2. Christmas is running on the day this merges, so its content must be complete first.
3. Tests that prove: start and end to the second in Vietnam time, also over a restart and with the admin switch; no two events overlap; the keeper, decoration and themed monster come and go for players already online; token chance and level gap; exchange exactly once with a full bag and repeated requests; goods stay usable and placed decorations stay after the event; no good beats its ordinary counterpart; about 10 hours for a full shop; a test that fails when fewer than 12 months of dates remain; the clock is injected everywhere.

## Constraints

- ADR-109 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: Skyhaven map data changed for good by an event, or the client deciding by its own clock.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: Skyhaven at Christmas and at Tết, the festival shop, fireworks.
- [ ] `docs/seasons.md` describes the feature and is linked from `docs/README.md`.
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

- Player-made events, event quests, paid goods.
