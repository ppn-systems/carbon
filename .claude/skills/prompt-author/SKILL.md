---
name: prompt-author
description: >-
  How to write a numbered execution prompt under docs/execution/ for another
  session. Use when asked to write or plan a prompt ("viết prompt", "soạn
  prompt") rather than implement, or when coordinating.
---

# Author an execution prompt

The executor works unattended and cannot ask. It has `AGENTS.md` and the skills, so write only what your investigation adds: findings, outcomes and the plausible wrong result. Leave the design to the executor.

1. **Investigate, read-only.** Separate verified from suspected. Name types and methods, not line numbers. Check earlier prompts and recent commits for the area. If the cause is unknown, write a diagnostic prompt whose outcome is the evidence.
2. **One concern per prompt.** Prompts that edit the same shared file (opcodes, composition roots, the database schema, item data, locale files, build and CI configuration) collide: give that work its own prompt or a `Depends on`.
3. **Find the declared paths by searching, not from memory.** An undeclared path stops the executor. Include implementers and doubles of changed interfaces, callers, project files, composition, allowlists, locale files and documents. Use a glob for new tests.
4. **Number.** `git fetch origin master`; N is one above the highest prompt on `master` and on any open prompt branch, starting at 1. Check again before committing. Reserve ADR numbers, opcodes and schema version numbers the same way and write them in the prompt.
5. **Write** `docs/execution/<N>-<slug>.md` in English from [reference/prompt-template.md](reference/prompt-template.md).
6. **Check it.**
   - Every Definition of done item is observable: a status, a value, a named test, a command's result.
   - Tasks, Definition of done and existing guards agree. Run now every search the prompt relies on.
   - Nothing pins a line count or source text, and nothing restates `AGENTS.md`.
7. **Commit** on `<type>/<N>-<slug>` from fresh `origin/master`: `docs(execution): prompt <N> — <subject> [exec/<N>]`. Push.
8. **Never execute your own prompt or edit an executed one.** A flawed prompt is replaced by a new number.

Report the path, a two-sentence summary and what is out of scope.
