# Load bots

N accounts play against a host over the real protocol for a set time: each bot signs up or in, enters the world, walks
around where it arrived, attacks once a second, says something nearby every 15 seconds, and about once a minute signs
out and back in. A bot is the client's own session code (`Carbon.Desktop.Networking`), without a window.

```bash
dotnet build tools/load-bots/Carbon.LoadBots -c Release
dotnet artifacts/bin/Carbon.LoadBots/release/Carbon.LoadBots.dll --bots 50 --seconds 300
```

| Option | Default | Meaning |
| :--- | :--- | :--- |
| `--bots` | 50 | Accounts to play with. |
| `--seconds` | 300 | Length of the run, signing in included. |
| `--warmup-seconds` | a fifth of the run, at least 60 | Left out of the tick and memory figures. |
| `--reconnect-seconds` | 60 | How often each bot signs out and back in; 0 never. |
| `--tcp-port` | none | Connect to a server that already runs. Without it the tool starts its own. |
| `--host` | `127.0.0.1` | The server's address. Anything but loopback is refused without `--allow-remote`. |
| `--allow-remote` | off | Permit another machine. Only for a server you run yourself. |
| `--shipped-rate-limits` | off | Keep the server's per-address request budget (see below). |

## What it does with the server

Without `--tcp-port` the tool starts `Carbon.Host` in a second process, on a new SQLite world in a temporary
directory and free ports, with the `CARBON_*` and `NALIX_*` variables of your shell removed. It stops it with `/stop`.
The directory, with `host.log`, is deleted after a run that passed and kept after one that failed.

A server takes 5 registrations from one address in 10 minutes, so the first 5 bots register over the protocol and the
tool creates the other accounts in its new database once the host is up. With `--tcp-port` it cannot, and only 5
bots get in.

The server also limits requests per client address, and all bots have the same one. The throw-away server therefore gets
the `[TokenBucket]` capacity and refill once per bot. With `--shipped-rate-limits` the bots share one address's budget
instead, as players behind one router do, and reconnects stall. The per-request limits on handlers (sign-in: five a
second) cannot be configured and stay shared, so the bots sign in two a second at first.

## The report

- **Tick ms**: the host's own `StepFixedTick`, from the warm-up after the first connection until the last one leaves.
  `ticks/s` below the tick rate means ticks were lost.
- **Bytes per client**: what the server's connections counted, both transports, over the whole run.
- **Server memory**: resident memory of the host process, the median of the first fifth of the measured time against
  the median of the last fifth.
- **Refusals and warnings**: warning and error notices a player would have seen, and failed sign-ins, by text.

With `--tcp-port` there is no host of the tool's own, so ticks, bytes and memory are not measured.

## Exit code

`0` passed, `2` refused to start, `1` failed: a session ended that the tool did not end, server memory grew more than
20% after warm-up, a sign-in failed, a bot never entered the world, or the host stopped or reported nothing.

The weekly and manual workflow is `.github/workflows/load-bots.yml`. It never runs on a pull request.
