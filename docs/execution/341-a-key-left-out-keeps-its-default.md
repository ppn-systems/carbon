# 341 — A key left out keeps its default

> **Type:** fix
> **Scope:** engine, server, desktop (configuration documents only)
> **Depends on:** 331 pull request 1 (ADR-170)
> **ADR:** none (ADR-170 D4 is the rule; it gets one dated line that names the guard)
> **Declared paths:**
> - every type under `engine/`, `server/` and `desktop/` that a `JsonSerializerContext` of this repository reads and that has a property with an initializer: the declaration of that property only
> - `tests/architecture/Carbon.Architecture.Tests/**`, the test projects of the touched engine and server projects
> - `docs/adr/ADR-170-one-way-to-read-a-rule-table.md`, `docs/{server-operations,server-settings,persistence}.md` where they name a default
> - `resources/config/**` only as task 3 allows

## Context

The `System.Text.Json` source generator builds an object by setting every `init` property from what it read. For a key the document leaves out it sets `default`, over the initializer of the property. So `public float ArmorMagicResistFraction { get; init; } = 0.5f;` is 0 when `progression.json` does not name it, and the summary beside it is untrue. Some of these zeros are refused at the start with a sentence about a number nobody wrote; others run the game with a wrong rule and say nothing.

331 found this in the monsters and spawning and wrote the rule down (ADR-170 D4): a document property with an initializer is `[JsonInclude] public T Name { get; internal set; } = value;`. The review of 331 confirmed the fault for `ProgressionConfig` and `StaminaConfig` in the generated code. These are written the same way and not checked: the other documents of `Carbon.Progression/Config`, `BuildingRules`, `DefenceRules`, `CosinessRules`, `StructureDefinition`, `WaterRules`, `LandmarkRule`, `NeedsConfig`, `ActivityRates`, `FoodDefinition`, `ItemArchetype`, `ItemCatalogEntry`, `PetSpeciesDocument`, `WorldBossDocument` and its parts, `AchievementDocument`. The list comes from a search for `init; } =` and is not complete; a type that no context reads is not concerned.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the declared default holds.** Every document property with an initializer other than the default of its type keeps it when its key is left out, in the form of ADR-170 D4. A property whose initializer equals the type's default (`= 0`, `= false`) loses the initializer. Where a document must name a key, because a silent default would hide a mistake of the operator, it says so with `required`, as it does today; no key becomes optional that is refused today by a rule written for it, and none becomes required that is optional today.
- **D2, `null` stays refused** where it is refused today, with today's words.
- **D3, a guard says it from now on.** A test of the architecture suite reads the source generator's contexts and fails for an `init` property with an initializer in a type they read, with the remedy in its message. It has no list of exceptions; a type that must stay as it is needs a reason that survives review, in the pull request.
- **D4, the game does not change.** The shipped documents give today the numbers they give after this. If a shipped document leaves a key out and so ran with a zero, the zero was the game: write that value into the document, and list each such case in the pull request with what a player would have noticed. Do not decide which of the two numbers is the better one.
- **D5, no compatibility code**, no second reader, no reflection at run time: the server is compiled ahead of time.

## Tasks

1. On the old code: a test over all documents the contexts read, which loads each shipped document and records the settings built from it (the values, sorted, as text). It must not change by a byte.
2. The guard of D3, red first; its output is the complete list of what is to be changed. Put the list in the pull request.
3. The change itself, one commit per project, with a test per project that leaves out a key and finds the declared default; for `progression.json` and the stamina and building rules one per property.
4. ADR-170: the dated line. Documents that name a default which was not true.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111). No forwarding member, no `Obsolete`.
- Zero warnings, no suppression. An internal setter must not become a way to change settings in a running game: outside the reader and `with` nobody sets it.
- 331 pull request 2 (`Carbon.Economy`, the tables of the items, mods), 328 and 339 (server) are at work: change only the declarations, keep out of their logic, and merge `origin/master` before the end.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The guard is green without an exception and was red before, with its list in the pull request.
- [ ] The record of task 1 is unchanged, or each changed line is a case of D4.
- [ ] A left-out key gives the declared default in every changed document, on the server and on the client.
- [ ] The native build of the server starts with the shipped documents and with one that leaves out every optional key of `progression.json`, or the pull request says that this was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The numbers of the game, and which keys an operator must write.
- One way to refuse for needs, food and structures (ADR-170 D3 names them as not done).
- Faults you find beside these: list them in the pull request, do not repair them.
