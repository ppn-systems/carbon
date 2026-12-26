# 318 — Monsters with blows of their own

> **Type:** feat
> **Scope:** engine, desktop, contracts, resources, tools
> **Depends on:** 303 part 2, 297, 305
> **ADR:** ADR-158 (a blow is told before it lands), written here, Accepted by delegation of the owner; it amends D2 and D4 of ADR-013
> **Declared paths:**
> - `engine/Carbon.Combat/Attacks/**`
> - `engine/Carbon.Creatures/Definitions/{AttackProfileDefinition,MonsterCatalog}.cs`, `engine/Carbon.Progression/Actors/{MonsterArchetypeSpec,WorldActorCatalog}.cs`
> - `resources/config/monsters.json`, `resources/art/monsters/**`, `resources/art/README.md` (the clips of a monster)
> - `contracts/Carbon.Contracts.Entities/AbilityInputEncoding.cs`, `contracts/Carbon.Contracts.Entities/S2C/EntityAttackPhase.cs` (comments only)
> - `desktop/Carbon.Desktop.Abstractions/World/Combat/{ActionAnimationKind,ActionDurations,HeroAttackTiming,AttackPhaseView}.cs`
> - `desktop/Carbon.Desktop.Networking/Replication/AnnouncedAttack.cs`, `desktop/Carbon.Desktop.Networking/Player/AttackPhaseEffects.cs`
> - `desktop/Carbon.Desktop.VectorArt/Animation/Poses/MonsterAttackAnimator.cs`, `desktop/Carbon.Desktop.Audio/WorldSoundCues.cs`
> - `desktop/Carbon.Desktop.Rendering/Effects/{ActionVfxRenderer,AttackTelegraphRenderer}.cs` and new files beside them, `desktop/Carbon.Desktop.Rendering/Effects/Skills/MonsterAttackPainter.cs`
> - `desktop/Carbon.Desktop.Rendering/World/Actors/{ActorClipResolver,MonsterClip}.cs`
> - Caller edits only: `server/Carbon.Application/World/Monsters/MonsterSpawnService.cs` (the event that goes), `desktop/Carbon.Desktop.Rendering/World/GroundPass.cs`, `desktop/Carbon.Desktop.Rendering/World/Actors/{WorldActorRenderer,RemoteActorPresenter}.cs`, `desktop/Carbon.Desktop.Networking/Replication/{OtherActsSession,RemoteEntityState}.cs`, `desktop/Carbon.Desktop.Rendering/Effects/Skills/CastFrame.cs` (it takes its length from an action kind)
> - `tools/screenshots/**` (the line-ups of monsters and their attacks, one capture subject, scenarios)
> - `tests/contracts/**`, `tests/engine/**`, `tests/desktop/Carbon.Desktop.Tests/**`, `tests/server/Carbon.Host.Tests/**`, `tests/tools/Carbon.BalanceSim.Tests/**`
> - `docs/adr/ADR-158-*.md`, `docs/adr/ADR-013-*.md` (the pointer), `docs/monsters.md`, `docs/art/combat-animation.md`, `docs/balance/**`, `docs/screenshots/318-*/**`, `docs/screenshots/{monsters,boss}_attack_phases.png`

## Context

Monsters already fight in several ways, but a player cannot tell them apart in time. The 45 kinds in `monsters.json` have 144 attacks: 49 spells, 40 swings, 33 leaps and 22 shots. `AttackSystem` carries them out, `EntityAttackPhase` announces each phase with kind, shape, aim, reach and length, and `AttackTelegraphRenderer` draws the zone. Followed through the code on master 849373efa:

