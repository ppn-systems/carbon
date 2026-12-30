# 368 — Remove dead repair UI icon and eliminate false positives in art and i18n audits

> **Type:** chore
> **Scope:** `resources/art`, `tools/audit`
> **Depends on:** none (note: prompts `365` and `366` may add new items/gems to `resources/art/catalog.cvg.json`; merge `origin/master` before opening the PR and keep both sides in additive sections)
> **Declared paths:**
> - `resources/art/catalog.cvg.json`
> - `resources/art/ui/repair.cvg.json`
> - `tools/audit/art_entries.py`
> - `tools/audit/i18n_keys.py`

## Context

`tools/audit/art_entries.py` and `tools/audit/i18n_keys.py` currently report 19 art findings (`1` `orphan-file`, `17` `dead-entry`, `1` `id-mismatch`) and `15` `derived-no-builder` localization findings. Cross-checking every finding against production C# and tests shows that `resources/art/ui/repair.cvg.json` (`uiIcons` id `"repair"`, added in `ADR-028`) is genuinely unused, whereas the remaining 18 art rows and all 15 `npc.<id>.kind` rows are false positives caused by stale parsing rules in the two Python audit scripts.

## Findings

- Verified: `IVectorArtLibrary.TryGetUiIcon` has six call sites in production (`ChatInputBox` for `"diamond"`, `LootDropRenderer` for `"coin"` and `"diamond"`, `StatusEffectIconPainter` for `status_effects.json` icons, `ActTool` for `"act_*"` tool icons, `MinimapIconPainter.DrawArtOrDot` for `"minimap_*"` icons, and `CampScenery.DrawCamp` for `"camp_*"` icons). Nothing calls `TryGetUiIcon("repair", ...)`, so `resources/art/ui/repair.cvg.json` and its `"id": "repair"` entry in `resources/art/catalog.cvg.json` are dead data.
- Verified: `resources/art/props/tree_sapling.cvg.json` is NOT orphaned: it is declared under the top-level object `"treeSapling"` in `resources/art/catalog.cvg.json`, compiled by `VectorArtCatalogLoader`, rendered via `IVectorArtLibrary.TryGetTreeSapling` in `VectorPropRenderer` (`ADR-040`), and asserted by `VectorArtCatalogTests` and `ResourceTests`. `tools/audit/art_entries.py` falsely reports it as `orphan-file` because its main loop skips non-`list` top-level entries (`if not isinstance(entries, list): continue`).
- Verified: `StructureKind.JackOLantern` (`55`) is NOT mismatched: C# `GameText.ToSnakeCase("JackOLantern")` inserts `'_'` before every uppercase character at index `> 0`, yielding `"jack_o_lantern"`, which matches `structures.json`, `items.json`, `catalog.cvg.json`, `en.ini`, and `vi.ini`. `tools/audit/art_entries.py` falsely reports `id-mismatch` (`'jack_olantern'`) because its `snake()` regex `(?<=[a-z0-9])(?=[A-Z])` fails to split consecutive uppercase letters `O` and `L`.
- Verified: `wandering_trader` (`archetypeId = 212`) and all 15 NPCs live in `resources/config/npcs.json` (`npcs[].archetypeId` and `npcs[].code`), matching `catalog.cvg.json` `"npcs"`. `tools/audit/art_entries.py` falsely reports `wandering_trader (archetypeId=212)` as `dead-entry` because it still scrapes `public const ushort` fields from `WorldActorCatalog.cs` instead of reading `resources/config/npcs.json`, and falsely reports the 15 `"act_*"`, `"minimap_*"`, and `"camp_*"` UI icons because it only scans direct `TryGetUiIcon("literal")` calls and misses string constants/wrappers (`ActTool`, `DrawArtOrDot`, `DrawCamp`) that forward an icon ID to `TryGetUiIcon`.
- Verified: All 15 `npc.<id>.kind` keys in `resources/localization/en.ini` and `vi.ini` are live: `TargetKindText.Resolve` constructs `string.Concat(EntityNameKeys.NpcKey(spec.Name)[..^".name".Length], ".kind")` and `TargetKindTextTests` plus `LocalizationStore.DerivedKeys()` enforce them. `tools/audit/i18n_keys.py` falsely reports them under `derived-no-builder` because `"npc."` is in `EntityNameKeys.cs` while `".kind"` is concatenated onto a sliced `.name` key in `TargetKindText.cs`.
- Suspected: none.

