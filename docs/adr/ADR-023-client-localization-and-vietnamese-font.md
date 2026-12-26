# ADR-023: Client Localization (en default, vi) and Vietnamese Font Coverage

- **Date**: 2026-11-27
- **Status**: Accepted
- **Scope**: `resources/localization/`, `desktop/Carbon.Desktop.Abstractions`, `desktop/Carbon.Desktop.Rendering`, `graphics/Carbon.Graphics.Fonts`, `resources/fonts/`, `tests/`, `tools/screenshots/`, `docs/`

## Context

Desktop UI previously hardcoded English literals, the server replicated raw config names in packets, and the font rasterizer baked ASCII 32..126 only without Vietnamese glyphs (`ă â đ ê ô ơ ư`, U+1EA0–U+1EF9). Localization must be AOT-safe, zero-alloc on hot paths, and keep the server language-neutral.

## Decision

- **D1 — INI Locale Files:** `resources/localization/en.ini` (source/fallback), `vi.ini`, and `locales.ini` use UTF-8 without BOM, NFC normalization, and dot-namespaced keys (`^[a-z][a-z0-9_]*(\.[a-z0-9_]+)+$`), parsed fail-fast by hand-written AOT-safe `IniDocument`.
- **D2 — Precompiled Templates & Plurals:** Values precompile into `TextTemplate` with named placeholders (`{count}`), zero-alloc `params ReadOnlySpan<TextArg>` (`TextArg` structs, invariant culture), and `.one`/`.other` plural keys.
  - 2026-12-25: the number arguments are written with the marks of the active language, not the invariant culture ([ADR-141](ADR-141-one-way-to-write-a-number.md)).
- **D3 — Client Localizer:** `ILocalizer` / `Localizer` and `GameText.Current` resolve language by `CARBON_LANG` > `settings.ini` > `en` (legacy `ui_settings.cfg` removed per [ADR-039](ADR-039-no-save-compatibility-before-release.md) D2). `Get` is zero-alloc; `Format`/`Plural` cache on `ILocalizer.Version`.
- **D4 — Server Language Neutrality:** Server never sends translated prose (`ServerTextNeutralityTests` guards `contracts/*/S2C/`); clients derive keys via `EntityNameKeys` (`item.*`, `monster.*`, `npc.*`, `biome.*`, `structure.*`, `skill.*`, `loot.*`), retaining `EntitySpawn.Name` only as English fallback.
- **D5 — Multi-Face Font Rasterization:** `TrueTypeFontLoader.CreateFromTrueType` aligns fallback faces to primary metrics, widens the atlas to 512 px beyond 256 glyphs, and bakes Basic Latin, Latin-1, Latin Extended-A/B, Combining Diacritical Marks, Latin Extended Additional (`U+1E00–U+1EFF`), and General Punctuation (`U+2010–U+203A`).
  - 2026-12-24: the titles of a language come from one face (every letter of its `.ini` file is in the first face of its display, arcane and numeric stacks), and the game's name has its own face in every language (`wordmark` in `[general]` of `locales.ini`).
  - 2026-12-26: the atlas keeps one byte a texel, holds the edge of each letter beside its face and is 256 or 1,024 px wide ([ADR-146](ADR-146-a-letter-with-its-edge.md)).
- **D6 / D7 — Incremental Migration & CI Guards:** `Localization*` architecture tests enforce INI validity, key/placeholder parity against `en.ini`, NFC, glyph coverage, and shrinking `LocalizationLiteralAllowlist.txt`.
- **D8 — Headless Captures:** `tools/screenshots/capture.sh --lang <code>` supports `CARBON_LANG`, `CARBON_CAPTURE_MODAL`, and `CARBON_CAPTURE_SCENE`.
