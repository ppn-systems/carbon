# 300 — A rule holds on every way to it

> **Type:** fix
> **Scope:** server, engine, desktop
> **Depends on:** none
> **ADR:** none (ADR-028, ADR-103 and ADR-123 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Networking/Player/InventorySession.cs`
> - `server/Carbon.Application/World/Actions/PlayerActionService.cs`
> - `server/Carbon.Application/World/WorldBoss/**`
> - `engine/Carbon.Economy/WorldBoss/**`
> - `engine/Carbon.Items/Repair/**`
> - `resources/config/repair.json`
> - `docs/farming.md`, `docs/combat.md` or the documents that hold these rules today (a sentence each)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tests/engine/**`

## Context

Four rules are right on the usual way and missing on another one. Each was followed through the code on master 7827b29a.

- **Crafting from a chest.** The server takes materials from the bag and from chests in reach (ADR-123). The crafting window counts both (`CraftPlan` adds `CountInStorage`) and makes the button live. `InventorySession.TryCraftRecipe` then counts the bag alone, returns false and sends nothing; `CraftingTab` drops the answer. A player with the materials in a chest presses Make and nothing happens, without a word.
- **A root and a dash.** `slimed` is a root ("You cannot move until it wears off."). Walking obeys it. `PlayerActionService.UseSkill` asks rank, cooldown, mana and stamina, then moves the body for a `DashStrike` skill, so a rooted player leaves the spot.
- **The species of the world boss.** `WorldBossService` keeps the announced boss, and each unpaid claim its species, as an index into a list of `world_boss.json`, which can be reloaded while the server runs. With a shorter list the tick throws again and again, after the claims were added; with another order a different monster rises than the one announced.
- **Water for wood.** The durability of a watering can is its water. `repair.json` holds it in the wood family, so a half empty can is a damaged item: the repair window sells water for wood or gold, far from any water. `RepairTable` refuses to load when an item with durability has no family.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1.** Whether the materials suffice is asked by the window before the press and by the server after it, and not a third time in between: the material check leaves `TryCraftRecipe`. If the server's refusal of a craft is told nowhere on the client, it becomes a notice with the words that exist for missing materials.
- **D2.** A body that is held still does not dash. The rule stands beside `StatusFold.HoldsStill` in the engine and is asked in `UseSkill` before stamina, mana and cooldown are spent. Other skills work while rooted. The refusal is told as the other refusals of a skill are.
- **D3.** A boss is remembered by the id of its monster, in the running event and in a claim, never by a place in a list. What the claim needs to pay is found in the table of the day by that id. If the species has left the list, the announced boss still comes and goes, and the reward is paid without the two parts that belong to the species.
- **D4.** `repair.json` names the items that wear but cannot be repaired (`notRepairable`); the loader wants every item with durability in exactly one place. The watering can is the first. `TryQuote` answers `NotRepairable`, so window and server agree.

## Tasks

1. Red tests first, each failing on today's code for the reason named:
   - an empty bag and storage totals that cover the recipe: the craft request is sent;
   - a rooted player uses each dash skill: no step, no mana, no stamina, no cooldown; a rooted player uses a skill without a dash: it works;
   - a boss with the last species is announced, the list gets shorter, and in another case is turned round: the announced monster rises, the turn ends once, each fighter is paid once;
   - a claim that waits over the reload is paid;
   - a half full can: `NotRepairable` at the station and at the blacksmith; an item in both lists, and one in none, refuse the config by name.
2. D1 to D4, one commit each, with the old code gone in it.
3. The sentences in the documents.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once.
- No compatibility with older versions. No forwarding member, no interface with one implementation.
- No wire change. If the form in which a claim is stored must change, change it; new worlds are accepted, say so in the pull request.
- No new allocation in the tick. Zero warnings, no suppression.
- Other branches edit `InventorySession.cs` (166) and `AuthoritativeWorld*.cs` (165, 286): keep your edits there to the lines you need.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every test of task 1 failed before its fix and passes after it; the pull request says how each failed.
- [ ] `git grep -n "_bossSpecies\|claim.Species" -- server` finds no index into a list.
- [ ] No existing assertion got weaker; one that held the old material check in the session is replaced and named.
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

- The division of `WorldBossService` (206), `PlayerActionService` (200) and `InventorySession`.
- New ways to fill a can.
- Faults you find beside these: list them in the pull request, do not repair them.
