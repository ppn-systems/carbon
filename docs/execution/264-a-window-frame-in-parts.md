# 264 — A window frame, in parts

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** none
> **ADR:** none (ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Ui/Skin/**` (the skin, the panel pictures, the atlas layout, the window frame, the footprint)
> - `desktop/Carbon.Desktop.Ui/Controls/**` (callers)
> - `desktop/Carbon.Desktop.Hud/Character/SkillGlyphRenderer.cs`
> - `tests/desktop/Carbon.Desktop.Tests/**` (new tests and the tests that name moved members)
> - Caller edits only: any file under `desktop/**`, `tools/screenshots/**` and `tests/desktop/**` that names a moved member

## Context

`NineSliceUiSkin` (844 lines) is what draws every panel of the client, and much besides:

- **panel pictures**: finding `resources/ui/panels`, decoding, taking every second pixel, a flood fill from the centre that splits a picture into body and frame (with its own neighbour check), a made-up picture when a file is missing, packing and the texture upload;
- **text**, all `static`, nothing of it uses a skin: cut with `..`, draw cut, draw centred, draw centred and cut. The same rented scratch buffer is written out three times and the same centring two times. One `DrawCenteredText` overload only calls `AsSpan()` for a `string`, which converts by itself;
- **a hex colour parser** with one caller, `SkillGlyphRenderer`;
- **drawing**: panels, a fill (the white texel it samples is computed two times in the file), edges, rings, outlines, and window, card, slot, button and inset, all but the slot ornate or flat (a flat window draws nothing);
- **pixel geometry**: `SnapToPixels`, `EdgeRect`, `EdgePixels`, `CornerScale`. `SnapToPixels` returns its input at scale 1; `EdgeRect` rounds at every scale. Both behaviours stay;
- **state others set on it**: `Flat` (the settings page inside a world), `ControlSink` (the friends window collects rectangles for the keyboard), `SoftShadows` and `Footprint` (for `UiWindowFrame`, the open and close veil and two windows that draw a card or dialog themselves, not for the skin's own drawing).

`Flat` carries two XML summaries, one of them belonging to `DrawWindow`.

`PanelImage.HasSolidBody`, `IsFullyOpaque` and the one-quad branch of `DrawPanel` never run with the shipped art: after the split, the bodies of `ornate_window`, `bevel_panel` and `ornate_highlight` cover 1584, 1936 and 1792 of their 2304 pixels, and the made-up picture says `false`. (Computed from the PNG files outside the client; task 1 confirms it.)

About 190 client files and 18 of tests and tools name the class; 115 of them all for one of the static text functions. Other branches change some of them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, text leaves the skin.** One static class for a line of text that must fit or sit in a box (in `Skin`, for example `UiText`; `Skin` must not come to need `Controls`) takes the four functions with their signatures. The scratch buffer and the centring stand one time each; the `string` overload of `DrawCenteredText` goes. No frame allocates more than today.
- **D2, the panel pictures are their own affair**, in three duties: cutting a decoded image into body and frame (pure, testable without a device); getting the pictures (directory, files, the made-up one, the margins that go with it); packing and uploading. `TryFindPanelDirectory` goes with the second. `PanelAtlasLayout` gives the places back instead of writing them into the images. `HasSolidBody`, `IsFullyOpaque` and the one-quad branch are deleted.
- **D3, the skin draws.** It keeps the atlas, `PixelScale`, and what each thing looks like, ornate or flat, including the mapping of the flat fills. The white texel is computed one time. The pixel geometry becomes a class of its own without state, used by the skin, `UiBrackets` and the tests.
- **D4, what a window asks of a pass is not the painter's.** `Flat`, `ControlSink`, `SoftShadows` and `Footprint` move to one class named for that; the skin hands it out by one property and reads `Flat` from it. No member of the skin forwards to it. Who sets and clears each, and when, stays.
- **D5, the colour parser goes to its one caller**, private, with the same answers (`#` optional, six digits, spaces trimmed, else the fallback).
- **D6, not one pixel changes.** Same atlas bytes, same sprites in the same order with the same positions, texture coordinates and colours, so no new draw call either.

Moving the callers of D1 is mechanical. Do it in one commit, late, after merging master: replace `NineSliceUiSkin.` before `TruncateToWidth`, `DrawCenteredText`, `DrawTruncatedOutlinedString` and `DrawCenteredTruncatedText` with a script (also in `cref`), then let the build name the missing and the now unused `using` lines. Change nothing else in those files. After a later merge, run the script again.

## Tasks

1. Before the split, on the old code, a record that must pass before and after:
   - the atlas: the number and a hash of the bytes uploaded by `NineSliceUiSkin.Load` (`HeadlessGl.CapturePixels`; its width and height show in the texture coordinates below);
   - the sprites (all four vertices, read through `BatchContents`) of every drawing method and of `UiWindowFrame.Draw` and `DrawDialog`, at scales 1, 1.25, 1.5 and 2, flat and not, with and without soft shadows, with fractional bounds and bounds too small to draw;
   - the four text functions: empty, fitting, cut, narrower than 8, longer than 256 characters.
2. Tests of the cutting with small made-up images (opaque centre, clear centre, a clear moat inside the frame, a picture under 96 pixels) and of the parser (through `SkillGlyphRenderer.ResolveAccentColor`). Where they need the new class, write them with the step that makes it.
3. D5, D4, D2, D3, then D1 with its callers; each its own commit that deletes the old code.

The hash of the shipped art is there for the split. Delete it in the last commit and say so; the tests of behaviour stay.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- No allocation in the client's frame in steady state.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type touched under `Skin`, and no new one, has more than 250 lines.
- [ ] `git grep -nE "NineSliceUiSkin\.(TruncateToWidth|DrawCentered|DrawTruncated|ParseHexColor|TryFindPanelDirectory)" -- "*.cs"` finds nothing.
- [ ] `git grep -nE "HasSolidBody|IsFullyOpaque" -- desktop tests` finds nothing.
- [ ] `ControlSink`, `Flat`, `SoftShadows` and `Footprint` are declared outside `NineSliceUiSkin`.
- [ ] The record of task 1 did not change between the old code and the new.
- [ ] The allocation tests of the windows pass unchanged.
- [ ] The pull request shows types and lines before and after, and what was not run (there may be no display for screenshots).
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The look of any panel, the art, new styles, the made-up picture's shape.
- Other centred or wrapped text outside the skin (`TwoLineText` changes only its calls), other hex parsers in `engine/` and `VectorArt`.
- Turning `Flat` or `ControlSink` into parameters of the windows' draw methods.
- Faults you find: list them in the pull request, do not repair them.
