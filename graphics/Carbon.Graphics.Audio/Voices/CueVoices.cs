// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Audio.Spatial;

namespace Carbon.Graphics.Audio.Voices;

/// <summary>
/// The voices that play cues: which may start (pool, cooldown), with which variant, gain, pan and pitch, the cap on the
/// summed effects load, and how far the voices playing now want music and ambience lowered. Allocation-free per frame.
/// </summary>
internal sealed class CueVoices
{
    /// <summary>
    /// Ceiling on the summed pre-bus gain of all SFX voices. Above it every SFX voice is scaled down by the same factor,
    /// so a crowded fight gets denser rather than louder.
    /// </summary>
    public const float MaxSfxLoad = 3f;

    private readonly AudioCatalog _catalog;
    private readonly ClipLibrary _clips;
    private readonly AudioMix _mix;
    private readonly Random _random;
    private readonly VoicePool _pool;
    private readonly CueCooldowns _cooldowns;
    private readonly VoiceState[] _state;
    private readonly float[] _load;
    private readonly float[] _pan;
    private readonly int[] _lastPick;
    private IAudioBackend _backend;
    private double _clock;

    public CueVoices(IAudioBackend backend, AudioCatalog catalog, ClipLibrary clips, AudioMix mix, Random random, int capacity)
    {
        _backend = backend;
        _catalog = catalog;
        _clips = clips;
        _mix = mix;
        _random = random;
        _pool = new VoicePool(capacity);
        _cooldowns = new CueCooldowns(catalog.Count);
        _state = new VoiceState[_pool.Capacity];
        _load = new float[_pool.Capacity];
        _pan = new float[_pool.Capacity];
        _lastPick = new int[catalog.Count];
        Array.Fill(_lastPick, -1);
    }

    /// <summary>Gets the number of voices in use.</summary>
    public int ActiveCount => _pool.ActiveCount;

    /// <summary>Gets the factor applied to every SFX voice by the <see cref="MaxSfxLoad"/> cap (1 when under it).</summary>
    public float SfxLoadScale { get; private set; } = 1f;

    /// <summary>Starts a voice for <paramref name="cue"/>.</summary>
    /// <param name="cue">The cue; a streamed one and one whose clips are not in start nothing.</param>
    /// <param name="positional">Whether <paramref name="position"/> says where the sound is.</param>
    /// <param name="position">World position of the sound.</param>
    /// <param name="listener">World position of the listener.</param>
    /// <returns>Handle to the voice (unassigned when nothing started).</returns>
    public AudioVoiceHandle Start(AudioCue cue, bool positional, Vector2 position, Vector2 listener)
    {
        int variants = _clips.VariantCount(cue.Index);
        if (variants == 0)
        {
            return default;
        }

        bool spatial = positional && cue.Spatial;
        if (spatial && !SpatialPanner.Compute(listener, position, cue.MaxDistance, out _, out _))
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

        int variant = this.PickVariant(cue.Index, variants);
        ref VoiceState state = ref _state[slot];
        state.Spatial = spatial;
        state.Position = position;
        state.BaseGain = cue.VolumeAt(_random.NextSingle());
        float pitch = cue.PitchAt(_random.NextSingle());
        (float load, float pan) = Load(in state, cue.MaxDistance, listener);
        _backend.PlayVoice(slot, _clips.BackendClip(cue.Index, variant), load * this.BusGain(cue.Bus), pitch, pan, cue.Loop);
        return new AudioVoiceHandle(slot + 1, _pool.GenerationAt(slot));
    }

    /// <summary>Moves a positional voice.</summary>
    public void Move(AudioVoiceHandle handle, Vector2 position)
    {
        if (this.IsPlaying(handle))
        {
            _state[handle.Slot - 1].Position = position;
        }
    }

    /// <summary>Gets whether the handle still owns its voice.</summary>
    public bool IsPlaying(AudioVoiceHandle handle)
    {
        int slot = handle.Slot - 1;
        return handle.IsAssigned && _pool.IsActive(slot) && _pool.GenerationAt(slot) == handle.Generation;
    }

    /// <summary>Stops the voice the handle started (no-op when it already ended).</summary>
    public void Stop(AudioVoiceHandle handle)
    {
        if (this.IsPlaying(handle))
        {
            this.StopSlot(handle.Slot - 1);
        }
    }

    /// <summary>Stops every voice.</summary>
    public void StopAll()
    {
        for (int slot = 0; slot < _pool.Capacity; slot++)
        {
            if (_pool.IsActive(slot))
            {
                this.StopSlot(slot);
            }
        }
    }

    /// <summary>Retires finished voices and sets gain and pan of the others.</summary>
    /// <param name="step">Seconds since the previous update.</param>
    /// <param name="listener">World position of the listener.</param>
    /// <returns>The lowest gain any voice playing now leaves music and ambience at (1 when none ducks).</returns>
    public float Update(float step, Vector2 listener)
    {
        _clock += step;
        float sfxLoad = 0f;
        float duckFloor = 1f;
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

            (_load[slot], _pan[slot]) = Load(in _state[slot], cue.MaxDistance, listener);
            if (cue.Bus == AudioBus.Sfx)
            {
                sfxLoad += _load[slot];
            }

            if (cue.DuckDecibels < 0f)
            {
                duckFloor = MathF.Min(duckFloor, VolumeMath.DecibelsToLinear(cue.DuckDecibels));
            }
        }

        this.SfxLoadScale = sfxLoad > MaxSfxLoad ? MaxSfxLoad / sfxLoad : 1f;
        for (int slot = 0; slot < _pool.Capacity; slot++)
        {
            if (_pool.IsActive(slot))
            {
                AudioCue cue = _catalog.CueAt(_pool.CueAt(slot));
                _backend.UpdateVoice(slot, this.BusGain(cue.Bus) * _load[slot], _pan[slot]);
            }
        }

        return duckFloor;
    }

    /// <summary>Moves to a new backend; call <see cref="StopAll"/> first, while the old one still holds the voices.</summary>
    public void Rebind(IAudioBackend backend) => _backend = backend;

    // Pre-bus gain (cue volume, jitter and distance) and pan of one voice.
    private static (float Load, float Pan) Load(in VoiceState state, float maxDistance, Vector2 listener)
    {
        if (!state.Spatial)
        {
            return (state.BaseGain, 0f);
        }

        _ = SpatialPanner.Compute(listener, state.Position, maxDistance, out float distanceGain, out float pan);
        return (state.BaseGain * distanceGain, pan);
    }

    private void StopSlot(int slot)
    {
        _backend.StopVoice(slot);
        _pool.Release(slot);
    }

    private float BusGain(AudioBus bus) => bus == AudioBus.Sfx ? _mix.GetGain(bus) * this.SfxLoadScale : _mix.GetGain(bus);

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

    private struct VoiceState
    {
        public bool Spatial;
        public Vector2 Position;
        public float BaseGain;
    }
}
