// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>
/// Picks the few nearest the camera out of everybody in sight, nearest first. Fixed size, allocation-free: offer each one,
/// then read the choice.
/// </summary>
public sealed class NearestPassers
{
    /// <summary>Most passers kept.</summary>
    public const int Capacity = 16;

    /// <summary>Distance from the camera within which somebody passes by.</summary>
    public const float Earshot = 560f;

    private readonly int[] _chosen = new int[Capacity];
    private readonly float[] _distances = new float[Capacity];
    private Vector2 _listener;

    /// <summary>Gets how many are chosen.</summary>
    public int Count { get; private set; }

    /// <summary>Gets what the one offered in place <paramref name="rank"/> of the choice was offered as.</summary>
    public int this[int rank] => _chosen[rank];

    /// <summary>Starts a new choice around <paramref name="listener"/>.</summary>
    public void Clear(Vector2 listener)
    {
        _listener = listener;
        this.Count = 0;
    }

    /// <summary>Offers somebody at <paramref name="position"/>, known to the caller as <paramref name="index"/>.</summary>
    public void Offer(int index, Vector2 position)
    {
        float distance = Vector2.DistanceSquared(position, _listener);
        if (distance > Earshot * Earshot || (this.Count == Capacity && distance >= _distances[Capacity - 1]))
        {
            return;
        }

        int at = this.Count == Capacity ? Capacity - 1 : this.Count++;
        while (at > 0 && _distances[at - 1] > distance)
        {
            _chosen[at] = _chosen[at - 1];
            _distances[at] = _distances[at - 1];
            at--;
        }

        _chosen[at] = index;
        _distances[at] = distance;
    }
}
