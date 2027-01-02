# Running a server

What the person who runs a dedicated server has. Backups and restores are in [persistence.md](persistence.md#backup).

## Status

- Every 60 s one information line: players in a world, connections, memory, tick average, 99th percentile and maximum over the last minute of ticks, overruns (ticks longer than the interval, 33 ms at 30 Hz), ticks lost (dropped after a stall, beyond the five that are caught up), how late ticks start (`tick_late_p99` and `tick_late_max`), the age of the last good save, how long the last save took and what a crash now would lose: `unsaved_characters`, `unsaved_chunks` (the worlds, counted as the last line of a failed stop counts them) and `unsaved_social` (friends and guilds still to be written).
- A warning at most once a minute while more than 5 % of the last minute's ticks overran (judged only once 10 s of ticks are held, so a server that just started is not called slow), or every save has failed for 60 s.
- `/status` prints the same numbers. The owner and the console may run it (`command.status`).
- Every log line starts with the UTC time. `CARBON_LOG_LEVEL` is `Information` by default.

## Health check

The dedicated server writes the tick number into `carbon-heartbeat` in the temporary directory (`/tmp/` in the image) at most every 5 s, and only while the tick counter moves. The compose file's health check fails when the file is older than 30 s. A local world writes none.

A failed health check restarts nothing by itself: a world that is stuck is shown as unhealthy and stays stuck until the operator restarts it.

## Observability

A dedicated server enables `Nalix.Observability` ([ADR-190](../adr/ADR-190-dedicated-server-observability.md)) for live runtime snapshots and 7-day metric history (`yyyyMMdd.nxh` every 10 s under `observability-history` in Nalix's data directory). Access is gated by the 32-byte hex key in `observability.private` under Nalix's configuration directory (generated on first start when absent), which grants `OBSERVER` only and no game or `/<command>` privilege. A local world enables neither the handlers nor the history recorder.

## Stopping

| Command | Effect |
| :--- | :--- |
| `/stop` | Saves and stops at once. |
| `/stop <seconds>` | Stops after 10 to 3600 seconds. Players are told when it is set and at 600, 300, 120, 60, 30, 10 and 5 s. |
| `/stop cancel` | Calls a scheduled stop off and tells the players. |

In the last 60 s the server refuses sign-ins and registration (the client says why and keeps trying, [ADR-129](../adr/ADR-129-a-closing-server-answers-try-again.md)), entering the world, and new tower, rift, guild war, duel and base defence entries.

Under the compose file `/stop` starts the server anew, because its restart policy is `unless-stopped`; `docker compose stop carbon-host` keeps it down.

SIGTERM (`docker stop`) stops at once unless `CARBON_STOP_NOTICE_SECONDS` is set, from 1 to 15: the server then warns the players that long first (the compose file sets 5). A second SIGTERM ends the wait.

A stop then takes at most the sum of its shares ([ADR-175](../adr/ADR-175-what-a-server-keeps-and-how-it-ends.md) D3):

| Share | At most |
| :--- | ---: |
| The notice | 15 s |
| The last save ([persistence.md](persistence.md#the-last-save)) | 15 s |
| Friends and guilds still to be written | 10 s |
| World generation still running | 5 s |
| A backup that still runs | 10 s |

With the longest notice that is 55 s; the compose file's `stop_grace_period` is 60 s. A local world is waited for 45 s by the client that started it, then it is killed.

The server does not know which language a player reads, so it writes its notices in English and in Vietnamese.
