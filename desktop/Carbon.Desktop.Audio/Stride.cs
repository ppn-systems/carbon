// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio;

/// <summary>
/// Counts the way somebody has gone into steps: the first of a walk comes after half a stride, each further one a stride
/// later. Who stands starts over, and a leap of more than a tile is no walk: they were put somewhere else.
/// </summary>
internal struct Stride
{
    private const float StillUnits = 0.01f;

    private bool _walking;
    private float _walked;

    /// <summary>Takes the way gone in a frame and says whether a step fell.</summary>
    public bool Take(float moved, float length, float tileSize)
    {
        if (moved > tileSize)
        {
            return false;
        }

        if (moved <= StillUnits)
        {
            this.Reset();
            return false;
        }

        if (!_walking)
        {
            _walking = true;
            _walked = length / 2f;
        }

        _walked += moved;
        if (_walked < length)
        {
            return false;
        }

        _walked %= length;
        return true;
    }

    /// <summary>Starts over.</summary>
    public void Reset() => _walking = false;
}
