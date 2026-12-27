---
name: carbon-packets
description: >-
  Rules for adding, changing or retiring a wire packet or opcode. Use for any
  change under contracts/ or when a protocol test fails.
---

# Wire packets

- A wire change needs an ADR; a feature's own ADR covers its packets.
- One PR carries the whole change: opcode, packet, server sender or handler, client receiver or sender, test doubles, round-trip test. A packet without both a sender and a receiver is dead; remove it.
- Folders (ADR-191 D1): `contracts/Carbon.Contracts.<Module>/<Feature>/`, a packet in its `C2S/` or `S2C/`; the namespace is the folder. A module's root holds its `*OpCode` class and only what three or more of its features use. A module depends on `Common` only.
- Numbers (ADR-191 D2): each module has a band and each feature a block of 0x20 or more. A request is even; the packet that answers only it is the request + 1; all else the server sends is at band + 0x800. Never reused: retire one with a comment in its place.
- Names (ADR-191 D5): a C2S packet is a verb with its object (`OpenChest`), not ending in `Request`, `Command`, `Reply` or `Event`. An S2C packet ends in `Reply` (arrives only because its receiver asked; request + 1 when it answers one request, else upper half) or `Event` (may arrive unasked). A row ends in `Wire`. The opcode constant, the packet and its file have one name. `ContractNameTests` holds it.
- Rows, not columns (ADR-191 D7): a list is one array of a `...Wire` row, and one item row serves every list of items. A row is an unmanaged `record struct` with `Pack = 1` and its properties declared in wire order, or a `record struct` when it holds text; an array of rows in a `ReadOnlyMemory<T>` needs `FormatterProvider.RegisterAllFormatters<T>()` in the packet's static constructor. A flag is a `bool` or a flags enum, a contracts enum is the enum (an engine enum stays its byte), a time is `...AtUnixMs`. Columns stay only for a packet of the tick or of bulk whose cost a test holds. `ContractUsageTests` lists them, and holds that the far side reads every field.
- The golden files of `Carbon.Contracts.Tests` hold the wire and the bounds of client packets. After a wire change run its tests once with `CARBON_WRITE_WIRE_GOLDEN=1` and commit the files with the change.
- Verbs (ADR-191 D8): one client packet per verb, with only that verb's fields, its own handler method and an answer. No action enum on the wire; one that a world command needs lives in `engine/` or `server/`. The verbs of one feature that stand for one budget name one `PolicyId` in `PacketRateLimitAttribute` with the same limits, so splitting a packet gives a player no more requests. A value (on or off) is a field, not a verb.
- Serialization order starts at 0 with no gaps. Removing a field renumbers the rest.
- S2C carries codes, enums and ids, never prose. The client localizes.
- Never put a secret, a gameplay seed or server-only data in a packet.
- Hashes, keys, tokens and nonces use the fixed-size byte type, not an array.
- Every length, count, index and enum from a client is hostile. The codec checks no limit.
- Bounds (ADR-191 D6): each text and array of a C2S packet has `public const int Max<Property>` (for the texts of an array also the length of one, as `FetchConfigDocuments.MaxNamesItemLength`), taken from the feature's limits class where one exists, and the packet checks it in `IPacketValidatable.Validate` with `WireBounds`, without allocating. `null` fails. A client text field takes the same constant. A handler does not check again what the packet checked; it checks what only the world knows: ownership, reach, an enum value outside the enum, a sum.
- The dispatcher validates before permission and rate limit, and answers `FAIL` / `MALFORMED_PACKET`. A request nobody waits for is listed in the client's `OneWayRequests`, or the player is told nothing.
- A byte that means an enum is the enum.
- Lease packets from the pool; never `new` one on a send path. A pooled packet resets to type defaults, not to initializers, so every sender sets every field.
- Do not bump the protocol version in a feature PR. An ADR decides that.
- XML docs say who sends the packet, what answers it and when.
