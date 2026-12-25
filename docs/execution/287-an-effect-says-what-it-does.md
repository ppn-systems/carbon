# 287 — An effect says what it does

> **Type:** refactor
> **Scope:** engine (callers in server, desktop)
> **Depends on:** nothing
> **ADR:** none (ADR-029, ADR-036, ADR-067, ADR-102, ADR-111 and ADR-126 keep their rules)
> **Declared paths:**
> - `engine/Carbon.Combat/Statuses/**`
> - `engine/Carbon.Creatures/Systems/CreatureAiBody.cs`
> - `server/Carbon.Application/World/StatusEffects/StatusEffectService.cs`, `OwnerStatusList.cs` and new files beside them
> - `desktop/Carbon.Desktop.Hud/StatusEffects/StatusEffectDetailsPanel.cs`
> - `tests/engine/Carbon.Combat.Tests/**`, `tests/engine/Carbon.Creatures.Tests/**` and `tests/server/Carbon.Host.Tests/**` (the status tests, `StatusRig.cs`, `RallyHealWorldTests.cs`, callers of moved members, new files), `tests/desktop/Carbon.Desktop.Tests/**`, `tests/shared/TestWorld.cs`
> - caller edits only: `server/Carbon.Application/World/{War/GuildWarService.cs, Water/OxygenService.cs, Combat/SkillStatusService.cs, Combat/ProjectileImpactService.cs, Combat/EnchantStrikeHooks.cs, Pets/PetSlow.cs, WorldBoss/WorldBossService.cs, Bouts/BoutService.cs, StatusEffects/StatusPulseService.cs, StatusEffects/MonsterHitStatuses.cs, Duels/DuelHold.cs}`, `server/Carbon.Host/Configuration/ServerGameConfig.cs`, `desktop/Carbon.Desktop.Abstractions/Configuration/Synced/SyncedStatusEffectCatalog.cs`, `desktop/Carbon.Desktop.Networking/Player/StatusEffectState.cs`, and whatever else names a moved member

## Context

The server side of the statuses was taken apart before; the engine under it was not.

