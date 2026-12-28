# 378 — Land one wins back

> **Type:** `feat`
> **Scope:** camps and ruins held by monsters in the overworld, and what is there once they are beaten
> **Depends on:** nothing; part 2 on part 1
> **ADR:** 205, written in part 1 (D1 to D8), completed in part 2 (D9 to D13)
> **Parts:** two pull requests, each on its own branch
>
> 1. `feat/378-land-one-wins-back`: D1 to D8, the place, its garrison, its fall, the memory of it
> 2. `feat/378-2-after-the-banner-falls`: D9 to D13, the chest, the fire, building on, the map, the looks
>
> **Declared paths:** `contracts/`, `engine/Carbon.Maps/`, `engine/Carbon.Creatures/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`

## Context

Monsters of the open land appear by a budget round each player (ADR-118). A walk of a thousand tiles meets villages, shrines, mines and balloons, but no place that is one thing before a fight and another after it.

What exists and can be built on:

- **A place in the land.** `WildBalloonResolver` puts one balloon into a cell of 1,152 tiles from the public seed alone, whatever order chunks load in, clear of villages, caves and rivers; `WildBalloonMaterializer` builds it and `GeneratedSiteStreamer` does so as chunks load, on server and client alike. This is the pattern for a site. The village rules (`LandmarkRules`, `PointOfInterestKind`) are not: whatever is one of them counts as a safe village for spawning, the world boss, the war horn and treasure (`IsNearAny`).
- **A garrison.** `MonsterPlacer` and `MonsterFactory.Spawn`, the guards of a treasure (`GuardRaising`, `GuardWatch`) and the packs of a motherlode (`MotherlodePacks`) raise monsters at a place; ranks are in `MonsterRankPolicy`.
- **Species.** `gnoll_raider`, `gnoll_trapper`; `skeleton_archer`, `bone_stalker`; `ash_wraith`, `orc_shaman`, `crimson_demon`. No new species is needed.
- **Pieces.** Walls, fence, barricade, banner, campfire, standing torch, crypt chest, and pillars are in `structures.json`.
- **Memory.** `ChunkDelta` holds what changed in a chunk. `Props` and `Buildings` are sent to clients; `Contents` and `Battle` stay on the server.

Traps found in the code:

- Generated pieces belong to `StructureOwners.World`: nobody may take them down, hit them or build beside them (`BuildAuthority`, `StructureStrikes`). That is right before the fall and wrong after it.
- A chunk is generated anew at every load and then its delta is laid over it. Whatever the fall changes must be known when the site is materialised, also on the client, also in a chunk of the site other than the one that holds the memory. Else the fence stands again after a walk away.
- A changed generator needs a higher `ProceduralWorldGenerator.GeneratorVersion`, and a changed delta a higher `ChunkDeltaCodec.FormatVersion`. Worlds made before are then refused; that is accepted.
- The chunk, the delta and the site search run on the tick path or ahead of it (`SitePrewarmer`); a search on the tick stalls the server.

## Decisions

**Part 1**

