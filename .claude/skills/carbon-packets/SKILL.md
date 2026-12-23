---
name: carbon-packets
description: >-
  How to add, change or retire a wire packet or opcode in Carbon: the files
  that must change together from contract to client, opcode bands and layout,
  serialization order, field rules, versioning before release, pooling traps,
  and which tests guard the protocol. Use for any change under contracts/ and
  when a protocol, opcode-wiring or packet-reset test fails. Not for the
  handler body (carbon-handlers) or transports (carbon-network).
---

# Wire packets

Start from an existing packet of the same module and direction, for example `contracts/Carbon.Contracts.Items/C2S/ChestOpenRequest.cs`.

A wire change needs an ADR (`AGENTS.md` rule 5). A packet that belongs to a feature is covered by that feature's ADR.

## Files that change together

Server and client always ship the same shape, so one PR carries everything.

1. **Opcode**: a constant in the module's `*OpCode` class, for example `ItemOpCode`. The class comment states the band and the layout inside it (C2S, response, stream, push).
2. **Packet**: `contracts/Carbon.Contracts.<Module>/C2S/` or `S2C/`; the namespace follows the folder.
3. **C2S**: the handler method and the world command behind it (list in `carbon-handlers`), and the client sender in `desktop/Carbon.Desktop.Networking/Session/` (`GameplayCommandSender` or a `MultiplayerSession` partial).
4. **S2C push**: a method on the matching sink interface in `server/Carbon.Abstractions/World/Sinks/`, its implementation in a `WorldOutboundSink` partial, every test double of `IWorldOutboundSink`, and the client subscription in `MultiplayerSession.Packets.cs`.
5. **Client surface**: when the UI consumes it, `IWorldSession` or the feature's session class, and the doubles in `tests/desktop/Carbon.Desktop.Tests/Fakes/`.
6. **Tests**: a round-trip test in `tests/contracts/Carbon.Contracts.Tests/`. A new contracts module also needs an entry in `ProtocolContractGuardTests` and a reference from that test project.

Run the contracts, host, desktop and architecture test solutions.

## Rules and what guards them

| Rule | Guard |
| :--- | :--- |
| Opcodes are unique across all modules, stay in the module's band, and every constant is bound to a packet | `ProtocolContractGuardTests` |
| `[SerializeOrder]` is unique and contiguous from 0. Removing a field renumbers the rest | `ProtocolContractGuardTests` |
| Every packet has a production sender and a production receiver; otherwise it is dead and gets removed | `OpcodeWiringTests` |
| A retired opcode is never reused: leave a comment in its place and add the value to the test | `RetiredOpCodeTests` |
| S2C packets carry codes, enums and ids, not prose; the client localizes | `ServerTextNeutralityTests` |
| No secret-shaped member (gameplay key, seed-like value for rolls) | `GameplayEntropyGuardTests` |
| A pooled packet keeps nothing of the previous send | `PacketResetCoverageTests` |

Not enforced, so check it yourself:

- A fixed 32-byte hash, key, token or nonce is a `Bytes32`, never `byte[]` (ADR-038).
- A property that is not wire data carries `[SerializeIgnore]`.
- Every length, count, index and enum in a C2S packet is hostile input. The codec does not know your limits; the handler or the world command checks them.
- XML docs on a packet say who sends it, what answers it, and when.

## Version

`WireProtocol.Version` was reset to `1` as the pre-release baseline (ADR-073) and later wire changes have not bumped it. Do not bump it as part of a feature; an ADR decides that. Login compares it for equality, so a bump locks out every other build.

## Pooling

- Send through a lease, `PacketFactory<T>.Acquire()`, which returns a `PacketScope<T>`. Never `new` a packet on a send path (ADR-043). Patterns are in `carbon-handlers`.
- Reset gives a field the type's default, not its initializer. A field declared with an initializer must be set by every sender.
- A packet that borrows pooled arrays gives them up before the lease ends; see `ClearColumns` in the entity replication part of `WorldOutboundSink`.
