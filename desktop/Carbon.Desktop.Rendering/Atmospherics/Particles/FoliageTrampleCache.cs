// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Atmospherics.Particles;

/// <summary>
/// Eases each trampled plant's bend toward its target over frames. Fixed-capacity, preallocated, open-addressed table
/// keyed by tile coordinate: no per-frame allocation and no dictionary growth. Bends rise with a 0.12 s time constant and
/// recover with 0.4 s. A slot is reclaimed as soon as its bend settles back to exactly zero, so the table only holds
/// plants that are currently bent.
/// </summary>
internal sealed class FoliageTrampleCache
{
    /// <summary>Slots in the table. Must be a power of two.</summary>
    public const int Capacity = 512;

    private const float BendInSeconds = 0.12f;
    private const float RecoverSeconds = 0.4f;
    private const float MaxFrameSeconds = 0.1f;
    private const float RestEpsilon = 0.001f;

    private readonly long[] _keys = new long[Capacity];
    private readonly float[] _bends = new float[Capacity];
    private readonly int[] _stamps = new int[Capacity];

    private int _frame;
    private float _lastTime;
    private float _dt = 1f / 60f;
    private bool _hasTime;

    /// <summary>Gets the number of occupied slots, i.e. plants currently holding a non-rest bend.</summary>
    public int Count { get; private set; }

    /// <summary>Lets every plant stand again.</summary>
    public void Forget()
    {
        Array.Clear(_stamps);
        this.Count = 0;
        _hasTime = false;
    }

    /// <summary>Advances the cache one frame; call once per rendered frame before any <see cref="Smooth"/> call.</summary>
    /// <param name="timeSeconds">The monotonic animation time in seconds.</param>
    public void BeginFrame(float timeSeconds)
    {
        if (_hasTime)
        {
            _dt = Math.Clamp(timeSeconds - _lastTime, 0f, MaxFrameSeconds);
        }

        _hasTime = true;
        _lastTime = timeSeconds;
        _frame++;
    }

    /// <summary>Packs an integer tile coordinate into a table key.</summary>
    /// <param name="tileX">The tile's X coordinate.</param>
    /// <param name="tileY">The tile's Y coordinate.</param>
    /// <returns>A key unique to the tile.</returns>
    public static long TileKey(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    /// <summary>
    /// Moves the tile's smoothed bend toward <paramref name="target"/> and returns it. A tile at rest with a zero target
    /// holds no slot. Props on the same tile share one smoothed value.
    /// </summary>
    /// <param name="key">The tile key from <see cref="TileKey"/>.</param>
    /// <param name="target">The bend the tile should settle at this frame, in world units.</param>
    /// <returns>The smoothed bend in world units.</returns>
    public float Smooth(long key, float target)
    {
        int idx = Hash(key);
        for (int probe = 0; probe < Capacity; probe++)
        {
            if (_stamps[idx] == 0)
            {
                break;
            }

            if (_keys[idx] == key)
            {
                if (_stamps[idx] == _frame)
                {
                    return _bends[idx];
                }

                _stamps[idx] = _frame;
                _bends[idx] = this.Advance(_bends[idx], target);
                if (target == 0f && _bends[idx] == 0f)
                {
                    this.RemoveAt(idx);
                }

                return _bends[idx];
            }

            idx = (idx + 1) & (Capacity - 1);
        }

        if (target == 0f)
        {
            return 0f;
        }

        if (_stamps[idx] != 0)
        {
            // Table is full of bent plants: reuse the least recently touched slot.
            idx = this.OldestSlot();
        }
        else
        {
            this.Count++;
        }

        _keys[idx] = key;
        _stamps[idx] = _frame;
        _bends[idx] = this.Advance(0f, target);
        return _bends[idx];
    }

    private float Advance(float current, float target)
    {
        float tau = Math.Abs(target) > Math.Abs(current) ? BendInSeconds : RecoverSeconds;
        float next = current + ((target - current) * (1f - MathF.Exp(-_dt / tau)));
        return target == 0f && Math.Abs(next) < RestEpsilon ? 0f : next;
    }

    private static int Hash(long key) => (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> 55) & (Capacity - 1);

    // Backward-shift deletion for linear probing: close the hole so later probes never stop early at an empty slot.
    private void RemoveAt(int slot)
    {
        int hole = slot;
        int next = slot;
        this.Count--;
        while (true)
        {
            next = (next + 1) & (Capacity - 1);
            if (_stamps[next] == 0)
            {
                break;
            }

            int home = Hash(_keys[next]);
            bool homeInCycle = hole <= next
                ? home > hole && home <= next
                : home > hole || home <= next;
            if (!homeInCycle)
            {
                _keys[hole] = _keys[next];
                _bends[hole] = _bends[next];
                _stamps[hole] = _stamps[next];
                hole = next;
            }
        }

        _keys[hole] = 0L;
        _bends[hole] = 0f;
        _stamps[hole] = 0;
    }

    private int OldestSlot()
    {
        int oldest = 0;
        for (int i = 1; i < Capacity; i++)
        {
            if (_stamps[i] < _stamps[oldest])
            {
                oldest = i;
            }
        }

        return oldest;
    }
}
