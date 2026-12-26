# ADR-152: A village has a name, and a sign that carries it

- **Date**: 2026-12-26
- **Status**: Accepted on the owner's delegation
- **Scope**: `engine/Carbon.Maps/Landmarks/`, `engine/Carbon.Maps/Building/Structures/StructureKind.cs`, `resources/`, `desktop/Carbon.Desktop.Hud/`

## Context

Villages of one land all had one name ("River Village"), so two of them on one map could not be told apart, and nothing
said that a village had been entered. The client already knows the world's seed and generates the same ground and the same
sites as the server, so what a village is called can be worked out where it is shown.

## Decisions

- **D1. The name follows from the seed and the place.** `VillageNaming` turns the seed and the tile of the centre into a
  number from 0 to 47: with the site (sx, sy), `a * (sx + 41 * sy) + b` modulo 48, with `a` (odd and not a multiple of 3)
  and `b` taken from the seed. Two villages with one number are therefore more than 2,000 tiles apart, without asking any
  neighbour. It is no gameplay roll (ADR-026) and may use the public seed.
- **D2. The language has the words.** `[village_name]` holds 48 names for each of the four village styles. The land and the
  number choose the line, so two languages show the same line for one village.
- **D3. The client works names out; nothing is sent.** No packet, field, table or map file changes. The server neither
  computes nor stores names. The client names a village only from what it holds: the village the hero stands in, and the
  villages on the explored map. It never computes a far site for a name.
- **D4. A sign stands at each entrance.** `StructureKind.VillageSign` (61) is one tile, owned by the village like its houses.
  No player can build it or take it down. ADR-027 D11 asks that a player can build every generated structure; the sign is
  an exception, as the bounty board is (ADR-077 D4): it says that a village stands here, and one a player put up would say
  so of a place where none does. It has a catalog entry like the rest, with a cost and `buildable: false`. The plan of a village says where it stands: beside the
  outer end of a main street, off every path, paved tile and plot. Nothing else of the plan moves, so `GeneratorVersion`
  stays and saved worlds get their signs the next time a site is built.

## Alternatives considered

- **The server sends names.** A new field on several packets for something both sides can derive.
- **A name from the hash of the centre alone.** Neighbouring villages would often share one.
- **Signs as client-only props.** They would stand where a player has built, and the server would let one build over them.

## Consequences

- Renaming a village, or names for other places, would need the wire and a store, and a new ADR.
- A change to a list of names renames villages of existing worlds. The number of names must stay 48.
