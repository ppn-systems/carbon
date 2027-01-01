# 441 — The machine hands in the folders

> **Type:** refactor
> **Scope:** `app/`, `desktop/Carbon.Desktop`
> **Depends on:** 440 (merged), ADR-221 D4. Prompt 442 (the OpenGL profile) may run beside this one
> **Declared paths:**
> - `app/`, `desktop/`
> - `tests/desktop/`, `tests/architecture/Carbon.Architecture.Tests/`, `tools/screenshots/`, `tools/benchmarks/`, `tools/ci/test-seconds.json`
> - other files of `tools/` and of `tests/`: only what a changed constructor or name forces
> - `AGENTS.md`, `ARCHITECTURE.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`: only names and paths
> - `docs/execution/441-the-machine-hands-in-the-folders.md`, `docs/archive/execution/0400_0500/`

## Context

Two classes of `app/` still ask the machine where files are: `PlayerDataFolder` (the system's folder for a user's data) and `ResourcePathLocator` (the executable's folder, the working directory and their parents). A phone answers both otherwise. With them gone the list of `AppNamesNoMachineTests` is empty and the guard of ADR-221 D4 holds without exception.

## Findings

- Verified: `PlayerDataFolder` gives `PathOptions` its seven defaults and `HeroStore` and `UiSettingsStore` their `PlayerPath`. `desktop/` uses it for the logs and, through `UiSettingsStore.PlayerPath`, for the saved window.
- Verified: `ResourcePathLocator` is called in six places, all static: the servers' list, the locales, the effects, the fonts, the panels and the vector art. Each looks for its own marker file, and the first root that holds it wins, so two kinds of resource may come from two roots.
- Verified: `PathOptions.ResolveEffectiveModsDirectory` asks `ModDirectoryLocator` of `engine/`, which looks beside the executable. The guard does not see it, for it reads names in `app/` only.
- Verified: about 70 test files write `new PathOptions()`, and so point at the real folder of whoever runs them.

## Tasks

1. The player's folder is a value that the machine makes and hands in. `PathOptions`, the heroes and the settings get their places from it. There is no default that guesses.
2. The places where resources may lie are a value too: an ordered list of roots with the search that is there today. It is handed to what loads; nothing static keeps it.
3. The folder of the mods is found by the machine and handed in.
4. `desktop/` makes all three for the PC. The tools hand in theirs.
5. Tests hand in a folder of their own; none reads or writes the real folder of the player. Empty the guard's list, take out what served the list, and add `ModDirectoryLocator` to what the guard finds.

## Constraints

- The owner decided on 2027-01-01 that the player's files need not stand where they stood, and that no test is wanted for their places. So write no new test for places, no table and no move of old files. Keep the folder and names of today where that is the simplest, and take the simpler way where it is not; say in the pull request what moved, if anything did.
- The variables that move a file (`CARBON_ACCOUNT_FILE`, `CARBON_WORLDS_DIR`, `CARBON_MODS_DIR` and the others) still work.
- The plausible wrong result: a place that is asked for while there is no folder yet, or an empty answer of the system that puts files into the working directory. The comment in `PlayerDataFolder` says why it asks as it does; the reason moves with the code.
- Another: a mutable static field that holds what was handed in. It is a parameter.
- Hand each class the one thing it needs, a folder or the roots, not one object with everything of the machine.
- What is missing is missing as today: a resource that is not found has the same message or the same substitute.
- Nothing asks the disk on a frame that did not before.
- A test that only holds the old places goes with them; no other test loses an assertion. Every pushed commit builds `Carbon.slnx`; change the tests by script, in a commit of its own.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The guard of ADR-221 D4 has no list.
- [ ] A published game in a folder outside the repository showed the title with its fonts, panels, art and words.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Reading resources from anything but files, which a phone may need: say in the pull request which classes read files by themselves, and change none.
- `ModDirectoryLocator` itself, which the server uses too.