- **D1, three kinds.** A **gnoll camp** (fence of stakes, barricades, tents or stores, fire) on plains, savanna and woods; a **broken watchtower** (ring of broken stone walls and pillars) held by the dead on tundra, hills and desert; an **ashen altar** (standing stones round a slab, torches) held by a cult of wraiths, shamans and demons in swamp, jungle and burnt land. Which biome gets which stands in one table. Each kind has at least three layouts, turned and mirrored by the seed, 11 to 17 tiles across.
- **D2, where.** By cells of their own, about one site in a square of 600 tiles, none within 250 tiles of the first spawn, at least 48 from villages, shrines, balloons and cave mouths, on dry level ground, reachable on foot. From the public seed alone; the same on server and client.
- **D3, how strong.** The stage is that of the ground, as for wandering monsters. The numbers (guards, ranks, distances, loot) stand in a new server-only document `outposts.json`, checked at loading.
- **D4, the garrison.** Four to seven guards and a leader of champion rank with a name of its own kind, raised when a player comes within sight range and nobody has seen the place empty; they leave unseen when all players are far, and a leader that was hurt is whole again. They walk about their place and do not leave it far (leash). They count for no wandering budget; no wandering monster appears inside. They pay like any monster of their rank. A place whose guards were killed fills again after a time while its banner stands, never in view of a player.
- **D5, the banner.** In the middle stands a war banner, a new piece with durability. It cannot be harmed while the leader lives, and says so. After the leader's death any player's blows bring it down. Nothing but this piece of the site can be harmed before the fall.
- **D6, freed.** With the banner the place falls: remaining guards flee and are gone, a notice in each language names the kind of place, everyone near sees it, and it counts as a deed of all who fought there (for a quest or an achievement later).
- **D7, for good.** The fall is kept with the chunk and holds through unloading, a restart and a return years later: no garrison, no banner, no wandering monster ever appears within the place. On a server it is freed for everybody.
- **D8, one rule, one owner.** Whether a site is held, leaderless or freed is one state with its transitions in `engine/`, with tests; the server's classes raise, count and tell, and none of them decides it.

**Part 2**

- **D9, the chest.** When the banner falls, an old chest comes to light where the layout hides it. It is filled once, by the secret key, for the stage of the ground: worth about 20 minutes of hunting there, gold, materials, a chance of a gem or an enchant scroll, sometimes a treasure map. Give it a loot table of its own in `loot.json` and hold it to the balance report. It opens for whoever fought there; what is left in it stays.
- **D10, the fire.** The site's fire burns on without fuel: light, warmth and a place to cook. With D7 a safe halt.
- **D11, yours to build on.** After the fall the pieces belong to nobody: anyone may repair, take down and build there by the ordinary rules, and what is taken down or built is kept like all building. Taking a site apart must not pay more than its materials cost to gather; a freed ruin is no mine of free stone.
- **D12, the map.** A held place appears on the map once it has been seen, as an enemy sign; a freed one has a fire as its sign. Both are in the legend, and a pin can lead there. Unseen places are nowhere on the client's screen.
- **D13, the looks.** The three kinds tell themselves apart at first sight, from the picture alone, by day and by night: smoke and stakes, broken tower and cold light, embers and standing stones. The banner sinks and falls; the place is quieter afterwards. Reduce Motion and Low quality are honoured.

## Tasks

1. ADR first. Then sites and layouts in `Carbon.Maps` with tests, then garrison and state, then the server.
2. Add the kinds to what an operator can go to (`WorldLandmarkLocator`), so that one can look at them.
3. Extend `docs/world/` with a page of its own and correct what `docs/gameplay/monsters.md` says of where monsters appear.

## Constraints

- No allocation on the tick in steady state; no site search on the tick.
- Drop rates and `outposts.json` never reach a client. What a client can work out from the seed (the places) is accepted, as for villages.
- One wire change at most, by ADR-191's rules for names; prefer the chunk changes that are sent already.

## Definition of done

- [ ] Sites are the same whatever order chunks load in, and the same on server and client; none breaks a distance of D2 over at least 2,000 cells.
- [ ] Tests: the banner cannot be harmed while the leader lives; after both have fallen the place is freed; unload, reload and restart keep it so in every chunk of the site; no wandering monster appears inside before or after.
- [ ] Tests: guards leave with the last player and return whole; a killed garrison comes back only while the banner stands.
- [ ] Part 2: the chest fills once and pays once, with two fighters and through a restart; building, taking down and repairing are refused before the fall and allowed after it, and are still there after a reload.
- [ ] `Carbon.BalanceSim` stays without violations.
- [ ] Captures of all three kinds, held and freed, by day and at night.

## Verification

```bash
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
```

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
```

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
```

`tools/ci/verify.sh --merge-master` needs Linux. On Windows open the pull request and let CI run it.

## Out of scope

Monsters taking a place back, places under water or in caves, sieges on a freed place, a villager moving in, new species, quests about it.
