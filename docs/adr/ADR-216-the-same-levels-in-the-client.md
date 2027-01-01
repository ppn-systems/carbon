# ADR-216: The same three levels in the client's projects

- **Date**: 2026-12-30
- **Status**: Accepted (the owner accepted it on 2026-12-30)
- **Builds on**: [ADR-215](ADR-215-shared-types-below-the-features.md), [ADR-111](ADR-111-world-features-as-classes.md)
- **Scope**: `desktop/`, `tests/architecture`
- **Amended by**: [ADR-221](ADR-221-the-app-apart-from-the-machine.md), which renames the client's projects to `Carbon.App.*`

## Context

The client's projects hang on each other the way `server/Carbon.Application` did before ADR-215: in
`Carbon.Desktop.Networking` the namespace `Session` holds both what builds and drives every feature and the small types
every feature uses, so nearly every feature and `Session` name each other. No guard keeps the number of such pairs from
growing.

An area is a namespace directly under the project's root namespace; what is nested deeper counts to it.

## Decision

- **D1 — ADR-215 holds in a client project too.** Its shared types stand in one area below the features, which names no
  other area; its features stand above that; what builds and drives them stands above the features, and no feature names
  it, except the cases the guard lists with their reasons. Two areas that name each other are a pair, and pairs only get
  fewer.
- **D2 — Each project has its own names and its own list.** The guard takes a project's root namespace, its shared area,
  its composition area and its list of pairs. A list says nothing about another project.
- **D3 — `Carbon.Desktop.Networking`.** The shared area is `Core`, the composition is `Session`. A type stands in `Core`
  when several features name it, or when a shared type of `Core` is made of it; what one feature uses stands with that
  feature.
- **D4 — A project joins with a prompt of its own.** `Carbon.Desktop.Hud` and `Carbon.Desktop.Rendering` follow.

## Alternatives considered

- **One list for all projects.** Rejected: a project could be cleared and fill up again inside another's list.
- **A project for the shared types of the client.** Rejected for the same reason as in ADR-215: a new layer edge costs
  more than it holds while most areas still hang on each other.

## Consequences

- A new type of the network goes to `Core` only under the rule of D3; a feature that needs the session is handed the
  piece it calls.
- The lists are the work that is left.
