// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;

namespace Carbon.Desktop.Audio.Playback;

/// <summary>
/// The client's audio service (ADR-057): one <see cref="AudioEngine"/> for the whole session, settings applied live,
/// window focus tracking and output-device selection. Without a device it runs silently on <see cref="NullAudioBackend"/>
/// after logging once; nothing here throws for a missing device. It knows the music, the ambience and the loops that
/// run, and starts them again when a mod reload replaces the engine.
/// </summary>
public sealed class GameAudio : IUiSoundSink, IDisposable
{
    /// <summary>Seconds music and ambience take to come back after the engine was replaced.</summary>
    private const float ResumeFadeSeconds = 0.5f;

    /// <summary>How much lower the music plays while the world stands.</summary>
    private const float HeldMusicDecibels = -9f;

    private readonly List<SoundLoop> _loops = new(8);
    private readonly Func<string, IAudioBackend> _openBackend;
    private readonly Action<string> _logger;
    private readonly string? _audioRoot;
    private string[] _modAudioDirectories;
    private string _device;
    private string? _music;
    private string? _ambience;
    private int _engineNumber;
    private bool _worldHeld;

    private GameAudio(
        AudioEngine engine,
        string[] devices,
        string device,
        Action<string> log,
        Func<string, IAudioBackend> openBackend,
        string? audioRoot = null,
        string[]? modAudioDirectories = null)
    {
        this.Engine = engine;
        this.OutputDevices = devices;
        _device = device;
        _logger = log;
        _openBackend = openBackend;
        _audioRoot = audioRoot;
        _modAudioDirectories = modAudioDirectories ?? [];
    }

    /// <summary>Gets the engine of the moment; a mod reload replaces it, so nobody keeps it or its handles.</summary>
    internal AudioEngine Engine { get; private set; }

    /// <summary>Gets a value indicating whether clips are still loading.</summary>
    internal bool IsLoading => this.Engine.IsLoading;

    /// <summary>Gets the output devices found at startup (empty when OpenAL is unavailable).</summary>
    public string[] OutputDevices { get; }

    /// <summary>Gets a value indicating whether combat/boss music may replace exploration music.</summary>
    public bool CombatMusic { get; private set; } = true;

    /// <summary>Creates the service from <c>resources/audio</c> and the saved settings.</summary>
    /// <param name="audioRoot">Directory holding <c>audio.json</c>.</param>
    /// <param name="settings">Saved settings.</param>
    /// <param name="log">Log sink (defaults to the console).</param>
    /// <param name="modAudioDirectories">Optional mod <c>assets/audio</c> directories applied in load order (ADR-069).</param>
    /// <returns>The service (silent when no device or catalog is available).</returns>
    public static GameAudio Create(
        string audioRoot,
        AudioSettings settings,
        Action<string>? log = null,
        IReadOnlyList<string>? modAudioDirectories = null)
    {
        Action<string> logger = log ?? Console.WriteLine;
        return Create(audioRoot, settings, device => OpenBackend(device, logger), logger, modAudioDirectories);
    }

    /// <summary>Creates the service over the outputs <paramref name="openBackend"/> makes for a device name.</summary>
    internal static GameAudio Create(
        string audioRoot,
        AudioSettings settings,
        Func<string, IAudioBackend> openBackend,
        Action<string> logger,
        IReadOnlyList<string>? modAudioDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        string[] copyDirs = modAudioDirectories is { Count: > 0 } ? [.. modAudioDirectories] : [];
        AudioCatalog catalog = LoadCatalog(audioRoot, copyDirs, logger);
        IAudioAssetSource assetSource = BuildAssetSource(audioRoot, copyDirs);

#pragma warning disable CA2000 // The engine owns the backend and disposes it; the service owns the engine.
        IAudioBackend backend = openBackend(settings.AudioDevice);
        AudioEngine engine = new(backend, catalog, assetSource);
#pragma warning restore CA2000
        engine.BeginLoadClips();
        GameAudio audio = new(
            engine,
            backend.IsAvailable ? OpenAlAudioBackend.ListDevices() : [],
            settings.AudioDevice,
            logger,
            openBackend,
            audioRoot,
            copyDirs);
        audio.Apply(settings);
        if (backend.IsAvailable)
        {
            logger.Invoke($"[Audio] {catalog.Count} cues on '{backend.DeviceName}'");
        }

        return audio;
    }

    /// <summary>
    /// Hot-reloads layered mod <c>assets/audio</c> catalogs and SFX clips when synced/local overlays change (ADR-071).
    /// </summary>
    public void ReloadOverlays(IReadOnlyList<string>? modAudioDirectories, AudioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(_audioRoot))
        {
            return;
        }

