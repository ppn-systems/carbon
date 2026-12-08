# Account Menu UI: Design Rules

Binding rules for the account menus (Start, Login, Register, Server, Character select; [ADR-037](../adr/ADR-037-login-flow-and-remember-me-tokens.md)).
Code: `desktop/Carbon.Desktop/Menu/`, `desktop/Carbon.Desktop/Scenes/`. Review: `tools/screenshots/capture.sh` (`menu_*`).

## 1. Visual Language

1. **Palette**: All colours come from `UiPalette` and `Menu/MenuPalette.cs`. Text meets 4.5:1 on fields/panels; focus ring meets 3:1 (`MenuPalette_TextColoursMeetWcagAaOnTheFieldAndPanelFills`).
2. **Type scale**: 3 integer steps — title scale 3 (with outline + drop shadow), headings/body scale 1.
3. **Panel**: Dialog screens (`LoginScene`, `RegisterScene`) use one opaque nine-slice window with centred heading over a gold diamond divider and bottom status line; browser/hub screens (`SingleplayerWorldScene`, `ServerSelectScene`, `LanguageScene`, `MenuSettingsScene`; [ADR-064](../adr/ADR-064-offline-singleplayer-and-multiplayer-server-browser.md)) use the full-viewport-width 3-band translucent scrim layout (`UseFullWidthBandLayout`), while `StartScene` floats framelessly over the live backdrop.
4. **Buttons (`Menu/MenuButton.cs`)**: 6 states (`normal`, `hovered`, `pressed`, `focused`, `disabled`, `busy`). Hover 120ms, press 60ms (1px down), focus draws ring + hover tint, busy shows 8-dot spinner and ignores clicks.
5. **Focus ring**: 2px gold outline 4px outside control (`MenuButton.DrawFocusRing`) with ±15% alpha pulse.
6. **Fields (`Menu/MenuTextField.cs`)**: Label above field, left vector icon, rule placeholder, state border (subtle/hover/gold/red) + green valid check, 1 error/caps-lock/hint line below.
7. **Icons**: Vector only (`Menu/MenuIcons.cs`, `GeometryBatch`), zero textures/allocations.

## 2. Form Behaviour

8. **Tab order**: Follows visual order and wraps (`Shift+Tab` reverses).
9. **Enter / Space / Esc**: Enter advances to next empty field or submits; Space activates focused control; Esc goes back.
10. **Validation timing**: Validate on blur or submit (never flag empty fields before submit); clear shown errors live on keystroke; confirm field compares live; failed submit focuses first error.
11. **Caps Lock**: `CapsLockTracker` infers state from case/Shift + Caps Lock key; warns only on focused password fields.
12. **Show password**: Toggles rendering only; clears and re-hides on sign-in; Register toggles both password fields.
13. **Password strength (`Menu/PasswordStrength.cs`)**: Register-only advice (6–7 weak, 8–11 fair, 12–15 good, 16+ strong; +1 step for 3+ char kinds; repeated/run/username = weak). Server `AccountRules` decides.
14. **Remember me**: Opt-in revocable token (`MenuFlow.RememberAsync` takes no password).

## 3. Backdrop, Screens & Motion

15. **Backdrop (`Menu/MenuBackdrop.cs`)**: Slow 6-minute ellipse pan (<16 px/s) over a scenic spawn spot built with `IGameConfigSource.TryCreateWorldGenerator`, dimmed with 3-min dusk/night tint + fireflies. Falls back to parallax night sky before first sync. Owned by `MenuFlow`; zero steady-state allocations; `CARBON_MENU_MOTION=0` freezes it.
16. **Transitions (`Menu/MenuTransition.cs`)**: Menu-to-menu panels slide up 14px over 220ms cubic ease-out (world/title stay still; `MenuScene.TitleTop` fixed); world transitions keep 150ms fade. Input never blocked.
17. **Server cards (`ServerSelectScene.cs`, `Menu/ServerStatus.cs`)**: Friendly name, status word, 4 signal bars (`<60ms` excellent, `<120ms` good, `<250ms` fair, else weak). Never shows IP/port/ms. Checked once per visit via `TcpServerProbe` (2s timeout).
18. **Character creator (`CharacterSelectScene.cs`, `CharacterTurntable.cs`)**: 920×580 panel (selector rows + Randomize | turntable | name + Create + fresh-start note). Turntable rotates 90° via buttons/Q/E or every 2.5s idle (6s pause after manual turn). `MenuPicker` / `MenuToggle` for race, body, and `races.json` options (ADR-042). Character name validates `AccountRules.CharacterNameError` (2–20 lowercase ASCII `a-z` and `0-9`).

## 4. Localization & UI Scale

19. **Localization**: All visible strings live in `[login]` / `[character_creator]` in `resources/localization/{en,vi}.ini`.
20. **Visual QA**: Review `menu_*` in `en` and `vi` at 1280×720 and 1920×1080 (`CARBON_UI_PREVIEW=form-feedback`).
21. **UI scale (`UiScale.cs`, `UiScaleState`)**: Designed for 1280×720 canvas; Auto picks largest fit among `1, 1.25, 1.5, 2` (720p→1×, 1080p→1.5×, 1440p→2×), persisted in `settings.ini`. Font re-bakes from TrueType at `20·scale` px only when scale changes (`ScaledFontCache`); `NineSliceUiSkin.PixelScale` snaps corners to `floor(scale)`. Menus and HUD share one scale; world text stays 1×.

## 5. Known Gaps

- Minimum password length remains 6 (`AccountRules.MinPassword`); raising to 15 requires an ADR.
- Gamepad navigation onto the shared focus order is future work.
