# 463 — Beasts of the deep, drawn

> **Type:** feat
> **Scope:** `resources/art/monsters`
> **Depends on:** nothing. The monsters enter the game with 461.
> **Declared paths:**
> - `resources/art/monsters/**`, `resources/art/catalog.cvg.json`
> - `tools/assets/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/**`, `tools/ci/test-seconds.json`
> - `docs/art/**`, `docs/screenshots/463-beasts-of-the-deep/**`

## Context

ADR-227 (accepted; on branch `refactor/458-ground-for-a-second-depth` until 458 is merged) puts an underworld below the mines, with four regions, eight species and one boss. Their drawing needs nothing of the code that is being written for it, so it is done now, beside it.

## Findings

- Verified: a rig is a file in `resources/art/monsters/` and a row in `catalog.cvg.json`; `ResourceTests` refuses a file without a row. A row may name an archetype that `monsters.json` does not have.
- Verified: `resources/art/README.md` holds the rules of rigs: builds, clips by way of attack, gestures, `deathStyle`, `phasePalettes`, markers.
- Verified: `RigDetailTests` counts 45 rigs and keeps a baseline of bones and clips; `MonsterAttackAnimationTests` and `CreatureRedrawTests` ask more of monsters and bosses.
- Verified: [380](../archive) and 381 redrew bosses and beasts to be read from every side. Theirs is the standard.

## Tasks

1. Draw the nine rigs below, each with its front, back and side, `idle`, `walk`, a clip for each way it attacks, and `deathStyle`.

| Archetype | Id | Region | What it is | How it fights |
| :--- | :--- | :--- | :--- | :--- |
| 146 | `glowcap_brute` | Glowcap Forest | a broad walker of root and rind, its head a lit mushroom cap | slow slam with both arms |
| 147 | `spore_drifter` | Glowcap Forest | a floating pod with trailing threads and a light inside | spits spores from afar, poison |
| 148 | `gloom_snapper` | Sunless Shore | a pale, blind, shelled jaw the size of a boulder | lies hidden in the silt with a fin or an eye stalk showing, then bites; slowing |
| 149 | `pale_wader` | Sunless Shore | a tall, thin, eyeless wading bird, taller than the hero | long thrust of the beak; bleeding |
| 150 | `shard_stag` | Crystal Forest | a stag with antlers and mane of crystal | charges; bleeding |
| 151 | `prism_weaver` | Crystal Forest | a spider with a body of cut crystal that breaks the light | shoots shards from afar; weakness |
| 152 | `magma_tortoise` | Sea of Fire | a low giant with a cracked crust of basalt over fire | stamps and burns the ground; burning |
| 153 | `kiln_hound` | Sea of Fire | a lean hound of soot with embers between its ribs, in packs | leaps; burning |
| 154 | `root_fire_keeper` | boss | the last priest of the Root Fire, grown together with charred roots round a living flame | sweep, slam, a spell that sets rings of fire |

2. `gloom_snapper` has two clips more: `hidden` (loops; nearly nothing shows) and `emerge`. 461 plays them.
3. What gives light in them (caps, threads, crystal, embers) is seen in the dark, by the means the rigs have.
4. The boss has its looks for phase two and rage, stands at least twice as high as the hero, and looks like none of the other bosses, `elder_rootwarden` above all.
5. No two of the nine, and none of them and an old monster, look alike when filled black at game size.
6. Let the tests take them in: rows, count and baseline, and the rules for bosses. Nothing old in the baseline changes.

## Constraints

- No entry in `monsters.json`, `spawning.json`, loot or localization, and no C# outside tests: the monsters do not appear in the game yet. To see them in the game while you draw, add them to the configuration locally and do not commit that.
- Shapes for each view stay within what comparable monsters have.
- No file of an old monster changes.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] For each of the nine a sheet with the four views and a filmstrip of walk, blow and death beside the hero, on dark ground at game size and enlarged. You have looked at each and improved it at least twice; the PR shows first and last.
- [ ] A sheet of all nine in solid black beside the monsters nearest to them.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Strength, behaviour, loot, names and sounds (461). Land and props (464).
