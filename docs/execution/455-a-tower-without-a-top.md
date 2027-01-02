# 455 — A tower without a top

> **Type:** feat
> **Scope:** `server/Carbon.Application/World/Tower`
> **Depends on:** ADR-225 accepted. 453 writes `docs/balance/` and `tools/balance-sim/` too; whoever merges second merges `master` and renews the report.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Adventures/Towers/**`, `contracts/Carbon.Contracts.Adventures/AdventureOpCode.cs`
> - `engine/Carbon.Economy/Tower/**`, `engine/Carbon.Items/Tower/**`
> - `server/Carbon.Abstractions/**`
> - `server/Carbon.Application/World/Tower/**`, `server/Carbon.Application/World/Hosting/Composition/TowerParts.cs`, `server/Carbon.Application/World/Commands/**`
> - `server/Carbon.Application/Data/Stores/Progression/TowerStore.cs`, `server/Carbon.Application/Data/Tables/Progression/TowerProgress.cs`
> - `server/Carbon.Handlers/Adventures/**`, `server/Carbon.Runtime/Networking/Sinks/Combat/TowerSink.cs`
> - `app/Carbon.App.Abstractions/World/**`, `app/Carbon.App.Networking/Activities/TowerSession.cs`
> - `app/Carbon.App.Hud/Activities/Tower/**`, `app/Carbon.App.Hud/Elements/Trackers/TowerRunElement.cs`, `app/Carbon.App.Hud/Windows/Stations/TowerWindow.cs`
> - `app/Carbon.App/Gameplay/Input/**`
> - `app/Carbon.App.Hud/Banners/**`
> - `resources/config/tower.json`, `resources/config/achievements.json`, `resources/localization/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/challenge-tower.md`, `docs/gameplay/economy.md`, `docs/gameplay/achievements.md`, `docs/art/hud-ui.md`, `docs/balance/**`, `docs/screenshots/455-a-tower-without-a-top/**`

## Context

The owner climbed to floor 30 and asked for a tower without an end whose monsters grow stronger bit by bit, for rewards by luck with gems among them that one gets by passing and not again each week, for a button that skips the 10 seconds between two floors, and for a far better looking window with numbers that make sense. [ADR-225](../adr/ADR-225-a-tower-without-a-top.md) decides the rules.

## Findings

- Verified: `TowerTable.GetLevel` rises from 5 to 100 within 30 floors, a little over three levels a floor.
- Verified: `TowerRules.FloorCount` is 30 and bounds the bands, the levels, the start floors, the claim and `TowerRun.IsFarewell`.
- Verified: `TowerRunStep` starts the next floor once `DeadlineTick` of the rest has come and the climber is present. Nothing can bring it forward.
- Verified: `TowerChangedEvent.Floor` and `HighestFloor` are bytes; `TowerProgressRecord` holds the highest floor, a week and a mask of claimed milestones. The reward is claimed by hand at the keeper.
- Verified: in `TowerWindowLayout` the panel is 412 high, its sixth row ends at the panel's edge, and `Status` lies over that row: the owner's picture shows the weekly line written across floor 30.
- Verified: `healthScale` of each band in `tower.json` was set for the old levels.

## Tasks

1. The rules of ADR-225 D1 to D5, D7 and D8. One pure type tells the level, band, growth and pay of any floor. The reward tables by height stand in `tower.json`, server-only, and name gems by kind set and level (`rough_gem`, `gems.json`).
2. `StartNextTowerFloor` (D6): taken on the tick, only from the climber of a run in its rest and present, refused otherwise with a `TowerError`. Two requests start one floor.
3. The display in the arena: floor, monsters left and time, with a bar that empties; red in the last 30 seconds. In the rest it says how long is left and has a button `Vào ngay` / `Go now` with its key, right under `Rời tháp`. The key is the bound `Interact`, which does nothing else there. The two buttons are apart enough not to be mistaken.
4. The window at the Tower Keeper, made anew in the language of the other windows (`docs/art/hud-ui.md`):
   - Left, the tower itself, drawn in pixels: its floors one over another, boss floors marked, passed ones lit, the highest with the hero's sign, the next ones in the dark, clouds or stars behind, changing with the height. It scrolls and starts at the highest floor.
   - Right, the chosen floor as D9 says: number, monsters' level beside one's own stage with a word for how hard it will be (easy, even, hard, deadly) in its colour, the time, the boss sign, and the chest with its possible things as item cells with their cards; passed floors say that their reward was taken.
   - One large button starts the climb from the chosen start floor, or says in one line why not. What waits at the keeper has one button that takes it all.
   - It opens with the highest start floor chosen, so that one press climbs on. Nothing overlaps or is cut in both languages, at the smallest window, and it works by keyboard alone.
5. The moment a floor is passed shows on screen what it paid, as item cells that pop in one after another; a chest opens for a fifth floor, a gem gets its own light, and a new highest floor is told. In the style of the banners there are, and never in the way of the next fight.
6. Achievements: floors 10, 30, 60 and 100 in place of 5, 15 and 30; the title `tower_conqueror` goes to 100.
7. `Carbon.BalanceSim`: each fifth floor up to where the run's hero of the last stage stops, with the time of the boss and the worth of what was paid. Set `healthScale`, `growth` and the tables by it: a hero passes the floors whose level is their own stage with normal gear, a boss takes at most two thirds of the time for the hero of its level, and all rewards up to a floor are worth about as much as the hunting time it takes to climb there, twice at most. Put the table of floors in the PR.
8. Tests: the level rises by exactly one a floor; health and damage never fall and stay finite at floor 65,535; floor 31 follows 30 without an end; a floor pays once, also over a restart, a lost answer and a full bag; the roll is the same after a restart; each tenth floor holds a gem; the skip starts the next floor at once, once, and is refused in a fight, outside a run and for a climber who is away; the window's parts never overlap.

## Constraints

- The client never learns the monsters of a floor that has not begun, the chances or the roll.
- Quests stay as they are.
- No version is raised and no old save is looked after.
- The tick allocates nothing in steady state.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -niE "claimedMask|WeekOf|FarewellSeconds" -- server engine contracts app` finds nothing of the tower; the rift keeps its own.
- [ ] The tests of task 8 pass, and fail when the change is reverted.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have.
- [ ] Screenshots in both languages of the window for a new climber, at floor 30 and at floor 57, of the arena in the fight, its last seconds and the rest, and of a chest paying a gem, at the smallest and a wide window. You have looked at them and gone over the window at least twice.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The rift, a ranking, and climbing with others.
- The fault of a fallen hero who still moves (454).
