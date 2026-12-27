# ADR-068: Lunar Cycle, Gradual Twilight, Night Darkness, and Blood Moon

- **Date**: 2026-12-08
- **Status**: Accepted
- **Scope**: `contracts/` (`Carbon.Contracts.Common`, `Carbon.Contracts.Maps`, `Carbon.Contracts.Social`), `engine/` (`Carbon.Maps`, `Carbon.Creatures`, `Carbon.AI`), `server/` (`Carbon.Abstractions`, `Carbon.Application`, `Carbon.Handlers`, `Carbon.Host`), `desktop/` (`Carbon.Desktop.Abstractions`, `Carbon.Desktop.Networking`, `Carbon.Desktop.Rendering`, `Carbon.Desktop.Hud`), `resources/config/spawning.json`, `resources/localization/`

## Context

Previously:
1. The world day-night cycle ran on a 240-second (4 real-minute) period (`WorldProgression.DefaultDayLengthSeconds = 240f`) with steep twilight curves (`18.3h..21.0h`), causing dusk and night transitions to feel abrupt.
2. Nights carried a uniform moonlit blue ambient (`RGB 0.39, 0.45, 0.68`) regardless of lunar phase, and overhead monster nameplates/health bars rendered unlit at `380px` even in total darkness—removing stealth, campfires' tactical value, and night tension.
3. No lunar cycle, calendar day number, or nocturnal world events (such as a Blood Moon) existed.

## Decision

- **D1 — 8-Phase Lunar Cycle with Noon Rollover (`WorldProgression`).**
  - Define `MoonPhase : byte` (`FullMoon = 0` .. `WaxingGibbous = 7`) in `Carbon.Contracts.Maps`.
  - Compute lunar day index around `LunarDayBoundaryHour = 12f` (`12:00` noon) so an entire night (`19:00..05:00`) keeps one consistent moon phase and scheduled night event.
- **D2 — Gradual Day-Night Cadence & Temporal Visual Smoothing.**
  - Align `WorldProgression.DefaultDayLengthSeconds` to `600f` (10 real minutes per in-game day = 25s per in-game hour), matching `ViewOptions.DayLengthSeconds`.
  - Widen twilight ambient and color-grading keyframes across `15.8h..21.6h` and `03.8h..08.2h`, and smoothly damp client `Atmosphere` state across frames so neither natural clock progression nor `/time`, `/weather`, `/moon`, or `/event` snaps visually in a single frame.
- **D3 — Moon-Driven Night Darkness & Darkness-Aware Entity Overlays.**
  - Modulate deep-night ambient light, shadow lift, and radial vignette continuously by effective moon illumination (`FullMoon = 1.0` down to `NewMoon = 0.0`, further dimmed up to 65% by rain/thunder clouds).
  - Tighten the player's passive night lantern aura (`LanternRadius = 96f`, `LanternIntensity = 0.32f`) so campfires, furnaces, glowing crystals, and lit buildings matter tactically. (amended by prompt 184) The shipped aura is `LanternRadius = 110f`, `LanternIntensity = 0.40f`.
  - In `WorldEntityOverlayRenderer`, shrink passive monster nameplate/HP-bar visibility radius smoothly from `380px` down to `135px` as night darkness peaks, while revealing monsters that are actively attacking, injured, or inside a dynamic `PointLight` pool.
- **D4 — Blood Moon Event (`NightEventKind.BloodMoon`, Overworld only).**
  - Add `NightEventKind` (`None`, `BloodMoon`) and `NightEventPhase` (`None`, `Warning`, `Active`), driven deterministically per lunar day inside `WorldEnvironmentState` with minimum day (`MinDayNumber`), cooldown (`CooldownDays`), pity (`PityMaxDays`), and higher chance on bright moons (`FullMoon`, gibbous phases).
  - Dusk omen warning begins at `17.5h` (`Warning`), activates at `19:00` (`Active`), and ends at `05:00` dawn—buffing Overworld spawn density, nocturnal species weighting, monster stats/speed, aggro/leash radius, elite upgrade chance, kill XP, and bonus loot rolls, while respecting village/campfire/door protections.
- **D5 — Wire Protocol v23 & Admin Commands.**
  - Extend `WorldEnvironmentSync` (`0x1135`) with `[6] ActiveNightEvent`, `[7] NightEventPhase`, and `[8] MoonPhaseOverride` (`AutoMoonPhase = 0`; `1..8` encode `MoonPhase + 1`), and bump `WireProtocol.Version` to `23` (ADR-039).
  - Add `/moon [query|<phase>|auto]` and `/event <bloodmoon|clear>` slash commands plus `CommandFeedbackCode` entries (`77..79`).

## Consequences

- Every night feels atmospherically distinct depending on moon phase and weather, while keeping twilight gradual and gameplay readable.
- Blood Moons create an exciting Overworld risk-reward loop announced ahead of dusk, visible on the HUD clock, event banner, crimson lighting, and server-authoritative combat rewards.

## Amendments

- 2026-12-27: under the ground the dark is that of [ADR-076](ADR-076-procedural-cave-entrances-and-underground-caverns.md) as amended the same day (about two and a half times as light in a cave as before, still the darkest place without night vision).
