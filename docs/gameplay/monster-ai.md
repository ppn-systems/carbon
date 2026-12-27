# Monster AI: State Machine & Tactics

Data-driven tactical AI (`engine/Carbon.AI`, `engine/Carbon.Creatures`). Attack timelines and scaling are in [monsters.md](monsters.md); wire phases in [ADR-013](../adr/ADR-013-entity-attack-phase-packet.md).

## 1. Pipeline & State Machine

- `AiBehaviorSystem` (`Carbon.AI`): `Idle/Patrol → Chase → Attack → Flee → ReturnHome` (leash + 12.5% HP/s regen while walking home, full heal on arrival). A chase that makes no progress for 160 ticks gives up and walks home; only a walk home that itself stalls for 120 ticks teleports.
- A newcomer somebody can see is born into `Arriving` ([ADR-134](../adr/ADR-134-a-monster-arrives.md)): it stands, faces its target and starts no attack for 0.6 s (a boss 2 s, `MonsterArrival`), then takes up the state it was born for. A blow or a call for help gives it its target without cutting the time short.
- One class per state (`Carbon.AI/States`); what the body lets the mind do is `IAiBody`, which `CreatureAiBody` implements for creatures.
- The brain decides where, the attack system decides when: a chaser enters `Attack` with the target in reach and sight and leaves it beyond 1.18 × the attack range or out of sight. A wind-up that is under way holds it in `Attack` (`IAiBody.IsWindingUp`, read from `AttackStateComponent`).
- `MonsterBrainSystem` (`Carbon.Creatures`): Owns positioning and attack selection while in `Attack`.
- `AttackSystem` (`Carbon.Combat`) & `CombatService`: Resolves timelines; `CombatService` says who struck whom and how hard, and `Carbon.AI/Threat` decides what the monster makes of it.

## Enemies

- **Struck** (`BlowResponse`): 2 threat per damage. A monster standing about goes after the attacker; one walking home turns round only within 85% of its leash.
- **Call for help** (`HelpCall`): a pack calls its own within `assistRadius`; a monster without one is heard by every monster within 160 units when struck. Whoever hears answers alike: the dead, the fleeing and those walking home are left alone.
- **Losing an enemy** (`EnemyLoss`): who goes down is forgotten; the monster turns to the next in its threat table and gives up when none is left. A marcher then marches on.

## 2. Tactical Keys (`monsters.json:monsters.behavior`)

| Key | Default | Purpose |
| :--- | :--- | :--- |
| `role` | `Melee` | `Melee`, `Ranged`, or `Caster` positioning behavior |
| `preferredRange` / `rangeTolerance` | midpoint / `24` | Band held by kiters; fire only inside band unless cornered |
| `strafeSpeedFactor` / `strafeSwitchTicks` | `0` / `45` | Circle-strafe speed and direction flip cadence |
| `surroundRadius` | `0` | Melee ring radius; chasers claim distinct slots |
| `pack` / `assistRadius` | none / `0` | Same-pack social aggro radius (non-chaining) |
| `fleeHealthFraction` / `fleeTicks` | `0` / `0` | One-time low-HP flee + pack call |
| `giveUpTicks` | `0` | Unreachable-target evade timer (not reset by hits) |
| `threatSwitchMargin` | `1.1` | Threat factor required to switch targets (`ThreatTable.Taunt` overrides) |
| `nightAggroMultiplier` / `nightLeashMultiplier` | `1` / `1` | Night detection and leash scaling |

## 3. Mechanics & Constraints

- **Kiting & Steering**: Below `retreatRange` monsters back off at 80% speed using `OpenDirection.TryFind` (0°, ±45°, ±90° wall-sliding).
- **Thinking Rate** ([ADR-112](../adr/ADR-112-thinking-rate-of-distant-monsters.md)): a monster with no living player within the view radius plus 8 tiles thinks every 4th tick, in turns by entity id, with four ticks of time and timers. It stays on every tick while it has a target or threat, is hurt, returns or marches, and always when it is a boss, a tower, rift or defence monster, or a treasure guard. Pets and village NPCs never slow down.
- **Melee Surround**: `AiSteering.ComputeSurroundPoint` spreads chasers around the target; ties break by entity id.
- **Pathing Budget**: `MaxPathSearchesPerTick` (8) and `MaxPathNodesPerSearch` (768) time-slice A* across ticks. A chase searches every 10 ticks and a walk home every 15; a search that finds no path waits twice that, unless the goal has moved more than 4 tiles. A chaser stuck for 35 ticks, and every 35 after, searches at once.
- **Knockback**: a hit moves a monster at the full speed of the weapon or skill for 5 ticks; elite, champion and mythic monsters at half; bosses and rooted monsters not at all, nor a monster winding up or making a leap, which lands where it announced. Walls stop it, and a water creature stays in its water.
- **Walls**: monster melee, cone, circle and leap damage needs the line of sight a player's strike needs. It is taken from the monster, or from the targeted point for a ground circle (from the monster when it cannot see that point, or the point is inside a wall). Water hides nothing from anyone, but a straight way still ends at it: a land monster picks no fight across deep water by itself, and one that is struck answers ([ADR-144](../adr/ADR-144-what-stops-a-body-and-what-hides-a-target.md)).
- **Decks**: a bridge deck has no steps ([ADR-049](../adr/ADR-049-entity-jump-and-cliff-traversal.md)). Onto one or off one, the path search, the line of sight and the cliff lip compare no heights, so a monster on a high bank sees a target on the bridge and can walk over to it; the deck hides nothing, and a water creature's way follows its movement.
- **Enrage**: a boss at or below 45% health is faster while chasing as well as while attacking.
- **Constraints**: Bit-identical determinism (no `System.Random` or trig), zero steady-state allocations (`stackalloc` + reused buffers), ~4.6 ms/tick for 500 monsters + 50 players, simulation-only (of `AiState` only `Arriving` reaches clients, as a visual effect bit). Verified by `tests/engine/Carbon.Creatures.Tests/MonsterTacticsTests.cs`.
