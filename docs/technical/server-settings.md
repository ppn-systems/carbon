# Server settings

The server writes `config/server.ini` when it first starts and reads it on every start. A `CARBON_*` variable, where
one exists, wins over the file, and a launch argument wins over a variable.

## What stops the start

The server takes nothing as something else than what was written. It stops with exit code 2 and one line that names the
variable, the argument or the config file when:

- a variable holds something it may not (the table below); a variable that is empty or blank is not set, except the
  gameplay secret and boot salt, where blank text is refused;
- an argument is unknown, has no value where it needs one, has a value where it takes none, or has a wrong value;
- the whole cannot run: PostgreSQL without a connection string, or a singleplayer world without a secret of at least 16
  characters;
- a config file is refused, or the config folder is missing.

A switch takes `1`, `0`, `true` or `false`, and words are read in any case. A secret's value is never shown.

The tile size and frequency of the terrain stand in `worlds.json` for each world, not here: `TileSize` and `Frequency`
lines that an older `server.ini` still has mean nothing.

Arguments: `--singleplayer`, `--allow-cheats`, `--verify-boot` (start, check, end), `--parent-pid <pid>` (the server
ends when that process does) and `--mods-dir <folder>`; `--name=value` is read too.

## Variables

| Variable | Values |
| :--- | :--- |
| `CARBON_DB_PROVIDER` | `sqlite` or `postgres`. |
| `CARBON_DB_CONNECTION` | The connection string. `postgres` needs one. |
| `CARBON_WORLD_SEED` | A whole number from 0 to 18446744073709551615. |
| `CARBON_TICK_RATE` | Not a setting any more: only `30` passes. |
| `CARBON_TCP_PORT` | 1 to 65535. |
| `CARBON_UDP_PORT` | 1 to 65535. |
| `CARBON_WS_HOST` | The WebSocket listen host. |
| `CARBON_WS_PORT` | 0 to 65535; 0 turns the listener off, another number turns it on. |
| `CARBON_WS_PATH` | The WebSocket path. |
| `CARBON_CONFIG_DIR` | The gameplay config folder. |
| `CARBON_MODS_DIR` | The mod packs folder. |
| `CARBON_CONFIG_HOT_RELOAD` | A switch: watch the config files. |
| `CARBON_GAMEPLAY_SECRET` | 32 hex characters, not all zero. Secret. For tests and replays. |
| `CARBON_GAMEPLAY_BOOT_SALT` | Up to 16 hex characters. For replays. |
| `CARBON_GAMEPLAY_EPOCH_SECONDS` | 1 to 2147483647. |
| `CARBON_OWNER_ACCOUNTS` | User names, separated by commas or semicolons. |
| `CARBON_MAX_REGISTRATIONS_PER_ADDRESS` | 0 to 2147483647; 0 sets no limit. |
| `CARBON_SINGLEPLAYER` | A switch: the server is a local singleplayer world. |
| `CARBON_SINGLEPLAYER_SECRET` | The local client's secret, at least 16 characters. Secret. |
| `CARBON_SINGLEPLAYER_ALLOW_CHEATS` | A switch. Singleplayer only. |
| `CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE` | `survival`, `creative`, `0` or `1`. Singleplayer only. |
| `CARBON_SINGLEPLAYER_END_FILE` | Where the server writes that the owner's one life ended, for the world list. Set by the client for a one-life world. Singleplayer only. |
| `CARBON_SINGLEPLAYER_WORLD_NAME` | What the world is called in the calls of an open world (ADR-203). Set by the client. Singleplayer only. |
| `CARBON_SINGLEPLAYER_CALL_TO` | `address:port` on this machine that the calls of an open world go to instead of the near networks; any other address is ignored. For tests. Singleplayer only. |
| `CARBON_SINGLEPLAYER_DIFFICULTY` | `relaxed`, `standard`, `harsh` or `one_life` ([world rules](../gameplay/world-rules.md)). Singleplayer only, like the four below. |
| `CARBON_SINGLEPLAYER_POWER_RATE` | `1`, `2` or `5`. |
| `CARBON_SINGLEPLAYER_GROWTH_RATE` | `1`, `2` or `4`. |
| `CARBON_SINGLEPLAYER_TRAINING_RATE` | `1`, `2` or `5`. |
| `CARBON_SINGLEPLAYER_FESTIVAL` | `calendar`, `none`, `tet`, `hung_kings`, `mid_autumn`, `halloween` or `christmas`. |
| `CARBON_PARENT_PID` | 1 to 2147483647: the server ends when that process does. |
| `CARBON_LOG_LEVEL` | `Trace`, `Debug`, `Information`, `Warning`, `Error`, `Critical` or `None`. |
| `CARBON_STOP_NOTICE_SECONDS` | 0 to 15 ([operations](server-operations.md)). |
| `CARBON_BACKUP_DIR` | The backup folder ([persistence](persistence.md)). |
| `CARBON_BACKUP_INTERVAL_MINUTES` | 0 to 525600; 0 writes none by itself. |
| `CARBON_BACKUP_KEEP` | 1 to 100000. |

