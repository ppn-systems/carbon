# 373 — A horn for the world boss

> **Type:** `feat`
> **Scope:** the world boss in a singleplayer world
> **Depends on:** nothing
> **ADR:** 201, amends ADR-102
> **Declared paths:** `contracts/`, `engine/Carbon.Economy/`, `engine/Carbon.Items/`, `server/Carbon.Application/`, `server/Carbon.Host/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`

## Context

A world boss comes every two hours of real time, at even UTC hours (`WorldBossRules.NextTurn`), and stays 20 minutes. There is no countdown that is lost by quitting; but someone who plays an hour at a time must happen to be there at that moment, and a boss already running is not started again after a restart. The quest `together_boss` (chapter 8) waits for one, and all quests after it wait for that quest.

Its health is that of the lair's boss times 3, and 0.6 more for each further player (`WorldBossRules.MaxHealth`, `WorldBossRaise`, `WorldBossHold`). No rule knows a player who is alone.

`war_horn` is another thing: it calls a siege on a base.

## Decisions

- **D1, a horn.** A new item, made at the forge from materials a player has by chapter 8, at a price that makes it neither a chore nor a source of gold: a boss called costs at least about what its materials would sell for. Working name `titan_horn`, "Tù Và Gọi Trùm". Next free item and recipe id.
- **D2, singleplayer only.** On a server the timetable stays the only way: there the item cannot be made, does not drop, is not sold and does nothing. No list shows a recipe one cannot use.
- **D3, blowing it.** In the overworld, outside a village and not in a rift, mine or tower. It uses the ordinary way to use an item, without a packet of its own if that carries it. A place is found by the search that exists, the boss is announced to be there in one minute, on the map as always. No place found: the horn stays in the bag and a line says so. Refused, and the horn kept, while a boss is announced or there, and in the ten minutes before a scheduled one.
- **D4, one kind of boss.** From the announcement on, a called boss is an ordinary one: same fight, same time, same shares, claims and quest credit. Beware: turns are numbered from the clock, numbers only rise, claims are kept by number, and the kind of boss follows from the number. A called boss needs a number of its own that neither swallows the next scheduled turn nor meets an old claim. The kind comes from the secret key and is not the last one again.
- **D5, alone.** In a singleplayer world the factor 3 is 1.4, in `world_boss.json` under a name of its own and checked at loading; the addition for further players stays, for prompt 375. Damage stays. Say from the simulator or a reckoning how long a player of a fitting stage in fitting gear needs: within the 20 minutes with time to spare.
- **D6, the quest says it.** In singleplayer the quest and its hint name the horn. `docs/gameplay/world-boss.md` tells both ways.

## Tasks

1. ADR, rule in `engine/`, then the service, then item, recipe, art (`resources/art`, `.cvg.json`), sound of the horn from what exists, texts in both languages.
2. Look at the icon at the size of a bag slot beside its neighbours; `war_horn` must not be mistaken for it.

## Definition of done

- [ ] Tests: a called boss comes after a minute, falls, pays its share and completes `together_boss`; the next scheduled turn still comes; two called in a row do not mix their claims; every refusal keeps the horn; a server refuses it.
- [ ] A test holds the health for one player in singleplayer and on a server, and for two after a second joined.
- [ ] `Carbon.BalanceSim` stays without violations.
- [ ] Captures: icon, card, announcement.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

An altar in the world, a horn on servers, new bosses, a shorter period on servers.
