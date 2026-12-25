# 213 — Sound, letters and the window in parts with one job each

> **Type:** refactor
> **Scope:** `graphics`, `desktop`
> **Depends on:** 181
> **ADR:** none (follows ADR-057 and ADR-111)
> **Declared paths:**
> - `graphics/Carbon.Graphics.Audio/**`
> - `graphics/Carbon.Graphics.Fonts/TrueType/**`
> - `graphics/Carbon.Graphics.Windowing/**`
> - `desktop/Carbon.Desktop.Ui/Fonts/**`
> - `tests/graphics/Carbon.Graphics.Audio.Tests/**`
> - `tests/graphics/Carbon.Graphics.Fonts.Tests/**`
> - `tests/graphics/Carbon.Graphics.Windowing.Tests/**`
> - `tests/desktop/Carbon.Desktop.Tests/**` (the tests that rasterize a font by hand)
> - `tests/shared/**`
> - `tools/screenshots/Carbon.ScreenshotTool/ArtShowcaseRunner.cs`

## Context

Four classes of the client's base do several jobs each. Read on master 75a2d963; nothing was built for this prompt. Check each statement before you act on it. Where the code differs, keep the intent and say so in the pull request.

- `AudioEngine` (556 lines): plans and decodes the clips on worker threads, uploads eight per frame, uploads them again for a new device, starts and steers the voices, picks variants, lowers the music under a sting, runs two stream decks.
- One rule in it is wrong. A cue with `duckDb` lowers the music for the length of its clip **by the clock**. When the voice ends earlier (`Stop`, another cue takes its slot, `StopAllVoices` at a change of scene), the music stays low until the clip would have ended: the victory sting of a world one has left still holds down the music of the title. `_clipSeconds` and `_duckUntil` exist for that rule only.
- `TrueTypeGlyphRasterizer` (604 lines): reads outlines from the `glyf` table (single and compound), flattens the curves, and computes the coverage of each pixel.
- `TrueTypeFontLoader` has four entries that only tests call (`Rasterize`, `RasterizeAscii`, `RasterizeAtScale`, `CreateFont`), and eight test files of the client repeat the same six lines to get a font from them. The game calls `CreateFromTrueType`.
- `GameFontLoader` (503 lines): finds the folder and the faces of a language, keeps file bytes during a load, bakes roles, captions and the wordmark, and carries the pixel font that is drawn when no file is there. Its `Load` has one caller, the art tool, and leaves the caption, numeric caption and wordmark fonts undisposed.
- `GameWindow` (494 lines): the run loop, the display mode with the remembered size and place of the window, and the picture of the icon in three sizes.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Sound.** `ClipLibrary` owns the clips: the planned order, the workers, the uploads per frame, the upload for a new device, and the answer which clips of a cue can play. `CueVoices` owns the voices: pool, cooldown, variant, gain, pan, load of the effects bus, the hand-over to the backend, and the lowest duck level of the cues that play **now**. `BedDuck` owns the level of music and ambience: it takes that level and the held one of `HoldBedDuck` and moves towards it with the attack and release of today. `AudioEngine` stays the only public door, composes the three with the two `StreamDeck`s, and holds no rule.
- **The music follows the voices.** It is low exactly while a voice with `duckDb` plays; a voice that is stopped, replaced or cleared lets it rise at once. A voice that plays to its end sounds as today, to the frame. `_clipSeconds` and `_duckUntil` go.
- **Letters.** `GlyphOutlines` reads the contours of a glyph (single and compound), `ContourFlattener` turns curves into lines, `GlyphCoverage` turns lines into a bitmap. `TrueTypeFontLoader` keeps `CreateFromTrueType` and `HasGlyph`.
- Tests take a real font from one helper in `tests/shared` that calls `CreateFromTrueType` on a device without a window (`HeadlessGl` moves there from the client's fakes). The four test entries of the loader go.
- **Fonts of the game.** `GameFontFiles` knows the folder, the faces of a language and a role, and reads each file once per load. `EmbeddedPixelFont` carries the pixel font. `GameFontLoader` bakes the set and nothing else. `Load` goes; the art tool uses `LoadSet` and disposes the set.
- **The window.** `WindowPlacement` owns the display mode: current and last full mode, the remembered size and place, the plan of `DisplayModeRules` and its application to the native window. `WindowIcon` owns the icon. `GameWindow` keeps the run loop, the device, the input and the events. `IGameWindow` stays as it is.
- Not part of this prompt: kerning, new sounds, other sizes of letters, a new window library.

## Tasks

1. Tests first, on the old code: a ducking voice that is stopped, replaced by another cue, or cleared by a change of scene lets the music rise within `DuckReleaseSeconds` (red today, each on its own); a hash of every glyph bitmap, advance and offset of the six shipped fonts at three sizes; the display mode over a list of switches with a fake native window (remembered size, remembered place, a monitor that is gone).
2. Sound. 3. Letters and the fonts of the game. 4. The window. One commit each, old code gone in the commit that replaces it.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). A class takes in its constructor only what it calls; more partial files are not a split. No forwarding member, no `Obsolete`, no fallback kept for an older version.
- Every glyph is the same to the byte: the hashes of task 1 do not change.
- `AudioEngine.Update` runs in every frame and allocates nothing, as today; the workers never touch the backend. Baking the fonts takes no longer than today (five runs before and after).
- Existing guards hold: `AudioEngineTests`, `AudioAllocationTests` or what they are called now, `TrueTypeFontStackTests`, `BitmapFontAtlasTests`, `UiScaleTests`, the display mode tests. A test may change its way in, not what it asserts; name each such test in the pull request. The one test that holds the old duck rule by the clock (`Play_DuckingCue_DipsMusicForTheClipThenRecovers`) ends its voice through the fake backend instead.
- Nothing here can be heard or seen in this environment: say so in the pull request, and list by hand what a person should try (a sting cut short by leaving the world, a switch of the audio device while music plays, borderless to window and back on two monitors).
- Keep out: `Carbon.Graphics.Batching`, `Carbon.Graphics.Fonts/Layout` and `Rendering`, `Carbon.Graphics.OpenGL`, `Carbon.Graphics.Scenes` (prompt 212); `GameAudio` and `WorldSoundDirector` (prompts 183 and 185).
- Zero warnings, no suppression, no new package, no new project or layer edge. The client is published trimmed: no reflection over names.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists; say which were red on the old code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] No class of the declared paths does two of the jobs listed in Context; the pull request shows a table of the types before and after with their lines.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
