# 456 — Gems to level five

> **Type:** feat
> **Scope:** `engine/Carbon.Items/Sockets`
> **Depends on:** ADR-226 accepted. 455 puts gems into the tower's chests; whoever merges second adds or uses levels IV and V there.
> **Declared paths:**
> - `engine/Carbon.Items/Sockets/**`, `engine/Carbon.Economy/Gems/**`
> - `contracts/Carbon.Contracts.Items/**`
> - `server/Carbon.Application/World/**`, `server/Carbon.Handlers/**`
> - `app/Carbon.App.Hud/Crafting/**`, `app/Carbon.App.Hud/ItemCells/**`, `app/Carbon.App.Abstractions/World/Economy/**`, `app/Carbon.App.Networking/**`
> - `app/Carbon.App.VectorArt/**`, `resources/art/**`
> - `resources/config/gems.json`, `resources/config/items.json`, `resources/localization/**`
> - `tools/balance-sim/**`, `tools/screenshots/**`
> - `tests/**`
> - `docs/adr/ADR-226-*.md`, `docs/adr/ADR-099-*.md`, `tools/assets/gem_art.py`, `docs/gameplay/gem-sockets.md`, `docs/art/**`, `docs/balance/**`, `docs/screenshots/456-gems-to-level-five/**`

## Context

The owner wants to combine gems so that they rise in level. [ADR-226](../adr/ADR-226-gems-to-level-five.md) adds levels IV and V and puts combining where a player sees it.

## Findings

- Verified: `GemWorkshop` combines `gems.json:combineCount` (3) equal gems up to `Gem.Levels` (3), asked for by the gem page of the forge (`GemPlanner`, `socket.combine`). It shows only after a loose gem is chosen.
- Verified: `Gem.Levels` sets the size of `SocketLayout`, `GemShelf` and the catalog's checks.
- Verified: `GemBalanceTests` holds full sets of level III under 8 % (up to 7.7 %).
- Verified: the highest item id is 553.

## Tasks

1. Levels IV and V: `gems.json`, the 24 items 554 to 577 (rarity above level III's, same stack), names in both languages, and a picture each that is plainly grander than the level below, by cut, size and inner light, and still of its kind. Combining costs gold by the level made, `combineGold` in `gems.json`: 20, 60, 200, 600 (ADR-226 D1a).
2. Values by D2, rounded to what a player can read; the limits of D3 in `GemBalanceTests`, for level III and V apart.
3. The combine tab by ADR-226 D6, a fourth tab of the forge, which shows only gems the bag holds, as the socket tab does; combining and cutting rough gems leave the socket tab. `Ghép` shows its fee and `Ghép hết` the sum of all it will do. `Ghép hết` is one request to the server, which does all the gold pays for, lowest levels first, in one go or nothing; it never takes a gem out of a socket. If the wire needs a field or an action for it, add it to the socket packet.
4. The moment of combining: three gems run together into the next, with a light that grows with the level. ReduceMotion and Low as elsewhere.
5. The gem's card names the next level and what it would give, and the forge as the place.
6. Tests: each level of each kind combines up to V and no further; the fee of each level is taken once, too little gold changes nothing, and combine all stops where the gold ends and takes the sum it shows; combine all leaves the right rest and keeps the bag's count when it does not fit; the socket byte of every gem is its own and never 0 or 255, and a gem of level V survives a save; the tab by keyboard and mouse; no allocation in unchanged frames.

## Constraints

- Values of levels I to III do not change.
- The numbers that sockets store for levels I to III do not change either.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] `Carbon.BalanceSim` reports no critical violation that `master` does not have; the PR has the table of `GemBalanceTests` for III and V.
- [ ] Screenshots of all sixty gems, of the combine tab (nothing, something to combine, too little gold) in both languages at the smallest and a wide window, and a filmstrip of combining. You have looked at them.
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

- New kinds, more sockets, the drill, and where rough gems drop.
