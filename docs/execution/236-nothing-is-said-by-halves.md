# 236 — Nothing is said by halves

> **Type:** fix
> **Scope:** desktop
> **Depends on:** 140, 210 (landed)
> **ADR:** none (ADR-058 already refuses a message that is too long)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Abstractions/Configuration/UiScale.cs`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/DesktopOptions.cs`
> - `desktop/Carbon.Desktop.Abstractions/Chat/**`
> - `desktop/Carbon.Desktop.Networking/Chat/ChatSession.cs`
> - `desktop/Carbon.Desktop.Hud/ToastFeedWidget.cs` and the toast types beside it
> - `desktop/Carbon.Desktop.Hud/HudColumnLayout.cs`
> - `desktop/Carbon.Desktop.Hud/Elements/**`
> - `desktop/Carbon.Desktop.Hud/Bounties/BountyTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Crafting/PinnedTrackerWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Party/PartyFrameWidget.cs`
> - `desktop/Carbon.Desktop.Hud/Chat/**`
> - `desktop/Carbon.Desktop.Rendering/Capture/**`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs` (the picture key only)
> - `desktop/Carbon.Desktop/Scenes/WorldLoadingScene.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldSceneTelemetry.cs`
> - `resources/localization/en.ini`
> - `resources/localization/vi.ini`
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/scenarios.txt`, `tools/screenshots/Carbon.ScreenshotTool/**`, `tools/screenshots/README.md`
> - `docs/art/hud-ui.md`, `docs/art/menu-ui.md`

## Context

Read in master at 2cc58615, widths worked out with the game's font at 16 px, and confirmed by a second reader. Nothing was built for this prompt. Check each statement before you act on it; where the code differs, keep the intent and say so in the pull request.

- **Notices are cut.** A toast is one line with room for 418 units; the rest is dropped with dots. In Vietnamese `net.server_busy_wait` needs 688, `net.server_busy` 617, `pets.result.not_yours` 519, `guild_war.result.busy` 487, `defence.notice.bag_locked` 455, `forge.need_station` 427; most of them are too long in English as well. These are the lines that tell a player what to do.
- **Three more texts have no width.** The name in the bounty tracker is drawn without a limit and runs over the word for "ready" (`Pharaoh Bọ Hung Mặt Trời` needs 172 of 142). `Mất kết nối` in the party frame needs 62 of 56. On the loading screen `auth.enter_busy` needs 681 of 620.
- **A chat line is cut without a word.** The input takes 256 letters, the limit of a command. `ChatSession.TrySend` cuts a message to 160 and returns `true`, so the server's refusal (ADR-058) never comes and nobody learns that half the sentence is missing.
- **The chat log slides under the reader.** `ChatLogPainter.EnsureRows` keeps the view still by the growth of the number of rows. The log holds 200 lines; when it is full, each new line drops the oldest and the number of rows stays the same.
- **F12 keeps one picture.** The key always writes `screenshots/world_capture.bmp` below the folder the game was started from. Success and failure go to the console only.
- **A small window hides buttons.** The game takes windows down to 960×540, and the automatic scale never goes below 1. The merchant is 652 units high, the lucky wheel 604, auction and mail 600, the guild vault 588; title, cross and lower buttons are then outside the screen.
- **The right column has no lower edge.** With three pinned recipes of many materials the last cards leave the screen.
- **The window title** keeps the character's name in the menus.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

