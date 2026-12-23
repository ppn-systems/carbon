---
name: prompt-author
description: >-
  How to write a numbered execution prompt under docs/execution/ for another
  session to carry out unattended: investigate first, pick the number, scope
  one concern, find every path the work must touch, write a Definition of done
  that can be checked, and never execute it yourself. Use when asked to write,
  draft or plan a prompt ("viết prompt", "soạn prompt") rather than implement
  the change, or when acting as coordinator.
---

# Author an execution prompt

A prompt is executed by an unattended session that cannot ask you anything. It has `AGENTS.md` and the skills, so do not repeat them: write what only your investigation knows. State findings, outcomes and the plausible wrong result, and leave the design to the executor.

## Steps

1. **Investigate, read-only.** Read the code, the skills and the ADRs for the area. Separate what you verified from what you suspect, and name types and methods rather than line numbers (lines drift before the executor starts). Check `git log --oneline origin/master -- <paths>` and earlier prompts for the same area. If you cannot find a cause, do not guess: write a diagnostic prompt whose outcome is the evidence.
2. **One concern per prompt.** Files that many prompts touch get their own prompt, or an explicit `Depends on`, because two prompts editing them in parallel collide:
   - opcode classes and wire guards (`contracts/`, `tests/contracts/Carbon.Contracts.Tests/`);
   - world composition: `AuthoritativeWorld.cs`, `WorldDirectory.cs`, `WorldCommandKind.cs`, `WorldCommandExecutor.cs` under `server/Carbon.Application/World/`;
   - host and client composition: `server/Carbon.Host/Program.cs`, `HostStartupBindings.cs`, `MultiplayerSession*.cs`, `WorldGameplayScene.cs`;
   - schema migrators for SQLite and PostgreSQL in `server/Carbon.Infrastructure/Persistence/`;
   - game data and text: `resources/config/items.json`, `resources/localization/en.ini` and `vi.ini`, the generated files in `docs/balance/`;
   - build and CI configuration: `Directory.*.props`, `.editorconfig`, `*.slnx`, `.github/workflows/`.
3. **Find the declared paths with a method, not from memory.** An undeclared path stops the executor. For the planned change, walk this list and declare what applies:
   - the "files that change together" lists of the area skills (`carbon-packets`, `carbon-handlers`, `carbon-engine-ecs`, `carbon-repo-navigation`);
   - every implementer of an interface you change, including the doubles in `tests/server/Carbon.Host.Tests/` and `tests/desktop/Carbon.Desktop.Tests/Fakes/`;
   - the composition root and the `.csproj` that must reference new code;
   - tests that stop compiling when a signature changes (search for callers), and allowlists or baselines the change must shrink or update;
   - both locale files for any visible text, and the gameplay document in `docs/` that describes the behaviour.

   Declare a glob for a test folder rather than single files when new tests are certain.
4. **Number.** `git fetch origin master`; N is the highest number in `git ls-tree --name-only origin/master docs/execution/` plus one, and above every number on an open prompt branch (`git ls-remote origin "refs/heads/*/[0-9]*-*"`). The folder does not exist until the first prompt, which is number 1. Check again right before committing. Reserve an ADR number and opcode values the same way when the work needs them, and write them in the prompt.
5. **Write** `docs/execution/<N>-<slug>.md` in English from [reference/prompt-template.md](reference/prompt-template.md).
6. **Check your own prompt.**
   - Each Definition of done item names something observable: a status, a field value, a test by name, a command's result. Not "works" or "no regressions".
   - Tasks, Definition of done and existing tests agree. Run every search the Definition of done relies on against `master` now, and check the planned design against the architecture tests that guard the area.
   - No item pins a line count, a method count or the text of one source file. Ask for a structural or behavioural assertion.
   - Constraints name the ADRs and rules by number and the most plausible wrong fix.
   - Verification commands are single-solution or single-project commands, in the order to run them.
   - Nothing in the prompt restates `AGENTS.md`.
7. **Commit** on `<type>/<N>-<slug>` cut from freshly fetched `origin/master`: `docs(execution): prompt <N> — <subject> [exec/<N>]`. Push the branch.
8. **Never execute the prompt you wrote**, and never edit a prompt that has been executed. A flawed prompt is replaced by a new number.

Report the prompt path, a two-sentence summary and what you left out of scope.
