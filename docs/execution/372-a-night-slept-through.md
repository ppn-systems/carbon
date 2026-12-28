# 372 — The world keeps its hour, and a night can be slept through

> **Type:** `feat`
> **Scope:** the world's clock, its store, sleeping in a singleplayer world
> **Depends on:** nothing; part 2 on part 1
> **ADR:** 200, written in part 1 (D1 to D4), completed in part 2 (D5 to D10)
> **Parts:** two pull requests, each on its own branch and by its own session
>
> 1. `feat/372-a-night-slept-through`: D1 to D4 (done)
> 2. `feat/372-2-sleep-until-dawn`: D5 to D10
>
> **Declared paths:** `contracts/`, `engine/Carbon.Maps/`, `engine/Carbon.Survival/`, `engine/Carbon.Economy/`, `server/`, `desktop/`, `resources/`, `tests/`, `tools/`, `docs/`

## Context

Every start of a host begins on day 1 at 10:00, for a local world and a server alike: `WorldTickClock` starts at 0, `WorldEnvironmentState.TimeOffsetTicks` too, and no table holds a clock. So a blood moon ends by quitting, and its memory (`_lastBloodMoonLunarDay` and others) is lost.

A day is 600 seconds, an hour 25. Night is 19:00 to 05:00. A bed restores rest faster (`PlayerRest`), nothing more.

Traps found in the code:

- `SetTimeOfDayHours` stays on the same calendar day: at 22:00 "06:00" goes back. Only `AddTimeTicks` goes forward.
- Restoring the hour without the memory of the blood moon forces one at every load, once twelve days have passed.
- Winding the tick itself moves deadlines and the epochs of the secret rolls. Restore into the offset instead.
- `world_settings` is written once and compared at the start; it is no place for a clock.
- Moving the offset moves nothing that counts ticks: furnaces, regrowth, needs, effects, spoiling.
- Crops and weather follow real time; the client works out a crop's growth itself.
- Each world of a host (overworld, Skyhaven, …) has a clock of its own.

## Decisions

**Part 1, the clock is kept**

- **D1, what is kept.** For each world that has a day: the hour and day it stands at, whether time is frozen and where, everything the blood moon remembers and its present phase. In a table of its own; the schema version rises by one. The moment you left is the moment you come back to, also in the middle of a blood moon, also on a server.
- **D2, when.** With the regular save and the last one, not every tick; at most one save's worth of time is lost by a crash. No allocation in the steady tick.
- **D3, weather.** The timetable stays real time, because crops count its rain. The weather you left in is kept with the time it had left, and holds for that long after the return, as an operator's `/weather` does today. Then the timetable goes on.
- **D4, first start.** A new world begins on day 1 at 10:00 as today. The debug start hour still wins.

**Part 2, sleep until dawn**

- **D5, who and when.** Only in a singleplayer world with nobody else in it, lying in an intact bed one may use, between 19:00 and 05:00, not under a blood moon or its warning, not while time is frozen, not while anything hunts the player. While lying, a button "Ngủ tới sáng" stands on the glass with its key; if it cannot be used at night, it says why in one line.
- **D6, the request** is a packet of its own with a reply, one verb, by ADR-191.
- **D7, the night passes.** The screen darkens for about two seconds, the clocks of all worlds go forward to the next 06:00 while it is dark, then it brightens on the morning, and the player stands up. With Reduce Motion a short fade. An attack in the dark ends it as it ends any sleep, and nothing was skipped.
- **D8, the hero** wakes with rest, health, mana and stamina full and the Rested effect. Hunger falls and food in the bag ages by the time slept, at the ordinary rate of a sleeper.
- **D9, the world** gains the same time where time is work: furnaces smelt it, trees and props regrow by it (still unseen, ADR of prompt 354), effects run down by it, and fields grow by it. At most eleven hours, 275 real seconds, so nothing here is worth abusing. What follows real time over days (training, traders, mines, the world boss) does not move.
- **D10, one owner.** One class says how long the sleep was and tells each feature "this much time has passed"; each feature applies it by its own rule in `engine/`. No feature is run tick by tick.

## Definition of done

- [ ] Part 1: tests for quitting and returning at dusk, after midnight, in the warning and in the middle of a blood moon, frozen, in Skyhaven; the same in both databases; a restart neither makes nor ends a blood moon.
- [ ] Part 2: from 22:00 it is 06:00 of the next day, from 02:00 of the same day; a lit furnace has smelted exactly what the time allows and burns on or is out as if it had run; a watered field shows the same stage on server and client.
- [ ] Tests for every refusal of D5, and that a server refuses the request.
- [ ] Night monsters near the bed at the new morning behave as at any dawn; say what they do.
- [ ] Captures of the button, the dark and the morning.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Sleeping on servers or in a world open to others, a vote to sleep, dreams, weather on the world's own clock.
