# 305 — A letter with its edge

> **Type:** perf
> **Scope:** graphics, desktop
> **Depends on:** 283 (it edits many of the lines that draw text)
> **ADR:** ADR-146, written by this prompt, Accepted by delegation of the owner; it amends ADR-023 D5 (the form of the atlas)
> **Declared paths:**
> - `graphics/Carbon.Graphics.Fonts/**`
> - `graphics/Carbon.Graphics.OpenGL/Textures/{Texture2D,TextureFormat}.cs`
> - `desktop/Carbon.Desktop.Ui/Fonts/**`, `desktop/Carbon.Desktop.Ui/Menu/Widgets/TitleWordmark.cs`, `desktop/Carbon.Desktop/Scenes/BootSplashScene.cs`
> - `desktop/Carbon.Desktop.Rendering/Overlays/{CombatTextRenderer,NameplateRenderer,NameplateStyle}.cs`
> - caller edits only, the last commit: every file under `desktop/`, `tools/screenshots/Carbon.ScreenshotTool/` and `tests/desktop/` that `git grep -l "DrawOutlinedString("` names
> - `tests/graphics/Carbon.Graphics.Fonts.Tests/**`, `tests/graphics/Carbon.Graphics.OpenGL.Tests/**`, `tests/shared/{TestFonts,HeadlessGl}.cs`, `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/frame-budgets.json`, `docs/performance.md`, `docs/screenshots/305-a-letter-with-its-edge/**`
> - `docs/adr/ADR-146-*.md`, `docs/adr/ADR-023-*.md` (the pointer to ADR-146 only)

## Context

Almost every word of the game has a dark edge: `DrawOutlinedString` stands at about 220 places in about 100 files, plain `DrawString` at a handful. The edge is made each frame by drawing the whole text again:

- `TextRenderer.StampOutline` lays the text out and draws it 8 times around the face, 9 quads a letter. The frame counter counts six vertices a quad, so a letter costs 54.
- **It is worse for a larger text.** Copies stand at most 1.5 layout units apart (`RingSpacing`), so an edge of two units needs a second ring: from a text scale of about 1.2 to 1.8, by UI scale, a letter costs **25 quads, 150 vertices**. A critical hit at its largest is drawn at a scale of about 4: 49 quads a digit.
- **It has holes on a larger window.** 1080p gives UI scale 1.5 and 1440p gives 2 by themselves. There the eight copies of a text at scale 1 stand two pixels from the face with nothing between, and thin strokes leave gaps in the edge.
- The CPU pays it most: each copy scans the lines, looks up each letter and fills a `SpriteBatchItem`. A batch holds 4,096 sprites: 455 letters at 9 quads and 163 at 25, then it flushes with one more draw call.
- **The edge jumps.** At UI scale 1.5 a text at scale 1 has an edge of 2 pixels and one at 0.9 beside it has 1. A combat number changes its edge in steps while it pops.
- **A fading text turns into a blot**, because translucent copies lie on each other: at half opacity eight copies are nearly solid. `CombatTextRenderer` and `NameplateStyle.Outline` work around it with alpha squared; the other fading texts do not.

What else is there:

- `TrueTypeFontLoader` rasterises the glyphs of a stack on the CPU, `TrueTypeAtlasPacker` packs them 512 texels wide in RGBA8 whose RGB is always white. All Latin ranges are baked at once (881 to 884 glyphs for Inter and the titles, 467 for Roboto Condensed), when a scene starts, the UI scale changes (`ScaledFontCache`) or the language changes; never while drawing.
- UI scales are 0.75, 0.875, 1, 1.25, 1.5 and 2 (`UiScale`). World text (plates, loot, combat numbers) uses a second set, always baked at 1.
- Sizes of the atlases of one set with today's packer, computed from the font files (Vietnamese; English has one title atlas more): 4.3 MB at scale 1, 7.5 MB at 1.5, 15 MB at 2. With an edge cell for each glyph (as D1 has it) and one byte a texel, 1,024 texels wide, it is about **3.5, 7 and 9.5 MB**, less than today; in RGBA8 it would be four times that.
- `TextureFormat.R8` and `Rgb8` exist and nobody uses them.
- A thickness other than 1 is asked for in one place: `BootSplashScene` draws the game's name twice with a thickness of 2 at scale 3.2, 120 copies each time. `TitleWordmark` draws the same name on the menus in another way, better looking. The `footY` of the text methods is passed by nobody.
- Drop shadows cost two quads a letter already (`LocalWorldRowPainter`) and need nothing.

