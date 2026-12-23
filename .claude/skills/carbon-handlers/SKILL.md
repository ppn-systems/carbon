---
name: carbon-handlers
description: >-
  How to write or debug a server packet handler in Carbon and the world
  command behind it: attributes, logical connection ids, tick-queued Submit
  commands, using the pooled packet context safely, replies and pushes, and
  the server authority rules. Use for work in server/Carbon.Handlers, for new
  player actions in AuthoritativeWorld, for WorldOutboundSink pushes, and
  when a request gets no reply, the wrong reply or a stale value.
---

# Packet handlers and world commands

A handler is thin: read the request, submit a command, reply. Rules and state live in `server/Carbon.Application/World/`. Copy from `ItemHandlers` or `EntityHandlers`; both show every pattern below.

## Path of a player action

Files that change together for a new mutating request:

1. The packet and opcode (`carbon-packets`).
2. A `Submit...Async` method on the matching port in `server/Carbon.Abstractions/World/` (`IWorldInventoryService`, `IWorldMapService`, `IWorldEntityCommandService`, or one under `Commerce/`), implemented by `AuthoritativeWorld` and forwarded by `WorldDirectory`.
3. A `WorldCommandKind` value, the synchronous `Try...` method on `IWorldCommandTarget`, and its case in `WorldCommandExecutor`.
4. The rule in the matching `AuthoritativeWorld.<Area>.cs` partial or its service. Pure rules belong in `engine/`.
5. The handler method. A new handler class also needs `MapHandlers` in `server/Carbon.Host/Composition/HostStartupBindings.cs`.
6. World tests in `tests/server/Carbon.Host.Tests/`.

## Rules

- **World state changes only on the tick.** `WorldCommandQueue` is drained in order at the start of the fixed tick under the world lock (ADR-017). A handler never changes the world on the network thread; `WorldPortTests` keeps synchronous mutators off the ports. Session enter and leave are the exception.
- **Attributes.** The class is `sealed` with `[PacketHandler]`; each method has `[PacketOpcode]` and `[PacketPermission]`. Add `[PacketRateLimit]` to everything except per-tick input, and `[PacketTimeout]` to request-reply methods that wait. Sign-in style requests add `[PacketEncryption(true)]`. No test notices a missing permission or rate limit, so compare with a neighbour.
- **Connection id.** Always `ISessionTransportRegistry.ResolveLogicalConnectionId(context.Connection)`. A UDP packet arrives on a different connection object, and its raw id is not the player's session.
- **The packet context is pooled.** Copy the sender, cancellation token, connection and packet fields into locals before the first `await`; never touch `context` after it (`HandlerContextTests`).
- **One reply per request.** A mutation answers with `MutationResult` through `PacketReplies.ExecuteMutationAsync`, naming the request opcode; the client filters on it (`MutationReplyFilterTests`). A typed result gets its own reply packet. A stream ends with a terminator packet.
- **Expected failures are an `OpStatus`**, not an exception. An exception reaches the dispatch error log and the client waits until its timeout.
- **Dependencies.** `Carbon.Handlers` references only `Carbon.Abstractions` and engine or contract projects, never `Carbon.Infrastructure` (`LayerDependencyTests`).

## Server authority

- The client sends intent. The server checks reach, ownership, cooldown, cost, capacity and that the player may act, inside the command so the check and the change see the same tick.
- `WorldCommandExecutor` already refuses commands from a dead player, and bag commands while a trade is open. A new command that changes the bag must be added to its `IsBagCommand` list; no test catches the omission.
- Validate everything before changing anything, so a refused command changes nothing.
- A gameplay roll takes the server's secret through `IGameplayEntropy` and a `GameplayDomain`, never the world seed, which clients know (ADR-026, `GameplayEntropyGuardTests`).

## Sending

- Reply from a handler: lease, fill, `ReplyAsync`, inside a `using` when you await it. When you return the task without awaiting, use `DisposeOnCompletionAsync` with a `try/catch`, as `PacketReplies.SendMutationAsync` does.
- Push from the world: call the outbound sink with a snapshot struct; `WorldOutboundSink` owns packets, transport choice and errors. World code never sees a connection or a packet.
- Send to the players who can see it (the area-of-interest lists from the tick), not to everyone.
- Inside a send, keep the lease until the send completes; a packet returned early is overwritten by the next one.
