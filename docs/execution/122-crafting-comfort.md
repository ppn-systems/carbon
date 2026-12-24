# 122 — Favourites, pinned recipes and where to find materials

> **Type:** feat
> **Scope:** `desktop`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `desktop/**`
> - `tests/desktop/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

A player cannot protect items from bulk actions, follow a recipe, or learn where a material comes from.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Part 1, client only.
(a) Favourites: mark by item id with a modifier click in the bag, save per character on the client, show a small star. TradeBasket sell-all, 'store matching' and quick stack skip favourites. Selling, dropping or destroying one by hand asks once.
(b) Pinned recipes: at most 3 per character, saved on the client. A compact tracker under the quest tracker shows have/need, gold fee and station, with one toast when a recipe becomes craftable. Recompute only when the inventory changes; no allocation per frame.
(c) Source lines: one 'Found' line in vi and en for every raw material, naming place or monster and never a rate. Show it in the tooltip and on the missing-material row. For a crafted ingredient, a click selects its recipe. A test checks that every raw ingredient of a recipe has a line and that the source it names exists in props, loot, farming, fishing or traders.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each rule and limit in the decisions has a test that fails when it is broken; what no test can show (look, sound) is described with captures or figures.
- [ ] The PR lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Using items from chests (prompt 123).
