# Finding faults in the client

## The log

The client is a window program: it opens no console. What it prints is written to `Carbon/logs/client.log` in the
user's local application data (`%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux). The run before is kept beside it as
`client.previous.log`. A log that reaches 2 MB says so and takes nothing more.

A start that fails before the first frame shows a message box on Windows that names the fault and the log folder.

`CARBON_LOG_TO_CONSOLE=1` makes the client on Windows also print to the console it was started from. It never opens one.
`script/run-client.ps1` sets it.

## In the options

| Row | Setting in `settings.ini` | Default | What it does |
| :--- | :--- | :--- | :--- |
| Show ping | `display.show_ping` | on | The round trip to the server, faint, at the top of the screen. Not shown in the player's own world. |
| Debug information | `display.show_debug` | off | A panel with frame times, the ping, the server, the hero's tile, draw calls, the graphics card, the version and the last log lines. |
| Logs | — | — | Opens the log folder. |

The ping is asked for every two seconds. An answer that takes more than three seconds counts as lost. The number shown
is the middle one of the last three; the average, worst and lost count of the debug panel cover the last minute.
