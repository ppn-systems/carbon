# 67 — Add achievements and titles

> **Type:** feat
> **Scope:** `progression`, `social`, `desktop`
> **Depends on:** none; counters of features still in review are left out
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/achievements.md`, `docs/README.md`, `docs/social.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-108 decides the feature; read it first. Reserved: opcodes `0x500B`, `0x5022`, `0x5023`; `SystemNoticeKind` 100 and 101; `WorldCommandKind` 119 and 120; migration `0044_character_achievements`.

## Findings

- Verified: `PlayerCodexState` holds kill counts, biomes and items; tower progress and guild war results are stored; `GuildTagSync` pushes a tag to players in view.
- Verified: realm titles above names follow `UiSettings.ShowRealmTitles`.
- Suspected: the player card and target frame show names from different paths; the title must reach all of them.

## Tasks

1. Forty achievements and about fifteen titles work as ADR-108 D1 to D7 describe.
2. A new codex tab shows progress by group; the title can be chosen there and shows for others.
3. Tests that prove: each achievement can be reached and counts from the real event; existing characters get what they already earned, once and without forty banners at login; a title can only be chosen when earned; others see a change at once and on arrival; both SQL stores; creative mode gives nothing; ids in `achievements.json` exist and no id is used twice; no allocation per counted event.

## Constraints

- ADR-108 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: progress lost when a player leaves between the event and the next save, or a wire text built by the server instead of an id.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: the achievements tab, a player with a title seen by another, the banner.
- [ ] `docs/achievements.md` describes the feature and is linked from `docs/README.md`.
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

- Rewards in gold or stats, ranking lists.
