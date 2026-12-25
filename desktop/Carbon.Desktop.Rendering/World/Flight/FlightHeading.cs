// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The way of a flight: one direction for every layer of air and every bird. The balloon travels east on its way up and
/// back west on its way down, so what passes it streams the other way.
/// </summary>
internal static class FlightHeading
{
    /// <summary>Returns which way the air streams across the screen: -1 to the left, 1 to the right.</summary>
    public static int Stream(bool ascending) => ascending ? -1 : 1;

    /// <summary>Returns which way the balloon goes, and the passenger looks: the opposite of the stream.</summary>
    public static int Look(bool ascending) => -Stream(ascending);

    /// <summary>Returns which way the air moves up or down the screen: down as the balloon climbs, up as it sinks.</summary>
    public static int Climb(bool ascending) => ascending ? 1 : -1;
}
