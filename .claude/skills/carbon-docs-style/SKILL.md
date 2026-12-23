---
name: carbon-docs-style
description: >-
  How to write documentation in Carbon: which language for which reader, when
  an ADR is needed, how to number, structure, amend and supersede one, and
  which documents must follow a gameplay change. Use when writing or editing
  a README, a file under docs/, an ADR, or player-facing text guidance. For
  AGENTS.md and skills use agent-instructions; for prompts use prompt-author.
---

# Documentation

## Language

| Text | Language |
| :--- | :--- |
| Code comments, XML docs, `docs/`, READMEs | English |
| ADRs | English preferred; Vietnamese is accepted, with technical terms in English |
| `README.vi.md`, `docs/modding/README.vi.md` | Vietnamese, kept in step with the English file |
| Player text | `resources/localization/en.ini` is the source, `vi.ini` natural Vietnamese; rules in `resources/localization/README.md` |

## Architecture decision records

Write one before the change for: a wire or save format change, a new dependency, a new project or layer edge, a change to the data stores, or a gameplay system whose rules others will build on. A bug fix or a tuning change does not need one.

- File: `docs/adr/ADR-NNN-<kebab-title>.md`. NNN is the next free number, zero-padded; check `origin/master` and open branches. `AdrNumberingGuardTests` rejects duplicates, and CI does not run it for a docs-only PR, so run the contracts tests yourself.
- Header: `# ADR-NNN: <Title>`, then a list with **Date**, **Status** and **Scope**, and **Amends** with links when it changes an earlier one.
- **Context**: the problem and the facts, briefly.
- **Decision**: numbered points `D1`, `D2`, ... so that code and tests can cite them. Exact values, names and limits.
- **Alternatives considered**: when there was a real choice, and why it lost.
- **Consequences**: what gets better, what it costs, what becomes incompatible.

Status is `Proposed`, `Accepted` or `Superseded by ADR-NNN`. Only the owner accepts an ADR; an agent writes `Proposed` unless the owner has already decided. Do not rewrite an accepted decision: write a new ADR that amends it, and add a pointer in the old one's status line.

After adding an ADR, update the range in `docs/README.md` and the index in `ARCHITECTURE.md`.

## Keeping documents true

- A PR that changes behaviour updates the document that describes it (`docs/README.md` is the index). Numbers that live in `resources/config/` are linked, not copied, unless the document exists to explain them.
- Files in `docs/balance/` other than its README are generated; run the tool instead of editing.
- State current facts. History belongs in ADRs and `docs/archive/`.
- Use relative links and real paths. `python3 -I tools/audit/stale_doc_refs.py` reports references that no longer exist.
- No empty files, headings without content, or plans presented as features.
