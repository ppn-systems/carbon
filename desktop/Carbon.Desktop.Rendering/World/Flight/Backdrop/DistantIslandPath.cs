// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Where the small islands far off stand: they pass in the far layer, slowest of all that moves.</summary>
internal static class DistantIslandPath
{
    private const float Sideways = 14f;
    private const float Climb = 5f;

    // Column and row as shares of the window at the start, the column counted from the side the islands come from.
    private static readonly (float Ahead, float Row)[] s_places = [(0.18f, 0.40f), (0.86f, 0.14f)];

    public static int Count => s_places.Length;

    /// <summary>Returns the middle of island <paramref name="i"/>'s top after <paramref name="travel"/> seconds, in cells.</summary>
    public static Vector2 Place(in FlightView view, int i, float travel, bool ascending)
    {
        (float ahead, float row) = s_places[i];
        int stream = FlightHeading.Stream(ascending);
        float column = stream < 0 ? 1f - ahead : ahead;
        return new Vector2(
            (column * view.Columns) + (stream * Sideways * travel),
            (row * view.Rows) + (FlightHeading.Climb(ascending) * Climb * travel));
    }
}
