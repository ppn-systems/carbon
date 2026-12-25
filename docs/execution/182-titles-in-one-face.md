# 182 — Vietnamese titles in one typeface: a display face that knows every letter

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `resources/fonts/**`
> - `resources/localization/locales.ini`
> - `desktop/Carbon.Desktop.Abstractions/Localization/LocaleInfo.cs`
> - `desktop/Carbon.Desktop.Abstractions/Localization/LocaleManifest.cs`
> - `desktop/Carbon.Desktop.Ui/Fonts/**`
> - `docs/adr/ADR-023-client-localization-and-vietnamese-font.md`
> - `docs/art/**`
> - `docs/screenshots/titles-in-one-face/**`
> - `tests/architecture/Carbon.Architecture.Tests/LocalizationTests.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**`

## Context

In Vietnamese every title drawn in the display face is a mix of two typefaces. Cinzel Bold knows 50 of the 146 Vietnamese letters; the other 96 come from Inter, so "Bạn đã tử trận" shows serif capitals with sans-serif ạ, ử and ậ between them, and Cinzel's own Đ carries its bar above the letter instead of through it. The arcane face (Uncial Antiqua, 92 letters missing) does the same to the name of every rare item in the tooltip. The death screen, the realm breakthrough banner, boss names, quest items and the world map's place name all show it. English is fine. The guard `LocalizationTests.FontStacks_CoverEveryCharacterOfTheirLocale` looks only at the body stack, and only at the stack as a whole, so it cannot see it.

Found by looking at captures and by reading the code of master and of the open branches. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

Notes on the paths:

- `resources/fonts/**`: the new face and its licence; delete a face no language uses any more
- `tests/desktop/Carbon.Desktop.Tests/**`: new tests of this prompt

## The look

Ten rules every prompt of this round follows. They stand in `docs/art/look.md` as well.

NAME: "Warm lantern, night glass". A crisp pixel world under one upper-left light; calm dark glass with one ember accent over it. It extends `docs/art/hud-ui.md` (night glass) and keeps ADR-051 (pixel grid) and ADR-068 (night darkness).

