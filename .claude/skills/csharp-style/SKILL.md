---
name: csharp-style
description: >-
  C# house rules: file layout, naming, types, async, packages and new
  projects. Use before writing or reviewing C#, or when an analyzer or naming
  check fails.
---

# C# conventions

Warnings are errors. Fix the cause; if a rule is wrong for one line, suppress it there with a written reason and mention it in the PR.

## Files

- First line: `// Copyright (c) 2026 PPN Systems. All rights reserved.`
- One top-level type per file, named like the file; partials are `<Type>.<Part>.cs`.
- File-scoped namespace equal to project root plus folder path.
- Explicit types, never `var`. Explicit `using` directives.
- `this.` on methods, properties and events, not on fields. Fields are `_camelCase`, static fields `s_camelCase`.
- LF, braces always, at most 150 characters per line.
- Public members have XML docs that say what the name does not.

## Code

- Classes are `sealed` unless designed for inheritance. Small values are `readonly record struct`.
- Nullable stays on. Guard public entry points.
- No static mutable state. An instance owns it.
- No `async void`. Async methods end in `Async`, forward a `CancellationToken` and use `ConfigureAwait(false)` outside UI code.
- A catch-all excludes `OutOfMemoryException` and logs.

## Names

- No `Manager`, `Helper` or `Util`. Name the role.
- Suffixes: `*System` engine step, `*Service` world orchestrator, `*Handlers` packet handlers, `*Store` persistence, `*Document` config file root, `*Config` nested tuning, `*Outcome` non-wire result.
- A C2S packet is a verb with its object; an S2C packet ends in `Reply` or `Event` (`carbon-packets`).
- Acronyms are words (`Hud`, `Npc`); spell out other abbreviations. English only.
- Booleans read as statements. `Try*` returns `bool` with an `out` value.
- JSON is camelCase, ids lower_snake, locale keys `section.key`. Rename everywhere in one PR, without aliases.

## Projects

- A new layer edge, project or package needs an ADR, not an allowlist edit.
- Package versions are central; each group of Nalix packages in `Directory.Packages.props` (core, database, extensions) moves together.
- A new project is added to its layer solution, the main solution and the architecture tests.
- `library/` and generated files are read-only.
