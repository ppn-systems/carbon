# ADR-222: The server's library is `Carbon.Runtime`

- **Date**: 2027-01-01
- **Status**: Accepted (the owner chose the name on 2027-01-01)
- **Amends**: [ADR-221](ADR-221-the-app-apart-from-the-machine.md) D8 (the name `Carbon.Hosting`)
- **Scope**: `server/`, `tests/`

## Context

ADR-221 D8 divides `Carbon.Host` into the executable and a library that starts, steers and stops a server as an object, and calls the library `Carbon.Hosting`. The two names differ by three letters and say nearly the same, so a reader cannot tell which one is the program. ADR-003 rules out `Carbon.Server`.

## Decision

- **D1 — The library is `Carbon.Runtime`.** Folder `server/Carbon.Runtime`, project, assembly and root namespace. Where ADR-221 says `Carbon.Hosting`, read `Carbon.Runtime`.
- **D2 — `Carbon.Host` stays the executable.** The client, the installer, the container and the scripts start it by that name.
- **D3 — Inside the library, `Host` names nothing.** The word means the program around a server. A type of the library is named for its part of the server. Names that are data stay as they are: sections of the operator's file, categories of the log, variables and exit codes.

## Alternatives considered

- **Rename the executable instead.** Rejected: it is small, but its name is used by everything that starts or stops it, and a place that is missed shows only on an installed game.
- **`Carbon.WorldServer`.** Rejected: clear, but unlike the one-word names of the other projects of the server.
- **`Carbon.Composition`.** Rejected: the library also holds the network, the configuration and the run.

## Consequences

- `Runtime` also ends `Nalix.Runtime` and `System.Runtime`. Inside the namespace `Carbon`, a bare `Runtime.X` means ours.
- The types of the library change their names once, in a change of their own.
