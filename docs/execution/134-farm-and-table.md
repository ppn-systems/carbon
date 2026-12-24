# 134 — Dishes, bedrooms and sprinklers pay off

> **Type:** feat
> **Scope:** `resources`
> **Depends on:** none
> **ADR:** ADR-125
> **Declared paths:**
> - `resources/config/**`
> - `resources/art/**`
> - `engine/Carbon.Maps/**`
> - `engine/Carbon.Survival/**`
> - `server/Carbon.Application/World/**`
> - `desktop/**`
> - `contracts/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Cooking a fine dish, building a bedroom and running a farm bring little.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Three parts. ADR-125 covers sprinkler and bedroom (it amends ADR-103 and ADR-046 D4).

Part 1, dish buffs.
- Use the existing grantsStatusEffect path (ADR-029). Four new statuses: 'vigor' (health regeneration x1.25), 'second_wind' (stamina regeneration x1.25), 'light_step' (move speed x1.05), 'focus' (damage x1.04). Existing hearty_meal stays the strongest.
- One food buff at a time: a status group 'meal' that includes hearty_meal; a new meal replaces the old one, whichever is stronger. It persists over logout and is cleared by death.
- Durations: simple dishes 5 min, fine 10 min, lavish 15 min. Raw food, bread, berries and raw fish give none. Map every cooked dish in items.json (stew, fish stew, soups, salad, meat pie, farmhouse stew, arcane pie, roast meat) to one buff; the moonflower elixir gets 'focus'.
- Tooltip shows buff and minutes. Icons as vector art, text in vi and en.
- Balance test: no meal raises kill speed or survival by more than 5%. Meals are not eaten in duels or wars beyond today's rule.
- Mood stays as it is: do not remove it here.

Part 2, bedroom.
- Remove the x1.25 stamina literal (AuthoritativeWorld.TickAndAoi.cs). Add bedroomRestBonus 0.5 to needs.json and add it to RoomRestBonus while sleeping in a bed in a bedroom.
- Correct the 'Smart Tiles' line in docs/building.md; check its Workshop and Kitchen claims against the code at the same time.

Part 3, sprinkler.
- 'sprinkler': 2 iron_ingot, 4 stone chunks, 1 rope; waters the 8 tiles around it. 'steel_sprinkler': 2 steel_ingot, 1 mana_crystal; waters 5x5. Built with the hammer, Overworld soil only, at most 8 per character, serves plots of its owner and of players the owner trusts.
- Nothing on the tick. Growth is worked out from saved times: a covered plot counts as watered from the moment the sprinkler stood. Settle growth of the covered plots when a sprinkler is built, demolished or destroyed. Growth stays correct when the chunk was unloaded and while the owner is away; the client shows the same wet state through the existing plot sync.
- FarmingEconomyTests (40% of hunting at level 10) must still pass; if not, raise the cost or lower the prices of produce, not the test.
- Branch feat/110 edits structures.json and StructureCatalog: add, do not reorder. Vector art, small spray animation, wet soil.

Stays out: automatic harvesting and planting.

## Tasks

1. Build every part of the decisions, in their order.
2. Update the documents that describe the changed behaviour, and both languages for each new text.
3. Write ADR-125 before the code it covers and mark it Accepted (the owner delegated the decision).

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
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
