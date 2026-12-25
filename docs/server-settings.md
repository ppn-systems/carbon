# Server settings

The server writes `config/server.ini` when it first starts and reads it on every start. A `CARBON_*` variable, where
one exists, wins over the file.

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

`/stop` asks for the shutdown once its answer is sent. The shutdown saves the world, in up to four tries within 15 s,
before the process ends; a world that could not be saved gives a failing exit code. `/stop <seconds>` announces the stop
first. `/save` and `/backup` say that they have begun when they take longer than two seconds, and run to their end.

## Limits per client address

Every player of one house, cafe or mobile operator reaches the server from the same address. What one player sends is
therefore limited per connection, and the connection limits leave room for 32 players at one address.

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
  5 minutes or longer. After a restart every client connects twice (a resume the new server refuses, then a new
  connection), so 128 lets 32 players of one address come back at once.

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
([ADR-131](adr/ADR-131-a-password-that-knows-its-cost.md)). Restart the server; nobody is locked out. A password with a
lower count is hashed again, at the new one, after its next right sign-in; until then it is checked at its own count, so
such an account answers faster than an unknown name does. Lowering the count changes nothing that is stored.

## Reloading the config while the server runs

The server watches `resources/config` (`CARBON_CONFIG_DIR`) and takes a changed file over about half a second after it
is saved. `CARBON_CONFIG_HOT_RELOAD=0` turns the watching off; `/reload` does the same work on demand, and reads the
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
| `village_buildings` | Is refused. The server and the client read the copy built into them, so an edit needs a new build. |
| `roles` | Takes the roles over and applies them to everyone signed in. A mod cannot change this file; the log says so when one tries. |
| Every other file | Takes it over. |
