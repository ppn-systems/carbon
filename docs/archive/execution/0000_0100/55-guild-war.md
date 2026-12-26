# 55 — Add scheduled guild war

> **Type:** feat
> **Scope:** `social`, `server/world`, `desktop`
> **Depends on:** ADR-097 (carbon#339), 42 (duels) and 44 (guild vault, carbon#342), all merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Social/**`, `contracts/Carbon.Contracts.Common/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/maps/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/guild-war.md`, `docs/social.md`, `docs/README.md`
> - `tests/**`

## Context

ADR-097 decides the feature; read it first. Opcodes `0x5009` and `0x501E`, migration `0038_guild_war`.

## Findings

- Verified: `WorldDirectory` builds every world of `worlds.json` at boot, and `ExecuteWorldTransferAsync` moves a player with an explicit destination, restoring the source world when entry fails.
- Verified: duels (ADR-084) hold the player against player damage, the state restored on leaving, and what is never saved. Extend that code from two players to two sides; do not write a second damage path.
- Verified: free numbers for this prompt are `SystemNoticeKind` 71 to 75 and `WorldCommandKind` 85 to 89. Take no others.
- Verified: a player whose saves a vault commit holds (`AuthoritativeWorld.IsBagLocked`) must not enter a war.
- Suspected: the transfer saves the character on the way in and out. What is saved during a war must be the state from before it.

## Tasks

1. Guild war works as ADR-097 D1 to D9 describe: challenge, answer, sign up, war, result and renown in the guild directory.
2. The war display shows score, flags, time and the respawn wait; flags and sides are told apart by shape or text as well as by colour.
3. Tests that prove: ranks, sizes, the 24 hours, time limits and the fifth war refused; flags, points, the end at 600 and at 15 minutes, a tie; no damage to one's own side, to people outside, from pets or projectiles after the end; nobody dies, wears gear, uses items or gains gold, power, skill or bounty progress; each way out (end, leaving, disconnect, guild left or disbanded, server restart) returns the player once to where and how they were; saves during a war hold the state from before it; the daily limits of D7 across midnight and a restart; a cancelled war counts for nothing; two wars side by side never touch each other; ticks do not allocate in steady state with 20 fighters.

## Constraints

- ADR-097 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a player in a duel, a trade, a tower run or a base defence also entering a war.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 3 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures of the challenge, the war and the result, in Vietnamese.
- [ ] `docs/guild-war.md` describes the feature and is linked from `docs/README.md`.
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

- Land to own, stakes in gold, spectators and seasons.
