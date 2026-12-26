# ADR-141: How the client writes a number

- **Date**: 2026-12-25
- **Status**: Proposed
- **Scope**: `desktop/Carbon.Desktop.Abstractions/Localization`, `resources/localization/`, `desktop/`, `tests/`
- **Amends**: [ADR-023](ADR-023-client-localization-and-vietnamese-font.md) D2 (the "invariant culture" of a number argument)

## Context

The Vietnamese client wrote numbers the English way and in several dialects: a comma group mark where Vietnamese reads it as the decimal mark, compact power cut in one place and rounded in two, two owners of durations, and about 70 places that formatted a number themselves, one of them with the machine's culture.

## Decision

- **D1: one owner.** `NumberText` in `Abstractions/Localization` writes every number a player reads: quantity, decimal, percent, compact. It carries the marks of one language and writes into a span, so a frame that allocated nothing still does not. `TextArg` numbers are written by the `NumberText` of the language that formats the template.
- **D2: the marks are data.** Each `[locale.<code>]` of `locales.ini` has a `group` and a `decimal` mark, both required (`en`: `,` `.`; `vi`: `.` `,`). Neither the machine's culture nor a language code chooses them. A quantity is grouped from four digits. A coordinate, seed, port or id is not grouped, and the call says which it passes (`TextArg.Ungrouped`). A digit string of a server notice that is a quantity is grouped on the client (`TextArg.Digits`); nothing on the wire changes.
- **D3: compact cuts.** One truncated decimal and `K M B T`, never rounded up, everywhere.
- **D4: no decimal tail.** At most the places asked for: `7,5` and `8`, never `8,0`.
- **D5: one owner of time.** `DurationTextFormatter`: a clock for the running countdowns that are clocks, words from the `[time]` keys in up to two units for a length of time, never rounded to a longer unit than it is. The labels under icons stay short.
- **D6: cached text follows the language.** A cache of a written number also turns on `ILocalizer.Version`.

Added 2026-12-26 (prompt 327, D9): a day is written by the owner of written time too. Each `[locale.<code>]` states a `date` format, required like `group` (`en`: `yyyy-MM-dd`; `vi`: `dd/MM/yyyy`); the list of worlds adds the hour to it.

A guard in the architecture tests keeps number formats and cultures in `desktop/` inside the owners and a list of files with a reason each.

## Alternatives considered

- **`CultureInfo` of the language.** Needs ICU data in the Native AOT client and takes the marks from the machine's tables, not from our files.
- **A `NumberFormatter` per widget.** Keeps the rule in many places, which is the fault.

## Consequences

- A new language states its two marks, or the client fails to start on `locales.ini`.
- English text changes where D2 to D5 say: a comma from four digits, compact power cut, no `.0`, training and countdown words in two units.
