# 47 — Add treasure maps

> **Type:** feat
> **Scope:** `items`, `server/world`, `desktop`
> **Depends on:** ADR-088 (carbon#331) and 38 (carbon#334), both merged
> **Declared paths:**
> - `contracts/Carbon.Contracts.Items/**`
> - `engine/Carbon.Primitives/Random/GameplayDomain.cs`
> - `engine/Carbon.Items/**`, `engine/Carbon.Economy/**`, `engine/Carbon.Creatures/**`
> - `server/**`
> - `desktop/**`
> - `resources/config/**`, `resources/art/**`, `resources/localization/*.ini`
> - `docs/economy.md`, `docs/balance/**`, `docs/README.md`, `docs/treasure.md`, `docs/fishing.md`
> - `tests/**`

## Context

ADR-088 decides the feature; read it first. This prompt assigns what the ADR leaves open:

- Items `385` old, `386` silver, `387` ancient map. Opcodes `TreasureDig` `0x4070`, `TreasureStatus` `0x4074`. `WorldCommandKind` `77`. Migration `0036_treasure_hunt`. `CurrencyReason.Treasure = 23`.
- `0034` and `0035` belong to other prompts and may merge later than yours. A database that ran `0036` first must still take them.
- If the `wanderer` trader profile (prompt 48) is on `master` when you merge it, add item 385 to its stock.

## Findings

- Verified: fishing (`AuthoritativeWorld.Fishing.cs`, `FishingTable`, `fishing.json`) is the model for a keyed roll, a server-only document and its loading. `Program.ServerOnlyDocuments` lists the documents never synced.
- Verified: `MonsterSpawnerSystem` spawns by cells and caps. Nothing spawns a fixed group for one player today.
- Verified: `GroundLootService` holds the pickup claim of a killer or fisher.
- Suspected: a kill by a guard would pay gold, items, Power, bounty and codex progress through `OnMonsterKilledLocked`. D2 forbids gold, items and experience.
- Suspected: treasure chosen on land that is reachable only by swimming or through a wall. Decide how "reachable" is checked at a bounded cost, off the hot path.

## Tasks

1. The hunt works end to end as ADR-088 D1 to D9 describe, for all three maps.
2. Maps drop from elites, bosses, crypt chests and fishing, at the rate of D7.
3. The client shows the circle on the world map and minimap, the digging and its answer, and lets the player give up.
4. Tests that prove:
   - no packet or log line sent before the find lets a client compute the tile: not the circle's centre, not the size of its offset, not the answers' timing;
   - each answer band, and a dig that is cancelled by moving, damage or death;
   - guards pay nothing, vanish by D3, and digging again cannot be farmed;
   - the hunt survives a restart and a relog, and a found treasure pays once across a crash between the kill and the save;
   - over many seeds the tile is on dry reachable land, outside villages and player buildings, at the allowed distance;
   - the average value and the drop rate meet D7, from the shipped config;
   - the migration runs before and after `0034` and `0035`, and twice.

## Constraints

- ADR-088 wins over this prompt. A conflict between them is a blocker issue.
- Wrong result to avoid: offsetting the centre by a value a client can average away, for example by a new offset on every status packet. It is rolled once and stored.
- Wrong result to avoid: a search for the tile on the tick that stalls it, or loads chunks the world would keep.
- No protocol version bump.
- Other prompts run in parallel. Put new code in new files, limit edits to shared files (command enums and executor, outbound buffers, `HudComposition`, `HudOverlayRenderer`, item and locale files) to the lines that hook it in, and merge `master` before the gate.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 4 pass, and the PR names each and says which was seen failing without the change.
- [ ] The PR has a table of drop sources and rates, and of average treasure value against 30 minutes of hunting per tier.
- [ ] The balance report has 0 critical violations and no new warning.
- [ ] The PR shows real client captures of the circle on the map, a dig and a found treasure, in Vietnamese.
- [ ] `docs/treasure.md` describes the feature and is linked from `docs/README.md`.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- A shovel, shared hunts for a party, and treasure in Skyhaven or caverns.
