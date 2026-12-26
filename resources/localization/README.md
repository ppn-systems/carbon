# Localization

Player-facing text for the desktop client ([ADR-023](../../docs/adr/ADR-023-client-localization-and-vietnamese-font.md)).

- `en.ini` is the source of truth and the fallback. `vi.ini` must have exactly the same keys.
- Files are UTF-8 without a BOM. A `[section]` namespaces the keys under it: `[hud]` + `not_enough_mana = ...` defines `hud.not_enough_mana`.
- A line starting with `;` or `#` is a comment. Values are raw text with `\n`, `\t` and `\\` escapes, and a trailing `\` continues the value on the next line.
- Duplicate keys or sections, and malformed lines, fail to load with the file and line.
- **Name new sections per feature**, for example `[character_select]` and `[character_sheet]` rather than a shared `[character]`. Two features then never add the same header.
- **Never start a second copy of a `[section]`.** Add new keys inside the existing section. When two branches both add keys to one section, resolve the git conflict by keeping both sets of lines.
- Placeholders are named: `{count}`, `{name}`. Write `{{` and `}}` for literal braces. Every language must use the same placeholders as `en`.
- A plural string is two keys, `<key>.one` and `<key>.other`. Vietnamese has no plural, so give both the same text.
- Derived names use stable ids: `item.<code>.name`, `item.<code>.hint`, `monster.<id>.name`, `biome.<biome>`, `structure.<structure>` and `skill.<code>.name` / `.summary`. Read them with `GameText.ItemName`, `MonsterName`, `BiomeName` and `StructureName`. `SyncedItemCatalog.GetDisplayName` already returns localized item names.
- `locales.ini` lists the selectable languages and each one's font stack (`fonts = file@pixelSize, ...`). Every character in a locale file must exist in its fonts.
- It also gives each language its number marks, both required and different: `group` (thousands) and `decimal`. `en` writes `12,345.5`, `vi` `12.345,5`.
- Each language also needs `date`, the format of a written day: `yyyy-MM-dd` in `en`, `dd/MM/yyyy` in `vi`.
- Running text spells a unit (`giây`, `giáp`, `máu`, `kim cương`). Only the small label under a status icon abbreviates.
- CI (`LocalizationTests`, `LocalizationLiteralTests`) enforces all of the above.

## Adding a string

1. Add the key to `en.ini` and the translation to `vi.ini`, in the same `[section]`:

   ```ini
   [hud]
   not_enough_mana = Not enough Mana!
   ```

2. In code, use one of:
   - `GameText.Get("hud.not_enough_mana")`
   - `GameText.Format("hud.picked_up", new TextArg("name", itemName))`
   - `GameText.Plural("hud.coins", count)`
   - For text drawn every frame, keep a `CachedText` field and call `_label.Format(...)`. It re-formats only when an argument or the language changes.
   - For names derived from an id in a widget, keep a `DerivedTextCache` field, such as `new("skill.", ".name")`. It builds each key once. Pass decimals as `new TextArg("cd", seconds, decimals: 1)`.

   The namespace is `Carbon.Desktop.Abstractions.Localization`.
3. Numbers ([ADR-141](../../docs/adr/ADR-141-one-way-to-write-a-number.md)): a value never picks a culture or a format itself.
   - In a text, pass a `TextArg`: `new TextArg("gold", gold)` is grouped, `TextArg.Compact("power", power)` reads `1.9M`, `TextArg.Ungrouped("id", id)` is for a coordinate, seed, port or id.
   - Alone, write it with `GameText.Numbers`; write a time with `DurationTextFormatter`.
   - A cache of a written number also keys on `GameText.Current.Version`.
4. If you replaced a literal, delete its line from `tests/architecture/Carbon.Architecture.Tests/LocalizationLiteralAllowlist.txt`.
