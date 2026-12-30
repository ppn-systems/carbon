// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>Which still pictures of a flight are painted: at most one a frame, so no frame grows long.</summary>
internal sealed class FlightStillLedger
{
    private readonly HashSet<IFlightPainting> _painted = [];
    private bool _spent;

    public void BeginFrame() => _spent = false;

    public bool IsPainted(IFlightPainting painting) => _painted.Contains(painting);

    /// <summary>Returns whether this frame may paint <paramref name="painting"/>, and takes note that it did.</summary>
    public bool TryPaint(IFlightPainting painting)
    {
        if (_spent || !_painted.Add(painting))
        {
            return false;
        }

        _spent = true;
        return true;
    }

    public void Forget()
    {
        _painted.Clear();
        _spent = false;
    }
}
