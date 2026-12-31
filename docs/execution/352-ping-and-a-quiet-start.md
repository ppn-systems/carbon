# 352 — Ping and a quiet start

> **Type:** feat
> **Scope:** desktop
> **Depends on:** nothing. 340 (the actors of the scene) and 351 (the rift window) are at work; both keep out of these paths, except `scenarios.txt` and the two language files.
> **ADR:** none: no new dependency, layer edge, packet or store
> **Declared paths:**
> - `desktop/Carbon.Desktop/Carbon.Desktop.csproj`, `desktop/Carbon.Desktop/{Program,DesktopApplication}.cs`, `desktop/Carbon.Desktop/Diagnostics/**`
> - `desktop/Carbon.Desktop.Abstractions/{Session,Connection}/**`, `desktop/Carbon.Desktop.Abstractions/Configuration/Settings/DisplaySettings.cs`, `desktop/Carbon.Desktop.Abstractions/Diagnostics/**` (new)
> - `desktop/Carbon.Desktop.Networking/{Connection,Session}/**`
> - `desktop/Carbon.Desktop.Hud/{Elements,Settings,Diagnostics}/**` and the lines that register an element
> - `desktop/Carbon.Desktop.Ui/Menu/Server/**` (only to share the steps of the quality of a connection)
> - Caller edits only: `desktop/Carbon.Desktop/Scenes/**`, `desktop/Carbon.Desktop/Menu/**`
> - `resources/localization/{en,vi}.ini`, `.github/workflows/release.yml` (the check of D1 only), `script/run-client.ps1`
> - `tests/desktop/**`, `tests/architecture/Carbon.Architecture.Tests/**` (names in lists), `tools/screenshots/**`
> - `docs/technical/**` (where the client's options and files are described), `docs/screenshots/352-ping-and-a-quiet-start/**`

## Context

The owner plays the client on Windows and says two things: there is no place in the game that shows the ping to the server, and starting the game opens a terminal window beside it. They want the terminal gone from a release, and debug information in the game itself, off by default and shown when switched on.

- `Carbon.Desktop.csproj` has `OutputType` `Exe`, so Windows gives the process a console window. The world a player hosts themselves is started by `LocalHostLaunchOptions` with `CreateNoWindow` and redirected streams; it opens none.
- About thirty places write with `Console.WriteLine` or `Console.Error` (`[Auth]`, `[Servers]`, `[Worlds]`, `[ModAssets]`, `[Screenshot]`, ...). In a program without a console those lines go nowhere: today they are the only trace of a fault.
- The server list shows bars and a word for the quality of a connection (`ServerStatus`, steps at 60, 120 and 250 ms), measured by `TcpServerProbe` before joining. In the world nothing shows it. `TcpLink` has the package ping every 2 s to notice a dead link; the package throws the measured time away. `ITransportSession.PingAsync` of the SDK gives a round trip in milliseconds; each ping has its own number, so two may run side by side.
- `FrameStatsSampler` measures frames for the tools. `WorldSceneRenderer.ShowDebugOverlay` draws solid tiles on a key; it is something else and stays.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, no terminal.** The client is a window program on Windows (`WinExe`), in every configuration and in both publish modes, so that what is tested is what is shipped. On Linux and macOS nothing changes. `release.yml` checks in its verify step, for `win-*`, that `Carbon.exe` has the subsystem "Windows GUI" (2 in the PE header), and fails otherwise. `host/Carbon.Host.exe` stays a console program.
- **D2, what was printed is kept.** One place at the start of the program puts a writer over `Console.Out` and `Console.Error` that hands every line to (a) the streams there were, so tools, CI and a Linux terminal see what they see today, (b) a log file in the player's folder, `logs/client.log`, (c) a ring of the last 200 lines for D4. The lines at the callers stay as they are. The file holds one session; the one before is kept as `client.previous.log`; at 2 MB it says so once and stops growing. Lines carry the time from the injected clock. A folder that cannot be written costs the file, never the start. No password, token or key may ever stand in a line: look through what is written today and say so in the pull request.
- **D3, a start that fails says so.** With no console, an exception before the first frame (no OpenGL 3.3, a missing file) would end the game without a word. On Windows it shows the system's message box, in the player's language: one sentence on what failed and where the log is. Everywhere it stands in the log and in the exit code, as today. An exception in the running game is logged with its stack before the process ends.
- **D4, the debug panel.** A switch "Thông tin gỡ lỗi" / "Debug information" in the display options, **off by default**, kept in `settings.ini` as `display.show_debug`. On, a quiet panel lies in the world and in the menus: frames a second with the worst frame time of the last second, ping now / average / worst of the last minute and how many pings were lost, the server's address (or "own world"), the hero's tile and biome, draw calls and vertices, the graphics card and the quality in use, the version of the game, and the last eight lines of the ring, errors in the warning colour, cut to one line each. Its place covers no other part of the HUD at 1280x720 and it takes no clicks. A button in the panel's options row opens the folder of the logs, the way `PackFolder` opens the folder of the mods.
- **D5, the ping.** A small line in the column at the right, by the clock or the minimap: four bars and `42 ms`, in the colour of its step. A switch "Hiện ping" / "Show ping" (`display.show_ping`), **on by default**; in the player's own world it does not show. The steps and their colours are those of the server list and stand once. The game menu (Esc) shows the same line whatever the switch says. Colour is never the only sign: bars and number say the same.
- **D6, how it is measured.** One class in `Networking` asks every 2 s while the link is up, one ping at a time, and gives a value: last, average and worst of the last 60 s, lost. A ping that takes longer than 3 s is lost. It decides nothing about the link: that stays with the package's own keep-alive. While the link is broken or being rebuilt it shows "—", never the old number. The number shown is the median of the last three, so it does not jump. `IConnectionStatus` (or a view beside it) hands the value to the HUD; the HUD knows no transport.
- **D7, for those who run it from a terminal.** `script/run-client.ps1` still shows the lines: with `CARBON_LOG_TO_CONSOLE=1` the client on Windows joins the console it was started from (`AttachConsole`, never a new one), and the script sets it. If that cannot be done simply, the script follows the log file instead.

## Tasks

1. Tests, red first where they name a fault:
   - `The_client_is_a_window_program` (reads the project), and publish `-r win-x64` without AOT on this machine once and read the subsystem of the file by hand; give the result in the pull request.
   - The log: lines arrive in the old stream, the file and the ring; from many threads no line is torn or lost; the file of the session before is kept; the size ends; a folder that cannot be written; the ring gives the last 200.
   - The measure on a manual clock: median, average, worst, a lost ping, a rebuilt link, nothing asked while the link is down, never two at once.
   - The panel and the line: default states, both switches read and written in `settings.ini`, own world, steps at their borders, both languages fit, no allocation in a steady frame (`AllocationProbe`). Text is made again only when its value changes, the panel at most four times a second.
   - A failed start gives the sentence and the exit code (the box behind a seam).
2. D1 with D2 and D3 in one commit series, then D6, D5, D4, D7.
3. Pictures at 1280x720, Vietnamese client, `GRAPHICS_QUALITY=high`, looked at in full size: the ping by the clock (good, poor, none), the debug panel in the world and in the menu, the options page with the new rows, the game menu. A captured value comes from the scenario, not from the machine.
4. Say in the documentation of the client where the log is, what the two switches do and what `CARBON_LOG_TO_CONSOLE` is.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): measuring, keeping, showing and writing are different classes; at most seven constructor parameters; a partial file is not a split. No compatibility with older versions.
- `Console` is the one place that is replaced; no logging package, no new dependency, no second way of logging beside it.
- Native calls through `LibraryImport`, only on Windows, and only the box and the attach; Native AOT stays free of warnings.
- 0 bytes per frame in steady state; the capture scenes keep their budgets with the ping line on. A captured scene without a server shows no ping line, so that no picture of another prompt changes.
- The page of the display options must hold the new rows at 1280x720 in both languages without a smaller type; if it does not, put them where they belong better and say so.
- Zero warnings, no suppression, no new package or project. No wire, server or engine change.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- Pictures are committed for the review and deleted in the last commit. End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] D1 to D7 are done, or the pull request says why not.
- [ ] The tests of task 1 pass, and the pull request lists which were red before.
- [ ] `Carbon.exe` of a `win-x64` publish has subsystem 2; `Carbon.Host.exe` has 3.
- [ ] The pull request shows the pictures and says plainly what was not run (nothing here runs on Windows).

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/smoke.sh /tmp/smoke
tools/ci/verify.sh --merge-master
```

## Out of scope

- A console with commands, a graph over time, sending logs anywhere, the server's own log, the keep-alive and how a lost link comes back.
- Other faults you find: list them in the pull request, do not repair them.
