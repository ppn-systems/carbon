---
name: carbon-network
description: >-
  Rules for transports, sessions, reconnect, delivery channels, flood limits
  and client session code. Use for networking changes and for connection, lag
  or reconnect bugs.
---

# Transports and sessions

- Nalix owns sockets, handshake, encryption, resume and rate limiting. Do not rebuild them. Its source is not here: learn from existing calls and say what you could not confirm.
- TCP carries the session. UDP is an optional fast path that can fail at any time, so every UDP message also works over TCP. Test with UDP down.
- Unreliable means it may be lost: send such state repeatedly or in full. An event that must arrive uses TCP or a reliable channel.
- Both sides use the same channel for a message.
- The stream connection's id is the session id everywhere. Closing the stream ends the session; losing UDP does not.
- Never weaken server key pinning. Trust on first use is only for a client that has no key.
- Network defaults are written once. A changed default does not reach existing installations; say so in the PR.
- A high-rate message must fit the connection, per-opcode and per-session limits.
- A broken connection never fails the tick. A failed tick stops the host; do not catch and continue.

## Client

- Network callbacks never touch scene or UI state. Hand data to the frame through a snapshot or inbox.
- Copy what you need from a received packet before the callback returns, and dispose replies.
- Wait for a reply by its opcode, not for the next one to arrive.
- Prediction and server run the same engine code. Change movement for both sides together.
