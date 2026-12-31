// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics.Weather;

/// <summary>
/// The few places nearest a point, out of any number offered. Places held at the last <see cref="Begin"/> come first for
/// as long as they are offered, so nothing vanishes or appears in view because something nearer came along. Fixed
/// capacity: nothing allocates.
/// </summary>
internal sealed class WildSpots(int capacity)
{
    private readonly WildSpot[] _spots = new WildSpot[capacity];
    private readonly float[] _distances = new float[capacity];
    private readonly bool[] _kept = new bool[capacity];
    private readonly uint[] _held = new uint[capacity];
    private int _heldCount;
    private Vector2 _centre;

    /// <summary>Gets how many places are held.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the places: those held before first, each group nearest first.</summary>
    public ReadOnlySpan<WildSpot> Spots => _spots.AsSpan(0, this.Count);

    /// <summary>Starts a new frame about <paramref name="centre"/>, remembering the places of the last one.</summary>
    public void Begin(Vector2 centre)
    {
        _heldCount = this.Count;
        for (int i = 0; i < _heldCount; i++)
        {
            _held[i] = _spots[i].Seed;
        }

        _centre = centre;
        this.Count = 0;
    }

    /// <summary>Forgets every place, the remembered ones too (a cave, or another world).</summary>
    public void Clear()
    {
        _heldCount = 0;
        this.Count = 0;
    }

    /// <summary>Offers a place; it is kept when it was held before or is among the nearest.</summary>
    public void Offer(Vector2 position, uint seed)
    {
        bool kept = _held.AsSpan(0, _heldCount).Contains(seed);
        float distance = Vector2.DistanceSquared(position, _centre);
        int at = this.Count;
        while (at > 0 && ((kept && !_kept[at - 1]) || (kept == _kept[at - 1] && _distances[at - 1] > distance)))
        {
            at--;
        }

        if (at >= _spots.Length)
        {
            return;
        }

        int last = Math.Min(this.Count, _spots.Length - 1);
        for (int i = last; i > at; i--)
        {
            _spots[i] = _spots[i - 1];
            _distances[i] = _distances[i - 1];
            _kept[i] = _kept[i - 1];
        }

        _spots[at] = new WildSpot(position, seed);
        _distances[at] = distance;
        _kept[at] = kept;
        this.Count = Math.Min(this.Count + 1, _spots.Length);
    }
}
