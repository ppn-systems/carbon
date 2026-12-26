# ADR-126: Choose a waystone, refill the crypt, pray at shrines

- **Date**: 2026-12-24
- **Status**: Accepted
- **Amends**: [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) D2, D5
- **Scope**: `contracts/`, `engine/Carbon.Maps`, `engine/Carbon.Combat`, `server/`, `desktop/`, `resources/`
- **Updated**: 2026-12-25, D13: `ShrineStatus` no longer carries the day. The server sends the empty list when the UTC
  day turns, so no client reads it (prompt 193). The day stored with the character stays.
- **Update 2026-12-26:** [ADR-187](ADR-187-a-journey-takes-time.md): a journey by waystone, recall scroll or balloon takes its time, and leads back where it began.

## Context

A waystone sends the traveller to the next one in a fixed cycle. A crypt chest is filled once, when the cavern
first places it. The `AncientShrine` prop exists and does nothing.

## Decision

### Crypt chests

- **D1.** A chunk delta stores, with each chest, the UTC time of its last fill. An emptied chest keeps that time.
- **D2.** When a `crypt_warden` dies, by a blow or by damage over time, every crypt chest within 22 tiles of its home is filled again if it is empty
  and `cryptRefillHours` (`treasure.json`, 2) passed since its last fill. A chest that holds anything is not
  touched. Lairs and respawn times do not change.
- **D3.** A deposit into a crypt chest is refused (`Forbidden`), so junk cannot block a refill.
- **D4.** The loot roll and the treasure map roll use the gameplay entropy key with the tile and the fill time, so
  two fills differ.
- **D5.** Players within 30 tiles of a refilled chest get one `SystemNotice`.

### Waystones

- **D6.** `WaystoneCommand` (`0x110E`) asks for the list of destinations or renames the waystone used.
  `WaystoneList` (`0x1111`) answers both: the traveller's waystones of all worlds (at most 32), the home bed and
  Skyhaven, each with id, name, kind, world, tile and biome.
- **D7.** Travel is `PortalInteract` with the target `waystone:to:<id>`, answered by `WorldZoneTransfer` as before.
  The server checks the reach to the waystone used, that the chosen destination is still one of the
  traveller's, and that the traveller is not in combat or in a duel. The world transfer keeps its own rules.
- **D8.** A waystone name is at most 24 characters, lower case `a-z` and `0-9` as a character name, and passes the
  masked words of `chat.json`. It is stored with the structure in the chunk delta. Only the owner renames it, and
  an empty name clears it.
- **D9.** `waystone:next` and the cycle are removed. `waystone:home` stays for recall.

### Shrines

- **D10.** `ShrinePray` (`0x110F`) starts a prayer of 2 seconds at an `AncientShrine` prop that the server reads
  from its own terrain. Moving or taking damage interrupts it; health is compared tick by tick, so a heal does not
  hide a later hit.
- **D11.** The blessing follows the biome of the shrine and lasts 10 minutes. A new one replaces the old one.

  | Biomes | Blessing | Effect |
  | :--- | :--- | :--- |
  | `AncientForest`, `BlossomWoods`, `TropicalJungle` | `shrine_bounty` | harvest yield +15% |
  | `LushPlains`, `Savanna`, `BeachSand`, `DuneDesert`, `RedMesa`, water and sky | `shrine_stride` | move speed x1.06 |
  | `FrozenTundra`, `AlpinePeaks` | `shrine_vigor` | stamina regeneration x1.3 |
  | `MistySwamp`, `Cavern`, `VolcanicAshland` | `shrine_sight` | night vision |

- **D12.** A character uses one shrine once per UTC day and at most 3 shrines a day. The character row stores the
  day and the tiles used on it, nothing older. A used shrine is refused with `Conflict`, the daily limit with
  `RateLimited`.
- **D13.** `ShrineStatus` (`0x113A`) tells one player the prayer state and the tiles used today, so the client dims
  them. On the first tick of a new UTC day it sends the empty list to everybody whose list is of another day.
- **D14.** The numbers are in `status_effects.json` (the four effects and the `shrines` block).

### Saved data

- **D15.** The chunk delta format becomes 3 and both database schema versions become 3 (ADR-119: no migration).

## Alternatives considered

- **A new opcode for waystone travel.** Not needed: `PortalInteract` already carries a target and returns the
  zone transfer.
- **An achievement for distinct shrines.** Left out: it needs a list that only grows.

## Consequences

- Databases made before this change are refused at start.
- A waystone destroyed in a defence battle and rebuilt from its ruin loses its name.
