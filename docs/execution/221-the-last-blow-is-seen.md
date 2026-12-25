# 221 — The last blow of a rift and of the tower is seen

> **Type:** fix
> **Scope:** engine, server, desktop
> **Depends on:** 191
> **ADR:** none (ADR-095 and ADR-106 keep their rules)
> **Declared paths:**
> - `engine/Carbon.Items/Rift/RiftRules.cs`
> - `engine/Carbon.Items/Tower/TowerRules.cs`
> - `server/Carbon.Application/World/Rift/**`
> - `server/Carbon.Application/World/Tower/**`
> - `desktop/Carbon.Desktop.Hud/Rift/RiftRunWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Tower/TowerRunWidget.cs`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/rifts.md`
> - `docs/challenge-tower.md`

## Context

The best moment of a rift cannot be seen. In `RiftService.StepRiftRunLocked` the tick that finds no monster left in the boss room calls `CompleteRiftLocked`, and that sends every member home in the same tick (`RemoveRiftMemberLocked`, `SendOut`). The boss never falls before anybody's eyes: the town is there instead. In the three rooms before it `run.Room` goes up in the same tick, so `StepRiftMemberLocked` moves the members to the next room one tick later; the last monster of every room dies unseen, and the three seconds of `RiftBreakSeconds` pass in an empty room.

The tower does it right on 29 floors: after a floor comes `TowerPhase.Break` in the same arena. On floor 30, the top, `StepTowerRunLocked` ends the run in the tick of the last kill.

Prompt 185 gives a dying boss 2.6 seconds and an ordinary monster 0.9. Both deserve an audience.

The stage of a rift run is written today with a sentinel (`NextRoomTick` 0 means "a room is fought") and is read in `RiftService` in several places.

The plan was made by reading master; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- A cleared room keeps its members for **2 seconds** (`RiftRules.LastBlowSeconds`). Then they move, and the next room opens 3 seconds later as today. The run's clock stands still in these 2 seconds and shows the same second all the time, so no run gets shorter.
- After the boss room the members stay for **4 seconds** (`RiftRules.FarewellSeconds`) and then go home.
- What a run earns is settled in the tick of the last kill, exactly as today: ledger, progress, gold or debt, items or letter, quests, wallet push. Whoever leaves, loses the connection, is kicked from the party or stops the client during the farewell keeps it and gets it once.
- In the farewell nothing can go wrong any more: no pool, no blast, no withering, no deadline, no end through a disbanded party. A member who lies on the floor stands up at once. Leaving goes home at once.
- `RiftPhase.Ended` with the reward goes out when the member goes home, not at the kill, so that the window of the result does not cover the scene. During the farewell the status says phase Run, the boss room and 0 monsters. No field of `RiftStatus` changes.
- The top of the tower gets the same: at the last kill of floor 30 the best floor, the quest and the achievement are recorded as today; the phase is `Break` for 4 seconds (`TowerRules.FarewellSeconds`), then the run ends with `Completed`. Dying is impossible then; leaving ends the run with `Completed` too.
- `RiftRun` knows its stage and decides the transitions itself (`Fighting`, `LastBlow`, `Moving` to the next room, `Farewell`): a method takes the tick and answers what is due; `RiftService` carries it out. The sentinel goes. The stage rules get their own tests without a world.
- Until the monsters of the next room appear, the status keeps naming the cleared room with 0 monsters left, so that room and count belong together.
- The run cards tell it: with 0 monsters left a rift room shows "Room cleared" and the boss room "Rift cleared"; the tower's last break shows "The top of the tower" instead of "next floor in". Vietnamese: "Đã dọn phòng", "Đã khép khe nứt", "Đỉnh tháp". They fit the card at 1280x720.

## Tasks

1. Tests first, red on the old code: two ticks after the last kill of room 1 every member still stands in room 1; one second after the boss's death they stand in the boss room, their wallet already holds the gold, and 4 seconds later they are home with the end status; a floor-30 climber stays 4 seconds.
2. The stages in `RiftRun` with unit tests, then the service, then the tower.
3. Tests for the farewell: a member who disconnects in it has the reward and is not paid twice; a leader who disbands the party; a run whose clock would have ended within the farewell; a fallen member stands; a volatile last monster hurts nobody after the boss is dead.
4. Cards, texts and both documents.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split.
- Prompt 207 will take these services apart later. Keep your change small and do not start that split here.
- The order inside a rift tick stays: respawn, room check, fallen members, withering, blasts, pool, last health.
- No allocation on the tick in steady state. Zero warnings, no suppression, no new package.
- Test helpers that win a run (`RiftWorldFixture.Win`, `ClearRoom`, `TowerWorldFixture.ClimbOneFloor`) step through the pauses; no existing assertion gets weaker, and each changed one is listed with its reason.
- Keep out: rewards and their sizes, where monsters appear, the client's death pictures (185), windows of rift and tower (178), packets.
- Beside this prompt may run: every other prompt but 199, 206 and 207. 164, 195 and 179 change constructors in the same files: their lines win.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red on the old code; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] A capture of the boss room one second after the boss's death (scenario with `CARBON_DEBUG_RIFT_CLEAR` or a new one) in English and Vietnamese, looked at.
- [ ] `docs/rifts.md` and `docs/challenge-tower.md` say how long one stays and that the reward is already safe.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Rift|FullyQualifiedName~Tower"
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A boss that arrives with an entrance, and its place in the arena: a later prompt.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
