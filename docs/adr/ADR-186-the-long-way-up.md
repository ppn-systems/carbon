# ADR-186: The long way up: far stages pay more, and the way is judged against one table

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 348)
- **Scope**: `resources`, `engine`, `tools`
- **Builds on**: [ADR-080](ADR-080-power-potential-progression-and-timed-skill-mastery.md), [ADR-101](ADR-101-parties.md)

## Context

The balance simulation put Power Realms 9 to 12 at about 1,800, 11,500, 37,000 and 97,000 hours, and stages 120 to 133 took up to four times as long as their neighbours. Part of that was the model: it gathered every vein evenly, held a second copy of the vein yields, gave the run nothing from quests, the tower, the world boss and treasure maps, and counted the hours above the run on one sample. With those corrected, realms 9 to 12 stood at about 1,300, 6,100, 24,700 and 83,400 hours, and the ore of one tier 6 kit still took 28 hours at its vein.

## Decision

- **D1 — One table says where the way should go.** `economy.json → designTargets.wayUp`: realms 9, 10, 11 and 12 are reached at 750, 1,400, 2,400 and 3,800 hours, each within 15 %; a stage of an hour or more takes at most twice the mean of its two neighbours and spends at most half of its time at veins; the ore of one gear kit takes at most 10 hours at its veins. Nothing else repeats these numbers. The owner has not chosen these hours. They assume a player of 15 hours a week: realm 9 after about a year, 10 after two, 11 after three, 12 after five. The last realm can be reached, and the endless things stand behind it: Power, attribute steps and stages.
- **D2 — Far stages pay more.** `progression.json → experience.kill.farStages`: a reward is multiplied by `(1 + growthPerStage)^(s − fromStage)`, never below 1, where `s` is the lower of the monster's level and the payee's stage. It is part of the stage-difference multiplier, which a hit, the last blow, a party share and a world boss claim already ask. `fromStage` is 155, so nothing changes up to the stage a character reaches in about 350 hours. `growthPerStage` is 0.030: the value, to three decimals, that the tool finds nearest to all four realm hours.
- **D3 — The ore wall goes with the yield.** A vein yields the smallest whole number that keeps the ore of its tier's kit within the limit: a starfall vein gives 6 instead of 2. The first kit is the same case: the leather pieces ask less cloth (×0.699) and less leather (×0.549), so that a character is more likely to wear it before iron.
- **D4 — The tool judges on five keys.** `pacing`, `realm-hours` and `kit-ore` are critical. The stage and realm rules read the median of the run keys 22, 1, 2, 3 and 4; the report shows key 22.

## How to change it

Change the hours in `designTargets.wayUp` and run the tool. The report prints the growth that meets the new hours best; put it into `farStages.growthPerStage`. A kit limit is met by the yield of its vein, then, if a stage still breaks a limit, by the amount of the one material a character waits for, by one common factor in all pieces of that tier.

## Consequences

- Realms 9 to 12 are reached at about 847, 1,581, 2,476 and 3,528 hours on key 22.
- Stages above 155 pay up to about 36 times as much at stage 275 as before, and more beyond.
- 2026-12-27, accepted ([issue 789](https://github.com/ppn-systems/carbon/issues/789)): the report key has no critical violation. `tier-skip` stays on key 1 (tier 1 and tier 2, one slot each) and key 2 (tier 1, 3 slots); keys 22, 3 and 4 have none. `rift-clock` stays on key 1 (1,236 s at tier 1) and key 4 (1,343 s at tier 1, 861 s at tier 20), `tower-floor-time` on key 4 (floor 30, 181 s), and `pacing` at stage 31 on keys 3 and 4 taken alone.
- 2026-12-27, amends D6 of [ADR-083](ADR-083-fishing.md) ([issue 792](https://github.com/ppn-systems/carbon/issues/792)): not every rod is judged against every band. The wood rod is judged in every band, the iron rod from 8–19 on and the crystal rod from 20–34 on, dry and in rain; the limit stays half of hunting. A better rod given to a new character may earn more than that until stage 8.
- 2026-12-27: amended by [ADR-196](ADR-196-mid-and-late-game-fishing.md) (Tier 4–6 rods judged from their `requiredLevel` bands onwards, and `FishingRewardModel` matches each band to its rod).

## Alternatives considered

- **A second growth value for the last realms.** More to tune, and one value already meets all four.
- **Lower the attribute or skill costs.** It would make fights easier, which this decision does not.
- **Cut the recipes of tier 6.** The yield alone meets the limit.
