# 143 — The rig renderer in parts with one job each

> **Type:** refactor
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/Carbon.Desktop.VectorArt/Characters/**`
> - `desktop/Carbon.Desktop.VectorArt/Rendering/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`
> - `tools/screenshots/scenarios.txt`

## Context

ModularCharacterOverlays (745 lines) and VectorRigRenderer (889 lines) each do many jobs: hair, face, three kinds of armour, cape, rig shapes, held items and status overlays. Prompts 144 and 150 change different jobs of them at the same time.

Found by looking at captures of master `7c9afba8` at 1600x900 on High, and by reading the code. Several prompts of this look run at the same time and share no file on purpose: keep to your paths, append to shared lists instead of reordering them, and merge `origin/master` before the last gate.

## Decisions

The owner's coordinator decided the following. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR. Where a value looks wrong in a capture, choose the nearest one that looks right and list it in the PR.

- Split first, and only that: ModularCharacterOverlays into HairRenderer, FaceRenderer, HeadArmorPainter, TorsoArmorPainter, LegArmorPainter and CapeRenderer; VectorRigRenderer into VectorRigRenderer (walks the rig), RigShapePainter, HeldItemRenderer and RigOverlayPainter (rage, rank and status over the body).
- Each class gets what it needs through its parameters or constructor; none reaches back into the renderer that calls it. State that lives across frames has one owner.
- No pixel changes. The film pages hero_bodies, hero_attacks, monsters_showcase, bosses_showcase, gear_effects_held_0 and monsters_day_night_elite are byte-identical before and after; say so with their hashes in the PR.
- Dead code found on the way is deleted.

## Tasks

1. Do the split first, as its own commit without any change of look, and prove it with an unchanged capture or the existing tests.
2. Build every decision, in an order that keeps each commit green.
3. Take the captures before you change anything and again at the end, from the same scenarios, and look at them yourself: the film pages named above (`tools/screenshots/filmstrip.sh`; it needs the folder of the GLFW library in LD_LIBRARY_PATH, see how capture.sh sets it). Put pairs that show the result under `docs/screenshots/rig-renderer-split/` as JPEG, at most 12 files and 200 KB each, and link them in the PR.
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

- Any change of look (prompts 144 and 150).
