# 297 — A picture tool, in parts

> **Type:** refactor
> **Scope:** tools
> **Depends on:** 223 part 2, 257, 263, 276, 284 (they edit the same files); also 166 part 2, 265, 285, 293, 294 and 295 if they are still open
> **ADR:** none (ADR-111 applies)
> **Declared paths:**
> - `tools/screenshots/**`
> - `tests/desktop/Carbon.Desktop.Tests/Capture*`
> - `desktop/Carbon.Desktop.Abstractions/Configuration/DesktopOptions.cs` (`OpenPanel` only)

## Context

`tools/screenshots/Carbon.ScreenshotTool` takes two kinds of picture: offline sheets (`--showcase`) and scenarios of the real client (`capture.sh`). Four files carry most of the knots:

- `ArtShowcaseRunner` (798 lines) opens the window, loads and checks the art, calls about twenty sheets in one method, and draws several itself (monster bands, water creatures, item catalogue, attack phases, day and night, gear). Other sheets borrow its boss ids. The same white is written out in thirteen files, the same gold in eight.
- **A sheet's background can depend on the sheet before it**: `GraphicsDevice` keeps the clear colour. The round 4 monster page sets none and gets the one the water creatures page left; the item cells and the held-gear frames get the one of the gear icons.
- `AnimationStateFilmstrip` (522) is eight pages with one grid between them, and also calls `PropFallFilmstrip`.
- `ScreenshotAids` (568) is a chain of `if`s over `CARBON_UI_PREVIEW` with a flag or counter per preview, plus the pinned mouse and the opened panel. The names stand again in `UiPreviews`; `SampleStatePreview` and `HudSayingPreview` are two more homes for the same duty.
- `DesktopCaptureSession.WorldCaptureAdapter` holds about ten drivers in hand-kept chains: update, steer, "is the capture waiting" and "what failed". Some words are read from the environment there and in the drivers, the rest through `DesktopOptions`.
- `CARBON_OPEN_PANEL=character` and `CARBON_CAPTURE_MODAL=character` open the same window in two ways. Only the second waits for the window to settle.

Seen in `scenarios.txt` (342 scenarios) and the code, not run:

- `tiers_hover` hovers slot 15; it is given 13 items that do not stack, so they fill slots 0..12 and the hovered slot is empty. Nothing fails.
- `spawn_dusk` starts at 19.2; night starts at 19 (`spawning.json`), so the HUD clock says Night.
- `r4mon_*` wait for `CARBON_CAPTURE_SUBJECT=monster`, which any monster satisfies, so none shows that its species is in the picture. The reef siren lives at Medium to Deep water and `r4mon_water` starts wading.
- Four pairs have the same server and client words: `char_creator`/`menu_profile`, `interact_trade`/`village_temperate`, `interact_door`/`village_roof_near`, `quest_first`/`spawn_day`.
- Reported as showing the wrong thing or failing, cause not known: `boat_wake_night`, `stats_panel`, `body_sword_male`.

`capture.sh` writes the client's environment twice (`run_client`, `run_companion`). `capture_test.sh`, `CaptureSceneTests`, `CaptureSubjectTests` and `WorldDebugOverridesTests` (it reads both scenario files) guard the tool.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Order

