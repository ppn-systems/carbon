# 314 — The sound of the world, in parts

> **Type:** refactor (and the faults of D5 to D9)
> **Scope:** desktop
> **Depends on:** 294 (merged; it added `CastVoice`, three cues and two members of the frame)
> **ADR:** none (ADR-057 D6 gets one dated line for D3 and D5; ADR-111, ADR-134 and ADR-135 keep their rules)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Audio/**` (not `GameAudio.cs`, `SoundHandle.cs`, `SoundLoop.cs`)
> - `desktop/Carbon.Desktop/Gameplay/Audio/**`, `desktop/Carbon.Desktop/Gameplay/Input/LuckyWheelSounds.cs`
> - `desktop/Carbon.Desktop.Networking/Player/SkillVfx.cs`, `desktop/Carbon.Desktop.Abstractions/Events/WorldVfxEvent.cs`, `desktop/Carbon.Desktop.Rendering/Effects/SpriteVfxLayer.cs` (D5)
> - `desktop/Carbon.Desktop.Networking/Player/LocalPlayerState.cs`, `desktop/Carbon.Desktop.Networking/World/WorldEntrySession.cs` (D8, one call each)
> - `resources/audio/audio.json` (the `spatial` of D9)
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/architecture/Carbon.Architecture.Tests/ServerAuthorityTests.cs` (one allowlist entry goes, D5)
> - `docs/audio.md`, `docs/adr/ADR-057-audio.md`
> - caller edits only: `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop.Networking/Player/ActionSession.cs`, `desktop/Carbon.Desktop.Networking/Replication/OtherActsSession.cs` (the call of `SkillVfx.Emit`)

## Context

`WorldSoundDirector` (565 lines) decides everything that is heard in the world. It holds, side by side:

- the hero's steps, strokes, jumps and landings; what the hands do; death, level, gold, diamonds and the bag; windows, pings, enchanting and repairing; doors; the journey to another world; the heartbeat;
- what others do: arrows that appear and vanish, two status effects, the boss;
- the blows, struck props, broken items and effect sheets that the renderer tells it as `IWorldSoundSink`; the beats of the forge and of a trade;
- which music and which ambience plays, with the seconds since the last blow.

Its 30 fields lie side by side too, and a journey resets some of them in a list of eight lines in the middle of `UpdateEdges`. Forgetting one is easy: the combat seconds are not in the list, so battle music goes on for up to 8 s in the town one has fled to.

`WorldSoundFrame` has 42 settable properties; every part gets all of them, twice. `WorldSoundProbe` fills them and also counts a bag of 128 slots, numbers the windows and scans 225 tiles for fires, while the doors, the same kind of question, have a class of their own.

Rules that stand several times:

- **who was in sight a frame ago**: `ActorVoices` (128 ids), the arrows (64), the status effects (64) and `BossEntranceVoice` (8) each remember it, by three different rules. `ActorVoices` says nothing about somebody who has just come into view; the status effects do so only at the first look in a world, and the arrows never;
- **a boss roars** by a rule in `BossEntranceVoice` and by another in `UpdateRemotes`;
- **which cue**: 69 ids are constants of `AudioCueIds`, 44 more are literals in `WorldSoundCues`, and further choices stand in the director, in `CreatureFamilies` and in `LuckyWheelSounds`.

The catalogue has 177 cues. Each one has a user, and no id lacks its cue; the test that says so checks one direction only.

Faults, found by reading; task 2 shows each before it is repaired:

- **The hero's own skills sound like a boss about to strike.** `VfxCue` turns `ChargeUpSmall` into `combat_boss_telegraph`. `SkillVfx.Emit` queues that sheet for every ground or arc skill of visual tier 2 and more except Whirlwind, and it is the primary sheet of `arcane_nova` at tier 1. Other sheets bring a foreign element: `flame_burst` at tier 2 plays fire for the act, earth for `ExplosionEpicLarge` and the boss's warning, all in one frame. A sheet that is `Unseen` exists for its sound alone.
- **Steps follow the key, not the hero.** The probe passes the movement input. A hero who is held by a stun or walks against a wall keeps stepping, an exhausted one steps at the pace of a sprint while Shift is down, and in a boat one hears wading, because `LocomotionSession.Water` answers dry aboard and the tile below is sea.
- **A wounded boss roars again** each time it comes back within 640 px, and each time the nearer of two wounded ones changes; only the 4 s of the cue hold it back. A slimed or hasted actor sounds again whenever it comes back into view.
- **Coins ring at every reconnect.** `RejoinAsync` calls `ResetWalletAndNeeds`, the scene goes on drawing, the gold falls to 0 and comes back: `loot_gold` and `loot_diamond`, and with the trader's window open a purchase and a sale.
- **The town's tune plays in a guild war**, because the warfield has the kind `TownHub`. The airship already asks `ArenaWorlds`.
- **A bite is heard from the middle.** `PlayAt` places a cue only when the catalogue calls it `spatial`; `move_splash`, `fishing_land` and `fishing_lift` are not.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it.

- **D1, a voice for each subject.** Classes with a name of their subject: the hero's movement; the act of the hands; what is won (gold, diamonds, bag, level); windows and results; the journey; the status effects; the arrows; the boss; the heartbeat; the blows; what breaks (props, trees, items); the fires and the rain; music and ambience in one, with the seconds of combat and the silence of death. `CastVoice`, `ThunderQueue` and `BiomeBed` stay as they are. Each holds its own state and forgets it by itself in one call when the world changes. The director keeps the order of a frame, the frame before, and nothing else. The order of today's calls stays, because it decides whose voice is taken when the 32 are full.
- **D2, a voice is handed its subject, not the frame.** `WorldSoundFrame` consists of a few small values, one per subject (the hero's stance, the health, the purse, the windows and results, the surroundings, the line in the water); a voice gets its value of now and of before. The probe composes them; counting the bag, numbering the windows and finding the fires are classes beside `DoorSounds`. A frame is still filled once and never reaches the session again.
- **D3, one place says which cue belongs to which event.** Every id is a constant of `AudioCueIds`; `WorldSoundCues` holds the tables, split by subject if one file grows past 250 lines, those of the forge, the trade and the wheel included. A voice asks a table or names one constant; no other file holds an id as text. `CreatureFamilies` keeps building its 64. The test of the catalogue runs both ways: every id asked for exists, and every cue of the catalogue has somebody who asks for it.
- **D4, one memory of who is in sight.** It answers for an id: here since the last frame, just come, or gone. The creatures, the status effects, the arrows and the boss use it and keep only what is theirs. Whoever has just come into view says nothing about what was already going on. An arrow is news when it appears, but not at the first look in a world; at a reconnect all are forgotten in silence, and none rings as a hit. The limit of six creature voices with the nearest first is a class of its own; a hit after the despawn still finds its family.
- **D5, a cast is heard once, from what is cast.** The act of the skill chooses the cue: for the hero from `ActionCue` as today, for others the same element placed at the caster, through the class that hears their swings (the `combat_skill_*` cues stay shared with the hero, as today). The sheets of a cast are silent. So `SkillVfx` queues only what is drawn, the ground skills, and marks it silent; `Unseen` and the sheets that existed to be heard go, and with the rotation of Whirlwind the use of `SkillCatalog` in `SkillVfx.cs`, so its entry in `ServerAuthorityTests` goes too. What an attack phase of a monster queues sounds as today, and so the warning is a monster's alone.
- **D6, steps are ground covered.** A step falls each 68 world units the drawn hero has moved, each 81 when faster than halfway between `BaseWalkSpeed` and `SprintSpeed`: that is today's pace at both speeds. The first step of a walk falls after half of that, so that a short move is heard. Whoever stands still, whatever the key, makes none, and swims no stroke. A leap of more than a tile in one frame is a teleport and counts nothing. On an animal the ground sounds at the animal's pace. Aboard a boat there is no step (`BoatAboard.IsLocal`).
- **D7, the boss roars once.** One class decides it: at its entrance, or at its first wound when it was there all along, and at a new phase. A boss that has roared is remembered until the world changes. The music of the boss comes and goes as today.
- **D8, a reconnect keeps the purse.** It forgets the number of the last wallet message, so that the new link's first one is taken, and leaves the amounts; the needs are treated as today. Entering with a character resets both, as today.
- **D9, the rest**: an arena never plays the town's tune, it plays that of the dungeons; a journey ends the seconds of combat; `move_splash`, `fishing_land` and `fishing_lift` are `spatial` with a `maxDistance` of 720. The hero's own splash is played without a place and stays in the middle.
- **D10, nothing else that is heard changes**: no new file, volume, cooldown or cue.

## Tasks

1. Before the split, on the old code, commit a recorded run: a scripted journey handed to director and engine frame by frame. Written down, in order, are the cue, its volume and its pan, each stop, and every change of music and ambience. Derive its catalogue from `audio.json` in the test: each cue gets one file named after its id, no jitter and pitch 1, so that no draw of lots shows (`NamedAudio` already names files). The script has: walking, sprinting, jumping, wading, swimming; each floor and biome; every act and each of the nine skills at three tiers, own and another's; a blow of every kind, a kill before and after the despawn; a wound to a boss that leaves and returns; arrows; status effects; doors, fires, rain, thunder, a bite; gold, bag and level; windows and results; low health; death and return; a journey to the town, to a cave and to the warfield. It passes before and after; the only lines that may change are those of D4 to D9, each in the commit that repairs it.
2. One test for each fault above that fails on the old code. For the reconnect: a hero with gold and diamonds rejoins, and neither the purse nor the ear notices.
3. The three allocation tests of today (`Director_Update_SteadyState_AllocatesNothing`, `Director_FightStormAndLowHealth_AllocatesNothing`, `Director_StatusTransitions_AndStructureSiege_PlayCuesWithoutAllocating`), and one more over probe and director together, with 100 monsters, 20 players and 40 arrows of which some come and go.
4. D3, then D2, then D4; then D1 voice by voice, each its own commit that deletes the old code. Each voice gets tests of its own that need no director.
5. D5 to D9, each its own commit with its lines of the recording. `No_sheet_of_a_skill_that_lands_on_its_caster_is_drawn` then says that such a skill queues no sheet; `OtherPlayer_ActionWithoutAWeapon_IsSilent...` loses its two rows with a skill to a test that hears their element once. In `RecordedRun/Recording.txt` the lines of the sheets a cast no longer queues go, in the commit of D5, and no other line changes.
6. `docs/audio.md`: the table of cues and the three sections on creatures, steps and skills say what is; the dated line in ADR-057.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111): a rule stands once; more partial files are not a split.
- At most seven constructor parameters per class. No common interface for the voices: the director calls each by its type.
- Old code goes in the commit that replaces it. No forwarding member, no `Obsolete`, no interface with one implementation unless a test needs it.
- 0 bytes a frame, also while cues start. Fixed storage, as today; when it is full, whoever is not remembered is silent. The memory of D4 holds at least the 160 ids of task 3's scene (or there is one per kind); `ActorVoices` has 128 today.
- `ServerAuthorityTests` refuses new numeric constants in `desktop/` with a gameplay word in the name (`speed`, `cast`, `gold`, `health` and the like): name them after the sound.
- `GameAudio` and `Carbon.Graphics.Audio` stay as they are; the renderer tells the sound layer only through `IWorldSoundSink`. No new layer edge: whether the hero is aboard is found out by the probe.
- Zero warnings, no suppression, no new package or project, no wire change.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No type this prompt touches under `Carbon.Desktop.Audio` or `Gameplay/Audio` has more than 250 lines; the director has at most 150.
- [ ] `git grep -nE '"[a-z]+_[a-z_]+"' -- desktop/Carbon.Desktop.Audio desktop/Carbon.Desktop/Gameplay/Audio` finds only `AudioCueIds.cs`.
- [ ] `git grep -nw "Unseen" -- desktop/Carbon.Desktop.Networking/Player/SkillVfx.cs desktop/Carbon.Desktop.Abstractions/Events desktop/Carbon.Desktop.Rendering/Effects` finds nothing.
- [ ] The recorded run changed only in the lines of D4 to D9; the pull request shows them before and after.
- [ ] Each test of task 2 failed before its repair and passes after it.
- [ ] Each of the nine active skills starts exactly one cue per cast, own and another's, at every tier (the arrows it looses, the blows it deals and the status effects it gives, such as `war_haste`, aside), and none starts `combat_boss_telegraph`.
- [ ] The test of the catalogue fails when a cue without a user is added and when a user names a cue that does not exist.
- [ ] The four allocation tests report 0 bytes.
- [ ] The pull request shows types and lines before and after, says that nobody listened, and lists what was not run.
- [ ] No existing assertion got weaker; the ones task 5 names, the recording among them, are the only ones that changed.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- New sounds and what is silent today: hoeing, sowing, watering and picking, fireworks, a finished craft, a boat under way, the steps of others.
- Sound behind rock or under a roof, the mixer, the voice pool, loading and reloading (`GameAudio`), the menu's sounds, mastering.
- How a skill or a cast looks. Other faults you find: list them in the pull request, do not repair them.
