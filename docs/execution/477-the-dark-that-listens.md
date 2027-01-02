# Prompt 477: the dark that listens

Depends on prompt 459 (`feat/459-the-way-further-down`), on which this branch begins; its pull request opens when 459 is in `master`. Runs beside 460 (`feat/460-the-look-of-the-deep`) and 471 (lava); prompt 478 does the screen parts and uses the `Dread` value of this one.

## Goal

The underworld is frightening and tense. The player is never quite sure to be alone, hears more than they see, and is glad of every ascent. The fear comes from waiting, silence and the edge of the light, not from a picture that jumps into the face.

## Findings

- `WorldSoundDirector` drives the voices of the world; `BiomeBed` and `MusicVoice` choose bed and music by land; `HeartbeatVoice` is taken by low health. `resources/audio/audio.json` has one bed for caves (`amb_cave`). Sounds are synthesised by `tools/audio/build_audio_assets.py`, which also writes `ATTRIBUTION.txt`.
- `HeroLantern` collects the light the hero carries, with a flicker that `ReduceFlashes` stops. `DeepLooks` holds the air light of each region.
- `AmbientLife` shows how a scene that is a pure function of time and place is drawn without state or allocation.
- `UndergroundPlaces` and `UndergroundSpot` know where the hero stands below ground.
- Monsters that lie hidden reach the client with `ActorVisualEffectMask.Hidden`.

## Decisions already made

- **The wind of the deep shaft** (added while the prompt ran; ADR-227 D1, left over from 459): near a deep shaft in a mine one hears wind, growing as one comes nearer, panned to it. The one exception to "ordinary mines are out of scope".
- **For the eye and ear alone.** Nothing here changes the world, a roll, a creature or a packet. No world seed is used for it.
- **`Dread`**, one value from 0 to 1, a pure rule in `app/Carbon.App.Abstractions/World/Exploration/Dread.cs`. It rises slowly with the distance from the nearest known ascent, with little light, with being alone and with time since anything happened; it falls fast at an ascent, by a fire, near other players. In a fight it is held and no scare begins. Outside the underworld it is 0. Push this type first, 478 waits for it.
- **The order of a scare**: calm, a sign, silence, then mostly nothing. Most signs come to nothing. At least 40 seconds lie between two signs at the highest dread and several minutes at the lowest, never on a beat one can learn.
- **Signs heard**: steps that go on a moment after the hero stops; a stone that falls behind; something heavy that drags far off; a breath; a knock from inside the rock; a whisper without words; once in a long while all beds and music stop for some seconds. They come from a place in the world, out of sight, and are panned to it.
- **Signs seen**: a pair of eyes at the edge of the light that close and are gone when one comes nearer or brings light; a shape that passes behind the edge of the light; the carried light sinks low for a breath and comes back; drag marks, claw marks and old bones on the floor, rare and in clusters.
- **Each region has its own fear**: the glowcaps nearby go dark one after another as if something walked past (Glowcap Forest); a ring spreads on still water where nobody is (Sunless Shore); the reflection in a crystal turns a moment too late (Crystal Forest); a groan under the crust (Sea of Fire).
- **Fair**: a false sign never looks like a target. It has no name, no bar, no mark on a map, does not stand where the hero aims, and never covers a real creature or its warning. A real hidden creature nearby makes its own quiet sign, so that an attentive player learns to tell them apart.
- **The land stays dark**, as the owner wishes: nothing here adds general light. What one needs to walk stays as readable as 460 made it.
- No blood and no mutilated body, no sudden full-volume sound: no sign is louder than a blow. `ReduceFlashes` stops the sinking light, `ReduceMotion` the passing shapes; each sign then is only heard.

## Tasks

1. `Dread` and the rule that picks the next sign: pure, with time and the hero's surroundings as input.
2. Audio: a bed of its own for the underworld, low and uneven, with a layer that grows with dread; the music thins out with dread and returns at an ascent; the heard signs. New sounds come from the audio tool, with several takes each so that none is recognised.
3. Rendering: the seen signs, each a small type of its own in `app/Carbon.App.Rendering/Atmospherics/Dread/`, within the draw-call and allocation budgets.
4. Pictures: a strip for every seen sign and one still of each region with high dread, without a torch and with one. Look at them and improve twice.
5. `docs/art/dread.md`: the rules above in a few lines, for whoever adds a sign.

## Tests

- `Dread`: 0 on the surface and in a mine; grows away from an ascent; falls at an ascent and a fire; held in a fight.
- The picker over an hour of simulated walking: gaps stay within the stated bounds, no sign in a fight, no sign twice in a row, most come to nothing.
- Eyes vanish before the hero can reach them or light them, and never stand on a tile with an actor or a prop.
- With both reduce settings on nothing flickers or passes.
- A frame and an audio step with a sign running allocate nothing.

## Declared paths

`app/Carbon.App.Abstractions/World/Exploration/**`, `app/Carbon.App.Audio/**`, `app/Carbon.App.Rendering/{Atmospherics,Common/Mines,Common/LightingAndWeather,World/Underground,Composition}/**`, `app/Carbon.App/{Gameplay,Scenes,CaptureHooks}/**`, `resources/audio/**`, `tools/audio/**`, `tools/screenshots/**`, `docs/art/dread.md`, `docs/technical/audio.md`, `docs/screenshots/477-the-dark-that-listens/**`, `docs/execution/477-the-dark-that-listens.md`, `tests/**`.

## Out of scope

Windows, banners, maps and bars: prompt 478. Creatures that stalk or hunt the player: these change the world and need a decision record first. Ordinary mines.

## Definition of done

- [ ] The tests above pass and fail with their change taken out.
- [ ] Pictures of every seen sign and every region are in the pull request.
- [ ] The underworld scene is not brighter than on the base branch, measured over the same pictures without a sign.
- [ ] `CI OK` is green.