- `StatusEffectBuffer` (465 lines) is the storage of a body's effects, the three stacking rules, eight loops that each fold one modifier, mask or flag, the passing of time, and two fields of the event boss (`PercentHealthBase`, `LastBlow`, ADR-102).
- `ActiveStatusEffect` is 25 positional parameters: what the definition does at a level, mixed with who applied it, the time left and the stacks. The `Stack` rule therefore copies sixteen fields by name from whichever side has the higher level.
- `Config/StatusEffectCatalog` (416 lines) is the lookup, the parser, some 150 lines of validation, the maker of an active effect (`CreateActive`) and the level of a monster's proc.
- `StatusEffectSystem` walks the bodies and also decides what a pulse does to health (percent, the boss's base and cap, non-lethal, invulnerable).
- Applying is more than merging: derived effects are refused, a group replaces what is held, the blow caps a percent pulse, the look is marked. `StatusEffectService.Apply` does all of it; `CreatureAiBody.StartFleeing` makes and merges an effect itself and marks the look itself.
- The client folds the same rules again from the definitions: `StatusEffectState.MoveScale` ("stunned or rooted stands still", which the buffer and `CreatureAiBody.IsHeld` also say) and `StaminaRegenMultiplier`.
- **No healing pulse exists**: `CreateActive` writes `IsDamage: true` and no definition field says otherwise. Only one engine test (`CombatModuleTests`) sets it to false, on an effect without a magnitude.
- `OxygenService.UpdateDrowning`, `SkillStatusService.ApplySelf` (cleanse) and `GuildWarService.ClearEffects` change a buffer past the service, so a changed look is not marked; it reaches others only if something else dirties the body (`drowning` has no look today).

Two faults a player meets, both read in the code, neither run:

- **A rally does not hasten.** `StatusEffectService.Apply` answers no for a body without a buffer. Other callers call `Attach` first; `MonsterSpawnService` does not. A monster gets a buffer only from an effect of its own, so the death knight's `war_haste` is dropped for every ally that never had one (the heal of the same rally works).
- **The details panel names the wrong thing.** The number sent is `ActiveStatusEffect.ShownMagnitude` (movement speed before damage, view, health, stamina). `FormatMagnitude` picks the words in another order: `war_haste` reads "Damage dealt ×1.22", `hearty_meal` "Health regeneration ×1.08", and a speed buff alone (`light_step`, `shrine_stride`) has no line, because the speed words are only used below 1.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, what an effect does is one value.** What a definition does at a level (control, modifiers, magnitude, pulse, lethal, percent, water, look) is a value of its own, made in one place. A running effect is that value with its identity, its origin, its time and its stacks. Where the values of one application win a merge, the value moves whole, the caster, the source and the pulse cap with it. It stays a struct without references, copied on apply (ADR-029 D4).
- **D2, three things that were the buffer.** How a repeated application merges (ADR-036 D3) is a rule over two effects, without storage. Folding the modifiers is one place, asked by the set, by the harvest yield and by the client over the definitions at the sent levels; "stunned or rooted stands still" is said there once (`CombatStateComponent` stays as it is). The set keeps its entries, its version, their time and their removal. Asking for one modifier costs one walk as today; no cache.
- **D3, applying stands once, in `engine/`.** Refusing derived effects, the group, the pulse cap and the merge are one operation, used by the server's service and by the flee of a monster. The catalog only looks up: parsing and validation, the maker of an effect and the proc level are not its members. `CreateActive` goes.
- **D4, a pulse knows what it takes.** The amount, the floor of a non-lethal effect and the invulnerable body are a rule of their own that the system asks. Healing pulses go (`IsDamage` on the effect and the event, and its branches).
- **D5, a body that is given an effect has a set.** The service's `Apply` gives an entity that is alive in the registry (`Entities.IsAlive`) its buffer. The `Attach` calls whose only purpose is a following `Apply` go; those of `Restore` and of the boss's `PercentHealthBase` stay. This repairs the rally; a test with an ally that never had an effect fails before it.
- **D6, one door on the server.** Every change of a body's effects goes through the service, which marks the changed look: cleanse, the end of drowning, the war's clearing, a duel's giving back. The service stays the only server class that does.
- **D7, the effect says which of its numbers is shown.** One engine function answers which modifier is the headline; `ShownMagnitude` and the panel both ask it. The order is today's `ShownMagnitude`, so no wire value changes; stun and root keep their own words before it. A speed above 1 gets the speed words. A derived effect whose definition has no modifier keeps today's words.

## Tasks

1. Before any change, on the old code: a recorded run that applies every timed shipped effect, repeatedly, at rising and falling levels and from two casters, then steps to expiry. Written down after each step: every pulse, the six folded numbers, both masks, the saved text and the owner's list. Write it against those answers, not the field names, so that it compiles with as little change as possible after D1. It must not change. The recorded values of `StatusEffectRecordedRunTests` stay as they are.
2. A timing of the tick's status step (1,000 bodies with five effects) and its allocated bytes, before the change.
3. Tests that fail today for D5 and D7 (for D7: every shipped effect at every level, the words match the number).
4. D1, D2, D3, D4, each its own commit that deletes what it replaces; table tests for the merge rules.
5. D5, D6, D7.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it. No new type whose constructor has more than seven parameters.
- No allocation on the tick or the client frame in steady state; the status step is not slower than in task 2 beyond the spread of repeated runs.
- The order of effects in a set stays (removal moves the last entry down): the owner's list, the saved text and the order of pulses depend on it.
- Running effects still keep their values over a config reload; the harvest yield and the group are still read from the definitions in effect.
- No wire, stored-form or config change. `PercentHealthBase`, `LastBlow` and the set's answers that the world reads (`IsStunned`, the multipliers, `HarvestYieldMultiplier`) stay where their callers reach them.
- Other branches work on several caller files (`ProjectileImpactService`, `WorldBossService`, `StatusPulseService`, `GuildWarService` among them): change only the lines this work needs there. `AuthoritativeWorld*.cs` and `MonsterSpawnService.cs` are not edited.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type under `engine/Carbon.Combat/Statuses` has more than 250 lines.
- [ ] `git grep -nE "CreateActive|\bIsDamage\b" -- engine server desktop` finds nothing.
- [ ] `git grep -n "ApplyOrRefresh" -- server engine/Carbon.Creatures` finds nothing: both apply through D3.
- [ ] The recorded run of task 1 and the recorded values of `StatusEffectRecordedRunTests` did not change.
- [ ] The rally test and the panel test pass and fail on the old code.
- [ ] The pull request shows types and lines before and after, the timing before and after, and what was not run.
- [ ] No existing assertion got weaker; a test that expected a body without a buffer to refuse an effect is replaced, and named.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New effects, numbers or stacking rules; immunities; the saved text; the icons, tints and vignette of the HUD.
- `StatusProcRoll`, `MonsterHitStatuses` (but for the moved proc level), `NeedsStatusEffects`, `CombatStateComponent` and the unused crowd-control flags. Faults you find: list them in the pull request, do not repair them.
