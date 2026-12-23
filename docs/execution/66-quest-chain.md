# 66 — Add the quest chain

> **Type:** feat
> **Scope:** `progression`, `server/world`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/quests.md`, `docs/README.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-107 decides the feature; read it first. Reserved: opcodes `0x408C`, `0x408D`; NPC 215; `NpcCapabilities` 1 << 9; `SystemNoticeKind` 98 and 99; `WorldCommandKind` 116 to 118; `CurrencyReason` 29; migration `0043_character_quests`; default key `L`.

## Findings

- Verified: daily bounties (ADR-077, `World/Bounties`) and the codex (ADR-079, `World/Codex`) already listen to kills, deliveries and discoveries; share their event sources.
- Suspected: some goals (craft, build, sleep, fish, enhance) have no single event yet; add the smallest hook at each place that decides success.

## Tasks

1. The chain works as ADR-107 D1 to D8 describe, with all 25 quests written in Vietnamese and English.
2. The tracker line, the quest book and the map marker work, and the first quest is understandable without reading any document.
3. Tests that prove: a scripted player can finish all 25 quests in order using only what the game offers; every id in `quests.json` exists; every goal kind counts once per event, only after acceptance, and finished states count at once; rewards exactly once under repeated requests, a full bag and a restart; total value against 3 hours of hunting; both SQL stores; creative mode gives no progress; no allocation per kill.

## Constraints

- ADR-107 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a quest that cannot be finished by a player who already killed, built or used up the thing it asks for.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the first quest on screen, the quest book, the elder's dialogue.
- [ ] `docs/quests.md` describes the feature and is linked from `docs/README.md`.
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

- Side quests, branching, party-shared quests.
