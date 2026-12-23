# 63 — Add pets

> **Type:** feat
> **Scope:** `creatures`, `ai`, `server/world`, `desktop`
> **Depends on:** none
> **Declared paths:**
> - `contracts/**`
> - `engine/**`
> - `server/**`
> - `desktop/**`
> - `resources/**`
> - `docs/pets.md`, `docs/README.md`, `docs/monsters.md`
> - `tools/balance-sim/**`, `docs/balance/**`
> - `tools/screenshots/**`, `docs/screenshots/**`
> - `tests/**`

## Context

ADR-104 decides the feature; read it first. Reserved: opcodes `0x120C`, `0x123E`; `EntityKind` 5; items 426 to 439; recipes 217 to 219; `SystemNoticeKind` 90 to 92; `WorldCommandKind` 108 to 111; migration `0041_character_pets`; default key `K`.

## Findings

- Verified: monster behaviour is in `Carbon.AI`, spawning in `MonsterFactory`, and rewards are paid in `AuthoritativeWorld.Creatures.cs`.
- Verified: the fight code behind duels and guild war (`server/Carbon.Application/World/Bouts`) decides who may hit whom.
- Suspected: many switches over `EntityKind` treat everything that is not a player as a monster; check each, on both ends.

## Tasks

1. Pets work as ADR-104 D1 to D8 describe.
2. The pet window shows the stable, level, food and the trait; a small frame shows the active pet.
3. Tests that prove: taming limits, chance growth and that a failed or repeated request never loses a treat without a try; no loot or Power from a tamed monster; six pets at most; pet damage under 10 % of the owner's at stages 5, 40 and 100; kills by a pet credit the owner once; pets never hurt or are hurt by players; hidden and restored in duels, war, tower, water, on boats and on world change; knocked out and back after 3 minutes, also over a relog; both SQL stores; the tick with 200 players with pets, measured before and after.

## Constraints

- ADR-104 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: a pet used as a shield that keeps monsters busy forever, or a pet that attacks from outside its owner's reach.
- Take only the numbers reserved above. If one is taken or retired on `master`, open a blocker issue.
- Other prompts (60 to 69) run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, NPC, item, structure and locale files, schema migrators) to the lines that hook it in, and merge `master` before the gate.
- The world tick allocates nothing in steady state, and packets are leased (ADR-043).
- Every player text exists in Vietnamese and English. New windows use the night glass style and work with keyboard and mouse.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of the last task pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR shows real client captures, in Vietnamese, of: a pet beside its owner, a fight with a pet, the pet window.
- [ ] `docs/pets.md` describes the feature and is linked from `docs/README.md`.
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

- Breeding, trading pets, pet gear, riding pets.
