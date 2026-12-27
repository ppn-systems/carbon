# ADR-187: A journey takes its time and leads back

- **Date**: 2026-12-26
- **Status**: Accepted (the owner's wish, prompt 350)
- **Amends**: [ADR-050](ADR-050-multi-world-zones-skyhaven-and-portals.md) D3, [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md) D5, [ADR-126](ADR-126-waystone-choice-crypt-refill-and-shrines.md) D7
- **Scope**: `contracts`, `engine`, `server`, `desktop`, `resources`

## Context

A waystone, the recall scroll and the balloon moved their traveller at once. The scroll worked in a fight, so it was the best way to flee. A journey with a destination of its own stored no place to come back to, so the balloon down set the traveller where an older flight had begun. Skyhaven was entered on its plaza, far from the dock.

## Decision

- **D1.** A journey by waystone (5 s), recall scroll (5 s) or balloon (2 s) is prepared on the tick before it starts. The times are in `worlds.json`. Caves, the tower, the rift and the war are unchanged.
- **D2.** The preparation breaks on moving more than 4 units, on any blow or damage that reaches the traveller, on attacking, casting, using an item, building, mounting, a duel, death, the stone or balloon going away and leaving. The shrine's prayer (ADR-126) asks the same check. A broken preparation costs nothing; the scroll leaves the bag when the journey starts, and a refused journey gives it back.
- **D3.** All three are refused in combat, when asked and again when the preparation ends.
- **D4.** A journey by waystone or scroll gives the status `travel_weary` (180 s). While it lasts neither can be used. It is saved, survives death and signing out, and nothing cleanses it. The balloon neither gives nor asks it.
- **D5.** A preparing player is marked in the replicated visual mask (bit 14), so everybody sees the pose, the runes and the light.
- **D6.** `PortalInteract` for the three is answered by the new push `JourneyStatus` (begun, broken or refused, with the reason, and departed when the preparation ends and the journey starts, so the cast bar goes); `WorldZoneTransfer` is pushed when the journey starts.
- **D7.** One pure rule says which place a journey into the town remembers: from the overworld the stone or balloon used, or where one stood with the scroll; from the caverns the surface entrance already stored; from any other world nothing changes. The balloon down sets the traveller on the free tile nearest to it, or else beside the spawn's balloon.
- **D8.** Arriving in Skyhaven by any of the three puts the traveller beside the balloon's dock, facing the town. New characters and signing in keep the plaza.
- **D9.** A waystone costs two `stone_core` more.
- **D10** (part 2). A moored balloon is a rare landmark of the overworld, placed by the generator from the public seed by cells of its own, whatever villages do, and the same in every order of chunk generation. Two balloons, the spawn's counted, stand at least 600 tiles apart. Players never build one.
- **D11** (part 2). It stands on a flat, dry 7 x 7 pad under open sky, outside every village, where one can walk. A cell tries a fixed number of hashed places; with none fit it has no balloon. Its version of the generator is raised.
- **D12** (part 2). The world owns it like the spawn's balloon (ADR-136): nobody takes it down, builds on its pad or walls it in, and nothing harms it. Anyone boards it with the preparation of D1, and comes back from Skyhaven to the balloon boarded.
- **D13** (part 2). It shows on the world map and minimap only once the player has seen it.

## Alternatives considered

- **Balloons that players build.** The first wording of prompt 350; the owner replaced it before part 2 began.
- **A balloon in every village, or in one village of four.** Also the owner's, and replaced by landmarks that depend on no village.

## Consequences

The wire gains one message before release, so `WireProtocol.Version` stays (ADR-073). The database schema does not change: the return place is already stored, and the wait is a saved status.
