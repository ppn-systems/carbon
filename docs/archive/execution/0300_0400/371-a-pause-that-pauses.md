# 371 — A pause that pauses

> **Type:** `feat`
> **Scope:** the tick of a singleplayer world, its control channel, the pause menu
> **Depends on:** nothing
> **ADR:** 199, which takes up what ADR-064 deferred
> **Declared paths:** `contracts/Carbon.Contracts.Common/Sidecar/`, `server/Carbon.Host/`, `server/Carbon.Abstractions/World/`, `server/Carbon.Application/World/`, `desktop/`, `graphics/Carbon.Graphics.Windowing/`, `resources/localization/`, `tests/`, `docs/`, `tools/screenshots/`

## Context

In a singleplayer world the menu on Esc stops nothing: monsters kill the hero, hunger falls, meat spoils, the rift's clock runs. The same while the window is behind another. The host is a process of its own and takes lines on `stdin` (`SidecarControlCommand`, `SingleplayerControlChannel`): `CHEATS`, `GAMEMODE`.

What the code says:

- `WorldTickRunner` calls `StepFixedTick` from one timer. The clocks of the rift's run, the tower, needs, spoiling, effects, furnaces, regrowth and the day all count ticks. **They stop with the tick and must not be shifted.**
- The same call answers requests and sends every push. Without it nothing is answered, and a request fails after 5 seconds.
- The regular save counts ticks too, so a paused world would never save.
- Crops, weather, training, traders, the refill of mines and the world boss's timetable follow real time, as they do while the game is closed.
- The menu is `HudOverlayRenderer.SettingsWindow`; `WorldGameplayScene.Update` treats it as open only when the HUD is visible. Focus reaches only the sound today (`DesktopApplication`).

## Decisions

- **D1, the line.** `PAUSE 1` and `PAUSE 0` on the control channel. No packet.
- **D2, the host.** While paused the loop goes on and skips the step. The pause begins only after a step has answered what was already asked, then the world is saved once. Leaving, closing the application and the end of the parent process save and end a paused world exactly as a running one.
- **D3, when.** In a singleplayer world, while the menu is open by the scene's own condition, and while the window has no focus or is minimised. The second is a setting, "Tạm dừng khi rời cửa sổ", on by default. The wish is worked out from the state each frame and sent when it changes, and again when a send failed; not from clicks.
- **D4, what goes on.** What follows real time is not frozen: the same happens when the game is closed. The ADR lists it.
- **D5, the picture stands.** Figures, weather, water, particles and countdowns on the client stand still; the menu itself moves. World and step sounds stop, music plays on more softly. The menu says "Đã tạm dừng". Nothing jumps when it goes on: no figure slides, no key pressed before the pause is still held, no countdown is wrong.
- **D6, the menu's own requests.** Leaving a rift, changing the mode or the cheats from the menu works as today. What needs an answer from the world is answered at the latest when the menu closes, and the menu never shows a state the world refused.
- **D7, alone only.** The host refuses to pause when another player is in the world. Prompt 375 opens a world to the local network and relies on it.
- **D8, tools.** Captures, automation and smoke scenes behave as before.

## Tasks

1. Write the ADR, then the host side with tests, then the client.
2. Check that the connection survives a long pause: TCP keep-alive, the datagram idle time of 60 seconds, the ping line.
3. Bring the documents that say the world runs on in the menu to what is true.

## Definition of done

- [ ] A test pauses a running world: tick, hunger, a rift's deadline and a monster next to the player do not move; after `PAUSE 0` they go on from there.
- [ ] A test holds that a request sent just before the pause is answered.
- [ ] A test holds that a paused world saves on entering the pause and on `stdin` end.
- [ ] A test with the real host process: paused for longer than the datagram idle time (shorten the time for the test, do not wait it out), then a move is answered.
- [ ] Desktop tests: menu open and closed, hidden HUD, focus lost and back, setting off, multiplayer never sends it, the next world does not start paused.
- [ ] Captures of the paused menu in both languages.

## Verification

```bash
tools/ci/verify.sh --merge-master
```

## Out of scope

Freezing what follows real time, pausing with several players, a pause on servers.
