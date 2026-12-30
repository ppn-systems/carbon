# 350 — A journey takes its time, and leads back where it began

> **Type:** feat
> **Scope:** contracts, engine, server, desktop, resources
> **Depends on:** 342 part 1 is at work in combat; merge what is on master when you begin and before the gate
> **ADR:** ADR-187, "A journey takes its time and leads back" (you write it, first commit; amends ADR-050 D3, ADR-077 D5, ADR-126 D7)
> **Parts:** two pull requests. Part 1: `feat/350-a-journey-takes-time` (D1 to D9). Part 2: `feat/350-2-a-journey-takes-time` (D10 to D13), after part 1 is merged.
> **Declared paths:**
> - `contracts/Carbon.Contracts.Maps/**`, `contracts/**/ActorVisualEffectMask.cs`
> - `engine/Carbon.Maps/**` (travel rules, `Worlds/`, `Building/`), `engine/Carbon.Combat/Statuses/**` (one effect)
> - `server/Carbon.Application/World/{FastTravel,Hosting,Players,Shrines,Construction,Acts}/**`, `server/Carbon.Application/World/{WorldTransfers,WorldDirectory}.cs`, `server/Carbon.Handlers/Maps/**`, `server/Carbon.Host/Networking/Sinks/**`, `server/Carbon.Abstractions/World/**`; where the recall scroll is used, only that use
> - `desktop/Carbon.Desktop.Networking/World/**` (journeys), `desktop/Carbon.Desktop.Hud/{Travel,TownFlight.cs,Targeting,Build}`, `desktop/Carbon.Desktop.Rendering/World/{Flight,Structures}/**`, `desktop/Carbon.Desktop.Rendering/World/AirshipBalloonRenderer.cs`, `desktop/Carbon.Desktop/Gameplay/Interaction/**`
> - `resources/config/{structures,status_effects,worlds,items}.json`, `resources/maps/skyhaven.json`, `resources/localization/{en,vi}.ini`, `resources/art/structures/**`, `resources/art/icons/**`, `resources/audio/**` (only existing sounds used)
> - `tests/**`, `tools/**` (bots and captures that travel)
> - `docs/adr/ADR-187-*.md`, `docs/adr/README.md`, one dated line in the amended ADRs, the gameplay documents that speak of travel, `docs/screenshots/350-a-journey/**`

## Context

The owner played and said: a waystone is too easy to build; using it should take a few seconds in which one may not act or move, and a monster's blow must break it, so that nobody uses it to get away; one must not jump to and fro without end; after a waystone took them up to Skyhaven the balloon set them down somewhere else; there should be a balloon one can build, so that people need not walk back to the spawn; in Skyhaven one should arrive by the balloon and not in the centre; and from whichever balloon one flew up, one comes back to that one.

What the code does today:

- `WaystoneTravelService`/`WorldFastTravelRouter` move the traveller in the moment of the request. A waystone is refused in combat (`TravelRules`), nothing else holds.
- The recall scroll (`HomeRecalls`) works at once, in combat too. It is the better way to flee.
- `WorldTransfers.TravelAsync` has two ways to build the next record. With `Destination` set (waystone, scroll) it writes only world and position, **not** `ReturnWorldId`/`ReturnPosition`. The balloon of Skyhaven then uses the return place of an older flight. This is the fault the owner saw.
- `BuildTransferRecord` writes a return place for a journey into the town from **any** world. From the caverns, a rift or the tower that names a place the balloon does not lead to, so one lands on the spawn, and the good place is lost.
- The return place is taken as it was stored. Somebody may have built a wall there since.
- One arrives in Skyhaven on `DefaultSpawnWorldPosition`, tile (0, 0), beside the plaza's waystone at (-4, 0). The balloon's dock is at (0, 41).
- `airship_balloon` is `buildable: false`. `CheckPortal` already accepts any `AirshipBalloon` within reach, whoever owns it.
- `ShrineService` already times two seconds on the tick and breaks them by moving, a hit, a duel or death.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Numbers live in configuration.

### Part 1

