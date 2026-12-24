// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The few places nearest a point, out of any number offered. Which places exist is decided by the world alone, so the
/// same ground always offers the same ones. Fixed capacity: nothing allocates.
/// </summary>
internal sealed class WildSpots(int capacity)
{
    private readonly WildSpot[] _spots = new WildSpot[capacity];
    private readonly float[] _distances = new float[capacity];
    private Vector2 _centre;

    /// <summary>Gets how many places are held.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the places, nearest first.</summary>
    public ReadOnlySpan<WildSpot> Spots => _spots.AsSpan(0, this.Count);

    /// <summary>Forgets the places and keeps the nearest to <paramref name="centre"/> from now on.</summary>
    public void Begin(Vector2 centre)
    {
        _centre = centre;
        this.Count = 0;
    }

    /// <summary>Offers a place; it is kept when it is among the nearest.</summary>
    public void Offer(Vector2 position, uint seed)
    {
        float distance = Vector2.DistanceSquared(position, _centre);
        int at = this.Count;
        while (at > 0 && _distances[at - 1] > distance)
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
        }

        _spots[at] = new WildSpot(position, seed);
        _distances[at] = distance;
        this.Count = Math.Min(this.Count + 1, _spots.Length);
    }
}
