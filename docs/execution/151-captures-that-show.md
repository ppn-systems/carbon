# 151 — The capture tools show every scene they name

> **Type:** fix
> **Scope:** `tools`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `tools/screenshots/**`
> - `desktop/Carbon.Desktop/CaptureHooks/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

The pictures are how a change of look is judged, and several do not show what they say.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the PR.

- `filmstrip.sh` ends with "Couldn't find a suitable window platform", because it does not put the folder of the GLFW library in LD_LIBRARY_PATH as `capture.sh` does. Give both one shared place for it.
- The scenarios `char_creator` and `char_roster` show the town square instead of the character screens, and `menu_login` gives no picture. Find the cause and fix it; check `menu_register`, `menu_start_in` and the server screen too.
- `boss_lair` and `war_boss` show the Abyss Leviathan nearly black, with no boss to see. Find out whether the capture stands in the wrong place or the game is that dark under deep water; if it is the game, open an issue with the figures and pictures instead of changing the light.
- A scenario whose scene is not reached fails with a message that names the scene; it never saves another picture under that name.
- New scenarios for this look: `loot_row` (one drop per rarity, one forged, one locked, one gold, by day and by night), `vitals_low` (health under 30 %), `skills_cooldown` (six skills on cooldown), `skill_cast_day` and `skill_cast_night` on the plaza.

## Tasks

1. Build every decision, in an order that keeps each commit green.
2. Update tools/screenshots/README.md.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: char_creator, char_roster, menu_login, boss_lair and the five new scenarios. Put pairs that show the result under `docs/screenshots/captures-that-show/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
4. Update the documents that describe the changed look, and both languages for each new text.

## Constraints

- One responsibility per class. Split a large type into types with names of their own, not into more partial files. A rule or number stands in one place.
- No path, field, fallback or setting stays for an older version.
- No allocation per frame, no new package, no picture painted by hand, no wire or server change.
- The Low preset costs no more than before. Reduced motion and reduced flashes are respected; the setting `ReduceMotion` comes with prompt 138. Before it is on your base, read the value through one property that defaults to off.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each rule and limit a test can show has one that fails when it is broken; the look is shown by capture pairs you looked at.
- [ ] Frame figures before and after (`CARBON_FRAME_STATS=360`) are in the PR.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Changes to how the game looks.
