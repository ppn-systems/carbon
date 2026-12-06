// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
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
    private readonly List<PcmClip> _clipData = [];
    private readonly Dictionary<string, int> _clipByFile = new(StringComparer.Ordinal);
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
    public AudioCatalog Catalog => _catalog;

    /// <summary>Gets a value indicating whether a real output device is open.</summary>
    public bool IsAvailable => _backend.IsAvailable;

    /// <summary>Gets the opened output device name.</summary>
    public string DeviceName => _backend.DeviceName;

    /// <summary>Gets or sets the listener (camera centre) in world pixels.</summary>
    public Vector2 ListenerPosition { get; set; }

    /// <summary>Gets the number of voices in use.</summary>
    public int ActiveVoiceCount => _pool.ActiveCount;

    /// <summary>Gets the factor applied to every SFX voice by the <see cref="MaxSfxLoad"/> cap (1 when under it).</summary>
    public float SfxLoadScale => _sfxScale;

    /// <summary>Gets the current linear gain applied to music and ambience by ducking cues (1 when none plays).</summary>
    public float DuckLevel => _duck;

    /// <summary>Gets the voice pool capacity.</summary>
    public int VoiceCapacity => _pool.Capacity;

    /// <summary>Gets the current music cue id (null when none).</summary>
    public string? CurrentMusic => _music.Current?.Id;

    /// <summary>Gets the current ambience cue id (null when none).</summary>
    public string? CurrentAmbience => _ambience.Current?.Id;

    /// <summary>Decodes every non-streamed cue file and uploads it to the backend. Call once at startup.</summary>
    /// <returns>Number of clips decoded.</returns>
    public int LoadClips()
    {
        foreach (AudioCue cue in _catalog.Cues)
        {
            if (cue.Stream)
            {
                _cueClips[cue.Index] = [];
                continue;
            }

            List<int> clips = [];
            foreach (string file in cue.Files)
            {
                if (!_clipByFile.TryGetValue(file, out int clip))
                {
                    if (!_assets.TryLoadClip(file, out PcmClip pcm))
                    {
                        continue;
                    }

                    clip = _clipData.Count;
                    _clipData.Add(pcm);
                    _clipByFile[file] = clip;
                }

                clips.Add(clip);
            }

            _cueClips[cue.Index] = [.. clips];
        }

        this.UploadClips();
        return _clipData.Count;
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

    /// <summary>Per-frame update: retires finished voices, re-pans positional voices, refills and fades streams.</summary>
    /// <param name="dt">Seconds since the previous update.</param>
    public void Update(float dt)
    {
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
        this.StopAllVoices();
        _music.Dispose();
        _ambience.Dispose();
        _backend.Dispose();
    }

    private AudioCue? Find(string? cueId) => cueId is not null && _catalog.TryGet(cueId, out AudioCue cue) ? cue : null;

    private void UploadClips()
    {
        _backendClip = new int[_clipData.Count];
        _clipSeconds = new float[_clipData.Count];
        for (int i = 0; i < _clipData.Count; i++)
        {
            PcmClip clip = _clipData[i];
            _backendClip[i] = _backend.LoadClip(clip.Samples, clip.Channels, clip.SampleRate);
            _clipSeconds[i] = clip.Samples.Length / (float)Math.Max(1, clip.Channels * clip.SampleRate);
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

        _duck = _duckFloor < _duck
            ? MathF.Max(_duckFloor, _duck - (step / DuckAttackSeconds))
            : MathF.Min(_duckFloor, _duck + (step / DuckReleaseSeconds));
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