Developer variables, read by Debug builds only ([screenshot tool](../../tools/screenshots/README.md) says what each shows):

| Variable | Values |
| :--- | :--- |
| `CARBON_DEBUG_SPAWN_TILE` | `x,y`. |
| `CARBON_DEBUG_SPAWN_OFFSET` | `dx,dy`. |
| `CARBON_DEBUG_SPAWN_BIOME` | A biome; an unknown one stops the start. |
| `CARBON_DEBUG_SPAWN_POI` | `type[:role[:inside]]`; an unknown one stops the start. |
| `CARBON_DEBUG_SPAWN_WORLD` | A world id; an unknown one stops the start. |
| `CARBON_DEBUG_START_HOUR` | From 0 to below 24. |
| `CARBON_DEBUG_LODE_STAGE` | 1 to 4: the motherlode near the spawn tile starts with that many stages broken, for captures. |
| `CARBON_DEBUG_START_LEVEL` | 1 to 65535; 1 changes nothing. |
| `CARBON_DEBUG_BEDS` | Letters of `nesw`: one bed for each beside the spawn tile, its head to that side, for captures. |
| `CARBON_DEBUG_ARMOR_FX` | `level[:lines]`, level 0 to 10 and lines 0 to 4. |
| `CARBON_DEBUG_STARTER_ITEMS` | `id[xQty][+Level]` entries separated by commas, level 0 to 10; an item the game does not have stops the start. |
| `CARBON_DEBUG_STATUS_EFFECTS` | `v1;key:ms:stacks:level;...` or `key:ms:stacks;...`; an unknown effect stops the start. |
| `CARBON_DEBUG_WORN_GEAR` | A switch, or percents from 1 to 100 separated by commas. |
| `CARBON_DEBUG_SEASON` | `none`, `tet`, `hung_kings`, `mid_autumn`, `halloween` or `christmas`. |
| `CARBON_DEBUG_RIFT_CLEAR` | 0 to 4. |
| `CARBON_DEBUG_FORGE_KIT` | A switch. |
| `CARBON_DEBUG_PETS` | A switch. |
| `CARBON_DEBUG_FURNACE` | A switch. |
| `CARBON_DEBUG_FARM` | A switch. |
| `CARBON_DEBUG_MEETING` | A switch. |
| `CARBON_DEBUG_TREE_STAGES` | A switch. |
| `CARBON_DEBUG_PLANTED_GROVE` | A switch. |

## The owner's account

List the owners in `[HostRuntime] OwnerAccounts` (`CARBON_OWNER_ACCOUNTS`), separated by commas. At start the server
creates each listed account that does not exist yet, with a random password, and writes it to `owner-<name>.txt` beside
`server.ini`, readable for the server's own user only. The log names the file, never the password.

Sign in with that password, change it under Settings, Account, and delete the file. A listed name that already has an
account stays as it is: the server changes no password and writes no file. A listed name that no player could register
(not 2 to 24 letters, digits or `_`) is skipped with a warning. The desktop client signs in with 2 to 20 letters and
digits only: a longer name, or one with `_`, gets its account and a warning. The log lists the owners at every start.
Singleplayer creates nothing.

## Stopping the server

