// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Audio.Spatial;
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

    /// <summary>
    /// Ceiling on the summed pre-bus gain of all SFX voices. Above it every SFX voice is scaled down by the same factor,
    /// so a crowded fight gets denser rather than louder.
    /// </summary>
    public const float MaxSfxLoad = 3f;

    /// <summary>Most decoded clips one <see cref="Update"/> hands to the backend while loading.</summary>
    public const int UploadsPerUpdate = 8;

    private const int MaxDecodeWorkers = 4;

    // Stands in for a file that could not be decoded, so the upload cursor moves past it.
    private static readonly PcmClip s_failed = new([], 1, 1);

    private readonly AudioCatalog _catalog;
    private readonly IAudioAssetSource _assets;
    private readonly VoicePool _pool;
    private readonly CueCooldowns _cooldowns;
    /// <summary>Seconds for music and ambience to dip to a ducking cue's level.</summary>
    public const float DuckAttackSeconds = 0.05f;

    /// <summary>Seconds for music and ambience to recover after the ducking cue ends.</summary>
    public const float DuckReleaseSeconds = 0.6f;

    private readonly VoiceState[] _voiceState;
    private readonly float[] _voiceLoad;
    private readonly float[] _voicePan;
    private readonly int[][] _cueClips;
    private readonly int[] _lastPick;
    private readonly CancellationTokenSource _decodeCancel = new();
    private readonly List<int> _pendingCues = [];
    private PcmClip?[] _decoded = [];
    private string[] _clipFiles = [];
    private int[][] _plannedClips = [];
    private Task? _decoding;
    private int _nextDecode;
    private int _uploaded;
    private bool _disposed;
    private readonly StreamDeck _music;
    private readonly StreamDeck _ambience;
    private readonly Random _random;
    private IAudioBackend _backend;
    private int[] _backendClip = [];
    private double _clock;
    private float _sfxScale = 1f;
    private float[] _clipSeconds = [];
    private float _duck = 1f;
    private float _duckFloor = 1f;
    private double _duckUntil;
    private float _holdFloor = 1f;
    private double _holdUntil;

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
        _assets = assets ?? throw new ArgumentNullException(nameof(assets));
        _pool = new VoicePool(voiceCapacity);
        _voiceState = new VoiceState[_pool.Capacity];
        _voiceLoad = new float[_pool.Capacity];
        _voicePan = new float[_pool.Capacity];
        _cooldowns = new CueCooldowns(catalog.Count);
        _cueClips = new int[catalog.Count][];
        _lastPick = new int[catalog.Count];
        Array.Fill(_lastPick, -1);
        _random = new Random(seed);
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
    internal int ActiveVoiceCount => _pool.ActiveCount;

    /// <summary>Gets the factor applied to every SFX voice by the <see cref="MaxSfxLoad"/> cap (1 when under it).</summary>
    internal float SfxLoadScale => _sfxScale;

    /// <summary>Gets the current linear gain applied to music and ambience by ducking cues (1 when none plays).</summary>
    internal float DuckLevel => _duck;

    /// <summary>Gets the current music cue id (null when none).</summary>
    internal string? CurrentMusic => _music.Current?.Id;

    /// <summary>Gets a value indicating whether clips are still being decoded or waiting for upload.</summary>
    public bool IsLoading => _decoding is not null && (_uploaded < _decoded.Length || _pendingCues.Count > 0);

    /// <summary>Gets the number of clips decoded and handed to the backend so far.</summary>
    public int LoadedClipCount { get; private set; }

    /// <summary>
    /// Starts decoding every non-streamed cue file on worker threads, UI cues first, and returns at once.
    /// <see cref="Update"/> uploads the results on the calling thread; until all files of a cue are in, playing it is
    /// silent. Calls after the first do nothing.
    /// </summary>
    public void BeginLoadClips()
    {
        if (_decoding is not null)
        {
            return;
        }

        Dictionary<string, int> clipByFile = new(StringComparer.Ordinal);
        List<string> files = [];
        _plannedClips = new int[_catalog.Count][];
        this.PlanCues(AudioBus.Ui, include: true, clipByFile, files);
        this.PlanCues(AudioBus.Ui, include: false, clipByFile, files);
        _clipFiles = [.. files];
        _decoded = new PcmClip?[_clipFiles.Length];
        _backendClip = new int[_clipFiles.Length];
        _clipSeconds = new float[_clipFiles.Length];
        Array.Fill(_backendClip, -1);

        Task[] workers = new Task[Math.Clamp(Environment.ProcessorCount - 1, 1, MaxDecodeWorkers)];
        CancellationToken cancel = _decodeCancel.Token;
        for (int i = 0; i < workers.Length; i++)
        {
            workers[i] = Task.Run(() => this.Decode(cancel), CancellationToken.None);
        }

        _decoding = Task.WhenAll(workers);
    }

    /// <summary>Decodes every non-streamed cue file and uploads it to the backend before returning.</summary>
    /// <returns>Number of clips decoded.</returns>
    public int LoadClips()
    {
        this.BeginLoadClips();
        _decoding!.GetAwaiter().GetResult();
        this.UploadDecoded(int.MaxValue);
        return this.LoadedClipCount;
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
    public void Move(AudioVoiceHandle handle, Vector2 position)
    {
        if (this.IsPlaying(handle))
        {
            _voiceState[handle.Slot - 1].Position = position;
        }
    }

    /// <summary>Gets whether the handle still owns its voice.</summary>
    /// <param name="handle">Voice handle.</param>
    /// <returns><see langword="true"/> while the voice is the one the handle started.</returns>
    public bool IsPlaying(AudioVoiceHandle handle)
    {
        int slot = handle.Slot - 1;
        return handle.IsAssigned && _pool.IsActive(slot) && _pool.GenerationAt(slot) == handle.Generation;
    }

    /// <summary>Stops the voice the handle started (no-op when it already ended).</summary>
    /// <param name="handle">Voice handle.</param>
    public void Stop(AudioVoiceHandle handle)
    {
        if (this.IsPlaying(handle))
        {
            _backend.StopVoice(handle.Slot - 1);
            _pool.Release(handle.Slot - 1);
        }
    }

    /// <summary>Stops every voice (scene change).</summary>
    public void StopAllVoices()
    {
        for (int slot = 0; slot < _pool.Capacity; slot++)
        {
            if (_pool.IsActive(slot))
            {
                _backend.StopVoice(slot);
                _pool.Release(slot);
            }
        }
    }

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
    public void HoldBedDuck(float decibels, float seconds)
    {
        _holdFloor = VolumeMath.DecibelsToLinear(MathF.Min(0f, decibels));
        _holdUntil = _clock + seconds;
    }

    /// <summary>Per-frame update: retires finished voices, re-pans positional voices, refills and fades streams.</summary>
    /// <param name="dt">Seconds since the previous update.</param>
    public void Update(float dt)
    {
        if (this.IsLoading)
        {
            this.UploadDecoded(UploadsPerUpdate);
        }

        float step = Math.Clamp(dt, 0f, 0.25f);
        _clock += step;
        float sfxLoad = 0f;
        for (int slot = 0; slot < _pool.Capacity; slot++)
        {
            if (!_pool.IsActive(slot))
            {
                continue;
            }

            AudioCue cue = _catalog.CueAt(_pool.CueAt(slot));
            if (!cue.Loop && !_backend.IsVoicePlaying(slot))
            {
                _pool.Release(slot);
                continue;
            }

            (_voiceLoad[slot], _voicePan[slot]) = this.Load(in _voiceState[slot], cue.MaxDistance);
            if (cue.Bus == AudioBus.Sfx)
            {
                sfxLoad += _voiceLoad[slot];
            }
        }

        _sfxScale = sfxLoad > MaxSfxLoad ? MaxSfxLoad / sfxLoad : 1f;
        for (int slot = 0; slot < _pool.Capacity; slot++)
        {
            if (_pool.IsActive(slot))
            {
                AudioCue cue = _catalog.CueAt(_pool.CueAt(slot));
                _backend.UpdateVoice(slot, this.BusGain(cue.Bus) * _voiceLoad[slot], _voicePan[slot]);
            }
        }

        this.UpdateDuck(step);
        _music.Update(step, this.Mix.GetGain(AudioBus.Music) * _duck);
        _ambience.Update(step, this.Mix.GetGain(AudioBus.Ambience) * _duck);
    }

    /// <summary>
    /// Swaps the output backend (device change or recovery). Voices stop, clips re-upload, streams restart on the new
    /// device. The old backend is disposed.
    /// </summary>
    /// <param name="backend">The new backend.</param>
    public void ReplaceBackend(IAudioBackend backend)
    {
        ArgumentNullException.ThrowIfNull(backend);
        this.StopAllVoices();
        IAudioBackend old = _backend;
        _backend = backend;
        this.UploadClips();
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

        // Workers only read files and fill managed arrays: tell them to stop, do not wait for them.
        _decodeCancel.Cancel();
        _decodeCancel.Dispose();
        this.StopAllVoices();
        _music.Dispose();
        _ambience.Dispose();
        _backend.Dispose();
    }

    private AudioCue? Find(string? cueId) => cueId is not null && _catalog.TryGet(cueId, out AudioCue cue) ? cue : null;

    // Cues on (or off) a bus, in catalog order: their files are decoded and uploaded in the order planned here.
    private void PlanCues(AudioBus bus, bool include, Dictionary<string, int> clipByFile, List<string> files)
    {
        foreach (AudioCue cue in _catalog.Cues)
        {
            if (cue.Bus == bus != include)
            {
                continue;
            }

            if (cue.Stream)
            {
                _cueClips[cue.Index] = [];
                continue;
            }

            int[] clips = new int[cue.Files.Count];
            for (int i = 0; i < clips.Length; i++)
            {
                string file = cue.Files[i];
                if (!clipByFile.TryGetValue(file, out clips[i]))
                {
                    clips[i] = files.Count;
                    clipByFile[file] = files.Count;
                    files.Add(file);
                }
            }

            _plannedClips[cue.Index] = clips;
            _pendingCues.Add(cue.Index);
        }
    }

    // Worker thread: files are claimed one at a time, so each is decoded once.
    private void Decode(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            int clip = Interlocked.Increment(ref _nextDecode) - 1;
            if (clip >= _clipFiles.Length)
            {
                return;
            }

            PcmClip result = s_failed;
            try
            {
                if (_assets.TryLoadClip(_clipFiles[clip], out PcmClip pcm))
                {
                    result = pcm;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A damaged file can throw anything from the decoder; its cue stays without this variation.
            }

            Volatile.Write(ref _decoded[clip], result);
        }
    }

    // Main thread: uploads in planned order, then opens every cue whose files are all in.
    private void UploadDecoded(int budget)
    {
        while (budget > 0 && _uploaded < _decoded.Length && Volatile.Read(ref _decoded[_uploaded]) is { } clip)
        {
            if (!ReferenceEquals(clip, s_failed))
            {
                this.Upload(_uploaded, clip);
                this.LoadedClipCount++;
                budget--;
            }

            _uploaded++;
        }

        for (int i = _pendingCues.Count - 1; i >= 0; i--)
        {
            int cue = _pendingCues[i];
            if (Array.TrueForAll(_plannedClips[cue], clip => clip < _uploaded))
            {
                _cueClips[cue] = Array.FindAll(_plannedClips[cue], clip => !ReferenceEquals(_decoded[clip], s_failed));
                _pendingCues.RemoveAt(i);
            }
        }
    }

    private void Upload(int index, PcmClip clip)
    {
        _backendClip[index] = _backend.LoadClip(clip.Samples, clip.Channels, clip.SampleRate);
        _clipSeconds[index] = clip.Samples.Length / (float)Math.Max(1, clip.Channels * clip.SampleRate);
    }

    // A new backend holds nothing: hand it every clip uploaded so far.
    private void UploadClips()
    {
        for (int i = 0; i < _uploaded; i++)
        {
            if (!ReferenceEquals(_decoded[i], s_failed))
            {
                this.Upload(i, _decoded[i]!);
            }
        }
    }

    private AudioVoiceHandle Start(string cueId, bool positional, Vector2 position)
    {
        if (!_catalog.TryGet(cueId, out AudioCue cue) || cue.Stream)
        {
            return default;
        }

        int[]? clips = _cueClips[cue.Index];
        if (clips is null || clips.Length == 0)
        {
            return default;
        }

        bool spatial = positional && cue.Spatial;
        if (spatial && !SpatialPanner.Compute(this.ListenerPosition, position, cue.MaxDistance, out _, out _))
        {
            return default;
        }

        if (!_cooldowns.IsReady(cue.Index, cue.CooldownSeconds, _clock))
        {
            return default;
        }

        int slot = _pool.Acquire(cue.Index, cue.Priority, cue.MaxInstances, out bool evicted);
        if (slot < 0)
        {
            return default;
        }

        _cooldowns.Record(cue.Index, _clock);

        if (evicted)
        {
            _backend.StopVoice(slot);
        }

        int clip = clips[this.PickVariant(cue.Index, clips.Length)];
        ref VoiceState state = ref _voiceState[slot];
        state.Spatial = spatial;
        state.Position = position;
        state.BaseGain = cue.VolumeAt(_random.NextSingle());
        float pitch = cue.PitchAt(_random.NextSingle());
        (float gain, float pan) = this.Resolve(cue, in state);
        int backendClip = (uint)clip < (uint)_backendClip.Length ? _backendClip[clip] : -1;
        _backend.PlayVoice(slot, backendClip, gain, pitch, pan, cue.Loop);
        if (cue.DuckDecibels < 0f && (uint)clip < (uint)_clipSeconds.Length)
        {
            _duckFloor = MathF.Min(_duckFloor, VolumeMath.DecibelsToLinear(cue.DuckDecibels));
            _duckUntil = Math.Max(_duckUntil, _clock + (_clipSeconds[clip] / MathF.Max(0.1f, pitch)));
        }

        return new AudioVoiceHandle(slot + 1, _pool.GenerationAt(slot));
    }

    private (float Gain, float Pan) Resolve(AudioCue cue, in VoiceState state)
    {
        (float load, float pan) = this.Load(in state, cue.MaxDistance);
        return (load * this.BusGain(cue.Bus), pan);
    }

    // Random variant that never repeats the previous pick of the same cue.
    private int PickVariant(int cueIndex, int count)
    {
        int last = _lastPick[cueIndex];
        int pick = count == 1 ? 0 : last < 0 ? _random.Next(count) : _random.Next(count - 1);
        if (count > 1 && last >= 0 && pick >= last)
        {
            pick++;
        }

        _lastPick[cueIndex] = pick;
        return pick;
    }

    private void UpdateDuck(float step)
    {
        if (_clock >= _duckUntil)
        {
            _duckFloor = 1f;
        }

        float floor = _clock < _holdUntil ? MathF.Min(_duckFloor, _holdFloor) : _duckFloor;
        _duck = floor < _duck
            ? MathF.Max(floor, _duck - (step / DuckAttackSeconds))
            : MathF.Min(floor, _duck + (step / DuckReleaseSeconds));
    }

    private float BusGain(AudioBus bus) => bus == AudioBus.Sfx ? this.Mix.GetGain(bus) * _sfxScale : this.Mix.GetGain(bus);

    // Pre-bus gain (cue volume, jitter and distance) and pan of one voice.
    private (float Load, float Pan) Load(in VoiceState state, float maxDistance)
    {
        if (!state.Spatial)
        {
            return (state.BaseGain, 0f);
        }

        _ = SpatialPanner.Compute(this.ListenerPosition, state.Position, maxDistance, out float distanceGain, out float pan);
        return (state.BaseGain * distanceGain, pan);
    }

    private struct VoiceState
    {
        public bool Spatial;
        public Vector2 Position;
        public float BaseGain;
    }
}
