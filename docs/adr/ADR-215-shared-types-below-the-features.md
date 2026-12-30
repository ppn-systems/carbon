# ADR-215: Shared types below the features, the composition above them

- **Date**: 2026-12-29
- **Status**: Accepted (the owner accepted it on 2026-12-30)
- **Builds on**: [ADR-111](ADR-111-world-features-as-classes.md), [ADR-130](ADR-130-the-world-lends-itself-to-nobody.md)
- **Scope**: `server/Carbon.Application`, `tests/architecture`

## Context

Most feature areas of `server/Carbon.Application` hang on each other in one cycle: from almost any of them one can reach
almost any other by following the types a file names. A large cause is the namespace `Carbon.Application.World.Hosting`.
It holds the composition, which must know every feature, and also small types every feature needs, such as the clock and
the tables of a world. A feature that names the clock names the area that names every feature.

An area is a namespace directly under `Carbon.Application` or under `Carbon.Application.World`; what is nested deeper
counts to it.

## Decision

- **D1 — Three levels.** Types that many features share and that name no area stand in the area `World.Core`. The
  features stand above it. The composition, in `World.Hosting`, stands above the features.
- **D2 — Core names no area.** A type in `World.Core` names the engine, the contracts and `Carbon.Abstractions`, never
  another area of `Carbon.Application`. A type that needs a feature does not move there.
- **D3 — Features do not name the composition.** A feature names no type of `World.Hosting`, except the cases the guard
  lists with their reasons.
- **D4 — Pairs only shrink.** Two areas that name each other are a pair. The guard computes the pairs from the source and
  compares them with a checked-in list: a new pair fails, and so does an entry that is no longer true. A pair is broken
  by moving the piece that stands in the wrong area, or by a narrow interface where its user stands (ADR-130 D2 still
  holds: a cycle of construction closes through `Late<T>` only).

## Alternatives considered

- **A project for each feature, or one for the shared types.** Rejected for now: a new layer edge costs more than it
  holds while most areas still hang on each other.
- **Forbid cycles at once.** Rejected: it cannot be reached in one change.

## Consequences

- A new shared type goes to `World.Core`; a new dependency between two areas that already depends the other way does not
  build green.
- The list is the work that is left.
