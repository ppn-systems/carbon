# ADR-158: A blow is told before it lands

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 318)
- **Scope**: `engine`, `desktop`, `contracts`, `resources`, `tools`
- **Amends**: [ADR-013](ADR-013-entity-attack-phase-packet.md) D2 and D4

## Context

The server announces each phase of an attack with `EntityAttackPhase`, but an attack that turns with its target was told only where it first aimed, so the zone on the ground jumped to the true side just before the hit. A ground blow of the body was a magic `Spell`, and several monsters used one pose for two ways of striking, so a player could not read what was coming or where it would land.

## Decision

- **D1 — Five ways, read from what is sent.** A *swing* is a wedge before the body. A *slam* is a `Melee` whose half angle is the full 180°. A *shot* is a line or a fan. A *spell* is a marked circle, or a cone from the caster. A *leap* is a circle where it lands. The client derives the way in one place (`AttackPhaseView.Way`). No new attack kind, packet or field.
- **D2 — The aim is told when it locks.** On the tick on which an attack stops following its target, the running `Windup` is published again with the final aim: at most once per attack, and never for one that never followed. This amends ADR-013 D2: a `Windup` packet with `Progress` above 0 for the wind-up already shown changes only the aim and the direction. In that second word `Progress` is the share of the wind-up already gone, not of the whole attack, so a player who comes into view between the two starts the clock where the server is. The client keeps the clock, and starts no second warning, voice or pose.
- **D3 — When it locks.** A swing follows for 60 % of the wind-up. A slam has no side and never follows. A shot follows for 80 % and then flies where it aimed. A spell never follows: its circle or cone is marked at the start.
- **D4 — A volley says how wide it is.** For a shot, `HalfAngleRadians` carries half the spread (0 for one shot); the client draws the two outer lines beside the middle one.
- **D5 — Armour stops a slam.** The ground blows of `rock_golem`, `orc_warlord`, `moss_warden`, `tundra_yeti` and `gnoll_warchief` are slams, blows of the body, with damage multipliers that keep the time to kill and to die where it was. The catalog refuses a slam that reaches less far than the distance it starts from.
- **D6 — A heavy blow can be left.** A hero who starts 0.2 s after the last word about its place gets out: walking from a slam, a spell or a leap, sprinting from a swing with a multiplier of 1.3 or more. A test runs the attack system to hold this for every shipped monster.
- **D7 — A heavy slam is known by its strike sheet.** The wire carries no damage. A slam with a multiplier of 1.3 or more has a `visualVfxId` and a lighter one has none, which a test holds; the client warns of a slam by an elite or stronger monster when it has one.
- **D8 — Each way has its pose and its mark.** A shipped monster has its own clip for every way it strikes (`attack` or `meleeClip`, `attack_slam`, `attack_bow` or `attack_cast`, `attack_spell`, `attack_leap`). A mod's rig that lacks one plays `attack`.
- **D9 — Monsters have no cast codes.** The monster ranges of `SkillCastBroadcast.AbilitySlot` (`220..249`) are gone. This amends ADR-013 D4, which kept them for older decoders.

## Alternatives considered

- **A new attack kind for the slam.** A wire change for something the half angle already says.
- **Send the aim every tick.** It costs packets per observer for a place that matters only once it stops moving.
- **Send the damage multiplier.** A new field for one choice on the client, which the strike sheet already tells.

## Consequences

An attack that follows its target costs one more packet of about 60 B per observer. A shipped slam that becomes heavy needs a strike sheet, and a new attack of a shipped monster needs a clip for its way; tests fail without them. Recorded fights with monsters changed where D2 to D6 change them.

As a `Melee` attack a slam no longer gets the bonus a `Spell` gets from the attack picking below 80 % health, so a hurt `gnoll_warchief` or `orc_warlord` prefers its summons and slams while those wait. This is accepted and stays.

Every line of a zone (rim, aim line, cracks, rune, brackets) has a dark art pixel under and beside it, on every preset, so that it reads on snow and dry grass.
