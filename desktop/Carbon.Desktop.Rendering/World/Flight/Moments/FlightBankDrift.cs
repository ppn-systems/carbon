// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>How far the banks of a layer have travelled: a pure function of the layer, the way and the travel.</summary>
internal static class FlightBankDrift
{
    // Lanes start this far apart, so their banks do not stand above one another.
    private const int LaneStagger = 97;

    /// <summary>
    /// Returns where lane <paramref name="lane"/> of a layer stands after <paramref name="travel"/> seconds of way, as the
    /// offset of its grid (<see cref="Sky.Clouds.CloudPlacement"/>). It moves as fast as <paramref name="pace"/>, which is the layer
    /// itself unless two layers move as one.
    /// </summary>
    public static Vector2 Offset(FlightBankLayer layer, FlightBankLayer pace, int lane, int rows, float travel, bool ascending) => new(
        (lane * LaneStagger) + (FlightHeading.Stream(ascending) * pace.Sideways * travel),
        (layer.Lanes[lane] * rows) - (lane * layer.Grid.Height) + (FlightHeading.Climb(ascending) * pace.Climb * travel));
}
