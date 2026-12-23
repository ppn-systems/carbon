---
name: agent-instructions
description: >-
  How to change AGENTS.md and the skills under .claude/skills without making
  them stale, duplicated or unloadable: what belongs in them and what does
  not, where each kind of rule lives, the format rules, and the check to run.
  Use when editing AGENTS.md or any skill, when adding a skill, when a change
  makes an instruction wrong, and when deciding whether a pull request needs
  to touch the instructions at all.
---

# Maintaining the agent instructions

## What these files are for

They hold what an agent cannot get from the code near its task: rules no test enforces, the files that must change together, how to work in this repository. They are not documentation of the code, and agents follow them even when they are wrong. So:

- **Do not restate code.** No packet lists, invented example types, opcode values, config inventories or "added in PR N" notes. Name the file, type or test that holds the truth and say what to do with it. Point to a real file as the example instead of writing a sample.
- **A feature PR normally does not touch these files.** It does when it changes a rule or a "files that change together" list, adds a trap worth one line, or renames something a file names.
- **An instruction that turned out wrong is fixed in the same PR** that found it. When an instruction disagrees with the code or a test, the code wins. The exceptions are the core rules of `AGENTS.md`, accepted ADRs and security rules: there the code is wrong, so report it.

## Where things live

| Kind | Place |
| :--- | :--- |
| Core rule for every session | `AGENTS.md`, numbered. Tests and ADRs cite the numbers, so never renumber. |
| Architecture decision and its reasons | an ADR in `docs/adr/` |
| Rules and coupled files of one area | that area's skill |
| Procedure for a role (author, execute, review, orchestrate) | that role's skill |
| Detail that only some tasks need | a `reference/` file, linked from the skill with a sentence saying when to read it |
| How a gameplay system behaves | `docs/*.md` |
| How to use a tool or a data folder | the README next to it |

One home per rule. Elsewhere, point to it by skill name, rule number or ADR number.

## Writing

- English. State the rule, then the reason in a clause when it is not obvious. A reason lets the reader handle the case the rule did not foresee.
- Plain sentences. No capitals for emphasis; reserve "never" for rules without exceptions, and say what to do instead.
- If a test enforces the rule, name the test. If nothing enforces it, say so: those are the lines that matter most.
- Prefer a type, file or folder over a line number.
- Mark what you could not verify, especially behaviour of Nalix, whose source is not in this repository.
- No secrets, no personal data, no model identifier except the worker-model rule in `prompt-orchestrate`.

## Format

- `AGENTS.md` stays at the repository root under that name: `RepositoryLayout` locates the root by it. Keep it short; it is paid for in every session.
- A skill is `.claude/skills/<name>/SKILL.md` with YAML front matter: `name` equal to the folder name (lowercase letters, digits, hyphens) and a folded `description` (`>-`) of 40 to 1024 characters that says what the skill covers and when to use it, in words a task would contain. The description is all an agent sees when it decides whether to load the skill.
- Most important rules first. References are one level deep.
- Every skill has a row in the table at the end of `AGENTS.md`.

## Check before you push

CI does not run for a change that touches only these files. Run:

```bash
python3 -I tools/audit/stale_doc_refs.py --instructions
```

It fails when a path, link, type, member or command file named here does not exist, when front matter is malformed, or when the skill table and the folders disagree. A name that is real but external goes in the script's `EXTERNAL_NAMES`; a name you cannot place there honestly is a mistake in the text.

For a larger rewrite, give a fresh session a realistic task with the old and the new text and compare what it does. An instruction is worth its place only if behaviour changes.