`/stop` asks for the shutdown once its answer is sent. The shutdown saves the world, in up to four tries within 15 s (the whole stop: [operations](server-operations.md#stopping)),
before the process ends; a world that could not be saved gives a failing exit code. `/stop <seconds>` announces the stop
first. `/save` and `/backup` say that they have begun when they take longer than two seconds, and run to their end.

## Limits per client address

Every player of one house, cafe or mobile operator reaches the server from the same address. What one player sends is
therefore limited per connection, and the connection limits leave room for 64 players at one address.

| Setting | Default | Meaning |
| :--- | ---: | :--- |
| `[HostRuntime] MaxRegistrationsPerAddress` (`CARBON_MAX_REGISTRATIONS_PER_ADDRESS`) | 5 | Accounts one address may register in 10 minutes. 0 sets no limit; a negative number stops the start. |
| `[TokenBucket] Partition` | `Connection` | Request budgets are per connection, not per address. |
| `[TokenBucket] CapacityTokens`, `RefillTokensPerSecond` | 150, 150 | Requests one player may send at once, and how fast that budget comes back. |
| `[TokenBucket] EndpointAggregateMultiplier` | 64 | One address together may send this many times one connection's limit. |
| `[ConnectionQuota] MaxConnectionsPerIpAddress` | 64 | Connections open at once from one address. |
| `[ConnectionQuota] MaxConnectionsPerWindow` | 128 | Connection attempts from one address in 5 s. |
| `[ConnectionQuota] MaxConnectionsPerSubnet` | 1024 | Connections open at once from one /24 (IPv6: /48). |
| `[ConnectionQuota] MaxSubnetConnectionsPerWindow` | 512 | Connection attempts from one subnet in 5 s. |
| `[ConnectionGuard] MaxConnections` | 2000 | Connections open at once from all addresses. |
| `[ConnectionGuard] MaxPacketPerSecond` | 240 | Packets per second after which one connection is cut off. |
| `[ConnectionGuard] MaxErrorThreshold` | 50 | Errors per minute after which one connection is cut off. |

Why these numbers:

- An honest client's busiest second is about 75 requests: 30 movement inputs, 30 attack clicks, 10 hotbar changes and a
  few dialog requests. The budget is twice that.
- The ceiling of an address equals the connections it may hold, so players inside their own budgets never meet it.
- Attempts that follow each other within 50 ms count against half the limit, and passing it bans the address for
  5 minutes or longer. After a restart every client connects once, with a new handshake, so 128 lets 64 players of one
  address come back at once.

A refused connection attempt or a banned address gets no answer: the client says the server is unreachable. A player
over the request budget during sign-in is told that the server is busy and how long to wait.

Raise the registration limit for a server behind a local proxy, or where many players join from one network.

The limits on failed sign-ins stay per address and cannot be changed: 5 wrong passwords for one account and 20 in all
per 5 minutes. Attempts sent at once, over any number of connections, count one by one.

**An existing `server.ini` keeps its old values.** The server writes these limits on the first run only. To take them,
stop the server and set the values by hand, or delete the whole file and start again. Deleting only the three sections
is not enough: they come back with the network package's own defaults. `Partition = Endpoint` there means all players
of one address still share one budget.

## Password hashing

`[Security] Pbkdf2Iterations` is 310000. One sign-in takes about 0.4 s of one processor at that count; the server runs
at most half as many at once as it has processors.

Every stored password carries the count it was hashed with, so the count may be raised at any time
([ADR-131](../adr/ADR-131-a-password-that-knows-its-cost.md)). Restart the server; nobody is locked out. A password with a
lower count is hashed again, at the new one, after its next right sign-in; until then it is checked at its own count, so
such an account answers faster than an unknown name does. Lowering the count changes nothing that is stored.

## Reloading the config while the server runs

The server watches `resources/config` (`CARBON_CONFIG_DIR`) and takes a changed file over about half a second after it
is saved. `CARBON_CONFIG_HOT_RELOAD=0` (or `false`) turns the watching off; `/reload` does the same work on demand, and reads the
mods again. Editing only a mod's file starts nothing: use `/reload`.

A reload takes everything or nothing. When a file cannot be taken, the server keeps what it had, goes on running and
writes one line that names the file:

```text
Config reload refused, skills.json: skills.json is malformed: ... Path: $.skills ... Manifest v3 stays.
```

Repair the file and save it again. A `null` where a value is needed, a list included, is refused like any other mistake.
At start a refused file still stops the server.

| Files | A reload |
| :--- | :--- |
| `achievements`, `chat`, `farming`, `farming_odds`, `monsters`, `npcs`, `pets`, `quests`, `spawning`, `structures`, `weather`, `worlds` | Is refused until the server is restarted. |
| `mines`, `village_buildings` | Is refused. The server and the client read the copy built into them, so an edit needs a new build. |
| `roles` | Takes the roles over and applies them to everyone signed in. A mod cannot change this file; the log says so when one tries. |
| Every other file | Takes it over. |
