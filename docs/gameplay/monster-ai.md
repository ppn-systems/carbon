# Monster AI: State Machine & Tactics

Data-driven tactical AI (`engine/Carbon.AI`, `engine/Carbon.Creatures`). Attack timelines and scaling are in [monsters.md](monsters.md); wire phases in [ADR-013](../adr/ADR-013-entity-attack-phase-packet.md).

## 1. Pipeline & State Machine

- `AiBehaviorSystem` (`Carbon.AI`): `Idle/Patrol → Chase → Attack → Flee → ReturnHome` (leash, health comes back while walking home at `ReturnHomeState.RegenFractionPerSecond`, full heal on arrival). A chase that makes no progress for `ChaseState.GiveUpStuckTicks` gives up and walks home; only a walk home that itself stalls for `ReturnHomeState.MoveHomeStuckTicks` teleports.
- A newcomer somebody can see is born into `Arriving` ([ADR-134](../adr/ADR-134-a-monster-arrives.md)): it stands, faces its target and starts no attack for `MonsterArrival.Seconds` (a boss for the longer `MonsterArrival.BossSeconds`), then takes up the state it was born for. A blow or a call for help gives it its target without cutting the time short.
- A species with `behavior.emergeTicks` is born into `Hidden` and lies there again when left alone. Noticing somebody, it takes `emergeTicks` to come out; until then it neither moves nor strikes. One that `lurksInLava` and is left on dry ground walks home first.
- One class per state (`Carbon.AI/States`); what the body lets the mind do is `IAiBody`, which `CreatureAiBody` implements for creatures.
- The brain decides where, the attack system decides when: a chaser enters `Attack` with the target in reach and sight and leaves it out of sight or beyond the attack range times `AttackState.DisengageRangeFactor`, a margin that stops it flipping between the two. A wind-up that is under way holds it in `Attack` (`IAiBody.IsWindingUp`, read from `AttackStateComponent`).
- `MonsterBrainSystem` (`Carbon.Creatures`): Owns positioning and attack selection while in `Attack`.
- `AttackSystem` (`Carbon.Combat`) & `MonsterDamage`: Resolves timelines; `MonsterDamage` says who struck whom and how hard, and `Carbon.AI/Threat` decides what the monster makes of it.

## Enemies

- **Struck** (`BlowResponse`): damage is threat, times `BlowResponse.ThreatPerDamage`. A monster standing about goes after the attacker; one walking home turns round only well inside its leash (`BlowResponse.TurnBackLeashShare`).
- **Call for help** (`HelpCall`): a pack calls its own within `assistRadius`; a monster without one is heard, when struck, by every monster within `HelpCall.LonerRadius` world units. Whoever hears answers alike: the dead, the fleeing and those walking home are left alone.
- **Losing an enemy** (`EnemyLoss`): who goes down is forgotten; the monster turns to the next in its threat table and gives up when none is left. A marcher then marches on.

## 2. Tactical Keys (`monsters.json:monsters.behavior`)

What a key left out means is in `MonsterBehaviorDefinition` (`engine/Carbon.Creatures`).

| Key | Purpose |
| :--- | :--- |
| `role` | `Melee`, `Ranged`, or `Caster` positioning behavior |
| `preferredRange` / `rangeTolerance` | Band held by kiters; fire only inside band unless cornered |
| `strafeSpeedFactor` / `strafeSwitchTicks` | Circle-strafe speed and direction flip cadence |
| `surroundRadius` | Melee ring radius; chasers claim distinct slots |
| `pack` / `assistRadius` | Same-pack social aggro radius (non-chaining) |
| `fleeHealthFraction` / `fleeTicks` | One-time low-HP flee + pack call |
| `giveUpTicks` | Unreachable-target evade timer (not reset by hits) |
| `threatSwitchMargin` | Threat factor required to switch targets (`ThreatTable.Taunt` overrides) |
| `nightAggroMultiplier` / `nightLeashMultiplier` | Night detection and leash scaling |
| `emergeTicks` | Lies hidden until it notices somebody; ticks it takes to come out |
| `lurksInLava` | Picks a fight only with one who wades in lava (a blow is answered from anywhere), and lies hidden only in lava; needs `walksInLava`, `emergeTicks` and no `pack` |

## 3. Mechanics & Constraints

- **Kiting & Steering**: Below `retreatRange` monsters back off, slower (`RangeKeeping.RetreatSpeedFactor`), using `OpenDirection.TryFind` (0°, ±45°, ±90° wall-sliding).
- **Thinking Rate** ([ADR-112](../adr/ADR-112-thinking-rate-of-distant-monsters.md)): a monster with no living player within the view radius plus a margin (`MonsterWatch.UnwatchedMarginTiles`) thinks only every few ticks (`AiThinkingRate.UnwatchedIntervalTicks`), in turns by entity id, and then counts all the time and timers it skipped. It stays on every tick while it has a target or threat, is hurt, returns or marches, and always when it is a boss, a tower, rift or defence monster, or a treasure guard. Pets and village NPCs never slow down.
- **Melee Surround**: `AiSteering.ComputeSurroundPoint` spreads chasers around the target; ties break by entity id.
- **Pathing Budget**: `AiBehaviorSystem.MaxPathSearchesPerTick` and `AiBehaviorSystem.MaxPathNodesPerSearch` time-slice A* across ticks. A chase searches again after `ChaseSteering.RepathIntervalTicks` and a walk home after `ReturnHomeState.RepathIntervalTicks`; a search that finds no path waits longer (`PathFollower.FailedSearchWaitFactor`), unless the goal has moved far enough (`PathFollower.FailedGoalMoveTiles`). A chaser stuck for `ChaseState.UnstuckTicks`, and again after each such span, searches at once.
- **Knockback**: a hit moves a monster at the full speed of the weapon or skill for `KnockbackComponent.DurationTicks`; elite, champion and mythic monsters at only `KnockbackSystem.EliteScale` of that speed; bosses and rooted monsters are not moved at all, nor is a monster winding up a leap or in the air with it, which lands where it announced. Walls stop it, and a water creature stays in its water.
- **Walls**: monster melee, cone, circle and leap damage needs the line of sight a player's strike needs. It is taken from the monster, or from the targeted point for a ground circle (from the monster when it cannot see that point, or the point is inside a wall). Water hides nothing from anyone, but a straight way still ends at it: a land monster picks no fight across deep water by itself, and one that is struck answers ([ADR-144](../adr/ADR-144-what-stops-a-body-and-what-hides-a-target.md)).
- **Decks**: a bridge deck has no steps ([ADR-049](../adr/ADR-049-entity-jump-and-cliff-traversal.md)). Onto one or off one, the path search, the line of sight and the cliff lip compare no heights, so a monster on a high bank sees a target on the bridge and can walk over to it; the deck hides nothing, and a water creature's way follows its movement.
- **Enrage**: a boss at or below `BossEnrage.HealthFraction` of its health is faster while chasing as well as while attacking.
- **Constraints**: Bit-identical determinism (no `System.Random` or trig), zero steady-state allocations (`stackalloc` + reused buffers), simulation-only (of `AiState` only `Arriving` and lying hidden reach clients, each as a visual effect bit). Verified by `tests/engine/Carbon.Creatures.Tests/MonsterTacticsTests.cs`.
