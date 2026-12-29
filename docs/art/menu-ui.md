# Menu & Profile UI: Design Rules

Binding rules for the title, profile, singleplayer, server browser, and in-world auth screens ([ADR-064](../adr/ADR-064-offline-singleplayer-and-multiplayer-server-browser.md), [ADR-074](../adr/ADR-074-profile-first-skin-and-direct-world-entry.md), [ADR-075](../adr/ADR-075-direct-server-entry-and-in-world-profile-auth.md)).
Code: `desktop/Carbon.Desktop.Ui/Menu/`, `desktop/Carbon.Desktop/Scenes/`. Review: `tools/screenshots/capture.sh` (`menu_*`).

## 1. Visual Language

1. **Palette**: All colours come from `UiPalette` and `MenuPalette`, on the rules of [look.md](look.md). Text meets 4.5:1 contrast on fields/panels; focus ring meets 3:1 (`MenuPalette_TextColoursMeetWcagAaOnTheFieldAndPanelFills`).
2. **Type scale**: integer steps only. The title uses the largest (`TitleWordmark.NameScale`), headings and body text the plain size. A page heading is drawn at 1× with a face baked at its own size (`GameFontSet.Heading`) over a short line with a diamond. The game's name (`TitleWordmark`) is solid: a drop shadow, a dark ring, a lit face with a rim under it, over an ember line with a diamond. The first time the title screen shows, the name rises and fades in, and the buttons follow one after another (`TitleEntrance.StaggerSeconds`); `CARBON_MENU_MOTION=0` or Reduce Motion leaves the entrance out.
3. **Layouts**:
   - `StartScene` floats framelessly over the title scene (`Language` globe left of `Options`, the hero's face right of `Quit Game` on a square of the globe's size). The two squares name themselves under the pointer or focus, and the hero's also wears an ember bar and keeps its caption until the hero is named.
   - Browser/hub screens (`SingleplayerWorldScene`, `ServerSelectScene`, `LanguageScene`, `MenuSettingsScene`, `ModsScene`) use the full-viewport-width translucent scrim bands layout (`MenuShape.Bands`).
   - `ProfileScene` renders the hero turntable (`CharacterStagePreview`), Hero Name input (`CharacterNameRules`), and `races.json` appearance pickers ([ADR-042](../adr/ADR-042-data-driven-races-body-types-and-character-looks.md)).
   - `ServerJoinScene` renders an inline floating register/login/name-conflict dialog directly over the title scene (`MenuShape.Card`, without the title), entering immediately with zero prompts when a valid Remember-Me token matches `hero.name` in `heroes.ini`.
4. **Buttons (`desktop/Carbon.Desktop.Ui/Menu/Widgets/MenuButton.cs`)**: the styles (`MenuButtonStyle`) are primary (ember: Singleplayer, Save, Done), secondary (glass), quit (glass with red text, red under the pointer or focus) and danger (red: delete) — with the light and lip of `UiButton`. Each has the states of `MenuButtonVisualState` (normal, hovered, pressed, focused, disabled, busy), a gold focus ring that pulses, and a busy spinner. A chosen list row has an ember bar on its left.
5. **Fields & Icons (`MenuTextField`, `MenuIcons`)**: Vector-only (`GeometryBatch`, zero textures/allocations), state border + valid check, and single status/caps-lock/error line below.

## 2. Form & Navigation Behaviour

6. **Keyboard navigation**: `Tab` / `Shift+Tab` wraps in visual order; `Enter` advances or submits; `Space` activates; Escape goes back. Every button is reached from the keyboard. A list of worlds or servers is one `Tab` stop (`Up` / `Down` move in it), so the buttons under it act on the chosen row. Deleting asks once, with the focus on Cancel; a click beside its two buttons answers nothing. In the mod picker each column is one `Tab` stop: `Up` / `Down` move in it, `Left` / `Right` change column, and `Space` or `Enter` moves the pack to the other column. In a sub-page of Options, `Left` / `Right` move a volume slider. The language screen opens once before the title when no language was ever saved.
7. **Validation & Passwords**: Validate on blur or submit; clear errors live on keystroke. `CapsLockTracker` warns on focused password fields; `PasswordStrength` gives register-only guidance while server `AccountRules` remains authoritative; `FileRememberedAccountStore` stores revocable `Bytes32` tokens (never raw passwords, [ADR-037](../adr/ADR-037-login-flow-and-remember-me-tokens.md)).

On a server, the Esc menu has an **Account** page ([ADR-127](../adr/ADR-127-change-password-and-sign-out-other-devices.md)): three masked fields (current, new, new again) and two buttons, **Change password** and **Sign out other devices**; the second needs only the current password. A single player world has no such page. The typed passwords are dropped when a request is sent, when the page or the menu closes and when another window opens.

