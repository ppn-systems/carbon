# 200 — Swing, skill, potion and scroll are one class each

> **Type:** refactor
> **Scope:** server, engine
> **Depends on:** bag-told-by-one-class, progression-rules-one-home, weights-and-enchant-parts, and through them 164, 165, 168, 171 and 193.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `server/Carbon.Application/World/Actions/**`
> - `server/Carbon.Application/World/Combat/**`
> - `server/Carbon.Application/World/Needs/**`
> - `server/Carbon.Application/World/Progression/**`
> - `server/Carbon.Application/World/Props/PropHarvestCommandService.cs`
> - `server/Carbon.Application/World/Replication/PlayerStatsSnapshotBuilder.cs`
> - `server/Carbon.Application/World/WorldComposition.cs`
> - `engine/Carbon.Progression/Skills/SkillStrikePower.cs`
> - `tests/server/Carbon.Host.Tests/**`
> - `tests/engine/Carbon.Progression.Tests/**`
> - `tests/architecture/Carbon.Architecture.Tests/GameplayEntropyGuardTests.cs`

## Context

`server/Carbon.Application/World/Actions/PlayerActionService.cs` (about 1,050 lines) does everything a player does with the main button: swing, shot, skill, potion, meal, scroll, firework, recall and kit. It also holds the rule when each is allowed. Its constructor has 18 parameters. Three of them are optional with a silent replacement (`SkillBookCatalog.Embedded`, `ProgressionConfig.LoadShippedDefaults()`, no status effects at all), so a missing part is not seen. It asks the rest of the world through `IPlayerActionContext`, an interface of which five members have the body `=> false`. Its private methods `IsCooldownReady` and `StartCooldown` copy the class `AbilityCooldowns`. The numbers of the cooldown slots are constants of this class, and `CooldownLedger`, `PlayerStatsSnapshotBuilder` and `PropHarvestCommandService` read them from here. The damage and the critical chance of a skill are a pure rule in the middle of `UseSkill`. A test of a potion has to build weapons, skills and projectiles too.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- The order of checks stays and is written once, in `PrimaryAction` (`World/Actions`): alive, item in the hand, skill input, countdown of a duel, action lock, change of the hotbar, item can be used, aboard or riding, no potion in a duel, firework only in a town, potion or meal, wake and protection, cooldown or held button, kit, targets, enough mana, stamina, mana, cooldown, then shot, empty swing or blow.
- `AbilityIds` (`World/Combat`) holds the numbers of the cooldown slots: attack 1, action lock 2, consumable 5, skills from 100, firework 250. `AbilityCooldowns` is the only class that reads or starts a cooldown; `IsCooldownReady` and `StartCooldown` go.
- `CriticalRolls` (`World/Combat`) is the only class that uses the running number `CombatRollNonce` and the secret key for these rolls. The bonus of a skill counts on top of the cap, as today. `GameplayEntropyGuardTests` names this class in place of `PlayerActionService`.
- `StrikeTargets` says who is reached by a blow: 56 to 96 pixels, half angle 1.05, the chosen target when nobody else is in the arc, and the opponents of a duel. Its two arrays of 32 entities stay fields, so nothing is allocated.
- `WeaponAttackService` carries out a swing or a shot, and the held button, and carries the rest of a cooldown over to the next swing. `SkillCastService` carries out a skill in today's order: countdown, rank and slot, both cooldowns, enough mana, stamina, mana, end of protection, both cooldowns set, aim and landing, message, effect.
- `SkillStrikePower` in `engine/Carbon.Progression/Skills` is the rule for the power of a skill: the larger of the weapon and (20 + 0.22 x highest mana) x (1 + damage bonus), times the power of the spell. The critical bonus is 0, 0.10 or 0.20 by visual tier.
- `ConsumableUseService` uses the item in the hand in today's order: food, firework, cooldown, taming bait, map at the wrong place, map, scroll, respec elixir, war horn, recall, effects. `ConsumableEffects` gives what a potion or a meal gives, and `SurvivalService` calls it too. The waiting time comes from the rule of prompt 193 in the engine.
- `SkillScrollService` (`World/Progression`) learns a rank from scrolls. It asks `SkillRankRequirement` of the prompt progression-rules-one-home, takes scrolls from the held slot first and then from the lowest slot, and starts no cooldown when it refuses.
- `SwingInterval` and `WeaponEnchantDamage` of the prompt weights-and-enchant-parts are called, not copied.
- The context interface with its host (`PlayerActionContext` after prompt 164), the optional constructor arguments, and the methods that only pass a call on (`WearActiveTool`, `WearArmor`) go. Each new class takes the services it calls.
- When the change passes 1,500 lines, deliver cooldowns, consumables and scrolls first, and weapons and skills in a second pull request. The new classes are made where `WorldComposition` of prompt 165 makes the actions.

## Tasks

1. Write first on the old code: number and order of critical rolls for a swing, a shot, a volley and a duel; the order of messages of one attack and one cast; damage and critical bonus for each visual tier; scrolls taken from two stacks; a refused scroll that starts no cooldown; each refusal of the order of checks.
2. `AbilityIds`, `AbilityCooldowns` and `CriticalRolls`.
3. `ConsumableEffects`, `ConsumableUseService` and `SkillScrollService`.
4. `StrikeTargets`, `WeaponAttackService`, `SkillStrikePower` and `SkillCastService`.
5. `PrimaryAction` with the order of checks; delete `PlayerActionService` and its context.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: `PlayerActionServiceTests` (about 45 tests), `DuelWorldTests`, `ItemBreakWorldTests`, `StaminaWorldTests`, `PetWorldTests`, `TreasureWorldTests`, `DefenceWorldTests`, `WaystoneTravelWorldTests`, `LeavingAndRestingWorldTests`, `PropHarvestServiceTests`, `GameplayEntropyGuardTests`, `ServerTickAllocationTests`, and the text of the scripted run. Written first: the cases of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Treasure, taming, defence and travel themselves (only the call to them), balance numbers, packets.
- Beside this prompt may run: storage-in-parts (pull requests 3 and 4), bounty-and-boss-in-parts and arenas-in-parts. They share only lines added to the lists of `WorldComposition`, `WorldFeatures` and `WorldTickOrder`. Every prompt for the client, persistence and social.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
