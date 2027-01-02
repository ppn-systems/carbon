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
> - `resources/config/tower.json`, `resources/localization/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/gameplay/challenge-tower.md`, `docs/art/hud-ui.md`, `docs/balance/**`, `docs/screenshots/455-a-tower-without-a-top/**`

## Context

The owner climbed to floor 30 and asked for a tower without an end, for a button that skips the 10 seconds between two floors, and for a better looking window. [ADR-225](../adr/ADR-225-a-tower-without-a-top.md) decides the rules.

## Findings

- Verified: `TowerRules.FloorCount` is 30 and bounds the bands, the levels, the start floors, the claim and `TowerRun.IsFarewell`.
- Verified: `TowerRunStep` starts the next floor once `DeadlineTick` of the rest has come and the climber is present. Nothing can bring it forward.
- Verified: `TowerChangedEvent.Floor` and `HighestFloor` are bytes; the claimed weeks are a mask of one bit a milestone.
- Verified: in `TowerWindowLayout` the panel is 412 high, its sixth row ends at the panel's edge, and `Status` lies over that row: the owner's picture shows the weekly line written across floor 30.
- Verified: `TowerRunWidget` has one button, `Rời tháp`, at the right of its panel.

## Tasks

1. The rules of ADR-225 D1 to D4, D6 and D7. `tower.json` gains `endless` with the growth of health and damage and the rewards. One pure type tells the level, band, growth and reward of any floor.
2. `StartNextTowerFloor` (D5): taken on the tick, only from the climber of a run in its rest and present, refused otherwise with a `TowerError`. Two requests start one floor.
3. The display in the arena: floor, monsters left and time, with a bar that empties; red in the last 30 seconds. In the rest it says how long is left and has a button `Vào ngay` / `Go now` with its key, right under `Rời tháp`. The key is the bound `Interact`, which does nothing else there. The two buttons are apart enough not to be mistaken.
4. The window at the Tower Keeper, made anew in the language of the other windows (`docs/art/hud-ui.md`):
   - Left, the tower itself, drawn in pixels: its floors one over another, boss floors marked, passed ones lit, the highest with the hero's sign, the next ones in the dark, clouds or stars behind. It scrolls and starts at the highest floor.
   - Right, the chosen floor: what it is, whether passed, its reward as item cells with their cards, whether it is weekly or once for ever, and its state. One large button starts the climb from the chosen floor, or says in one line why not. One button claims all that waits, with the count.
   - Above, the highest floor, large, and when the week changes, in days and hours.
   - It opens with the highest start floor chosen, so that one press climbs on. Nothing overlaps or is cut in both languages, at the smallest window, and it works by keyboard alone.
5. A floor passed, a new highest floor and the crown each get a short moment on screen in the style of the banners there are.
6. `Carbon.BalanceSim`: the floors above the crown up to where the run's hero of the last stage stops, and the worth of their rewards against D4. Set the numbers of `endless` by it and give them in the PR: that hero should pass some tens of floors, not hundreds.
7. Tests: floor 31 follows 30 without an end; the start floors above 30; the reward above the crown is paid once, also over a restart and with a lost answer; level, health and damage never fall from one floor to the next and stay finite at floor 65,535; the skip starts the next floor at once, once, and is refused in a fight, outside a run and for a climber who is away; the window's rows, buttons and footer never overlap.

## Constraints

- The client never learns the monsters of a floor that has not begun; the page of a floor says only whether it has a boss.
- Floors 1 to 30 keep their monsters, levels, times and weekly rewards.
- No version is raised and no old save is looked after.
- The tick allocates nothing in steady state.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -n "IsFarewell\|FarewellSeconds" -- server engine` finds nothing of the tower; the rift keeps its own.
- [ ] The tests of task 7 pass, and fail when the change is reverted.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have.
- [ ] Screenshots in both languages of the window for a new climber, at floor 30 and at floor 57, and of the arena in the fight, its last seconds and the rest, at the smallest and a wide window. You have looked at them and gone over the window at least twice.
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
