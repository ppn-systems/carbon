# Menu & Profile UI: Design Rules

Binding rules for the title, profile, singleplayer, server browser, and in-world auth screens ([ADR-064](../adr/ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), [ADR-074](../adr/ADR-074-profile-first-skin-and-direct-world-entry.md), [ADR-075](../adr/ADR-075-direct-server-entry-and-in-world-profile-auth.md)).
Code: `desktop/Carbon.Desktop.Ui/Menu/`, `desktop/Carbon.Desktop/Scenes/`. Review: `tools/screenshots/capture.sh` (`menu_*`).

## 1. Visual Language

1. **Palette**: All colours come from `UiPalette` and `MenuPalette`, on the rules of [look.md](look.md). Text meets 4.5:1 contrast on fields/panels; focus ring meets 3:1 (`MenuPalette_TextColoursMeetWcagAaOnTheFieldAndPanelFills`).
2. **Type scale**: 3 integer steps — title scale 3, headings/body scale 1. The game's name (`TitleWordmark`) is solid: a drop shadow, a dark ring, a lit face with a rim under it, over an ember line with a diamond. The first time the title screen shows, the name rises 10 units and fades in, and the buttons follow 60 ms apart; `CARBON_MENU_MOTION=0` or Reduce Motion leaves the entrance out.
3. **Layouts**:
   - `StartScene` floats framelessly over the live world backdrop (`Language` globe left of `Options`, `Profile` skin icon right of `Quit Game`).
   - Browser/hub screens (`SingleplayerWorldScene`, `ServerSelectScene`, `LanguageScene`, `MenuSettingsScene`, `ModsMenuScene`) use the full-viewport-width 3-band translucent scrim layout (`UseFullWidthBandLayout`).
   - `ProfileScene` renders the 4-direction hero turntable (`CharacterStagePreview`), Hero Name input (`CharacterNameRules`), and `races.json` appearance pickers ([ADR-042](../adr/ADR-042-data-driven-races-body-types-and-character-looks.md)).
   - `ServerJoinScene` renders an inline floating register/login/name-conflict dialog directly over the live world backdrop (`ShowGlobalTitle = false`), entering immediately with zero prompts when a valid Remember-Me token matches `[profile] character_name`.
4. **Buttons (`desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuButton.cs`)**: 4 styles — primary (ember: Singleplayer, Save, Done), secondary (glass), quit (glass with red text, red under the pointer or focus) and danger (red: delete) — with the light and lip of `UiButton`. 6 states (`normal`, `hovered`, `pressed`, `focused`, `disabled`, `busy`), 2 px gold focus ring (`±15%` alpha pulse), and 8-dot busy spinner. A chosen list row has an ember bar on its left.
5. **Fields & Icons (`MenuTextField`, `MenuIcons`)**: Vector-only (`GeometryBatch`, zero textures/allocations), state border + valid check, and single status/caps-lock/error line below.

## 2. Form & Navigation Behaviour

6. **Keyboard navigation**: `Tab` / `Shift+Tab` wraps in visual order; `Enter` advances or submits; `Space` activates; `Esc` goes back. Every button is reached from the keyboard. A list of worlds or servers is one `Tab` stop (`Up` / `Down` move in it), so the buttons under it act on the chosen row. Deleting asks once, with the focus on Cancel. In a sub-page of Options, `Left` / `Right` move a volume slider. The language screen opens once before the title when no language was ever saved.
7. **Validation & Passwords**: Validate on blur or submit; clear errors live on keystroke. `CapsLockTracker` warns on focused password fields; `PasswordStrength` gives register-only guidance while server `AccountRules` remains authoritative; `FileRememberedAccountStore` stores revocable `Bytes32` tokens (never raw passwords, [ADR-037](../adr/ADR-037-login-flow-and-remember-me-tokens.md)).

On a server, the Esc menu has an **Account** page ([ADR-127](../adr/ADR-127-change-password-and-sign-out-other-devices.md)): three masked fields (current, new, new again) and two buttons, **Change password** and **Sign out other devices**; the second needs only the current password. A single player world has no such page. The typed passwords are dropped when a request is sent, when the page or the menu closes and when another window opens. Capture: [Vietnamese](../screenshots/137_account_page_vi.png).

## 3. Backdrop, Motion & UI Scale

8. **Live backdrop (`MenuBackdrop`)**: Slow 6-minute ellipse pan (`<16 px/s`) over a procedural spawn spot with dusk/night tint and fireflies; zero steady-state allocations (`CARBON_MENU_MOTION=0` freezes motion).
9. **Server cards (`ServerSelectScene`, `TcpServerProbe`)**: Friendly name, status label, and 4 signal bars (`<60 ms` excellent, `<120 ms` good, `<250 ms` fair, else weak) without exposing raw IP/port/ms.
10. **Localization & UI scale (`UiScale`, `ScaledFontCache`)**: All visible strings live in `resources/localization/{en,vi}.ini`. Auto scale picks the largest fit among `1, 1.25, 1.5, 2` against a `1280×720` reference canvas (`720p→1×`, `1080p→1.5×`, `1440p→2×`), re-baking TrueType glyphs only on scale changes.
11. **Window (`GameWindow`, `[window]` in `settings.ini`)**: Display & Interface has Window Mode (Windowed, default 1280×720; Borderless over the whole current monitor; Fullscreen), VSync and a Frame Cap (60, 120, 144 or unlimited) that counts only with VSync off. `F11` (rebindable in Controls) or `Alt+Enter` (fixed) switches between Windowed and the last full mode. The mode and the windowed size are remembered, the size fitted to the monitor and at least 960×540. `CARBON_WINDOW_SIZE` overrides mode and size and writes nothing back.