A single player world is **paused** while the Esc menu is open, and, unless **Pause when you leave the window** (a switch on the Options page) is off, while the window is left or minimised ([ADR-199](../adr/ADR-199-a-pause-that-pauses.md)). The world and the client's picture of it stand, the world's sounds stop, the music plays on more softly. No notice says so on screen. A world on a server never pauses.

**What shows the next step:**

- A list with no worlds offers one button, **Create**, in the middle of it with the focus, and only **Back** under it.
- A world's row shows that world's own land, and an emblem until the picture is drawn.
- The world form and its land map are centred as one pair; a window with no room for the map centres the form alone.
- A choice that is a colour shows every colour as a swatch beside its arrows, the chosen one ringed in ember, and a swatch is picked by a click.
- Who is signing in is a face and a line over a divider, never a box that looks like a field.
- A search field has a magnifier.

## 3. Backdrop, Motion & UI Scale

8. **Title scene (`MenuBackdrop`, `desktop/Carbon.Desktop/Menu/Backdrop/`)**: every menu has one picture behind it, a camp on a lake shore at night, complete from the first frame without a server or a generated world. Its rules:
   - **One grid.** A cell is a whole number of window pixels that follows the height (`CellGrid`) and every edge lies on it, also of the moon, the ridges and the smoke. The grid, the cell canvas, its shapes and dither, and the GPU pictures live in `desktop/Carbon.Desktop.Rendering/Cells/` (`CellGrid`, `ICellCanvas`, `CellSurfaces`); the flight between worlds uses them too.
   - **Back to front** (`TitleScene.Layers`, one class each): banded sky that is warm at dusk, stars and a shooting star, moon and clouds, snow range and darker range, two rows of pines with mist between, the lake with the moon's path, then the camp (tent, pack, sword, log, campfire, the player's hero) and the cottage (lit windows, lantern, waystone, smoke), fireflies and front grass.
   - **Catalog art** draws the figures and props, so a mod that replaces their art changes the camp. It is compiled on a worker; until then the picture shows without them.
   - **The hero stage** of the character creator draws its figure through `InterfaceArt`, on the interface's art pixel ([ADR-188](../adr/ADR-188-figures-on-the-art-pixel-grid.md)); the camp keeps its own cell grid.
   - **Calm middle.** Between `SceneLayout.CalmLeft` and `SceneLayout.CalmRight` of the width, from the title to the last button, nothing is brighter than `#2A3550`.
   - **Motion.** Layers move with the pointer, nearer ones farther (`TitleScene.Layers`); dusk turns to night over `TitleSceneClock.DuskSeconds`. `CARBON_MENU_MOTION=0` and Reduce Motion show the same picture still, Reduce Flashes holds the fire's light steady, and the Low preset keeps only the flame and the fireflies moving.
   - **Cost.** Still layers are painted once per window size into render targets; a frame allocates nothing.
9. **Server cards (`ServerSelectScene`, `TcpServerProbe`)**: Friendly name, status label, and signal bars for the latency (excellent, good, fair or weak: `ConnectionSteps`) without exposing raw IP/port/ms.
10. **Localization & UI scale (`UiScale`, `ScaledFontCache`)**: All visible strings live in `resources/localization/{en,vi}.ini`. Auto scale picks the largest step that fits the reference canvas (`UiScale.Fit`, `UiScale.CanvasWidth` by `UiScale.CanvasHeight`), for example 1× at 720p and 1.5× at 1080p, so a window never shows less than that canvas; Settings offers `UiScale.Presets`, and a choice the window cannot hold falls back. Glyphs are baked again only on scale changes.
11. **Window (`GameWindow`, `window.*` in `settings.ini`)**: Display & Interface has Window Mode (Windowed, with the default size of `WindowPreferences`; Borderless over the whole current monitor; Fullscreen), VSync and a Frame Cap (`WindowPreferences.FrameCaps`, 0 is unlimited) that counts only with VSync off. `GameAction.Fullscreen` (rebindable in Controls) or Alt+Enter (fixed) switches between Windowed and the last full mode. The mode and the windowed size are remembered, the size fitted to the monitor and at least `DisplayModeRules.MinimumWindowWidth` by `DisplayModeRules.MinimumWindowHeight`. `CARBON_WINDOW_SIZE` overrides mode and size and writes nothing back.
12. **Settings pages and files**: the menu's Options screen and the pause menu show the same pages, one class each, and a change is saved and applied at once. `settings.ini` and `heroes.ini` (hero name and look; favourites, pinned recipes and pending trainings per character) hold one full key per line, such as `audio.master_volume = 80`, without section headers. A line that cannot be used is reported with its number and costs only its own fact; the next save drops it and keeps the old file as `.bak`. A profile that cannot be written keeps its page open and says so under the name; a name asked for while joining is used all the same.
