# Prompt 479: the one that follows

Decided by [ADR-231](../adr/ADR-231-the-one-that-follows.md). This branch stands on prompt 461 (`feat/461-what-lives-in-the-deep`), which stands on 459. It uses the heard and seen signs of prompt 477 (`feat/477-the-dark-that-listens`): merge that branch when its coordinator says so. The pull request opens when 459, 461 and 477 are in `master`.

## Goal

Alone and far from the way up, the player is followed by something real. They hear it, see its eyes, learn to fear the moment their lantern sinks, and can beat it.

## Findings

- Hidden creatures exist: `AiState.Hidden`, `HiddenState`, `AiTacticsComponent.EmergeTicks`, sent as `ActorVisualEffectMask.Hidden` by `EntityPicture`; `NameplateLayout` already hides their names, `FigureArrival` and `MonsterClip` draw the coming out.
- `Buildings.Lights.IsInLight(tx, ty)` (`StructureLights`) tells the light of buildings. `ItemArchetype.Light` holds the radius of a carried light; `hand_torch`, `iron_lantern` and `soul_lantern` are worn in an accessory slot and may also be held. Nothing on the server asks for a carried light today. The client resolves it in `PlayerLightProfile`; the rule for the radius must become one rule both use.
- `MonsterSpawnerSystem` fills an area by budget. A follower of one player is no such budget: it needs a small rule of its own.
- `EnemyLoss`, `FleeState` and `Retreat` already end a chase and a fight.
- `ActorVisualEffectMask` and `AiState` are bytes or flags with few free values: look before you add.

## Decisions already made

Beside the ADR:

- Archetype 155, status effect id 40 `sinking_light`, a debuff the server sets for the seconds the carried light sinks. The client lets the light sink because of it, also with `ReduceFlashes` (then as an even fade).
- All numbers stand in configuration beside the others of the underworld. Start with: 60 tiles from the nearest ascent for 3 minutes; no other player within 24 tiles; follows 30 to 120 seconds; goes away without a blow in half of the cases; pause 8 to 16 minutes; light sinks for 4 seconds; sign 1.2 seconds; a leap of 6 tiles at most.
- Randomness is the server's gameplay randomness, never the world seed.
- The follow-and-wait is `AiState.Stalk` with a state class of its own. Who gets a stalker, and when, is a rule apart from the mind and apart from the spawner.
- It sees and paths like others and never passes a wall. When it loses the player behind walls, it gives up and is taken away out of sight.
- It is drawn almost as dark as the ground; the eyes give no light to the ground. Long arms, a bent back, a slow walk on all fours that rises before the leap. No blood.

## Tasks

1. **Shape first.** The creature in `resources/art` with walk, stand, rise, leap, struck, flee and death; a picture of it in each region, in the dark with its eyes, and lit when struck, beside the hero. Look and improve twice, push, and tell the coordinator; the owner sees it. Go on with the rest meanwhile.
2. The carried light as one rule on both sides, and what counts as lit: building, fire, carried light by its radius, lava within three tiles.
3. Who is followed, birth out of sight, the pause.
4. `AiState.Stalk`: follow, stop, light, sinking, sign, leap, giving up, fleeing.
5. Signs on the client from 477, at the creature's own place, slightly other than the false ones.
6. Level, blow, experience, gem chance from existing tables; codex, achievement, both languages (`Kẻ Nối Gót`), no bounty for it.
7. Balance simulation: a lone hour below with and without it. Stay within 1.1 to 1.5 of the surface's hour; say what you changed if not.

## Tests

- None follows near an ascent, with company, in a fight, on the surface or in a mine; never two for one player, also after a reconnect.
- It enters no lit tile over many seeds and minutes, unless the carried light is sinking; fixed light holds it even then.
- No leap without the sign and its full length; a step aside, a blow or reaching fixed light in that time foils it.
- A fresh hero of the right level keeps at least two thirds of full health after one leap.
- It gives up at an ascent, at company, at death and when the player leaves, and nothing of it is left in the world.
- The client is sent it only within sight, with no name until it is struck. Server and client give the same radius for the same lights.
- No allocation in the tick; 200 players alone in the underworld, each followed, stay within the limit of the underworld case in `TickTimingReport`.

## Declared paths

`contracts/Carbon.Contracts.{Entities,Maps,Items}/**`, `engine/Carbon.{AI,Creatures,Combat,Items,Economy,Maps,Configuration}/**`, `server/Carbon.Application/World/**`, `app/Carbon.App.{Abstractions,Audio,Hud,Networking,Rendering,VectorArt}/**`, `resources/{config,localization,art,audio}/**`, `tools/{balance-sim,screenshots}/**`, `docs/{gameplay,world,balance}/**`, `docs/art/dread.md`, `docs/screenshots/479-the-one-that-follows/**`, `docs/execution/479-the-one-that-follows.md`, `tests/**`.

## Out of scope

False signs (477), the interface (478), ordinary mines, a new item, a new opcode.

## Definition of done

- [ ] The tests above pass and fail with their change taken out.
- [ ] Pictures of the shape and a filmstrip of following, sinking light, sign and leap are in the pull request.
- [ ] The table of the balance simulation is in the pull request.
- [ ] `CI OK` is green.
