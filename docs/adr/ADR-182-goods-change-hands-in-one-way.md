# ADR-182: Goods change hands in one way

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 344)
- **Scope**: `server`, `engine`
- **Builds on**: [ADR-085](ADR-085-guild-vault-and-levels.md) D5, [ADR-086](ADR-086-auction-house.md) D7, [ADR-110](ADR-110-mail.md) D6. Their rules stay; this says how all three keep them.

## Context

The auction house, the mail and the guild vault each take goods out of a bag or a purse, commit them to the database together with the character, and give something back once the outcome is known. Each did it with its own world service, and each service held the character, built the saved record, told the client and settled the outcome in its own lines. A fault or a new rule had to be found and changed three times.

## Decision

- **D1 — A handover is one thing, and a rule of the engine.** `Carbon.Economy.Handover.GoodsHandover` says what leaves a bag and a purse and what comes. It answers whether the two can make it (the named slots still hold what was seen, the bag has room for all that comes, judged with the leaving goods still in it, the purse can pay, the gold that comes fits), in this order; it takes what leaves; it puts what comes into the bag of the saved record; and it says what is given for each of the two endings. It knows no auction, letter or guild. `StackTransfer` stays the only code that places a stack.
- **D2 — One way through the world.** One class per world runs the prepare step, the save that must come first and the completion for all three, and is the only thing that implements `IPreparedStepWorld`. A feature gives it the kind of its command and its own checks, which end in its own refusal or in a handover. The features do not differ in how goods are held, recorded, told or given back, and the completion looks at the handover, not at the request. The order of each feature's refusals is its own.
- **D3 — A ticket carries one held step**: whose it is, the record, the writes to wait for and the handover. No step means nothing is held. `Carbon.Abstractions`, which already references `Carbon.Economy`, carries it; nothing in the engine points back.
- **D4 — The settlement is in parts**: whether a character may be held now and what must be saved first; the room kept in a purse, also for the one who comes back; the delivery to somebody who is in the world or gone; and the hold with its record.
- **D5 — Nothing is left half done.** When anything throws after the first change, what was taken is given back and the hold released before the exception goes on. A step asked after the queue of the world has closed is refused. A completion that arrives after the last drain ends at once and does not touch a live character, because the database holds the outcome and a held record is never saved over it. Closing and entering cannot pass each other.

## Alternatives considered

- **A base class for the three world services.** It would keep three places that hold goods and let them drift apart again.
- **Put the handover in the server.** The rule of what fits and what goes back needs no server and is tested as a table in the engine.

## Consequences

- A fourth way to move goods through a commit writes its checks and a handover, and none of the holding or settling.
- Nothing a player sees or a store holds changes.