Tried on paper: with "one minus the product of what the neighbours leave open" as the coverage of the edge, a line of Vietnamese letters with a solid edge came out within 1 of 255 of today's picture at 12 and 16 px with one texel of edge. At 32 px with two texels it is nowhere lighter than today and fills the holes, so single texels differ by up to 255.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a glyph has two cells: its face and its edge.** The edge is baked with the face, when the face is. Its coverage in a texel is `1 - Π(1 - c)` over the face's coverage `c` at all whole offsets inside the square of the edge's width, the texel itself left out: what the solid copies add up to today at a width of one. The cell has one empty texel around it, so a scaled edge is not cut.
- **D2, the edge is one layout unit wide at text scale 1, at every UI scale.** In texels: `w = max(1, texels per unit)`. For a `w` between whole numbers the coverage lies between those of the two whole widths by the same fraction (1.5 is halfway between 1 and 2). It scales with the letter; nothing rounds it at the draw. Its cell is placed from the face's place after that was rounded to whole texels, never rounded by itself, so the edge stays centred.
- **D3, two quads a letter and no shader.** First the edges of the whole text in the edge's colour, then the faces in theirs, from one texture: no draw call is added, any two colours work, and no edge lies on its neighbour's face. A glyph without an edge (the hand-made fonts of tests) draws its face only. A black edge baked under a white face would need one quad, but would do just that and allow only one edge colour; ADR-146 says why it was refused, and distance fields with it.
- **D4, one byte a texel.** The atlas texture keeps the coverage only and reads as white with that alpha, by the texture's swizzle, so `SpriteBatch` and its shader stay as they are. The unused formats of `TextureFormat` go or become this one. The atlas is 1,024 texels wide for more than 256 glyphs and for the wordmark, whose edges would need 8,192 rows at UI scale 2 in 256.
- **D5, one way into an atlas.** `EmbeddedPixelFont` hands its bitmaps to the same packing and gets its edges there; its own layout of cells goes. The packer's walk over the cells stands once, not in the measuring and again in the filling. What makes an edge is a class of its own beside `GlyphCoverage`, a pure function over a coverage bitmap.
- **D6, an edge is as strong as its colour says.** One layer needs no trick: the squared alpha of the combat numbers goes, `NameplateStyle.Outline` too, and both fade their edge as they fade the face.
- **D7, one name of the game.** `TitleWordmark` gives its name without the ember line as a method, and the boot splash draws that in the same place and size as near as its scale allows. The wordmark font keeps its edges: `DuelCallPainter` counts down in it with `DrawOutlinedString`.
- **D8, no dead arguments.** `thickness` and `footY` leave the methods of `TextRenderer` and `TextLayoutEngine.LayoutAndDraw`. The layout still hands the top of the text to `SpriteBatch.Draw` as the foot of every edge and face, as it does today, so a batch sorted by Y keeps a text together. This is the last commit, done by a script after the newest `master` is merged, and touches nothing else in those files.
- **D9, what may differ.** Drawn at scale 1 at a whole position with a solid edge, the picture baked at 1 equals today's within 2 of 255. Baked at 2, the edge's coverage is nowhere less than today's by more than 2 and reaches no further out than two texels from the face. Elsewhere it differs on purpose (D2, D6): there the pictures decide. A caption that reads worse than today over snow or sand is drawn with the set's `Caption` font at scale 1, which is there for it; there is no second edge width. Faces, metrics, advances and wrapping do not change by a bit.

## Tasks

