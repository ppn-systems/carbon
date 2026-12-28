# 377 — Several heroes, one home

> **Type:** `feat`
> **Scope:** more than one character in a singleplayer world
> **Depends on:** 375 part 1 and 374 part 1 on master
> **ADR:** 204, amends ADR-074
> **Declared paths:** `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/screenshots/`, `docs/`

## Context

The owner wants to try a mage or an archer in the world they already built, with the same house and chests. Today a second character is refused everywhere (`CharacterCreator.MaxCharactersPerAccount` is 1, ADR-074), and lifting that alone shows nothing:

- `HeroWorldEntry.EnterHeroAsync` enters the first of the roster, which is ordered by name: a new hero with an earlier name silently replaces the old one.
- Entering sends the look of the profile and the server keeps it, so the second hero would wear the first one's face.
- Everything built belongs to a character (`StructureOwners`, `BuildPermissionTable`): doors, chests, furnaces, fields, beds. `/trust` needs the other one online, which cannot be when one plays both.
- The host must run before the roster can be read; the client cannot open the database.

## Decisions

- **D1, how many.** The account `local` of a singleplayer world may have five characters. A server keeps one, and so has a guest of prompt 375. A world of one life (374 part 2) keeps one.
- **D2, choosing.** A world with one hero is entered as today, without a further page. With more, a page shows each with figure, name, realm and SM, the one last played first and chosen. "Nhân vật mới" there asks for a name and a look.
- **D3, changing over.** "Đổi nhân vật" in the Esc menu of a singleplayer world leads to that page, also with one hero, without stopping the world. The one who leaves is saved as on leaving; the one who enters is there as on entering. Not possible in a fight, a rift, the tower or while others are in the world.
- **D4, each their own look and name.** The look is kept with the hero in the world. Entering never changes another hero's look. Names are unique in the world, as today.
- **D5, one household.** The heroes of `local` are one owner for everything that is built, planted, locked or slept in, in both directions, for what stands and what will stand, without anyone giving leave. One rule in one place says so, and server and client's prediction ask the same one. A guest is a stranger as before. On a server nothing changes.
- **D6, what stays with each.** Bag, gold, diamonds, SM and TN, skills, quests, pets, home bed, codex, explored map. The way to hand something over is a chest at home.

## Definition of done

- [ ] Tests: the sixth hero is refused; a server refuses the second; the second opens chest, door, furnace and field of the first and builds on their base, and the other way round; a guest does not.
- [ ] A test changes over twice without stopping the host: both heroes keep bag, place, look and quests.
- [ ] A test with names in the order that fails today.
- [ ] Captures of the page with one, three and five heroes, both languages.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Deleting a hero, a shared purse, several heroes at once, more characters on servers.