1. **D1 — A notice may take two lines.** A toast whose text does not fit wraps once at a space (`HudTwoLineText`) and its plate grows; the toasts below it move down by its real height, and closing a gap still slides. The width limit, the times, the repeat count and Reduce Motion stay as they are. The repeat count is part of the last line.
2. **D2 — Every notice fits.** A test measures every text that the client tells as a notice, in both languages, with the longest arguments a player can meet, against two lines. It finds the keys by itself (from the calls that build a `HudNotice`), so a new notice is covered without editing the test. A text that is still too long is shortened, not the rule widened.
3. **D3 — Names and states have a width.** The bounty tracker draws the target's name in the room that the count or the word for "ready" leaves, and shortens it with dots. The party frame gives its state the room it needs in both languages. The loading screen wraps its message.
4. **D4 — What is typed is what is sent.** The input stops at 160 letters of message (what stands behind `/w name ` or a channel prefix counts as the message) and at 256 for any other command. From 20 letters before the limit it shows how many are left. `TrySend` no longer cuts: a text that is too long is not sent, stays in the input, and a notice says why.
5. **D5 — The reader's place in the chat log stays.** The painter adds the rows of the lines that arrived since it last looked, not the difference of the totals.
6. **D6 — Pictures are kept.** The key saves a PNG named after the local date and time (with a number when two fall into one second) in the folder `screenshots` of the player's data folder (`PlayerDataFolder`). Reading the pixels happens in the frame, encoding and writing do not. A notice names the file, or says that it could not be written. The automated capture keeps its fixed path, its BMP and its behaviour.
7. **D7 — The automatic scale goes below 1.** `UiScale.Fit` also knows 0.75 and 0.875 and picks the largest scale whose 1280×720 canvas fits; below that it stays at 0.75. The settings page still offers Auto and the four present choices, and a choice larger than the window fits falls back to the fit, as today.
8. **D8 — The right column ends above the hotbar.** The cards are laid out in today's order. A pinned recipe that does not fit shrinks to its title line; when that does not fit either, the last card that shows says how many more there are. Drawing and hit test read the same rectangles.
9. **D9 — The title of the window** is the game's name whenever no hero is in a world.

## Tasks

1. Tests first, each red on the old code: D2's measuring test; one test for each of D1, D3 to D9 (for D6 through a folder of the test, two pictures in the same second, and a folder that cannot be written).
2. The changes above, each in the class whose job it is. `ToastFeedWidget` already holds state, layout and drawing: split it if it grows (what a toast is and when it goes; where it lies; how it is drawn).
3. Captures: a scenario with a long notice in Vietnamese, the bounty tracker with a finished contract of the longest name, a merchant window at 960×540, and the chat input near its limit. Take them in both languages, look at them with the Read tool, and improve until they look right.
4. The rules in `docs/art/hud-ui.md` (notices, column) and `docs/art/menu-ui.md` (scale).

## Constraints

- Domain-driven design, SOLID, one responsibility per class (ADR-111). No partial file as a split.
- Nothing allocates per frame in steady state; texts are measured again only when text, width, font or language changes.
- No wire change, no change on the server, no compatibility with old settings.
- Beside this prompt may run 175 to 178 (windows), 235 (keys and clicks in `WorldGameplayScene`), 217 (fishing view) and 232 (chat notice of a second sign-in): keep your edits in shared files small.
- `scenarios.txt`: put new lines beside their kind, never at the end of the file; names have at most 18 letters.
- Stay strictly inside `Declared paths`. A small edit outside that a rename or a guard demands is named in the pull request; anything larger is a blocker issue.
- While you work, every pushed commit ends its subject with `[skip ci]`; only the last one has none.

## Definition of done

- Every fault above has a test that is red on the old code, listed in the pull request with its fix.
- Captures before and after in Vietnamese for D1, D3, D7 and D8.
- `CARBON_FRAME_STATS=600` shows no new bytes per frame in the smoke scenes.
- The full gate is green after merging `origin/master`.

## Verification

```bash
dotnet test tests/desktop/Carbon.Desktop.Tests -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/capture.sh artifacts/shots '<your scenarios>' && tools/screenshots/capture.sh --lang vi artifacts/shots-vi '<your scenarios>'
tools/ci/verify.sh --merge-master
```

## Out of scope

- The heights of the windows themselves and their contents (prompts 175 to 178).
- Clicks and keys (prompt 235).
- Longer messages than ADR-058 allows.
