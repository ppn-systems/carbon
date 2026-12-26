# 239 — Home is where you slept

> **Type:** fix
> **Scope:** server
> **Depends on:** 164 part 2, 190, 226, 232, 238
> **ADR:** ADR-139 (new, short: the home bed is saved with the character)
> **Declared paths:**
> - `engine/Carbon.Maps/Building/Construction/ConstructionLedger.cs`
> - `server/Carbon.Abstractions/Persistence/CharacterRecord.cs`
> - `server/Carbon.Infrastructure/Persistence/**`
> - `server/Carbon.Application/World/FastTravel/**`
> - `server/Carbon.Application/World/Needs/**`
> - `server/Carbon.Application/World/Loot/GroundLootPickupService.cs`
> - `server/Carbon.Application/World/Persistence/**`, `server/Carbon.Application/World/Players/PlayerState*.cs`
> - `server/Carbon.Application/World/AuthoritativeWorld*.cs` and its hosts (wiring and the place of arrival)
> - `desktop/Carbon.Desktop/Gameplay/Input/WorldInteractionInput.cs` (the middle click only)
> - `resources/localization/en.ini`, `resources/localization/vi.ini`
> - `tests/server/**`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `docs/travel-and-shrines.md`, `docs/survival-needs.md`, `docs/persistence.md`, `docs/adr/**`

## Context

Read in master at 2cc58615 and confirmed by a second reader. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **Nobody can choose their home.** The home of the recall scroll and the waystone is the first bed in a hash set of all pieces a player owns: mostly the oldest one. Sleeping in another bed changes nothing. After a restart the set is filled in the order of the database, and home is another bed.
- **A journey ends inside the furniture.** The place of arrival is the middle of the tile of the bed or waystone, both solid. The collision pushes the traveller out, to the left first, whatever stands there.
- **Goods can be taken through a wall.** The pick-up asks for the distance (84 units) and the claim, not for a clear line; the automatic pick-up does not ask either. Chests, doors, harvest and demolition all do.
- **The middle click in creative mode gives nothing for trees, boulders and mushrooms.** The client looks up `oak_log`, `stone` and `glow_mushroom`, and none of these codes exists; the real ones are `wood_log`, `stone_chunk` and `wild_mushroom`.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — Home is the bed slept in last.** Lying down in an own bed (or in a bed of a house where the player is a guest) makes it home, and the player is told so once. It is saved with the character (world and tile), so a restart changes nothing. Schema version: one more than master's number at your last merge.
2. **D2 — When that bed is gone,** home is the player's bed with the lowest world, row and column, and without any bed the plaza as today. The order of a hash set or of the database decides nothing any more.
3. **D3 — A traveller arrives beside, not inside.** The world of arrival looks for the nearest free tile around the bed or waystone that is not behind a wall, before it puts the traveller down; when there is none, the plaza rule of today applies. One rule for the scroll, the waystone and the shrine.
4. **D4 — What a wall hides stays where it is.** The pick-up order and the automatic pick-up ask the same clear line as chests and doors. A fetching pet asks it too.
5. **D5 — The middle click asks the harvest table** that the client already has, not a second list of codes; a test walks every prop that gives something.

## Tasks

1. Tests first, each red on the old code: two beds, sleep in the second, restart, recall; the bed is broken; a guest's bed after the right is gone; a bed with walls on three sides; goods behind a wall by order, by walking past and by a pet; every prop of the shipped table in creative mode.
2. The changes above, ADR-139, the schema.
3. The documents.

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111).
- Nothing allocates on the tick in steady state.
- No wire change, no compatibility with old databases.
- Beside this prompt may run 165, 227, 228 and 234.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- The store tests are green on SQLite and PostgreSQL.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/server/Carbon.Host.Tests -c Release
dotnet test tests/server/Carbon.Infrastructure.Config.Tests -c Release
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Where a hero stands up after a death.
- New ways to travel, new prices.
