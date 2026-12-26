# 198 — Each progression rule in its own type beside its numbers

> **Type:** refactor
> **Scope:** engine, server, desktop, tools
> **Depends on:** 140, 157, 192, 193. The server lines touch no wiring: they land before the second pull request of 164 starts, or after 168. The lines in windows land before 177 starts, or after it.
> **ADR:** none (follows ADR-111)
> **Declared paths:**
> - `engine/Carbon.Progression/**`
> - `server/Carbon.Application/World/**`
> - `desktop/Carbon.Desktop.Hud/Character/**`
> - `desktop/Carbon.Desktop.Hud/Skills/**`
> - `desktop/Carbon.Desktop.Abstractions/World/ItemUseRules.cs`
> - `desktop/Carbon.Desktop.Networking/Player/**`
> - `desktop/Carbon.Desktop.Rendering/Overlays/NameplateLayout.cs`
> - `desktop/Carbon.Desktop/Gameplay/Input/**`
> - `tools/balance-sim/**`
> - `tests/**`

## Context

`engine/Carbon.Progression/Config/ProgressionConfig.cs` (625 lines) holds the numbers of `progression.json`, reads and checks them, builds the table of stage power, and holds the rules of five subjects: the power curve, the reward of a kill, the price of attribute steps, the stats of a character and the defence. Whoever changes one rule opens the file of all. `server/Carbon.Application/World/Actors/ExperiencePoolState.cs` is a pure rule that stands in the server: how the reward of one monster is shared over the hits. Two rules are copied. `RespecConfirmPopupWidget.ComputeRefundPotential` in the client is the loop of `ProgressionConfig.ComputeTotalSpentPotential`. The question 'may this skill go one rank up' stands in `PlayerActionService.TryUseSkillScroll`, in `SkillTrainingService.TryStartSkillTraining`, in `ItemUseRules.Scroll` of the client, and in part in `SkillMasterModalWidget.LacksRequirement`. When one copy changes, a window offers what the server refuses.

The plan was made by reading the source of master and of the approved open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- `ProgressionConfig` keeps the numbers, the reading of the file and the checks. It makes its parts once when it is loaded and gives them as properties. A reload then changes all of them together, and no constructor of a caller changes. Take a free name for a property where a part of the file already has the best one.
- `PowerStageCurve` holds `GetStagePowerThreshold`, `GetEquivalentStage` and the table `_cumulativeStagePower`, with the growth of 1.045 above the highest level.
- `KillReward` holds `ComputeRankedKillReward`, `ScaleKillReward`, `ComputeHitReward` and `GetLevelDifferenceMultiplier`; `ComputeBaseKillReward` becomes private. `KillRewardPool` in `engine/Carbon.Progression/Rewards` is today's `ExperiencePoolState` of the server, with `GrantHit`, `AccrueBase` and `DrainRemaining`.
- `AttributeSteps` holds `GetAttributeCost`, `ComputeTotalSpentPotential`, `GetEffectiveMaxSteps`, `GetRemainingSteps` and `ResolveRequiredRealmForMoreSteps`. The window that asks before a respec calls it and loses its own loop.
- `ComputeStats` and `StatAccumulator` go into `CharacterStatCalculator`, their only caller, with the share of mana that prompt 193 adds. `Mitigate` and `GetEvasionChance` go to `MitigationConfig`.
- `SkillRankRequirement` in `engine/Carbon.Progression/Skills` answers one question: may this hero have the next rank of this skill. It looks at the highest rank, the training tier (`SkillTraining.TryGetScaled(rank + 1, TrainingTier)`), the power that is needed, and the exemption in creative mode. It returns a `SkillRankCheck`, and each caller turns that into its own answer or text.
- Differences that stay with the callers. Training refuses while any skill is being trained, asks `CanRaceAccessSkill` with rank 1 and the unlocked skills, and costs Potential. A scroll refuses only while this skill is being trained, asks `IsAllowedForRace`, and costs scrolls.
- No member stays in `ProgressionConfig` that only passes a call on. All callers change in the commit that moves the rule. In the client these are `CharacterStatsPreview`, `NameplateLayout`, `AttributeUpgradePopupWidget`, `CharacterSheetModalWidget`, `RespecConfirmPopupWidget`, `WorldModalInputRouter`, `GrowthSession`, `ItemUseRules` and `SkillMasterModalWidget`. In the balance tool they are `BalanceAnalysis`, `ProgressionSimulator`, `Spoils` and `CombatModel`. `GetEquivalentStage` has 18 calls in 12 server files.
- No number changes. The table of values that was written with the old code stays green, and the balance report is equal before and after.

## Tasks

1. Write a table test on the old code: thresholds and equivalent stages for many levels and powers, rewards for each rank and level difference, prices and rest steps of attributes in each realm, stats of several characters, defence and evasion, and the answers of the scroll, the training and the two windows for the next rank of a skill.
2. Move the curve, the kill reward and the reward pool.
3. Move the attribute steps, the stats and the defence; delete the loop in the respec window.
4. Write `SkillRankRequirement` and let the four places ask it.
5. Run the balance tool before and after and put both reports into the pull request.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version.
- Behaviour stays the same unless a decision above names the change. Today: the tests of `tests/engine/Carbon.Progression.Tests`, `PlayerActionServiceTests`, `KillRewardAllocationTests`, `DamageMitigationTests` in the architecture tests, the tests of `tests/tools/Carbon.BalanceSim.Tests`, and the text of the scripted run of prompt 159 (`WorldMessageStreamTests`, `CARBON_TRANSCRIPT_OUT`). Written first: the table test of task 1.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Every number of `progression.json`, the wiring of the world (`AuthoritativeWorld` constructor, `Program.cs`), packets.
- Beside this prompt may run: one-store-per-feature, guild-one-writer, grid-and-collision, account-doors, menu-flow-in-parts, structure-bakers, cavern-pocket-parts, and 170, 172, 175, 179. Not beside weights-and-enchant-parts, actions-in-parts or bag-told-by-one-class.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests/Carbon.BalanceSim.Tests.csproj -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round. Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
