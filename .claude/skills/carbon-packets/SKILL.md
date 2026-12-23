---
name: carbon-packets
description: >-
  Rules for adding, changing or retiring a wire packet or opcode. Use for any
  change under contracts/ or when a protocol test fails.
---

# Wire packets

- A wire change needs an ADR; a feature's own ADR covers its packets.
- One PR carries the whole change: opcode, packet, server sender or handler, client receiver or sender, test doubles, round-trip test. A packet without both a sender and a receiver is dead; remove it.
- Opcodes are unique, stay in their module's band and are never reused. Retire one with a comment in its place.
- Serialization order starts at 0 with no gaps. Removing a field renumbers the rest.
- S2C carries codes, enums and ids, never prose. The client localizes.
- Never put a secret, a gameplay seed or server-only data in a packet.
- Hashes, keys, tokens and nonces use the fixed-size byte type, not an array.
- Every length, count, index and enum from a client is hostile. The codec does not check your limits; the server must.
- Lease packets from the pool; never `new` one on a send path. A pooled packet resets to type defaults, not to initializers, so every sender sets every field.
- Do not bump the protocol version in a feature PR. An ADR decides that.
- XML docs say who sends the packet, what answers it and when.
