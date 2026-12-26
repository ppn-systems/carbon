# ADR-129: A closing server answers sign-in with "try again"

- **Date**: 2026-12-24
- **Status**: Proposed
- **Scope**: `contracts/Carbon.Contracts.Identity`, `server/Carbon.Application`, `desktop/Carbon.Desktop.Networking`, `resources/localization/`

## Context

A server that is about to stop refuses newcomers for its last minute (`/stop <seconds>`, a delayed SIGTERM). Sign-in and registration had no status for that. `Locked` means the account or the address is shut out: the client stops reconnecting for good, also after `/stop cancel` or a restart, and does not say why.

## Decision

- **D1.** `AuthStatus` gains `ServerClosing = 6`. It is appended; no other value changes.
- **D2.** While the server is closing, password sign-in, remember-me sign-in and registration answer `ServerClosing` and change nothing. Remember tokens stay valid.
- **D3.** The client shows `auth.server_closing`. Its automatic reconnect treats the status as "try again", and starts the next attempt with a full handshake: a transport resumed after a refused attempt got no reply to the next sign-in.
  - **Update 2026-12-26**: the client resumes no transport any more, so every attempt starts with a full handshake. A transport resumed after a cut got no reply either: the server keeps its replay window, and the new client session counts its frames from the start.
- **D4.** The wire protocol version does not change.

## Alternatives considered

- **Keep `Locked`.** Rejected: the client gives up and the player is told the wrong thing.
- **Answer nothing.** Rejected: the client waits for its timeout and reports the server as unreachable.

## Consequences

- A client built without the value shows its generic status error at sign-in, and its reconnect keeps trying.
