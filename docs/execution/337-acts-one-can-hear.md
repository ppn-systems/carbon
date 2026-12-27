# 337 — Acts one can hear

> **Type:** feat
> **Scope:** desktop, resources/audio, tools
> **Depends on:** 316 (the scene), 318, 325, 326 part 1 (the season's session), 327 pull request 2, 333 (all but 316 and 326 edit the cues or the audio table)
> **ADR:** none (ADR-057, ADR-111 and ADR-135 keep their rules; ADR-057 gets a dated line)
> **Declared paths:**
> - `desktop/Carbon.Desktop.Audio/**`, `desktop/Carbon.Desktop/Gameplay/Audio/**`
> - `desktop/Carbon.Desktop.Abstractions/World/Combat/ActPicture.cs`, `desktop/Carbon.Desktop.Abstractions/World/Seasons/FireworkView.cs`, `desktop/Carbon.Desktop.Networking/Session/FireworkShow.cs`, `desktop/Carbon.Desktop.Rendering/World/FireworkShape.cs`
> - `desktop/Carbon.Desktop.Hud/Windows/CraftingTab.cs`
> - `graphics/Carbon.Graphics.Audio/AudioEngine.cs` (who may read `SfxLoadScale`, D4)
> - `resources/audio/audio.json`, `resources/audio/ATTRIBUTION.txt`, new files under `resources/audio/sfx/**`
> - `tools/audio/**`
> - `tests/desktop/Carbon.Desktop.Tests/**`, `tests/graphics/Carbon.Graphics.Audio.Tests/**`
> - `docs/technical/audio.md`, `docs/audio/337-acts-one-can-hear.ogg` (new), `docs/adr/ADR-057-audio.md` (one dated line)
> - Caller edits only: `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs`, `desktop/Carbon.Desktop.Hud/HudOverlayRenderer.cs`, `desktop/Carbon.Desktop.Rendering/World/{FireworkRenderer,FireworkLights}.cs`

## Context

Prompt 314 gave the ear of the client one class per subject. What they say has gaps:

- **Hands.** `WorldSoundCues.ActionCue` and `OtherSwingCue` answer nothing for `Till`, `Sow`, `Pour`, `Pluck`, `Dig`, `Fell`, `Reach` and `Kneel`. The whole work of a field is silent, the hero's and another's.
- **When a hand is heard stands twice.** `ActPicture.ContactFraction` says that sound starts at the contact of an act. `ActVoice` follows it for the hammer only and starts a meal with the pose; `ActorVoices` has its own arithmetic. That arithmetic also leaves out everyone who walks, though `ActPicture.IsShown` lets a sower walk.
- **Fireworks** rise for 0.7 s, burst for 1.7 s and light the ground, without a sound. `FireworkView` has no number, so nobody can tell a new one from the last.
- **Craft and smelting.** Goods for the bag ring only while no window is open (`SpoilsVoice`), and one crafts in a window. The server sends no word that a craft was done; the client sees the bag change. An open furnace shows `FurnaceView.OutputCount`.
- **Others are ghosts.** Only the hero has steps (`HeroMovementVoice`). No player, monster, wing or hoof is heard until it strikes. On an animal the hero's own steps are heard, only faster, and calling the animal is silent.
- **Boats.** Aboard, the hero makes no sound at all, by rule.

Not silent, against what one might think: a door moved by anybody within 4 tiles (`DoorSounds` reads the building, not the hand), a deal with a trader (`trade_buy` and `trade_sell`, when the gold changes), and arrows after a lost link: `SightedRound.Forget` rings no hit, and `SightTests` hold it. Leave these alone.

The generator cannot be used for this today. `build_audio_assets.py` wants a downloaded pack and all music for any run, and writes every file and `ATTRIBUTION.txt` anew. Only `build_creatures()` seeds each file by its own name, and only a Python shell can call it.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Volumes, lengths and distances are where to start from: change one when the numbers of D9 are better for it, and say so.

**D1. What earns a sound.** What a player does and waits for (an answer), and what comes near (a warning). What repeats without news stays silent.

| Sound | Files | Heard when | Volume: own / another's | Reach |
| :--- | :--- | :--- | :--- | :--- |
| `farm_till` | 2 × 0.30 s | the hoe lands | 0.55 / 0.35 | 560 |
| `farm_sow` | 2 × 0.25 s | the seeds fall | 0.40 / 0.25 | 420 |
| `farm_pour` | 2 × 0.90 s | the water runs | 0.50 / 0.30 | 420 |
| `harvest_pick` | those of today | a crop is reaped; another picks something up | 0.60 / 0.35 | 560 |
| `dig_spade` | those of `farm_till`, pitch 0.75-0.85 | each of the four strokes | 0.55 / 0.35 | 560 |
| `firework_rise` | 1 × 0.70 s | it is lit | 0.40 | 1000 |
| `firework_burst` | 2 × 1.40 s | it bursts | 0.70 | 1400 |
| `craft_done` | 1 × 0.50 s | what was asked for reaches the bag | 0.50 / - | - |
| `smelt_done` | 1 × 0.60 s | the open furnace shows one piece more | 0.30 / - | - |
| `mount_call` | 2 × 0.60 s | somebody in sight gets on an animal | 0.55 / 0.35 | 560 |
| `hoof_soft`, `hoof_hard` | 2 × 0.22 s each | a horse or stag runs, on earth or on stone and wood | 0.35 / 0.25 | 560 |
| `step_*` | those of today | another walks | 0.30 / 0.20 | 420 |
| `step_heavy` | 2 × 0.35 s | something of stone, or a boss, walks | - / 0.35 | 560 |
| `wing_beat` | 2 × 0.30 s | something winged flies past | - / 0.20 | 420 |
| `boat_wash` | 3 × 0.80 s | a boat is under way, each 138 units | 0.35 / 0.22 | 560 |

Reach is `maxDistance` in world units; the fall with distance is the one of `SpatialPanner`. What another does has its own cue (`*_other`), as swings have, so nobody uses up the hero's cooldown. `harvest_pick` itself is the cue of today and stays as it is, bushes and its 720 units included; the 560 are for `harvest_pick_other`. No new cue ducks the music. In the voice pool the hero's hands have the priority of `harvest_pick`, fireworks 45, a passer 10 and a heavy one 20.

**D2. What stays silent on purpose**: a chest, a furnace or a switch another reaches for (the client is not told what the hand reached); the start of taking a building down (its end is heard); kneeling; another's meal or drink; getting off an animal; pets, villagers, slimes, insects and casters that only move; everybody who swims in deep water, jumps, lies dead or stands. `docs/technical/audio.md` lists them with the reason, so that the next reader does not take them for gaps.

**D3. An act is heard at its contact, by one rule.** `ActPicture` answers whether a contact was passed between two moments of an act, for every act, with its strokes (a dig has four) and the quicker mending. `ActVoice` and `ActorVoices` ask it and lose their own arithmetic; a meal and a drink move to their contact too. An act that `IsShown` hides is not heard. The hero reaping hears `harvest_pick` only on a tile: a thing picked up from the ground has `loot_item` when it arrives.

**D4. Passers-by.** The probe fills a fixed array with at most 16 players and monsters, the nearest within 560 units of the camera, where the ear is: who, where, what is under them, how they move. A voice reads it as `DoorVoice` reads the doors, and never reaches the session.

- One stride rule for all: the counting in `HeroMovementVoice` (the first step after half a stride, no step for a leap of more than a tile) becomes a part of its own; hero, passers and boats use it with their own length. Feet have the two strides of today, hooves the longer one, heavy feet 110, wings 90.
- A table beside `CreatureFamilies` gives the gait: flying ones have wings, stone and every boss that does not fly or slide a heavy step, beasts, undead and humanoids feet, the rest none. A second one gives each mount hooves or paws; the wolf has paws, which sound as steps. A test fails for a monster or a mount without an entry.
- At most four sounds of passers at once, the nearest first. `CreatureChoir` already does this for six: give it its size, do not write a second one.
- While the load cap is at work (`AudioEngine.SfxLoadScale` below 1) no passer starts a sound. A crowd must not push down the blow the hero has to hear.
- Whoever has just come into sight is no news: a mount already ridden is not called, a walk begins with half a stride. A lost link forgets all.

**D5. Fireworks.** A `FireworkView` has a running number that `FireworkShow` gives and `Clear` does not set back. The voice keeps the highest number it has heard rise and burst, so each is heard once at any frame rate. One found in the sky on arrival, or older than 0.3 s, is not heard to rise. The 0.7 s are written once, beside the view; `FireworkShape` reads them, and `firework_rise` is as long.

**D6. Craft and smelting.** The crafting tab says which recipe it asked for. A small class beside the probe waits up to 3 s until the bag holds more of the output than before, then counts one craft done; five at once ring once. Nothing rings at the press, for a refusal, or for the same item picked up without having asked. For the furnace: one piece more in the output of the same tile while its window is open, with 1 s between two.

**D7. Boats and animals.** A boat on its way washes, rowed or under sail, for the hero and others alike; a boat that lies still is silent. Calling an animal is the edge from on foot to riding (`MountRiding.Resolve`), at most once in 1.5 s for one rider, so a hand that runs over the hotbar does not make a stable. No sound for the hero in the first frame in a world.

**D8. Settings of the picture do not touch the ear.** Reduce Motion, Reduce Flashes and Low change no sound; whoever sees less needs the ear more. All new cues are on the SFX bus and follow its slider. No new setting.

**D9. Every sound is made here, and proven by numbers.** Nobody can listen on your machine, so do not say that something sounds good.

- The generator gets a run without packs: `--synthesized` builds the sounds that have a seed of their own (creatures, thunder, heartbeat, whatever else is seeded by then, and the 24 new files), only where the file is missing, and puts their lines in place in `ATTRIBUTION.txt`. `--force <path>` builds one again. No shipped file and no other line changes. Building twice from nothing gives the same samples.
- Build from the parts there are (`bandpass`, `env`, `clicks`, `voice`, `swell`, `splash`); two takes of a sound have different seeds. Then `master_audio.py` with these targets for the loudest 100 ms: hooves -15, wings and boats -16, farm, mount and rising -13, burst -11, craft and smelting -14 dBFS. The rule for `step_` holds for the heavy one.
- `measure_audio.py` is rewritten as something one can read, and adds the centre of the spectrum. With a list of files it prints the table for the pull request. The centre must lie here: till 200-900 Hz, sow 2000-5000, pour 800-3000, rise 1500-4000, burst 200-2000, craft 700-2500, smelt 1500-4500, call 300-1500, soft hoof 100-500, hard hoof 700-2200, heavy step 60-350, wing 150-900, wash 300-1800.
- Tests on the shipped files, decoded as the game does: length within 10 % of D1, peak at most -2.5 dBFS, the loudest 100 ms within 2 dB of its target, first and last sample at most 0.01, mean at most 0.002, no full-scale sample.
- **A listening sheet for the owner**: `tools/audio/listening_reel.py` writes one mono Ogg Vorbis file at 22,050 Hz, at most 90 s and 1 MB. First each new sound twice at its volume in the table, then four scenes over the music at its shipped level: a field, a festival, a street with five passers, a ride and a row. It is committed as `docs/audio/337-acts-one-can-hear.ogg`, and the pull request says what is heard at which second.

**D10. Nothing per frame.** 0 bytes in steady state with 16 passers, a sky of 24 fireworks and a boat; the voices together take at most 0.05 ms a frame (p50) on your machine.

## Tasks

1. Before anything else, on the old code, new scenes for the recorded run (`SoundRunScript`): a field worked by the hero and by another, a dig, three fireworks, a craft and a smelt, five passers of each gait, a ride, a row, a lost link in the middle. Record what is heard today and commit it.
2. The generator, the mastering, the measuring and the files (D9), with the tests on them. No voice yet.
3. The voices one by one, each a commit with its cues and tests, red first:
   - An_act_is_heard_at_its_contact_own_and_anothers (every act), A_dig_is_heard_four_times, A_sower_who_walks_is_heard, A_thing_picked_up_is_heard_once
   - A_firework_rises_and_bursts_once_at_any_frame_rate, A_firework_found_in_the_sky_does_not_rise
   - A_craft_that_arrives_rings_once, A_refused_craft_is_silent, An_item_picked_up_beside_the_bench_is_no_craft, A_smelted_piece_rings_while_the_window_is_open
   - A_passer_steps_on_what_is_under_them, A_crowd_has_four_voices_and_the_nearest_keep_them, A_full_fight_silences_the_passers, Who_comes_into_sight_is_no_news
   - Every_monster_and_every_mount_has_a_gait, A_mount_is_called_once, A_boat_that_lies_still_is_silent
   - No_setting_of_the_picture_changes_a_sound, The_ear_allocates_nothing_in_a_crowd
4. The listening sheet, the table of measured numbers, `docs/technical/audio.md` (table, voices, silent on purpose, the new run of the generator) and the dated line in ADR-057.

## Constraints

- Since #764 `docs/` is sorted into `gameplay`, `world`, `social` and `technical`, finished prompts lie in `docs/archive/execution/`, and `docs/screenshots/` holds only a small set of pictures the documents show. Older pictures named here are read with `git show 90913d12d:<path>`. The pictures of this work are for the review: commit them under `docs/screenshots/<this prompt>/`, link them in the pull request by commit, and delete them again in the last commit, so that none stays on `master`. A picture that a document shows is replaced under its own name.
- Domain-driven design, SOLID and one responsibility per class (ADR-111): one voice per subject; what is heard when is a function of the frame and the frame before; a rule stands once; at most seven constructor parameters; partial files are no split.
- No compatibility with older versions: old code goes in the commit that replaces it. No forwarding member, no interface with one implementation.
- No wire, stored-form or server change; no new package or project. numpy, scipy and ffmpeg are tools of the machine: install what is missing outside the repository. No recorded or downloaded sound.
- Lines of the recorded run change only for D1 and D3. Volume, pan and order of every other cue stay; music and ambience do not move.
- Neighbours: 325 and 333 also write cues, 327 the rain, and part 2 of 335 changes how `WorldSoundProbe` asks for a tile. Start from what has landed, and add lines to the table without sorting it.
- Zero warnings, no suppression. Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] Every decision is done, or the pull request says why not.
- [ ] The tests of task 3 pass and failed before; `CueCatalogueTests` finds no cue without a user and no user without a cue.
- [ ] The pull request shows the difference of the recorded run, sorted by decision, and nothing in it is unexplained.
- [ ] The table of measured numbers covers all 24 new files, each inside D9; `git diff --stat` shows no shipped `.ogg` changed, and a second run of generator and mastering changes nothing.
- [ ] The listening sheet is in the pull request with its times, and the sentence that nobody has listened to it yet.
- [ ] Bytes and time of D10 are measured on base and branch.
- [ ] No existing assertion got weaker, except those that pin silence D1 ends or the start of a meal D3 moves; the pull request names each. Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
python3 tools/audio/measure_audio.py
dotnet test tests/Carbon.Graphics.Tests.slnx -c Release
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- The bed of caves (333), rain and snow (327), new music, voices of creatures, sounds of windows.
- Arrows: since 325 a shot that only runs out bursts on the screen as well, so sound and picture agree. Telling a hit from a spent shot needs a word from the server.
- A word from the server about a finished craft or about whose chest was opened. Faults you find: list them in the pull request, do not repair them.
