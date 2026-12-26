# 260 — One compiler for one kind of art

> **Type:** refactor
> **Scope:** desktop
> **Depends on:** none
> **ADR:** none (ADR-111 keeps its rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.VectorArt/Compilation/**`
> - `desktop/Carbon.Desktop.VectorArt/README.md`
> - `tests/desktop/Carbon.Desktop.Tests/**` (tests that name the compiler)

## Context

`CvgBlueprintCompiler` (604 lines, all static) turns every kind of art document into what the client draws: creature rigs, items, props, biomes, structures. What stands in it:

- the same opening five times: does the file exist, read it, deserialize it, refuse `null`, each with its own sentence;
- for a rig alone: clips taken from another rig, markers of eyes and crown, lights, springs, skill clips, the material of a blow, the style of the death, the drawn top, the head top (`HeadTopOffset > 0 ? … : WorldHeight * 0.9f` written twice);
- for an item: held rest, armour style, and a local function that is called three times to build almost the same value;
- for a prop: palettes × crowns, with the test for an empty crown between two loops;
- for a biome: colours, surface, layers of decals;
- `ToSnakeCase`, which builds a string to compare a document's word with the name of an enum member; it serves two enums, a third is parsed with other rules.

A change to how a door is read opens the file in which the boss's rage is compiled. Most rules have no test of their own: only the shipped art goes through them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, one class per kind of document**: `RigCompiler`, `ItemArtCompiler`, `PropArtCompiler`, `BiomeArtCompiler`, `StructureArtCompiler`, beside `RideArtCompiler` that is already so. `VectorArtCatalogLoader` calls each by its name. `CvgBlueprintCompiler` goes; nothing forwards to the new classes.
- **D2, one door for a document**: one class opens a file, deserializes it with the source-generated context and refuses a missing file and an empty document, with the kind and the path in the sentence. `RideArtCompiler` goes through it too.
- **D3, the parts of a rig stand apart**: where its clips come from, its markers, its lights and what its fight needs (melee clip, skill clips, death style, material) are classes of their own, next to `RigLookCompiler` and `RigPhaseCompiler`. `RigCompiler` puts the rig together and holds no rule of a part. The rule of the head top and the drawn top stand once, together.
- **D4, a word of a document is read in one place**: one generic rule from a lower_snake word to an enum member, used for skill clips, armour style, material, held rest and death style. It refuses an unknown word and names the words that are allowed. Which spelling a document may use becomes strict: exactly the lower_snake word. If a shipped document uses another one, correct the document and list it.
- **D5, what is compiled stays the same**: every shipped rig, item, prop, biome and structure gives the same value to the last vertex and colour. The sentences of refusals may change; what is refused does not, D4 apart.

## Tasks

1. Before the split, on the old code: a fingerprint over everything the loader compiles from `resources/art` (shapes, bands, colours, clips, pivots, markers, lights, springs; a test, written per kind so that a change names its kind). Then one test for each refusal (missing file, empty document, no shapes, empty crown, bad size, unknown word, clip that does not exist, light out of its range), each with a small document written in the test.
2. D2 and D4, then one kind after the other, each its own commit that deletes the old code.
3. The parts of the rig (D3).
4. The callers in the tests ask the compiler they mean.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- Native AOT: no reflection; deserialization stays with `CvgJsonContext`.
- The time to load all art does not rise (measure five loads before and after, take the median).
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (an art document of D4, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `Compilation/` that this prompt touches has more than 200 lines, no method more than 60.
- [ ] `git grep CvgBlueprintCompiler` finds it in accepted ADRs and in `docs/execution` only.
- [ ] The fingerprints of task 1 did not change.
- [ ] The pull request shows types and lines before and after, the load times and what was not run.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The form of the art documents, new art, `CvgGeometryParser` (except where a rule of D4 moves out of it). Faults you find: list them in the pull request, do not repair them.