1. TWO LAYERS, NEVER MIXED. World = square art pixels on one grid (one art pixel = GeometryBatch.MinLineThickness, about 1.5 world units at 900p): figures, items, plants, tiles, shadows on the ground, hit effects. Smooth = panels, text, light map, fog, vignette. No smooth circle or thin vector line on a figure or on the ground; build it from cells, or from an ellipse with a hard edge.
2. LIGHT COMES FROM THE UPPER LEFT. Highlight on top and left, shade on bottom and right, also when a figure is mirrored. The ground shadow is blue-violet #121628, never pure black.
3. SHADE BY HUE. Light bands turn to warm yellow, dark bands to blue-violet. Every material has at most 3 values plus outline.
4. OUTLINE. Figures, items and props have a one-pixel near-black outline (#0F172A or #141824). Rarity, forge and element colour never replace it; they sit outside it or in the highlights.
5. PALETTE. UI: glass #0B0F18, hairline white alpha 30, ember #D67A3E (the action or the active thing), text #ECF0F5, muted #98A3B4, brass #E0CA98, good #60A880, warning #BE9C62, bad #BC4C52. World: saturated focus (fire #FF9A3C, waystone #6FC8FF) on calm ground. Rarity: #5CB868, #4C92E6, #B068E2, #EEA034.
6. SILHOUETTE FIRST. Species, armour piece, icon and skill are told apart in solid black at game size. Colour alone never carries meaning.
7. EMPTY SPACE IS CALM, DETAIL COMES IN CLUSTERS. No evenly scattered marks: groups with bare ground between them. One focal point per screen; the HUD never outshines it.
8. MOTION HAS WEIGHT. Anticipate, strike, settle. UI enters in 160-220 ms (ease-out-back, s = 1.4) and leaves in 110-150 ms (ease-in). Positions snap to whole pixels. ReduceMotion stops slides, scaling, bounce and kicks and leaves fades; nature's sway of up to 2 art pixels stays. ReduceFlashes scales white flashes to 35 % and turns pulses into a steady state.
9. SHAPE OF THE UI. One plate, one text scale set (UiMetrics), 8 px grid, right edges at vw-16. Meaning is a 3 px bar on the left or under a cell, never a coloured full outline. No ornament.
10. BUDGET AND WORKING ALONE. Zero allocations per frame, no new full-screen pass, no new draw call per frame, at most +0.3 ms CPU p50 per prompt on the reference scene (CARBON_FRAME_STATS=360, before and after); Low draws static shapes only. Only cosmetic, no wire change. Edit only your own paths; scenarios.txt, the localization files, catalog.cvg.json and docs/art get only your own appended lines. WorldSceneRenderer.cs belongs to prompt 146; others may change only the one call line their prompt names. Start from a master that already holds the branches your prompt names. English and Vietnamese at 1280x720 must fit.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the pull request.

- The face is Playfair Display SC Bold (SIL Open Font License 1.1): small capitals like Cinzel, every Vietnamese letter drawn by its own designer, 196,632 bytes. Take the file from the npm package `@expo-google-fonts/playfair-display-sc` version 0.4.1 (`npm pack` in the scratch folder, file `package/700Bold/PlayfairDisplaySC_700Bold.ttf`, licence `package/LICENSE_FONT`); npm is only the way to the file and becomes no dependency of the repository. Commit it unchanged as `resources/fonts/playfair_display_sc_bold.ttf` with `resources/fonts/OFL-PlayfairDisplaySC.txt`, as the other faces have theirs.
- In `locales.ini` Vietnamese takes it for `fonts.display` and `fonts.arcane`; Inter SemiBold stays behind it only for signs that are no letters. Choose the pixel size so that capitals stand as high as Cinzel's at 16 px: measure the cap heights of both files, do not guess. English keeps Cinzel and Uncial Antiqua.
- The word CARBON is the brand and looks the same in every language. The wordmark's face (`GameFontSet.DisplayTitle`) therefore leaves the languages: one `wordmark` entry in the `[general]` section of `locales.ini` (Cinzel Bold), read once, baked as now for ASCII at three times the size. No language can override it and there is no fallback to the display stack.
- When two roles of a language name the same stack, they share one baked font instead of two equal atlases. Today only equality with the body stack is noticed; make the comparison one rule over all roles.
- A guard for the future: for every language and each of the roles display, arcane and numeric, every LETTER that language's own .ini file uses in any value is in the FIRST face of the stack. Digits, punctuation and symbols may come from the second. The message names the language, the role, the face and the missing letters. The check must fail today for Vietnamese with Cinzel and with Uncial Antiqua: run it before you change `locales.ini` and put the output into the pull request.
- Stacked marks need room. Ế, Ộ, Ẩ and Ỹ are taller than Latin capitals: no title, banner, tooltip name or boss name may lose the top of a mark or touch its frame. Look at each of them; where a line is too tight, correct the baseline in the caller by at most 2 px and list the caller.
- ADR-023 is accepted: add one dated line under D5 that names the rule (titles of a language come from one face) and the wordmark entry. No other text of it changes.

## Tasks

1. Take the captures named below before you change anything.
2. Build the decisions in an order that keeps each commit green; the old copy goes in the commit that replaces it.
3. Take the captures again from the same scenarios at High and Low, and film strips for every motion, look at them with the Read tool and improve until they are beautiful, not only correct. Put pairs that show the result under `docs/screenshots/titles-in-one-face/` as JPEG, at most 12 files and 200 KB each, and link them in the pull request.
4. Update the documents that describe the changed look, and both languages for each new text.

Captures:

- Vietnamese and English, 1280x720 and 1920x1080: death_screen, levelup_banner, rift_boss (boss name), the tooltip of a rare item and of a quest item, worldmap_open, the title screen (the wordmark must be the same picture in both languages: compare the crops pixel by pixel).

Tests:

- The guard above, with a small example that shows it finds a missing letter.
- The wordmark face is the same for every language of the manifest, and a language section that names one is refused with a message.
- Equal stacks give the same font instance; different ones do not; disposing the set frees each once (the existing test covers part of it).
- A manifest without the wordmark entry is refused with a message that says what is missing.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): one effect, one class, named after what it shows. A class that only answers when and how strong (a pure function of time, seed and state) is apart from the one that draws. Split a large type into types with names of their own, not into more partial files.
- A rule or number stands in one place. No forwarding member, no fallback and no setting for an older version.
- The server decides outcomes and timing. Draw from what the client already receives: no wire, server or balance change, and nothing on the screen that tells more than the server sent.
- No allocation per frame, no new package, no new project, no picture painted by hand, no new full-screen pass.
- `ReduceMotion` and `ReduceFlashes` are respected as docs/art/look.md rule 8 says. The Low preset draws static shapes only and costs no more than before.
- Decoration that needs chance takes it from a hash of place and time, never from the public world seed as gameplay uses it.
- Zero warnings and no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test above exists and fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows how many lines of private copies went and which private copies stay, with the reason.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the pull request.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Any other typeface, text size or colour; the body and the numeric face.
- The layout of the windows and frames that draw the titles: prompts 139, 140, 158 and 175 to 178 own them.