- **`MonsterBowShot`, `MonsterSpellCast` and `MonsterHeavySlam` are a second, dead language.** They are values of the client's `ActionAnimationKind` from the time before ADR-013. Nothing in the game sets them; only the picture tool and a test do. Two good effects, `MonsterAttackPainter.SpellCast` and `Slam`, hang on them, so no player has seen either. `MonsterStrike` lives: it is the bite of a pet.
- **The wind-up shows the wrong place.** A swing and a cone go on turning with their target for the first 60 % of the wind-up, a shot for all of it, but the client is told the aim only when a phase starts. The golem's swing (18 ticks wind-up, 3 of lunge) turns for 10 ticks; a hero running past moves 60 units in them, and the wedge on the ground jumps to the true side 0.1 s before the hit. The line of a shot points to where the hero was when the archer began.
- **A cone leaves hardly any time.** It locks at 60 %. A hero in the middle of the shaman's cone (reach 100, 30° to each side) walks (180 units a second) 0.23 s to its edge, and 0.43 s are left to see it and go. So it is with `bloom_moth` and `cinder_salamander`.
- **A slam is a purple spell.** The ground blow of `rock_golem`, `orc_warlord`, `moss_warden`, `tundra_yeti` and `gnoll_warchief` is a `Spell` with a circle where the target stood. It counts as magic, looks like a wraith's, and nothing joins it to the body that slams. The yeti's bursts as a lightning strike (`visualVfxId` 17), with the sound of one. The only true ones are a `Melee` of 180° around the body: the heavy blow of `crypt_warden` and the light ones of `drift_jelly` and `reef_siren`.
- **The pose lies.** `MonsterAttackAnimator` falls back to the clip `attack` without a word. A spell looks like a bite with `wild_slime`, `slime_king`, `frost_wolf`, `orc_warlord`, `crimson_demon`, `abyss_eel` and `gnoll_warchief`; a shot looks like a swing with `crimson_overlord`, `glacial_titan`, `sun_scarab_pharaoh` and `crypt_spider`. The golem swings with `attack_slam` and slams with `attack`.
- **A volley shows one line.** 12 attacks fan 3 to 7 shots over 24° to 60°; the client learns of the fan when it flies.
- **Colour does not help**: `MonsterEffectTints` gives every zone of a monster the colour of its status effect. Shape and pose must tell.
- **Leftovers of older ways**: `AbilityInputEncoding.MonsterMeleeCastOffset` and `MonsterProjectileCastOffset` (retired by D4 of ADR-013, which kept them for older clients); `ProjectileLaunchedEvent` and `ArcHeight`, which the game only throws away; and in `MonsterArchetypeSpec` a second table of damage, wind-up, reach and shot for 17 kinds, already wrong (golem 16 damage, `monsters.json` 27), read by one test.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

The rules of `docs/art/look.md` hold: whole art pixels on the ground, shape before colour, anticipate, strike, settle; one focal point.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Sizes in D8 and D9 are where to start from: change one when the picture is better for it, and say so.

What is struck, and when it is told:

- **D1, five ways to strike, told by what is sent today.** *Swing*: a wedge before the body. *Slam*: a circle around the body, which is a `Melee` whose half angle is a full 180°. *Shot*: a line, or a fan. *Spell*: a circle where it is marked, or a cone from the caster. *Leap*: a circle where it lands. What the body does goes out from the body; what magic does lies where it is marked. The client derives the slam in one place (`AttackPhaseView`), with a small tolerance for the angle. No new `AttackKind`, packet or field.
- **D2, the aim is told when it locks.** On the tick on which an attack stops following its target, `AttackSystem` publishes the running `Windup` again with the final aim; it goes out as the packet that exists, once per attack at most, and never when the attack never followed. The client keeps the clock of a phase it already shows and takes only aim and direction. The warning sheets, the voice and the pose do not start again.
- **D3, when it locks.** A swing follows for 60 % of the wind-up, as today; a slam has no side and never follows. A shot follows for 80 % and then flies where it aimed. A spell never follows: a cone is marked at the start like a circle, so `SpellAttackRule` has one rule. How far each kind leads a runner, and the share by rank, stay.
- **D4, a volley says how wide it is.** For a shot `HalfAngleRadians` carries half of the spread (0 for a single one), and the client draws the two outer lines beside the middle one.
- **D5, who slams.** The attacks below become `Melee` with 180°, no lunge, and the shockwave (`visualVfxId` 41). Wind-up, travel, cooldown, rank, health limits and status effect stay. A slam never reaches less far than the distance it starts from; the catalog refuses one that does.

  | Monster | Attack today (reach, radius) | Slam (reach, radius) |
  | :--- | :--- | :--- |
  | `rock_golem` | 60, 48 | 52, 60 |
  | `orc_warlord` | 65, 48 | 56, 64 |
  | `moss_warden`, its second from elite on | 72, 52 and 72, 67 | 56, 64 and 66, 76 |
  | `tundra_yeti`, its second from elite on | 70, 50 and 80, 64 | 58, 66 and 68, 78 |
  | `gnoll_warchief`, the one of 36 ticks | 90, 96 | 84, 96 |
  | `crypt_warden` (a slam already) | 76, 68 | 64, 68 |

