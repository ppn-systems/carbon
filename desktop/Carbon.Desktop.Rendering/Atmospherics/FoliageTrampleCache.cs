// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// Eases each trampled plant's bend toward its target over frames. Fixed-capacity, preallocated, open-addressed table
/// keyed by tile coordinate: no per-frame allocation and no dictionary growth. Bends rise with a 0.12 s time constant and
/// recover with 0.4 s. Only plants that are (or were recently) bent occupy a slot, so the table rarely fills.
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
    /// Moves the plant's smoothed bend toward <paramref name="target"/> and returns it. A plant with no bend and no entry
    /// is not stored at all.
    /// </summary>
    /// <param name="key">The plant's tile key from <see cref="TileKey"/>.</param>
    /// <param name="target">The bend the plant should settle at this frame, in world units.</param>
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
            idx = this.OldestSlot();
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

    // Table is full: reuse the least recently touched slot.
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
