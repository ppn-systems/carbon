# 128 — Different bosses and lasting rewards in rifts and the tower

> **Type:** feat
> **Scope:** `resources`
> **Depends on:** none
> **ADR:** ADR-120
> **Declared paths:**
> - `resources/config/**`
> - `resources/art/**`
> - `server/Carbon.Application/World/**`
> - `engine/Carbon.Economy/**`
> - `engine/Carbon.Progression/**`
> - `engine/Carbon.Items/**`
> - `contracts/**`
> - `desktop/**`
> - `tools/balance-sim/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Bands repeat the same bosses, summons have the wrong level, and a rift pays nothing special.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Part 1, bosses, no ADR.
- First fix summons. MonsterSpawnService.cs scales summoned monsters by distance from the world spawn. In a tower or rift world use the attacker's own level and the same stat curves as ArenaGrounds.SpawnMonster, including the arena aggro and leash reach. Summons there pay nothing and must count as arena monsters, so a room cannot be cleared while they live. Branch feat/110 changes one line in this file: keep the edit narrow.
- Rift bands (4): gnoll_warchief, glacial_titan, elder_rootwarden, crimson_overlord.
- Tower bands (6): slime_king, orc_warlord, tidecaller_hydra, mire_matriarch, tempest_roc, crypt_warden.
- Do not use abyss_leviathan (a water boss). sun_scarab_pharaoh is the spare.
- Rooms are 20x20 tiles. A test runs each listed boss in an arena: it reaches the player, its leaps end inside the room, and it can be killed.
- Re-run the balance simulation. Every band's boss must be beatable in the 180 s floor and the 900 s run at the level of that band; tune with healthScale per band, not with monsters.json.
- A test asserts that rift bands name distinct bosses, tower bands name distinct bosses, and adds carry the floor level.

Part 2, rewards, ADR-120 amends ADR-106.
- New material 'rift_shard': a paid clear gives 1 + tier/5 (whole number). It counts inside the existing 5 paid clears a day.
- First clear of a tier, judged against the stored best_tier: 3 shards per tier, plus an ancient enchant scroll at tiers 5, 10, 15 and 20. It is paid also when the 5 daily rewards are used up. If the bag is full, the items go by mail (ADR-110). Pay once, in the same save as best_tier.
- Recipes: 12 shards for one ancient scroll, 8 for 3 rough gems, 15 for one decoration, 40 for a high-tier cut gem.
- The balance simulation shows the shard value per run at or below 60% of the gold of that run.
- RiftStatus carries the item rewards so the result window can list them.

Part 3, achievements. Append RiftTier = 21 (best tier) and WorldBossWins = 22 (qualified kills), three steps each: tiers 5, 12, 20 and wins 1, 10, 50. The last step of each has a title.

Stays out: new modifiers, leaderboards, new monsters, armour sets.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-120 before the code it covers and mark it Accepted (the owner delegated the decision).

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
