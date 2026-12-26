# 261 — A server says what it was told

> **Type:** refactor
> **Scope:** server
> **Depends on:** 228
> **ADR:** none (ADR-026, ADR-064 and ADR-111 keep their rules)
> **Declared paths:**
> - `server/Carbon.Infrastructure/Configuration/**`
> - `server/Carbon.Abstractions/Configuration/**`
> - `server/Carbon.Host/Program.cs`, `server/Carbon.Host/Startup.cs`, `server/Carbon.Host/Composition/**` (where they read the options)
> - `tests/server/Carbon.Host.Tests/**`, `tests/desktop/Carbon.Desktop.Tests/**` (tests that build or read the options)
> - `tools/screenshots/README.md`, `docs/**` (documents that name a moved class, or the variables)

## Context

`HostRuntimeOptions` (648 lines) is the section `[HostRuntime]` of the operator's file, and also: the reader of some thirty `CARBON_*` variables, the reader of the gameplay secret, the reader of the developer's debug variables with four small languages of its own, the rules of singleplayer, the check of the result, and a hand-written copy of itself.

What follows from that today:

- **A word that is not understood is taken as something else, without a word.** `CARBON_CONFIG_HOT_RELOAD=false` turns hot reload on, only `0` turns it off. `CARBON_SINGLEPLAYER=true` starts a public server. `CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE=Creativ` is survival. Numbers, in contrast, refuse the start (192).
- **An argument that nobody knows is passed over**, and so is `--parent-pid abc`: the server then never notices that the client is gone.
- **The copy forgets.** `CloneAllProperties` lists every property by hand and leaves out `SingleplayerDefaultGameMode`; the next property can go the same way.
- **What only a launch may say stands beside what the file may say**, kept apart by an attribute on each: secret, salt, singleplayer secret, parent process.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, the file's section holds what the file may say**, and nothing else: `HostRuntimeOptions` keeps the keys of `[HostRuntime]` with their comments. A key keeps its name and default. Prompt 228 has fixed the tick rate; follow what it left.
- **D2, a launch is a value of its own**: an immutable record of what the server runs with, made of parts by subject (database, world, listeners, content folders, gameplay secret, singleplayer, debug overrides, accounts). `Program` and the compositions take the part they need. Singleplayer is one part that is there or not there: with it stand its secret, its game mode, cheats and the parent process; without it nobody can ask for them. No hand-written copy remains.
- **D3, one reader of words**: one class reads a variable as text, number in a range, switch or word of a list. A switch takes `1`, `0`, `true`, `false` in any case; everything else refuses the start with the name of the variable, what it may be and what stood there. Empty means not set. A secret's value never stands in the sentence.
- **D4, one class per source and per rule**: variables over the file, arguments over the variables, the secret and salt, the debug variables, the rules of singleplayer, the check of the whole. Their order stands in one place, as it is today: file, variables, arguments, singleplayer, check.
- **D5, an argument is known or refused**: an unknown one, one without its value and one with a wrong value refuse the start with a sentence that names it. Look first at what the client, `script/`, `deploy/` and the tools pass, and at what the .NET host adds by itself; those stay known.
- **D6, debug variables stay in Debug builds.** A wrong one refuses the start too, by the same reader: a capture with a mistyped place must not show the wrong place. If a scenario of `tools/screenshots/scenarios.txt` passes such a value today, correct the scenario and list it.

## Tasks

1. Tests first. On the old code, as a table: every variable and argument that is set rightly gives what it gives today. Red on the old code: the cases of the context, one test per rule.
2. The reader of words (D3), then the parts of the launch (D2), source after source.
3. The callers take their part (D1, D2).
4. The document for operators lists each variable once, with its values and what refuses the start; a test holds the list against the names the code reads.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- No reader for an older form, no forwarding member, no `Obsolete`.
- Native AOT: no reflection beyond what the Nalix binding of the section does today.
- A refused start ends with the exit code that a wrong configuration has today.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a script, a scenario, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `Configuration/` that this prompt touches has more than 200 lines.
- [ ] A public server and a singleplayer world start in Release with today's scripts, and the client starts its own world; the pull request says how that was seen.
- [ ] Each new refusal has a test that was red on the old code.
- [ ] The pull request shows types and lines before and after, and the list of what now refuses the start.
- [ ] No existing assertion got weaker.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Sections of the file that Nalix owns, `Program` in parts, new settings. Faults you find: list them in the pull request, do not repair them.
