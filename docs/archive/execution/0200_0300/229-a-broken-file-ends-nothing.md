# 229 — A broken file ends nothing

> **Type:** fix
> **Scope:** engine, server
> **Depends on:** none
> **ADR:** none new (ADR-014, ADR-026, ADR-040, ADR-065, ADR-069, ADR-071 decide the rules; notes only)
> **Declared paths:**
> - `server/Carbon.Infrastructure.Config/**`
> - `server/Carbon.Host/Configuration/**`
> - `server/Carbon.Host/Composition/HostModdingComposition.cs`
> - `server/Carbon.Host/Composition/HostCommandComposition.cs`
> - `server/Carbon.Host/Program.cs`
> - `server/Carbon.Application/Modding/**`
> - `server/Carbon.Application/Commands/ModScriptCommandExecutor.cs`
> - `server/Carbon.Application/Commands/ModScriptSlashCommand.cs`
> - `server/Carbon.Application/Commands/BuiltIn/ModScriptCommands.cs`
> - `engine/Carbon.Configuration/Modding/Scripting/**`
> - `engine/*/Serialization/*JsonContext.cs` and the other JSON contexts of `engine/` (one option)
> - `tests/engine/Carbon.Configuration.Tests/**`
> - `tests/server/Carbon.Infrastructure.Config.Tests/**`
> - `tests/server/Carbon.Host.Tests/**`
> - `docs/modding/**`
> - `docs/server-settings.md`
> - `docs/adr/ADR-014*`, `docs/adr/ADR-026*`, `docs/adr/ADR-040*`, `docs/adr/ADR-069*`, `docs/adr/ADR-071*` (a note each, where the decision needs it)

## Context

A dedicated server watches its config folder and takes changed files over while it runs. These faults were found by reading the code of master, nothing was built for this prompt; check each statement before you act on it, and where the code differs, keep the intent and say so in the pull request.

- **One mistake in a file ends the server.** `ConfigHotReloadWatcher.ReloadNow` runs in a timer callback and catches `InvalidDataException`, `IOException` and `UnauthorizedAccessException`. `ServerGameConfig.Load` turns four more types into the first one. A list written as `null` (`"skills": null` in `skills.json`, `"rules": null` or `"actions": null` in a mod script) gives a `NullReferenceException` (`SkillBookCatalog`, `ScriptCompiler.CompileDocument`, `CompileRule`), nobody catches it, and .NET ends the process. A reload reads the mods again as well, so a script that was broken yesterday ends the server today, when any other file is saved.
- **A reload says it worked although nothing changed.** `worlds.json`, `chat.json` and `achievements.json` are read once at boot. `RestartRequiredDocuments` does not name them, so `/reload` answers with a new number, clients fetch the new achievements, and the server goes on with the old ones. `chat.json` and `roles.json` are read straight from the base folder, so a mod's copy never counts, and `roles.json` is read again only by `/reload`, not when the file watcher sees the change.
- **A mod command has the rights of its first rule.** `ScriptRuntime` groups all `on_command` rules of one name, also those of different mods, and registers the group with the permission of the first. Whoever may run that one runs them all: a free `/event` of one mod opens the `grant_gold` of another. A rule without a permission counts as `command.mods`, which every player has.
- **A mod's chance can be foretold.** `WorldScriptObserver` seeds each event from the tick, the world seed, the connection and the kind of the event; `ModScriptCommandExecutor` from the tick and the connection. Clients know all of these (ADR-026 forbids it), and two equal events of one tick always roll the same.
- **The chances of rare finds reach every client.** `props.json` holds what each prop gives and the chance of its bonus since the harvest table moved there. It is not in `Program.ServerOnlyDocuments`, and no code of the client reads it.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a reload never throws.** `GameConfigStore.Reload` answers with a result: taken (with the new number) or refused (with the file and the reason). Reading, parsing and every reload step stand behind one boundary that turns any failure of the files into a refusal, changes nothing and logs one line that names the file. The watcher and `/reload` use the same answer. An error while the prepared parts are swapped in is a fault of the program, not of a file: it is logged as an error with its stack, and the server goes on.
- **D2, `null` is no list.** The JSON contexts of the gameplay documents and of mod scripts respect nullable annotations, so a `null` where a value is required is refused with the path of the field, at start and at a reload. Shipped files and the sample mods stay valid. At start a refused file still ends the server with its exit code, as today.
- **D3, every document is taken or refused.** Each file of `resources/config` either has a reload step or stands in `RestartRequiredDocuments`; a test walks over the folder and knows no third case. `worlds`, `achievements` and `chat` are refused with the restart text. `roles` is taken over by the watcher as by `/reload`. All of them are read through the config store, so a mod overlay counts for `chat` as for the rest; `roles.json` stays the operator's own: a mod cannot change it, and the log says so when it tries.
- **D4, one rule, one right.** The permission is asked for each rule when the command runs. A rule the caller may not run is left out; when none is left, the answer is the refusal of a command without permission. The command is listed for whoever may run at least one of its rules. Rules of different mods under one command name are refused at load with both names: a command belongs to one mod.
- **D5, a mod's chance is secret.** Rolls of mod rules draw from a stream with a secret key of its own (`GameplayEntropy` and its keys show the way), and equal events roll anew.
- **D6, `props` stays on the server.** No code of the client reads the document it is sent, so it joins `ServerOnlyDocuments`; ADR-040 gets the note. The copy embedded in `Carbon.Maps` for the shipped defaults stays for now: list it in the pull request as what is left.

## Tasks

1. Tests first, red on the old code: the host's own watcher takes a `skills.json` with `"skills": null` and a mod script with `"rules": null` and goes on with the old manifest; the walk of D3; two rules with different rights; the two equal events of one tick over many ticks; the manifest a client gets does not name `props`.
2. D1 and D2, then D3 to D6, each in its own commit.
3. `docs/server-settings.md` and `docs/modding/` (both languages) say what a reload takes over, what it refuses, and whom a mod command serves.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; a class takes in its constructor only what it calls; more partial files are not a split. No compatibility with older versions.
- No new package, no change of a packet. Zero warnings, no suppression. Native AOT stays clean (source-generated JSON only).
- Not here: commands and roles themselves. Prompt 230 may run beside this one and owns `server/Carbon.Application/Commands/**` apart from the three mod files named above, and `server/Carbon.Application/Permissions/**`. Prompt 231 may run too and owns `resources/config/monsters.json`, `spawning.json` and `loot.json`.
- `Program.cs` is also touched by 164 and 190: keep to the lines you need; theirs win.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, an allowlist, a fixture) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 1 were red on the old code; the pull request shows their messages.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] By hand, with the host running: save a broken `skills.json`, see the refusal in the log, repair it, see it taken. The log lines stand in the pull request.
- [ ] The host starts with the shipped files and with every sample mod of `examples/`.
- [ ] The pull request lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/engine/Carbon.Configuration.Tests/Carbon.Configuration.Tests.csproj -c Release
dotnet test tests/server/Carbon.Infrastructure.Config.Tests/Carbon.Infrastructure.Config.Tests.csproj -c Release
dotnet test tests/server/Carbon.Host.Tests/Carbon.Host.Tests.csproj -c Release --filter "FullyQualifiedName~Config|FullyQualifiedName~Mod|FullyQualifiedName~Script|FullyQualifiedName~Reload"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Swapping structures, monsters or worlds while the server runs.
- Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
