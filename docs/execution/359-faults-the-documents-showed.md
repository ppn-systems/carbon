# 359 — Faults the documents showed

> **Type:** fix
> **Scope:** engine, server, desktop, resources, tests
> **Depends on:** 346 part 2 (merged)
> **ADR:** none new; one dated line in ADR-088 (D1) and in the ADR that orders a rift's stores (D2)
> **Declared paths:**
> - `engine/Carbon.Economy/Loot/**`, `engine/Carbon.Economy/Config/**`, `engine/Carbon.Items/Crafting/**`
> - `server/Carbon.Application/World/{Persistence,Rift,Treasure,Weather,Combat,Commands}/**`, `server/Carbon.Application/World/{AuthoritativeWorld,WorldTransfers}.cs`, `server/Carbon.Host/Lifecycle/HostExitCodes.cs`
> - `desktop/**` (only the festival hat, D8)
> - `resources/config/{economy,recipes}.json`, `examples/mods/**` (the same fields)
> - `tools/balance-sim/**`, `docs/balance/**` (only if D4 changes a report)
> - `docs/gameplay/**`, `docs/world/**`, the two ADR lines, `tests/**`

## Context

While the documents were compared with the code (pull request 828), and in earlier prompts, faults were found and written down but not repaired. This prompt repairs those that hold.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request; where a fault is not real, show why and leave the code.

## Decisions

- **D1. A treasure map is not lost by a move.** `AuthoritativeWorld.FlushTransferredPlayerAsync` stores the hunts, then the character. When the hunts fail, `WorldTransfers` marks the player dirty in the world they arrived in, and that world saves the bag without the map although no hunt is stored. After a failed hunt flush the character's bag must not be stored by any world until the hunt is, as ADR-088 says for a normal flush. Use the ledger of owed saves that exists; no second mechanism.
- **D2. A rift pays once.** `RiftProgressSaves.SaveAsync` swallows a failed store, and `WorldSaveOrder` then stores the bags it paid into, so after a restart the day's reward can be earned again. A character whose day count is not stored is held back like one whose hunt is not stored (same rule for an exchange in the batch). Others are saved as before: one failing store must not stop the saves of the world. The trader's stock stays as it is: goods bought are worth keeping even if the stock forgets the sale; say so in a comment at that place.
- **D3. No distance bonus.** Nothing ever passes `LootContext.DistanceTier`, so `distanceBonusPercentPerTier` and `maxDistanceTier` do nothing. Remove the parameter, the configuration members, the keys and their tests. No payment changes.
- **D4. No recipe levels.** `unlockLevel` and `skillLevel` of a recipe are locked out by ADR-080 and nothing on the server reads them. Remove them with `CraftContext`'s character and skill level, `CraftError.SkillTooLow` and, if nothing else needs it, `CraftingSkill`. A document that still names one is refused, as every unknown field is. `CraftPlanner` of the simulation ranks recipes by `UnlockLevel`: rank them by the stage or tier of what they make. If a report changes, commit it and give the numbers; more than two percent on any gate means the ranking is wrong.
- **D5. One name for the open level.** `LootEntry.AllowsLevel` compares with a literal 100; it takes the constant that monster definitions use, or a constant of its own in the same place if the layers do not allow it.
- **D6. An exit code that says everything.** The sentence of `HostExitCode.TerrainMismatch` names the generator version too.
- **D7. Server faults.** (a) A monster killed by lightning goes through the same death as any other, so a crypt warden gives its chest free. (b) A command that reaches the queue of a world after that world closed is answered with a refusal, never left unanswered.
- **D8. The festival hat sits on the head.** It stays where the body was when a slime hops, and floats above one that is flattened. It follows the top of the drawn body.
- **D9. Two tests that fail by chance.** `SlowSignInLiveTests` signs the same account in twice at the same time; `MenuRestRecordTests.Profile_RandomizeClick_ChangesTheLook` fails when a random roll gives the same look. Remove the chance, not the claim. No retry and no longer wait.

## Tasks

1. For D1, D2, D7 and D8 first a test that fails on master, then the repair.
2. One commit for each decision.
3. Correct the living documents that describe the old behaviour (`docs/world/treasure.md`, `docs/gameplay/economy.md`, `docs/gameplay/rifts.md`).

## Constraints

- No wire change. No change of the database.
- No statement or test is weakened to pass.

## Definition of done

- Every decision has a test that fails without its repair, or, for D3 to D5, a guard or a loader test that refuses the old field.
- `Carbon.Architecture.Tests` and the full gate are green, zero warnings.
- The pull request lists each fault with its cause, its repair and its test.

## Verification

- `tools/ci/verify.sh --merge-master`
- The harness tests of worlds, saves and rifts with a store that fails.

## Out of scope

- Shrines known by tile without their world (needs a wire change).
- Whose waystone may be used: any, as documented.
