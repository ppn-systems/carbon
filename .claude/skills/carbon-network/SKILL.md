---
name: carbon-network
description: >-
  How Carbon's transports and sessions work and what to respect when changing
  them: TCP, authenticated UDP and WebSocket listeners, delivery channels and
  TCP fallback, logical session ids, resume and disconnect, server key
  pinning, flood limits, network defaults in server.ini, and client session
  code. Use for work in Carbon.Host networking or startup, or in
  Carbon.Desktop.Networking, and for connection, lag or reconnect bugs.
---

# Transports and sessions

Decisions: ADR-004 (dual transport), ADR-064 and ADR-075 (local worlds and entry). Nalix provides sockets, handshake, encryption, resume, rate limiting and connection guarding. Do not rebuild any of it in Carbon; its source is not in this repository, so learn an API from existing call sites and mark what you could not confirm.

## Where things are

| Concern | Place |
| :--- | :--- |
| Listeners, middleware order | `server/Carbon.Host/Composition/HostStartupBindings.cs` |
| Network defaults and limits | `Startup.SeedDefaultNetworkOptions` |
| Host options and `CARBON_*` variables | `HostRuntimeOptions` |
| Stream and datagram pairing | `SessionTransportRegistry` |
| Outbound routing | `WorldOutboundSink` partials |
| Client connect, resume, UDP open | `SessionTransport` |
| Client subscriptions | `MultiplayerSession.Packets.cs` |
| Tick pacing and failure | `WorldTickRunner` |

## Rules

- **TCP carries the session**; UDP is an optional fast path for it. Movement input and entity deltas go unreliable-sequenced, attacks and combat hits reliable-unordered, everything else over TCP. The channel numbers on both sides must match; compare `GameplayCommandSender` with the `[PacketDelivery]` attribute and the sink.
- **Every UDP message needs a TCP path.** UDP can be blocked, can fail to open, or can drop mid-session, and play continues. Subscribe to it on both transports and test with UDP down.
- **Unreliable means it may be missing.** State sent there must be repeated or complete in the next message. An event that must arrive goes over TCP or a reliable channel.
- **One session id.** Everything outside the registry uses the stream connection's id. Closing the stream closes the paired datagram connection and removes the player from the world; losing UDP does neither.
- **Server key.** The client pins the server's public key when it has one and trusts on first use only when it does not. Do not widen `AllowTofu`.
- **Defaults are seeded once.** `SeedDefaultNetworkOptions` writes `server.ini` only when it has no section yet, so changing a default does not reach an existing installation. Say so in the PR.
- **Flood limits** exist at three levels: the connection guard, `[PacketRateLimit]` per opcode, and the per-connection cap in `WorldCommandQueue`. A new high-rate message must fit all three.
- **Send failures** are logged at debug level and dropped by the sink. A broken connection must never fail the tick.
- **A failed tick stops the host** with a non-zero exit code so that a supervisor restarts it. Do not catch and continue.

## Client session code

- Network callbacks run on network threads. Hand data to the frame through the existing inbox or snapshot types; never touch scene or UI state from a callback.
- A received packet belongs to the pool: copy what you need before the callback returns, and dispose a reply (`using`).
- A wait for `MutationResult` passes the filter from `MutationReplies` for its opcode.
- Prediction runs the same engine code as the server (`Carbon.Prediction`); a movement change must hold on both sides (`carbon-engine-ecs`).

`wasm/` has no code yet. The WebSocket listener exists for it.