        string[] nextDirs = modAudioDirectories is { Count: > 0 } ? [.. modAudioDirectories] : [];
        if (_modAudioDirectories.AsSpan().SequenceEqual(nextDirs))
        {
            return;
        }

        AudioCatalog catalog = LoadCatalog(_audioRoot, nextDirs, _logger);
        IAudioAssetSource assetSource = BuildAssetSource(_audioRoot, nextDirs);

#pragma warning disable CA2000 // Ownership transfers to this.Engine; previous engine is disposed below.
        IAudioBackend backend = _openBackend(settings.AudioDevice);
        AudioEngine replacement = new(backend, catalog, assetSource);
#pragma warning restore CA2000
        replacement.BeginLoadClips();

        AudioEngine previous = this.Engine;
        replacement.ListenerPosition = previous.ListenerPosition;
        replacement.Mix.WindowFocused = previous.Mix.WindowFocused;
        this.Engine = replacement;
        _engineNumber++;
        _modAudioDirectories = nextDirs;
        _device = settings.AudioDevice;
        this.Apply(settings);
        previous.Dispose();

        // Loops need their clips, so Update starts them once those are in.
        replacement.PlayMusic(_music, ResumeFadeSeconds);
        replacement.PlayAmbience(_worldHeld ? null : _ambience, ResumeFadeSeconds);
    }

    private static AudioCatalog LoadCatalog(string audioRoot, IReadOnlyList<string>? modAudioDirectories, Action<string> logger)
    {
        try
        {
            return AudioCatalog.LoadLayered(audioRoot, modAudioDirectories);
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            logger.Invoke($"[Audio] Catalog unreadable, audio disabled: {ex.Message}");
            return AudioCatalog.Empty;
        }
    }

    private static IAudioAssetSource BuildAssetSource(string audioRoot, IReadOnlyList<string>? modAudioDirectories)
    {
        OggAssetSource baseSource = new(audioRoot);
        if (modAudioDirectories is null || modAudioDirectories.Count == 0)
        {
            return baseSource;
        }

        IAudioAssetSource[] overlays = new IAudioAssetSource[modAudioDirectories.Count];
        for (int i = 0; i < modAudioDirectories.Count; i++)
        {
            overlays[i] = new OggAssetSource(modAudioDirectories[i]);
        }

        return new LayeredAudioAssetSource(baseSource, overlays);
    }

    /// <summary>Wraps an existing engine (tests).</summary>
    /// <param name="engine">Engine.</param>
    /// <returns>The service.</returns>
    internal static GameAudio FromEngine(AudioEngine engine) => new(engine, [], string.Empty, static _ => { }, static _ => new NullAudioBackend());

    /// <summary>Applies volumes, switches and the output device from <paramref name="settings"/>.</summary>
    /// <param name="settings">Current settings.</param>
    public void Apply(AudioSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        this.Engine.Mix.SetVolumePercent(AudioBus.Master, settings.MasterVolume);
        this.Engine.Mix.SetVolumePercent(AudioBus.Music, settings.MusicVolume);
        this.Engine.Mix.SetVolumePercent(AudioBus.Sfx, settings.SfxVolume);
        this.Engine.Mix.SetVolumePercent(AudioBus.Ambience, settings.AmbienceVolume);
        this.Engine.Mix.SetVolumePercent(AudioBus.Ui, settings.UiVolume);
        this.Engine.Mix.MusicEnabled = settings.MusicEnabled;
        this.Engine.Mix.MuteAll = settings.MuteAll;
        this.Engine.Mix.MuteWhenUnfocused = settings.MuteWhenUnfocused;
        this.CombatMusic = settings.CombatMusic;
        if (!string.Equals(settings.AudioDevice, _device, StringComparison.Ordinal))
        {
            _device = settings.AudioDevice;
#pragma warning disable CA2000 // ReplaceBackend takes ownership of the new backend.
            this.Engine.ReplaceBackend(_openBackend(_device));
#pragma warning restore CA2000
        }
    }

    /// <summary>Tracks window focus (silences the game when unfocused and the setting is on).</summary>
    /// <param name="focused">Whether the window has focus.</param>
    public void SetWindowFocused(bool focused) => this.Engine.Mix.WindowFocused = focused;

    /// <summary>Per-frame update.</summary>
    /// <param name="dt">Seconds since last frame.</param>
    public void Update(float dt)
    {
        bool loading = this.Engine.IsLoading;
        if (_worldHeld)
        {
            this.Engine.HoldBedDuck(HeldMusicDecibels, 0.2f);
        }

        this.Engine.Update(dt);
        if (loading && !this.Engine.IsLoading)
        {
            _logger.Invoke($"[Audio] {this.Engine.LoadedClipCount} clips loaded");
        }

        for (int i = 0; i < _loops.Count; i++)
        {
            this.StartIfSilent(_loops[i]);
        }
    }

    /// <summary>Crossfades the music to <paramref name="cueId"/> (null fades out).</summary>
    public void PlayMusic(string? cueId, float fadeSeconds = 2.5f)
    {
        _music = cueId;
        this.Engine.PlayMusic(cueId, fadeSeconds);
    }

    /// <summary>Crossfades the ambience to <paramref name="cueId"/> (null fades out).</summary>
    public void PlayAmbience(string? cueId, float fadeSeconds = 3f)
    {
        _ambience = cueId;
        this.Engine.PlayAmbience(cueId, fadeSeconds);
    }

    /// <summary>
    /// Silences the world while it stands (ADR-199): its sounds, loops and ambience stop and the music plays on more
    /// softly. The interface is still heard.
    /// </summary>
    public void HoldWorld(bool held)
    {
        if (held == _worldHeld)
        {
            return;
        }

        _worldHeld = held;
        if (held)
        {
            this.StopAllVoices();
        }

        this.Engine.PlayAmbience(held ? null : _ambience, ResumeFadeSeconds);
    }

    /// <summary>Stops every voice and loop; music and ambience go on.</summary>
    public void StopAllVoices()
    {
        for (int i = 0; i < _loops.Count; i++)
        {
            _loops[i].IsRunning = false;
        }

        _loops.Clear();
        this.Engine.StopAllVoices();
    }

    /// <summary>Runs <paramref name="loop"/> at <paramref name="position"/> while it is <paramref name="wanted"/>.</summary>
    internal void Keep(SoundLoop loop, bool wanted, Vector2 position)
    {
        if (!wanted)
        {
            if (loop.IsRunning)
            {
                this.Stop(loop.Voice);
                loop.IsRunning = false;
                _ = _loops.Remove(loop);
            }

            return;
        }

        loop.Position = position;
        if (!loop.IsRunning)
        {
            loop.IsRunning = true;
            _loops.Add(loop);
        }

        if (this.IsPlaying(loop.Voice))
        {
            this.Engine.Move(loop.Voice.Voice, position);
        }
        else
        {
            this.StartIfSilent(loop);
        }
    }

    /// <summary>Gets whether the voice still plays in the engine that started it.</summary>
    internal bool IsPlaying(SoundHandle handle) => handle.Engine == _engineNumber && this.Engine.IsPlaying(handle.Voice);

    /// <summary>Stops the voice (no-op when it ended or its engine was replaced).</summary>
    internal void Stop(SoundHandle handle)
    {
        if (this.IsPlaying(handle))
        {
            this.Engine.Stop(handle.Voice);
        }
    }

    private void StartIfSilent(SoundLoop loop)
    {
        if (!this.IsPlaying(loop.Voice))
        {
            loop.Voice = this.Start(loop.CueId, loop.Position);
        }
    }

    /// <summary>Plays a non-positional one-shot cue.</summary>
    /// <param name="cueId">Cue id.</param>
    public void Play(string cueId) => _ = this.Engine.Play(cueId);

    /// <summary>Plays a positional one-shot cue.</summary>
    /// <param name="cueId">Cue id.</param>
    /// <param name="position">World position.</param>
    public void PlayAt(string cueId, Vector2 position) => _ = this.Engine.PlayAt(cueId, position);

    /// <summary>Starts a positional cue and returns its handle.</summary>
    internal SoundHandle Start(string cueId, Vector2 position) => new(_engineNumber, this.Engine.PlayAt(cueId, position));

    /// <inheritdoc />
    public void Hover() => this.Play(AudioCueIds.UiHover);

    /// <inheritdoc />
    public void Click() => this.Play(AudioCueIds.UiClick);

    /// <inheritdoc />
    public void Dispose() => this.Engine.Dispose();

    private static IAudioBackend OpenBackend(string device, Action<string> logger)
    {
        if (OpenAlAudioBackend.TryCreate(device, AudioEngine.DefaultVoiceCapacity, AudioEngine.StreamCount, out OpenAlAudioBackend? backend, out string error))
        {
            return backend!;
        }

        logger.Invoke($"[Audio] No audio output ({error}); continuing silently.");
        return new NullAudioBackend();
    }
}
