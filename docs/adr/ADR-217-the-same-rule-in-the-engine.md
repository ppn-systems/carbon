# ADR-217: The areas of the engine stop naming each other

- **Date**: 2026-12-30
- **Status**: Accepted (the owner accepted it on 2026-12-31)
- **Builds on**: [ADR-215](ADR-215-shared-types-below-the-features.md), [ADR-216](ADR-216-the-same-levels-in-the-client.md)
- **Scope**: `engine/`, `tests/architecture`

## Context

ADR-215 and ADR-216 keep the areas of the server's application and of the client's projects from hanging on each other.
The engine, which both sides share, has no such rule, and new items, monsters and tables land there first. Its projects
are smaller and differ: most have no types that every area needs, and nothing that builds and drives the others. Several
have an area that holds the source-generated JSON context. The context has to name every document and each loader has to
name the context. That is how the generator works, not two features hanging on each other.

An area is a namespace directly under the project's root namespace, as in ADR-215; what is nested deeper counts to it.

## Decision

- **D1 — Two areas of an engine project do not name each other.** Two that do are a pair, and pairs only get fewer
  (ADR-215 D4). A pair is broken by moving the piece that stands in the wrong area, or by a narrow interface where its
  user stands.
- **D2 — Every project of `engine/` is in the guard,** each with a list of its own where it has pairs. A project that is
  left out fails the guard. A project needs no shared or composition area unless it has such types; where it has them,
  ADR-215 D1 to D3 hold for them.
- **D3 — The area of the generated context is no partner in a pair.** It is named `Serialization`, and it holds the
  generated JSON context and what only that context uses. From another area only the context is named. A codec of a saved
  format is not such a thing: it stands with what it writes. A context that serves one feature alone may stand in that
  feature's area, which then is an area like any other.

## Alternatives considered

- **A project of its own for each feature.** Rejected: a layer edge that the compiler holds is stronger than a guard, but
  a feature project needs the edges drawn first, and the pairs are what stands in the way of drawing them. It would also
  multiply the projects that every change of a shared type rebuilds, for the same moves this rule asks for.
- **A context for each feature, so that no area of serialization is left.** Rejected: it changes what each loader is
  handed and buys nothing the rule of D3 does not.
- **Forbid cycles of any length.** Rejected for the reason of ADR-215: pairs can be broken one at a time.

## Consequences

- A new dependency between two areas of the engine that already depends the other way does not pass the architecture suite.
- The lists are the work that is left. `Carbon.Maps` gets a change of its own.