The prompts in `Depends on` merge first; start from a `master` that has them. They add scenario lines, sheets, previews and drivers, and edit `DesktopCaptureSession.cs` and `UiPreviews.cs`. Each thing they added becomes an entry here; none is dropped. If one is still open when you reach a file it changes, change that file only as far as a caller needs, and list in the pull request what is left.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a sheet is an entry.** One list, in drawing order. A sheet gets what it draws with as one value, sets its own clear colour (the one it has in effect today) and saves its own files. The runner keeps the window, the loading, the art check and the walk over the list. Each animation page is a sheet of its own over a shared grid; the prop fall is its own entry. Line-ups and colours stand once.
- **D2, a preview is an entry.** Its name or prefix, its own state, what it does in a frame, whether the capture waits and why it failed. `UiPreviews.Knows` comes from the entries, so a name cannot be listed and not drawn, or drawn and not listed. `jump`, which the client performs itself, is an entry too.
- **D3, a driver is an entry.** One list asked for update, steering, waiting and failure; a driver answers only what it has. The orders that matter today stay (equip before travel, the order of steering, the scene check before the drivers' failures) and are pinned by a test. The words only this tool reads are read in one place of the tool.
- **D4, one way to open a window.** `CARBON_OPEN_PANEL` and `DesktopOptions.OpenPanel` are deleted; its scenarios use `CARBON_CAPTURE_MODAL=character`.
- **D5, a preview that shows nothing fails.** An inventory preview on an empty slot, and an inventory, status or item-break preview whose number is missing or out of range, save no picture and say why (judged at the shot, since items and effects arrive after the world; plain `inventory` needs no number). `tiers_hover` points at a slot with an item.
- **D6, a name says what the picture shows.** `spawn_dusk` starts before 19. A species scenario waits for its species: the subject check takes monster archetype ids and steers to the nearest of them, and `r4mon_*` name theirs, with a server setup in which they can spawn; one scenario may name several species and takes the nearest. Of each pair with the same words one stays (`menu_profile`, `village_temperate`, `village_roof_near`, `spawn_day`), and a test refuses two scenarios with the same words.
- **D7, the three with no known cause**: run each, read the picture and the log (`capture.sh` deletes the log of a scenario that succeeds: give it an option that keeps it), and repair the scenario or the driver if the cause is in this tool. A cause in the game or the server is reported in the pull request, not repaired. Do not guess from the name.
- **D8, the pictures of unchanged scenarios and sheets do not change.**
- **D9, two pull requests**, one session, one branch each: the sheets (D1), then previews, drivers and scenarios (D2 to D7).

## Tasks

1. Before any change, record: run `--showcase` twice and keep the checksums; run a sample twice with `capture.sh` (menu scenes, `inventory_tooltip`, `chat_active`, `social_guild`, `status_details`, one `fish_*`, one `boat_*`, `rift_offer`) and the scenarios named in Context. Note which files are equal between the two old runs: those must stay byte equal. For the others keep the `[Subject]`, `[Focus]` and `[Scene]` lines and the pictures to compare by eye.
2. D1, one sheet or family per commit; compare the checksums after the last.
3. Tests for D2 and D3 on the old behaviour where a public seam allows (every preview name of the scenario file is known; an unreached sample names itself), then D2 and D3, each old branch deleted in the commit that replaces it.
4. D5 with its tests first, then D4, D6 and D7. One environment list in `capture.sh` for both clients. Look for branches and variables of `capture.sh` that nothing uses; delete what you prove unused.
5. `tools/screenshots/README.md`: how to add a sheet, a preview and a driver; `CARBON_CAPTURE_MODAL` stands in one row, `CARBON_OPEN_PANEL` in none.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no compatibility with a removed word.
- At most seven constructor or method parameters in what you write.
- No allocation per frame in steady state that is not there today.
- Zero warnings, no suppression, no new package or project. `frame-budgets.json` and `smoke_scenes.txt` scenes are not loosened.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a test that names a moved type, `docs/art/ui-audit.md`) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under `tools/screenshots` has more than 250 lines (`DesktopOptions` only loses a member); line-up tables may stand in files of their own.
- [ ] Adding a sheet, a preview or a driver changes its new file and one list, no `if` or `switch`.
- [ ] The files that were equal between the two old runs are equal to the new ones; every other difference is listed with its reason.
- [ ] `git grep -n "OpenPanel\|CARBON_OPEN_PANEL" -- desktop tools tests` finds nothing.
- [ ] Every scenario named in Context has a picture you looked at, before and after, or a stated cause.
- [ ] `tools/screenshots/capture.sh --self-test` and `tools/screenshots/smoke.sh` pass.
- [ ] No existing assertion got weaker. The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/screenshots/capture.sh --self-test
tools/screenshots/filmstrip.sh /tmp/sheets
tools/ci/verify.sh --merge-master
```

## Out of scope

- The fishing scenarios, `fish_wait_shore` among them (294 repairs it), and the flight (295). New sheets, new scenarios for features, new looks, the Python checks.
- Changes to the game, the server or the wire. Faults you find there: list them in the pull request, do not repair them.
