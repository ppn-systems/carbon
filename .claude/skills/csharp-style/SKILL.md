---
name: csharp-style
description: >-
  C# house rules for Carbon that break the build or a guard test when missed:
  file header, explicit types, usings, this-qualification, naming and role
  suffixes, one type per file, static state, async and cancellation, JSON and
  data naming, packages and new projects. Use before writing or reviewing any
  C# in this repository, and when a build fails on an analyzer, code-style or
  naming rule.
---

# C# conventions

The build is the judge: warnings are errors, and analyzers and code style run inside `dotnet build` (`Directory.Build.props`, `.editorconfig`). The rules below are the ones a newcomer breaks first.

## Every file

- First line: `// Copyright (c) 2026 PPN Systems. All rights reserved.`
- Explicit types, never `var`. The tree has none.
- Explicit `using` directives; implicit usings are off.
- File-scoped namespace equal to the project root plus the folder path (`NamingConventionTests`). To change a namespace, move the file.
- `this.` on methods, properties and events, not on fields. Private fields are `_camelCase`, private static fields `s_camelCase`.
- One top-level type per file, named like the file; partials are `<Type>.<Part>.cs`.
- Public members of product projects have XML docs. Say what the reader cannot see from the name, and cite the ADR that explains a rule.
- LF line endings, braces always, lines up to 150 characters.

## Types and members

- Classes are `sealed` unless designed for inheritance (`EngineDesignTests` for the engine). Small values are `readonly record struct`.
- Nullable stays on. Guard public entry points with `ArgumentNullException.ThrowIfNull` and its siblings.
- No static mutable state in any layer (`CodeHygieneTests`, `ClientStaticStateTests`). State belongs to an instance owned by the world, the host or the scene.
- No `async void`. Task-returning methods end in `Async`, take and forward a `CancellationToken`, and use `ConfigureAwait(false)` outside UI code.
- A deliberate catch-all is `catch (Exception ex) when (ex is not OutOfMemoryException)` and logs.
- Do not disable a warning. If a rule is wrong for one line, suppress it there with a written justification and mention it in the PR.

## Names

- No `Manager`, `Helper` or `Util` in a type name (`NamingConventionTests`). Name what it is: a registry, a director, rules, or a plural static class of functions over one type.
- Role suffixes:

  | Suffix | Meaning |
  | :--- | :--- |
  | `*System` | engine step run by the tick |
  | `*Service` | server orchestrator called under the world lock |
  | `*Handlers` | packet handlers of one opcode module |
  | `*Store` | persistence port; the backend is spelled out, as in `SqliteAccountStore` |
  | `*Document` | root DTO of one file in `resources/config/` |
  | `*Config` | nested tuning object |
  | `*Outcome` | a result that is not a wire packet |

- Packets: C2S names state the request (`ChestOpenRequest`, `CraftItem`), S2C names the result or state (`EnhancementResult`, `StatusEffectSync`).
- Acronyms are words (`Hud`, `Npc`, `Ui`, `Aoi`); other abbreviations are spelled out. English only in identifiers.
- A boolean reads as a statement (`IsDead`, `HasCollider`). A method that returns `bool` with an `out` value starts with `Try`.
- Data: JSON properties are camelCase, ids are lower_snake, locale keys are `section.key`. Renaming one changes every user in the same PR, without an alias.

## Projects and packages

- Layer edges are `AGENTS.md` rule 3. The allowed edges inside `server/` and `desktop/`, and which layer may use which package, are tables in `LayerDependencyTests`. A new edge or package is an architecture decision (ADR), not an allowlist edit.
- Package versions live only in `Directory.Packages.props`. The Nalix packages move together on one version.
- A new project: folder, `.csproj`, assembly and root namespace share one name; add it to its layer solution, to `Carbon.slnx`, and as a reference of `Carbon.Architecture.Tests`. A test project goes into its `tests/*.slnx` (`CiCoverageTests`).
- `library/` holds prebuilt assemblies and is read-only.
