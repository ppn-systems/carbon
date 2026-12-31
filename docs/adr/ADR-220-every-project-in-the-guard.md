# ADR-220: Every project stands in the guard of its areas

- **Date**: 2026-12-31
- **Status**: Accepted (the owner accepted it on 2026-12-31)
- **Builds on**: [ADR-215](ADR-215-shared-types-below-the-features.md), [ADR-216](ADR-216-the-same-levels-in-the-client.md), [ADR-217](ADR-217-the-same-rule-in-the-engine.md)
- **Scope**: `server/`, `desktop/`, `graphics/`, `engine/`, `tests/architecture`

## Context

The guard of ADR-215 to ADR-217 covers the engine, three projects of the client and, of the server, what stands under
`World` in the application. Everything else can grow pairs unseen. A file in a project's root namespace belongs to no
area there, so what hangs on it is not seen either. The application has two levels of areas, its own and those under
`World`, and only the second is held: an area beside `World` and `World` as a whole can name each other while no single
area under `World` does.

## Decision

- **D1 — Every project of `engine/`, `server/`, `desktop/` and `graphics/` is in the guard.** A project that is left out
  fails it. A project joins with the pairs it has when it is first measured, in a list of its own.
- **D2 — The root namespace of a project is an area, `(root)`.** It takes part in pairs like any other. The root holds
  what builds and drives the areas, the program's entry and the public facade of a project among them; a type that the
  areas build on stands in an area.
- **D3 — A project names a shared area or a composition only where it needs one.** No project that joins here does. Where
  one is named, ADR-215 D1 to D3 hold for it.
- **D4 — `Carbon.Application` is held at both levels.** The guard reads it once with the areas under `World`, as before,
  and once with `World` as one area beside the others.

## Alternatives considered

- **The root namespace counts to nothing.** Rejected: a type put there would leave every pair it takes part in.
- **The root namespace is the composition of every project.** Rejected: it holds shared types as often as composition,
  and naming it so would forbid every area to name them without saying where they go.
- **One level for the application, `World` whole.** Rejected: it would give up what ADR-215 holds between the areas
  under `World`.

## Consequences

- A new project does not pass the architecture suite until it is in the guard.
- A project without a list has no pair and may not get one.
- The guard does not see a ring of three or more areas, an attribute named in its short form, or a dependency that shows
  only through `var` or an extension method.
- `Carbon.Desktop.Rendering` is read at both levels, as the application is: between the areas under `World`, and with
  `World` as one area beside the others (prompt 428).
