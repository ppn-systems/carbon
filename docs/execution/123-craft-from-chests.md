# 123 — Craft and build from nearby chests, quick stack

> **Type:** feat
> **Scope:** `server`
> **Depends on:** none
> **ADR:** ADR-123
> **Declared paths:**
> - `server/Carbon.Application/World/**`
> - `server/Carbon.Handlers/**`
> - `contracts/**`
> - `desktop/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Every craft starts with carrying items from chests to the bag.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Part 2, ADR-123 first (wire change).
- Take from the bag first, then from WoodChests within 8 tiles on the same floor level that this player may open. Reuse the ChestService permission check; do not write a second one.
- A chest in a Storeroom counts for any station or build site within 16 tiles.
- Never use CryptChest, village chests, the guild vault, or a chest another player has open.
- Take only plain stacks: no durability loss, enchant, gem or forge level. Order chests by distance, then coordinates.
- Outputs go to the bag. If the bag is full, nothing is taken.
- Bag and chest chunks save together through the existing exchange marking (MarkExchanged); a failed save must neither duplicate nor lose items.
- One S2C packet carries item id and total of reachable storage. Send it when the crafting or build window opens and when a reachable chest changes while it is open, at most twice a second. Rows show 'bag + storage'.
- Refuse while the bag is locked (trade, vault commit).

Part 3: a 'quick stack nearby' request, rate limited, uses the same reach and rights. It moves bag stacks (not hotbar, not the favourites the client lists as excluded slots) only into chests that already hold that item, and replies with the number moved.

Tests: rights refused, a crash between bag and chunk save, two players crafting from one chest in the same tick.

Stays out: furnaces fed from chests, conveyor automation, crafting skill levels.

- Prompt 122 (favourites, pinned recipes, source lines) edits the same crafting window at the same time. Do the server part first and the window last, after merging master.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-123 before the code it covers and mark it Accepted (the owner delegated the decision).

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
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
