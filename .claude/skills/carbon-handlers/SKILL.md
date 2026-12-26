---
name: carbon-handlers
description: >-
  Rules for server packet handlers, world commands, replies and pushes. Use
  when adding a player action, or when a request gets no reply, a wrong reply
  or a stale value.
---

# Handlers and world commands

A handler reads the request, submits a command and replies. It holds no rules and no state.

## Handler

- World state changes only on the tick: submit a command, never mutate from a network thread.
- Every method declares its opcode and permission. Everything except per-tick input has a rate limit; a method that waits has a timeout; sign-in requires encryption. No test catches a missing one.
- Use the logical session id, never the raw connection id. They differ over UDP.
- The packet context is pooled. Copy what you need to locals before the first `await` and do not touch it afterwards.
- Each request gets exactly one reply, naming its opcode. A stream ends with a terminator.
- An expected failure is a status, not an exception; an exception leaves the client waiting.
- Handlers depend on abstractions, never on infrastructure.

## Authority

- The client sends intent. Check reach, ownership, cooldown, cost, capacity and alive state inside the command, on the same tick as the change.
- Validate everything first, so a refused command changes nothing.
- A command that changes the bag must be refused while a trade is open. Register it as a bag command; no test catches the omission.
- Gameplay rolls use the server's secret entropy, never the world seed.
- What runs a command is a world feature; `carbon-repo-navigation` says how one is added.

## Sending

- Hold the packet lease until the send completes.
- World code hands snapshots to the outbound sink and never sees a connection or packet.
- Send only to players who can see the event.