- **D1. One preparation for all journeys by hand.** Waystone 5 s, recall scroll 5 s, balloon 2 s, timed on the tick. One service owns it; the shrine's prayer and it share what breaks both instead of two copies. Portals of caves, tower, rift and war stay as they are.
- **D2. What breaks it:** moving more than 4 units, any blow that reaches the traveller (from a monster, a player, a trap, damage over time; also one a shield swallows whole), attacking, casting, using an item, building, mounting, a duel, death, the stone or balloon going away, leaving. A broken preparation costs nothing: the scroll leaves the bag only when the journey starts, and the guarantee of today stays that a refused journey gives it back.
- **D3. Not in combat.** All three are refused in combat, before the preparation and again at its end. The refusal says how to go on ("leave the fight first").
- **D4. A wait between journeys.** After a journey by waystone or scroll the traveller carries `travel_weary` (new effect, id 31, 180 s) and neither can be used while it lasts. It is a status effect, so it has an icon with its time, is stored with the character and survives a change of world, signing out and death; nothing cleanses it. It changes no stat. The balloon neither gives nor asks it. The wait is told with the time that is left.
- **D5. Everybody sees it.** Bit 14 of `ActorVisualEffectMask` marks a preparing player (12 and 13 belong to prompt 330). The traveller stands still in a pose, a ring of runes in the stone's colour fills around the feet, light rises from the last second on; for the balloon the burner flares. Others see the same. All in art pixels, `ReduceMotion` and `ReduceFlashes` kept, sounds from what is there. The traveller has a cast bar with the name of the goal and "move to cancel".
- **D6. The wire.** `PortalInteract` for the three is answered at once: begun, or refused with the reason. The transfer is pushed when it happens, as the scroll's is today. A new small S2C message tells the traveller begun (goal, ticks) and broken (reason). The five seconds of a request never wait for the preparation.
- **D7. One rule for the return place.** A pure rule (`engine/`) is asked for every journey into the town, whatever its purpose: from the overworld it is the place beside the balloon or stone used, or where one stood with the scroll; from the caverns the surface entrance already stored stays; from every other world nothing changes. The balloon down leads to that place: the free tile nearest to it (`ArrivalSpot`), so nobody lands in a wall. With none stored, or none free, one lands beside the spawn's balloon.
- **D8. Up means the dock.** Whoever travels up to Skyhaven, by balloon, waystone or scroll, arrives on a free tile beside the balloon's dock, facing the town, never on it and not all on one tile. New characters and signing in keep the plaza. The dock's prompt says that it flies back to where one came up.
- **D9. A waystone costs something rare.** Two `stone_core` more. Make sure that they can be had at the stage where a waystone is first wanted, that quests which ask for a waystone stay possible, and that the stone gives its cost back when taken up as every piece does.

### Part 2: a balloon of one's own

- **D10. The balloon can be built.** `airship_balloon` becomes buildable in the overworld: 30 `wood_plank`, 24 `cloth`, 8 `rope`, 4 `steel_ingot`, 20 `storm_feather`, 3 `harpy_talon`, hit points 1,200, a tool tier a builder of that stage has. The two balloons of the world stay as protected as ADR-136 makes them: ownership says so, not the kind.
- **D11. Where.** Flat dry open ground of 3 x 3 without roof, wall or tree, not in a village, at least 48 tiles from any other balloon, one per character. Each refusal has its words before the material is paid; the preview shows the three by three.
- **D12. For everybody.** Anyone may board anyone's balloon; only the owner, or who holds the right on the house, takes it down. Everyone returns to the balloon they boarded. When it is gone meanwhile, D7 still sets them down there.
- **D13. On the map.** A balloon one owns or has boarded is marked on the owner's map like a waystone. A foreign balloon is seen when one comes near, as every building.

## Tasks

Part 1: ADR-187; the rule of the return place with the fault's test first; the arrival at the dock; the preparation; the wait; wire, client and its look; cost; documents. Part 2: building rules, ownership, preview and words, map mark, documents.

## Constraints

- Since #764 the documents are sorted by subject; pictures for the review go under `docs/screenshots/350-a-journey/`, linked by commit and deleted in the last commit after the review.
- The server decides everything; a client that sends no "cancel" still loses the preparation when it moves. No player input can start two preparations, keep one alive through a change of world, or start a journey after signing out.
- Domain-driven design, one responsibility a class, constructors of at most seven parameters, rules in `engine/` (ADR-111). `ShrineService` has eleven parameters today: what you take out of it makes it smaller. No compatibility with older versions; no change of the database schema is needed.
- The tick allocates nothing in steady state.
- Neighbours: 342 (blows and deaths), 330 part 2 (Replication, visual bits 12 and 13), 344 part 2 (the bag's stores), 345 (the client between network and screen), 349 (pixel figures in the interface). Whoever comes second merges.
- Push at least every half hour with `[skip ci]`; without it only once at the end.

## Definition of done

- Up by stone A, down by balloon: one stands beside stone A. Up by balloon B, down: beside B. Up by scroll in the caverns: down at the cave's mouth. A wall built on the place meanwhile: beside it. Each is a test over the real worlds.
- Every breaker of D2 has a test; a blow in the last tick wins over the journey; the scroll is still in the bag.
- Stone, then stone, then scroll within 180 s: refused with the time left, also after signing out and in, and after death.
- Two real clients: the second sees the first prepare and vanish.
- Existing tours, bots and quests that travel pass with the new times.

## Verification

`dotnet test tests/Carbon.Architecture.Tests.slnx -c Release`, the solutions of Contracts, Engine, Server, Host, Desktop and LoadBots, then `tools/ci/verify.sh --merge-master`.

## Out of scope

Prices in gold for a journey, group journeys, a choice of goals at the balloon, travel between other players' stones.
