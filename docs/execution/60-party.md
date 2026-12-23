# 60 — Add parties

> **Type:** feat
> **Scope:** `social`, `server/world`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/party.md`, `docs/README.md`, `docs/social.md`, `docs/economy.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-101 decides the feature; read it first. Reserved: opcodes `0x500A`, `0x5020`, `0x5021`; `SystemNoticeKind` 77 to 84; `WorldCommandKind` 100 to 103; `CurrencyReason` 31. Prompt 65 builds on the roster made here.

## Findings

- Verified: kill rewards are paid in `AuthoritativeWorld.Creatures.cs`, hit rewards through `ExperiencePoolState`, and drops are reserved with `LootClaim` (ADR-019).
- Verified: guild invites already show the invite, answer and expiry pattern, and `GuildTagSync` the push to other players.
- Suspected: bounty and codex progress hang on the same kill event; find every listener that credits only the killer.

## Tasks

1. Parties work as ADR-101 D1 to D8 describe, across worlds.
2. The party frame, the map markers and `/p` chat work, and the frame leaves room for the other HUD parts at 1280x720.
3. Tests that prove: invite, expiry, block, leader change, reconnect inside and after 5 minutes, disband; shares of Power, Potential, gold and items for 1 to 5 members at the distance limit, in another world, dead; the 10-stage cap; the sum over members equals the pool times the bonus and never more; one member gets exactly what a lone player gets today; vitals are sent at most twice a second and only to members; no allocation in the tick with 40 parties of 5.

## Constraints

- ADR-101 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a lone player's rewards changing, or a character in two parties after a relog.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the party frame in a fight, an invite, the map with markers.
- [ ] `docs/party.md` describes the feature and is linked from `docs/README.md`.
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

- Raids, item rolls, a party finder, stored parties.
