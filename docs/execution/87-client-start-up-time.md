# 87 — Start the client faster

> **Type:** perf
> **Scope:** `desktop`, `graphics/audio`
> **Depends on:** none; 83 deletes dead client code and 86 edits the world session in parallel
> **Declared paths:**
> - `desktop/Carbon.Desktop/DesktopApplication.cs`, `desktop/Carbon.Desktop/Menu/**`, `desktop/Carbon.Desktop/Scenes/ProfileScene.cs`, `desktop/Carbon.Desktop/Scenes/BootSplashScene.cs`, `desktop/Carbon.Desktop/Scenes/WorldLoadingScene.cs`
> - `desktop/Carbon.Desktop/Scenes/WorldGameplayScene.cs` (only where it loads vector art)
> - `desktop/Carbon.Desktop.Audio/**`, `desktop/Carbon.Desktop.VectorArt/**`, `graphics/Carbon.Graphics.Audio/**`
> - `docs/audio.md`, `docs/performance.md`, `tests/desktop/**`, `tests/graphics/**`

## Context

An audit of loading times read the code and found work done twice or on the main thread before the first picture. Its times are estimates; measure first.

## Findings

- Suspected: `GameAudio.Create` decodes every sound effect on the main thread in the window's load event, before the first frame (estimate 0.3 to 1 s), and again when a mod reloads audio.
- Suspected: `MenuBackdrop.Prepare` and `MenuFlow.GetOrLoadVectorArt` each parse and compile the vector art catalog; the second time on the main thread at the first world entry (estimate 40 to 150 ms), and both copies stay in memory.

## Tasks

1. Measure on `master`: from process start to the first frame, to a usable menu, and the longest frame on the first world entry. List what takes the time and add the table to `docs/performance.md`.
2. Decode sounds on workers and hand them to OpenAL on the main thread in small batches. A sound asked for before it is ready is silent and causes no error; menu sounds come first. ADR-057 D2 holds: each clip is decoded once.
3. Compile the vector art once per asset version and share it between the backdrop and the game, also after a mod changes assets.
4. Take the next largest item of your measurement if its fix is small and inside the declared paths.

## Constraints

- Closing the window, a failing file or a missing audio device during loading ends cleanly.
- No OpenGL or OpenAL call off the main thread.
- Stay strictly inside `Declared paths`; any required edit outside them is a blocker issue, not an ad-hoc change.

## Definition of done

- [ ] The PR gives start times before and after, three interleaved runs each.
- [ ] Tests: a sound not yet ready, a broken file, a reload during loading, and one compilation per asset version.
- [ ] Every Verification command ends with 0 warnings and 0 errors.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
tools/ci/verify.sh --merge-master
```

## Out of scope

- Smaller art or audio files.
