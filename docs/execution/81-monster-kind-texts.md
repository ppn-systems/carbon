# 81 — Translate the kind line on the target frame

> **Type:** fix
> **Scope:** `desktop/hud`, `resources/localization`
> **Depends on:** none; 78 refactors other HUD files in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop.Hud/Targeting/**`
> - `desktop/Carbon.Desktop.VectorArt/**`
> - `resources/art/catalog.cvg.json`
> - `resources/localization/*.ini`
> - `tools/art/**`, `tools/audit/i18n_keys.py`, `tools/screenshots/scenarios.txt`, `docs/screenshots/**`
> - `tests/desktop/**`, `tests/architecture/**`

## Context

The target frame shows a short kind beside a monster's or villager's name, for example `SWARMING BROOD`. It is English in every language and often cut.

## Findings

- Verified: `MonsterTargetWidget.DrawText` falls back to `rig.Subtitle`, which `VectorArtCatalogLoader` reads from `subtitle` in `resources/art/catalog.cvg.json`: 60 English texts.
- Verified: names of the same entries come from `[monster]` and `[npc]` in `resources/localization/*.ini`, keyed by id.
- Verified: the kind is cut at 104 px, so `SWARMING BROOD` ends in dots.

## Tasks

1. The kind line comes from localization, keyed by the entry's id like its name, in Vietnamese and English. A missing key falls back to the existing `hud.target.npc` or `hud.target.hostile`.
2. `subtitle` leaves the art catalog, its DTO and `CompiledVectorRig` when nothing else reads it.
3. Every kind is short enough to be read whole on the frame in both languages, in sentence case.
4. Tests: every monster and villager of the catalog has a kind in both languages, and each fits its space at 1280x720. A capture of a monster and a villager in Vietnamese.

## Constraints

- No string is built per frame: use the cached text types the HUD already has.
- Vietnamese is written by hand with diacritics, in the tone of the existing names.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The tests pass, and the PR says which was seen failing without the change.
- [ ] The PR shows the capture.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Names, ranks and boss titles.
