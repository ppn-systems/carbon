# 115 — Monsters are pushed back, respect walls and find their way

> **Type:** fix
> **Scope:** `engine`
> **Depends on:** none
> **ADR:** none
> **Declared paths:**
> - `engine/Carbon.AI/**`
> - `engine/Carbon.Creatures/**`
> - `engine/Carbon.Combat/**`
> - `engine/Carbon.Simulation/**`
> - `server/Carbon.Application/World/Combat/**`
> - `server/Carbon.Application/World/Monsters/**`
> - `server/Carbon.Application/World/**`
> - `tests/**`
> - `docs/**`
> - `resources/localization/**`

## Context

Several rules of monster fights do not do what the documents and the screen say.

Found by reading master `13dc7997`; nothing was run. More than twenty prompts run at the same time as this one: keep edits narrow, add to shared lists instead of reordering them, and merge `origin/master` before the last gate. An opcode, a schema version, a goal kind or another number that a merged prompt took first moves to the next free one on your branch.

## Findings

- **Knockback never moves a monster: the next tick's AI overwrites the velocity.** Verified by reading: CombatService.ApplyMonsterHits sets Velocity.Linear only. On the next tick PreUpdate runs before movement and rewrites it: AiStateMachine chase calls ApplyMoveVelocity, MonsterBrainSystem ends every Attack-state branch with SetLinearVelocity, and AttackSystem.ExecutePhase sets it in every phase. StepAttack returns early under ExternalAttackControl, but the brain system covers it. Command-drain skill hits happen before the same tick's AI. I found no knockback state and no ADR or doc that wants it ignored.
  Fix to start from: Add a server-side knockback component (velocity, ticks left) and apply it after the AI, brain and attack systems but before movement, so none of the three writers needs its own check. Skip or reduce it for bosses and skip rooted targets. No allocations. Test that the position of a chasing monster moves away after a hit.
- **A monster that gives up because it is stuck teleports home and heals fully on the next tick.** Verified by reading: The chase gives up at StuckTicks >= 160 (AiStateMachine.cs). BeginReturnHome keeps StuckTicks for non-marching actors and LastProgressPosition is unchanged. The next ReturnHome step calls UpdateProgress with the monster still within 3 px, making 161 >= 120, so it teleports and fills health. It needs the monster to be more than the at-home distance from HomePosition. The existing test starts from a hand-set ReturnHome state.
  Fix to start from: In BeginReturnHome set StuckTicks = 0, LastProgressPosition = default and UnstuckStrafeSign = 0 for all actors. UpdateProgress then reseeds. Test that the first ReturnHome tick after a stuck chase neither teleports nor fully heals.
- **Monster melee, slam, cone and leap damage passes through walls and closed houses.** Verified by reading: AttackSystem ResolveArc, ResolveCircle and ApplyHits use overlap only. ServerAttackEffects.ApplyHit goes straight to PlayerDamageService.ApplyMonsterHit, which has no raycast, while player strikes check HasLineOfSight (CombatService.cs). Starting an attack needs sight of the chosen target, so the leak affects targets that step behind a wall during windup, and bystanders. No doc asks for this.
  Fix to start from: Before applying a monster area or melee hit, raycast to the victim: from the attacker for arcs and leaps, from state.TargetPosition for ground-circle spells. That origin is known in AttackSystem, so pass it through IAttackEffects.ApplyHit. Use the water grid sight rule for water-bound attackers. Test behind a wall and in the open.
- **Summoned minions ignore the fight, and water summons are placed by the walker grid.** Verified by reading: MonsterSpawnService.cs tests the base NavGrid, where DeepOcean is Impassable (TileWalkabilityGrid.cs), and gives the minion no target or threat. So abyss_eel summons in deep water collapse to the centre, and shallow water or land passes although the eel habitat is Deep to Abyss. The first half is narrower than stated: minions spawn 46 px from the boss and the eel aggroRange is 230, so only a fighter beyond that or out of sight is ignored.
  Fix to start from: Test the point with NavGrid.ForTerrainMask of the summoned species' habitat mask (if the centre also fails for that mask, do not offset onto it blindly), and seed each minion's threat table and brain with the caller's TargetEntity.
- **An enraged boss is no faster when it chases.** Verified by reading: The enrage multiplier appears only in MonsterBrainSystem.cs, which runs only in the Attack state (the earlier continue skips other states). The chase uses brain.MoveSpeed * terrain * StatusSpeedScale, and CreatureSystems' GetMoveSpeedScale returns only the status scale. BossEnrageConfig's summary says a boss speeds up once enraged. The effect is 15% by default.
  Fix to start from: Compose the enrage factor into the GetMoveSpeedScale lambda in CreatureSystems.Register (it can capture the catalog), and apply the status scale only in the brain's Attack path as now, so enrage is not doubled. The chase and the brain use separate speed paths, so removing the brain's factor would lose enrage while repositioning: keep it there. Test chase velocity above and below the threshold.

## Decisions

The owner's coordinator decided the following. "Part" means a commit or a few, all in one pull request. Check each statement about existing code first; where the code differs, keep the intent and say so in the PR.

Part 1, AI bug. Confirmed: `!buffer.HasPath || RepathCooldownTicks == 0` (AiNavigationSteerer.cs and :190) searches again every tick after a failed search, and AiStateMachine.cs zeroes the cooldown on every tick once StuckTicks >= 35. The budget is 8 searches per tick.
- After a search that finds no path, wait 2x the normal interval even without a path. A monster that never searched may search at once.
- Force a repath only on the tick StuckTicks reaches 35 and every 35 ticks after that.
- A target that moves more than 4 tiles clears the wait.
- Test: eight unreachable chasers plus one reachable behind a wall; the last gets a path within 30 ticks.
- Do not touch spawning files.

- Knockback: normal monsters the full configured speed for 5 ticks, elites half, bosses none. It never pushes a monster into a wall or off its water.
- Summons in tower and rift arenas belong to prompt 128.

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
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- What the decisions leave out, and the monster spawner of prompt 110.
