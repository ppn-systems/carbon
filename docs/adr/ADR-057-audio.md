# ADR-057: Client audio (SFX, music, ambience) on OpenAL Soft

- **Date**: 2026-12-01
- **Status**: Accepted
- **Scope**: `graphics/Carbon.Graphics.Audio/`, `desktop/Carbon.Desktop.Audio/`, `desktop/Carbon.Desktop/Gameplay/Audio/`, `resources/audio/`, `tools/audio/`, Settings modal (Audio page), `docs/technical/audio.md`. Server, contracts and engine are untouched.

## Context

The client had no audio at all: no audio package, no sound files. `ForgeEnhancementVfx` raised `ForgeSfxCue` beats that were only printed (`[ForgeSfx] …`), and the Settings page claimed "audio" options it did not have. The owner asked for full audio: SFX, music, ambience, and settings for volume, music on/off and muting.

## Decision

- **D1 Backend: `Silk.NET.OpenAL` 2.22 + `Silk.NET.OpenAL.Soft.Native` 1.23.1.** It matches the Silk.NET 2.22 stack already used for windowing and GL, and the native package ships OpenAL Soft for win-x64/x86/arm64, linux-x64/arm and osx-x64/arm64, copied next to the app by NuGet (`runtimes/<rid>/native`). The `Silk.NET.OpenAL.Extensions.Enumeration` package lists output devices. Native AOT: Silk binds entry points through its own loader, not reflection, and `Carbon.Graphics.Audio` builds with `IsAotCompatible`/`IsTrimmable` and zero warnings.
- **D2 Decoding: NVorbis 0.10.5 (MIT, fully managed).** Ogg Vorbis keeps assets small (mono SFX, ~96 kbps stereo music). SFX decode once at startup into 16-bit PCM; music and ambience stream through four queued buffers per lane.
- **D3 Engine (`Carbon.Graphics.Audio`, no game types).** Five buses (Master, Music, SFX, Ambience, UI). A bus gain is `master × bus`, where each slider maps linearly in dB from −48 dB (1 %) to 0 dB (100 %) and 0 % is silence. Mute-all, music off and mute-when-unfocused force gains to zero. 32 pooled voices: a cue at its instance cap reuses its own oldest voice; a full pool steals the lowest priority (then oldest) voice, never for a lower priority cue. Per-cue random pitch/volume and a retrigger cooldown. 2D panning and quadratic roll-off relative to the camera centre, culled beyond the cue's `maxDistance`; the backend just places a relative source on a unit circle (distance model off). Music and ambience each use two stream lanes that crossfade. `AudioEngine.Update` allocates nothing (guarded by tests).
- **D4 No device, no crash.** If the native library or a device is missing, `GameAudio` logs one line and runs on `NullAudioBackend`; the game is unchanged. Changing the output device rebuilds the backend live (`AudioEngine.ReplaceBackend`).
- **D5 Data-driven cues.** `resources/audio/audio.json` maps lower_snake cue ids to files, bus, volume, pitch range, volume jitter, max instances, cooldown, priority, loop, spatial/max distance and stream. The client plays cues by id only.
- **D6 Client-only wiring.** The renderer's existing feedback consumers forward strike, prop, item-break and VFX events to an `IWorldSoundSink`, because those feeds have a single reader. `WorldSoundDirector` compares a per-frame `WorldSoundFrame` snapshot (read by `WorldSoundProbe`) to the previous one for movement, loot, deaths, level-ups, results and modals, and chooses music and ambience. Nothing is sent to the server.
  - 2026-12-26: the client's cue ids are kept in one place (`AudioCueIds`) and checked against the catalogue both ways; the effect sheets of a skill cast are silent, and the cast is heard from its act.
  - 2026-12-27: an act is heard at the contact its picture shows, the hero's and another's alike; the frame also carries the nearest passers, the fireworks in the sky and the goods that were made (`docs/technical/audio.md`).
- **D7 Assets: CC0 only.** Juhani Junkala's CC0 packs from OpenGameArt (512 retro SFX, two chiptune music packs) plus procedural sounds synthesized by `tools/audio/build_audio_assets.py` (released as CC0). Each file has an entry in `resources/audio/ATTRIBUTION.txt`, and a test enforces this.
- **D8 Settings.** `UiSettings` gains an `[audio]` section. A new Settings page, Audio, holds five sliders, Music, Mute all, Mute in background (on by default), Combat music and Output. Changes apply live and are saved.

## Alternatives Considered

- **miniaudio / SDL_mixer through P/Invoke**: more features, but a new native dependency outside the Silk stack and hand-written bindings.
- **NAudio / XAudio2**: Windows only.
- **WAV assets**: no decoder needed, but about 10× the size.
- **OpenAL 3D distance model**: it rolls off by 3D distance with no game-tuned curve. Computing 2D pan and gain in managed code keeps it testable without a device.

## Consequences

- A new graphics-layer project, `Carbon.Graphics.Audio`, with one reference from `Carbon.Desktop.Rendering`. The server never references it.
- About 10 MB of audio in `resources/audio`, copied to the desktop output.
- `IGameWindow` gains `FocusChanged`.
- Placeholder music: night tracks are slowed and low-passed versions of the day tracks. Replacing them is a data-only change (new files plus `audio.json`).
- WASM: OpenAL Soft is not available in the browser. A future WebAudio `IAudioBackend` can reuse the engine, catalog and cue wiring unchanged.
