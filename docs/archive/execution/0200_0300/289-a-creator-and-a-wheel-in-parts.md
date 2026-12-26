# 289 — A creator and a wheel, in parts

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** 164 part 3 (the branch that never runs is gone from creative mode and the wheel)
> **ADR:** none (ADR-026, ADR-078, ADR-082, ADR-111 and ADR-130 keep their rules)
> **Declared paths:**
> - `server/Carbon.Application/World/Creative/**`
> - `server/Carbon.Application/World/LuckyWheel/**`
> - `server/Carbon.Application/World/Commands/**` (the count of waiting requests only)
> - `server/Carbon.Application/World/Hosting/IGameModes.cs`, `server/Carbon.Application/World/Hosting/ICreativeMarks.cs`
> - `server/Carbon.Application/World/AuthoritativeWorldDependencies.cs`
> - `engine/Carbon.Items/Creative/**`, `engine/Carbon.Items/Catalog/ItemRules.cs` (a fresh stack only), `engine/Carbon.Items/Containers/InventoryDraft.cs` (D6)
> - `engine/Carbon.Economy/LuckyWheel/**`, `engine/Carbon.Progression/Modes/**`
> - `engine/Carbon.Simulation/ECS/Components/Creative*.cs`
> - `tests/engine/Carbon.Items.Tests/**`, `tests/engine/Carbon.Economy.Tests/**`, `tests/engine/Carbon.Progression.Tests/**`, `tests/engine/Carbon.Simulation.Tests/**`
> - `tests/server/Carbon.Host.Tests/**`, `tests/shared/TestWorld.cs`
> - Caller edits only: `server/Carbon.Application/World/AuthoritativeWorld*.cs`, `WorldDirectory.cs`, `Admin/WorldAdminCombatService.cs`, `Deeds/AchievementRecorder.cs`, `server/Carbon.Host/Program.cs`, `docs/architecture.md`

## Context

`CreativeModeService` (about 550 lines, 18 constructor parameters) and `LuckyWheelService` (about 410, 13) each hold several duties:

