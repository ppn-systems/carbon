# ADR-130: The world lends itself to nobody

- **Date**: 2026-12-25
- **Status**: Accepted
- **Scope**: `server/Carbon.Application/World`, `tests/`
- **Amends**: [ADR-111](ADR-111-world-features-as-classes.md), D2 and D3

## Context

ADR-111 asked for features that take what they need. `AuthoritativeWorld` answers that with 56 interfaces, many of them narrow ones with one consumer, and passes itself 168 times from its constructor. A feature still depends on the whole world, only under another name. Tests built worlds through a second constructor whose silent defaults differed from what the server passes.

## Decision

- **D1.** A feature takes the class that owns what it needs. A need with several owners becomes one small sealed class in the folder of the feature that asks, and takes exactly the services it calls.
- **D2.** A narrow interface exists only when two consumers use it, or when it closes a construction cycle. A cycle closes through `Late<T>` in `World/Hosting` and nowhere else; it is set once and throws when read too early or set twice. A partner handed to a step as an argument is no cycle.
- **D3.** Only `WorldSessions`, `WorldTransfers`, the connection port and `WorldFastTravelRouter` look a world up.
- **D4.** `WorldCompositionTests` counts what is left, and each number only shrinks: the interfaces on `AuthoritativeWorld`, inherited ones included (17), the times its constructor passes `this` on (2), the cycles closed through `Late<T>` (6; five that hid in closures over fields that were not built yet are counted among them) and the files of every split type under `server/` (`WorldOutboundSink` 24, `WorldDirectory` 9, `ItemHandlers` 7, `EntityHandlers` 3 and the smaller ones).
- **D5.** A world has one constructor, which takes `AuthoritativeWorldDependencies`. What the server passes is `required`. A dependency that turns a feature off when absent is `required` and nullable. Two kinds of default are left: what the worlds of one server share (`SharedBuildRights`, `SharedCooldowns`, `SharedRiftPayouts`, `SharedSeasonSwitch`, `CharacterWrites`) defaults in `AuthoritativeWorldDependencies` to a lone world's own, and a world without an economy uses the shipped item rules. Test defaults live in `tests/shared/TestWorld.cs`.

ADR-111 D2 keeps its list of what stays in the world: the lock, the tick order, entering and leaving, and the `IWorld*` ports.

2026-12-25 (prompt 165, part 1): the tick order is now written in `World/Hosting/WorldTickOrder` over `WorldFeatures`, and entering and leaving are classes in `World/Players`. The world keeps the lock and the ports. The counts of D4 are 16 interfaces and `this` passed on once.

2026-12-25 (prompt 165, part 2): what the worlds share is one required `SharedWorldState`, in place of the shared defaults of D5. A part the host builds after the worlds is a `Late<T>` slot in it. The directory has no setter or `Attach…` method for them.

2026-12-25 (prompt 165, part 3): a world is built outside itself, area by area, in `World/Hosting/Composition`, and receives `WorldFeatures`. The areas read the earlier ones through one blueprint that only the composition sees, not through long constructor lists. `WorldFeatures` and `WorldComposition` are as long as the list of features, and a guard keeps both out of everything else.

2026-12-26 (prompt 168): two cycles that closures over unfilled areas had closed now close through `Late<T>`: the report of a finished structure and the weather the eyes of monsters ask. The count of D4 is 8.

2026-12-26 (prompt 302, part 2): the report of a finished structure is a constructor argument now, so it closes no cycle. The count of D4 is 7.

2026-12-26 (prompt 323, part 2): `WorldSessions` also answers a world by its id, asked by the operator's desk (`WorldOperatorDesk`) for an action or a look at the environment that names a world. The directory is split into the classes that build, tie, save and administer the worlds; the world implements no interface, so the count of D4 is 0; a test that needs one takes a directory of one world.

## Alternatives considered

- **Keep one interface per need.** Rejected: the world stays the implementation of all of them.
- **A service locator or a container.** Rejected: hides what a feature needs and resolves at run time.
- **Keep the second constructor for tests.** Rejected: its defaults are not the server's.

## Consequences

- A new dependency of the world does not compile until every composition names it.
- Interfaces, `this` and partial files can be removed but not added without changing a number in the guard.
