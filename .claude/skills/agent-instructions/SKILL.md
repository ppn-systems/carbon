---
name: agent-instructions
description: >-
  Rules for editing AGENTS.md and the skills. Use when adding or changing a
  skill, or when a change makes an instruction wrong.
---

# Maintaining the agent instructions

- **Write rules, not a map of the code.** Do not name types, methods, files, tests or line numbers that a search would find; they go stale and cost tokens. Name one only when it is the rule itself: a command, a folder, a naming pattern, a fixed value.
- **Keep it short.** Every line is paid for each time the file loads, and every description in every session. Leave out what the model already knows, what the build or a test reports clearly by itself, and what another file says.
- **State the rule, then the reason in a clause** when it is not obvious. Say when no test catches a violation; those lines matter most.
- **One home per rule.** Core rules go in `AGENTS.md`, decisions in ADRs, area rules in that area's skill, role procedures in the role's skill, rarely needed detail in a `reference/` file. Elsewhere, point to it.
- **Never renumber the core rules.** Tests and ADRs cite the numbers.
- **Fix a wrong instruction in the PR that found it.** Code and tests win, except against core rules and accepted ADRs. A feature PR touches these files only when it changes a rule.
- English, plain sentences, no secrets, no personal data, no invented examples.

## Format

- `.claude/skills/<name>/SKILL.md` with `name` equal to the folder and a folded `description` (`>-`): what it covers and when to use it, in words a task would contain.
- Every skill has a row in the table in `AGENTS.md`.

A PR of these files alone starts no CI run, so check them yourself:

```bash
python3 -I tools/audit/stale_doc_refs.py --instructions
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```