## Tasks

1. Delete `resources/art/ui/repair.cvg.json` and remove its `{ "id": "repair", "file": "ui/repair.cvg.json" }` entry from `uiIcons` in `resources/art/catalog.cvg.json`. Do not delete or rename `tree_sapling.cvg.json`, `StructureKind.JackOLantern`, or any `npc.*.kind` localization key.
2. Update `tools/audit/art_entries.py` (standard library only, read-only) so that:
   - `snake()` matches C# `GameText.ToSnakeCase` on consecutive uppercase characters (`JackOLantern` -> `jack_o_lantern`);
   - top-level singleton art objects in `catalog.cvg.json` (such as `"treeSapling"` with a `"file"` field, and its DTO property on `CvgCatalogDto`) are tracked for `referenced_files` and `missing-file` checks rather than treated as `orphan-file`;
   - live `"npcs"` entries come from `resources/config/npcs.json` (`archetypeId` -> `code`);
   - live `"uiIcons"` detection traces C# constants and local helper methods that pass their string parameter into `TryGetUiIcon(...)` (covering `ActTool`, `MinimapIconPainter`, and `CampScenery`) while still flagging genuinely unreferenced `uiIcons` entries (verify that re-adding `"repair"` to `uiIcons` causes `art_entries.py` to report `dead-entry — 1`).
3. Update `tools/audit/i18n_keys.py` (standard library only, read-only) so that dynamic key builders transforming `EntityNameKeys.NpcKey(...)` by stripping `".name"` and appending a suffix (such as `".kind"` in `TargetKindText.cs`) register the resulting `npc.*<suffix>` dynamic pattern, classifying all 15 `npc.<id>.kind` keys under `dynamic-only` instead of `derived-no-builder` while still reporting `derived-no-builder` if a genuinely unbuilt derived suffix existed.

## Constraints

- Both Python scripts in `tools/audit/` must remain Python 3 standard-library-only, read-only, deterministic, and cross-platform (`os.path` / forward-slash normalized comparisons so Windows and Linux produce identical counts).
- Plausible wrong result 1: deleting `tree_sapling.cvg.json`, renaming `StructureKind.JackOLantern`, or removing `npc.*.kind` from `en.ini`/`vi.ini` — all three are live and tested by `VectorArtCatalogTests`, `ResourceTests`, `TargetKindTextTests`, and `LocalizationTests`.
- Plausible wrong result 2: loosening `art_entries.py` to accept any C# string literal matching a `uiIcons` `id` anywhere in the codebase (which would have falsely treated `"repair"` in `AudioCueIds.Repair = "repair"` or `KeyBindings` as a UI icon use). Only string literals that flow into `TryGetUiIcon` (directly, via `const string` fields referenced by a `TryGetUiIcon` caller/return helper, or via helper methods whose parameter is passed to `TryGetUiIcon`) may count as live UI icons.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `resources/art/ui/repair.cvg.json` does not exist on disk and `"id": "repair"` is absent from `resources/art/catalog.cvg.json`.
- [ ] `python3 -I tools/audit/art_entries.py` (or `python -I tools/audit/art_entries.py` on Windows) exits `0` and reports `0` findings across every heading: `orphan-file — 0`, `missing-file — 0`, `dead-entry — 0`, `no-art — 0`, `id-mismatch — 0`, `unread-field — 0`, `no-arrival — 0`, and `no-build — 0`.
- [ ] `python3 -I tools/audit/i18n_keys.py` (or `python -I tools/audit/i18n_keys.py` on Windows) exits `0` and reports `derived-no-builder — 0`, `dead-const — 0`, `unreferenced — 0`, `en-only — 0`, and `vi-only — 0`, with `npc.*.kind` (`15` keys) listed in `dynamic-only`.
- [ ] `ResourceTests`, `LocalizationTests`, and `VectorArtCatalogTests` pass with 0 warnings and 0 errors.

## Verification

```bash
python3 -I tools/audit/art_entries.py
python3 -I tools/audit/i18n_keys.py
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release --filter "FullyQualifiedName~VectorArtCatalogTests|FullyQualifiedName~TargetKindTextTests"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Editing `StructureKind.cs`, `en.ini`, `vi.ini`, `tree_sapling.cvg.json`, or `tools/audit/config_keys.py`.
