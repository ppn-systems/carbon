# 127 — Every boss has a piece of gear worth hunting

> **Type:** feat
> **Scope:** `resources`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `resources/config/**`
> - `resources/art/**`
> - `engine/Carbon.Economy/**`
> - `engine/Carbon.Items/**`
> - `server/Carbon.Application/World/WorldBoss/**`
> - `server/Carbon.Application/World/**`
> - `tools/balance-sim/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Bosses drop trophies and gold but nothing of their own, and two have no trophy.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

There are 10 isBoss monsters: abyss_leviathan, crimson_overlord, glacial_titan, elder_rootwarden, mire_matriarch, tempest_roc, sun_scarab_pharaoh, tidecaller_hydra, gnoll_warchief, crypt_warden.

Items
- One signature item each: 6 accessories (Stormeye Pendant is the only tier-6 accessory today) and 4 weapons spread over sword, axe, bow and staff. Do not make armour.
- Tier 4: gnoll_warchief, tidecaller_hydra, sun_scarab_pharaoh. Tier 5: elder_rootwarden, mire_matriarch, glacial_titan, crypt_warden. Tier 6: crimson_overlord, tempest_roc, abyss_leviathan.
- Use only existing stat fields. The total value is at most 5% above the best crafted item of the same tier; each item leans on one stat the crafted one lacks.
- Add trophies 'leviathan_scale' and 'warden_sigil'. New item and recipe ids are appended, never reused. vendorBuyable is false.

Sources
- Direct drop from the boss: 2%.
- Craft path: 5 of that boss's trophy (trophies drop at entry weight 10 today) plus materials of the tier. The two new trophies use the same weight.
- Scheduled world boss: a qualified player rolls the piece of that species at 1%, on the gameplay entropy key.
- Keep the existing trophy to scroll and trophy to gem recipes.
- Drop rates stay server-only.

Art: vector icons through the existing item art catalog and its baseline test. Names and hints in vi and en.

Balance simulation: report expected kills per signature item (target 15 to 35 with both routes) and fail when one is stronger than the 5% rule.

Documents
- enchanting.md: swift_boots is 3/5/7/10/13% in the config, not 1/2/3/4%; add wind_stride; fix the pool count to 30; fix the +10 multiplier against docs/enhancement.md.
- monsters.md: stat curve caps against spawning.json.
- Re-read each number from the config before writing it. Branch feat/110 also edits monsters.md, so change only the sentences that are wrong.

Stays out: new armour sets, new stats, spawn or lair changes.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
