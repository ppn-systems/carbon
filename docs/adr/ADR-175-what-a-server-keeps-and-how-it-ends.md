# ADR-175: What a server keeps, and how it ends

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 336)
- **Scope**: `server`, `engine`, `resources`, `deploy`, `desktop`
- **Amends**: [ADR-128](ADR-128-server-keeps-its-terrain-and-its-last-save.md) D1 and D2, [ADR-086](ADR-086-auction-house.md), [ADR-110](ADR-110-mail.md) D8, [ADR-077](ADR-077-dungeon-lighting-boss-crypts-alchemy-bounties-and-waystones.md), [ADR-103](ADR-103-farming.md) D9

## Context

What the person who runs a server is told, or takes for granted, was not what the code did. The terrain was compared with numbers from `server.ini` that no world is built with, while the numbers of `worlds.json` were kept nowhere. A stop could take longer than the container is given. A backup that ran when the stop came was either waited for without a limit or lost without a word. `/status` counted unsaved work differently from the last line of a failed stop. Rows of closed deals and of mail operations were never deleted. A bounty was paid into the hero's row and claimed in the board's row by two writes.

## Decision

- **D1 — `worlds.json` says what a world grows from, and the database keeps that.** `TileSize` and `Frequency` are no settings any more; the launch keeps only the server's world seed. `world_settings` has one row for each world whose changes are stored: world id, seed, frequency, tile size and generator, taken from what the world is really built with. All worlds are compared before the first new row is written, after the templates are read and before any world is read or written and before the gameplay secret is made. A world the database does not know gets its row; one that differs ends the start with exit code 5 and one line that names the world, both values and where to set them, and nothing is written. The tower, the rift and the war field store no chunks, so they have no row. A row of a world that `worlds.json` no longer names is kept and compared with nothing.
  - 2026-12-26 (ADR-187 D10): the row also holds the generator's version (schema 14). A build of another version would drop every stored change of the world and write over it, so it is refused the same way.
- **D2 — No number without a reader.** `spawnX` and `spawnY` leave `worlds.json`. `worldSeed` stands only where a world has a seed of its own (the two town hubs); a world without it takes the server's. The rule stands on `WorldTemplate`. A cavern grows its own copy of the surface, so `worlds.json` is refused when a cavern's `worldSeed` differs from the procedural world's.
- **D3 — The time of a stop is one sum.** `StopShares` in `Carbon.Host/Lifecycle` names them: the last save 15 s, friends and guilds 10 s, background builds 5 s, a backup that still runs 10 s; with the longest notice of 15 s, 55 s. `deploy/docker-compose.yml` gives 60 s. A local world is waited for at least the 40 s without the notice.
- **D4 — A backup that has begun is waited for.** Scheduled or asked for, it is one task with its share. The stop does not cancel it, and none begins once the stop has. A share that is not enough gives one warning, and the stop goes on.
- **D5 — Said as it is.** `/status` and the line of every minute show `unsaved_characters`, `unsaved_chunks` and `unsaved_social`, by the same count as the last line of a failed stop. The restart policy of the compose file stays, and the documents say what it does.
- **D6 — Finished business is kept for 7 days.** A closed listing goes 7 days after it would have run out, a collected claim 7 days after it was collected, an operation of the mail 7 days after it was made. What is not collected is never deleted. The server sweeps once after the start and then every 6 hours, off the tick. A sweep that fails is one warning and is tried at the next turn. The 7 days are no setting.
- **D7 — A reward and the board that paid it are one commit.** A claim marks its hero as one who exchanged something, as a harvest does. The world's save writes the boards of such heroes in the transaction of plots, chunks and characters. A paid board is never written without the record that holds the pay, nor that record without the board. A crash after a claim takes back both, and the contract can be claimed again.

The schema version rises by one in each of the two changes that carry this decision; nothing reads the old form ([ADR-119](ADR-119-no-readers-for-old-data.md)).

## Alternatives considered

- **Take the values of the database when the configuration differs.** The operator would not learn that their file is ignored.
- **A restart policy that does not restart after `/stop`.** A server that does not come back after the machine restarted is worse.
- **A setting for the 7 days.** The log line of each deal is the history an operator has; a setting would be one more thing to get wrong.
- **Pay a bounty in the next save only and keep the board's own write.** The two writes could still be split by a crash.

## Consequences

- A database of the earlier schema version is refused and left as it is.
- A changed frequency, tile size, generator or seed of a stored world in `worlds.json`, by hand or by a mod, stops the server instead of laying buildings on other ground.
- Old `server.ini` files with `TileSize` and `Frequency` are read as before; the two lines mean nothing.
