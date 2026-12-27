# ADR-191: Contracts by feature

- **Date**: 2026-12-27
- **Status**: Accepted (by the owner's delegation of prompt 353)
- **Amends**: [ADR-038](ADR-038-retire-dead-wire-opcodes-and-fields.md) (how a number is retired), [ADR-070](ADR-070-contract-band-realignment-and-progression-module-split.md) (opcode bands)
- **Scope**: `contracts/`, its callers, `tests/contracts/`

## Context

`contracts/` had one `C2S/` and one `S2C/` folder per module with every other type loose beside them. `Items` held auctions, mail, quests, bounties, rifts, towers, fishing and seasons beside items. Opcodes sat in bands of 0x100 with pairs scattered and retired holes, and no file showed a change of the wire at a glance. No older client, server or save has to be read (ADR-119).

## Decision

- **D1 — Folders.** A type lives in `contracts/Carbon.Contracts.<Module>/<Feature>/`, a packet in its `C2S/` or `S2C/` below it, and the namespace is the folder. A module's root holds its `*OpCode` class, and a type that three or more of its features use. A type that two features use stands in the feature that gives it its meaning (`ConfigProtocolLimits` in `Config.Documents`). `MutationResult` stays at the root of `Common`. `Common` holds only what two modules share. `Adventures` is a new module for what is played beside items: bounties, quests, codex, achievements and titles, fishing, treasure, the season exchange, the lucky wheel, rifts, towers, base defence and world bosses. A module depends on `Common` only.
- **D2 — Numbers.** Bands: `Common` `0x0100-0x01FF`, `Config` `0x1000`, `Identity` `0x2000`, `Maps` `0x3000`, `Entities` `0x4000`, `Items` `0x5000`, `Adventures` `0x6000`, `Social` `0x7000`, each 0x1000 wide. `0x0000-0x00FF` belongs to Nalix. A feature has a block of 0x20 or more. A request is even. The packet that answers only that request is the request + 1. Every other server packet (pushed, both answered and pushed, or the answer of more than one request) is in the upper half of the band (band + 0x800, and `0x0180` for `Common`), in the same order of features. All numbers are given anew once, and the notes on retired numbers go. From here on ADR-038 D3 holds again: a retired number stays as a comment and is never reused.
- **D3 — Golden files.** `tests/contracts/Carbon.Contracts.Tests` holds `wire-manifest.v1.txt` (each packet by opcode with the order, name and type of each field) and `wire-dto-manifest.v1.txt` (rows and public enums). A test prints the lines that differ; `CARBON_WRITE_WIRE_GOLDEN=1` writes the files. Guards hold D1 and D2.
- **D4 — Projects.** What every contract project repeats stands in `contracts/Directory.Build.props`; a project file keeps its references.
- **D5 — Names.** A server packet ends in `Reply` (it arrives only because its receiver asked, whether one request or several share it) or `Event` (it may arrive unasked). The answer to exactly one request has the number of that request + 1; a shared answer (`SignInReply`, `AuctionOutcomeReply`, `OwnAuctionsReply`, `ListGuildsReply`, `OpenTraderReply`, `TradeWithTraderReply`) stays in the upper half, as D2 numbered it. `IssueRememberTokenReply` answers one request and is in the upper half too: D2 misplaced it, and a number is not given twice. `MutationResult`, the one answer every module shares, keeps its name. A name says what happened: `...ChangedEvent` only for the new state of something that changed. A reply of one request is named after it where the request has its final name (`ListMailReply`). A client packet is a verb with its object and does not end in `Request`, `Command`, `Reply` or `Event`; the packets D8 splits keep their names until then. The opcode constant, the packet and its file have one name. A row ends in `Wire`.
- **D6 — Bounds.** Every text and array of a client packet, and of a row in it, has a `Max<Property>` constant, and the packet implements `IPacketValidatable`; the dispatcher refuses a packet that does not pass, and the player reads a refusal. A handler no longer checks what the packet has checked. A third golden file (`c2s-bounds.v1.txt`) holds the bounds. The dispatcher validates before the permission and rate limit middleware and answers a `FAIL` directive with `MALFORMED_PACKET`, the sequence number and the opcode; it counts an error on the connection, which `ConnectionGuardOptions.MaxErrorThreshold` disconnects. A bound is in characters; an id (a world, a title, a config document, a mod path) is also bounded in UTF-8 bytes. A character is named within `CharacterNameLimits.MaxLength` wherever a client names one. A byte with the meaning of an enum is the enum: `StructureKind`, `StructureRotation` and `ItemCategory` are contracts.
- **D7 — Rows.** Arrays in step become one array of a row type. Columns stay only where a packet goes out on the tick or in bulk and a test holds its cost. Every field of a server packet is read by the client and every field of a client packet by the server.
- **D8 — Verbs.** A client packet with an action enum is one packet per verb, with exactly the fields that verb needs, the bounds of D6, its own handler method, its own line in `OpcodeTable.txt` and an answer. The new opcodes come from the feature's block; the number of the replaced packet is retired. The action enum goes, unless the world's own command uses it, and then it lives in `engine/` or `server/`, not on the wire. The budget of a player does not grow by the split: the handlers of the verbs that replace one packet name one `PolicyId` in `PacketRateLimit`, so they share one bucket of each connection with the limits the replaced packet had. A packet whose "action" is a value (`SetResting`, `SetCreativeFlight`) is no verb and stays. Two packets with the same fields and the same handling on both sides may be one with a `bool`.

D1 to D4 stand with the change that adds this record, D5 with the second, D6 with the third, D7 with the fourth and D8 with the fifth and sixth. `ContractUsageTests` holds D7, `ContractNameTests` that no client packet keeps an action.

## Alternatives considered

- **Keep the numbers and only move the files:** the bands of 0x100 have no room for one packet per verb.
- **One module for items and adventures:** one assembly for two bounded contexts, and one band for both.

## Consequences

- Client and server are updated together. `WireProtocol.Version` stays 1 (ADR-073), so nothing refuses a client of before at the handshake: it connects, but its sign-in opcode is unknown and it cannot sign in.
- A change of the wire shows in the golden files.
- A new verb costs a packet, an opcode, a handler method, a sender and a line of `OpcodeTable.txt`; one that shares a budget names the feature's `PolicyId`.
