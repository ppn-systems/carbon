# 374 — Rules of one's own world

> **Type:** `feat`
> **Scope:** the settings of a singleplayer world: difficulty, rates, festival, one life
> **Depends on:** nothing; part 2 on part 1
> **ADR:** 202, written in part 1 (D1 to D7), completed in part 2 (D8 to D12)
> **Parts:** two pull requests, each on its own branch and by its own session
>
> 1. `feat/374-rules-of-ones-own-world`: D1 to D7 (done)
> 2. `feat/374-2-one-life`: D8 to D12
>
> **Declared paths:** `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`

## Context

A new world asks for a name, a seed, survival or creative, and cheats. The settings go from `world.ini` (`LocalWorldEntry`, `FileLocalWorldStore`) through environment variables (`LocalHostLaunchOptions`, `VariableOverrides.Sidecar`) into `SingleplayerSettings`. No multiplier or difficulty exists anywhere.

Traps found in the code:

- `world.ini` is rewritten from `LocalWorldEntry`: a key missing in the record, the reader or the writer vanishes at the next start.
- The client works out training times, skip prices, crop growth and freshness itself from the synced documents. A factor applied only on the server makes the windows lie. A factor applied once at the start is lost at a reload.
- Every monster is made in `MonsterFactory.Spawn`; tower and rift do not pass `MonsterScaling`. The power for a kill follows from the monster's health, so tougher monsters silently pay more.
- `PowerAwardService.Add` takes every earned SM and TN, but administrators' grants too. Quests show what they pay.
- A death costs gold only (`economy.json:deathPenalty`); a floor per level is charged even at a small percentage.
- `SeasonSwitch` is held in memory and `/season` needs cheats.
- The tick rate is fixed.

## Decisions

**Part 1, the rules**

- **D1, one object.** The rules of a world are one immutable type in `engine/` with its allowed values. `world.ini` keeps it, the launcher hands it over, the host refuses a value it does not know. Without rules, and on every server, all is exactly as today.
- **D2, where they act.** Where a rule is a number of a config document, the document is changed once, before it is compiled and before it is sent, also at a reload; so client and server read the same number and no window needs to know of rules. Where it is not, one place applies it.
- **D3, difficulty.** Three, "Chuẩn" by default:

  | | Thư giãn | Chuẩn | Khắc nghiệt |
  |---|---|---|---|
  | Gold lost at death | none | as today | 1.5 times |
  | Hunger | half as fast | | as today |
  | Food keeps | twice as long | | as today |
  | Monsters' damage | 0.7 | | 1.35 |
  | Monsters' health | as today | | 1.3 |
  | Monsters at night | as today | | 1.3 times as many |
  | Chance of rare and better drops | as today | | 1.25 times |

  A kill pays by the health the monster has at "Chuẩn". Chances stay on the server.
- **D4, rates.** SM and TN ×1, ×2, ×5; growth (crops, trees, props) ×1, ×2, ×4; training ×1, ×2, ×5. What a window promises is what is paid. Grants by commands and refunds are not multiplied.
- **D5, festival.** "Theo lịch" by default, one of the five festivals, or none. It holds from the start of the world until changed and needs no cheats. Another world is not touched by it.
- **D6, the page.** The form keeps its size and gets one row, "Quy tắc thế giới", with the rules in a few words; it opens a page of its own with one picker per rule and one sentence of what the chosen value does. Keyboard, pad and mouse reach everything; the idle page allocates nothing. The rules can be changed later on the same page from "Edit", and hold from the next start. The row of a world shows what differs from normal.
- **D7, documents.** A page in `docs/gameplay/` for players and operators; the balance tools go on judging "Chuẩn".

**Part 2, one life**

- **D8, chosen once.** "Một mạng" is a fourth difficulty with the numbers of "Khắc nghiệt", offered only when a world is made. It can never be changed. Cheats and creative are off and stay off, from the form, the menu and the control channel.
- **D9, what is a death.** What costs a life today when it costs gold: `PlayerDeath.KillPlayerLocked` past `FallSettlement`. A fall in the rift, the tower or a duel is not one, as today; the page says so. No revival by any means, diamonds included.
- **D10, it holds.** The end is saved at once, before the player is told, and holds through quitting, killing the process and a return: `PlayerArrival` today heals whoever was saved with no health. The old save cannot come back but by a backup the player made.
- **D11, looking on.** The death screen offers "Ngắm lại thế giới" and the way out. Looking on is a state of its own, not creative: one flies through the world, sees all, is seen by nothing, touches nothing, opens no chest, wakes no monster, starts nothing and gathers nothing.
- **D12, the list** shows such a world as ended, with the day it ended on and the realm reached; it can still be opened to look on.

## Definition of done

- [x] Part 1: a test per rule that it acts, that "Chuẩn" changes no number (compare the compiled documents), that client and server read the same training time, crop time and freshness, and that a reload keeps it.
- [x] A test holds that a kill at "Khắc nghiệt" pays what it pays at "Chuẩn", and that a rate multiplies it once.
- [x] A round trip through `world.ini` of every value, and a refused unknown one.
- [x] Part 2: tests for death followed by quitting, by a killed process and by `Respawn` in both modes; for every command of an onlooker being refused; for `CHEATS 1` and `GAMEMODE 1` being refused.
- [x] Captures of form, page, list, death screen and looking on, both languages, 1280×720 and 2560×1440.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Rules on servers, sliders with free numbers, the way fighting shortens training (prompt 369, the owner's own), backups (370, the owner's own).
