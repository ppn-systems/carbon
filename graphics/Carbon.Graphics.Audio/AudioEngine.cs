// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Audio.Streaming;
using Carbon.Graphics.Audio.Voices;

namespace Carbon.Graphics.Audio;

/// <summary>
/// Client audio facade (ADR-057): plays catalog cues on a pooled voice set with priority eviction, per-cue cooldown,
/// random pitch/volume, 2D panning relative to the listener, and crossfaded music and ambience streams. Silent but
/// fully functional on <see cref="NullAudioBackend"/>. Main-thread only; <see cref="Update"/> allocates nothing.
/// </summary>
public sealed class AudioEngine : IDisposable
{
    /// <summary>Default voice pool size.</summary>
    public const int DefaultVoiceCapacity = 32;

    /// <summary>Backend streams used: two crossfade lanes each for music and ambience.</summary>
    public const int StreamCount = 4;

    private readonly AudioCatalog _catalog;
    private readonly ClipLibrary _clips;
    private readonly CueVoices _voices;
    private readonly BedDuck _bed = new();
    private readonly StreamDeck _music;
    private readonly StreamDeck _ambience;
    private readonly Random _random;
    private IAudioBackend _backend;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="AudioEngine"/> class.</summary>
    /// <param name="backend">Output backend (owned: disposed with the engine).</param>
    /// <param name="catalog">Cue catalog.</param>
    /// <param name="assets">Asset decoder.</param>
    /// <param name="voiceCapacity">Voice pool size.</param>
    /// <param name="seed">Random seed for variations.</param>
    public AudioEngine(IAudioBackend backend, AudioCatalog catalog, IAudioAssetSource assets, int voiceCapacity = DefaultVoiceCapacity, int seed = 0x5EED)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(assets);
        _random = new Random(seed);
        _clips = new ClipLibrary(catalog, assets, backend);
        _voices = new CueVoices(backend, catalog, _clips, this.Mix, _random, voiceCapacity);
        _music = new StreamDeck(backend, assets, 0);
        _ambience = new StreamDeck(backend, assets, 2);
    }

    /// <summary>Gets the bus volumes and mute switches.</summary>
    public AudioMix Mix { get; } = new();

    /// <summary>Gets the cue catalog.</summary>
    internal AudioCatalog Catalog => _catalog;

    /// <summary>Gets a value indicating whether a real output device is open.</summary>
    internal bool IsAvailable => _backend.IsAvailable;

    /// <summary>Gets or sets the listener (camera centre) in world pixels.</summary>
    public Vector2 ListenerPosition { get; set; }

    /// <summary>Gets the number of voices in use.</summary>
    internal int ActiveVoiceCount => _voices.ActiveCount;

    /// <summary>Gets the factor applied to every SFX voice by the cap on their summed load (1 when under it).</summary>
    internal float SfxLoadScale => _voices.SfxLoadScale;

    /// <summary>Gets the current linear gain applied to music and ambience by ducking (1 when nothing ducks).</summary>
    internal float DuckLevel => _bed.Level;

    /// <summary>Gets the current music cue id (null when none).</summary>
    internal string? CurrentMusic => _music.Current?.Id;

    /// <summary>Gets a value indicating whether clips are still being decoded or waiting for upload.</summary>
    public bool IsLoading => _clips.IsLoading;

    /// <summary>Gets the number of clips decoded and handed to the backend so far.</summary>
    public int LoadedClipCount => _clips.LoadedCount;

    /// <summary>
    /// Starts decoding every non-streamed cue file on worker threads, UI cues first, and returns at once.
    /// <see cref="Update"/> uploads the results on the calling thread; until all files of a cue are in, playing it is
    /// silent. Calls after the first do nothing.
    /// </summary>
    public void BeginLoadClips() => _clips.BeginLoad();

    /// <summary>Decodes every non-streamed cue file and uploads it to the backend before returning.</summary>
    /// <returns>Number of clips decoded.</returns>
    public int LoadClips()
    {
        _clips.LoadAll();
        return _clips.LoadedCount;
    }

    /// <summary>Plays a non-positional cue (UI, local player, stingers).</summary>
    /// <param name="cueId">Cue id.</param>
    /// <returns>Handle to the voice (unassigned when nothing started).</returns>
    public AudioVoiceHandle Play(string cueId) => this.Start(cueId, positional: false, default);

    /// <summary>Plays a cue at a world position (panned and attenuated; culled when out of range).</summary>
    /// <param name="cueId">Cue id.</param>
    /// <param name="position">World position in pixels.</param>
    /// <returns>Handle to the voice (unassigned when nothing started).</returns>
    public AudioVoiceHandle PlayAt(string cueId, Vector2 position) => this.Start(cueId, positional: true, position);

    /// <summary>Moves a positional voice (e.g. a loop attached to a campfire).</summary>
    /// <param name="handle">Voice handle.</param>
    /// <param name="position">World position.</param>
    public void Move(AudioVoiceHandle handle, Vector2 position) => _voices.Move(handle, position);

    /// <summary>Gets whether the handle still owns its voice.</summary>
    /// <param name="handle">Voice handle.</param>
    /// <returns><see langword="true"/> while the voice is the one the handle started.</returns>
    public bool IsPlaying(AudioVoiceHandle handle) => _voices.IsPlaying(handle);

    /// <summary>Stops the voice the handle started (no-op when it already ended).</summary>
    /// <param name="handle">Voice handle.</param>
    public void Stop(AudioVoiceHandle handle) => _voices.Stop(handle);

    /// <summary>Stops every voice (scene change).</summary>
    public void StopAllVoices() => _voices.StopAll();

    /// <summary>Crossfades music to <paramref name="cueId"/> (null or unknown fades out).</summary>
    /// <param name="cueId">Music cue id.</param>
    /// <param name="fadeSeconds">Crossfade seconds.</param>
    public void PlayMusic(string? cueId, float fadeSeconds = 2.5f) => _music.Play(this.Find(cueId), fadeSeconds, _random);

    /// <summary>Crossfades the ambience bed to <paramref name="cueId"/> (null or unknown fades out).</summary>
    /// <param name="cueId">Ambience cue id.</param>
    /// <param name="fadeSeconds">Crossfade seconds.</param>
    public void PlayAmbience(string? cueId, float fadeSeconds = 3f) => _ambience.Play(this.Find(cueId), fadeSeconds, _random);

    /// <summary>
    /// Keeps music and ambience at least <paramref name="decibels"/> lower for <paramref name="seconds"/>. A caller that
    /// wants a lasting dip calls it every frame, so the dip ends by itself once the caller stops.
    /// </summary>
    /// <param name="decibels">Level change, negative.</param>
    /// <param name="seconds">How long the dip holds.</param>
    public void HoldBedDuck(float decibels, float seconds) => _bed.Hold(decibels, seconds);

    /// <summary>Per-frame update: retires finished voices, re-pans positional voices, refills and fades streams.</summary>
    /// <param name="dt">Seconds since the previous update.</param>
    public void Update(float dt)
    {
        _clips.Upload();
        float step = Math.Clamp(dt, 0f, 0.25f);
        float duck = _bed.Update(step, _voices.Update(step, this.ListenerPosition));
        _music.Update(step, this.Mix.GetGain(AudioBus.Music) * duck);
        _ambience.Update(step, this.Mix.GetGain(AudioBus.Ambience) * duck);
    }

    /// <summary>
    /// Swaps the output backend (device change or recovery). Voices stop, clips re-upload, streams restart on the new
    /// device. The old backend is disposed.
    /// </summary>
    /// <param name="backend">The new backend.</param>
    public void ReplaceBackend(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        _voices.StopAll();
        IAudioBackend old = _backend;
        _backend = backend;
        _voices.Rebind(backend);
        _clips.Rebind(backend);
        _music.Rebind(backend, _random);
        _ambience.Rebind(backend, _random);
        old.Dispose();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _clips.Dispose();
        _voices.StopAll();
        _music.Dispose();
        _ambience.Dispose();
        _backend.Dispose();
    }

    private AudioCue? Find(string? cueId) => cueId is not null && _catalog.TryGet(cueId, out AudioCue cue) ? cue : null;

    private AudioVoiceHandle Start(string cueId, bool positional, Vector2 position) =>
        this.Find(cueId) is { } cue ? _voices.Start(cue, positional, position, this.ListenerPosition) : default;
}
