# Client audio

How sound works in the desktop client (ADR-057). Audio is client-only. The server, contracts and engine never reference it.

## Layers

| Piece | Where | Role |
| :--- | :--- | :--- |
| `AudioEngine` | `graphics/Carbon.Graphics.Audio` | The door to the audio: buses, cues, crossfaded streams. No game types. Its parts: `ClipLibrary` (decoding and uploads), `CueVoices` (voice pool, cooldowns, 2D pan, load cap) and `BedDuck` (the level of music and ambience). |
| `OpenAlAudioBackend` / `NullAudioBackend` | same | OpenAL Soft output, or silence when there is no device. |
| `OggAssetSource` | same | Decodes and streams `.ogg` with NVorbis. |
| `GameAudio` | `app/Carbon.App.Audio` | One per process: settings, window focus, output device, UI hover/click. |
| `WorldSoundDirector` | same | Keeps the order in which the voices speak in a frame, and the frame before. |
| The voices | same | One class per subject, each with its own state: `HeroMovementVoice`, `ActVoice`, `SpoilsVoice`, `ResultsVoice`, `DoorVoice`, `JourneyVoice`, `CastVoice` (fishing), `ThunderQueue`, `FireworkVoice`, `ChargeVoice`, `CraftVoice`, `PasserVoice`, `HeartbeatVoice`, `DreadVoice` (see [The underworld](#the-underworld)), `HearthVoice` (fires, lava and rain), `WreckVoice`, `SheetVoice`, `ActorVoices`, `ArrowVoice`, `StatusVoice`, `BossVoice`, `BlowVoice`, `MusicVoice`. |
| `SightMemory`, `SightedRound` | same | Who is in sight, just come or gone, and one look at them shown to each voice that speaks of them. |
| `WorldSoundProbe` | `app/Carbon.App/Gameplay/Audio` | Reads the per-frame `WorldSoundFrame` from the session. |

## Loading

Streamed cues (music, ambience) open when they are played. Every other clip is decoded once, on worker threads, after
the window opens; UI cues come first. The main thread hands at most `ClipLibrary.UploadsPerUpdate` decoded clips to
OpenAL per frame, and no OpenAL call runs on a worker.

- A cue played before all its files are in is silent. Nothing is queued: a one-shot is dropped, and a loop starts on a
  later frame.
- A file that is missing or cannot be decoded is left out of its cue.
- A mod reload that changes the audio directories builds a new engine that loads the same way; closing the game stops
  the workers. `GameAudio` remembers the music, the ambience and the loops that run, and starts them in the new engine:
  music and ambience from their beginning with a short fade (`GameAudio.ResumeFadeSeconds`), a loop from its beginning as soon as its clip is loaded.
  One-shots that were playing are cut. Window focus and the listener are carried over.

## Buses and volume

The buses are Master, Music, SFX, Ambience and UI.

- **Effective gain** = cue volume × random jitter × master × bus × distance gain.
- **Sliders** run 0–100. A slider value maps linearly in dB from `VolumeMath.MinDecibels` (at 1 %) to 0 dB (at 100 %). 0 is silent.
- **Mute all** silences every bus.
- **Music** off silences only the music bus.
- **Mute in background** silences everything while the window has no focus. It is on by default.
- **Ducking:** a cue with `duckDb` (negative) lowers the music and ambience by that many dB while a voice of it plays; a voice that is stopped, replaced or cleared lets the music rise at once. A full fall of the level takes `BedDuck.AttackSeconds` and a full rise `BedDuck.ReleaseSeconds`. Overlapping ducks use the deepest dip of the voices still playing. The shipped cues use it for level-up, boss roar and enrage, forge and enchant success, player death, and portal and airship travel; `audio.json:cues.duckDb` holds how deep each goes.
- **Low health** holds music and ambience down (`HeartbeatVoice.DuckDecibels`, through `AudioEngine.HoldBedDuck`). A held dip ends by itself when the caller stops asking; under a deeper cue duck the deeper one wins.
- **Combat music** off keeps exploration music during fights.
- **Output** cycles from Default through each listed device. The change is applied live.

## Voices

- The pool has `AudioEngine.DefaultVoiceCapacity` voices.
- Each cue has `maxInstances`. Once a cue reaches it, a new play reuses that cue's oldest voice.
- When the pool is full, the voice with the lowest `priority` is stolen (the oldest if several are tied). A cue never steals from a higher priority voice.
- `cooldownMs` blocks a retrigger that comes too soon after the last one.
- A spatial cue farther than `maxDistance` from the camera is not started at all.
- **Load cap:** the SFX voices' gains before the bus (cue volume × jitter × distance) are summed every frame. When the sum is over `CueVoices.MaxSfxLoad`, every SFX voice is scaled by the same factor. A crowded fight gets denser, not louder. UI, music and ambience are not affected.
- The OpenAL context is created with OpenAL Soft's output limiter turned on (ALC_SOFT_output_limiter). This is the last safety net against output clipping.

## Cue table (`resources/audio/audio.json`)

| Group | Cues | Trigger |
| :--- | :--- | :--- |
| Swings | `combat_swing_sword/axe/pickaxe/punch`, `combat_bow_shot`, `combat_staff_cast` | The local action starts (by `ActionAnimationKind`). |
| Work of the hands | `farm_till`, `farm_sow`, `farm_pour`, `dig_spade`, `harvest_pick` | The act reaches its contact, see [Acts](#acts). |
| Hits | `combat_hit`, `combat_crit`, `combat_player_hurt`, `combat_player_hurt_other` | A strike reaches contact (`ImpactPresenter`): the hero's own hit, the hero hurt, another player hurt. |
| Creatures | `creature_<family>_windup/strike/hurt/death`, each with a `_boss` cue | See [Creature voices](#creature-voices). `combat_monster_hurt` and `combat_monster_death` remain for a monster without a family (a mod's) or one the hero never saw. |
| Other players | `combat_swing_*_other`, `combat_bow_shot_other`, `combat_staff_cast_other`, `farm_*_other`, `dig_spade_other`, `harvest_pick_other`, `build_place_other`: placed in the world | Another player's weapon swing or work of the hands, see [Acts](#acts). |
| Other players' skills | `combat_skill_*`, placed in the world | Another player casts a skill that has an element; a skill done with a weapon is heard as the swing. A skill does not wait for the quiet time a swing set. A passive read from its scroll is silent. |
| Boss | `combat_boss_telegraph`, `combat_boss_roar`, `combat_boss_enrage`, `combat_boss_death` | Telegraph: a monster's warning or charge-up VFX. Roar: once, at the boss's entrance, or at its first wound within `BossVoice.EngageDistance` when it was there all along; a boss that has roared stays quiet until the world changes. The wounded boss is engaged within that distance and stays engaged up to `BossVoice.ReleaseDistance`. Enrage: the boss drops to `BossEnrage.HealthFraction` of its HP or below. Death: the engaged boss is killed, also when it has left the world before the blow that killed it is shown (the director remembers it for a moment). |
| Thunder | `thunder_crack`, `thunder_roll` | A warned lightning strike lands. See [Thunder and low health](#thunder-and-low-health). |
| Low health | `heartbeat` | See [Thunder and low health](#thunder-and-low-health). |
| Projectiles | `combat_projectile_launch`, `combat_projectile_impact` | A projectile entity appears or disappears. |
| Skills | `combat_skill_fire/lightning/arcane/earth/shadow/guard/nature` | The act of a skill, once per cast. The effect sheets of a cast are silent. Other effect sheets (not of a cast) still sound by their element. |
| Player | `combat_player_death`, `combat_level_up`, `music_death_sting` | The hero dies; the level goes up. |
| Footsteps | `step_grass/sand/stone/snow/water/wood`, `hoof_soft/hard`, `step_heavy`, `wing_beat`, each but the last two with an `_other` cue | See [Steps](#steps) and [Others nearby](#others-nearby). The floor tile is used first, then the biome; water when wading. |
| Riding and boats | `mount_call`, `mount_call_other`, `boat_wash`, `boat_wash_other` | See [Animals and boats](#animals-and-boats). |
| Charges | `charge_fuse`, `charge_fuse_long`, `charge_blast` | A charge is lit (the long fuse for a long-burning one), and it goes off where it lies. One first seen with its fuse well under way is not heard to start, one first seen long after its blast not at all. |
| Festival | `firework_rise`, `firework_burst` | A firework is lit, and `FireworkView.RiseSeconds` later it bursts where the picture does. One already in the sky when it is first seen only bursts. |
| Goods | `craft_done`, `smelt_done` | The goods of a craft the hero asked for arrive in the bag within `CraftWatch.PatienceSeconds` (a refusal brings none); the open furnace gives a further piece, not more often than `CraftVoice.SecondsBetweenPieces`. |
| Movement | `move_jump`, `move_land`, `move_splash`, `move_swim` | Jump height edges and water state changes. |
| Fishing | `fishing_land`, `move_splash`, `fishing_lift`, `fishing_snap` | The float seen to land, the bite, the fish breaking out, the line snapping. A nibble has none. The first three are placed at the float. |
| Harvest | `harvest_chop/mine/pick/break`, `build_break` | A prop impact (tree, ore, bush, destroyed structure), when the blade arrives. A wall of stone or metal sounds like rock, one of wood like wood. A felled tree's `harvest_break` is heard when it meets the ground. |
| Sieges | `structure_siege_hit` | A structure is struck by somebody else and stands. |
| Statuses | `status_slimed`, `status_war_haste`, `forge_charge` | The hero, or someone already in sight, is slimed, gets war haste, or starts to prepare a journey. |
| Loot | `loot_item`, `loot_gold`, `loot_diamond` | The bag, gold or diamond count goes up outside a modal. |
| World | `door_open/close`, `build_place`, `campfire_crackle` (loop), `lava_bubble` (loop), `rain_loop`, `rain_roof_loop` (loops) | A door within `DoorSounds.RadiusTiles` opens or shuts (or is held open), heard from that door; a place action; the nearest campfire within `FireSearch.RadiusTiles` (the furnace loop likewise follows the nearest lit furnace, and `lava_bubble` the nearest lava within `LavaSearch.RadiusTiles`); rain above `HearthVoice.AudibleRain`, softer under a roof (the same file at a lower `audio.json:cues.volume`), nothing in a land of snow. |
| Forge | `forge_charge/hammer/success/no_change/crack/shatter` | `ForgeEnhancementVfx.SfxCue`. |
| Systems | `furnace_loop`, `enchant_roll/success/fail`, `trade_buy/sell`, `repair`, `eat`, `drink`, `portal_travel`, `airship_travel` | A lit furnace within `FireSearch.RadiusTiles`, heard where it stands, its window open or shut; enchant and repair result serials change; gold changes while trading; an item is used up (see [What is used up](#what-is-used-up)); world id changes (airship when Skyhaven is involved; the portal for the tower, the rift and the warfield). |
| Underworld | `dread_*`, `dread_layer` (loop) | See [The underworld](#the-underworld). |
| Purse | `loot_gold`, `loot_diamond`, `trade_*` | A reconnect keeps the amounts until the server tells them again, so nothing rings. |
| UI | `ui_click`, `ui_hover`, `ui_open`, `ui_close`, `ui_error`, `ui_notify` | Menu buttons, clicks inside modals, modal open/close, refusals (blocked harvest, failed repair), toasts. |
| Ambience | `amb_plains_day/night`, `amb_forest_day/night`, `amb_jungle`, `amb_swamp`, `amb_desert`, `amb_beach`, `amb_snow`, `amb_volcanic`, `amb_sky`, `amb_cave`, `amb_glowcap`, `amb_sunless`, `amb_crystal`, `amb_firesea` | Biome under the hero plus day/night, held as in [Biome changes](#biome-changes); crossfades (`GameAudio.PlayAmbience`). A cave, a crypt and the arenas are cavern and take `amb_cave`: a low wide breath and drops with a long echo. Each region of the underworld has a sound of its own: a warm hum and spore chimes (glowcap), lapping water and far drops (sunless shore), long clear tones (crystal forest), a deep roar and slow bubbles (sea of fire). |
| Ascent | `ascent_wind_loop` | A deep ascent within `FireSearch.RadiusTiles`, placed at it. |
| Music | `music_menu`, `music_town`, `music_temperate/arid/cold_day/night`, `music_volcanic`, `music_underworld`, `music_underworld_thin`, `music_calm_night` (dungeon and arenas), `music_combat`, `music_boss` | Menus; Skyhaven; overworld biome group by day/night; the four regions of the underworld share `music_underworld`; an arena (tower, rift, warfield) has the dungeons' theme; combat music holds for `MusicVoice.CombatLingerSeconds` after the last local strike or hit, ended by a journey; a boss engaged. |

## The underworld

What the underworld is heard to do follows the dread ([dread.md](../art/dread.md)).

- A heard sign plays once from its place in the world, panned. A seen sign has a small sound of its own.
- In the held breath after a sign music and ambience are held down; in a hush they stop (`AudioEngine.HoldBedDuck`).
- `dread_layer` is a loop placed below the listener, nearer as the dread grows, because a looped voice has no volume of its own.
- In a mine, the deep shaft is heard as wind (`mine_shaft_wind`, a loop at the shaft): panned to it and louder as one comes nearer (ADR-227 D1).
- The music wears thin as the dread rises (`music_underworld_thin`), then stops; it comes back when the dread falls. Combat and boss music still take over.

## What is used up

| Used | Heard |
| :--- | :--- |
| A drink: any consumable tagged `potion` | `drink` |
| A meal: any other item the client knows as food | `eat` |
| A skill scroll, a treasure map, a taming treat | Nothing: no fitting cue ships. |

## Creature voices

`CreatureFamilies` maps every monster archetype to one `CreatureFamily`: beast, undead, slime, insect, stone, flying, humanoid and caster. A test fails for a monster in `monsters.json` without one, so a new monster adds its `archetypeId` there.

| Sound | When |
| :--- | :--- |
| Windup | The attack phase goes from none to windup. |
| Strike | The windup ends (travel, active or recovery), or an attack starts without one. |
| Hurt | A hit lands on the creature, whoever dealt it. |
| Death | The hit kills it. |

- A boss uses its family's `_boss` cues, pitched down, beside the boss cues.
- At most `CreatureChoir.MaxVoices` creature voices play at once. A nearer creature takes the place of the farthest.
- One actor is heard at most once in `ActorVoices.ActorQuietSeconds`. A death is the exception: it replaces the actor's voice.
- Nothing is heard beyond `ActorVoices.HearingDistance` from the camera.
- An actor already attacking when it comes into view says nothing.

## Steps

The hero's step is heard each `GaitSounds.WalkStride` world units the drawn hero has moved, each `GaitSounds.RunStride` when faster than halfway between the walk and the sprint speed. The first step of a walk comes after half that. Who stands makes no step and no stroke, whatever key is held. A leap of more than one tile in a frame counts nothing. Aboard a boat there is no step, only the wash. On a horse or another hoofed animal the hoofs are heard at the running stride, hard on stone and wood and soft on everything else; a wolf's paws sound as steps.

## Acts

`ActPicture` says when the picture of an act reaches what it works on, and the hero and everybody else are heard at that moment: a dig is four contacts. An act the picture does not show is not heard (a carried rider's work), except that a sower who walks is shown sowing. The hero's reaping sounds on a tile only; a prop that is picked has its own sound.

## Others nearby

The probe hands over the players and monsters nearest the camera (at most `NearestPassers.Capacity`, within `NearestPassers.Earshot`), nearest first. `PasserVoice` gives them their steps, hoofs, wings, washes and animal calls:

| Who | Heard as | Every |
| :--- | :--- | :--- |
| Players, beasts, undead and humanoid monsters | steps on what is under them | `WalkStride`, `RunStride` when running |
| Riders of a hoofed animal | hoofs, hard or soft | `RunStride` |
| Stone monsters, and every boss that does not fly or slide | `step_heavy` | `HeavyStride` |
| Flying monsters | `wing_beat` | `WingStride` |
| Players aboard | `boat_wash_other` | `BoatStride` |

The strides are constants of `GaitSounds`. `CreatureGaits` and `MountGaits` hold the tables; a test fails for a monster or a mount without an entry. At most `PasserVoice.MaxVoices` of these sounds play at once, a nearer passer taking the place of the farthest, and none starts while the load cap holds the effects down. Whoever has just come into sight is no news, and a lost link forgets everybody.

## Animals and boats

An animal is called when a rider goes from on foot to riding, at most once in `RidingCall.QuietSeconds` for one rider, and never for the hero in the first frame of a world. A boat under way washes each `GaitSounds.BoatStride` units, rowed or under sail; a boat that lies still is silent.

## Silent on purpose

| What | Why |
| :--- | :--- |
| Another reaching into a chest, a furnace or at a switch | It tells nobody else anything, and a town would rattle all day. |
| The start of taking a building down | The blows that follow are heard. |
| Kneeling | A still pose with nothing that would make a noise. |
| Another's meal or drink | It is their own business, and it would be heard as the hero's. |
| Getting off an animal | Only the call says that something arrived. |
| Pets, villagers, slimes, insects, casters that only move | No step worth hearing; their attacks and hurts keep their voices. |
| Whoever swims in deep water, jumps, lies dead or stands | No foot touches the ground. |

## Who is in sight

Creatures, status effects, arrows and the boss share one memory of who is in sight. Whoever just came into view is silent about what was already going on. An arrow that appears is news, but not at the first look in a world. A phase a boss fell into while out of sight is not news. When the link drops, everybody is forgotten in silence, and no arrow strikes.

## Thunder and low health

Thunder follows a landed strike later the farther the strike is from the hero (`ThunderQueue.TilesPerSecond`), never more than `ThunderQueue.MaxDelaySeconds`. Within `ThunderQueue.CrackTiles` it is the crack, beyond that the roll. Both get quieter with distance from the camera.

The low-health warning (`LowHealthWarning`) starts below `LowHealthWarning.StartFraction` of health and stops above `LowHealthWarning.StopFraction`, on death and while a menu or window is open. The heartbeat beats faster below `LowHealthWarning.UrgentFraction` (`LowHealthWarning.PeriodSeconds`), and music and ambience go down. The red screen edge and the hero's health bar start and stop with it and beat together (`LowHealthBeat.PeriodSeconds`), at their own pace, not the heart's. With **reduce flashes** or **reduce motion** on, both hold steady. The hit, blind, poison and slow edges take the screen's edge, but its two outer bands stay red.

## Biome changes

Exploration music and ambience follow a new biome only after it has held for `BiomeBed.HoldSeconds`. Shallow water keeps the sound of the land the hero came from, so a river or lake is not a coast; coming from deep ocean, it counts as itself. Travel to another world changes at once. A track that is asked for again while it is still fading out rises from where it is.

## Music

Each music cue has its own track. All are CC0 1.0 as stated by the author on the track's OpenGameArt page. `resources/audio/ATTRIBUTION.txt` holds the title, author, page and file of each.

Music is stereo Ogg Vorbis at 112 kbps and all of it together stays under `ShippedMusicTests.MaxMusicBytes`. The death sting is the exception: it is not streamed, so it is mono like every other loaded clip.

## Adding a sound

1. Get a file whose license allows free commercial use and bundling. CC0 is preferred; never use "non-commercial" or "no redistribution" licenses.
2. Convert it to Ogg Vorbis. SFX must be **mono** so they can be panned; music should be stereo at about 96–128 kbps. Use `ffmpeg -i in.wav -ac 1 -q:a 3 out.ogg` for SFX.
3. Put it under `resources/audio/{sfx,ambience,music}/` and add a line to `resources/audio/ATTRIBUTION.txt`: `path | author | source URL | license | note`.
4. Add or extend a cue in `audio.json`. A cue with several files picks one at random each time it plays, and never the same file twice in a row. The mastering script can derive pitch-shifted, low-passed variants of a single-file cue (its `VARIANTS` table). Credit each variant in `ATTRIBUTION.txt` like its source.
5. Play it with `GameAudio.Play("cue_id")` (non-positional) or `PlayAt("cue_id", worldPosition)`.
6. Run `Carbon.Graphics.Audio.Tests`. It checks that every file exists, decodes, is mono where required, and has a CC0 attribution entry. Run `CueCatalogueTests` too: it checks that every id the client can request is in the catalog, and that no cue is left unused.

The sounds with a seed of their own are built without any download by `tools/audio/build_audio_assets.py --synthesized` (`--force <path>` builds one of them again); the same seed gives the same samples.

To regenerate the whole shipped set from the sources, run `tools/audio/build_audio_assets.py`, then run the mastering pass below. It needs the sound effect pack named in the script and, in one folder, the file of every `MUSIC` entry (each entry names its page). The script also holds each track's loop points.

## Mastering

`tools/audio/master_audio.py` processes the shipped `.ogg` files in place. It needs numpy, scipy and ffmpeg with libvorbis. It tags each file it writes with `CARBON_MASTERED=1` and skips tagged files, so a second run changes nothing. A new or regenerated file is untagged and gets mastered on the next run. `--force` re-masters everything.

| Kind | Processing | Target |
| :--- | :--- | :--- |
| Music loops | 20 Hz high-pass, gain and a look-ahead limiter, the sample step at the wrap smoothed over 5 ms. A file outside `LOOP_READY` also gets trailing silence trimmed and an equal-power seam crossfade (`SEAM_SECONDS`); the shipped tracks are already cut into loops by the build script | `MUSIC_LUFS` (`MUSIC_LOUD_LUFS` for the files in `MUSIC_LOUD`), true peak at most `MUSIC_TP` |
| Ambience and SFX loops | DC removal, EQ applied circularly so the seam stays continuous | `LOOP_LUFS`, peak at most `SFX_TP` |
| One-shot SFX | DC removal, category EQ (low-pass on noisy steps, swings, eating and projectiles; a dip on shrill chimes, both in `EQ`), 1 ms fade-in, 8 ms fade-out | Loudest 100 ms window per category (`ONE_SHOT_TARGETS`, boost at most `MAX_BOOST_DB`), true peak at most `SFX_TP` |

These names are at the top of the script. `tools/audio/measure_audio.py [file...]` prints the per-file numbers as a table: length, peak, loudest 100 ms, centre of the spectrum, edge samples, DC and clipped samples. `ShippedAudioLevelTests` fails if any shipped file decodes to full scale.

## Runtime libraries

The audio stack ships these third-party libraries with the desktop client; `Directory.Packages.props` holds their versions.

| Library | License | How it is used |
| :--- | :--- | :--- |
| [OpenAL Soft](https://github.com/kcat/openal-soft) (via `Silk.NET.OpenAL.Soft.Native`) | [LGPL-2.0-or-later](https://licenses.nuget.org/LGPL-2.0-or-later) | A native shared library (`soft_oal.dll` / `libopenal.so` / `libopenal.dylib`) placed next to the app and loaded dynamically at run time. It is not statically linked or modified, so users can replace it with their own build. Its source code is available at the link. |
| [NVorbis](https://github.com/NVorbis/NVorbis) | [MIT](https://github.com/NVorbis/NVorbis/blob/master/LICENSE) | Managed Ogg Vorbis decoder. |
| [Silk.NET](https://github.com/dotnet/Silk.NET) `Silk.NET.OpenAL`, `Silk.NET.OpenAL.Extensions.Enumeration` | [MIT](https://licenses.nuget.org/MIT) | Managed OpenAL bindings. |

If you distribute the client, keep these notices with it and do not statically link OpenAL Soft.

## Licensing

All shipped audio is CC0. The music tracks above and Juhani Junkala's sound effect pack are CC0, and the procedural sounds are original Carbon work (labelled "original, Carbon" in ATTRIBUTION) released as CC0. Do not add a file with an attribution-required license unless `ATTRIBUTION.txt` records it **and** the license allows commercial bundling. The tests currently accept CC0 only; widen that check deliberately if you need to.
