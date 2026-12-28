# ADR-199: A pause that pauses

- **Date**: 2026-12-28
- **Status**: Accepted (by delegation of the owner, prompt 371)
- **Scope**: `contracts/Carbon.Contracts.Common/Sidecar/`, `server/Carbon.Host/`, `desktop/`, `graphics/Carbon.Graphics.Windowing/`
- **Amends**: [ADR-064](ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), which deferred the pause
- **Amended by**: [ADR-203](ADR-203-friends-on-the-same-network.md), which pauses no world that others may join

## Context

In a singleplayer world the menu on `GameAction.Menu` stopped nothing: monsters killed the hero, hunger fell, meat spoiled and a rift's clock ran, and the same while the window stood behind another. The world is a process of its own that takes lines on `stdin`. Its clocks count ticks, and the same tick answers requests and sends every push.

## Decision

- **D1 — The line.** `PAUSE 1` and `PAUSE 0` on the control channel (`SidecarControlCommand`). No packet, so the wire does not change.
- **D2 — The host.** The tick timer goes on and the step is skipped (`WorldPause`). Before the first skipped period the world steps twice more (`WorldPause.SettleSteps`), which answers what was asked before the pause, and the second of these steps saves the world once. Leaving, closing the application and the end of the parent process save and end a paused world as a running one.
- **D3 — When.** In a singleplayer world, while the menu is open and shown, and while the window has no focus or is minimised. The second is the player's setting "pause when away", on by default, a switch on the Options page. The client works the wish out from the state each frame and sends it when it changes, and again after a send that failed (`PauseWish`).
- **D4 — What goes on.** What follows real time is not frozen, as it also goes on while the game is closed: crops, the weather schedule, skill training, the traders' stock, the refill of mines, the world boss's timetable and the daily reset of bounties. Everything counted in ticks stands: monsters, hunger, spoiling, effects, furnaces, regrowth, the day, a rift's or tower's run.
- **D5 — The picture stands.** While it has asked for the pause the client does not step its session or its world clocks: figures, weather, water, particles and countdowns stand, and the menu moves. Countdowns that the client draws from its own clock for something that counts ticks on the server read a clock that stands too (`PausableClock`). World and step sounds stop and music plays on, more softly. No notice is drawn over the screen: the owner asked for none, which replaces the prompt's "Đã tạm dừng". The connection needs nothing: TCP keeps its keep-alive, and the datagram session stays up past its idle time (`DatagramEngineOptions.IdleTimeoutMs`), which a test with the real host process holds with a short one.
- **D6 — The menu's own requests.** Leaving a run closes the menu, so it is answered at once after the pause. The game mode and cheats are lines on the control channel and take effect at once; what the world sends about them arrives when it goes on, and until then the menu shows the mode that was asked for, which the client only offers when the world will take it.
- **D7 — Alone only.** The host does not pause while the worlds hold a second player.
- **D8 — Tools.** Captures, automation and smoke scenes never pause.

## Alternatives considered

- **A packet.** Rejected: only the launcher of a local world may stop it, and the control channel already is that and nothing else can reach it.
- **Stopping the timer, or suspending the process.** Rejected: nothing would be answered or saved, and ending the process would have to wake it first.
- **Stopping the clocks of the game one by one.** Rejected: all of them count ticks, so skipping the step stops them with nothing to shift back.

## Consequences

- A request sent during the pause is answered only when the world goes on, so the client sends none by itself while paused.
- A feature that follows real time on the server goes on during the pause; a new one that should stand counts ticks.
- Opening a world to the local network relies on D7, and ADR-203 D8 adds that an open world does not pause either.
