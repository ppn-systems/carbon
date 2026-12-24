// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Voices;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Audio;

namespace Carbon.Desktop.Audio;

/// <summary>
/// The client's audio service (ADR-057): one <see cref="AudioEngine"/> for the whole session, settings applied live,
/// window focus tracking and output-device selection. Without a device it runs silently on <see cref="NullAudioBackend"/>
/// after logging once; nothing here throws for a missing device.
/// </summary>
public sealed class GameAudio : IUiSoundSink, IDisposable
{
    private readonly Action<string> _logger;
    private readonly string? _audioRoot;
    private string[] _modAudioDirectories;
    private string _device;

    private GameAudio(
        AudioEngine engine,
        string[] devices,
        string device,
        Action<string> log,
        string? audioRoot = null,
        string[]? modAudioDirectories = null)
    {
        this.Engine = engine;
        this.OutputDevices = devices;
        _device = device;
        _logger = log;
        _audioRoot = audioRoot;
        _modAudioDirectories = modAudioDirectories ?? [];
    }

    /// <summary>Gets the engine.</summary>
    public AudioEngine Engine { get; private set; }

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
        UiSettings settings,
        Action<string>? log = null,
        IReadOnlyList<string>? modAudioDirectories = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Action<string> logger = log ?? Console.WriteLine;
        string[] copyDirs = modAudioDirectories is { Count: > 0 } ? [.. modAudioDirectories] : [];
        AudioCatalog catalog = LoadCatalog(audioRoot, copyDirs, logger);
        IAudioAssetSource assetSource = BuildAssetSource(audioRoot, copyDirs);

#pragma warning disable CA2000 // The engine owns the backend and disposes it; the service owns the engine.
        IAudioBackend backend = OpenBackend(settings.AudioDevice, logger);
        AudioEngine engine = new(backend, catalog, assetSource);
#pragma warning restore CA2000
        engine.BeginLoadClips();
        GameAudio audio = new(
            engine,
            backend.IsAvailable ? OpenAlAudioBackend.ListDevices() : [],
            settings.AudioDevice,
            logger,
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
    public void ReloadOverlays(IReadOnlyList<string>? modAudioDirectories, UiSettings settings)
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
        IAudioBackend backend = OpenBackend(settings.AudioDevice, _logger);
        AudioEngine replacement = new(backend, catalog, assetSource);
#pragma warning restore CA2000
        replacement.BeginLoadClips();

        AudioEngine previous = this.Engine;
        this.Engine = replacement;
        _modAudioDirectories = nextDirs;
        _device = settings.AudioDevice;
        this.Apply(settings);
        previous.Dispose();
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
    internal static GameAudio FromEngine(AudioEngine engine) => new(engine, [], string.Empty, static _ => { });

    /// <summary>Applies volumes, switches and the output device from <paramref name="settings"/>.</summary>
    /// <param name="settings">Current settings.</param>
    public void Apply(UiSettings settings)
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
            this.Engine.ReplaceBackend(OpenBackend(_device, _logger));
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
        this.Engine.Update(dt);
        if (loading && !this.Engine.IsLoading)
        {
            _logger.Invoke($"[Audio] {this.Engine.LoadedClipCount} clips loaded");
            _logger.Invoke(FormattableString.Invariant($"[Probe] audio.loaded {(DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime).TotalMilliseconds:F0}"));
        }
    }

    /// <summary>Plays a non-positional one-shot cue.</summary>
    /// <param name="cueId">Cue id.</param>
    public void Play(string cueId) => _ = this.Engine.Play(cueId);

    /// <summary>Plays a positional one-shot cue.</summary>
    /// <param name="cueId">Cue id.</param>
    /// <param name="position">World position.</param>
    public void PlayAt(string cueId, Vector2 position) => _ = this.Engine.PlayAt(cueId, position);

    /// <summary>Starts a positional cue and returns its handle (loops).</summary>
    /// <param name="cueId">Cue id.</param>
    /// <param name="position">World position.</param>
    /// <returns>Voice handle.</returns>
    public AudioVoiceHandle Start(string cueId, Vector2 position) => this.Engine.PlayAt(cueId, position);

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
