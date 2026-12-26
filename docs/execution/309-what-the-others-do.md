# 309 — What the others do

> **Type:** refactor (and one fault, D6)
> **Scope:** desktop
> **Depends on:** 293 part 2 (the pets; it edits the same folder)
> **ADR:** none (ADR-111 D6, ADR-134 and ADR-135 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Replication/**` (not `EnvironmentSession.cs`)
> - `desktop/Carbon.Desktop.Networking/Session/ReplicatedWorld.cs`
> - `desktop/Carbon.Desktop.Networking/Player/LocalActionState.cs`, `Player/OwnActs.cs`, new files in `Player/` for D5
> - `desktop/Carbon.Desktop.Abstractions/World/Combat/**`, `desktop/Carbon.Desktop.Abstractions/World/IWorldCombatView.cs` (one constant)
> - `contracts/Carbon.Contracts.Entities/AbilityInputEncoding.cs`, `tests/contracts/Carbon.Contracts.Tests/ProtocolContractGuardTests.cs` (D7 only)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/ServerAuthorityTests.cs` (one allowlist entry goes)
> - caller edits only: `desktop/Carbon.Desktop.Networking/Session/MultiplayerSession*.cs`, `World/{WorldEntrySession,StationSession}.cs`, `Player/ActionSession.cs`, `tools/screenshots/Carbon.ScreenshotTool/{ArrivalCaptureDriver,SampleStatePreview}.cs`

## Context

`RemoteEntitySession` (740 lines, 14 constructor parameters) is everybody else in the world, and much of what happens to the own hero:

- it takes eight packets: who comes and goes, what they wear, where they are, what they cast, do and strike, and every blow, those on the own hero included (health, flash, vignette, the word "slain", the bounty query after a kill);
- it runs every figure's timers itself, field by field, because `RemoteEntityState` (279 lines, more than 50 properties, most of them settable) is a bag that only partly looks after itself;
- it builds the pictures of a frame: two buffers, a stale flag, the interpolation;
- it holds the target and chooses the next one. Ten places set `LockedTargetNetworkId`; `ActionSession` takes the whole session to read that number;
- it decides which effects an attack phase shows, with their sizes and lengths.

Rules that stand several times:

- "now, less the 65 ms of the interpolation" three times;
- turning towards a point four times, of which one asks whether the point is finite;
- the 0.16 s of a hit flash twice;
- "a monster that is gone was killed, or only left" in the despawn, in the hit and in `MonsterDeathTracker`, which otherwise passes calls on to its two buffers;
- "forget everybody" is `ReplicatedWorld.ClearEntities` and then `InvalidateLocked` or `ResetLocked`: six callers have to know what goes together. Two more places (`WorldEntrySession.ApplyLocalCharacterEntryLocked` and `ApplyZoneTransfer`) keep the figures on purpose, because spawns may arrive before the reply, and clear only the own id, the dying and the pictures;
- **a running action exists twice.** `OwnActs.Pose` with `LocalActionState`, and `RemoteEntityState.StartSwing` with the loop in `AdvanceLocked`, each take the combo step, ask `ActionDurations`, start an `ActRun`, run it down and end it.

It was reported that another player's tool swings for 0.30 s and the own for 0.42 s. **On this master that is no longer so**: prompt 223 gave both `ActionDurations.Seconds`, which answers 0.42 s for an axe and a pickaxe, and `RemoteActTests.ASwing_LastsAsLongAsTheOwnOne` runs over every weapon and tool. The 0.30 s of `PlayerActDurations` for a swing is only how long the server remembers what it told. Do not look for that fault; D1 makes it impossible.

A fault that does exist (by reading; show it in task 2): **a player who was killed and stands up where they fell stays lying there for everybody else.** `OnCombatHit` sets `IsKilled` on whoever dies, and `ApplyDelta` then takes no health any more. Monsters do not need that, a killed one leaves the collection at the hit. For a player nothing lifts it: `PlayerRevival` marks the health as changed, the server sends no new spawn, and `RemoteActorPresenter` draws a player without health in the downed clip. It shows after a revival paid with a diamond, after one in a rift, and at a sanctuary within sight, until that player leaves the view.

Dead members: the server sends `SkillCastBroadcast` for players only and nothing encodes a monster's cast, so the two monster branches of `OnSkillCastBroadcast` and the decoders behind them are never reached. Over datagrams it sends `EntityDeltaBatch` and `CombatHit` only; the client also listens there for spawn, despawn, gear, casts and attack phases. A summary of a constant that has gone stands above `OnCombatHit`.

Prompt 293 part 2 adds `PetRepose` and `PetSettling` beside `VillagerRegard` and `VillagerAttention`, the call of `PetSettling` in `AdvanceLocked` and a posture in the view. Those four classes are right as they are; only the type through which `VillagerAttention` and `PetSettling` are handed the figures may follow D3.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one running action for the hero and for the others.** One type beside `ActRun` and `AttackComboCounter` is told "this kind starts now" and "a frame passed, walking or not", and answers kind, combo step, length, seconds left and whether it runs. It counts its own seconds and is handed no clock. `LocalActionState` and a remote figure each hold one. Nobody else calls `ActRun` or the combo counter, and in `Carbon.Desktop.Networking` nobody else asks `ActionDurations`. What only the hero's action has (aim, tile, mending) and what only a figure's has (the item of the act) stays with each.
- **D2, a figure looks after itself.** `RemoteEntityState` keeps who it is, what it wears, where it stands and its health, and has parts: the running action, the announced attack (phase, area, time since the strike, its view), the arrival with its held age, the snapshots, the regard and the repose. A figure advances by one call per frame and turns towards a point by one method, which asks whether the point is finite. No setter is public that only the figure uses.
- **D3, who is here is one class**, owned by `ReplicatedWorld`: the figures by id, the dying and the recently gone. It answers who came, left or was killed, holds the rule of the 2 % and that of the hit that comes after the despawn, and forgets everybody in one call, the pictures and the target included. (A target now goes with its world, not in the next frame.) The two places that keep who was already announced use a second call, which does what they do today. `MonsterDeathTracker` becomes part of it or goes; the two buffers stay. Frames walk the figures with an enumerator that is a value, as `QuietFrameAllocationTests` demands.
- **D4, the pictures and the target.** The pictures of a frame (two alternating buffers, when they are stale, sampling, names, whether loot is locked) are a class; the delayed time is said once, by `ServerClock`. The target is a class: chosen, next, dropped when its figure is gone or dead. `ActionSession` takes the target, not the session.
- **D5, three features take the packets**: `RemoteEntitySession` keeps spawn, despawn, gear and the delta batch; one takes what others do (act, cast, attack phase); one takes the blows. The own hero's part of a blow is a class or method of `Player/`. Which effects an attack phase shows is a rule without state beside `SkillVfx`. At most seven constructor parameters each.
- **D6, whoever stands up is seen standing.** The health of a snapshot that is not newer than the death is ignored, as today; a newer one with health ends the death. `CombatHit` carries no tick, so a death is dated with the newest server time known when the hit arrives (`ServerClock`). No packet changes.
- **D7, what is dead goes**: the monster branches of a cast with their two decoders and the two lines of the guard test that call one (the numbers of all codes stay, and so do both offsets: the player's decoder ends at the first), the five datagram subscriptions with their rows in `SessionSubscriptionTests`, and the allowlist entry for `WorldActorCatalog`. The hit flash has one named length beside `HitVignetteFadeSeconds`.
- **D8, nothing else changes**: the order of a frame (deaths, villagers, pets, figures, then the lost target), every value of a view, every effect and number queued and their order, what happens under the world's lock and what after it (the firework and the bounty query are outside it today).

## Tasks

1. Before the split, on the old code, commit a recorded run: a scripted stream of packets with frames between them, handed to the session's features. Written down after each step are all views, the dying, the target, the own health, flash and vignette, and all queued effects, impacts and numbers. The stream has: two players, monsters of each rank, a villager, a pet and owned loot; a spawn sent twice; deltas in order, late and for somebody unknown; every act and one skill of each kind of effect; a combo that goes on and one that lapses; an act walked away from; each attack phase, one of them told half way; a blow, a dodge, a heal, a poison pulse and a stun; a kill before, after and without its despawn; a monster that only leaves; the own hero hit and slain; an arrival; a firework; a lost connection. It must pass before and after; only the lines of D6 may change, in the commit that repairs it, and the target after the lost connection, in the commit of D3.
2. A test for D6 that fails on the old code: killed, a late delta with health changes nothing, the delta of the revival shows them standing. One more over a live server (`Live/DeathLiveTests`): a second client sees it after a revival on the spot, ordered as that file does it, with an admin's kill and heal.
3. Measure the old frame: 200 figures (100 monsters, 60 players of whom half swing, 30 villagers, 10 pets), one delta batch for all of them every second frame, `Update` and one read of the views. Bytes with `AllocationProbe` as a test beside the one for eight monsters; the time as the median of five runs of 10,000 frames in Release, for the pull request and not as a test.
4. D7 first, a commit of its own: once a dead branch moves to a new file, `ServerAuthorityTests` asks for a new allowlist entry. Then D1 with a test that starts every kind on the hero and on a figure through the ways the game uses, over four swings in a row, and compares step, length and end.
5. D2, D3, D4 and D5, each its own commit that deletes the old code, with tests of the new class without a session where it needs none (target, who is here, effects of a phase).
6. D6, a commit of its own. Measure task 3 again.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- 0 bytes a frame with 200 figures in view; the time of task 3 is not worse than before beyond the spread of its runs.
- Members that expect the world's lock say so (`Locked`); no second lock.
- Tests reach a feature with `Feature<T>()`; the ones that read the private field `_remotes` follow. `CharacterChangeTests` names every session: the new ones get their line, and what it reads by reflection follows. The stream rows of `SessionSubscriptionTests` name the feature that now takes the packet.
- `MultiplayerSession` composes and gets no new duty; `MultiplayerSessionPartsTests` stays as it is.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `Replication/` has more than 250 lines, and no constructor this prompt writes has more than seven parameters.
- [ ] `git grep -nE "ActRun|AttackComboCounter|ActionDurations" desktop/Carbon.Desktop.Networking` finds nothing.
- [ ] `git grep -nE "ClearEntities|InvalidateLocked|MonsterDeaths" desktop` finds nothing.
- [ ] `git grep -nE "TryDecodeMonster(Projectile|Melee)Cast" -- '*.cs'` finds nothing.
- [ ] The recorded run of task 1 did not change but for the lines of D6 and the target after the lost connection (D3).
- [ ] Both tests of task 2 failed before the repair and pass after it.
- [ ] The test with 200 figures reports 0 bytes; the pull request shows bytes and times before and after.
- [ ] The pull request shows types and lines before and after, and what was not run.
- [ ] No existing assertion got weaker; the rows D7 names are the only ones that went.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- How a figure is drawn or heard, other lengths of actions, the interpolation itself (`Carbon.Prediction`), what villagers and pets do, the packets and the server, the rest of `ActionSession` and of `MultiplayerSession`.
- Faults you find beside D6: list them in the pull request, do not repair them.
