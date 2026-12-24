# 160 — Rules nobody uses leave the engine and the config

> **Type:** refactor
> **Scope:** `engine`, `resources/config`
> **Depends on:** none
> **ADR:** none (dated amendments to ADR-021, ADR-034 and ADR-049)
> **Declared paths:**
> - `engine/Carbon.Simulation/World/WorldSimulation.cs`
> - `engine/Carbon.Simulation/Events/TriggerOverlapEvent.cs`
> - `engine/Carbon.Simulation/ECS/Systems/EntityCollisionSystem.cs`
> - `engine/Carbon.Maps/Navigation/*TileWalkability*.cs`
> - `engine/Carbon.Maps/Topography/CliffAutotiler.cs`
> - `engine/Carbon.Maps/Topography/RampDirection.cs`
> - `engine/Carbon.Progression/Config/ProgressionConfig.cs`
> - `engine/Carbon.Progression/Config/StatPointsConfig.cs`
> - `engine/Carbon.Progression/Config/StatPointBracket.cs`
> - `engine/Carbon.Progression/Config/RespecConfig.cs`
> - `engine/Carbon.Progression/Config/KillExperienceConfig.cs`
> - `engine/Carbon.Progression/Config/AttributeCostsConfig.cs`
> - `engine/Carbon.Progression/Config/PowerRealmConfig.cs`
> - `engine/Carbon.Economy/Currency/CurrencyReason.cs`
> - `resources/config/progression.json`
> - `docs/progression.md`
> - `docs/adr/ADR-021*`
> - `docs/adr/ADR-034*`
> - `docs/adr/ADR-049*`
> - `tests/engine/Carbon.Simulation.Tests/WorldSimulationTests.cs`
> - `tests/engine/Carbon.Maps.Tests/TileWalkabilityGridTests.cs`
> - `tests/engine/Carbon.Maps.Tests/TopographyAndCliffAutotilerTests.cs`
> - `tests/engine/Carbon.Maps.Tests/MmorpgWorldGenV12Tests.cs`
> - `tests/engine/Carbon.Maps.Tests/SwimmingTests.cs`
> - `tests/engine/Carbon.Progression.Tests/ProgressionConfigTests.cs`
> - `tests/engine/Carbon.Progression.Tests/PowerRealmTests.cs`
> - `tests/engine/Carbon.Configuration.Tests/ShippedMergeKeyTests.cs`
> - `tests/server/Carbon.Host.Tests/ConfigHotReloadDomainsTests.cs`

## Context

The engine still carries rules nobody uses: ramps between heights that nothing has set since ADR-049, overlap events nobody reads, stat points and a respec price that the config describes and no code pays out, an elite multiplier whose only caller passes `false`, and default tables written in code beside the shipped JSON, so that a missing key silently takes another value. Whoever reads or tunes these files is misled, and every refactor carries them along.

The plan was made by reading the source of master `b80c4452` and of the open branches; nothing was built for it. Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- Everything named here has no use in production code (checked by search over engine, server, desktop and tools). Delete it outright, without Obsolete and without a replacement. A test that only exercises a deleted member goes with it.
- Simulation: TriggerOverlapEvent, its buffer in WorldSimulation, the parameter that EntityCollisionSystem fills, and PendingCommandCount. Trigger colliders still push nobody.
- Ramps: `_ramps`, `_rampQuery`, SetRamp, GetRamp, TileWalkability.WalkableRamp with its cost, RampDirection.cs and CliffAutotiler.CanStepAcross. Nothing sets a ramp since ADR-049, so the last branch of TileWalkabilityGrid.CanTraverse, for two different heights, becomes `return false`.
- The overload TileWalkabilityGrid.CanTraverse(..., bool canSwim) goes. The four-argument call passes uint.MaxValue itself, and SwimmingTests (lines 105 to 107) pass the mask.
- Progression: StatPointsConfig, StatPointBracket, StatPoints with ValidateStatPoints, PointsForBracket and the points loop in BuildTables; RespecConfig and Respec; KillExperienceConfig.EliteMultiplier with the parameter isElite of ComputeBaseKillReward, whose only caller passes false.
- No silent values in code: the fallback AttributeCost goes, and the nine entries of attributeCosts become required (AttributeCostsConfig repeats the JSON today). PowerRealmConfig.s_defaultTiers goes, and an empty list of realms stays an error at load.
- The JSON keys statPoints, attributeCost, respec and experience.kill.eliteMultiplier leave resources/config/progression.json in the same commit, because unknown members are refused. ShippedMergeKeyTests (line 59) loses statPoints.brackets. ConfigHotReloadDomainsTests (lines 72 to 81), which edits baseGold, edits another shipped number. The two elite multipliers of economy.json are in use and stay.
- CurrencyReason.AttributeReset goes; the other numbers do not move and 12 is not given to something else.
- ADR-049 D1, ADR-034 D3 and ADR-021 get a dated amendment. The pull request says that a mod file with one of the old keys is refused. Kill rewards, attribute costs, realms and walkability are the same before and after: a test written first compares them with the shipped file.

## Tasks

1. Search again that each named member has no use in production code; list the search and its result in the pull request. What turns out to be used stays and is listed.
2. Write the test that compares every attribute cost, realm and kill reward with the shipped file, green on the old code.
3. Remove package by package: simulation events, ramps, swimming overload, progression leftovers with their JSON keys, the currency reason.
4. The three ADR amendments and `docs/progression.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once and in the engine when both sides need it; a class takes in its constructor only what it calls, as concrete types unless two consumers need an interface; more partial files are not a split.
- Old code goes in the same commit that replaces it. No forwarding member, no `Obsolete`, no fallback, no setting or data format kept for an older version. A mod file with one of the removed keys is refused with the usual message for an unknown member; that is intended.
- Behaviour stays the same unless a decision above names the change. ProgressionConfigTests, PowerRealmTests, ShippedMergeKeyTests, ConfigHotReloadDomainsTests, WorldSimulationTests, GenerationPipelineTests.Generate_WorldFingerprint_IsStable. Write first: the test that every attribute cost, realm and kill reward of the shipped file is unchanged.
- Zero warnings, no suppression, no new package, no new project or layer edge, nothing allocated on a hot path.
- Keep out: Raycasts, WorldSimulation.ObstacleGrid and AiStateMachine.StepAttack (115 and 157 edit around them). WorldCollision (157). AttributeEffectsConfig, CharacterStatCalculator and EnchantProfile (157). EconomyConfig (121). LevelUpBannerWidget (its test is in 138). Monster specs that the art showcase uses (144).
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, composition, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of an unfinished push with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Each test named under Decisions as written first exists, was green on the old code and is green on the new code.
- [ ] A test you added fails when the rule it covers is broken; say how you tried it.
- [ ] The pull request shows a table of the types before and after with their lines, and lists what differs from this prompt and what was not run.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The other packages of this round (prompts 159 to 172). Faults you find on the way: fix them only when this change needs it, else list them in the pull request.