- **Creative:** who may be creative (on entry, and when the singleplayer cheat lock changes, which also ends god mode when cheats are locked); what a change of mode does to a player (two trait flags, the component, full health, vitals, needs and breath, the collider, the height of the jump, derived stats, the achievement mark, the codex); the three hands on the bag (put into a slot, add to the bag, clear it); flight.
- **The bag rules are written by hand** in one long `switch`: adding merges and places stacks as `InventoryDraft.Add` already does, and a new stack with full durability is built here and again in the wheel's prize.
- **The wheel:** the queue of waiting spins with its count per connection (`ReleaseLuckyWheelSlot` is a copy of `WorldCommandQueue.ReleaseSlot`); who may spin and whether the fortune teller is in reach; the refusals that depend on wheel, bag and purse; the draw; the reward; what the player is told.
- There is **no pity and no journal of its own**: a free spin is a creative spin, and the record of a payment is the wallet's `CurrencyReason.LuckyWheel`. Do not add either.
- `LuckyWheelTable.CheckSpin` is asked by the client's window too. It stays where it is. The client references `Carbon.Economy` too (vendors, festivals) but nothing in it uses the odds, which are never sent to it.
- The access policy is set after the worlds are built: `Program` calls `WorldDirectory.ConfigureAccessPolicy`, which calls each world's, which calls the service's, although `AuthoritativeWorldDependencies` already has the four values.
- Entry tells the achievement ledger twice whether a player is creative: through `ICreativeMarks` and again by `Achievements?.SetCreative` in the world.
- `IGameModes` and `ICreativeMarks` have one implementation and one consumer each. The creative bag asks `PlayerTradeTable.IsBagFrozen`, which `WorldCommandExecutor` has asked already (`IsBagCommand`, then `BagLocks.IsBagFrozen`, which asks the same table and more).

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **Delivery.** Two pull requests, one after the other, each by one session on one branch: (1) the wheel, (2) creative mode. The first message of your session names your part; without one do the first that is not on master yet.
- **D1, the wheel's payment is one engine rule** in `engine/Carbon.Economy/LuckyWheel`: from table, odds, a draft of the bag, the purse, the number of spins, whether the player is creative and a random stream it answers the refusal or the wedges, the gold, the diamonds and the changed draft. It uses `CheckSpin`. It has two steps, because the server asks for the fortune teller between them: first "is there a wheel, and what do so many spins cost", then the payment. The order of refusals, the key of the draw and the number of draws stay. The nonce steps once per accepted spin: the server makes the stream with the next nonce and keeps that nonce only if the spin was accepted.
- **D2, the wheel on the server** is: the waiting spins; the fortune teller in reach (if `NpcReach` or a class of prompt 199 already answers it, ask that, keeping the wheel's own errors); one spin (player, lock, reach, rule, draw); and applying its result to bag, purse and messages.
- **D3, one count of waiting requests per connection** in `World/Commands`, used by `WorldCommandQueue` and by the wheel's queue. Both keep their limit and their answers.
- **D4, who may be creative is one pure rule** in `engine/Carbon.Progression/Modes`: from singleplayer, cheats allowed, the world's mode, whether the role allows it and the saved traits it answers creative and flying; a second method answers a change of the cheat lock or a requested mode: forbidden, nothing to change, or creative and flying for each player. God mode ends with the lock as today. On the server one class holds the policy and asks the rule.
- **D5, how a flyer's body differs is an engine rule** beside `CreativeColliders`: the collider and the jump for flying and for walking again. The server applies it.
- **D6, the creative bag is an engine rule** in `engine/Carbon.Items/Creative`: three methods on a draft of the whole inventory, answering invalid or the draft (`CreativeInventoryOp` stays on the server: `Carbon.Items` does not reference its project). `InventoryDraft` gets one member that sets a slot and one that gives the same draft over its first slots only; adding uses `InventoryDraft.Add` over the bag slots, so it never merges into an upgraded or enchanted stack. `ItemRules.FreshStack(itemId, quantity)` builds the stack for creative and for the wheel's prize; use it if it exists already.
- **D7, creative on the server** is: the policy (D4), the switch of one player, the hand on the bag, and flight. Changed slots are told in slot order; a slot that was set is told even if it held the same, as today. The second check for a frozen bag goes; the executor's stays. `IGameModes` and `ICreativeMarks` go, and so does the second mark at entry, after you have checked that the first one reaches the same ledger there.
- **D8, a world is born with its policy.** `Program` builds the role tracker before the worlds and passes mode, default mode, cheats override and roles as `required` dependencies (ADR-130 D5); test defaults live in `TestWorld`. `ConfigureAccessPolicy` goes on all three layers. The default mode can still change later, through `EnforceSingleplayerGameModePolicy`.
- **D9, narrow constructors**: at most seven parameters per class; a class takes what it calls. Nothing on the wire, in a store or in a config file changes.

## Tasks

Pull request 1:
1. On the old code, tests through the queue for each refusal and their order (two refusals at once: the first wins), for the messages and purse after a spin with gold, diamonds and items, and for a fixed key and nonce giving fixed wedges. Extend `LuckyWheelWorldTests` and the scripted run; do not repeat them.
2. D1 with table tests in the engine, then D3, then the classes of D2, each commit deleting what it replaces.

Pull request 2:
1. On the old code: a table over D4's inputs on a real world (entry and each change of the lock); the three bag operations (full bag, partial stack, equipment slot, unknown item, quantity zero and over the stack, open trade through the queue) with the messages; flight on and off in mid-jump.
2. D4, D5 and D6 with their table tests, then D7 one class at a time, then D8. `CreativeModeServerTests`, `PrivilegeEndsWithRoleTests` and the scripted run set the policy of a running world. Only entry asks for mode and roles, so there the call goes, or the world is born with that policy; their expected results stay.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation.
- The server stays authoritative: odds and weights stay in `Carbon.Economy`, no code under `desktop/` uses them or the new payment rule, and the client learns only what the spin's answer tells today.
- No allocation on the tick beyond what a spin allocates today.
- The world's lock is held where it is held today; say so where a class expects it.
- Zero warnings, no suppression, no new package, project or project reference.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `World/Creative`, `World/LuckyWheel` or a new engine folder has more than 200 lines or more than seven constructor parameters; `CreativeModeService` and `LuckyWheelService` are gone.
- [ ] (2) `git grep -nE "ConfigureAccessPolicy|IGameModes|ICreativeMarks"` finds nothing in `server`, `tests` and `docs/architecture.md`.
- [ ] (1) `git grep -n "ReleaseLuckyWheelSlot"` finds nothing, and the count of waiting requests is written once.
- [ ] The tests written first were green on the old code and are green on the new code; the text of the scripted run is equal before and after, but for the order of slots of one creative command (D7); list such lines.
- [ ] Each engine rule has a test that fails when the rule is broken; say how you tried it.
- [ ] No existing assertion got weaker; the numbers of `WorldCompositionTests` are equal or lower.
- [ ] The pull request shows types and lines before and after, and what was not run.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The client's windows, catalog and creative pick; prices, weights and prizes; who has `command.gamemode`; what creative players are spared in other services. Faults you find: list them in the pull request, do not repair them.
