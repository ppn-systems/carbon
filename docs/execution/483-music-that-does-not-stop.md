# 483 — Music that does not stop

> **Type:** fix
> **Scope:** graphics/audio
> **Depends on:** none. Prompts 460 to 492 run beside this one; put new tests in new files where you can.
> **Declared paths:**
> - `graphics/Carbon.Graphics.Audio/Decoding/OggAssetSource.cs`
> - `graphics/Carbon.Graphics.Audio/Decoding/IPcmSource.cs`
> - `graphics/Carbon.Graphics.Audio/Streaming/StreamDeck.cs`
> - `tests/graphics/Carbon.Graphics.Audio.Tests/**`
> - `docs/execution/483-music-that-does-not-stop.md`

## Context

Every bed of ambience and every piece of music plays once and then falls silent until the place changes, and on a slow machine music breaks up (ADR-057).

## Findings

- Verified: `OggAssetSource.OggPcmSource.Read` returns 0 at the end of the file and nothing calls `SeekToStart`, though `IPcmSource` promises an endless source. An older version rewound; that was lost.
- Verified: `StreamDeck.Update` breaks on `n <= 0`, and `StreamDeck.Play` returns early for the same cue, so a finished track stays silent. An underrun source is restarted by `OpenAlAudioBackend.QueueStream`, so it stutters.
- Verified: the scratch buffer holds 4096 floats while a stereo chunk asks for 8192, so each buffer holds about 46 ms instead of 93.
- Verified: at most one buffer is refilled a frame. Suspected: below about 21 frames a second the music starves.
- Verified: the death sting plays with `audio.Play`, not through the deck, so endless looping does not repeat it.

## Tasks

1. `Read` fills the whole destination and wraps at the end; it gives up only when a fresh rewind still yields nothing, so an empty file cannot loop for ever.
2. Refill every free buffer, at most two a frame. Keep four buffers (ADR-057 D2).
3. Tests: a shipped bed read for three times its length fills every read; a stereo read of 8192 samples gives 8192; a fake backend that plays in real time at 50 ms a frame never runs empty in 200 frames. The fake's free-buffer count always answers 1 today and needs a real queue.

## Constraints

- `Update` allocates nothing in steady state. Whether the decoder's rewind allocates is not known: measure it with a shipped file, and allow it at the wrap only.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] Ambience and music go on without a gap past the end of their file, as the tests show.
- [ ] The cost of `Update` with two refills is stated.
- [ ] Each new test fails when its change is taken out.
- [ ] `CI OK` is green.

## Verification

```bash
dotnet test tests/graphics/Carbon.Graphics.Audio.Tests -c Release --filter "FullyQualifiedName~StreamDeck"
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
```

## Out of scope

- Decoding on a worker, new audio files, `docs/technical/audio.md`, the frame limit of a minimised window.
