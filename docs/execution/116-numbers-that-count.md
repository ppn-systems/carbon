# 116 — Small bonuses and cooldowns count

> **Type:** fix
> **Scope:** `server`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `server/Carbon.Application/World/Combat/**`
> - `server/Carbon.Application/World/Actions/**`
> - `server/Carbon.Application/World/**`
> - `engine/Carbon.Combat/**`
> - `engine/Carbon.Progression/**`
> - `engine/Carbon.Survival/**`
> - `desktop/**`
> - `resources/config/skills.json`
> - `tools/balance-sim/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Bonuses the player paid for are rounded away, a cap can be passed, and cooldowns vanish on a zone change.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Small attack speed bonuses do nothing: the swing cooldown rounds to whole ticks.** Verified by reading: PlayerActionService.cs rounds 15/speed, so speeds up to about 1.034 stay at 15 ticks; emerald 1-2% and Stormscale 2.5% alone do nothing. There is a larger related effect the report misses: a held button re-sends when the client animation ends (WorldInteractionInput.cs, HeroAttackTiming totals 0.30-0.42 s), and the server drops an early input with no buffering (PlayerActionService.cs). Held swings therefore land every second attempt, about 0.6-0.8 s, and small speed changes are masked further. I derived this from the code and did not measure it.
  Fix to start from: Carry the fractional cooldown per player at both call sites, and also buffer an attack input that arrives shortly before the cooldown ends (keep HasPendingAttack) or gate the client's held repeat on the real cooldown. Without the second part the fraction is invisible when holding the button. Test the average interval at speed 1.02 with inputs sent at the animation period.
- **Thorns often reflects nothing: any reflect under 1 damage is dropped.** Verified by reading: PlayerDamageService.ReflectThorns returns when reflect < 1. Sources are small: amethyst 0.5-1% (gems.json) and barbed_veil from 1%. They sum in EnchantProfile with the Chitin 4% set, so stacked builds do reflect. ADR-052 only requires that reflection never kill. One 0.5% source needs a 200 damage hit.
  Fix to start from: Keep a per-player fractional reflect accumulator and reflect the whole part once it reaches 1, still capped at monster HP - 1. Do not round each hit up to 1, which would inflate small shares many times. Test 0.5% against repeated hits of 60.
- **Life steal heals from overkill damage.** Verified by reading: CombatService computes effectiveDamage but passes dealt to enchants.OnHit, and EnchantStrikeHooks heals dealt * lifesteal. BoutService calls OnHit with dealt before the clamp to 1 HP. Life steal is small (ADR-052 says at most 3%), so the gain is limited.
  Fix to start from: Pass effectiveDamage to OnHit in CombatService. In BoutService pass hp.Current - remaining after the clamp. Keep LastBlow as dealt. Test a kill on a monster with 1 HP.
- **Blade and unarmed mastery crit is a second roll that goes past the 50% crit cap.** Verified by reading: PlayerActionService.cs rolls the capped Stats.CritChance and then rolls mastery separately, giving 1-(1-a)(1-b). Skill casts add 0.10 or 0.20 after the cap through RollCritical(state, skillBonusCrit), clamped only to 1. docs/progression.md states a 50% cap on the derived stat, so it is unclear whether situational bonuses are meant to obey it. The two-roll arithmetic is certain; reaching the cap needs a near-maxed build.
  Fix to start from: In the melee path roll once with min(Stats.CritChance + BonusCritChance, configured cap). Decide with the owner whether the skill tier bonus is capped too, and write the rule in docs/progression.md.
- **Passive mastery numbers are hard-coded, so editing skills.json changes nothing.** Verified by reading: SkillMasteryPolicy.cs uses constants. PlayerActionService.cs and SkillTooltipBuilder.cs go through it, and SkillCardNumbersTests keeps card and server in step, so players see correct numbers. Only operators and mods are affected. baseDamageMultiplier and damageBonusRatioPerRank are read only by EvaluateRank (SkillDefinition.cs). No ADR was found asking for constants. Only axe and pickaxe differ per rank (config 0.12, code 0.10); the other four match the config's per-rank value.
  Fix to start from: Pass the live skill definitions into SkillMasteryPolicy and use 1 + rank * damageBonusRatioPerRank, ignoring baseDamageMultiplier for passives. Set axe and pickaxe damageBonusRatioPerRank to 0.10 so effective damage is unchanged. Leave crit, mana, projectile speed and harvest constants, since skills.json has no fields for them. Check that the balance sim passes the same definitions.
- **Skill cooldowns reset on relog, portal, waystone and recall.** Verified by reading: Cooldowns are only an entity attachment (AbilityCooldowns.cs). RemovePlayerLocked (AuthoritativeWorld.cs) despawns the entity, and every transfer, including a same-world waystone with an explicit destination (WorldDirectory.cs), goes through that and a fresh spawn. CharacterRecord carries no cooldowns (CharacterPersistenceService.cs), and no ADR wanting a reset was found. Travel needs a portal, waystone or recall scroll, but a relog works anywhere.
  Fix to start from: Keep an in-memory ledger keyed by character id that is shared by the worlds and stores wall-clock ready times. Capture it on leave, restore it on enter and push it to the HUD.
- **Quitting or travelling while asleep loses the Rested buff.** Verified by reading: TryGrantRested is called only from WakeLocked (SurvivalService.cs), and RemovePlayerLocked never wakes the player. NeedsRest is persisted (CharacterPersistenceService.cs), so the player can recover the buff by sleeping at a bed again and standing up at once. The loss is a convenience only.
  Fix to start from: Call WakeLocked at the start of RemovePlayerLocked, before SnapshotOnLeave.
- **Players can sit and recover rest while swimming in deep water or aboard a boat.** Verified by reading: TrySetResting (SurvivalService.cs) checks only alive and arena. NeedsService.cs maps Sitting to Resting before considering isSwimming. The tick wakes only on movement input, a jump, a hit or a lost bed (TickAndAoi.cs). The client's rest hotkey has no water check (GameplayHotkeyRouter.cs). Riding was not traced for every mount and dismount path.
  Fix to start from: Refuse rest when SwimState >= Swimming, aboard or riding, and wake the player if one of those begins. Leave fishing out of this change.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

- Critical chance: stats and mastery together are one roll with the configured cap; the bonus of a skill tier comes on top of the cap. Say so in docs/progression.md.
- The cooldown memory also covers potions, lives in memory only, and is dropped when every cooldown in it is over.

## Tasks

1. Fix every finding at its cause. If one turns out wrong, prove it in the PR with path and line instead.
2. Build every part of the decisions, in their order.
3. Update the documents that describe the changed behaviour, and both languages for each new text.

## Constraints

- No path, field or fallback stays for older versions, saves or configs.
- Server-only data (drop rates, spawn tables, the gameplay secret) never reaches a client.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (composition, a caller, a double, an allowlist) is allowed and listed in the PR; anything larger is a blocker issue.

## Definition of done

- [ ] Each finding has a test that fails without its fix, or a proof that it cannot happen.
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