- **D6, the strength stays.** A slam counts as a blow of the body, so armour stops it and magic resistance does not. Set its `damageMultiplier` so that `docs/balance/ttk-by-monster.csv` keeps `ttk_s` to the last digit and `ttd_s` within 1 s for `rock_golem` (12, 18, 23, 24, 29), `moss_warden` (20, 26, 27, 33) and `tundra_yeti` (13, 16, 17, 20); the warlord and the warchief take the mean ratio of those three. `balance-report.md` keeps 0 critical violations and gets no new warning.
- **D7, a heavy blow can be left.** A hero who stands where the blow is worst and starts 0.2 s after the last word about its place gets out by the shortest way: walking (180) from a slam, a spell and a leap, sprinting (300) from a swing with a multiplier of 1.3 or more. An attack that fails gets a longer wind-up, also where D5 keeps it, not a smaller zone. A shot is judged by D3 alone.

What is seen:

- **D8, each way has its pose.** `attack` or the rig's `meleeClip` for a swing, `attack_slam` for a slam, `attack_bow` or `attack_cast` for a shot, `attack_spell` for a spell, `attack_leap` for a leap. The raised arms of `moss_warden` and `tundra_yeti` are slams already: rename the clip. `death_knight` casts with `attack_cast`: rename that one to `attack_spell` (`crypt_warden` borrows it). `rock_golem` and `orc_warlord` swing with `attack` and lose their `meleeClip`, `gnoll_warchief` too. New clips with phase marks: a spell for `wild_slime`, `slime_king`, `frost_wolf`, `orc_warlord`, `crimson_demon`, `abyss_eel` and `gnoll_raider` (the warchief borrows its clips), a shot for `crimson_overlord`, `glacial_titan`, `sun_scarab_pharaoh` and `shore_crab` (the spider borrows them), a slam for `drift_jelly` and `reef_siren`. A spell gathers inward and holds still; a shot points at its target; a slam lifts the whole body. A shipped monster never falls back; the fallback stays for mods.
- **D9, each zone has its mark**, in the colour of the zone, 1 art pixel thick: a slam has 6 short cracks that grow from the feet with the fill; a marked spell has a still four-pointed rune in its middle and a dashed line from its caster; swing, cone and leap stay as they are. On Low the rim, the fill and the line or cracks only.
- **D10, the strike is seen where it falls.** `MonsterAttackPainter.Slam` is drawn at the feet and as wide as the slam, `SpellCast` at the hands of a caster, the bow's release at a rig with `attack_bow`, each for 0.24 s from `StrikeSeconds`, chosen by a pure function of the announced attack apart from the class that draws. The sheet of a slam (`visualVfxId`) stands at the feet too, not 22 units ahead. The warning sheets of elites and stronger show for a slam that is a heavy blow (a multiplier of 1.3 or more) as they do for a spell. Sounds come with the effect as today; no new cue.
- **D11, what is dead goes**: the three action kinds with every `switch` arm, `ResolveMonsterFallbackClip`, the two cast offsets (the end of the player's codes is said by their own number), `ProjectileLaunchedEvent` and `ArcHeight` with their keys in `monsters.json`, and the five members of `MonsterArchetypeSpec` that repeat an attack. A test that counted launches counts what `IAttackEffects` was asked for.

## Tasks

1. On the old code, kept for the pull request: the balance report, `monsters_attack_phases.png` and `boss_attack_phases.png`, and a table made by a test of all 144 attacks: way, clip, ticks between the last word about the place and the hit, seconds needed to leave.
2. Tests, red first where they name a fault:
   - `A_swing_at_a_runner_is_announced_where_it_strikes`
   - `A_locked_shot_flies_where_it_was_announced`
   - `An_attack_that_never_follows_is_announced_once`
   - `A_second_word_about_the_aim_keeps_the_clock_and_starts_no_sheet_or_voice`
   - `Every_heavy_attack_of_every_monster_can_be_left` (runs the real `AttackSystem` with a hero who leaves, not a formula)
   - `A_slam_strikes_all_round_and_reaches_whoever_started_it`
   - `Every_shipped_monster_has_a_pose_for_each_way_it_strikes`
   - `The_poses_of_two_ways_differ_in_every_monster`
   - `A_volley_shows_its_outer_lines_where_the_shots_fly`
   - `Zones_and_strikes_allocate_nothing_in_a_frame`
3. D2 to D4, then D5 to D7 with the balance report, then D8 to D10, then D11; each its own commit that deletes the old code. Look at the pictures at full size and go on until each way is told from the others in black alone.
4. Pictures, before and after side by side: both attack sheets with one row per way for every monster named above, in colour and in black; and live, 1280x720, Vietnamese client, with a new capture subject `windup` that waits for a monster on screen past its lock, as new scenarios beside `r4mon_tundra`, `r4mon_savanna`, `monsters_far` and `monsters_night`.
5. ADR-158 (five ways, the second word about the aim, when each locks, armour against slams, the cast offsets that go), the pointer in ADR-013, the roster and section 3 of `docs/monsters.md`, section 3.7 of `docs/art/combat-animation.md`.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split. A type you add has at most seven constructor parameters.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation, no reader for the old keys.
- No packet, field, enum value on the wire or stored form changes. Health, speed, level and loot of no monster change.
- Deterministic simulation. 0 bytes on the tick and per frame in steady state; `*WorldTick*` not slower beyond its noise, at most +0.3 ms CPU p50 with `CARBON_FRAME_STATS=360`.
- Recorded fights change where D2 to D6 say so; name the decision for each recording you replace. Sight, walls and the birth of a shot are those of 303.
- Zero warnings, no suppression, no new package or project.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] The tests of task 2 pass, and the pull request lists which were red before.
- [ ] The table of task 1 stands in the pull request before and after; no heavy attack misses D7, no monster has one pose for two ways.
- [ ] The three rows of D6 hold, with 0 critical violations and no new warning; every other row that moved is named with its reason.
- [ ] `git grep -nE "MonsterBowShot|MonsterSpellCast|MonsterHeavySlam|MonsterMeleeCastOffset|MonsterProjectileCastOffset|ProjectileLaunchedEvent" -- contracts engine server desktop tools tests` finds nothing.
- [ ] The pictures of task 4, the tick benchmark and the frame figures of base and branch are in the pull request; Low and Reduce Flashes have a test or a picture.
- [ ] ADR-158 is accepted, and the documents say what the game does.
- [ ] No existing assertion got weaker, except those that pin what D2 to D5 change, which the pull request lists.

## Verification

```bash
dotnet test tests/Carbon.Contracts.Tests.slnx -c Release
dotnet test tests/Carbon.Engine.Tests.slnx -c Release
dotnet test tests/Carbon.Host.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/tools/Carbon.BalanceSim.Tests -c Release
dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New monsters, attacks or status effects, which attack a monster picks and how it keeps its distance, how pets fight, projectiles in flight and their look, new sounds, the look of arrivals. Faults you find: list them in the pull request, do not repair them.
