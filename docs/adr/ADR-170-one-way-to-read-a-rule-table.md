# ADR-170: One way to read a rule table

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 331)
- **Scope**: `engine`, `server`
- **Builds on**: [ADR-111](ADR-111-world-features-as-classes.md)

## Context

The rules of the game stand in JSON documents. The large tables read them in different ways: `RepairTable` and `EnhancementTable` were reader, judge and table in one; `RaceCatalog` and `SpawningConfig` were their own documents, with public setters and a `Validate` somebody had to call; `MonsterCatalog` judged while it filled four arrays. The same block turned a `JsonException` into an `InvalidDataException` in more than thirty places, and `monsters.json` and `spawning.json` refused without naming themselves.

## Decision

- **D1 — One form.** `<Subject>Document` is data and holds no rule. `<Subject>Compiler` reads the text, judges the document, names file, key and reason, and builds the table. The table is made only by its compiler, is complete from its first moment, never changes, and holds no message. A document that is its own settings (`SpawningConfig`) needs no third type: the compiler gives it back judged. A compiler has no base class and no interface. A compiler whose judging grows long gives it to classes named after what they judge (`MonsterBehaviorRules`, `SpawnTableRules`).
- **D2 — One reader.** `RuleDocumentReader` in `Carbon.Primitives/Validation` takes the text, the `JsonTypeInfo<T>` of a generated context and the file name, and gives the document or an `InvalidDataException`: `<file> is malformed: …`, or `<file> is empty.` unless the table says it in other words. `LowerSnakeCode` beside it is the one check of a lower-snake code; each caller keeps its own length and first letter. The loaders of mods and scripts name a pack or a script and keep their own handling.
- **D3 — One kind of refusal.** Every refusal of the tables of prompt 331 (repair, enhancement, races, monsters, spawning) is an `InvalidDataException` that begins with the file. A `null` in a list and a thing listed twice are refused like any other fault, with their place. Not yet done: needs, food and structures still refuse in other ways.
- **D4 — A default that survives a missing key.** The `System.Text.Json` source generator sets every `init` property when it builds an object, so a key that is left out replaces the property's initializer with `default` or `null`. A document property that has an initializer is therefore written `[JsonInclude] public T Name { get; internal set; } = value;`. A property without one stays `{ get; init; }`. A record of such properties is copied with `with` inside its assembly and its test projects.
  *2026-12-26, prompt 341:* `DocumentDefaultGuardTests` keeps this for every type a generated context reads; a key that must be named says so with `[JsonRequired]` or `required`.

## Alternatives considered

- **A generic compiler base class.** The tables share the reading and nothing of the judging; the reader carries all there is to share.
- **`init` everywhere and the defaults applied by the compiler.** A missing key and a written `0` could no longer be told apart.
- **A constructor with default parameter values.** The generator honours them, but these documents have far more than seven members.

## Consequences

A new rule table is a document, a compiler and a catalog. A caller cannot make a table from parts, so a test that needs another table changes the JSON, and a test that needs other settings makes a copy with `with`. A server or a client that reloads a refused document keeps what it has, for each of these tables alike. The rule of D4 is kept by `DocumentDefaultGuardTests` in the architecture tests.
