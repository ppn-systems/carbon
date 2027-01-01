# 434 — The client's libraries move to `app/`

> **Type:** refactor
> **Scope:** `app` (new), `desktop`, everything that names the moved projects
> **Depends on:** 432 (merged), ADR-221 D1, D3, D7. It runs alone in the client: no other open prompt touches `desktop/`, `graphics/` or `tests/desktop/`
> **Declared paths:**
> - `desktop/`, `app/`
> - `tests/`, `tools/`, `script/`, `server/`, `engine/`, `graphics/`, `contracts/`, `Carbon.slnx`, `*.slnx`, `.github/`, `.editorconfig`, `Directory.Build.props`: only names and paths of the moved projects, the layer `app` in the guards, and its place in the CI scope and labels
> - `AGENTS.md`, `.claude/skills/`, `docs/` except `docs/adr/` and `docs/archive/`, `resources/**/README.md`: only names, paths and the layer rule
> - `docs/execution/434-the-clients-libraries-move-to-app.md`, `docs/archive/execution/0400_0500/`

## Context

ADR-221 puts what the player sees, hears and presses into a layer `app/`, so that the machine it runs on stands apart. This prompt is step 2 of its order of work: the seven libraries move and take their new names. Nothing else happens here, so that the change can be checked by machine.

## Findings

- Verified on `master`: seven libraries stand beside the executable in `desktop/`: `Abstractions`, `Audio`, `Hud`, `Networking`, `Rendering`, `Ui`, `VectorArt`. Together they hold nearly 3000 source files.
- Verified: about 870 files of `tests/desktop`, 146 of the screenshot tool, 23 of the architecture tests and a few of the benchmarks and the load bots name them. Many documents under `docs/execution/` name their paths.
- Verified: `InternalsVisibleTo` names assemblies, and `LayerDependencyTests`, `AreaDependencyTests`, `RepositoryLayout` and `tools/ci/scope.py` name layers and projects by text. Lists such as the one of `ServerAuthorityTests` hold paths.

## Tasks

1. Move each library with `git mv`: `desktop/Carbon.Desktop.<X>` to `app/Carbon.App.<X>`, project file, root namespace and assembly name with it. `Carbon.Desktop`, the executable, and `Carbon.Desktop.Tests` keep their names and places.
2. Change the names everywhere with a script, not by hand, and put the script's rule into the pull request. `Carbon.Desktop` alone, and `Carbon.Desktop.Tests`, are not touched.
3. Make `app` a layer in the guards with the edges of ADR-221 D3. Every guard that reads `desktop` by name reads `app` too, each with the same strictness as before. Name in the pull request the guards you changed.
4. Put `app/` into the solution files, the CI scope, the labels, `AGENTS.md` (the map and rule 3) and the skills.

## Constraints

- No line of code changes but names, `using` lines and their order, and what a formatter rule demands because a name grew shorter. A change that needs more is a blocker issue.
- The plausible wrong result: a guard that still reads only `desktop/` and passes because it now sees almost nothing. For each guard that scans a folder, say how many files or types it saw before and after; the sum must be the same.
- `InputLibraryBoundaryTests` (prompt 432) passes on an empty scan. Give it, and any other scanning guard you change that has the same gap, an assertion that the scan found something.
- Another: a string that is data. Saved files, log event names, environment variables, mutex and folder names of the player, resource names and the localisation keep their values.
- Another: a test that moves shard or falls out of CI. The number of tests that run is the same before and after, for every suite.
- `app/` may not reference `server/` or `desktop/`. Plant such a reference and see the guard fail.
- Accepted ADRs and the archive keep the old names.
- Push moves and name changes so that every pushed commit builds `Carbon.slnx`.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] `git grep -E "Carbon\.Desktop\.(Abstractions|Audio|Hud|Networking|Rendering|Ui|VectorArt)"` finds only `docs/adr/` and `docs/archive/`.
- [ ] `git log --follow` reaches the history of a moved file of each library.
- [ ] With names undone by the script, the diff against `master` is empty but for the files of task 3 and 4 and the order of `using` lines. The pull request shows the command and what is left.
- [ ] The number of tests of each suite, and of files or types each scanning guard sees, is given before and after.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet build Carbon.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/stale_doc_refs.py --instructions
tools/ci/verify.sh --merge-master
```

## Out of scope

- Taking the screens and menus out of the executable: the next prompt.
- Better names, smaller files, or any repair on the way.
