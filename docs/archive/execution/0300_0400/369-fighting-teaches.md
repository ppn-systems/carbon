# 369 — Fighting teaches: kills shorten a running training

> **Type:** `feat`
> **Scope:** skill training in a singleplayer world
> **Depends on:** nothing
> **ADR:** none; add one dated line to ADR-080 that points here
> **Declared paths:** `engine/Carbon.Progression/`, `server/Carbon.Application/World/`, `server/Carbon.Host/Composition/`, `resources/config/`, `resources/localization/`, `desktop/Carbon.Desktop.Hud/Character/`, `tests/`, `tools/balance-sim/`, `docs/`

## Context

Training a skill waits in real time: 30 minutes for rank 1, 7 days for rank 7, times 2.5 or 5 for the higher skill tiers, 14 days at most (`progression.json:skillTraining`). It also goes on while the game is closed. That suits a server; someone who plays alone for an hour a day only waits.

The finish time is an absolute UTC time (`CharacterProgressionState.SetTraining`, `TrainingFinishUtcMs`), completed by `SkillTrainingPulse` once a second or at sign-in, and already sent to the client with the stats, which works out the time left and the skip price itself (`SkillDrill`). So moving it needs no packet.

## Decisions

- **D1, where.** Only in a singleplayer world (`AuthoritativeWorldDependencies.SingleplayerMode`). On a server nothing changes.
- **D2, what counts.** The death of a monster the character has a share of the kill power in, once per monster, not once per hit. Quests, crafts, gathering and admin grants do not count. A monster more than five stages below the character counts for nothing, so slimes teach no master.
- **D3, how much.** Start with 180 seconds for an ordinary monster, 3 times that for an elite rank or higher, 30 times for a boss, 120 times for the world boss. The numbers stand in `progression.json` under `skillTraining`, are checked when it is loaded, and are named so that a reader knows they mean singleplayer.
- **D4, what it does.** The finish time moves nearer, never before now; a training that reaches now completes in the ordinary way, with its ordinary notice. Without a running training a kill does nothing.
- **D5, seen.** The skill window says in one line, in singleplayer only, that fighting shortens the training. No message for each kill.

## Tasks

1. Put the rule (how many seconds a kill is worth) in `Carbon.Progression` with its tests, and call it where a monster's death gives its power (`KillPower`), not in `PowerAwardService.Add`, which quests and crafts use too.
2. Let the character be saved and its stats sent as after any change of training; several kills in one tick send once.
3. Bring `docs/gameplay/progression.md` and `resources/config/README.md` to what is true.

## Constraints

- The kill path is hot: no allocation.
- Do not scale the durations and do not touch the diamonds a skip costs. The price falls with the time left, as today.

## Definition of done

- [ ] Tests: a kill in singleplayer moves the finish time by the configured seconds; on a server it does not; a hit without a death does not; a monster six stages below does not; a boss moves it by its factor.
- [ ] A test holds that a kill which reaches the end completes the training once and raises the rank.
- [ ] A missing or negative number in the file is refused with a message that names it.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
```

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Rates chosen when a world is made (prompt 374), training on servers, a second training at once.
