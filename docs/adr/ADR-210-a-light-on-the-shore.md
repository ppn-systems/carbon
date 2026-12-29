# ADR-210: A light on the shore

- **Date**: 2026-12-28
- **Status**: Accepted (the owner approved the decisions on 2026-12-28)
- **Scope**: `contracts/`, `engine/`, `server/`, `desktop/`, `resources/`, `tools/worldgen-preview/`

## Context

No generated place stands on the coast. The sea is crossed by boat and fished from the shore, with nothing to sail for
and nobody who buys a catch away from a village.

## Decision

- **D1 Where.** A lighthouse is a kind of `PlaceSites` (ADR-212) with cells of `LighthouseSites.Cell` tiles, at most one
  each, from the public seed alone. It stands on a level pad of `BeachSand` at the sea: a straight pier runs north, east,
  south or west, `LighthousePlan.ShortestPier` to `LongestPier` tiles, over water all the way, its last `AfloatTiles`
  Shallow or deeper, with the sea going on beyond. A river bank (within the rivers' reach) and a lake shore are no coast.
  It keeps `VillageClearance` tiles from villages, `SpawnClearance` from the first spawn and `SiteClearance` from shrines,
  balloons, cave mouths, outposts and inns. Because sand is a thin line across a cell, a hashed tile is walked to the
  water's edge (`PlaceSites.TryFit`).
- **D2 The pier.** `StructureKind.PierDeck` is a floor with `isBridge`, so it is walked like a bridge; two tiles wide
  with a wider head for the angler. It is drawn as planks on posts. A boat is boarded from its end.
- **D3 The light.** The tower turns a wide soft beam at night and in bad weather. It is a picture. Monsters do not
  appear within the `lightRadius` of `lighthouse` in `structures.json`. `Low` draws a still glow, Reduce Flashes slows
  the beam, Reduce Motion holds it. A lamp on the mooring post lights the head of the pier.
- **D4 The map.** It is marked once seen, is in the legend and is found by `/locate lighthouse`.
- **D5 The angler.** NPC 217 `old_angler` (`WorldActorCatalog.OldAngler`), who cannot be harmed, with the trader
  profile `angler` and `TraderKind.Angler`. He buys every fish, `crab_shell`, `pearl`, `eel_skin`, `siren_scale` and the
  rubbish a line brings up, at 35 % of the base price, and at `premiumBuyRatioPercent` for the fish that live only in
  Deep or Abyss water (`premiumItems`). He sells the four baits, rope, cloth, planks, the wood rod and the iron rod.
- **D6 Gold.** Fishing stays at or below half of hunting with his prices. The 45 % first asked for the deep fish breaks
  that limit, and so does any price above the villages' for any one of them; the highest percentage that holds is 37,
  which on today's base prices pays the same whole gold as 35. So he pays what the best village trader pays, and no
  price, bite weight or limit changes.
- **D7 Protection.** Its pieces are owned by the world: nothing there is broken or built over.
- **D8 On the wire.** `StructureKind.Lighthouse` (72), `PierDeck` (73), `MooringPost` (74), `FishBarrels` (75) and
  `DryingNet` (76), and `TraderKind.Angler`. No version rises, and worlds saved and clients built before this change are
  not supported.

## Alternatives considered

- **Make `plank_deck` a bridge**: it would change swamp villages and what players build.
- **Count it as a village** (a `PointOfInterestKind`): it would become a safe village for spawning, the war horn and
  treasure, which ADR-205 refused for such places.
- **A lower limit on fish prices or bite weights**, to make room for a premium: out of scope for a place on the coast.

## Consequences

- Most cells of a world with a sea hold a lighthouse; `LighthouseSiteTests` prints the counts over several seeds.
- The angler is worth the trip for bait and for selling far from a village, not for a better price. A later change to
  fish prices can give the premium room without new code.
- Finding where lighthouses stand costs time for each cell, so the worlds prewarm the cells off the tick and the frame.