1. Before any change, on the base:
   - the frame figures of `village` (`graphics_perf.txt`), `smoke_pair`, `smoke_fight` (`smoke_scenes.txt`), `plates_fight`, `worldmap_village` and `chat_active` (`scenarios.txt`) with `CARBON_FRAME_STATS=600` and `GRAPHICS_QUALITY=high`, at 1280x720 and at 1920x1080 (`WIDTH`, `HEIGHT`), three runs each: vertices, draw calls, CPU p50 and p95, bytes;
   - the time to bake one Vietnamese set, and its atlas bytes, at 1, 1.5 and 2;
   - the pictures of task 5.
2. A test helper that draws the queued sprites of a text into a buffer on the CPU, from the captured atlas, and the picture today's stamps give of these lines, kept as a digest and as code of the test (the stamps themselves live on in the test only): `Người chơi Đặng Thị Ế`, `ắ ọ ữ ỹ Ẫ`, `1,234 +56`, in each shipped face at 1 and 2.
3. D1, D2, D4 and D5 with these tests:
   - An_edge_equals_the_eight_copies_it_replaces (baked at 1) and An_edge_of_two_texels_fills_the_holes_of_the_copies (baked at 2), both with D9's numbers
   - An_edge_between_two_widths_lies_between_them
   - A_translucent_edge_is_never_darker_than_its_colour
   - Every_letter_with_a_face_has_an_edge (all ranges, each stack of both languages, the embedded font)
   - No_cell_touches_another (faces and edges, scales 0.75 to 2)
   - An_atlas_fits_a_texture_of_4096
   - `GlyphHashTests` keeps every hash it has; only where it finds the coverage byte changes.
4. D3 with An_outlined_letter_is_two_quads (every UI scale and text scales 0.75 to 4; it takes the place of `TextOutlineTests`), The_edges_lie_under_all_faces, and A_text_of_two_thousand_letters_is_one_draw_call. Then D6 and D7.
5. Pictures before and after, side by side and once enlarged four times without smoothing, Vietnamese, 1280x720 and 1920x1080: village, plates_fight, combat_sword, loot_row, loot_row_night, chat_active, hub_people, worldmap_village, frozen_tundra, menu_login, and the boot splash (add a way to capture it only if there is one line to change). Look at them at full size: edges of letters that touch, marks above capitals (Ế, Ẫ), small captions on bright ground, a number in the middle of its pop and of its fade.
6. The figures of task 1 again, builds taken in turn. Lower `frame-budgets.json` by its rule (the highest run plus a fifth). `docs/performance.md` says in two sentences what a letter costs.
7. D8, then ADR-146 with the pointer in ADR-023.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): what an edge is, how cells are packed and how text is laid out are three things. At most seven constructor parameters.
- Old code goes in the commit that replaces it: `StampOutline`, `OutlineOffset` and `RingSpacing` do not survive. No forwarding member, no `Obsolete`, no switch between the old and the new way, no interface with one implementation unless a test needs it.
- 0 bytes a frame in steady state; no more draw calls than today in any scene; nothing is rasterised while drawing.
- The recorded digests of a text's sprites (`SettingsPagesStage` and its like) change in count and place in the atlas only: record them again once, and show in the pull request that the words, places and colours of the faces beside them did not move.
- Zero warnings, no suppression, no new package or project, no wire or stored-form change.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] An outlined letter queues two sprites at every UI scale and text scale, and one text is laid out at most twice.
- [ ] The tests of tasks 3 and 4 pass; the one of the translucent edge and the one of two quads fail on the old code.
- [ ] Vertices are lower in each scene of task 1 at both sizes, CPU p50 is not higher in any, draw calls are not higher in any; the table is in the pull request.
- [ ] The atlases of a set are no larger in bytes than today's at 1, 1.5 and 2.
- [ ] Baking a set takes at most half as long again as before, or the pull request says what it costs in milliseconds and why no cheaper way was found.
- [ ] No method of `TextRenderer` and no `LayoutAndDraw` takes `thickness` or `footY`, and the squared alphas are gone from `Overlays`.
- [ ] The pictures of task 5 are in the pull request, with a sentence on each difference that can be seen.
- [ ] No existing assertion got weaker, and what was not run is named.

## Verification

```bash
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Kerning, other fonts, sizes or text colours, fewer Latin ranges, baking on another thread, world text baked for the window's size. Faults you find: list them in the pull request, do not repair them.
