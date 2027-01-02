# 452 — The codex knows its places

> **Type:** feat
> **Scope:** `app/Carbon.App.Hud/Codex`
> **Depends on:** none. Runs beside 443, 446, 450 and 451. Prompt 447 merges this one's words.
> **Declared paths:**
> - `app/Carbon.App.Hud/Codex/**`
> - `app/Carbon.App.Hud/Windows/Menus/CodexWindow.cs`
> - `app/Carbon.App.Hud/Composition/**`
> - `app/Carbon.App.Hud/Minimap/**`
> - `resources/localization/**`
> - `tools/screenshots/**`
> - `tests/desktop/**`, `tests/architecture/**`
> - `docs/art/hud-ui.md`
> - `docs/screenshots/452-the-codex-knows-its-places/**`

## Context

The owner looked at the second tab of the codex, `Địa chí`, and asked why it does not simply say biome (`quần xã`), and why the codex has nothing on the built places of the world, such as the hot-air balloon and the mines, with a description of each.

## Findings

- Verified: `CodexAtlasPage` shows sixteen plain colour swatches, a name, whether it is explored and who lives there. No biome has a description. The name of the frozen tundra is cut with an ellipsis in Vietnamese.
- Verified: the Vietnamese words call the same thing `Địa chí` (`codex.tab.biomes`), `Vùng đất` (`codex.summary`, `codex.biomes_progress`, `counter.biomes`) and `quần xã` (`expected.locate_target`).
- Verified: `CodexModalTab` has four tabs; `CodexModalWidget` gives each an `ICodexPage`. Nothing there speaks of places.
- Verified: `ExploredMap` keeps what places the player has seen as `MapLandmarkKind`, on the client alone; `LandmarkGlyphs` draws a sign for each. It knows no waystone, tower or rift.

## Tasks

1. **Biomes.** The tab is `Quần xã` in Vietnamese and `Biomes` in English. Every line of the codex and the achievement counter that means a biome uses the same word. `land.*`, `notice.*` and item hints that mean any stretch of ground stay. No name in a cell is cut, in either language.
2. **A page for each biome.** Above its natives, two or three sentences on what the land is like and what to mind there. In place of the flat swatch each cell shows a small picture of the land from its own ground and one or two of its own plants or rocks; the unexplored one stays dimmed.
3. **A new tab, `Công trình` / `Places`,** after the biomes: cells on the left, a page on the right, built like the bestiary. One entry for each of:
   - the villages of river, desert, snow and swamp;
   - the mountain shrine, the waystone, the moored balloon, Skyhaven;
   - the mine of each `MineKind`, and the motherlode;
   - each kind of outpost;
   - the inn, the lighthouse, the hot spring, the shipwreck and the sunken temple;
   - the challenge tower and the rift.
4. **The page of a place** has a picture drawn from the place's own art, its name, two to four sentences on what it is, and short labelled lines: where it is found, what one does there (with the bound key where there is one), what one gets, and what to beware of. A line with nothing to say is left out.
5. **Seen or not.** Names and descriptions can be read from the start, as those of the biomes can. A kind the explored map keeps says how many of it the player has found in this world, and its picture is dimmed at none. A kind the map does not keep says nothing about it.
6. **Tests.** Every biome and every place has all its words in both languages; every `MapLandmarkKind` that is a place, every `MineKind` and every outpost kind has an entry, so that a new one fails the build without; the tab is walked with the keyboard and the mouse; the longest description fits or scrolls at the smallest window; unchanged frames allocate nothing.

## Constraints

- A description says only what the game does. Check each statement in the code, the shared config or an accepted ADR, and list in the PR the source of each place's statements. Numbers that stand in a catalog the client has are read from there and never typed into the words.
- No server-only data: no drop chances, no numbers of `outposts.json`, no positions of a place not yet found.
- The words are written for a player in natural Vietnamese and natural English, warm and short, with no ADR terms and no translation that reads like one. Example, balloon: `Một khinh khí cầu neo giữa đồng trống, dây buộc còn mới. Bước lên và đứng yên một lát, nó sẽ đưa bạn lên Thiên Cảng; khi về, bạn lại đáp xuống đúng chỗ này.` Use for Skyhaven the name the game already gives it.
- No change to the wire, the server, a save or `MapLandmarkKind`'s numbers.
- The entries are one table with one row each, not a switch for every line.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests of task 6 pass, and fail when the change is reverted.
- [ ] `git grep -n "Địa chí" -- resources app` finds nothing.
- [ ] Screenshots in both languages of the biome tab, and of the places tab on the balloon, a mine, an outpost, an unseen place and the longest description, at the smallest and a wide window. You have looked at them: nothing is cut or overlaps.
- [ ] `docs/art/hud-ui.md` describes the tab under "The codex".
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

Run one `dotnet` command at a time.

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Buildings the player makes; they have their hints in the build menu.
- Rewards for filling the codex.
- New places, or changes to the ones there are.
