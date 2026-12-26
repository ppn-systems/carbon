---
name: carbon-handlers
description: >-
  Rules for server packet handlers, world commands, replies and pushes. Use
  when adding a player action, or when a request gets no reply, a wrong reply
  or a stale value.
---

# Handlers and world commands

A handler reads the request, submits a command and replies. It holds no rules and no state.

## A new player action

A feature has these, and the core of the world learns none of them (ADR-111):

1. **Port**: an interface in `Carbon.Abstractions/World` with the requests of that feature only, as `IWorldFishingService`.
2. **Request class** in the feature's folder: it implements the port by queuing a `WorldCommandKind`, and `IWorldCommandHandler` to run it on the tick. `RequestParts` makes or registers it; two handlers for one kind stop the boot.
3. **Handler class** in a folder of `Carbon.Handlers` named for the feature: takes an `IConnectionPort` of the port and calls `Resolve(connectionId)` for the world of the connection.
4. **One line each** in `WorldPorts` and `WorldHandlerBindings`, and the opcode's row in `tests/architecture/Carbon.Architecture.Tests/OpcodeTable.txt`.

The gates every command passes (dead, bag frozen, bag locked, dueling) are one table in `WorldCommandExecutor`.
What crosses worlds is a class of its own that `WorldDirectory` composes (the prepared steps of auction, mail and guild vault, chat fees, the operator's desk); put no forwarding member on the directory or the world.

## Handler

- World state changes only on the tick: submit a command, never mutate from a network thread.
- Every method declares its opcode and permission. Everything except per-tick input has a rate limit; a method that waits has a timeout; sign-in requires encryption. The opcode table shows each, but the review decides whether it is right.
- Use the logical session id, never the raw connection id. They differ over UDP.
- The packet context is pooled. Copy what you need to locals before the first `await` and do not touch it afterwards.
- Each request gets exactly one reply, naming its opcode. A stream ends with a terminator.
- An expected failure is a status, not an exception; an exception leaves the client waiting.
- Handlers depend on abstractions, never on infrastructure.

## Authority

- The client sends intent. Check reach, ownership, cooldown, cost, capacity and alive state inside the command, on the same tick as the change.
- Validate everything first, so a refused command changes nothing.
- A command that changes the bag must be refused while a trade is open. Give its kind `Gates.BagNotFrozen` in the gate table; no test catches the omission.
- Gameplay rolls use the server's secret entropy, never the world seed.
- How a feature enters the composition of the world: `carbon-repo-navigation`.

## Sending

- Hold the packet lease until the send completes.
- World code hands snapshots to the outbound sink and never sees a connection or packet.
- Send only to players who can see the event.
