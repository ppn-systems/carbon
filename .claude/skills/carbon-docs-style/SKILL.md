---
name: carbon-docs-style
description: >-
  Rules for documentation and ADRs: language, when an ADR is needed, its
  structure, and keeping documents true. Use when writing a README, a file
  under docs/, or an ADR.
---

# Documentation

- English for code comments, `docs/` and READMEs. ADRs may be Vietnamese with English technical terms. Keep a `*.vi.md` file in step with its English original.
- A PR that changes behaviour updates the document that describes it.
- State current facts; history belongs in `docs/adr/` and `docs/archive/`. `LivingDocumentTests` reads every other document.
- A number has one home: name the config key or constant, and do not count things. A number that is itself the rule and stands nowhere else stays.
- A fact stands in one document; the others link to it.
- One form for each name in backticks: a path from the root, `<Type>.<Member>`, `<file>.json:<key.path>`, `CARBON_<NAME>`, `/<command>`, a packet as `<Name>` (`<0x0000>`). What is not in the repository is plain text.
- Name a keyboard key by its `GameAction`; default letters stand only in `docs/art/hud-ui.md`.
- A picture under `docs/screenshots/` is shown by a document, or deleted.
- Do not edit generated reports; run their tool.
- No empty files, headings without content, or plans presented as features.

## ADRs

Write one before a change to the wire, save format, dependencies, layers, projects or data stores, and for a gameplay system others will build on. Not for a bug fix or tuning.

- `docs/adr/ADR-NNN-<kebab-title>.md` with the next free number; check `origin/master` and open branches. CI does not run for docs-only PRs, so run the contracts tests yourself (they reject duplicate numbers) and the architecture suite.
- Header with **Date**, **Status**, **Scope**, and **Amends** when it applies. Then **Context**, **Decision** (points `D1`, `D2`, ... with exact values), **Alternatives considered**, **Consequences**.
- Status is `Proposed`, `Accepted` or `Superseded by ADR-NNN`. Only the owner accepts.
- Never rewrite an accepted decision. Amend it with a new ADR and add a pointer to the old one.
